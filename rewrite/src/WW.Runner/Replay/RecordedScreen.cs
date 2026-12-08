using System.Globalization;
using WW.Core.Screens;
using WW.Runner.Screens;

namespace WW.Runner.Replay;

/// <summary>
/// One line of the original's screen trace: one turn of the town hub's loop, with the input the turn read, the hub's state after it and the mouse fields its
/// drawing registered.
/// </summary>
/// <param name="Turn">The turn's number in the trace, 1 the first.</param>
/// <param name="AfterFrame">The number of the last world frame traced before it (0: before the first).</param>
/// <param name="TimeMs">Game milliseconds since the first traced world frame; negative before it.</param>
/// <param name="Values">The line's columns by name, as text.</param>
// new: a row of the project's study files's captures/screen.tsv
public sealed record RecordedScreenTurn(int Turn, int AfterFrame, long TimeMs, IReadOnlyDictionary<string, string> Values)
{
    /// <summary>A column as a number.</summary>
    public int Number(string column) => int.Parse(Values[column], CultureInfo.InvariantCulture);

    /// <summary>A number of a comma-separated column by its place (the <c>ui</c> column: the dialog's size, the member shown, the held slot ...).</summary>
    public int Number(string column, int index) => int.Parse(Values[column].Split(',')[index], CultureInfo.InvariantCulture);

    /// <summary>The pointer the turn read: the cursor and the buttons as the turn's own reading of the mouse left them.</summary>
    public ScreenPointer Pointer => new(Number("mx"), Number("my"), (ScreenButtons)Number("btn"));

    /// <summary>
    /// The screen the line is from: 0 the world's main screen, 1 the status screen's world frame, 2 the town's hub, 3 to 7 the sheet's books; 8 the
    /// talk, 9 the yes/no, 10 the warning, 11 and 12 the text requests, 13 the save/load screen, 14 a key read.
    /// </summary>
    public int Hook => Number("hook");

    /// <summary>A field of the <c>req</c> column (<c>name=value</c> pairs), or null where the line has none.</summary>
    public string? Request(string name)
    {
        if (!Values.TryGetValue("req", out var req))
        {
            return null;
        }
        foreach (var pair in req.Split(' '))
        {
            var at = pair.IndexOf('=', StringComparison.Ordinal);
            if (at > 0 && pair.AsSpan(0, at).SequenceEqual(name))
            {
                return pair[(at + 1)..];
            }
        }
        return null;
    }

    /// <summary>How many members the party had (the count of the party's fields).</summary>
    public int PartyCount => int.Parse(Values["groups"].Split(',')[PartyGroup].Split('+')[1], CultureInfo.InvariantCulture);

    private const int PartyGroup = 4;
}

/// <summary>The screen trace of a session, and the comparison of a hub with one of its lines.</summary>
// new: reader of the project's study files's trace; no original counterpart
public static class RecordedScreens
{
    /// <summary>The screen baseline's file in a session folder, and the log of the run that made it (d6plat.log: its "trace: first frame at" line is the trace's zero).</summary>
    public const string File = "baseline-screen.tsv", LogFile = "baseline-screen.log";

    /// <summary>
    /// The second screen baseline: the same run's lines with the world's and the books' input lines (hooks 0, 3 to 7) and their columns; its
    /// hub and status lines equal the first baseline's. Read in its place when the session folder has it.
    /// </summary>
    public const string File2 = "baseline-screen-v2.tsv", LogFile2 = "baseline-screen-v2.log";

    /// <summary>
    /// The third screen baseline: the same run's lines with the requests', the talk's and the save/load screen's (hooks 8 to 14) and the column
    /// <c>req</c>; its lines of hooks 0 to 7 equal the second's. Read first where the folder has it.
    /// </summary>
    public const string File3 = "baseline-screen-v3.tsv", LogFile3 = "baseline-screen-v3.log";

    /// <summary>The hub's lines.</summary>
    public const int TownHub = 2;

    /// <summary>The world's main screen's lines.</summary>
    public const int World = 0;

    /// <summary>The first hook of the sheet's books' lines (3 the inventory to 7 the item box).</summary>
    public const int FirstBook = 3;

    /// <summary>A session folder's screen trace, the second baseline where there is one; null without either.</summary>
    /// <param name="lines">A file of the folder by name as its lines, or null where the folder has no such file (the caller's I/O).</param>
    public static IReadOnlyList<RecordedScreenTurn>? Load(Func<string, string[]?> lines)
    {
        foreach (var (file, log) in new[] { (File3, LogFile3), (File2, LogFile2), (File, LogFile) })
        {
            if (lines(file) is { } trace && lines(log) is { } run)
            {
                return Parse(trace, run);
            }
        }
        return null;
    }

    private const string FirstFrameMark = "trace: first frame at ";

