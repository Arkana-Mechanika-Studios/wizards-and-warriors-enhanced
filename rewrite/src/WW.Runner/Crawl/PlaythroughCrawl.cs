using System.Globalization;
using WW.Content.Saves;
using WW.Core.Composition;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Flow;
using WW.Runner.Playthrough;
using WW.Runner.Replay;
using WW.Runner.Screens;

namespace WW.Runner.Crawl;

/// <summary>
/// What a recording of the original's run of the playthrough gives back to the next script: the roster the party entered the world with (the save's adventure
/// archive), the generator's seed at the first world frame and each traced line's frame length, so that the product's walk is the original's from the gate on.
/// </summary>
/// <param name="Created">The roster as the inn's creations made it (the original's rolls: its creation's model draws from the generator as it is drawn,
/// which the product's cannot follow), from the inn's replay over the recording's screen trace; null where the recording has none.</param>
/// <param name="Roster">ROSTER.DAT as the original wrote it at the gate.</param>
/// <param name="GateSeed">The generator's seed as the party went through the gate (the screen trace's last line before the first world frame).</param>
/// <param name="FirstSeed">The seed of the trace's first line.</param>
/// <param name="FrameMs">Each line's frame length (the trace's <c>ms</c> column), by line number from 1.</param>
// new: the crawl's input from an earlier recording; no original counterpart
public sealed record PlaythroughOriginal(byte[]? Created, byte[] Roster, uint? GateSeed, uint FirstSeed, IReadOnlyDictionary<int, uint> FrameMs)
{
    /// <summary>Reads a recording folder: its saved game's adventure archive, its state trace and its screen trace.</summary>
    public static PlaythroughOriginal Read(IGameFiles files, byte[] save, string[] trace, IReadOnlyList<RecordedScreenTurn>? screens)
    {
        var roster = GameArchive.Parse(SaveFile.Parse(save).AdventureArchive!).Roster ?? throw new InvalidDataException("the save's adventure archive holds no roster");
        var head = trace[0].TrimStart('#').Split('\t');
        int seed = Array.IndexOf(head, "seed"), ms = Array.IndexOf(head, RecordedSession.FrameMsColumn);
        var rows = trace.Skip(1).Where(l => l.Length > 0).Select(l => l.Split('\t')).ToList();
        var frames = rows.ToDictionary(v => int.Parse(v[0], CultureInfo.InvariantCulture), v => uint.Parse(v[ms], CultureInfo.InvariantCulture));
        byte[]? created = null;
        uint? gateSeed = null;
        if (screens is not null)
        {
            gateSeed = screens.LastOrDefault(t => t.AfterFrame == 0) is { } last ? Convert.ToUInt32(last.Values["seed"], 16) : null;
            var made = InnReplay.Run([.. screens.Where(t => t.AfterFrame == 0)], CreationContent.Load(files)).Roster;
            RosterRules.ResetToInn(made);
            created = made.Bytes();
        }
        return new PlaythroughOriginal(created, roster, gateSeed, Convert.ToUInt32(rows[0][seed], 16), frames);
    }
}

