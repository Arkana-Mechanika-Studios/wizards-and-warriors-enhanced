using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using WW.Host.Common;
using WW.Workshop.Text;

namespace WW.Workshop;

/// <summary>What the start page's buttons do (the window's own actions).</summary>
/// <param name="Open">Opens a pack's folder in the editor.</param>
/// <param name="New">Makes a new pack.</param>
/// <param name="Browse">Opens a pack folder chosen by the translator.</param>
/// <param name="Play">Plays a pack in the game.</param>
/// <param name="StartFrom">Copies a sample into the game's packs and opens the copy.</param>
/// <param name="ChooseProgram">Asks for the game's program folder (no program found beside the Workshop).</param>
/// <param name="ChooseGame">Asks for the game folder (… › Game folder…).</param>
/// <param name="Guide">Opens the translator's guide beside the Workshop.</param>
/// <param name="Web">Opens a web address (the project's page, its problem reports).</param>
/// <param name="Forget">Drops a remembered pack from the list (nothing on disk is touched).</param>
// new: the start page's links to the window
internal sealed record StartActions(Action<string> Open, Action New, Action Browse, Action<string> Play, Action<string> StartFrom, Action ChooseProgram,
    Action ChooseGame, Action Guide, Action<string> Web, Action<string> Forget);

/// <summary>
/// The Workshop's start page, as Darklands Restoration's: a banner of the launcher's painting with the title in the launcher's Cinzel, the Beta badge and the
/// versions; a notice at the top when the game's program or the game folder is not found (each with its Choose button); the translator's packs as a table
/// (the game's <c>packs/languages</c> and the ones opened lately, the last opened first: language, pack and folder, progress "N of M", changed), filtered,
/// with Open folder… and New pack; the sample shelf (a few of the program's own words in three languages, to play, or to start a pack from); the fonts.
/// </summary>
// new: Darklands Restoration's Darklands.Workshop.StartPage (the same author's, GPL-3.0; rewrite/PROVENANCE.md), its banner on this program's own launcher
// painting and title face (no emblem or wordmark of Darklands')
internal sealed class StartPage
{
    /// <summary>The project's page (the source, the releases).</summary>
    public const string Repository = "https://github.com/Arkana-Mechanika-Studios/wizards-and-warriors-enhanced";

    /// <summary>A new problem report on the project's page.</summary>
    public const string Issues = Repository + "/issues/new";

    private const double Column = 920;

    // the game's language packs folder inside its program folder, in this system's way of writing it ("packs\languages")
    private static readonly string LanguagesPath = Path.Combine(WW.Host.Common.Packs.PackCatalog.FolderName,
        WW.Host.Common.Packs.PackCatalog.SubfolderOf(WW.Host.Common.Packs.PackKind.Language));

    private readonly WorkshopPlaces _places;
    private readonly string? _game;
    private readonly string? _last;
    private readonly int _total;
    private readonly StartActions _actions;
    private readonly string? _notice;
    private readonly IReadOnlyDictionary<string, string> _labels;
    private readonly StackPanel _rows = new();
    private readonly TextBox _filter = new() { Watermark = "Filter packs", Width = 240, Height = 32, VerticalContentAlignment = VerticalAlignment.Center };

    /// <summary>
    /// The page for the Workshop in <paramref name="places"/> playing the game in <paramref name="game"/> (null: none known), its packs out of
    /// <paramref name="total"/> texts each, the last opened in <paramref name="settings"/> first.
    /// </summary>
    public StartPage(WorkshopPlaces places, WorkshopSettings settings, string? game, int total, StartActions actions)
    {
        ArgumentNullException.ThrowIfNull(settings);
        (_places, _game, _total, _actions) = (places, game, total, actions);
        // the game's packs folder only when the game's program is there: else it would be the Workshop's own folder, where the game never looks
        Packs = [.. PackList.Find(places.HasProgram ? [places.LanguagesFolder] : [], settings.RecentPacks.Where(Directory.Exists)).Where(p => !places.IsSample(p.Folder))];
        _last = settings.RecentPacks.FirstOrDefault(p => Packs.Any(k => Same(k.Folder, p)));
        _notice = settings.Notice;
        _labels = PackLabels.Of(places.HasProgram ? places.ProgramFolder : null, Packs.Where(IsOwn).Select(p => p.Folder), Packs.Where(p => !IsOwn(p)).Select(p => p.Folder));
        _filter.TextChanged += (_, _) => FillRows();
    }

