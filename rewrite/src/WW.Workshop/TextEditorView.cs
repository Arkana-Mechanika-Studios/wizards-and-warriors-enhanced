using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using WW.Workshop.Text;

namespace WW.Workshop;

/// <summary>
/// The translators' text editor: a sidebar of the pack's texts in sections (the game's texts, the NPCs, the guildmasters, the names, our own words, the
/// screens) and groups (an NPC's script, a guildmaster's, a kind of name, a part of our words) with their progress, filtered (all, to do, done, review,
/// problems, left in English) and searched. Each section's heading folds and unfolds it and shows its progress (and, while searching or filtering for
/// review, problems or English, how many of its texts are shown); on open only the section of the current text is unfolded, so every heading shows; the group's texts; the chosen text with its English beside the translation, its arguments and breaks to insert,
/// the glossary's terms, the check's findings and the preview as the game draws it; Accept and next at the foot.
/// Keys: Ctrl+Enter accept and next, Ctrl+Up and Ctrl+Down the text before and after (on into the group before or after, its section unfolded), F8 the next problem, Ctrl+F the search, Alt+1 to Alt+9 a chip.
/// </summary>
// new: Darklands Restoration's Darklands.Workshop.TextEditorView (the same author's, GPL-3.0; rewrite/PROVENANCE.md), without its card rows and layouts
internal sealed partial class TextEditorView
{
    private static readonly IReadOnlyList<string> FilterNames = ["All", "To do", "Done", "Review", "Problems", "English", "New"];

    private readonly TextGroups _groups;
    private readonly TextBox _search = new() { Watermark = "Search texts", Height = 34, VerticalContentAlignment = VerticalAlignment.Center };
    // the filters, a second row when the column is too narrow for them all (v18a: New)
    private readonly WrapPanel _filters = new() { Orientation = Orientation.Horizontal };
    private readonly ListBox _sidebar = new() { Background = Brushes.Transparent };
    private readonly ListBox _texts = new() { Background = Brushes.Transparent };
    private readonly TextBlock _progress = new() { FontSize = 12, Foreground = WorkshopTheme.Brush(WorkshopTheme.Faint), TextWrapping = TextWrapping.Wrap };
    private readonly Border _progressBar = new();
    private readonly Grid _root = new() { ColumnDefinitions = new ColumnDefinitions("316,364,*"), Background = WorkshopTheme.Brush(WorkshopTheme.Bg) };
    // the filter chosen (FilterNames): on open, the texts to do
    private int _filter = 1;
    // the sections unfolded in the sidebar (by name): on open, the current text's only
    private readonly HashSet<string> _unfolded = new(StringComparer.Ordinal);
    private IReadOnlyList<TextEntry> _shownTexts = [];
    private TextGroup? _group;