/// <summary>
/// The playthrough written as an input script for the original, from the product's own
/// run of it: the scripted player's turns are played on the very input the script gives the original, as the replay reads it back (<see cref="SessionInput"/>:
/// a click is the cursor there for 300 ms and the button down for 100 ms, a key 100 ms, then a gap). On the screens each command waits game time, at least a
/// gap after the one before; in the world each command waits for the trace's frame count first (input.c's <c>world N</c>), so the original's level loads,
/// whose length the product cannot know, do not move it, and comes 30 ms after that frame's line, as the replay applies it to the next frame. A click on a
/// thing of the world lands where the original's view shows it (the scripted player's aim). With <see cref="PlaythroughOriginal"/> from an earlier recording
/// of the same steps, the party enters the world with the original's records and seed, and each frame has the original's length.
/// </summary>
// new: the playthrough's script generator, after WorldPlayer and CrawlPlayer; no original counterpart
public sealed class PlaythroughCrawl
{
    private const uint TurnMs = 45;
    private const int SettleMs = 300, PressMs = 100, KeyGapMs = 300, Lead = 15, StartMs = 6000, SameScreenGapMs = 600, MostTurns = 400_000;
    // a screen of the original may take its pictures in before it reads the pointer: a command on a screen new since the last one waits this long
    private const int NewScreenGapMs = 3000;
    // the click's settle and press in world frames: input.c's 300 ms and 100 ms at the oracle build's 45 ms a frame
    private const int SettleLines = 7, PressLines = 2;
    private readonly PlaythroughRun _run;
    private readonly PlaythroughOriginal? _original;
    private readonly List<RecordedCommand> _commands = [];
    private readonly SessionInput _input;
    private readonly List<string> _script = [];
    private readonly HashSet<int> _keys = [];
    private long _now, _written, _lastCommand = long.MinValue / 2, _lastLineAt;
    private int _lines, _anchored = -1, _pick = -1;
    private (ProgramStage Stage, ScreenKind Kind, int Elements) _lastScreen;
    private WalkWorld? _hooked;
    private FrameInput? _ahead;
    private uint _turn;
    private short _x, _y;

    private PlaythroughCrawl(IGameFiles files, uint seed, PlaythroughOriginal? original)
    {
        _run = new PlaythroughRun(files, seed);
        _original = original;
        _input = new SessionInput(_commands);
        _run.Script.Began = step =>
        {
            if (step == PlaythroughScript.PartyStep && _original?.Created is { } created)
            {
                _run.View.Town!.Roster.Restore(created);
            }
            if (step == PlaythroughScript.GateStep && _original is not null)
            {
                TakeTheOriginalsRoster();
                _run.View.NewGame!.GateSeed = _original.GateSeed;
            }
        };
    }

    /// <summary>
    /// The script, and the scripted player's log (each step and what it met, and the break that stopped it, if one did). With <paramref name="saveAtLine"/>
    /// the script stops once the trace has that many lines and saves the game into the first slot from the world (newgame_save.txt's clicks): the first
    /// recording, which gives <see cref="PlaythroughOriginal"/>.
    /// </summary>
    public static (IReadOnlyList<string> Script, IReadOnlyList<string> Log) Write(IGameFiles files, uint seed, PlaythroughOriginal? original = null, int? saveAtLine = null)
    {
        var crawl = new PlaythroughCrawl(files, seed, original);
        crawl._script.Add("# the playthrough: generated by WW.Host.Headless --crawl FILE --building Playthrough (rewrite/src/WW.Runner/Crawl/PlaythroughCrawl.cs)");
        var log = new List<string>();
        try
        {
            crawl.Play(saveAtLine ?? int.MaxValue);
        }
        catch (PlaythroughBreak stop)
        {
            log.Add($"BROKE: {stop.Message}");
            if (crawl.InWorld() && crawl._anchored != crawl._lines)
            {
                // the frames the product played after the last command (a stand the script ends in) played by the original too
                crawl._script.Add(string.Create(CultureInfo.InvariantCulture, $"world {crawl._lines}"));
            }
        }
        if (saveAtLine is not null)
        {
            // the keys held let go, then the save
            crawl.HoldKeys(WalkButtons.None);
            crawl._script.AddRange(SaveInTheWorld);
        }
        crawl.Wait(StartMs);
        crawl._script.Add("quit");
        return (crawl._script, [.. crawl._run.Script.Log, .. log]);
    }

    // the world's save option, the first slot, "pt" typed
    private static readonly IReadOnlyList<string> SaveInTheWorld =
    [
        "wait 1000", "click 82 458          # the save option", "wait 3000", "click 200 48           # the first slot", "wait 1500", "click 344 352          # save",
        "wait 2000", "key p", "wait 300", "key t", "wait 300", "key enter", "wait 4000", "click 119 352          # the save screen's exit", "wait 3000",
    ];

