using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using WW.Host.Common.Languages;
using WW.Runner.Assets;
using WW.Workshop.Text;

namespace WW.Workshop;

/// <summary>
/// The game's pictures with words (the bar's Pictures): each with its words, where it shows, a mark when it is new since the pack's version, and whether the
/// pack has its own <c>textures/NAME.png</c>; "Start from the game's picture" writes the player's own game picture there to draw the translation over
/// (rewrite/packaging/the project's design notes).
/// </summary>
// new: v18a; not in Darklands Restoration's Workshop
internal sealed class PicturesDialog : WorkshopDialog
{
    private readonly IGameFiles _game;
    private readonly bool _hasGame;
    private readonly TextProject _project;
    private readonly StackPanel _rows = new();
    private readonly TextBlock _said = WorkshopTheme.Note("", 12);

    /// <summary>The pictures of the pack <paramref name="project"/>, its own read from <paramref name="game"/> (<paramref name="hasGame"/>: a game folder).</summary>
    public PicturesDialog(TextProject project, IGameFiles game, bool hasGame, Action<string> reveal)
        : this(project, game, hasGame, reveal, new StackPanel { Spacing = 10 })
    {
    }

    private PicturesDialog(TextProject project, IGameFiles game, bool hasGame, Action<string> reveal, StackPanel body)
        : base("Pictures with words", body, 860)
    {
        (_project, _game, _hasGame) = (project, game, hasGame);
        body.Children.Add(WorkshopTheme.Note(
            "These pictures of the game have English words drawn in them. A pack translates one by holding its own picture as textures/NAME.png (the same "
            + "size; the game's see-through colour stays see-through). Start from the game's picture writes the player's own one there: draw your words over "
            + "it in any paint program. The pack never needs to hold a picture it does not change.", 13));
        body.Children.Add(new ScrollViewer { MaxHeight = 470, Content = _rows });
        body.Children.Add(_said);
        Action("Open the textures folder", () =>
        {
            Directory.CreateDirectory(Path.Combine(project.Folder, "textures"));
            reveal(Path.Combine(project.Folder, "textures"));
        });
        Answer("Close", false);
        Fill();
    }

    /// <summary>Shows the dialog.</summary>
    public async Task Ask(Window owner) => await ShowDialog<bool>(owner);

    // a row for each picture
    private void Fill()
    {
        _rows.Children.Clear();
        var states = PackExtras.Pictures(_project.Folder, _project.Base);
        // the pictures new since the pack's version first
        var rows = states.OrderBy(s => !s.IsNew).Select(Row).ToList();
        _rows.Children.Add(WorkshopTheme.Table(rows));
        var fresh = states.Count(s => s.IsNew);
        _said.Text = $"{states.Count(s => s.InPack)} of {states.Count} in the pack"
            + (fresh > 0 ? $"; {fresh} new since the pack's version {_project.MadeFor}" : "") + (_hasGame ? "." : ". No game folder: the game's pictures cannot be shown.");
    }

    // a picture's row: its picture (the pack's, else the game's), its file, words and place, its marks, its button
    private Control Row(PackExtras.PictureState state)
    {
        var picture = state.Picture;
        var line = new DockPanel { Margin = new Thickness(12, 8) };
        var preview = new Border { Width = 150, Height = 70, Margin = new Thickness(0, 0, 12, 0), Background = WorkshopTheme.Brush(WorkshopTheme.Raised), CornerRadius = new CornerRadius(4) };
        if (Preview(state) is { } image)
        {
            preview.Child = new Image { Source = image, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly };
        }
        DockPanel.SetDock(preview, Dock.Left);
        line.Children.Add(preview);
        var tail = new StackPanel { Spacing = 6, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(12, 0, 0, 0) };
        var status = state.InPack
            ? WorkshopTheme.Pill("in the pack", WorkshopTheme.Ok, WorkshopTheme.Raised)
            : WorkshopTheme.Pill("not yet", WorkshopTheme.Muted, WorkshopTheme.Raised);
        status.HorizontalAlignment = HorizontalAlignment.Right;
        tail.Children.Add(status);
        if (!state.InPack && _hasGame)
        {
            tail.Children.Add(WorkshopTheme.Plain("Start from the game's picture", () => Start(picture), $"Writes the game's {picture.File} as the pack's {picture.PackFile}"));
        }
        DockPanel.SetDock(tail, Dock.Right);
        line.Children.Add(tail);
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        head.Children.Add(new TextBlock { Text = picture.PackFile, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        if (state.IsNew)
        {
            head.Children.Add(WorkshopTheme.Pill("new in " + picture.Since, WorkshopTheme.Accent, WorkshopTheme.AccentSoft));
        }
        line.Children.Add(new StackPanel
        {
            Spacing = 3,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                head,
                new TextBlock { Text = "Words: " + picture.Words, FontSize = 12, TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = "Shows on " + picture.Where + $" (the game's {picture.File})", FontSize = 12, TextWrapping = TextWrapping.Wrap, Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted) },
            },
        });
        return line;
    }

    // the pack's picture, else the game's (null: neither)
    private Bitmap? Preview(PackExtras.PictureState state)
    {
        try
        {
            if (state.InPack)
            {
                return new Bitmap(PackExtras.PictureFile(_project.Folder, state.Picture));
            }
            return _hasGame && TranslationPictures.GamePng(_game, state.Picture.File) is { } png ? new Bitmap(new MemoryStream(png)) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException)
        {
            return null;
        }
    }

    // the game's picture written into the pack
    private void Start(WW.Host.Common.Languages.WordedPictures.Picture picture)
    {
        try
        {
            var done = PackExtras.StartPicture(_project.Folder, picture, _game);
            Fill();
            _said.Text = done ? $"Wrote {picture.PackFile}: draw your words over it." : $"The game folder has no {picture.File}.";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _said.Text = "Not written: " + e.Message;
        }
    }
}
