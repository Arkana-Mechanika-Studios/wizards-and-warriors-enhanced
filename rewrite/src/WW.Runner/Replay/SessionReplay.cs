using System.Globalization;
using System.Text;
using WW.Content.Replay;
using WW.Content.Saves;
using WW.Core;
using WW.Runner.Assets;
using WW.HostApi;
using WW.Runner.Walk;
using WW.Core.Screens;
using WW.Runner.Screens;

namespace WW.Runner.Replay;

/// <summary>How one column fared: the frames it held from the start, its first differing frame and what differed there.</summary>
/// <param name="Column">The trace's column name.</param>
/// <param name="Held">Frames equal from the first one on, up to the first difference.</param>
/// <param name="FirstDifference">The first frame that differs, or null if none did.</param>
/// <param name="Original">The original's value at that frame.</param>
/// <param name="Product">The product's value there.</param>
/// <param name="Diagnosis">What differs, in words, where the replay can say it.</param>
// new: the replay's result per column
public sealed record ColumnResult(string Column, int Held, int? FirstDifference, string Original, string Product, string Diagnosis);

/// <summary>
/// The product's own game replaying the user's session: <see cref="WalkGame"/> from the save the session was recorded from, fed the recorded
/// input and frame times, its state read at the trace's point of each frame and compared, column by column, with the original's state trace.
/// </summary>
// new: the replay; lockstep acceptance 1 of the project's design notes for the product itself
public sealed partial class SessionReplay
{
    /// <summary>
    /// The milliseconds of a frame the trace has no length for: the first after a load. RECORDED SEAM "first frame's length": 42 is the one length that holds the <c>clk</c>
    /// column from frame 1 to the first reload (the oracle build's frame step is 45 ms; the load's own frame is shorter); replay.md section 3.
    /// </summary>
    public const uint FirstFrameMs = 42;

    // a pause longer than this between two traced frames is a screen or a load (frames are 44 to 49 ms apart otherwise)
    private const uint PauseMs = 1000;

    private readonly RecordedSession _session;
    private readonly WalkStart _start;
    private readonly TownGame? _home;
    private readonly byte[]? _creatureRecords;
    private readonly IReadOnlyList<byte>[] _members = new IReadOnlyList<byte>[6];
    private readonly SessionInput _input;
    private readonly int[] _recordedIndex;
    private readonly int _tgt, _seed, _clk, _frameMs;
    private readonly ILookup<int, RecordedScreenTurn> _screenTurns;
    private readonly Dictionary<int, RecordedScreenTurn> _worldTurns;
    private readonly InterfaceComparison _worldComparison = new(InterfaceComparison.WorldParts);
    private readonly InterfaceComparison _sheetComparison = new(InterfaceComparison.SheetParts);
    private readonly Dictionary<int, RecordedScreenTurn> _bookTurns;
    private readonly ScreenComparison _townComparison = new();
    private int _townTurns, _townPointerEqual;
    private WalkGame _game = null!;
    private OriginalColumns _columns = null!;
    private string[]? _read;

    /// <summary>
    /// With creature records given (a dump of the original's frame 1): the mapped fields of the product's creatures that differ from them at the first
    /// line, slot by slot.
    /// </summary>
    public List<(int Slot, string Field, uint Original, uint Product)> FirstLineDifferences { get; } = [];

    /// <summary>The original's mouse motion: the recorded seam <c>GetMouseDelta_</c> answers from; null: no motion.</summary>
    public RecordedMouse? Mouse { get; set; }

    // the line the next motions came after, and how many of them were read
    private int _mouseLine, _mouseRead;

    /// <summary>The recorded seams this replay feeds from the recording, each with how many times it fed a value.</summary>
    public SortedDictionary<string, int> Seams { get; } = [];

    /// <summary>The game the replay drives (for a diagnosis that reads its state).</summary>
    public WalkGame Game => _game;

    /// <summary>The column results so far.</summary>
    public IReadOnlyList<ColumnResult> Results => _results;

    /// <summary>The frames played.</summary>
    public int Played { get; private set; }

