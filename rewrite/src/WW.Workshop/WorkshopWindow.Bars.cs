using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using WW.Host.Common;
using WW.Workshop.Text;

namespace WW.Workshop;

// new: Darklands Restoration's WorkshopWindow (its top bar, crumb, … menu, status line keys, window title and keys), for this program's pages
internal sealed partial class WorkshopWindow
{
    /// <summary>The start page shown, or null in the editor (the tests read it).</summary>
    internal StartPage? Start => _start;

    // the start page: the Workshop's name and the game folder in the top bar
    private void ShowStart()
    {
        _editor = null;
        _start = new StartPage(_places, _settings, _game, TextCount(), new StartActions(OpenPack, () => _ = NewPack(), () => _ = BrowsePack(),
            folder => _ = Play(folder), folder => _ = StartFrom(folder), () => _ = ChooseProgram(), () => _ = ChooseGame(), () => Reveal(_places.Guide), Web, Forget));
        _brand.Content = Brand(new TextBlock { Text = WorkshopVersion.Name, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center }, WorkshopTheme.BetaBadge());
        _toolbar.Children.Clear();
        var game = WorkshopTheme.Ghost(_game ?? "Find the game…", "gamepad", () => _ = ChooseGame(), "The folder of your Wizards & Warriors (the one with deep6.exe)");
        game.Foreground = WorkshopTheme.Brush(_game is null ? WorkshopTheme.Warn : WorkshopTheme.Muted);
        _toolbar.Children.Add(game);
        _toolbar.Children.Add(MoreMenu());
        _page.Content = _start.Build();
        Keys(("Open the last pack", ["Enter"]), ("New pack", ["Ctrl", "N"]));
        _where.Text = "";
        Titled();
        Say(!_places.HasProgram ? "The game's program is not beside the Workshop: choose its folder."
            : _game is null ? "No game folder: choose it (Choose the game folder…, or … › Game folder…)."
            : _start.Searched);
    }

    // a remembered pack dropped from the list: the page is shown again without it
    private void Forget(string folder)
    {
        if (_settings.Forget(Path.GetFullPath(folder)))
        {
            _settings.Save();
        }
        ShowStart();
    }

    // the editor over the pack in a folder
    internal void OpenPack(string folder)
    {
        if (_places.IsSample(folder))
        {
            Say("A sample is not changed in place: Start from this sample makes your own copy.");
            return;
        }
        try
        {
            var project = TextProject.Open(folder, GameFiles());
            _editor = new TextEditorView(project, Say);
            _editor.Edited += Titled;
            _start = null;
            _settings.Opened(Path.GetFullPath(folder));
            _settings.Save();
            EditorToolbar(project);
            _page.Content = _game is null ? WithNoGameNotice(_editor.View) : _editor.View;
            Keys(("Save", ["Ctrl", "S"]));
            _where.Text = $"Game {_game ?? "not found"} · Pack {project.Folder}";
            ToolTip.SetTip(_where, _where.Text);
            Titled();
            var (done, all) = project.Progress();
            Say($"Opened {folder}: {done:N0} of {all:N0} texts done.");
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Say($"{folder} cannot be opened: {e.Message}");
        }
    }

    // the editor under the notice that no game folder is known (the program's own words only), with its Choose the game folder… button
    private DockPanel WithNoGameNotice(Control editor)
    {
        var notice = StartPage.NoGame(() => _ = ChooseGame());
        notice.Margin = new Thickness(12, 10, 12, 4);
        DockPanel.SetDock(notice, Dock.Top);
        return new DockPanel { Children = { notice, editor } };
    }

