using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using WW.Host.Common;
using WW.Runner.Assets;
using WW.Workshop.Text;

namespace WW.Workshop;

/// <summary>
/// The Workshop's window, as Darklands Restoration's: a slim top bar (on the start page the Workshop's name and the game folder; over a pack the way back,
/// the pack's language and its badge, and Save, Check with its count of problems, Glossary, Export, Import, Copy for AI, Paste result, the … menu and
/// Play in game), the start page or the text editor, and the status line with the keys of the page at its right. <c>--game DIR</c> names the game folder
/// and a folder argument opens that pack. Keys: Ctrl+S save, Ctrl+N new pack, Ctrl+O open a pack folder, Ctrl+E export, Ctrl+I import, and on the start
/// page Enter opens the last pack.
/// </summary>
// new: Darklands Restoration's Darklands.Workshop.WorkshopWindow (the same author's, GPL-3.0; rewrite/PROVENANCE.md): its top bar, crumb, status line,
// keys and title; without its Cards page
internal sealed partial class WorkshopWindow : Window
{
    private WorkshopPlaces _places;
    private readonly WorkshopSettings _settings;
    private readonly Func<ProcessStartInfo, bool> _startProcess;
    private readonly ContentControl _page = new();
    private readonly ContentControl _brand = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _toolbar = new() { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _status = new() { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 16, 0) };
    private readonly TextBlock _where = new() { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly StackPanel _keys = new() { Orientation = Orientation.Horizontal, Spacing = 14, VerticalAlignment = VerticalAlignment.Center };
    private readonly Border _checkPill = WorkshopTheme.Pill("", WorkshopTheme.BadLight, WorkshopTheme.Alpha(WorkshopTheme.Bad, 0x26));
    private string? _game;
    private TextEditorView? _editor;
    private StartPage? _start;
    private (string? Game, int Count)? _textCount;
    private bool _closing;

    /// <summary>The window for the Workshop in <paramref name="places"/>, with its <paramref name="settings"/> and command line <paramref name="args"/>.</summary>
    public WorkshopWindow(WorkshopPlaces places, WorkshopSettings settings, IReadOnlyList<string> args, Func<ProcessStartInfo, bool>? startProcess = null)
    {
        _places = places;
        _settings = settings;
        _startProcess = startProcess ?? (start => Process.Start(start) is not null);
        Width = 1280;
        Height = 820;
        MinWidth = 960;
        MinHeight = 560;
        Icon = WorkshopTheme.Icon();
        FontFamily = WorkshopTheme.UiFont;
        FontSize = 13;
        Background = WorkshopTheme.Brush(WorkshopTheme.Bg);
        Foreground = WorkshopTheme.Brush(WorkshopTheme.Text);
        var given = Option(args, "--game");
        _game = GameFolderSearch.GameFolderIn(given) ?? GameFolderSearch.GameFolderIn(settings.GameFolder) ?? places.FindGame(places.ProgramFolder);
        Content = Frame();
        ListenToKeys();
        Closing += OnClosing;
        var pack = args.Where((a, i) => !a.StartsWith("--", StringComparison.Ordinal) && (i == 0 || args[i - 1] != "--game")).FirstOrDefault();
        if (pack is not null && Directory.Exists(pack))
        {
            OpenPack(pack);
        }
        else
        {
            ShowStart();
        }
    }

    // the top bar, the page and the status line
    private DockPanel Frame()
    {
        var bar = new DockPanel { Height = 46, Margin = new Thickness(12, 0) };
        DockPanel.SetDock(_toolbar, Dock.Right);
        bar.Children.Add(_toolbar);
        bar.Children.Add(_brand);
        var top = new Border { Child = bar, Background = WorkshopTheme.Brush(WorkshopTheme.Side), BorderBrush = WorkshopTheme.Brush(WorkshopTheme.Line), BorderThickness = new Thickness(0, 0, 0, 1) };
        _status.Foreground = WorkshopTheme.Brush(WorkshopTheme.Faint);
        _where.Foreground = WorkshopTheme.Brush(WorkshopTheme.Faint);
        // the folders at most half the window's width, cut with "…" (whole in their tip); the message keeps its room, whole in its tip
        SizeChanged += (_, e) => _where.MaxWidth = e.NewSize.Width / 2;
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, VerticalAlignment = VerticalAlignment.Center, Children = { _keys, _where } };
        var line = new DockPanel { Height = 28, Margin = new Thickness(12, 0) };
        DockPanel.SetDock(right, Dock.Right);
        line.Children.Add(right);
        line.Children.Add(_status);
        var foot = new Border { Child = line, Background = WorkshopTheme.Brush(WorkshopTheme.Side), BorderBrush = WorkshopTheme.Brush(WorkshopTheme.Line), BorderThickness = new Thickness(0, 1, 0, 0) };
        var root = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(foot, Dock.Bottom);
        root.Children.Add(top);
        root.Children.Add(foot);
        root.Children.Add(_page);
        return root;
    }