    /// <summary>The sound cues of each world frame played, by the trace's frame number (compared with the original's sound trace).</summary>
    public List<(int Frame, WW.Core.Sound.SoundCue Cue)> SoundLog { get; } = [];

    /// <summary>Input the walk dropped, by kind.</summary>
    public SortedDictionary<string, (int Count, int FirstFrame)> DroppedInput => _input.Dropped;

    /// <summary>Per column, the frames whose value equals the original's, wherever they are (a column can come back after a reload).</summary>
    public IReadOnlyDictionary<string, int> EqualFrames => _equal;

    private readonly List<ColumnResult> _results = [];
    private readonly Dictionary<string, int> _equal = [];

    /// <summary>The replay of a session from the save's bytes over the game's files: what a host calls (it hands in the files, the runner reads them).</summary>
    /// <param name="session">The recording.</param>
    /// <param name="save">The save the session started from.</param>
    /// <param name="files">The game's files.</param>
    /// <param name="creatureRecords">Raw creature records for the <c>mon</c> column, or null.</param>
    /// <param name="screenTurns">The session's screen trace (the town hub's turns), or null: a screen is then a pause.</param>
    /// <param name="saves">The save folder the session's game reads and writes, or null.</param>
    public static SessionReplay FromSave(RecordedSession session, ReadOnlyMemory<byte> save, IGameFiles files, byte[]? creatureRecords,
        IReadOnlyList<RecordedScreenTurn>? screenTurns = null, ISaveFolder? saves = null)
    {
        var parsed = SaveGameReader.Parse(save);
        return new SessionReplay(session, parsed, LevelLoader.Load(parsed, files) with { SaveBytes = save }, creatureRecords, screenTurns) { SaveFolder = saves };
    }

    /// <summary>
    /// The screen replay: every visit of the town's hub in the screen trace, played through the hub's rules and the original's layout
    /// from the pointer each turn read. Empty without a screen trace or without the town's files.
    /// </summary>
    public IReadOnlyList<TownVisitResult> ReplayTownVisits() => _start.Town is { } town && _screenTurns.Count > 0
        ? TownVisitReplay.Run([.. _screenTurns.SelectMany(g => g).OrderBy(t => t.Turn)], town, [.. (_start.Game.Texts?.MemberNames ?? []).Select(n => n ?? "")])
        : [];

    /// <summary>The hub's turns the replay played through the product's own game (the visits the walk reached), compared as the screen replay compares.</summary>
    public IReadOnlyList<ScreenPartResult> TownResults => _townComparison.Results;

    /// <summary>How many hub turns the product's game played, and on how many the script's pointer was the one the original's turn read.</summary>
    public (int Turns, int PointerEqual) TownTurns => (_townTurns, _townPointerEqual);

