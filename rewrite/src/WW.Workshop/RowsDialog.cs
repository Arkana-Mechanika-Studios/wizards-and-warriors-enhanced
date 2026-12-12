using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using WW.Workshop.Text;

namespace WW.Workshop;

/// <summary>
/// A table to edit in rows of text boxes (the glossary's terms, the pack's variables): a row each, Add for another, × to take one off; the rows with a
/// first cell come back on OK.
/// </summary>
// new: Darklands Restoration's GlossaryWindow and VariablesWindow (the same author's, GPL-3.0; rewrite/PROVENANCE.md), as one table
internal sealed class RowsDialog : WorkshopDialog
{
    private readonly IReadOnlyList<string> _columns;
    private readonly StackPanel _rows = new() { Spacing = 6 };
    private readonly List<TextBox[]> _boxes = [];

    private RowsDialog(string title, string words, IReadOnlyList<string> columns, IEnumerable<string[]> rows, StackPanel body)
        : base(title, body, 760)
    {
        _columns = columns;
        body.Children.Add(WorkshopTheme.Note(words, 13));
        body.Children.Add(new ScrollViewer { MaxHeight = 420, Content = _rows });
        foreach (var row in rows)
        {
            Add(row);
        }
        Action("Add", () => Add([]));
        Answer("Cancel", false);
        Answer("OK", true, primary: true);
    }

    /// <summary>The table <paramref name="rows"/> under <paramref name="columns"/>.</summary>
    public RowsDialog(string title, string words, IReadOnlyList<string> columns, IEnumerable<string[]> rows)
        : this(title, words, columns, rows, new StackPanel { Spacing = 10 })
    {
    }

    /// <summary>The rows as edited (each with a first cell), or null when cancelled.</summary>
    public async Task<IReadOnlyList<string[]>?> Ask(Window owner) =>
        await ShowDialog<bool>(owner)
            ? [.. _boxes.Select(b => b.Select(x => x.Text?.Trim() ?? "").ToArray()).Where(r => r[0].Length > 0)]
            : null;

    // a row of boxes, the cells given
    private void Add(string[] cells)
    {
        var boxes = _columns.Select((c, i) => new TextBox { Watermark = c, Text = i < cells.Length ? cells[i] : "" }).ToArray();
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions(string.Join(",", _columns.Select(_ => "*")) + ",Auto"), ColumnSpacing = 6 };
        for (var i = 0; i < boxes.Length; i++)
        {
            Grid.SetColumn(boxes[i], i);
            grid.Children.Add(boxes[i]);
        }
        var remove = new Button { Content = "×", Padding = new Thickness(8, 2), VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(remove, "Take this row off");
        remove.Click += (_, _) =>
        {
            _rows.Children.Remove(grid);
            _boxes.Remove(boxes);
        };
        Grid.SetColumn(remove, boxes.Length);
        grid.Children.Add(remove);
        _rows.Children.Add(grid);
        _boxes.Add(boxes);
    }

    /// <summary>Edits <paramref name="glossary"/> and saves it into the pack in <paramref name="folder"/>; whether it changed.</summary>
    public static async Task<bool> EditGlossary(Window owner, Glossary glossary, string folder)
    {
        var rows = await new RowsDialog("Glossary",
            "The pack's agreed terms (places, guilds, spells, items): the editor shows the ones a text's English holds, and notes a translation that does not "
            + "use their words. Kept in the pack as glossary.tsv; the game does not read it.",
            ["English term", "Translation", "Note"], glossary.Terms.Select(t => new[] { t.Term, t.Translation, t.Note })).Ask(owner);
        if (rows is null)
        {
            return false;
        }
        foreach (var term in glossary.Terms.ToList())
        {
            glossary.Remove(term.Term);
        }
        foreach (var row in rows)
        {
            glossary.Set(new GlossaryTerm(row[0], row[1], row[2]));
        }
        glossary.Save(folder);
        return true;
    }

    /// <summary>Edits the pack's variables (Fluent terms); whether they changed. A name that is not one is left out and said.</summary>
    public static async Task<string?> EditVariables(Window owner, TextProject project)
    {
        var rows = await new RowsDialog("Variables",
            "Words you write once and use in many texts as { -name }: a hero's title, a place's name in your language. They are Fluent terms, kept in "
            + "variables.ftl; the game reads them with the pack. A name is letters, digits, '-' and '_', a letter first.",
            ["Name", "Words"], project.Variables.Select(v => new[] { v.Name, v.Value })).Ask(owner);
        if (rows is null)
        {
            return null;
        }
        var refused = rows.Where(r => !PackVariables.IsName(r[0]) || r[1].Length == 0).Select(r => r[0]).ToList();
        foreach (var gone in project.Variables.Select(v => v.Name).Except(rows.Select(r => r[0])).ToList())
        {
            project.RemoveVariable(gone);
        }
        foreach (var row in rows.Where(r => !refused.Contains(r[0])))
        {
            project.SetVariable(row[0], row[1]);
        }
        return refused.Count > 0 ? "Not kept (a name that is not one, or no words): " + string.Join(", ", refused) : "Variables changed: save to keep them.";
    }
}