    // the scripted player's inputs, each turned into commands and the turns they take, to the end of the game (or the trace's line given)
    private void Play(int lastLine)
    {
        while (!_run.Script.Done && _run.Turns < MostTurns && _lines < lastLine)
        {
            var next = _ahead ?? _run.Script.Next();
            _ahead = null;
            Translate(next);
        }
    }

    // one input of the scripted player
    private void Translate(FrameInput i)
    {
        var world = InWorld();
        if (world)
        {
            HoldKeys((WalkButtons)i.PressedButtons & ~WalkButtons.Use);
        }
        if (i.Typed.Count > 0)
        {
            foreach (var code in i.Typed.ToArray())
            {
                TypeKey(code);
            }
            return;
        }
        var left = (i.Pointer & PointerButtons.LeftPressed) != 0;
        if (left || (i.Pointer & PointerButtons.RightPressed) != 0)
        {
            Click(i.MouseX, i.MouseY, right: !left, world);
            return;
        }
        if (world && ((WalkButtons)i.PressedButtons & WalkButtons.Use) != 0 && i.PickedObjectId >= 0)
        {
            // a click on a thing of the world: the cursor where the view shows it, the thing under it until the cursor leaves
            _pick = i.PickedObjectId;
            Click(i.MouseX, i.MouseY, right: false, world);
            Move(Neutral(), world);
            _pick = -1;
            return;
        }
        if (!world && (i.MouseX, i.MouseY) != (_x, _y))
        {
            // the pointer moved over a screen (a hover the scripted player reads): the cursor goes there
            Move((i.MouseX, i.MouseY), world);
        }
        Turn();
    }

    // the keys the scripted player holds in the world, as the default bindings give them (SessionInput's)
    private void HoldKeys(WalkButtons held)
    {
        foreach (var (button, key) in Bindings)
        {
            var down = (held & button) != 0;
            if (down != _keys.Contains(key))
            {
                var at = Due(world: true);
                Command(new RecordedCommand(at, down ? RecordedCommandKind.Down : RecordedCommandKind.Up, key, 0, 0), $"{(down ? "down" : "up")} 0x{key:X2}");
                if (down)
                {
                    _keys.Add(key);
                }
                else
                {
                    _keys.Remove(key);
                }
            }
        }
    }

    // the walking keys: up and down forward and back, left and right steps, keypad 4 and 6 the turns (KeyboardOptions_SetDefaults_'s, as SessionInput reads them)
    private static readonly IReadOnlyList<(WalkButtons Button, int Key)> Bindings =
    [
        (WalkButtons.Forward, 0x26), (WalkButtons.Back, 0x28), (WalkButtons.StepLeft, 0x25), (WalkButtons.StepRight, 0x27), (WalkButtons.TurnLeft, 0x64),
        (WalkButtons.TurnRight, 0x66),
    ];

    // a click (input.c's: the cursor there, 300 ms, the button down, 100 ms, up) or, where the scripted player holds the button on, the same with a longer press;
    // the turns played until the release has come in
    private void Click(short x, short y, bool right, bool world)
    {
        if (world && !right)
        {
            WorldClick(x, y);
            return;
        }
        // a hold: the scripted player's next inputs keep the button down (the hub's arrows); the first that does not is played after the click
        var held = 0;
        if (!world)
        {
            for (var next = _run.Script.Next(); ; next = _run.Script.Next())
            {
                if (_run.Script.Done || (next.Pointer & (PointerButtons.LeftHeld | PointerButtons.RightHeld)) == 0 || (next.Pointer & (PointerButtons.LeftPressed | PointerButtons.RightPressed)) != 0)
                {
                    _ahead = next;
                    break;
                }
                held++;
            }
        }
        var press = Math.Max(PressMs, (int)TurnMs * (held + 1));
        var at = Due(world);
        var button = right ? RecordedSession.RightButton : RecordedSession.LeftButton;
        _commands.Add(new RecordedCommand(at, RecordedCommandKind.Move, x, y, 0));
        _commands.Add(new RecordedCommand(at + SettleMs, RecordedCommandKind.Down, button, 0, 0));
        _commands.Add(new RecordedCommand(at + SettleMs + press, RecordedCommandKind.Up, button, 0, 0));
        if (press == PressMs)
        {
            Write(at, string.Create(CultureInfo.InvariantCulture, $"click {x} {y}{(right ? " right" : "")}"), at + SettleMs + PressMs);
        }
        else
        {
            Write(at, string.Create(CultureInfo.InvariantCulture, $"move {x} {y}"), at);
            Write(at + SettleMs, $"down {(right ? "right" : "left")}", at + SettleMs);
            Write(at + SettleMs + press, $"up {(right ? "right" : "left")}", at + SettleMs + press);
        }
        (_x, _y) = (x, y);
        _lastCommand = at;
        PlayUntil(at + SettleMs + press);
    }

