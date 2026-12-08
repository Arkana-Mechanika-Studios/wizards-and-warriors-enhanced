using WW.HostApi;
using WW.Runner.Screens;

namespace WW.Runner.Playthrough;

/// <summary>A step of the playthrough that could not go on: what it waited for and did not see (a hang, a screen that never came, a wrong state).</summary>
// new: no original counterpart
public sealed class PlaythroughBreak(string step, string what) : Exception($"playthrough step '{step}': {what}")
{
    /// <summary>The step that stopped.</summary>
    public string Step { get; } = step;
}

/// <summary>
/// The scripted player of one whole game: the main menu, a new game, a full party made at the inn, the town (the guide's
/// scene, a shop's buy and sell, its guild), a gate, a level never visited, a fight to a creature's death, a box, a save from the game's own save screen, the
/// quit, the load of that save and the way back to the town. It reads what the host shows (<see cref="PlaythroughView"/>) and answers each turn's input as a
/// player would: clicks on the screens' elements by their command names, keys typed, the walk's buttons. The walks across a level go by the keys a player holds,
/// from waypoint to waypoint (<c>PlaythroughScript.Walks.cs</c>).
/// </summary>
// new: no original counterpart; the playthrough's player, after the tests' Press and the port's scripts
public sealed partial class PlaythroughScript
{
    /// <summary>The time of a scripted turn, in milliseconds (the oracle build's turn).</summary>
    public const uint FrameMs = 45;

    private const int ShowTurns = 40;

    private const PointerButtons Click = PointerButtons.LeftPressed | PointerButtons.LeftHeld;

    private readonly PlaythroughView _view;
    private readonly IEnumerator<FrameInput> _turns;
    private uint _frame;
    private short _x, _y;

    /// <summary>A script over what <paramref name="view"/> shows; <paramref name="members"/> made at the inn (1 to 6).</summary>
    public PlaythroughScript(PlaythroughView view, int members = 6)
    {
        _view = view;
        _members = Math.Clamp(members, 1, 6);
        _turns = Steps().GetEnumerator();
    }

    /// <summary>The step running.</summary>
    public string Step { get; private set; } = "start";

    /// <summary>Each step done, with what it met, in order.</summary>
    public List<string> Log { get; } = [];

    /// <summary>The whole game was played.</summary>
    public bool Done { get; private set; }

    /// <summary>The input of the next turn; after the last step, turns without input.</summary>
    public FrameInput Next()
    {
        if (!Done && !_turns.MoveNext())
        {
            Done = true;
            Note("done", "the whole game played");
        }
        return Done ? Idle() : _turns.Current;
    }

    // the steps in the order a player takes them
    private IEnumerable<FrameInput> Steps() =>
        MainMenu().Concat(MakeTheParty()).Concat(TheTown()).Concat(OutOfTheGate()).Concat(TheWorld()).Concat(SaveQuitAndLoad()).Concat(BackToTown());

    // a step begins: its name for the log and for a break
    private void Begin(string step)
    {
        Step = step;
        Noted?.Invoke($"[{_frame}] {step}");
        Began?.Invoke(step);
    }

    /// <summary>Told each step's name as it begins, before its first input (the crawl that writes the original's input script hooks the gate there).</summary>
    public Action<string>? Began { get; set; }

    /// <summary>The step that goes out of the town's gate (the party's records as they enter the world are made there).</summary>
    public const string GateStep = "the gate";

    /// <summary>The step that takes the members made into the party (the inn's roster holds every creation then).</summary>
    public const string PartyStep = "the party";

    // a step's line in the log
    private void Note(string step, string what)
    {
        Log.Add($"{step}: {what}");
        Noted?.Invoke(Log[^1]);
    }

    /// <summary>Told each line of the log as it is written (a run's live trace).</summary>
    public Action<string>? Noted { get; set; }

    private PlaythroughBreak Break(string what) => new(Step, $"{what} (the {_view.Screen.Kind} screen, picture set {_view.Screen.PictureSet}: {Shown()})");

    // the screen's elements by command name and argument, for a break's message
    private string Shown()
    {
        var frame = _view.Screen;
        var names = new List<string>();
        foreach (var e in frame.ElementSpan)
        {
            names.Add($"{ScreenCommandNames.Of(frame.Kind, e.Command)} {e.Argument}");
        }
        return names.Count == 0 ? "no elements" : string.Join(", ", names);
    }

    // a turn without a button, the pointer where it last was
    private FrameInput Idle() => At(_x, _y, PointerButtons.None);

    private FrameInput At(short x, short y, PointerButtons buttons, string typed = "", WalkButtons held = WalkButtons.None, int pick = -1)
    {
        (_x, _y) = (x, y);
        return new FrameInput(++_frame, FrameMs, (ushort)held, x, y, pick) { Pointer = buttons, Typed = TypedKeys.Of(typed) };
    }

    // a click at a place: the button down, then a turn with it up
    private IEnumerable<FrameInput> ClickAt(short x, short y)
    {
        yield return At(x, y, Click);
        yield return At(x, y, PointerButtons.None);
    }

    // keys typed in one turn, then a quiet turn
    private IEnumerable<FrameInput> Type(string text)
    {
        yield return At(_x, _y, PointerButtons.None, text);
        yield return Idle();
    }

    // turns without input until the condition holds; a break after the most turns (a hang)
    private IEnumerable<FrameInput> Until(Func<bool> condition, int most, string waitingFor)
    {
        for (var n = 0; !condition(); n++)
        {
            if (n >= most)
            {
                throw Break($"{waitingFor} not seen in {most} turns");
            }
            yield return Idle();
        }
    }

    // the element of the screen shown with a command (its name on the screen's kind) and an argument (-1 any), or null
    private ScreenElement? Element(string command, int argument = -1)
    {
        var frame = _view.Screen;
        foreach (var e in frame.ElementSpan)
        {
            if (ScreenCommandNames.Of(frame.Kind, e.Command) == command && (argument < 0 || e.Argument == argument))
            {
                return e;
            }
        }
        return null;
    }

    // the arguments of the screen's elements with a command, in the screen's order
    private List<int> Arguments(string command)
    {
        var frame = _view.Screen;
        var found = new List<int>();
        foreach (var e in frame.ElementSpan)
        {
            if (ScreenCommandNames.Of(frame.Kind, e.Command) == command)
            {
                found.Add(e.Argument);
            }
        }
        return found;
    }

    // a click on the screen's element with a command, then quiet turns; a break when the screen has none
    private IEnumerable<FrameInput> Press(string command, int argument = -1, int quiet = 2)
    {
        // a screen builds its elements at its first turn: a few turns' wait for the element to show
        for (var n = 0; n < ShowTurns && Element(command, argument) is null; n++)
        {
            yield return Idle();
        }
        var e = Element(command, argument) ?? throw Break($"no element {command} {argument} on the {_view.Screen.Kind} screen ({_view.Screen.PictureSet})");
        foreach (var input in ClickAt((short)((e.Left + e.Right) / 2), (short)((e.Top + e.Bottom) / 2)))
        {
            yield return input;
        }
        for (var n = 0; n < quiet; n++)
        {
            yield return Idle();
        }
    }
}