    /// <summary>Builds the replay over a session and the walk's start from the session's save.</summary>
    /// <param name="session">The recording.</param> <param name="save">The save the session started from.</param>
    /// <param name="start">The walk's start, loaded from <paramref name="save"/>.</param>
    /// <param name="creatureRecords">Raw creature records to lay the C#'s fields over for the <c>mon</c> column, or null (replay.md section 4).</param>
    /// <param name="screenTurns">The session's screen trace, or null.</param>
    /// <param name="home">The town the walk goes back to (its roster the save's archive's, or a new game's town); null: the hub's stand-in party.</param>
    /// <param name="gate">A new game's walk: the place of the town's gate the party came through (the walk then starts at the gate's entry, its seed the
    /// first line's); null: the walk from the save's own place.</param>
    /// <param name="worldBefore">The world the program played before the recording's first line (a load from the main menu after a quit goes on from its
    /// globals: <see cref="WW.Core.Composition.WalkWorld.KeepAcrossTheLoad"/>); null: the program's first walk.</param>
    /// <param name="rules">The rules played: null, Classic; a recording of a fault fixed in both modes gives Classic with that fix off (8.19b-ships).</param>
    public SessionReplay(RecordedSession session, SaveGame save, WalkStart start, byte[]? creatureRecords, IReadOnlyList<RecordedScreenTurn>? screenTurns = null,
        TownGame? home = null, EntryPlace? gate = null, WW.Core.Composition.WalkWorld? worldBefore = null, WW.Core.RuleSets.GameRules? rules = null)
    {
        (_home, _worldBefore) = (home, worldBefore);
        (_gate, _gateSeed) = (gate, GateSeed(gate, screenTurns));
        _screenTurns = (screenTurns ?? []).Where(t => t.Hook == RecordedScreens.TownHub).ToLookup(t => t.AfterFrame);
        // the world screen's input lines, one a world frame (the interface's half of MovementLoop_ after it)
        // the sheet's books' input lines, one a status frame (the book's turn after the world frame behind it)
        _bookTurns = (screenTurns ?? []).Where(t => t.Hook is >= RecordedScreens.FirstBook and < TalkHook or JournalHook or MapHook).GroupBy(t => t.AfterFrame)
            .ToDictionary(g => g.Key, g => g.First());
        // the talk's input lines are the world loop's of their frames; the requests' and the save/load screen's come between world frames
        _worldTurns = (screenTurns ?? []).Where(t => t.Hook is RecordedScreens.World or TalkHook).GroupBy(t => t.AfterFrame).ToDictionary(g => g.Key, g => g.First());
        ReadScreens3(screenTurns);
        _session = session;
        _start = start with { Game = start.Game with { GameRules = rules ?? WW.Core.RuleSets.GameRules.Classic } };   // the original's recording plays the original's rules
        _creatureRecords = creatureRecords;
        _tgt = session.ColumnIndex("tgt");
        _frameMs = session.ColumnIndex(RecordedSession.FrameMsColumn);
        _seed = session.ColumnIndex("seed");
        _clk = session.ColumnIndex("clk");
        for (var i = 0; i < _members.Length; i++)
        {
            _members[i] = save.Members.FirstOrDefault(m => m.Slot == i)?.Record ?? [];
        }
        if (creatureRecords is not null)
        {
            Count("creature record bytes no C# type holds (mon)");
        }
        _input = new SessionInput(session.Commands);
        _recordedIndex = [.. OriginalColumns.Computed.Select(session.ColumnIndex)];
        StartAt(0);
    }

    // reads the columns of a world where the trace writes its line
    private void Hook(WW.Core.Composition.WalkWorld world)
    {
        _columns = new OriginalColumns(world, _members, _creatureRecords);
        world.MouseMotion = Motion;
        // each level of the original's single play starts turn-based (InitSpoke_), as the session's did; the walk starts in real time. The clocks a
        // save restored are kept as they are: InitSpoke_ stores the globals, it rescales nothing
        world.StartTurnBased();
        // the reference was recorded with the sound off (baseline.json: run_port.py --oracle, "sound off"), so no speech starts
        world.SoundOff = true;
        world.FrameStarting = () =>
        {
            _read = _columns.Read();
            _mouseLine = Played + 1;
            _mouseRead = 0;
            if (Played == 0 && _creatureRecords is { } dump && FirstLineDifferences.Count == 0)
            {
                FirstLineDifferences.AddRange(_columns.FieldDifferences(dump));
            }
            CompareWithDumps(Played + 1);
        };
    }

    // the town's hub runs between two world frames. Each recorded turn of the visit after world frame `after` is one frame of the product's
    // game; the hub's state after it is compared with the turn's line.
    // RECORDED SEAM "screen pointer": the cursor and buttons are the ones the original's turn read (the screen trace's), not the script's. The script holds what
    // the devices sent; the original makes its cursor from that in its mouse timer (mousetim.c: platform code the product replaces), a few pixels and a turn or
    // two away from the script's own positions (the summary says on how many turns the two agree). The script's commands are still consumed by time.
    private void PlayTown(int after)
    {
        // the requests' and the save/load screen's lines in their order with the hub's
        foreach (var turn in _screenTurns[after].Concat(_requestTurns[after]).OrderBy(t => t.Turn))
        {
            if (turn.Hook != RecordedScreens.TownHub)
            {
                PlayRequestLine(after, turn);
                continue;
            }
            if (_game.Town is not { } town || _game.SaveLoad is not null)
            {
                continue;
            }
            var input = _input.For(after, uint.Parse(turn.Values["ms"], CultureInfo.InvariantCulture), turn.TimeMs);
            var recorded = turn.Pointer;
            _townPointerEqual += input.MouseX == recorded.X && input.MouseY == recorded.Y && (byte)input.Pointer == (byte)recorded.Buttons ? 1 : 0;
            input = input with { MouseX = (short)recorded.X, MouseY = (short)recorded.Y, Pointer = (PointerButtons)(byte)recorded.Buttons, HotKey = WalkHotKey.None };
            Count("screen pointer (the cursor and buttons a screen's turn read, from the screen trace)");
            _game.Frame(input);
            _townComparison.Add(town.Hub, turn);
            _townTurns++;
        }
    }