    // a click in the world: the cursor there, the button down seven frames on (input.c's 300 ms), up two after (its 100 ms), each command waiting for its own
    // frame's line, so the frames' lengths do not move it; where the press opens a screen over the world (the save option) the release comes by time
    private void WorldClick(short x, short y)
    {
        Command(new RecordedCommand(Due(world: true), RecordedCommandKind.Move, x, y, 0), string.Create(CultureInfo.InvariantCulture, $"move {x} {y}"));
        (_x, _y) = (x, y);
        PlayLines(SettleLines);
        var down = Due(InWorld(), gap: false);
        Command(new RecordedCommand(down, RecordedCommandKind.Down, RecordedSession.LeftButton, 0, 0), "down left");
        PlayLines(PressLines);
        if (!InWorld())
        {
            PlayUntil(down + PressMs);
        }
        var up = Due(InWorld(), gap: false);
        Command(new RecordedCommand(up, RecordedCommandKind.Up, RecordedSession.LeftButton, 0, 0), "up left");
        _lastCommand = up;
        Turn();
    }

    // turns until the trace has as many more lines (world frames), or a screen comes over the world
    private void PlayLines(int lines)
    {
        var until = _lines + lines;
        while (_lines < until && InWorld())
        {
            Turn();
        }
    }

    // a key typed on a screen (input.c's key: down, 100 ms, up), then the gap
    private void TypeKey(byte code)
    {
        var at = Due(world: false);
        var key = code switch { 13 => 0x0D, 8 => 0x08, 27 => 0x1B, 32 => 0x20, _ => char.ToUpperInvariant((char)code) };
        var name = code switch { 13 => "enter", 8 => "back", 27 => "esc", 32 => "space", _ => ((char)code).ToString() };
        _commands.Add(new RecordedCommand(at, RecordedCommandKind.Down, key, 0, 0));
        _commands.Add(new RecordedCommand(at + PressMs, RecordedCommandKind.Up, key, 0, 0));
        Write(at, $"key {name}", at + PressMs);
        _lastCommand = at;
        PlayUntil(at + PressMs + KeyGapMs);
    }

    // the cursor moved
    private void Move((short X, short Y) to, bool world)
    {
        var at = Due(world, gap: false);
        _commands.Add(new RecordedCommand(at, RecordedCommandKind.Move, to.X, to.Y, 0));
        Write(at, string.Create(CultureInfo.InvariantCulture, $"move {to.X} {to.Y}"), at);
        (_x, _y) = to;
        Turn();
    }

    // one command at its time, written
    private void Command(RecordedCommand c, string line)
    {
        _commands.Add(c);
        Write(c.AtMs, line, c.AtMs);
    }

    // the time a command comes: in the world 30 ms after the last line (the script waits for that line first); on a screen, the gap after the last command
    // played out as quiet turns first
    private long Due(bool world, bool gap = true)
    {
        if (world)
        {
            if (_anchored != _lines)
            {
                _script.Add(string.Create(CultureInfo.InvariantCulture, $"world {_lines}"));
                _anchored = _lines;
                _written = _lastLineAt;
            }
            return Math.Max(_now - Lead, _written);
        }
        var screen = (_run.Flow.Stage, _run.View.Screen.Kind, Elements());
        var least = _lastCommand + (screen == _lastScreen ? SameScreenGapMs : NewScreenGapMs);
        _lastScreen = screen;
        while (gap && _now - Lead < Math.Max(least, StartMs))
        {
            Turn();
        }
        return Math.Max(_now - Lead, _written);
    }