    // the editor's top bar: "Packs › Русский ru Beta" at the left; the pack's actions, the … menu and Play in game at the right
    private void EditorToolbar(TextProject project)
    {
        var back = WorkshopTheme.Ghost("Packs", "home", () => _ = Leave(), "Back to the start page and all packs");
        back.Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted);
        back.Padding = new Thickness(8, 4);
        var language = Languages.Of(project.Language);
        var name = new TextBlock { Text = language?.Native ?? project.Language, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(name, $"{project.Name} · {project.Folder}");
        _brand.Content = Brand(back, WorkshopIcons.Make("chevron-right", 14, WorkshopTheme.Brush(WorkshopTheme.Faint)), name,
            WorkshopTheme.Pill(project.Language, WorkshopTheme.Muted, WorkshopTheme.Raised), WorkshopTheme.BetaBadge());
        _toolbar.Children.Clear();
        _toolbar.Children.Add(WorkshopTheme.Ghost("Save", "save", Save, "Save the pack's files (Ctrl+S)"));
        var check = WorkshopTheme.Ghost("Check", "check-circle", () => _ = Check(), "Save, then run the game's own check of the pack (F8: the next text with a problem)");
        _checkPill.Margin = new Thickness(6, 0, 0, 0);
        ((Panel)check.Content!).Children.Add(_checkPill);
        ShowProblems(project.Entries.Count(e => e.State == TextState.Problem));
        _toolbar.Children.Add(check);
        _toolbar.Children.Add(WorkshopTheme.Ghost("Pictures", "image", () => _ = Pictures(), "The game's pictures with words: the pack's own ones, and the game's to start from"));
        _toolbar.Children.Add(WorkshopTheme.Ghost("Subtitles", "film", () => _ = SubtitlesOfMovies(), "The narrated movies' subtitles: start from the timing template, write the words"));
        _toolbar.Children.Add(WorkshopTheme.Ghost("Glossary", "book", () => _ = Glossary(), "The pack's terms and their translations"));
        _toolbar.Children.Add(WorkshopTheme.Ghost("Export", "upload", () => _ = Export(), "The texts with their context in a file: JSON, CSV or XLIFF (Ctrl+E)"));
        _toolbar.Children.Add(WorkshopTheme.Ghost("Import", "download", () => _ = Import(), "A file the export wrote, translated (Ctrl+I)"));
        _toolbar.Children.Add(WorkshopTheme.Ghost("Copy for AI", "copy", () => _ = CopyForAi(), "This group's texts as a request for an AI chat, on the clipboard"));
        _toolbar.Children.Add(WorkshopTheme.Ghost("Paste result", "clipboard", () => _ = PasteResult(), "The AI's answer from the clipboard, imported"));
        _toolbar.Children.Add(MoreMenu());
        var play = WorkshopTheme.Primary("Play in game", () => _ = Play(project.Folder), "play", "Saves, then starts the game with this pack (its own saves, in the pack's .workshop folder)");
        play.Margin = new Thickness(8, 0, 0, 0);
        _toolbar.Children.Add(play);
    }

    // the problems the check found, as a count on the Check button (none: hidden)
    private void ShowProblems(int count)
    {
        ((TextBlock)_checkPill.Child!).Text = count.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        _checkPill.IsVisible = count > 0;
    }

    // the top bar's left: the program's icon, then the parts given
    private static StackPanel Brand(params Control[] parts)
    {
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        brand.Children.Add(new Border
        {
            Width = 24, Height = 24, CornerRadius = new CornerRadius(12), ClipToBounds = true, Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center,
            Child = new Image { Source = WorkshopTheme.Emblem, Stretch = Stretch.UniformToFill },
        });
        foreach (var part in parts)
        {
            brand.Children.Add(part);
        }
        return brand;
    }