    /// <summary>The packs listed (the samples apart).</summary>
    public IReadOnlyList<PackSummary> Packs { get; }

    /// <summary>The pack Enter opens: the last opened, else the newest; null when none is listed.</summary>
    public string? First => _last ?? Packs.FirstOrDefault()?.Folder;

    /// <summary>The status line's words: how many packs, and where they were looked for.</summary>
    public string Searched => $"{Packs.Count:N0} pack{(Packs.Count == 1 ? "" : "s")} · looking in "
        + (_places.HasProgram ? $"the game's {LanguagesPath} folder and the folders you opened" : "the folders you opened (no game program known)");

    /// <summary>The page.</summary>
    public Control Build()
    {
        var body = new StackPanel { Width = Column, Margin = new Thickness(0, 24, 0, 32), HorizontalAlignment = HorizontalAlignment.Center };
        if (!_places.HasProgram)
        {
            body.Children.Add(Spaced(NoProgram(_places, _actions.ChooseProgram), 16));
        }
        if (_game is null)
        {
            body.Children.Add(Spaced(NoGame(_actions.ChooseGame), 16));
        }
        if (_notice is not null)
        {
            body.Children.Add(Spaced(WorkshopTheme.Notice("Settings are not beside the Workshop", _notice), 16));
        }
        body.Children.Add(Head());
        FillRows();
        body.Children.Add(new Border
        {
            BorderBrush = WorkshopTheme.Brush(WorkshopTheme.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10),
            Background = WorkshopTheme.Brush(WorkshopTheme.Side), ClipToBounds = true, Child = _rows,
        });
        body.Children.Add(SamplesSection());
        body.Children.Add(FontsSection());
        var page = new DockPanel();
        var banner = Banner();
        DockPanel.SetDock(banner, Dock.Top);
        page.Children.Add(banner);
        page.Children.Add(new ScrollViewer { Content = body });
        return page;
    }

    /// <summary>The notice when the game's program is not beside the Workshop: where the Workshop is, where it belongs, and Choose.</summary>
    internal static Border NoProgram(WorkshopPlaces places, Action choose) => WorkshopTheme.Notice(
        "The game's program is not beside the Workshop",
        $"This Workshop is in {Path.TrimEndingDirectorySeparator(places.WorkshopFolder)}, and {GamePlay.ProgramFile} is not in the folder above it. The "
        + $"Workshop belongs in the game's program folder, as its {GamePlay.WorkshopFolderName} folder (unzip its download where {GamePlay.ProgramFile} is). "
        + $"Until then, choose the game's program folder: the Workshop then makes and lists your packs in its {LanguagesPath}, the only place the game "
        + "looks for them, and Play in game starts it.",
        WorkshopTheme.Primary("Choose the game's program folder…", choose));

    /// <summary>The notice when no game folder is known: the editor has the program's own words only; Choose the game folder.</summary>
    internal static Border NoGame(Action choose) => WorkshopTheme.Notice(
        "No game folder known",
        "The Workshop has not found your Wizards & Warriors folder, so the editor shows only the program's own words, not the game's texts (the NPCs, the "
        + "guildmasters, the names, the narration). Choose the folder that holds deep6.exe and the game's data files; the open pack is read again with "
        + "the game's texts.",
        WorkshopTheme.Primary("Choose the game folder…", choose));

    /// <summary>The Workshop and game versions in the banner.</summary>
    public static string Versions() => $"Workshop {WorkshopVersion.Current} · {ProductVersion.Name} {WorkshopVersion.Clean(ProductVersion.Text)}";

