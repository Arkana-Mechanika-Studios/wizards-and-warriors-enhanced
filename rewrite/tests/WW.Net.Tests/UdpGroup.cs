using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Net.Tests;

// Each guest has its own pair of UDP sockets. The fixture drives all of them on the
// game thread, including while a single player is choosing a character or using a gate.
internal sealed class UdpGroup : IDisposable
{
    private readonly int _port;
    private readonly List<Player> _players = [];

    public UdpGroup(Rig rig, int port)
    {
        (Rig, _port) = (rig, port);
        rig.PumpNetwork = PumpGuests;
    }

    public Rig Rig { get; }
    public IReadOnlyList<Player> Players => _players;

    public sealed class Player(Rig rig, Hello hello, DelayedLoopback link)
    {
        private long _nextInput;

        public Hello Hello => hello;
        public DelayedLoopback Link => link;
        public NetGuest Guest { get; } = new(link.Guest, hello);
        public WalkSeat Seat => rig.Game.Seats[Guest.Seat!.Value];
        public byte[]? Roster { get; set; }
        public FrameInput Input { get; set; } = Rig.Idle();

        // A live guest keeps sending controls even when no new picture reaches it.
        public void Poll()
        {
            var drawn = Guest.Latest;
            Guest.Poll();
            Guest.TakeArrived();
            var now = Environment.TickCount64;
            if (now >= _nextInput)
            {
                Guest.Send(Input, drawn);
                _nextInput = now + WalkScript.FrameMs;
            }
        }

        public void Impair(bool enabled)
        {
            Link.DelayMs = enabled ? 10 : 0;
            Link.JitterMs = enabled ? 20 : 0;
            Link.DropEvery = enabled ? 13 : 0;
        }
    }

    public Player Join(Hello hello, WalkSeat? returning = null)
    {
        var player = new Player(Rig, hello, new DelayedLoopback(_port));
        _players.Add(player);
        player.Guest.RosterReturned = bytes => player.Roster = bytes;
        player.Impair(true);
        // The first frame can beat the ordered welcome. A returning player also
        // needs the host's roster before taking control at the town gate.
        PlayUntil(() =>
        {
            player.Guest.Poll();
            Assert.Null(player.Guest.Refused);
            return player.Guest.Seat is not null && player.Guest.Latest is not null
                && (returning is null || player.Roster is not null);
        }, player.Guest);
        // Keep the frame-by-frame UI helper fast. Other players keep their link settings.
        player.Impair(false);
        if (returning is null)
        {
            Rig.ChooseAtInn(player.Guest);
        }
        else
        {
            Assert.Same(returning, player.Seat);
            Assert.False(player.Seat.Away);
        }
        Rig.ThroughGate(player.Guest);
        player.Impair(true);
        return player;
    }

    public void Remove(Player player)
    {
        _players.Remove(player);
        player.Link.Dispose();
    }

    private void PumpGuests(NetGuest? controlled)
    {
        foreach (var player in _players)
        {
            player.Link.Pump();
            if (player.Guest != controlled)
            {
                player.Poll();
            }
        }
    }

    public void WaitFor(Func<bool> done, NetGuest? controlled = null, TimeSpan? timeout = null)
    {
        Rig.Until(() =>
        {
            PumpGuests(controlled);
            Rig.Host.Poll();
            if (done())
            {
                return true;
            }
            Thread.Sleep(1);
            return false;
        }, timeout, Status);
    }

    private string Status()
    {
        var players = _players.Select(p => $"{p.Hello.Name} frame {p.Guest.Latest?.Number}, "
            + $"unreadable {p.Guest.Counts.Unreadable}, lost {p.Guest.Lost}, saved {p.Guest.FinalRosterReceived}");
        return $"Host frame {Rig.Host.Sequence}. " + string.Join(". ", players);
    }

    public void PlayUntil(Func<bool> done, NetGuest? controlled = null, TimeSpan? timeout = null)
    {
        var next = Environment.TickCount64;
        WaitFor(() =>
        {
            if (Environment.TickCount64 >= next)
            {
                Rig.HostTurn();
                next = Environment.TickCount64 + 80;
            }
            return done();
        }, controlled, timeout);
    }

    public void Play(int turns)
    {
        for (var n = 0; n < turns; n++)
        {
            var next = Environment.TickCount64 + 15;
            Rig.HostTurn();
            WaitFor(() => Environment.TickCount64 >= next);
        }
    }

    // A stalled guest can fill its send window. Let acknowledgements free space and
    // tick until everyone has been sent the same turn, then let that turn arrive.
    public void CatchUp()
    {
        bool SentToAll() => _players.All(p => Rig.Host.SentTo(p.Seat)?.Number == Rig.Host.Sequence);
        if (!SentToAll())
        {
            PlayUntil(SentToAll);
        }
        WaitFor(() => _players.All(p => p.Guest.Latest?.Number == Rig.Host.Sequence));
        foreach (var player in _players)
        {
            Assert.False(player.Guest.Lost);
            Assert.Equal(0, player.Guest.Counts.Unreadable);
            Assert.True(Rig.Host.SentTo(player.Seat)!.SameAs(player.Guest.Latest!), player.Hello.Name);
        }
    }

    public void Dispose()
    {
        Rig.PumpNetwork = null;
        foreach (var player in _players)
        {
            player.Link.Dispose();
        }
    }
}