    // the world screen's interface after the world frame, compared where the original's line has it (the layout registered, the input read).
    // RECORDED SEAM "screen pointer" (as the hub's): the cursor and buttons are the ones the original's turn read; the script's left button is then not a click
    // of its own (the turn's buttons say whether it clicked).
    // RECORDED SEAM "steered member": a click on a member in the 3D view steers it (ProcessAction_'s selection, not ported): where the original's turn has
    // another steered member than the product's, the product takes the line's
    private FrameInput WorldTurn(FrameInput input, RecordedScreenTurn turn)
    {
        var ui = _game.Interface.Screen;
        var recorded = turn.Pointer;
        Count("screen pointer (the cursor and buttons a screen's turn read, from the screen trace)");
        ui.InputRead = () =>
        {
            _worldComparison.Add(InterfaceComparison.Signed(ui.LastPick.Field, ui.LastPointer), ui.Layout, ui.Steered, _game.World.ReadyModes, turn);
            var steered = turn.Number("aop");
            if (ui.Steered != steered)
            {
                ui.Steered = steered;
                // the selection steers the world too (SetPCAOP_'s world half)
                _game.World.SetSteered(steered);
                Count("steered member (a click on a member in the 3D view, ProcessAction_'s selection: not ported)");
            }
            ui.InputRead = null;
        };
        return input with
        {
            PressedButtons = (ushort)(input.PressedButtons & ~(ushort)WalkButtons.Use),
            MouseX = (short)recorded.X,
            MouseY = (short)recorded.Y,
            Pointer = (PointerButtons)(byte)recorded.Buttons,
        };
    }

    private const int StatusFrameHook = 1;

    // a frame of the status screen: the world frame behind the sheet and the book's turn, compared with the book's input line.
    // RECORDED SEAM "sheet opened": where the session's sheet was opened by a path the product does not have, it is opened at the line's book and member.
    // RECORDED SEAM "screen's world frame": a screen not ported (the save screen, the options) ran the status frame once: the product plays a bare status frame.
    private void StatusFrame(RecordedFrame line, FrameInput input)
    {
        // the save screen's first turn runs this status frame
        if (PlaysSaveScreenFrame(line.Number))
        {
            return;
        }
        _bookTurns.TryGetValue(line.Number, out var turn);
        if (_game.Sheet is null)
        {
            if (turn is null || BookOf(turn) is not { } book)
            {
                Count("screen's world frame (a screen not ported ran the status frame: the save screen, the options)");
                _game.ScreenWorldFrame(input with { PressedButtons = 0, Pointer = 0 });
                PumpScreenPause(line, input.ElapsedMilliseconds);
                return;
            }
            _game.OpenSheet(turn.Number("ui", 1), book);
            Count("sheet opened from the trace (by a path not ported)");
        }
        var pointer = turn?.Pointer ?? default;
        if (turn is not null)
        {
            Count("screen pointer (the cursor and buttons a screen's turn read, from the screen trace)");
        }
        var sheet = _game.Sheet!.Sheet;
        var before = sheet.Current;
        var ready = _game.World.ReadyModes.ToArray();
        // the map book's note reads the keys the script typed (its key reads have no trace line)
        var typed = sheet.Current is MapBook ? _input.Typed : default;
        _game.Frame(input with { PressedButtons = 0, MouseX = (short)pointer.X, MouseY = (short)pointer.Y, Pointer = (PointerButtons)(byte)pointer.Buttons, Typed = typed });
        if (turn is not null)
        {
            var inventory = before as InventoryBook;
            string[] mine =
            [
                InterfaceComparison.Signed(before.LastPick.Field, pointer).ToString(CultureInfo.InvariantCulture), InterfaceComparison.Fields(before.Layout),
                before.Member.ToString(CultureInfo.InvariantCulture), string.Join(",", ready), inventory is null ? "-" : HeldBefore,
                ((int)before.Book).ToString(CultureInfo.InvariantCulture),
            ];
            string[] theirs =
            [
                turn.Values["mouse"], turn.Values["fields"], turn.Number("ui", 1).ToString(CultureInfo.InvariantCulture), turn.Values["rdy"],
                inventory is null ? "-" : turn.Number("ui", 2) < 0 ? "-1" : $"{turn.Number("ui", 2)},{turn.Values["ui"].Split(',')[3]}",
                ((int)(BookOf(turn) ?? SheetBook.None)).ToString(CultureInfo.InvariantCulture),
            ];
            _sheetComparison.Add(mine, theirs, turn);
        }
        HeldBefore = _game.Sheet?.Sheet.Current is InventoryBook now ? HeldText(now) : "-1";
    }