    // a script line at its time: the wait from the last one first
    private void Write(long at, string line, long reached)
    {
        if (at > _written)
        {
            _script.Add(string.Create(CultureInfo.InvariantCulture, $"wait {at - _written}"));
        }
        _script.Add(line);
        _written = Math.Max(_written, reached);
    }

    // a closing wait
    private void Wait(int ms)
    {
        _script.Add(string.Create(CultureInfo.InvariantCulture, $"wait {ms}"));
    }

    // turns until every command up to a time has come in
    private void PlayUntil(long at)
    {
        while (_now <= at)
        {
            Turn();
        }
    }

    // one turn of the product on the commands come in by now; in the world the thing under the cursor is the scripted player's aim
    private void Turn()
    {
        Hook();
        var world = InWorld();
        var ms = world && _original?.FrameMs.TryGetValue(_lines + 1, out var traced) == true ? traced : TurnMs;
        // the keys come in as the screens read them (the replay gives them from the trace's key lines; SessionInput keeps them apart)
        var input = _input.For((int)++_turn, ms, _now);
        input = input with { Typed = _input.Typed };
        if (world)
        {
            input = input with { PressedButtons = (ushort)(input.PressedButtons & ~(ushort)WalkButtons.Use), PickedObjectId = _pick };
        }
        _run.Play(input);
        _now += TurnMs;
    }

    // the walk's world, hooked where the trace takes its line; a new world (a level loaded, a game loaded) comes after a load, whose game time lets every
    // command given before it come in
    private void Hook()
    {
        if (_run.View.Walk?.World is not { } world || ReferenceEquals(world, _hooked))
        {
            return;
        }
        if (_hooked is null && _original is not null)
        {
            world.ReseedFromRecording(_original.FirstSeed);
        }
        _hooked = world;
        var before = world.FrameStarting;
        world.FrameStarting = () =>
        {
            before?.Invoke();
            _lines++;
            _lastLineAt = _now;
        };
        _now = Math.Max(_now, _commands.Count == 0 ? 0 : _commands.Max(c => c.AtMs) + 1);
    }

    // the elements the screen in front shows, as one number (a new screen, or a changed one, has other elements)
    private int Elements()
    {
        var hash = new HashCode();
        foreach (var e in _run.View.Screen.ElementSpan)
        {
            hash.Add((e.Command, e.Argument, e.Left, e.Top));
        }
        return hash.ToHashCode();
    }

    // the world's main screen is in front (no 2D screen over it)
    private bool InWorld() => _run.Flow.Stage == ProgramStage.Walk && _run.View.Screen.Kind == ScreenKind.None && _run.View.Walk is { SaveLoad: null, Question: null };

    // a place on the world's screen outside the view and every element of its interface, where the cursor rests between the clicks on things
    private (short X, short Y) Neutral()
    {
        var elements = _run.View.Walk!.Interface.Screen.Layout.Elements;
        for (short y = 476; y > 374; y -= 4)
        {
            for (short x = 4; x < 636; x += 4)
            {
                if (!elements.Any(e => e.Command != 0 && x >= e.Area.Left && x < e.Area.Right && y >= e.Area.Top && y < e.Area.Bottom))
                {
                    return (x, y);
                }
            }
        }
        return (4, 476);
    }

    // the original's roster as the party enters the world: the town's records read again from it
    private void TakeTheOriginalsRoster()
    {
        var town = _run.View.Town ?? throw new InvalidOperationException("no town at the gate");
        town.Roster.Restore(_original!.Roster);
        var party = town.Party;
        foreach (var member in Enumerable.Range(0, TownParty.Size).Where(m => party.Records[m] is not null))
        {
            var name = party.Records[member]!.NameText;
            var slot = RosterRules.Listed(town.Roster).First(s => town.Roster.Read(s).NameText == name);
            party.Records[member] = town.Roster.Read(slot);
        }
    }
}