    /// <summary>The editor shown, or null on the start page (the tests read it).</summary>
    internal TextEditorView? Editor => _editor;

    /// <summary>Where the Workshop works now (the game's program folder may have been chosen; the tests read it).</summary>
    internal WorkshopPlaces Places => _places;

    /// <summary>The page shown: the start page, or the editor with the notice above it when no game folder is known (the tests read it).</summary>
    internal Control? Page => _page.Content as Control;

    /// <summary>The status line's words (the tests read it).</summary>
    internal string StatusText => _status.Text ?? "";

    // a command-line option's value
    private static string? Option(IReadOnlyList<string> args, string name)
    {
        for (var i = 0; i + 1 < args.Count; i++)
        {
            if (args[i] == name)
            {
                return args[i + 1];
            }
        }
        return null;
    }

    /// <summary>The game files the editor reads: the game folder's, or none.</summary>
    private IGameFiles GameFiles() => _game is not null ? new DirectoryGameFiles(_game) : new NoGameFiles();

    // saves the pack, its marks and its glossary
    private void Save()
    {
        if (_editor is null)
        {
            return;
        }
        try
        {
            _editor.Project.Save();
            _editor.Marks.Save(_editor.Project.Folder);
            Say($"Saved {_editor.Project.Folder} at {DateTime.Now.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture)}.");
            Titled();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Say("Not saved: " + e.Message);
        }
    }

    // back to the start page, asking to save first
    private async Task Leave()
    {
        if (await SavedOrLeft())
        {
            ShowStart();
        }
    }

    // unsaved words saved, or left as the translator chose; false: stay
    private async Task<bool> SavedOrLeft()
    {
        if (_editor is not { } editor || (!editor.Project.Dirty && !editor.Marks.Dirty))
        {
            return true;
        }
        var save = await new QuestionDialog("Unsaved words", "Save the pack's changes first?", "Save", "Leave them").ShowDialog<bool>(this);
        if (save)
        {
            Save();
        }
        return true;
    }

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_closing || _editor is not { } editor || (!editor.Project.Dirty && !editor.Marks.Dirty))
        {
            return;
        }
        e.Cancel = true;
        _ = CloseAfterAsking();
    }

    private async Task CloseAfterAsking()
    {
        await SavedOrLeft();
        _closing = true;
        Close();
    }

    // the status line, its words whole in its tip
    private void Say(string words)
    {
        _status.Text = words;
        ToolTip.SetTip(_status, words);
    }

    // a folder or file in the system's own viewer
    private void Reveal(string? path)
    {
        if (path is not null && (Directory.Exists(path) || File.Exists(path)))
        {
            if (Directory.Exists(path))
            {
                _ = Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(path));
            }
            else
            {
                _ = Launcher.LaunchFileInfoAsync(new FileInfo(path));
            }
        }
        else
        {
            Say($"Not there: {path}");
        }
    }

    // new: no game folder: the editor shows the program's own words only
    private sealed class NoGameFiles : IGameFiles
    {
        public bool Exists(string path) => false;

        public byte[] Read(string path) => throw new FileNotFoundException(path);
    }
}