    // the held item as the inventory had it when the next turn read its input (the trace's line is written there); with nothing held only the slot (the
    // original's selectInvItem keeps the last item's bytes, which nothing reads)
    private string HeldBefore { get; set; } = "-1";

    // the held slot and the held item's first 8 bytes as the trace writes them: two little-endian dwords in hex (the kind and condition words; the flags'
    // two bytes and the charges' low word)
    private static string HeldText(InventoryBook book)
    {
        if (book.HeldSlot < 0)
        {
            return "-1";
        }
        var item = book.Held;
        var first = (uint)(ushort)item.Id | (uint)(ushort)item.Condition << 16;
        var second = (uint)item.Flags | (uint)item.FlagsHigh << 8 | (uint)(ushort)item.Charges << 16;
        return $"{book.HeldSlot},{first:x8}{second:x8}";
    }

    /// <summary>The sheet's books over the status frames the replay played, compared with the original's input lines.</summary>
    public IReadOnlyList<ScreenPartResult> SheetResults => _sheetComparison.Results;

    /// <summary>How many book turns were compared.</summary>
    public int SheetTurns => _sheetComparison.Turns;

    /// <summary>The world screen's interface over the turns the replay played, compared with the original's input lines.</summary>
    public IReadOnlyList<ScreenPartResult> WorldResults => _worldComparison.Results;

    /// <summary>How many world turns were compared.</summary>
    public int WorldTurns => _worldComparison.Turns;

    // RECORDED SEAM "reload": after a pause, the original's clock stands at the save's again: the user loaded the save from the menus, which the walk does not have
    private bool Reloads(int n) =>
        n > 0 && _session.Frames[n].TimeMs - _session.Frames[n - 1].TimeMs > PauseMs && _session.Frames[n].Values[_clk] == _session.Frames[0].Values[_clk];

    private void Count(string seam) => Seams[seam] = Seams.GetValueOrDefault(seam) + 1;

    // the platform's mouse motion: the original's next answer after the line; a read beyond them answers none and is counted
    private (int X, int Y) Motion()
    {
        if (Mouse is null)
        {
            return (0, 0);
        }
        var recorded = Mouse.After(_mouseLine);
        if (_mouseRead >= recorded.Count)
        {
            Count("mouse motion read beyond the recording's (answered 0)");
            return (0, 0);
        }
        Count("mouse motion (GetMouseDelta_, the platform's: from the trace's baseline-mouse.tsv)");
        return recorded[_mouseRead++];
    }

    /// <summary>How many random numbers the walk's start draws (the NPCs' load scripts): the start seed is the line's stepped back by as many.</summary>
    public IReadOnlyList<int> StartDraws => _startDraws;

    private readonly List<int> _startDraws = [];

