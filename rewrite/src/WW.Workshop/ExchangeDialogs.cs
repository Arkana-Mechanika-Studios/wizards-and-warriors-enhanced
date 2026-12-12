using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using WW.Workshop.Text;

namespace WW.Workshop;

/// <summary>An export's choice: which texts, in which format.</summary>
/// <param name="Scope">0: the chosen text's group, 1: the texts to do, 2: every text.</param>
/// <param name="Format">"json", "csv" or "xliff".</param>
// new: the export dialog's answer
internal sealed record ExportChoice(int Scope, string Format);

/// <summary>The whole-file export's choices: which texts (the group, the ones to do, all), in which format (JSON, CSV for a spreadsheet, XLIFF for a CAT tool).</summary>
// new: Darklands Restoration's Darklands.Workshop.ExportDialog (the same author's, GPL-3.0; rewrite/PROVENANCE.md)
internal sealed class ExportDialog : WorkshopDialog
{
    private readonly ComboBox _scope = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ComboBox _format = new() { HorizontalAlignment = HorizontalAlignment.Stretch };

    /// <summary>The dialog; <paramref name="group"/> names the chosen text's group (null: none chosen).</summary>
    public ExportDialog(string? group)
        : this(group, new StackPanel { Spacing = 10 })
    {
    }

    private ExportDialog(string? group, StackPanel body)
        : base("Export texts", body)
    {
        body.Children.Add(WorkshopTheme.Note("A file of texts with their context, to translate in another tool or an AI chat, then to import back. Nothing is sent anywhere.", 13));
        _scope.ItemsSource = new[] { group is null ? "The chosen text's group (none chosen)" : "This group: " + group, "The texts to do", "Every text" };
        _scope.SelectedIndex = group is null ? 1 : 0;
        _format.ItemsSource = new[] { "JSON (an AI chat, a script)", "CSV (a spreadsheet)", "XLIFF 2.0 (a CAT tool, DeepL)" };
        _format.SelectedIndex = 0;
        body.Children.Add(WorkshopTheme.Field("Texts", _scope));
        body.Children.Add(WorkshopTheme.Field("Format", _format));
        Answer("Cancel", false);
        Answer("Export…", true, primary: true);
    }

    /// <summary>The choice, or null when cancelled.</summary>
    public async Task<ExportChoice?> Ask(Window owner) =>
        await ShowDialog<bool>(owner) ? new ExportChoice(_scope.SelectedIndex, _format.SelectedIndex switch { 1 => "csv", 2 => "xliff", _ => "json" }) : null;
}
