using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using WW.Workshop.Text;

namespace WW.Workshop;

// new: Darklands Restoration's TextEditorView sidebar (its search with Ctrl F, its filter as words in a row, its sections' small capitals and counts, its
// groups' bars, its texts' dots), for this editor's three columns
internal sealed partial class TextEditorView
{
    // the left column: the search, the filter, the sections and groups, and the pack's progress at its foot
    private Border Sidebar()
    {
        var search = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        search.Children.Add(_search);
        var keys = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, 0, 0), Children = { WorkshopTheme.Key("Ctrl"), WorkshopTheme.Key("F") } };
        Grid.SetColumn(keys, 1);
        search.Children.Add(keys);
        var top = new StackPanel { Spacing = 10, Margin = new Thickness(12, 12, 12, 6), Children = { search, _filters } };
        var foot = new StackPanel { Spacing = 6, Margin = new Thickness(12, 8, 12, 10), Children = { _progressBar, _progress } };
        var side = new DockPanel();
        var bottom = new Border { Child = foot, BorderBrush = WorkshopTheme.Brush(WorkshopTheme.Line), BorderThickness = new Thickness(0, 1, 0, 0) };
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(bottom, Dock.Bottom);
        side.Children.Add(top);
        side.Children.Add(bottom);
        side.Children.Add(_sidebar);
        return new Border
        {
            Background = WorkshopTheme.Brush(WorkshopTheme.Side), BorderBrush = WorkshopTheme.Brush(WorkshopTheme.Line), BorderThickness = new Thickness(0, 0, 1, 0), Child = side,
        };
    }

    // the filter's words in a row, the chosen one raised
    private void FillFilters()
    {
        _filters.Children.Clear();
        for (var i = 0; i < FilterNames.Count; i++)
        {
            var at = i;
            var chosen = i == _filter;
            var button = new Button
            {
                Content = FilterNames[i],
                FontSize = 11.5,
                Padding = new Thickness(5, 3),
                Margin = new Thickness(0, 0, 2, 2),
                MinWidth = 0,
                CornerRadius = new CornerRadius(5),
                BorderThickness = new Thickness(0),
                Background = chosen ? WorkshopTheme.Brush(WorkshopTheme.Raised) : Brushes.Transparent,
                Foreground = WorkshopTheme.Brush(chosen ? WorkshopTheme.Text : WorkshopTheme.Muted),
                FontWeight = chosen ? FontWeight.SemiBold : FontWeight.Normal,
            };
            ToolTip.SetTip(button, FilterTips[i]);
            button.Click += (_, _) => Filter(at);
            _filters.Children.Add(button);
        }
    }

    // what each filter shows
    private static readonly IReadOnlyList<string> FilterTips =
    [
        "Every text", "The texts not yet done", "The texts done", "The texts marked \"needs review\"", "The texts the check found a problem in (F8: the next one)",
        "The texts left in the English word for word", "The texts new since the pack was made (added by a later version of the game), done or not",
    ];

    // the filter chosen: the sidebar's counts and the texts again
    private void Filter(int index)
    {
        _filter = index;
        FillFilters();
        Shown();
    }

    // a section's heading: a chevron, its name in small capitals, its count at the right
    private static DockPanel SectionHeading(TextSection section, bool open, string count)
    {
        var line = new DockPanel();
        var tail = new TextBlock { Text = count, FontSize = 11.5, Foreground = WorkshopTheme.Brush(WorkshopTheme.Faint), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        DockPanel.SetDock(tail, Dock.Right);
        line.Children.Add(tail);
        var chevron = WorkshopIcons.Make(open ? "chevron-down" : "chevron-right", 13, WorkshopTheme.Brush(WorkshopTheme.Faint));
        chevron.Margin = new Thickness(0, 0, 6, 0);
        DockPanel.SetDock(chevron, Dock.Left);
        line.Children.Add(chevron);
        line.Children.Add(new TextBlock
        {
            Text = section.Name.ToUpperInvariant(), FontSize = 11.5, FontWeight = FontWeight.SemiBold, LetterSpacing = 0.6,
            Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
        });
        return line;
    }

    // a section's heading with its count (SectionCount)
    private DockPanel SectionHeading(TextSection section, bool open) => SectionHeading(section, open, SectionCount(section));

    // a group's line: its title, a small bar of its progress and done/total (green when all are done)
    private DockPanel GroupLine(TextGroup group)
    {
        var (done, all) = Project.Progress(group.Entries);
        var line = new DockPanel();
        var count = new TextBlock
        {
            Text = $"{done:N0}/{all:N0}", FontSize = 11.5, Width = 78, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
            Foreground = WorkshopTheme.Brush(done == all ? WorkshopTheme.Ok : WorkshopTheme.Faint),
        };
        DockPanel.SetDock(count, Dock.Right);
        line.Children.Add(count);
        var bar = WorkshopTheme.Bar(all > 0 ? (double)done / all : 0, 40, done == all ? WorkshopTheme.Ok : WorkshopTheme.Accent);
        bar.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(bar, Dock.Right);
        line.Children.Add(bar);
        line.Children.Add(new TextBlock { Text = group.Title, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        return line;
    }

    // a text's line in the middle column: a dot of its state, its key, its state in words at the right; its words (or the English) under it
    private StackPanel TextLine(TextEntry entry)
    {
        var review = Marks.Has(entry.Key);
        var (colour, state) = entry.State switch
        {
            TextState.Problem => (WorkshopTheme.Bad, "problem"),
            _ when review => (WorkshopTheme.Warn, "review"),
            TextState.Translated => (WorkshopTheme.Ok, ""),
            _ => (WorkshopTheme.Faint, "to do"),
        };
        var head = new DockPanel();
        var tail = new TextBlock { Text = state, FontSize = 11, Foreground = WorkshopTheme.Brush(colour), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(tail, Dock.Right);
        head.Children.Add(tail);
        if (entry.NewIn is { } version)
        {
            // a text new since the pack was made: the version that added it
            var fresh = WorkshopTheme.Pill("new in " + version, WorkshopTheme.Accent, WorkshopTheme.AccentSoft);
            fresh.Margin = new Thickness(8, 0, 0, 0);
            ToolTip.SetTip(fresh, $"Added in version {version}, after this pack's version {Project.MadeFor} (the filter New lists them)");
            DockPanel.SetDock(fresh, Dock.Right);
            head.Children.Add(fresh);
        }
        var dot = new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(4), Background = WorkshopTheme.Brush(colour), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(dot, Dock.Left);
        head.Children.Add(dot);
        head.Children.Add(new TextBlock { Text = entry.Key, FontSize = 12.5, FontWeight = FontWeight.Medium, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        var words = (entry.Translation ?? entry.English).Replace('\n', ' ');
        return new StackPanel
        {
            Spacing = 2,
            Children =
            {
                head,
                new TextBlock
                {
                    Text = words, FontSize = 12, Margin = new Thickness(15, 0, 0, 0), MaxLines = 1, TextTrimming = TextTrimming.CharacterEllipsis,
                    Foreground = WorkshopTheme.Brush(entry.Translation is null ? WorkshopTheme.Faint : WorkshopTheme.Muted),
                },
            },
        };
    }
}
