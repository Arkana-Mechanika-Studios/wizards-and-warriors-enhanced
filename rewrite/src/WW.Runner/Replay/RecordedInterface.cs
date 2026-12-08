using System.Globalization;
using WW.Core.Screens;

namespace WW.Runner.Replay;

/// <summary>
/// Counts, over the recorded turns of a screen with the shared interface (the world's main screen, the sheet's books), how the product's interface compares
/// with the original's input lines: the pick (the field under the cursor, signed by the click), the whole field table, the steered member and
/// the ready modes as the turn read its input.
/// </summary>
// new: the comparison's bookkeeping of the screen trace's hooks 0 and 3 to 7; no original counterpart
public sealed class InterfaceComparison(params string[] compared)
{
    /// <summary>The world screen's parts: the pick, the field table, the steered member, the ready modes.</summary>
    public static string[] WorldParts => ["pick", "layout", "steered", "ready"];

    /// <summary>A sheet book's parts: the pick, the field table, the member shown, the ready modes, the held item (its slot and first 8 bytes), the book.</summary>
    public static string[] SheetParts => ["pick", "layout", "member", "ready", "held", "book"];

    /// <summary>The parts compared, in the report's order.</summary>
    public IReadOnlyList<string> Compared { get; } = compared;

    private readonly int[] _held = new int[compared.Length];
    private readonly int[] _equal = new int[compared.Length];
    private readonly string?[] _first = new string?[compared.Length];

    /// <summary>The turns compared.</summary>
    public int Turns { get; private set; }

    /// <summary>Compares the product's interface as a turn read its input with the turn's line.</summary>
    /// <param name="pick">The field under the cursor, positive with a left click (ProcessMouseIO_'s answer).</param>
    /// <param name="layout">The layout the turn registered.</param>
    /// <param name="steered">The steered member.</param>
    /// <param name="readyModes">The members' ready modes.</param>
    /// <param name="turn">The original's line.</param>
    public void Add(int pick, ScreenLayout layout, int steered, IReadOnlyList<int> readyModes, RecordedScreenTurn turn) => Add(
        [pick.ToString(CultureInfo.InvariantCulture), Fields(layout), steered.ToString(CultureInfo.InvariantCulture), string.Join(",", readyModes)],
        [turn.Values["mouse"], turn.Values["fields"], turn.Values["aop"], turn.Values["rdy"]], turn);

    /// <summary>Compares the parts as the product has them with the original's, in the order of <see cref="Compared"/>.</summary>
    public void Add(string[] mine, string[] theirs, RecordedScreenTurn turn)
    {
        for (var i = 0; i < mine.Length; i++)
        {
            if (mine[i] == theirs[i])
            {
                _equal[i]++;
                _held[i] += _first[i] is null ? 1 : 0;
            }
            else
            {
                _first[i] ??= $"turn {turn.Turn} (frame {turn.AfterFrame}): {Difference(theirs[i], mine[i])}";
            }
        }
        Turns++;
    }

    // the two values, or for a field table the first field that differs and the two counts
    private static string Difference(string theirs, string mine)
    {
        if (!theirs.Contains(';') && !mine.Contains(';'))
        {
            return $"original {theirs}, product {mine}";
        }
        var a = theirs.Split(';');
        var b = mine.Split(';');
        var at = 0;
        while (at < a.Length && at < b.Length && a[at] == b[at])
        {
            at++;
        }
        return $"field {at + 1}: original {(at < a.Length ? a[at] : "none")}, product {(at < b.Length ? b[at] : "none")} ({a.Length} and {b.Length} fields)";
    }

    /// <summary>A layout's fields as the trace writes them: <c>x0,y0,x1,y1,value</c>, separated by <c>;</c>.</summary>
    public static string Fields(ScreenLayout layout) =>
        string.Join(";", layout.Fields.Select(f => $"{f.Area.Left},{f.Area.Top},{f.Area.Right},{f.Area.Bottom},{f.Argument}"));

    /// <summary>ProcessMouseIO_'s answer for a field and a pointer: the field's number, positive with a left click, negative without.</summary>
    public static int Signed(int field, ScreenPointer pointer) => pointer.Clicked ? field : -field;

    /// <summary>The parts' results.</summary>
    public IReadOnlyList<ScreenPartResult> Results => [.. Compared.Select((p, i) => new ScreenPartResult(p, _held[i], _equal[i], _first[i] ?? ""))];

    /// <summary>The report's lines, one a part.</summary>
    public IEnumerable<string> Report() => Results.Select(part =>
        $"  {part.Part,-8} held {part.Held,5}, equal on {part.Equal,5} of {Turns} turns{(part.FirstDifference.Length > 0 ? "; first difference at " + part.FirstDifference : "")}");
}
