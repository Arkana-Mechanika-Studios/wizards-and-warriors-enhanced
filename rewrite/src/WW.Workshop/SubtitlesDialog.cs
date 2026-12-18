using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using WW.Host.Common.Languages;
using WW.Localization;
using TextBox = Avalonia.Controls.TextBox;
using WW.Runner.Assets;
using WW.Workshop.Text;

namespace WW.Workshop;

/// <summary>
/// The pack's movie subtitles (the bar's Subtitles): the narrated movies (the intro, the two endings with a voice) with their files; a movie the pack has no
/// file for starts from the timing template (its phrases' times from the player's own movie, no words: the English narration is never written); a movie's
/// cues are edited as plain lines under their times, saved as the pack's <c>subtitles/MOVIE.srt</c>, and each can be watched in the game from its time
/// (rewrite/packaging/the project's design notes).
/// </summary>
// new: v18a; not in Darklands Restoration's Workshop
internal sealed class SubtitlesDialog : WorkshopDialog
{
    private readonly TextProject _project;
    private readonly IGameFiles _game;
    private readonly bool _hasGame;
    private readonly Func<string, int, string?> _watch;
    private readonly StackPanel _movies = new() { Orientation = Orientation.Horizontal, Spacing = 6 };
    private readonly StackPanel _cues = new() { Spacing = 6, Margin = new Avalonia.Thickness(0, 0, 14, 0) };
    private readonly TextBlock _said = WorkshopTheme.Note("", 12);
    private readonly List<(SubtitleCue Cue, TextBox Box)> _boxes = [];
    private string _movie = SubtitleTemplate.Narrated[0];

    /// <summary>
    /// The subtitles of the pack <paramref name="project"/>, templates from <paramref name="game"/> (<paramref name="hasGame"/>: a game folder); a cue watched
    /// in the game by <paramref name="watch"/> (the movie, its time in ms; what to say).
    /// </summary>
    public SubtitlesDialog(TextProject project, IGameFiles game, bool hasGame, Func<string, int, string?> watch)
        : this(project, game, hasGame, watch, new StackPanel { Spacing = 10 })
    {
    }

    private SubtitlesDialog(TextProject project, IGameFiles game, bool hasGame, Func<string, int, string?> watch, StackPanel body)
        : base("Movie subtitles", body, 820)
    {
        (_project, _game, _hasGame, _watch) = (project, game, hasGame, watch);
        body.Children.Add(WorkshopTheme.Note(
            "The intro and the two spoken endings can show your language's subtitles (the game's setting Movie subtitles). Start from the timing template "
            + "gives a movie's file with the times of its spoken phrases and no words: write each cue's words (one to three short lines) as you hear the "
            + "narration. A cue left empty shows nothing. Times can be moved in any subtitle editor (the file is SubRip, subtitles/MOVIE.srt).", 13));
        body.Children.Add(_movies);
        body.Children.Add(new ScrollViewer { MaxHeight = 430, Content = _cues });
        body.Children.Add(_said);
        Action("Save", Save);
        Answer("Close", false);
        Show(_movie);
    }

    /// <summary>Shows the dialog.</summary>
    public async Task Ask(Window owner) => await ShowDialog<bool>(owner);

    // the movies' buttons, the chosen one's cues
    private void Show(string movie)
    {
        _movie = movie;
        _movies.Children.Clear();
        foreach (var state in PackExtras.Subtitles(_project.Folder))
        {
            var words = state.InPack ? $"{state.Movie} · {state.Written}/{state.Cues}" : $"{state.Movie} · none";
            var button = state.Movie == movie ? WorkshopTheme.Primary(words, () => Show(state.Movie)) : WorkshopTheme.Plain(words, () => Show(state.Movie));
            _movies.Children.Add(button);
        }
        _cues.Children.Clear();
        _boxes.Clear();
        var cues = PackExtras.ReadCues(_project.Folder, movie);
        if (!File.Exists(PackExtras.SubtitleFile(_project.Folder, movie)))
        {
            _cues.Children.Add(WorkshopTheme.Note($"The pack has no subtitles for {movie} (subtitles/{movie}.srt).", 13));
            if (_hasGame)
            {
                _cues.Children.Add(WorkshopTheme.Plain("Start from the timing template", Start, "The times of the movie's spoken phrases, read from your game's movie; no words"));
            }
            else
            {
                _cues.Children.Add(WorkshopTheme.Note("Choose the game folder first: the template reads the times from your game's movie.", 12));
            }
            _said.Text = "";
            return;
        }
        foreach (var cue in cues)
        {
            _cues.Children.Add(Row(cue));
        }
        _said.Text = $"{cues.Count(c => c.Lines.Count > 0)} of {cues.Count} cues have words.";
    }

    // a cue's row: its times, its words in a box, a button to watch it in the game
    private Control Row(SubtitleCue cue)
    {
        var box = new TextBox
        {
            Text = string.Join("\n", cue.Lines), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 34, Watermark = "(the words heard here)",
        };
        _boxes.Add((cue, box));
        var times = new TextBlock
        {
            Text = $"{Subtitles.Shown(cue.StartMs)}\n{Subtitles.Shown(cue.EndMs)}", FontSize = 11.5, Width = 92, VerticalAlignment = VerticalAlignment.Center,
            Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted), FontFamily = new FontFamily("Consolas, Menlo, monospace"),
        };
        DockPanel.SetDock(times, Dock.Left);
        var watch = WorkshopTheme.Ghost(null, "play", () =>
        {
            var movie = _movie;
            Save();
            _said.Text = _watch(movie, cue.StartMs) ?? "";
        }, "Save, then watch the movie in the game from this cue");
        watch.Margin = new Thickness(6, 0, 0, 0);
        DockPanel.SetDock(watch, Dock.Right);
        return new DockPanel { Children = { times, watch, box } };
    }

    // the timing template written as the pack's file
    private void Start()
    {
        try
        {
            var refused = PackExtras.StartSubtitles(_project.Folder, _movie, _game);
            Show(_movie);
            if (refused is not null)
            {
                _said.Text = "No template: " + refused;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _said.Text = "Not written: " + e.Message;
        }
    }

    // the cues' words written into the pack's file
    private void Save()
    {
        if (_boxes.Count == 0)
        {
            return;
        }
        try
        {
            PackExtras.SaveCues(_project.Folder, _movie,
                _boxes.Select(b => (b.Cue.StartMs, b.Cue.EndMs, (IReadOnlyList<string>)(b.Box.Text ?? "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList())));
            var said = $"Saved subtitles/{_movie}.srt.";
            Show(_movie);
            _said.Text = said + " " + _said.Text;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _said.Text = "Not saved: " + e.Message;
        }
    }
}