    /// <summary>What a hub is compared in, in the report's order: each a column or a group of columns of the trace.</summary>
    public static IReadOnlyList<string> Compared { get; } = ["field", "frame", "redraw", "region", "spot", "pointer", "scroll", "stage", "member", "entry", "layout", "text"];

    /// <summary>Reads the screen trace's lines, every screen's; the times, written on the game's clock, become milliseconds since the first traced world frame of the run's log.</summary>
    /// <exception cref="InvalidDataException">A file is not of the expected shape.</exception>
    public static IReadOnlyList<RecordedScreenTurn> Parse(string[] lines, string[] log)
    {
        // a recording of screens only (a new game's creation and inn) has no world frame: its times stay the game's clock
        var mark = log.FirstOrDefault(l => l.StartsWith(FirstFrameMark, StringComparison.Ordinal));
        var zero = mark is null ? 0 : long.Parse(mark[FirstFrameMark.Length..].Split(' ')[0], CultureInfo.InvariantCulture);
        if (lines.Length == 0 || !lines[0].StartsWith('#'))
        {
            throw new InvalidDataException($"{File}: no header line");
        }
        var names = lines[0].TrimStart('#').Split('\t');
        var turns = new List<RecordedScreenTurn>();
        foreach (var line in lines.Skip(1).Where(l => l.Length > 0))
        {
            var f = line.Split('\t');
            if (f.Length != names.Length)
            {
                throw new InvalidDataException($"{File}: a line of {f.Length} columns under a header of {names.Length}");
            }
            var values = names.Zip(f).ToDictionary(p => p.First, p => p.Second);
            turns.Add(new RecordedScreenTurn(int.Parse(f[0], CultureInfo.InvariantCulture), int.Parse(values["frame"], CultureInfo.InvariantCulture),
                long.Parse(values["time"], CultureInfo.InvariantCulture) - zero, values));
        }
        return turns;
    }

    /// <summary>The hub's state after a turn in the trace's own terms, by the names of <see cref="Compared"/>.</summary>
    public static string[] Of(TownHub hub)
    {
        var view = hub.View;
        var spot = view.Spot;
        var region = view.Region switch { TownRegion.Left => "LEFT", TownRegion.Right => "RIGH", TownRegion.Middle => "MIDL", _ => "NULL" };
        var kind = spot.Kind switch { TownSpotKind.Shop => "SHOP", TownSpotKind.Gate => "GATE", _ => "-" };
        var fields = hub.Layout.Fields.Select(f => $"{f.Area.Left},{f.Area.Top},{f.Area.Right},{f.Area.Bottom},{f.Argument}");
        return
        [
            hub.Field.ToString(CultureInfo.InvariantCulture), view.Frame.ToString(CultureInfo.InvariantCulture), view.PreviousFrame.ToString(CultureInfo.InvariantCulture), region,
            $"{kind} {spot.Number} {spot.MapValue:x4}", hub.PointerKind.ToString(CultureInfo.InvariantCulture), hub.ScrollCommand.ToString(CultureInfo.InvariantCulture),
            ((int)hub.Stage).ToString(CultureInfo.InvariantCulture), hub.Selected.ToString(CultureInfo.InvariantCulture), hub.SpokeEntry.ToString(CultureInfo.InvariantCulture),
            string.Join(";", fields), string.Join("|", hub.Lines),
        ];
    }

    /// <summary>The same state as the original's line has it.</summary>
    public static string[] Of(RecordedScreenTurn turn)
    {
        var v = turn.Values;
        return
        [
            v["fld"], v["frm"], v["prev"], FourCharacters(v["reg"]), $"{FourCharacters(v["typ"])} {v["val"]} {v["mask"]}", v["hubptr"], v["cmd"], v["gs"], v["con"], v["entry"],
            v["fields"], v["text"],
        ];
    }

    // a four-character code as the trace writes it (a hexadecimal dword, the first character in the high byte); 0 is "-"
    private static string FourCharacters(string hex)
    {
        var code = uint.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return code == 0 ? "-" : string.Concat(new[] { 24, 16, 8, 0 }.Select(shift => (char)(code >> shift & 0xFF)));
    }
}

/// <summary>How a hub held one compared part over a visit's turns.</summary>
/// <param name="Part">The part's name (<see cref="RecordedScreens.Compared"/>).</param>
/// <param name="Held">The turns from the visit's first that equal the original's.</param>
/// <param name="Equal">The turns equal in all.</param>
/// <param name="FirstDifference">The first differing turn's number with both values, or empty.</param>
// new: a line of the screen replay's report
public sealed record ScreenPartResult(string Part, int Held, int Equal, string FirstDifference);