    private const int SeedAttempts = 4;
    private const uint InverseMultiplier = 0x150720C5;   // GameRandom's multiplier 0x1DF5E0D times this is 1 modulo 2^32

    // the seed a load must start from to end at the recorded seed: the recorded one taken back by the load's draws, tried again while the load ends elsewhere (its draws
    // depend on the seed: the NPCs' inventories); with the draws counted (0 when the first try ended there)
    // C: more than one seed can lead there (the inventories draw a different number from each); the first found is taken, which need not be the original's
    private static (uint Seed, int Draws) SeedLeadingTo(uint recorded, Func<uint, uint> load)
    {
        var seed = recorded;
        var counted = 0;
        for (var attempt = 0; attempt < SeedAttempts; attempt++)
        {
            var after = load(seed);
            if (after == recorded || Draws($"{seed:x8}", $"{after:x8}") is not { } draws)
            {
                break;
            }
            counted = draws;
            seed = StepBack(recorded, draws);
        }
        return (seed, counted);
    }

    // the seed the generator held draws steps before (its multiplier is odd, so each step can be taken back)
    private static uint StepBack(uint seed, int draws)
    {
        for (var i = 0; i < draws; i++)
        {
            seed = unchecked(seed * InverseMultiplier);
        }
        return seed;
    }

    /// <summary>The column computer, for a diagnosis.</summary>
    public OriginalColumns Columns => _columns;

    // RECORDED SEAM "pick": what the original's picture had under the cursor in the frame (gTargetId as CheckTarget_ left it: the next line's tgt).
    // before a screen the next line comes after the screen, which cleared the target; the frame's pick is then the line's own (what the
    // frame before left under the cursor), the best the trace has: with it the click that opens the town reaches its switch.
    private uint Pick(uint frame)
    {
        Count("pick (gTargetId from the next line)");
        if (frame >= _session.Frames.Count)
        {
            return 0;
        }
        var next = _session.Frames[(int)frame];
        // only where the session's screen trace has the screen's turns: without them the screen stays a pause
        var line = frame > 0 && _screenTurns.Contains((int)frame) && next.TimeMs - _session.Frames[(int)frame - 1].TimeMs > PauseMs ? _session.Frames[(int)frame - 1] : next;
        return Convert.ToUInt32(line.Values[_tgt], 16);
    }

    // a frame's length from the trace's times, for a trace without the ms column: the first after a load and the one after a screen are recorded seams
    // HARNESS: the times are read at the hook, not where GetFrameRate_ms_ measures g_frameMS, so the lengths are right in sum only
    private uint TimedLength(int n, bool reload)
    {
        if (n == 0 || reload)
        {
            Count("first frame's length (42 ms, from the clk column)");
            return FirstFrameMs;
        }
        var ms = _session.Frames[n].TimeMs - _session.Frames[n - 1].TimeMs;
        if (ms <= PauseMs)
        {
            return ms;
        }
        // RECORDED SEAM "pause's length": a screen held the world (no line for seconds); the original's clock shows that none of that time reached it
        Count("frame after a screen's pause (0 ms, from the clk column)");
        return 0;
    }

