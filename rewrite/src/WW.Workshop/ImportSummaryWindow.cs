using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using WW.Workshop.Text;

namespace WW.Workshop;

/// <summary>
/// What an import did, as Darklands Restoration's import summary: its counts at the top (texts set, each marked for review; set with codes to fix; kept
/// because reviewed; refused), then a line for each text to look at: a text set whose codes are not the English's (Open), a reviewed text kept with the
/// file's words waiting (Use, Open), a key no text has. Undo import puts every changed text and its review mark back.
/// </summary>
// new: Darklands Restoration's Darklands.Workshop.ImportSummaryWindow (the same author's, GPL-3.0; rewrite/PROVENANCE.md): its counts, lines, Use, Open
// and Undo; the codes compared as the editor's hints compare them (this game's check runs after, on Check)
internal sealed class ImportSummaryWindow : Window
{
    private readonly TextProject _project;
    private readonly ReviewMarks _marks;
    private readonly ImportResult _result;
    private readonly Action<TextEntry> _open;
    private readonly WrapPanel _counts = new();
    private readonly StackPanel _lines = new() { Spacing = 2 };

    /// <summary>The summary of <paramref name="result"/> from <paramref name="source"/>; Use and Undo act on <paramref name="project"/> at once, Open shows a text.</summary>
    public ImportSummaryWindow(TextProject project, ReviewMarks marks, ImportResult result, string source, Action<TextEntry> open)
    {
        (_project, _marks, _result, _open) = (project, marks, result, open);
        Title = "Import: " + source;
        Width = 720;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Icon = WorkshopTheme.Icon();
        FontFamily = WorkshopTheme.UiFont;
        FontSize = 13;
        Background = WorkshopTheme.Brush(WorkshopTheme.Side);
        Foreground = WorkshopTheme.Brush(WorkshopTheme.Text);
        var undo = WorkshopTheme.Plain("Undo import", () =>
        {
            TextImport.Undo(_project, _marks, _result);
            Close(false);
        }, "Put back every text this import changed, with its review mark as it was");
        var ok = WorkshopTheme.Primary("OK", () => Close(true));
        ok.IsDefault = true;
        var foot = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { undo, ok } };
        DockPanel.SetDock(buttons, Dock.Right);
        foot.Children.Add(buttons);
        foot.Children.Add(new TextBlock
        {
            Text = "Every text set is marked \"needs review\" (the filter Review lists them); Check runs the game's own check.",
            FontSize = 12, Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap,
        });
        var head = new StackPanel
        {
            Spacing = 10,
            Children = { WorkshopTheme.Heading("Import from " + source, 17), _counts },
        };
        Content = new StackPanel
        {
            Margin = new Thickness(24, 20),
            Spacing = 12,
            Children = { head, new ScrollViewer { MaxHeight = 380, Content = _lines }, foot },
        };
        Fill();
    }

    /// <summary>The counts' words, as shown (the tests read them).</summary>
    internal IReadOnlyList<string> Counts => [.. _counts.Children.OfType<Border>().Select(b => (b.Child as TextBlock)?.Text ?? "")];

    /// <summary>The lines' titles and words, as shown (the tests read them).</summary>
    internal IReadOnlyList<string> Lines =>
        [.. _lines.Children.Select(l => string.Join(" · ", l.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").Where(t => t.Length > 0)))];

    // the counts and the lines, again after a Use
    private void Fill()
    {
        var byKey = _project.Entries.ToDictionary(e => e.Key, StringComparer.Ordinal);
        var set = _result.Imported.Where(byKey.ContainsKey).Select(k => byKey[k]).ToList();
        var codes = set.Select(e => (Entry: e, Fault: CodeFault(e))).Where(x => x.Fault is not null).ToList();
        _counts.Children.Clear();
        Count($"✓ {N(set.Count)} set", WorkshopTheme.Ok);
        Count($"✕ {N(codes.Count)} with codes to fix", codes.Count > 0 ? WorkshopTheme.Bad : WorkshopTheme.Muted);
        Count($"↷ {N(_result.Kept.Count)} kept (reviewed)", WorkshopTheme.Muted);
        Count($"– {N(_result.NotImported.Count)} refused", _result.NotImported.Count > 0 ? WorkshopTheme.Warn : WorkshopTheme.Muted);
        _lines.Children.Clear();
        foreach (var (entry, fault) in codes)
        {
            Line("✕", WorkshopTheme.Bad, entry.Key, fault!, ("Open", () => _open(entry)));
        }
        foreach (var (key, theirs) in _result.Kept.ToList())
        {
            var entry = byKey[key];
            Line("↷", WorkshopTheme.Muted, key, $"You reviewed it: your words are kept. The file's: {Flat(theirs)}", ("Use", () =>
            {
                TextImport.Use(_project, _marks, _result, key);
                Fill();
            }), ("Open", () => _open(entry)));
        }
        foreach (var (key, reason) in _result.NotImported)
        {
            Line("–", WorkshopTheme.Warn, key, "Refused: " + reason);
        }
        if (_lines.Children.Count == 0)
        {
            _lines.Children.Add(new TextBlock
            {
                Text = set.Count > 0 ? "Nothing to look at: every text the file gave is in, marked for review." : "The file changed no text: its words were already the pack's.",
                Foreground = WorkshopTheme.Brush(set.Count > 0 ? WorkshopTheme.Ok : WorkshopTheme.Muted), Margin = new Thickness(0, 4),
            });
        }
    }

    // what is wrong with a set text's codes against the English's (as the editor's hints say it), or null
    private static string? CodeFault(TextEntry entry)
    {
        var (missing, unknown) = TextTokens.Compare(entry.English, entry.Translation ?? "");
        return missing.Count > 0 ? "Left out: " + string.Join(" ", missing)
            : unknown.Count > 0 ? "Not the English's: " + string.Join(" ", unknown)
            : null;
    }

    // a count as a pill
    private void Count(string words, Color colour) => _counts.Children.Add(Spaced(WorkshopTheme.Pill(words, colour, WorkshopTheme.Alpha(colour, 0x22))));

    private static Border Spaced(Border pill)
    {
        pill.Margin = new Thickness(0, 0, 8, 0);
        pill.Height = 22;
        pill.CornerRadius = new CornerRadius(11);
        return pill;
    }

    // a line: its mark in its colour, the key and what happened, its buttons at the right
    private void Line(string mark, Color colour, string title, string what, params (string Words, Action Act)[] buttons)
    {
        var row = new DockPanel { Margin = new Thickness(0, 4) };
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        foreach (var (words, act) in buttons)
        {
            var button = WorkshopTheme.Plain(words, act);
            button.Padding = new Thickness(10, 3);
            button.FontSize = 12;
            right.Children.Add(button);
        }
        DockPanel.SetDock(right, Dock.Right);
        row.Children.Add(right);
        var sign = new TextBlock { Text = mark, Width = 22, FontSize = 14, Foreground = WorkshopTheme.Brush(colour), VerticalAlignment = VerticalAlignment.Top };
        DockPanel.SetDock(sign, Dock.Left);
        row.Children.Add(sign);
        row.Children.Add(new StackPanel
        {
            Children =
            {
                new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeight.Medium, TextTrimming = TextTrimming.CharacterEllipsis },
                new TextBlock { Text = what, FontSize = 12, Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted), TextWrapping = TextWrapping.Wrap },
            },
        });
        _lines.Children.Add(WorkshopTheme.Lined(row));
    }

    // a text on one line, cut after 120 letters
    private static string Flat(string words)
    {
        var flat = words.Replace('\n', ' ');
        return flat.Length > 120 ? flat[..120] + "…" : flat;
    }

    private static string N(int n) => n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
}