    // ---------------------------------------------------------------- the banner
    // the launcher's painting as a strip, darkened to the left and below for the words; the program's icon, the title in Cinzel, the subtitle, the links
    private Border Banner()
    {
        var band = new Grid { Height = 136, ClipToBounds = true };
        band.Children.Add(new Image { Source = WorkshopTheme.Banner, Stretch = Stretch.UniformToFill, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center });
        var bg = WorkshopTheme.Bg;
        Color A(double a) => Color.FromArgb((byte)(a * 255), bg.R, bg.G, bg.B);
        band.Children.Add(new Border { Background = Gradient(Across, (A(.95), 0), (A(.82), .38), (A(.45), .7), (A(.3), 1)) });
        band.Children.Add(new Border { Background = Gradient((new RelativePoint(0, 1, RelativeUnit.Relative), new RelativePoint(0, 0, RelativeUnit.Relative)), (A(.9), 0), (A(0), .6)) });
        var inner = new Grid { Width = Column, HorizontalAlignment = HorizontalAlignment.Center, ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        inner.Children.Add(new Border
        {
            Width = 84, Height = 84, CornerRadius = new CornerRadius(42), ClipToBounds = true, VerticalAlignment = VerticalAlignment.Center,
            BorderBrush = WorkshopTheme.Brush(WorkshopTheme.Alpha(WorkshopTheme.Accent, 0x90)), BorderThickness = new Thickness(1.5),
            BoxShadow = new BoxShadows(new BoxShadow { OffsetY = 6, Blur = 20, Color = Color.FromArgb(0x8C, 0, 0, 0) }),
            Child = new Image { Source = WorkshopTheme.Emblem, Stretch = Stretch.UniformToFill },
        });
        var words = Title();
        Grid.SetColumn(words, 1);
        inner.Children.Add(words);
        var links = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        foreach (var (icon, address, tip) in new[]
        {
            ("github", Repository, "The project on GitHub: the source and the releases"),
            ("alert", Issues, "Report a problem on GitHub (nothing is sent from here)"),
        })
        {
            var button = WorkshopTheme.Ghost(null, icon, () => _actions.Web(address), tip);
            button.Background = WorkshopTheme.Brush(A(.45));
            button.Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted);
            links.Children.Add(button);
        }
        Grid.SetColumn(links, 2);
        inner.Children.Add(links);
        band.Children.Add(inner);
        return new Border { Child = band, BorderBrush = WorkshopTheme.Brush(WorkshopTheme.Line), BorderThickness = new Thickness(0, 0, 0, 1) };
    }

    // left to right
    private static (RelativePoint, RelativePoint) Across => (new RelativePoint(0, 0, RelativeUnit.Relative), new RelativePoint(1, 0, RelativeUnit.Relative));