    /// <summary>The editor over <paramref name="project"/>; <paramref name="status"/> says what happened.</summary>
    public TextEditorView(TextProject project, Action<string> status)
    {
        Project = project;
        Status = status;
        _groups = new TextGroups(project);
        Glossary = Glossary.Load(project.Folder);
        Marks = ReviewMarks.Load(project.Folder);
        _preview = new TextPreview(project.Game, project.Folder);
        FillFilters();
        ToolTip.SetTip(_search, "Search the keys, the English and your words (Ctrl+F)");
        _search.TextChanged += (_, _) => Shown();
        _sidebar.SelectionChanged += (_, _) =>
        {
            if (_sidebar.SelectedItem is ListBoxItem { Tag: TextGroup group })
            {
                _group = group;
                ShowTexts();
            }
        };
        _texts.SelectionChanged += (_, _) =>
        {
            if (_texts.SelectedItem is ListBoxItem { Tag: TextEntry entry })
            {
                Show(entry);
            }
        };
        _root.Children.Add(Sidebar());
        var texts = new Border
        {
            Background = WorkshopTheme.Brush(WorkshopTheme.Bg), BorderBrush = WorkshopTheme.Brush(WorkshopTheme.Line), BorderThickness = new Thickness(0, 0, 1, 0), Child = _texts,
        };
        Grid.SetColumn(texts, 1);
        _root.Children.Add(texts);
        var detail = BuildDetail();
        Grid.SetColumn(detail, 2);
        _root.Children.Add(detail);
        _root.AddHandler(InputElement.KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        // a section's heading folds or unfolds it: tapped, or Enter or Space while it is chosen
        _sidebar.AddHandler(Gestures.TappedEvent, (_, e) => ToggleAt(e.Source), RoutingStrategies.Bubble, handledEventsToo: true);
        _sidebar.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            if (e.Key is Key.Enter or Key.Space && e.KeyModifiers == KeyModifiers.None && _sidebar.SelectedItem is ListBoxItem { Tag: TextSection section })
            {
                Toggle(section.Name);
                e.Handled = true;
            }
        }, RoutingStrategies.Tunnel);
        OpenAtFirst();
    }

    /// <summary>The pack.</summary>
    public TextProject Project { get; }

    /// <summary>The pack's glossary.</summary>
    public Glossary Glossary { get; }

    /// <summary>The pack's review marks.</summary>
    public ReviewMarks Marks { get; }

    /// <summary>The editor's control.</summary>
    public Control View => _root;

    /// <summary>The text shown, or null.</summary>
    public TextEntry? Current { get; private set; }

    /// <summary>The group shown (its title), or null.</summary>
    public TextGroup? Group => _group;

    private Action<string> Status { get; }

    /// <summary>Shows the texts and counts again (after an import, a check or a save).</summary>
    public void Refresh()
    {
        FillSidebar();
        ShowTexts();
        if (Current is { } current)
        {
            Show(current);
        }
    }

    /// <summary>Reads the pack's fonts again (its pixel fonts built or built again) and shows the texts with them.</summary>
    public void FontsChanged()
    {
        _preview = new TextPreview(Project.Game, Project.Folder);
        Refresh();
    }

    /// <summary>Shows <paramref name="entry"/> (its group chosen in the sidebar, its section unfolded).</summary>
    public void Select(TextEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var (section, title) = _groups.Of(entry);
        _search.Text = "";
        if (!Passes(entry))
        {
            Filter(0);
        }
        ShowGroup(_groups.Sections.First(s => s.Name == section).Groups.First(g => g.Title == title));
        _texts.SelectedItem = _texts.Items.Cast<ListBoxItem>().FirstOrDefault(i => ReferenceEquals(i.Tag, entry));
    }

    /// <summary>The sidebar's lines as words, for the tests: "▸ NPCS 0/3" for a section's heading (▾ unfolded), a group's title for a group.</summary>
    internal IReadOnlyList<string> SidebarLines => [.. _sidebar.Items.Cast<ListBoxItem>().Select(i => i.Tag switch
    {
        TextSection section => $"{(_unfolded.Contains(section.Name) ? "▾" : "▸")} {section.Name.ToUpperInvariant()} {SectionCount(section)}".TrimEnd(),
        TextGroup group => group.Title,
        _ => "",
    })];

    /// <summary>Folds the section named <paramref name="section"/> when it is unfolded, else unfolds it (its heading tapped).</summary>
    internal void Toggle(string section)
    {
        if (!_unfolded.Remove(section))
        {
            _unfolded.Add(section);
        }
        FillSidebar();
    }

    // the editor opens on the first text the filter shows, in the first group that has one (else the first group), as Darklands' Workshop opens on its first
    // visible text; only that group's section is unfolded
    private void OpenAtFirst()
    {
        var groups = _groups.Sections.SelectMany(s => s.Groups).ToList();
        if ((groups.FirstOrDefault(g => g.Entries.Any(Passes)) ?? groups.FirstOrDefault()) is { } first)
        {
            ShowGroup(first);
        }
        if (_shownTexts.Count > 0)
        {
            _texts.SelectedIndex = 0;
        }
    }

    // a group chosen: its section unfolded, the group chosen in the sidebar, its texts shown
    private void ShowGroup(TextGroup group)
    {
        _group = group;
        _unfolded.Add(_groups.Sections.First(s => s.Groups.Contains(group)).Name);
        FillSidebar();
        ShowTexts();
    }

    // the search or the filter changed: the texts, and the headings' counts of what is shown
    private void Shown()
    {
        FillSidebar();
        ShowTexts();
    }

    // a heading tapped (the source is a control inside its item)
    private void ToggleAt(object? source)
    {
        for (var at = source as Avalonia.LogicalTree.ILogical; at is not null; at = at.LogicalParent)
        {
            if (at is ListBoxItem { Tag: TextSection section })
            {
                Toggle(section.Name);
                return;
            }
        }
    }

    // a section's heading's count: done/total; while searching, how many of its texts are found; while filtering for review, problems or English, how
    // many of its texts the filter shows
    private string SectionCount(TextSection section)
    {
        var entries = section.Groups.SelectMany(g => g.Entries).Distinct().ToList();
        var (done, all) = Project.Progress(entries);
        var query = _search.Text?.Trim() ?? "";
        var shown = query.Length > 0 ? $"{entries.Count(e => Passes(e) && Matches(e, query)):N0} found · "
            : _filter >= 3 ? $"{entries.Count(Passes):N0} {FilterNames[_filter].ToLowerInvariant()} · "
            : "";
        return $"{shown}{done:N0}/{all:N0}";
    }

    // the sections' headings (each folds or unfolds its section) and the unfolded sections' groups, each with its progress
    private void FillSidebar()
    {
        var chosen = _group;
        _sidebar.Items.Clear();
        foreach (var section in _groups.Sections)
        {
            var open = _unfolded.Contains(section.Name);
            var headingItem = new ListBoxItem { Tag = section, Content = SectionHeading(section, open), Cursor = new Cursor(StandardCursorType.Hand), Padding = new Thickness(8, 10, 8, 4) };
            ToolTip.SetTip(headingItem, open ? "Fold this section" : "Unfold this section");
            _sidebar.Items.Add(headingItem);
            if (!open)
            {
                continue;
            }
            foreach (var group in section.Groups)
            {
                var item = new ListBoxItem { Tag = group, Content = GroupLine(group), Padding = new Thickness(22, 5, 8, 5) };
                _sidebar.Items.Add(item);
                if (group == chosen)
                {
                    _sidebar.SelectedItem = item;
                }
            }
        }
        var (allDone, every) = Project.Progress();
        var english = Project.SameAsEnglish();
        _progress.Text = $"{allDone:N0} of {every:N0} texts done" + (english > 0 ? $", {english:N0} of them the English word for word" : "")
            + (Project.HasGameTexts ? "." : ". No game folder: the program's own words only.");
        _progressBar.Child = WorkshopTheme.Bar(every > 0 ? (double)allDone / every : 0, 292, WorkshopTheme.Ok);
    }

    // the texts of the group (or of the search), as the filter lets them
    private void ShowTexts()
    {
        var query = _search.Text?.Trim() ?? "";
        var source = query.Length > 0 ? Project.Entries.Where(e => Matches(e, query)) : _group?.Entries ?? [];
        _shownTexts = [.. source.Where(Passes)];
        _texts.Items.Clear();
        foreach (var entry in _shownTexts)
        {
            _texts.Items.Add(new ListBoxItem { Tag = entry, Content = TextLine(entry), Padding = new Thickness(14, 8) });
        }
        if (Current is { } current && _shownTexts.Contains(current))
        {
            _texts.SelectedItem = _texts.Items.Cast<ListBoxItem>().First(i => ReferenceEquals(i.Tag, current));
        }
    }

    // the filter's rule
    private bool Passes(TextEntry entry) => _filter switch
    {
        1 => !entry.Done,
        2 => entry.Done,
        3 => Marks.Has(entry.Key),
        4 => entry.State == TextState.Problem,
        5 => entry.SameAsEnglish,
        6 => entry.IsNew,
        _ => true,
    };

    private static bool Matches(TextEntry entry, string query) =>
        entry.Key.Contains(query, StringComparison.OrdinalIgnoreCase) || entry.English.Contains(query, StringComparison.CurrentCultureIgnoreCase)
        || (entry.Translation?.Contains(query, StringComparison.CurrentCultureIgnoreCase) ?? false);

    // the editor's keys (before the text box takes them)
    private void OnKey(object? sender, KeyEventArgs e)
    {
        var control = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Enter when control:
                AcceptAndNext();
                break;
            case Key.Down when control:
                Step(1);
                break;
            case Key.Up when control:
                Step(-1);
                break;
            case Key.F8:
                NextProblem();
                break;
            case Key.F when control:
                _search.Focus();
                break;
            case >= Key.D1 and <= Key.D9 when e.KeyModifiers == KeyModifiers.Alt:
                InsertChip(e.Key - Key.D1);
                break;
            default:
                e.Handled = false;
                break;
        }
    }

    // the text before or after in the list; past its end (not while searching), the first text of the next group the filter shows anything of (the last
    // of the group before), its section unfolded
    private void Step(int by)
    {
        var at = Current is null ? -1 : _shownTexts.ToList().IndexOf(Current);
        var next = at + by;
        if (next >= 0 && next < _shownTexts.Count)
        {
            _texts.SelectedIndex = next;
            return;
        }
        if ((_search.Text?.Trim() ?? "").Length > 0 || _group is null)
        {
            return;
        }
        var groups = _groups.Sections.SelectMany(s => s.Groups).ToList();
        for (var g = groups.IndexOf(_group) + by; g >= 0 && g < groups.Count; g += by)
        {
            if (groups[g].Entries.Any(Passes))
            {
                ShowGroup(groups[g]);
                _texts.SelectedIndex = by > 0 ? 0 : _shownTexts.Count - 1;
                return;
            }
        }
    }

    // the next text with a problem, from the current one on, round the whole pack
    private void NextProblem()
    {
        var all = Project.Entries;
        var from = Current is null ? 0 : all.ToList().IndexOf(Current) + 1;
        var next = all.Skip(from).Concat(all.Take(from)).FirstOrDefault(e => e.State == TextState.Problem);
        if (next is null)
        {
            Status("No text has a problem the check found (Check runs it again).");
            return;
        }
        Select(next);
    }
}