/// <summary>One visit of the hub in a session's screen trace, replayed.</summary>
/// <param name="AfterFrame">The world frame the visit follows.</param>
/// <param name="Turns">How many turns it has.</param>
/// <param name="PartyCount">How many members the party had.</param>
/// <param name="Parts">The parts compared.</param>
// new: the screen replay's report of a visit
public sealed record TownVisitResult(int AfterFrame, int Turns, int PartyCount, IReadOnlyList<ScreenPartResult> Parts)
{
    /// <summary>Every part held on every turn.</summary>
    public bool AllHeld => Parts.All(p => p.Equal == Turns);
}

/// <summary>Counts, over the turns of a visit, how the hub's state compares with the original's lines.</summary>
// new: the comparison's bookkeeping, shared by the two screen replays
public sealed class ScreenComparison
{
    private readonly int[] _held = new int[RecordedScreens.Compared.Count];
    private readonly int[] _equal = new int[RecordedScreens.Compared.Count];
    private readonly string?[] _first = new string?[RecordedScreens.Compared.Count];

    /// <summary>The turns compared.</summary>
    public int Turns { get; private set; }

    /// <summary>Compares the hub after a turn with the turn's line.</summary>
    public void Add(TownHub hub, RecordedScreenTurn turn)
    {
        var mine = RecordedScreens.Of(hub);
        var theirs = RecordedScreens.Of(turn);
        for (var i = 0; i < mine.Length; i++)
        {
            if (mine[i] == theirs[i])
            {
                _equal[i]++;
                _held[i] += _first[i] is null ? 1 : 0;
            }
            else
            {
                _first[i] ??= $"turn {turn.Turn}: original {theirs[i]}, product {mine[i]}";
            }
        }
        Turns++;
    }

    /// <summary>The parts' results.</summary>
    public IReadOnlyList<ScreenPartResult> Results => [.. RecordedScreens.Compared.Select((p, i) => new ScreenPartResult(p, _held[i], _equal[i], _first[i] ?? ""))];
}

/// <summary>
/// The screen replay of a session (method a inside a screen, and method c): every visit of the town's hub in the original's screen trace is played through
/// the hub's rules and the original's layout, turn by turn, from the pointer each turn read, and each turn's state and mouse fields are compared.
/// </summary>
// new: no original counterpart; the test of the hub against the original's recorded turns
public static class TownVisitReplay
{
    /// <summary>Replays every visit of the trace.</summary>
    /// <param name="turns">The screen trace.</param>
    /// <param name="content">The hub's content.</param>
    /// <param name="memberNames">The party's names by member.</param>
    public static IReadOnlyList<TownVisitResult> Run(IReadOnlyList<RecordedScreenTurn> turns, TownContent content, IReadOnlyList<string> memberNames)
    {
        var results = new List<TownVisitResult>();
        // the view keeps its frame from visit to visit, as the original's does
        var view = new TownView(content.Tables.StartFrame);
        foreach (var visit in Visits(turns))
        {
            var party = new RecordedParty(visit[0].PartyCount, memberNames);
            // RECORDED SEAM "request's answer": the yes/no request is another screen; the player's yes is read from the turn's own line (the game state it left)
            RecordedScreenTurn? now = null;
            var screen = new TownScreen(content, visit[0].Number("town"), view, party, _ => now!.Number("gs") == (int)GameStage.MainMenu);
            var comparison = new ScreenComparison();
            foreach (var turn in visit)
            {
                now = turn;
                screen.Hub.Turn(turn.Pointer, turn.Number("ms"));
                comparison.Add(screen.Hub, turn);
            }
            results.Add(new TownVisitResult(visit[0].AfterFrame, visit.Count, party.Count, comparison.Results));
        }
        return results;
    }

    /// <summary>The trace's turns by visit: a visit ends with the turn that leaves the hub's stage.</summary>
    public static IReadOnlyList<IReadOnlyList<RecordedScreenTurn>> Visits(IReadOnlyList<RecordedScreenTurn> turns)
    {
        var visits = new List<IReadOnlyList<RecordedScreenTurn>>();
        var visit = new List<RecordedScreenTurn>();
        foreach (var turn in turns)
        {
            visit.Add(turn);
            if (turn.Number("gs") != (int)GameStage.TownHub)
            {
                visits.Add(visit);
                visit = [];
            }
        }
        if (visit.Count > 0)
        {
            visits.Add(visit);
        }
        return visits;
    }

    // the party of a recorded visit: as many members as the trace's party fields, in slot order
    // new: the screen replay's stand-in for the town's roster, from the trace's own field counts
    private sealed class RecordedParty(int count, IReadOnlyList<string> names) : ITownParty
    {
        public int Count => count;

        public bool HasWarship => false;

        public int Member(int place) => place;

        public string Name(int member) => member < names.Count ? names[member] : "";

        public bool CanLead(int member) => true;
    }
}