    /// <summary>
    /// Plays up to <paramref name="frames"/> frames, comparing each. Stops early once every column has differed (<paramref name="stopWhenAllDiffer"/>).
    /// </summary>
    public IReadOnlyList<ColumnResult> Run(int frames, bool stopWhenAllDiffer = true)
    {
        var (held, first) = (new int[OriginalColumns.Computed.Count], new int?[OriginalColumns.Computed.Count]);
        var at = new (string Original, string Product, string Diagnosis)[held.Length];
        var count = Math.Min(frames, _session.Frames.Count);
        for (var n = 0; n < count; n++)
        {
            var line = _session.Frames[n];
            var reload = Reloads(n);
            PlayTown(n);
            if (_game.Town is not null)
            {
                // RECORDED SEAM "screen left unplayed": the product is in the town's hub and the session has no (more) recorded turns for it, or the visit ended in a
                // screen the product does not have (the load screen before a reload): the hub is left and the world goes on as it stood
                _game.SkipTown();
                Count("screen left unplayed (no screen trace for the visit, or it ended in a screen not ported)");
            }
            if (reload && _loadedByProduct)
            {
                // the product loaded the save itself through the hub's load option and the load screen, drawing as the original's load does: no seam
                _loadedByProduct = false;
            }
            else if (reload)
            {
                Count("reload (the save loaded again from the menus)");
                StartAt(n);
            }
            // a trace with the ms column (g_frameMS at the line, trace.c D6PLAT_TRACE_MS) gives each frame's length exactly, no seam
            var ms = _frameMs >= 0 ? uint.Parse(line.Values[_frameMs], CultureInfo.InvariantCulture) : TimedLength(n, reload);
            _read = null;
            var input = WithRecordedCursor(_input.For(line.Number, ms, line.TimeMs), line.Number);
            if (line.Hook == StatusFrameHook && _game.Town is null)
            {
                StatusFrame(line, input);
            }
            else
            {
                if (_game.Sheet is not null)
                {
                    // RECORDED SEAM "sheet closed": the session's status frames ended in a book the product does not have (the journal, the map)
                    _game.CloseSheet();
                    Count("sheet closed where the trace's status frames end (a book not ported: the journal, the map)");
                }
                if (_worldTurns.TryGetValue(line.Number, out var worldTurn) && _game.Town is null)
                {
                    input = WorldTurn(input, worldTurn);
                    if (worldTurn.Hook == TalkHook)
                    {
                        input = TalkTurn(input, worldTurn);
                    }
                }
                LastOutput = _game.Frame(input);
            }
            LogSoundAndMusic(line.Number);
            Played = n + 1;
            var mine = _read ?? throw new InvalidOperationException($"frame {line.Number}: the world frame did not reach the trace's point");
            LinePlayed?.Invoke(line.Number, mine);
            for (var c = 0; c < held.Length; c++)
            {
                var theirs = line.Values[_recordedIndex[c]];
                if (mine[c] == theirs)
                {
                    _equal[OriginalColumns.Computed[c]] = _equal.GetValueOrDefault(OriginalColumns.Computed[c]) + 1;
                }
                if (first[c] is not null || mine[c] == theirs)
                {
                    held[c] += first[c] is null ? 1 : 0;
                    continue;
                }
                first[c] = line.Number;
                at[c] = (theirs, mine[c], Diagnose(OriginalColumns.Computed[c], n, theirs, mine[c]));
            }
            if (stopWhenAllDiffer && first.All(f => f is not null))
            {
                break;
            }
        }
        _results.Clear();
        for (var c = 0; c < held.Length; c++)
        {
            _results.Add(new ColumnResult(OriginalColumns.Computed[c], held[c], first[c], at[c].Original ?? "", at[c].Product ?? "", at[c].Diagnosis ?? ""));
        }
        return _results;
    }

    // what the replay can say about a column's first difference without the per-call stream
    private string Diagnose(string column, int n, string theirs, string mine)
    {
        var world = _game.World;
        switch (column)
        {
            case "seed":
            {
                // the generator is one LCG: count the draws from the last equal seed to each side's
                var before = n == 0 ? mine : _session.Frames[n - 1].Values[_seed];
                var originalDraws = Draws(before, theirs);
                var productDraws = Draws(before, mine);
                return $"from frame {n}'s seed {before}: the original drew {Text(originalDraws)} random numbers in this frame, the product {Text(productDraws)}";
            }
            case "nmon":
                return $"creatures in the table: original {theirs}, product {mine}";
            case "clk":
                return $"product clock {world.Simulation.Clock.Hhmm:0000} hhmm, {world.Simulation.Clock.Seconds} s, speed {world.Simulation.Clock.Speed}; the original's: {ClockOf(theirs)}";
            case "rdy":
                return $"product ready modes {string.Join(",", world.ReadyModes)}";
            case "cam":
                return string.Create(CultureInfo.InvariantCulture, $"product camera at {world.Camera.Position.X:R},{world.Camera.Position.Y:R},{world.Camera.Position.Z:R}, angles {world.Camera.Angles.X:R},{world.Camera.Angles.Y:R},{world.Camera.Angles.Z:R}");
            case "tgt":
                return $"product target {world.Simulation.Target:x8}";
            default:
                return "";
        }
    }

