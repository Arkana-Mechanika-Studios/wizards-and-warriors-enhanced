using WW.HostApi;

namespace WW.Runner;

/// <summary>
/// The door a host uses for the game: it runs a <see cref="GameMain"/> on a game thread of its own and turns one
/// <see cref="FrameInput"/> into one <see cref="FrameOutput"/> by a rendezvous. <see cref="Advance"/> (host side) hands over the input
/// and waits; the game runs its screen loops until its pump calls <see cref="IFrameExchange.Exchange"/>, which hands over the output and
/// waits. Exactly one side runs at a time, so the game needs no lock and never knows it has a thread.
/// </summary>
/// <remarks>
/// This is the only product type that uses <c>System.Threading</c> (architecture test <c>GameCodeTouchesNoThreads</c>). The two
/// semaphores carry the hand-over; their release and wait are full fences, so the input and output slots need nothing more.
/// Every wait has a time limit: a game that stops pumping reaches the host as <see cref="TimeoutException"/>, never as a hang.
/// </remarks>
// new: replaces the original's main loop (WinMain calling PlayDeep6_, which owns the machine and pumps with CheckW95Msg_)
public sealed class GameRunner : IFrameSource, IDisposable
{
    /// <summary>How long <see cref="Advance"/> waits for the game by default before it calls the game hung.</summary>
    public static readonly TimeSpan DefaultHostTimeout = TimeSpan.FromSeconds(10);

    private readonly GameMain _main;
    private readonly TimeSpan _hostTimeout;
    private readonly TimeSpan _gameTimeout;
    private readonly SemaphoreSlim _gameMayRun = new(0); // no maximum: a late release after a timeout must not throw
    private readonly SemaphoreSlim _hostMayRun = new(0);
    private Thread? _thread;
    private FrameInput _input;   // written by the host before it wakes the game
    private FrameOutput _output; // written by the game before it wakes the host
    private Exception? _failure; // the game's own exception: handed to the host on every later Advance
    private bool _hung;          // Advance timed out: the game thread may still be running, so the runner is unusable
    private bool _ended;         // the game returned or failed: its thread waits no more
    private bool _stopping;      // set by Dispose before it wakes the game for the last time
    private int _advancing;      // 1 while an Advance runs: a second caller is a host bug

    /// <summary>A runner for <paramref name="main"/>; the game thread starts with the first <see cref="Advance"/>.</summary>
    /// <param name="main">The game.</param>
    /// <param name="hostTimeout">Longest wait of <see cref="Advance"/> for the game's next frame (default <see cref="DefaultHostTimeout"/>).</param>
    /// <param name="gameTimeout">Longest wait of the game for the host's next input; default infinite, because an engine may pause for minutes.</param>
    public GameRunner(GameMain main, TimeSpan? hostTimeout = null, TimeSpan? gameTimeout = null)
    {
        _main = main;
        _hostTimeout = hostTimeout ?? DefaultHostTimeout;
        _gameTimeout = gameTimeout ?? Timeout.InfiniteTimeSpan;
    }

    /// <inheritdoc />
    public int FrameCount => -1;

    /// <summary>True once the game has ended normally: the last <see cref="Advance"/> returned a frame with <see cref="FrameOutput.Ended"/>.</summary>
    public bool Ended => _ended && _failure is null && !_hung;

    /// <summary>The frame a runner gives when the game returns from its main: the input was used, nothing follows.</summary>
    public static FrameOutput EndFrame(uint frameNumber) => new FrameOutput(frameNumber, StateHash: 0, CursorShape: 0, default) with { Ended = true };

    /// <inheritdoc />
    /// <exception cref="GameThreadException">The game failed, now or earlier; the inner exception is its own.</exception>
    /// <exception cref="TimeoutException">The game did not finish the frame within the host time limit (now or earlier).</exception>
    /// <exception cref="InvalidOperationException">The game has ended, or another thread is in <see cref="Advance"/>.</exception>
    /// <exception cref="ObjectDisposedException">The runner is disposed.</exception>
    public FrameOutput Advance(FrameInput input)
    {
        if (Interlocked.Exchange(ref _advancing, 1) != 0)
        {
            throw new InvalidOperationException("Advance is already running: a host calls it from one place at a time");
        }
        try
        {
            ThrowIfUnusable();
            _input = input;
            if (_thread is null)
            {
                _thread = new Thread(RunGame) { IsBackground = true, Name = "WW game thread" };
                _thread.Start();
            }
            else
            {
                _gameMayRun.Release();
            }
            if (!_hostMayRun.Wait(_hostTimeout))
            {
                _hung = true;
                throw new TimeoutException($"the game did not finish frame {input.FrameNumber} within {_hostTimeout.TotalMilliseconds} ms");
            }
            ThrowIfFailed();
            return _output;
        }
        finally
        {
            Volatile.Write(ref _advancing, 0);
        }
    }

    /// <summary>Stops the game: a game waiting for input unwinds with <see cref="GameThreadStoppedException"/> (its <c>finally</c> blocks run) and its thread ends.</summary>
    public void Dispose()
    {
        if (_thread is null || _stopping)
        {
            return;
        }
        _stopping = true;
        _gameMayRun.Release();
        // a hung game cannot be stopped from outside; its thread is a background thread, so it does not keep the process alive, and waiting for it again
        // would only hold the host up. The semaphores are not disposed: a late release from that thread must find them usable.
        if (!_hung)
        {
            _thread.Join(_hostTimeout);
        }
    }

    // The game thread: the game's main, then the end frame; any exception becomes the host's failure, and the host is always woken.
    private void RunGame()
    {
        try
        {
            _main(_input, new GameSide(this));
            _output = EndFrame(_input.FrameNumber);
        }
        catch (GameThreadStoppedException)
        {
            // Dispose: nobody waits for an answer
        }
        catch (Exception e)
        {
            _failure = e; // handed to the host by the release below: it must not die with the thread
        }
        finally
        {
            _ended = true;
            if (!_stopping)
            {
                _hostMayRun.Release();
            }
        }
    }

    private void ThrowIfUnusable()
    {
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (_hung)
        {
            throw new TimeoutException("the game timed out earlier and may still be running: this runner cannot go on");
        }
        ThrowIfFailed();
        if (_ended)
        {
            throw new InvalidOperationException("the game has ended: no frame follows the one marked Ended");
        }
    }

    private void ThrowIfFailed()
    {
        if (_failure is not null)
        {
            throw new GameThreadException(_failure);
        }
    }

    // The game's side of the rendezvous: publish the frame, wake the host, wait for the next input.
    // new: replaces the message wait of CheckW95Msg_ (see IFrameExchange)
    private sealed class GameSide(GameRunner runner) : IFrameExchange
    {
        public FrameInput Exchange(in FrameOutput output)
        {
            runner._output = output;
            runner._hostMayRun.Release();
            if (!runner._gameMayRun.Wait(runner._gameTimeout))
            {
                throw new TimeoutException($"the host did not advance within {runner._gameTimeout.TotalMilliseconds} ms");
            }
            if (runner._stopping)
            {
                throw new GameThreadStoppedException();
            }
            return runner._input;
        }
    }
}