    // the … menu: what is not on the bar, each with its icon (and its key)
    private Button MoreMenu()
    {
        var menu = new MenuFlyout();
        var pack = _editor is not null;
        void Item(string text, string icon, Action click, bool enabled = true, string? key = null)
        {
            var item = new MenuItem { Header = text, Icon = WorkshopIcons.Make(icon, 15), IsEnabled = enabled, InputGesture = key is null ? null : KeyGesture.Parse(key) };
            item.Click += (_, _) => click();
            menu.Items.Add(item);
        }
        Item("New pack…", "plus", () => _ = Leaving(NewPack), key: "Ctrl+N");
        Item("Open a pack folder…", "folder", () => _ = Leaving(BrowsePack), key: "Ctrl+O");
        Item("All packs", "home", () => _ = Leave(), pack);
        menu.Items.Add(new Separator());
        Item("Variables…", "braces", () => _ = Variables(), pack);
        Item("Notes for translators and AI…", "notes", () => _ = Notes(), pack);
        Item("Font pack…", "type", () => _ = FontPack(), pack);
        Item("Open the pack's folder", "folder", () => Reveal(_editor?.Project.Folder), pack);
        menu.Items.Add(new Separator());
        Item("Game folder…", "gamepad", () => _ = ChooseGame());
        Item("Translator's guide", "book", () => Reveal(_places.Guide));
        Item("Report a problem…", "alert", () => Web(StartPage.Issues));
        Item($"About: {WorkshopVersion.Label}", "globe", () => Say($"{WorkshopVersion.Label} supports {ProductVersion.Name} and Wizards & Warriors Enhanced {WorkshopVersion.NeedsGame} or later."));
        var more = WorkshopTheme.Ghost(null, "more", () => { }, "More");
        more.Flyout = menu;
        return more;
    }

    // the status line's keys at its right: each hint's words and its keycaps
    private void Keys(params (string Words, string[] Keys)[] hints)
    {
        _keys.Children.Clear();
        foreach (var (words, keys) in hints)
        {
            _keys.Children.Add(WorkshopTheme.Shortcut(words, keys));
        }
    }

    // the window's title: the Workshop's name and version (a beta said so), the pack's language and folder, "(not saved)"
    private void Titled()
    {
        var title = WorkshopVersion.Label + (WorkshopVersion.IsBeta ? " (Beta)" : "");
        if (_editor?.Project is { } project)
        {
            var unsaved = project.Dirty || _editor.Marks.Dirty;
            title += $" — {project.Language} · {Path.GetFileName(Path.TrimEndingDirectorySeparator(project.Folder))}{(unsaved ? " (not saved)" : "")}";
        }
        Title = title;
    }

    // the window's keys (before a text box takes them): Ctrl+S, Ctrl+N, Ctrl+O, Ctrl+E, Ctrl+I; Enter on the start page opens the last pack
    private void OnKey(object? sender, KeyEventArgs e)
    {
        var ctrl = e.KeyModifiers == KeyModifiers.Control;
        Action? act = e.Key switch
        {
            Key.S when ctrl && _editor is not null => Save,
            Key.N when ctrl => () => _ = Leaving(NewPack),
            Key.O when ctrl => () => _ = Leaving(BrowsePack),
            Key.E when ctrl && _editor is not null => () => _ = Export(),
            Key.I when ctrl && _editor is not null => () => _ = Import(),
            Key.Enter when e.KeyModifiers == KeyModifiers.None && _start?.First is { } first && FocusManager?.GetFocusedElement() is not TextBox => () => OpenPack(first),
            _ => null,
        };
        if (act is not null)
        {
            act();
            e.Handled = true;
        }
    }

    // an action that may leave the open pack (a new pack, another folder): its unsaved words saved or left first
    private async Task Leaving(Func<Task> act)
    {
        if (await SavedOrLeft())
        {
            await act();
        }
    }

    // how many texts a pack has over the game known (the start page's "N of M"), counted once per game folder; 0 when it cannot be read
    private int TextCount()
    {
        if (_textCount is { } known && known.Game == _game)
        {
            return known.Count;
        }
        try
        {
            _textCount = (_game, TextProject.TextCount(GameFiles()));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            _textCount = (_game, 0);
        }
        return _textCount.Value.Count;
    }

    // a web address in the system's browser
    private void Web(string address) => _ = Launcher.LaunchUriAsync(new Uri(address));

    // the window's keys are heard before the text boxes (Tunnel), so Ctrl+S saves while typing
    private void ListenToKeys() => AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
}