    private static string Text(int? draws) => draws is { } d ? d.ToString(CultureInfo.InvariantCulture) : "more than 100,000 (or no)";

    // how many steps of Random_ lead from one seed to the other (null: not within 100,000)
    private static int? Draws(string fromHex, string toHex)
    {
        var random = new GameRandom(Convert.ToUInt32(fromHex, 16));
        var to = Convert.ToUInt32(toHex, 16);
        for (var steps = 0; steps <= 100_000; steps++)
        {
            if (random.Seed == to)
            {
                return steps;
            }
            random.Next(1);
        }
        return null;
    }

    // the original's clock column decoded by trying the seconds near the product's (the column is a hash)
    private string ClockOf(string hex)
    {
        var want = Convert.ToUInt32(hex, 16);
        var clock = _game.World.Simulation.Clock;
        for (var d = -200; d <= 200; d++)
        {
            var seconds = (uint)(clock.Seconds + d);
            var hhmm = seconds / 3600 % 24 * 100 + seconds / 60 % 60;
            if (OriginalColumns.ClockHash(hhmm, seconds, clock.Speed) == want)
            {
                return $"{seconds} s ({(d >= 0 ? "+" : "")}{d})";
            }
        }
        return "not within 200 s of the product's at the same speed";
    }

    /// <summary>The summary the host prints: per column, the frames held and the first difference; the recorded seams; the input dropped.</summary>
    public string Summary()
    {
        var text = new StringBuilder();
        text.AppendLine($"replay: {Played} frames played of {_session.Frames.Count} recorded");
        text.AppendLine($"the walk's starts drew {string.Join(" and ", StartDraws)} random numbers (the NPCs' load scripts); each start seed is its first frame's taken back by as many");
        foreach (var r in _results)
        {
            text.AppendLine(r.FirstDifference is { } f
                ? $"  {r.Column,-5} held {r.Held,5} frames ({_equal.GetValueOrDefault(r.Column),5} equal in all); first difference at frame {f}: original {r.Original}, product {r.Product}{(r.Diagnosis.Length > 0 ? "; " + r.Diagnosis : "")}"
                : $"  {r.Column,-5} held all {r.Held} frames played");
        }
        if (_townTurns > 0)
        {
            text.AppendLine($"the town's hub through the product's game: {_townTurns} turns played (the script's own cursor and buttons would equal the turn's on {_townPointerEqual})");
            foreach (var part in _townComparison.Results)
            {
                text.AppendLine($"  {part.Part,-8} equal on {part.Equal,4} of {_townTurns} turns{(part.FirstDifference.Length > 0 ? "; first difference at " + part.FirstDifference : "")}");
            }
            if (_game.TownAsked.Count > 0)
            {
                text.AppendLine($"  asked of screens this replay does not have: {string.Join(", ", _game.TownAsked.Distinct())}");
            }
        }
        if (_worldComparison.Turns > 0)
        {
            text.AppendLine($"the world screen's interface: {_worldComparison.Turns} turns compared");
            foreach (var report in _worldComparison.Report())
            {
                text.AppendLine(report);
            }
            if (_game.Interface.Asked.Count > 0)
            {
                text.AppendLine($"  asked of screens and rules not ported: {string.Join(", ", _game.Interface.Asked.Distinct())}");
            }
        }
        if (_sheetComparison.Turns > 0)
        {
            text.AppendLine($"the member's sheet: {_sheetComparison.Turns} book turns compared");
            foreach (var report in _sheetComparison.Report())
            {
                text.AppendLine(report);
            }
        }
        Screens3Summary(text);
        text.AppendLine("recorded seams (fed from the recording, counted):");
        foreach (var (seam, n) in Seams)
        {
            text.AppendLine($"  {seam}: {n}");
        }
        text.AppendLine("input the walk has no counterpart for (dropped):");
        foreach (var (kind, (n, f)) in DroppedInput)
        {
            text.AppendLine($"  {kind}: {n}, first at frame {f}");
        }
        return text.ToString();
    }
}
