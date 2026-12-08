namespace WW.Host.Common;

// The host's loop, its pace and its measurement: a turn of the mode shown, the rest between turns where the display does not pace them, the turns timed by
// --profile and ended by --frames.
// new: no original counterpart
internal sealed partial class MenuHost
{
    private const int IdleMs = 15;                             // a menu's loop rests between its turns where nothing else paces it (Rest)
    private long _turns;                                       // the loop's turn now

    /// <summary>The turns of the host's loop timed (<c>--profile</c> without <c>--walk</c>: each turn of the front end, the menus, a new game's screens, the walk), or null.</summary>
    public FrameTimes? Times { get; init; }

    /// <summary>The turns played at most (<c>--frames N</c>: a scripted check ends after them).</summary>
    public long MaxTurns { get; init; } = long.MaxValue;

    /// <summary>Runs until the window closes or Quit is chosen (or, after a command line's walk, until it ends).</summary>
    public void Run()
    {
        for (long turn = 0; turn < MaxTurns && _mode != Mode.Done && _window.PollEvents(); turn++)
        {
            _turns = turn;
            Times?.BeginFrame();
            ScriptTurn(turn);
            if (_window.TakeReportAsked())
            {
                MakeReport();
            }
            InspectKeys();
            PauseKeys();
            ApplyOverlay();
            var mode = _mode;
            switch (_mode)
            {
                case Mode.Marking:
                    MarkTurn();
                    break;
                case Mode.Playing:
                    PlayTurn();
                    break;
                case Mode.Loading:
                    LoadTurn();
                    break;
                case Mode.NewGame:
                    NewGameTurn();
                    break;
                case Mode.Logo:
                    LogoTurn();
                    break;
                case Mode.Movie:
                    MovieTurn();
                    break;
                case Mode.Front:
                    FrontTurn();
                    break;
                case Mode.Options:
                    OptionsTurn();
                    break;
                default:
                    MenuTurn();
                    break;
            }
            if (_mode != Mode.Playing)
            {
                HostSoundTurn();
            }
            PlaythroughSees();
            if (MarkAt is { Turns: true } scripted && scripted.Frame == turn && _mode is not (Mode.Playing or Mode.Marking) && Surface() is { } shown)
            {
                ScriptedMark(shown);
            }
            if (ReportAt is { Turns: true } report && report.At == turn && _mode is not (Mode.Playing or Mode.Marking))
            {
                MakeReport();
            }
            Times?.Mark(FrameTimes.Phase.Draw);
            Times?.EndFrame(what: mode.ToString());
        }
        EndWalk();
        ReportTimes();
        OfferPendingMarks();
    }

    // the rest between two turns of a menu or a 2D screen: none where the GPU's present waits for the display's refresh (vsync paces the loop at the display's
    // rate, as the walk's is paced, so the drawn pointer follows the mouse each refresh); otherwise IdleMs, so that the software picture or a present without vsync
    // does not turn as fast as the CPU can
    private void Rest()
    {
        if (!_menuDrawing.WaitsForRefresh)
        {
            _backend.Pause(IdleMs);
        }
    }

    // the profile's report at the end of the run: a line for each mode of the loop (the front end, a new game's screens, the walk ...), then all turns together
    private void ReportTimes()
    {
        if (Times is not { Frames.Count: > 0 } times)
        {
            return;
        }
        Console.WriteLine(FrameTimes.SummaryHeader);
        foreach (var run in times.Frames.GroupBy(f => f.What))
        {
            Console.WriteLine(FrameTimes.Summary(run.Key, [.. run]));
        }
        Console.WriteLine(times.Report());
    }
}