    // Keep the game title above the Workshop name, beta badge and versions.
    private static StackPanel Title()
    {
        var words = new StackPanel { Margin = new Thickness(18, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(new TextBlock { Text = "Wizards & Warriors", FontFamily = WorkshopTheme.TitleFont, FontWeight = FontWeight.Bold, FontSize = 34, Foreground = WorkshopTheme.Brush(Color.Parse("#efe4c8")) });
        words.Children.Add(new Border
        {
            Height = 1, Width = 320, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 0),
            Background = Gradient(Across, (WorkshopTheme.Alpha(WorkshopTheme.Accent, 0xC0), 0), (WorkshopTheme.Alpha(WorkshopTheme.Accent, 0), 1)),
        });
        words.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 14, Margin = new Thickness(0, 8, 0, 0),
            Children =
            {
                new TextBlock { Text = WorkshopVersion.Name + " · translations and language packs", FontSize = 12.5, Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted), VerticalAlignment = VerticalAlignment.Center },
                WorkshopTheme.BetaBadge(),
                new TextBlock { Text = Versions(), FontSize = 12.5, Foreground = WorkshopTheme.Brush(WorkshopTheme.Faint), VerticalAlignment = VerticalAlignment.Center },
            },
        });
        return words;
    }

    // a straight gradient between two points through the stops given (colour, place)
    private static LinearGradientBrush Gradient((RelativePoint From, RelativePoint To) line, params (Color Colour, double At)[] stops)
    {
        var brush = new LinearGradientBrush { StartPoint = line.From, EndPoint = line.To };
        foreach (var (colour, at) in stops)
        {
            brush.GradientStops.Add(new GradientStop(colour, at));
        }
        return brush;
    }

    // ---------------------------------------------------------------- the packs
    // "Translation packs", its line and the guide's link; the filter, Open folder… and New pack at the right
    private Grid Head()
    {
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto"), Margin = new Thickness(0, 4, 0, 16) };
        var guide = WorkshopTheme.Link("New to translating? Read the translator's guide", _actions.Guide,
            "Step by step, for translators who are not programmers (TRANSLATING.md, in the Workshop's docs folder)");
        guide.Margin = new Thickness(0, 4, 0, 0);
        head.Children.Add(new StackPanel
        {
            Children =
            {
                new TextBlock { Text = "Translation packs", FontSize = 15, FontWeight = FontWeight.SemiBold },
                new TextBlock { Text = "Pick up where you left off, or start a new language.", FontSize = 12, Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted), Margin = new Thickness(0, 2, 0, 0) },
                guide,
            },
        });
        _filter.Margin = new Thickness(0, 0, 12, 0);
        _filter.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(_filter, 1);
        head.Children.Add(_filter);
        var open = WorkshopTheme.Plain("Open folder…", _actions.Browse, "Open a language pack's folder from anywhere (the one with pack.json) · Ctrl+O", "folder");
        open.Margin = new Thickness(0, 0, 8, 0);
        Grid.SetColumn(open, 2);
        head.Children.Add(open);
        var create = WorkshopTheme.Primary("New pack", _actions.New, "plus", "Make a new language pack · Ctrl+N");
        Grid.SetColumn(create, 3);
        head.Children.Add(create);
        return head;
    }

    // the table's heading and the packs the filter lets through, the last opened first, then the newest
    private void FillRows()
    {
        _rows.Children.Clear();
        var header = Row(36);
        string[] heads = ["Language", "Pack", "Progress", "Changed", ""];
        for (var k = 0; k < heads.Length; k++)
        {
            var t = new TextBlock { Text = heads[k], FontSize = 12, Foreground = WorkshopTheme.Brush(WorkshopTheme.Faint), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(t, k);
            header.Children.Add(t);
        }
        _rows.Children.Add(WorkshopTheme.Lined(header));
        var q = _filter.Text?.Trim() ?? "";
        var shown = Packs.Where(p => q.Length == 0 || $"{p.Name} {p.Language} {p.Author} {Languages.Of(p.Language)}".Contains(q, StringComparison.CurrentCultureIgnoreCase))
            .OrderBy(p => IsLast(p) ? 0 : 1).ThenByDescending(p => p.Changed).ToList();
        if (shown.Count == 0)
        {
            _rows.Children.Add(Empty());
            return;
        }
        for (var k = 0; k < shown.Count; k++)
        {
            var row = PackRow(shown[k]);
            _rows.Children.Add(k < shown.Count - 1 ? WorkshopTheme.Lined(row) : row);
        }
    }

    // no pack, or none the filter lets through: what to do
    private StackPanel Empty()
    {
        var none = Packs.Count == 0;
        var says = !none ? "Clear the filter to see all your packs."
            : _places.HasProgram ? $"No pack yet. New pack makes one in {_places.LanguagesFolder}, where the game finds it."
            : $"No pack yet. New pack asks for the game's program folder first: the game looks for packs only in that folder's {LanguagesPath}.";
        return new StackPanel
        {
            Margin = new Thickness(24, 28),
            HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                new TextBlock { Text = none ? "No translation pack yet" : "No pack matches the filter", FontSize = 13, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center },
                new TextBlock { Text = says, FontSize = 12, Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted), Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center },
            },
        };
    }

    private static Grid Row(double height) => new()
    {
        Height = height,
        ColumnDefinitions = new ColumnDefinitions("1.5*,1.6*,200,120,28"),
        ColumnSpacing = 16,
        Margin = new Thickness(16, 0),
    };

    private bool IsLast(PackSummary pack) => _last is not null && Same(pack.Folder, _last);

    private static bool Same(string a, string b) =>
        string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)), StringComparison.OrdinalIgnoreCase);

    // a pack's row: its language badge and names, its name and folder, its progress, when it changed, an arrow; the whole row opens it
    private Border PackRow(PackSummary pack)
    {
        var last = IsLast(pack);
        var row = Row(60);
        var language = Languages.Of(pack.Language);
        row.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                WorkshopTheme.LanguageBadge(pack.Language, 32, last),
                Lines(language?.Native ?? pack.Language, (language is null ? "" : language.English + " · ") + pack.Language, 14, FontWeight.SemiBold),
            },
        });
        var name = NameCell(pack);
        ToolTip.SetTip(name, pack.Folder);
        Grid.SetColumn(name, 1);
        row.Children.Add(name);
        var n = CultureInfo.InvariantCulture;
        var progress = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                WorkshopTheme.Bar(_total > 0 ? (double)pack.Translated / _total : 0, 200),
                new TextBlock
                {
                    Text = _total > 0 ? $"{Math.Min(pack.Translated, _total).ToString("N0", n)} of {_total.ToString("N0", n)}" : $"{pack.Translated.ToString("N0", n)} translated",
                    FontSize = 12, Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted), Margin = new Thickness(0, 6, 0, 0),
                },
            },
        };
        Grid.SetColumn(progress, 2);
        row.Children.Add(progress);
        var changed = Lines(When(pack.Changed), last ? "last opened" : "", 12, FontWeight.Normal);
        ((TextBlock)changed.Children[0]).Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted);
        Grid.SetColumn(changed, 3);
        row.Children.Add(changed);
        var go = WorkshopIcons.Make(last ? "arrow-right" : "chevron-right", 16, WorkshopTheme.Brush(last ? WorkshopTheme.Accent : WorkshopTheme.Faint));
        Grid.SetColumn(go, 4);
        row.Children.Add(go);
        var cell = Clickable(row, last, () => _actions.Open(pack.Folder), last ? "Continue with this pack (Enter)" : "Open this pack");
        if (!IsOwn(pack))
        {
            cell.ContextMenu = ForgetMenu(pack.Folder);
        }
        return cell;
    }

    // a pack found in the game's packs folder is found afresh each time; any other is remembered from an earlier open
    private bool IsOwn(PackSummary pack) =>
        _places.HasProgram && Path.GetFullPath(pack.Folder).StartsWith(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(_places.LanguagesFolder)) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    // the pack's name (with a chip when remembered from outside the game's packs) over its author and the folder's distinguishing part
    private StackPanel NameCell(PackSummary pack)
    {
        var first = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        first.Children.Add(new TextBlock { Text = pack.Name, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
        if (!IsOwn(pack))
        {
            var chip = WorkshopTheme.Pill("opened from elsewhere", WorkshopTheme.Muted, WorkshopTheme.Alpha(WorkshopTheme.Muted, 0x30));
            ToolTip.SetTip(chip, "Not in the game's packs folder: the Workshop remembers it from an earlier open (right-click the row: Remove from list)");
            first.Children.Add(chip);
        }
        if (pack.Pictures.Count > 0)
        {
            // the pictures it draws in place of the game's (textures/NAME.png): a count, the names in the tip
            var pictures = WorkshopTheme.Pill(pack.Pictures.Count == 1 ? "1 picture" : $"{pack.Pictures.Count} pictures", WorkshopTheme.Muted,
                WorkshopTheme.Alpha(WorkshopTheme.Muted, 0x30));
            ToolTip.SetTip(pictures, "Drawn in place of the game's pictures of these names (its textures folder):\n" + string.Join("\n", pack.Pictures.Take(30))
                + (pack.Pictures.Count > 30 ? $"\n... and {pack.Pictures.Count - 30} more" : ""));
            first.Children.Add(pictures);
        }
        if (pack.NewToDo > 0)
        {
            // the texts a later version of the game added since the pack was made, still to do (the editor's first section and its filter New list them)
            var fresh = WorkshopTheme.Pill($"{pack.NewToDo.ToString("N0", CultureInfo.InvariantCulture)} new since {pack.MadeFor}", WorkshopTheme.Accent,
                WorkshopTheme.AccentSoft);
            ToolTip.SetTip(fresh, $"Texts the game added after the version this pack was made for ({pack.MadeFor}) that it does not translate yet: "
                + "the editor's first section and its filter New list them");
            first.Children.Add(fresh);
        }
        var cell = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        cell.Children.Add(first);
        cell.Children.Add(new TextBlock
        {
            Text = (pack.Author is { Length: > 0 } a ? a + " · " : "") + _labels.GetValueOrDefault(pack.Folder, pack.Folder), FontSize = 12,
            Foreground = WorkshopTheme.Brush(WorkshopTheme.Faint), TextTrimming = TextTrimming.CharacterEllipsis,
        });
        return cell;
    }

    // right-click on a remembered pack: Remove from list (the folder and its files stay)
    private ContextMenu ForgetMenu(string folder)
    {
        var item = new MenuItem { Header = "Remove from list", Icon = WorkshopIcons.Make("x", 15) };
        ToolTip.SetTip(item, "Forget this pack here; nothing is deleted on disk");
        item.Click += (_, _) => _actions.Forget(folder);
        return new ContextMenu { Items = { item } };
    }

    // a row that opens something when clicked: lighter under the pointer, the last opened in the soft accent with a mark at its left
    private static Border Clickable(Control row, bool lit, Action open, string tip)
    {
        var rest = lit ? WorkshopTheme.Brush(WorkshopTheme.AccentSoft) : Brushes.Transparent;
        var cell = new Border
        {
            Child = row,
            Background = rest,
            BorderBrush = WorkshopTheme.Brush(WorkshopTheme.Accent),
            BorderThickness = new Thickness(lit ? 2 : 0, 0, 0, 0),
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        ToolTip.SetTip(cell, tip);
        cell.PointerEntered += (_, _) => cell.Background = WorkshopTheme.Brush(lit ? WorkshopTheme.Alpha(WorkshopTheme.Accent, 0x38) : WorkshopTheme.Hover);
        cell.PointerExited += (_, _) => cell.Background = rest;
        cell.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(cell).Properties.IsLeftButtonPressed)
            {
                open();
            }
        };
        return cell;
    }

    // two lines: the first plain, the second faint (left out when empty)
    private static StackPanel Lines(string first, string second, double size, FontWeight weight)
    {
        var lines = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        lines.Children.Add(new TextBlock { Text = first, FontSize = size, FontWeight = weight, TextTrimming = TextTrimming.CharacterEllipsis });
        if (second.Length > 0)
        {
            lines.Children.Add(new TextBlock { Text = second, FontSize = 12, Foreground = WorkshopTheme.Brush(WorkshopTheme.Faint), TextTrimming = TextTrimming.CharacterEllipsis });
        }
        return lines;
    }

    // ---------------------------------------------------------------- the samples and the fonts
    // the shelf (a few of the program's own words in three languages): each to play, or to start a pack from (a copy in the game's packs/languages)
    private StackPanel SamplesSection()
    {
        var section = Section("Samples", "A few of the program's own words (the main menu, the pause menu, the settings) in three languages, to see what a "
            + "pack looks like. Play one in the game, or start your own pack from it: a copy in the game's packs, yours to change (the samples themselves never change).");
        var samples = PackList.Find([_places.SamplesFolder], []).OrderBy(p => p.Language, StringComparer.Ordinal).ToList();
        section.Children.Add(samples.Count == 0
            ? WorkshopTheme.Note("The shelf is empty (examples/sample-languages beside the Workshop).")
            : WorkshopTheme.Table([.. samples.Select(SampleRow)]));
        return section;
    }

    private Grid SampleRow(PackSummary sample)
    {
        var row = new Grid { Height = 48, ColumnDefinitions = new ColumnDefinitions("1.4*,1.7*,Auto,Auto"), ColumnSpacing = 12, Margin = new Thickness(16, 0) };
        row.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                WorkshopTheme.LanguageBadge(sample.Language, 28),
                new TextBlock { Text = Languages.Of(sample.Language)?.English ?? sample.Language, FontSize = 13, VerticalAlignment = VerticalAlignment.Center },
            },
        });
        var name = new TextBlock { Text = sample.Name, FontSize = 13, Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        ToolTip.SetTip(name, sample.Folder);
        Grid.SetColumn(name, 1);
        row.Children.Add(name);
        var play = WorkshopTheme.Plain("Play", () => _actions.Play(sample.Folder), "Start the game with this sample (its test saves are kept apart from your games)", "play");
        Grid.SetColumn(play, 2);
        row.Children.Add(play);
        var start = WorkshopTheme.Primary("Start from this sample", () => _actions.StartFrom(sample.Folder), "plus",
            "Your own pack, starting as a copy of this sample in the game's packs folder (you name it); the sample stays as it is");
        Grid.SetColumn(start, 3);
        row.Children.Add(start);
        return row;
    }

    // the font builder's place, as on Darklands Restoration's start page
    private static StackPanel FontsSection() => Section("Fonts", "The game's fonts hold English letters only. Open a pack and choose … › Font pack… to build your "
        + "language's accented Latin letters in the game's own pixel style from your game files; a new pack offers it as it is made. Letters still missing are "
        + "drawn in HD text. A shared pack may include its built pixel-fonts folder. Greek and Cyrillic "
        + "are always drawn in HD; Chinese, Japanese and Korean in HD with a face of the pack's own.");

    // a section under the table: its heading and its words
    private static StackPanel Section(string heading, string words) => new()
    {
        Margin = new Thickness(0, 28, 0, 0),
        Children =
        {
            new TextBlock { Text = heading, FontSize = 15, FontWeight = FontWeight.SemiBold },
            new TextBlock { Text = words, FontSize = 12, Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 12), LineHeight = 18 },
        },
    };

    // a control with room under it
    private static Control Spaced(Control c, double below)
    {
        c.Margin = new Thickness(0, 0, 0, below);
        return c;
    }

    // "Today, 16:42", "Yesterday", "18 Nov", "18 Nov 2025"
    private static string When(DateTime at)
    {
        var today = DateTime.Today;
        return at.Date == today ? "Today, " + at.ToString("HH:mm", CultureInfo.InvariantCulture)
            : at.Date == today.AddDays(-1) ? "Yesterday"
            : at.Year == today.Year ? at.ToString("d MMM", CultureInfo.InvariantCulture)
            : at.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
    }
}
