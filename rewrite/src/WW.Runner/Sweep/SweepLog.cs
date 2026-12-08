using System.Text;

namespace WW.Runner.Sweep;

// new: the sweep's rows (no original counterpart)
/// <summary>One row of the sweep's result: the area swept, the item in it, what happened and a short message.</summary>
/// <param name="Area">The area: level, npc, spell, item, creature, building, script.</param>
/// <param name="Item">The item swept, as a short name (a level and entry, a spell's row, an item kind).</param>
/// <param name="Outcome">ok, EXCEPTION, STANDIN (a stand-in method reached for the first time here), FAULT (the game's own fault list), NOTE (a thing the sweep could not do).</param>
/// <param name="Message">What the exception or fault said, with the top frames of its stack.</param>
public sealed record SweepRow(string Area, string Item, string Outcome, string Message);

/// <summary>The sweep's rows, written as <c>sweep.csv</c> (area, item, outcome, message).</summary>
// new: the headless host's sweep (a --sweep DIR mode); no original counterpart
public sealed class SweepLog(Action<string> echo)
{
    private readonly List<SweepRow> _rows = [];

    /// <summary>The rows in order.</summary>
    public IReadOnlyList<SweepRow> Rows => _rows;

    /// <summary>Adds a row.</summary>
    public void Add(string area, string item, string outcome, string message = "")
    {
        _rows.Add(new SweepRow(area, item, outcome, message));
        echo($"{area,-9} {item,-34} {outcome,-9} {(message.Length > 160 ? message[..160] : message)}");
    }

    /// <summary>The rows as CSV text (quoted, one line each).</summary>
    public string ToCsv()
    {
        var text = new StringBuilder("area,item,outcome,message\n");
        foreach (var r in _rows)
        {
            text.Append(Cell(r.Area)).Append(',').Append(Cell(r.Item)).Append(',').Append(Cell(r.Outcome)).Append(',').Append(Cell(r.Message)).Append('\n');
        }
        return text.ToString();
    }

    /// <summary>The summary: rows per area and outcome.</summary>
    public string Summary() => string.Join("\n", _rows.GroupBy(r => r.Area).Select(a =>
        $"{a.Key}: {a.Count()} rows; " + string.Join(", ", a.GroupBy(r => r.Outcome).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}"))));

    private static string Cell(string text) => "\"" + text.Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " | ") + "\"";
}
