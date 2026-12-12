using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using WW.Host.Common.Languages;
using WW.Workshop.Text;

namespace WW.Workshop;

// new: Darklands Restoration's TextEditorView (its text, chips, hints and preview), for this game's texts
internal sealed partial class TextEditorView
{
    private TextPreview _preview;
    private readonly TextBlock _key = new() { FontSize = 20, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
    private readonly ContentControl _state = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
    private readonly TextBlock _comment = new() { FontSize = 12, Foreground = WorkshopTheme.Brush(WorkshopTheme.Faint), TextWrapping = TextWrapping.Wrap };
    private readonly CheckBox _review = new() { Content = "Needs review", VerticalAlignment = VerticalAlignment.Center };
    private readonly TranslationBox _english = new(readOnly: true);
    private readonly TranslationBox _translation = new() { MinHeight = 96 };
    private readonly TextBlock _yours = new() { FontSize = 12, Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted) };
    private readonly WrapPanel _chips = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _hints = new() { Spacing = 4 };
    private readonly CheckBox _hd = new() { Content = "HD text", IsChecked = true, FontSize = 12 };
    private readonly Image _picture = new() { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBlock _measure = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel _detail = new() { Spacing = 14, Margin = new Thickness(28, 20, 28, 20), IsVisible = false };
    private IReadOnlyList<string> _chipTexts = [];
    private bool _loading;

    /// <summary>The words typed changed (the window's title says "not saved").</summary>
    public event Action? Edited;

    // the right pane: the chosen text (its heading, the English, the translator's words, the hints, the preview) over a foot of chips and Accept and next
    private DockPanel BuildDetail()
    {
        RenderOptions.SetBitmapInterpolationMode(_picture, BitmapInterpolationMode.None);
        _translation.TextChanged += (_, _) => Changed();
        _review.IsCheckedChanged += (_, _) =>
        {
            if (!_loading && Current is { } entry)
            {
                Marks.Set(entry.Key, _review.IsChecked == true);
                ShowState(entry);
                Edited?.Invoke();
            }
        };
        _hd.IsCheckedChanged += (_, _) => Draw();
        var head = new DockPanel();
        DockPanel.SetDock(_review, Dock.Right);
        head.Children.Add(_review);
        DockPanel.SetDock(_state, Dock.Right);
        head.Children.Add(_state);
        head.Children.Add(_key);
        _detail.Children.Add(new StackPanel { Spacing = 4, Children = { head, _comment } });
        _detail.Children.Add(WorkshopTheme.Field("English", _english));
        _detail.Children.Add(new StackPanel { Spacing = 4, Children = { YoursHead(), _translation } });
        _detail.Children.Add(_hints);
        _detail.Children.Add(PreviewSection());
        var foot = Foot();
        DockPanel.SetDock(foot, Dock.Bottom);
        return new DockPanel { Children = { foot, new ScrollViewer { Content = _detail } } };
    }

    // "Preview, as the game draws it" with HD text at the right, the picture on a dark frame, its width against its box
    private StackPanel PreviewSection()
    {
        var head = new DockPanel();
        DockPanel.SetDock(_hd, Dock.Right);
        head.Children.Add(_hd);
        head.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                WorkshopIcons.Make("eye", 15, WorkshopTheme.Brush(WorkshopTheme.Muted)),
                new TextBlock { Text = "Preview", FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center },
                new TextBlock { Text = "as the game draws it, in your game's fonts", FontSize = 12, Foreground = WorkshopTheme.Brush(WorkshopTheme.Faint), VerticalAlignment = VerticalAlignment.Center },
            },
        });
        var frame = new Border
        {
            Background = WorkshopTheme.Brush(Color.Parse("#0d0d0f")), BorderBrush = WorkshopTheme.Brush(WorkshopTheme.Line), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6), Padding = new Thickness(10), HorizontalAlignment = HorizontalAlignment.Left, ClipToBounds = true,
            Child = _picture,
        };
        return new StackPanel { Spacing = 8, Margin = new Thickness(0, 6, 0, 0), Children = { head, frame, _measure } };
    }

    // "Your words (Русский)" with Copy the English and Clear at its right
    private DockPanel YoursHead()
    {
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 2,
            Children =
            {
                Small(WorkshopTheme.Ghost("Copy the English", "copy", () => _translation.Text = Current?.English ?? "", "Start from the English's words and codes")),
                Small(WorkshopTheme.Ghost("Clear", "x", () => _translation.Text = "", "Leave the text untranslated: the English is shown")),
            },
        };
        DockPanel.SetDock(actions, Dock.Right);
        _yours.VerticalAlignment = VerticalAlignment.Center;
        return new DockPanel { Children = { actions, _yours } };
    }

    // a quieter, smaller button
    private static Button Small(Button button)
    {
        button.FontSize = 12;
        button.Padding = new Thickness(8, 3);
        button.Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted);
        return button;
    }

    // the foot: "Insert" and the English's chips (Alt+1…) at the left; Accept and next (Ctrl+Enter) at the right
    private Border Foot()
    {
        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                WorkshopTheme.Primary("Accept and next", AcceptAndNext, "check", "Keep the words and go to the next text to do (Ctrl+Enter)"),
                WorkshopTheme.Shortcut("", "Ctrl", "Enter"),
            },
        };
        var bar = new DockPanel { Margin = new Thickness(28, 10) };
        DockPanel.SetDock(right, Dock.Right);
        bar.Children.Add(right);
        var insert = new TextBlock { Text = "Insert", FontSize = 12, Foreground = WorkshopTheme.Brush(WorkshopTheme.Faint), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        ToolTip.SetTip(insert, "The English's codes: click one, or Alt+1 … Alt+9, to put it at the cursor");
        DockPanel.SetDock(insert, Dock.Left);
        bar.Children.Add(insert);
        bar.Children.Add(_chips);
        return new Border { Child = bar, Background = WorkshopTheme.Brush(WorkshopTheme.Side), BorderBrush = WorkshopTheme.Brush(WorkshopTheme.Line), BorderThickness = new Thickness(0, 1, 0, 0) };
    }

    // the text's state as a pill: translated, to do, problem, review
    private void ShowState(TextEntry entry)
    {
        var (words, colour) = entry.State switch
        {
            TextState.Problem => ("Problem", WorkshopTheme.Bad),
            _ when Marks.Has(entry.Key) => ("Needs review", WorkshopTheme.Warn),
            TextState.Translated => ("Translated", WorkshopTheme.Ok),
            _ => ("To do", WorkshopTheme.Muted),
        };
        var pill = WorkshopTheme.Pill("● " + words, colour, WorkshopTheme.Alpha(colour, 0x22));
        _state.Content = pill;
    }

    // shows a text in the right pane
    private void Show(TextEntry entry)
    {
        _loading = true;
        Current = entry;
        _detail.IsVisible = true;
        _key.Text = entry.Key;
        _comment.Text = Where(entry) + " · " + entry.Template.Comment;
        _english.Text = entry.English;
        _review.IsChecked = Marks.Has(entry.Key);
        _translation.Text = entry.Translation ?? "";
        _yours.Text = $"Your words ({Languages.Of(Project.Language)?.Native ?? Project.Language})";
        ShowState(entry);
        var chips = TextTokens.Split(entry.English).Where(t => t.Kind != TokenKind.Words && !t.Text.StartsWith("{\"", StringComparison.Ordinal))
            .DistinctBy(t => t.Text, StringComparer.Ordinal).ToList();
        _chipTexts = [.. chips.Select(t => t.Text)];
        _chips.Children.Clear();
        for (var i = 0; i < chips.Count; i++)
        {
            _chips.Children.Add(ChipButton(entry, chips[i], i));
        }
        _loading = false;
        Hints();
        Draw();
    }

    // where the text is, in words
    private string Where(TextEntry entry) => _groups.Where(entry);

    // a chip of the English to insert, clicked: its face as in the box, Alt and its number and what the argument is in the tip
    private Border ChipButton(TextEntry entry, TextToken chip, int index)
    {
        var described = entry.Template.Arguments.FirstOrDefault(a => chip.Text.Contains("$" + a.Name + " ", StringComparison.Ordinal))?.Describe();
        var face = TranslationBox.ChipFace(chip, 12.5);
        face.Padding = new Thickness(7, 2);
        face.Margin = new Thickness(0, 3, 6, 3);
        face.Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand);
        ToolTip.SetTip(face, $"{chip.Text} · Alt+{index + 1}: insert it at the cursor{(described is null ? "" : " · " + described)}");
        face.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(face).Properties.IsLeftButtonPressed)
            {
                InsertChip(index);
                e.Handled = true;
            }
        };
        return face;
    }

    // the words typed: into the pack, then the state, the hints and the preview again
    private void Changed()
    {
        if (_loading || Current is not { } entry)
        {
            return;
        }
        Project.Set(entry, _translation.Text);
        ShowState(entry);
        Hints();
        Draw();
        Edited?.Invoke();
    }

    // the codes left out or not the English's, the glossary's terms, a text left in English, the check's findings
    private void Hints()
    {
        if (Current is not { } entry)
        {
            return;
        }
        var lines = new List<string>();
        if (entry.Translation is null && entry.NothingToTranslate)
        {
            lines.Add("Nothing to translate (only codes and signs): done as it is, the game shows the English.");
        }
        if (entry.Translation is { } words)
        {
            var (missing, unknown) = TextTokens.Compare(entry.English, words);
            if (missing.Count > 0)
            {
                lines.Add("Left out: " + string.Join(" ", missing) + " (keep every argument; keep as many breaks as the English).");
            }
            if (unknown.Count > 0)
            {
                lines.Add("Not the English's: " + string.Join(" ", unknown) + ".");
            }
            if (entry.SameAsEnglish)
            {
                lines.Add("Word for word the English: translate it, or clear it if the English stays (a name, a number).");
            }
            lines.AddRange(Glossary.Missed(entry.English, words).Select(t => $"The glossary says \"{t.Term}\" is \"{t.Translation}\"."));
        }
        var terms = Glossary.In(entry.English);
        if (terms.Count > 0)
        {
            lines.Add("Glossary: " + string.Join("; ", terms.Select(t => $"{t.Term} = {t.Translation}{(t.Note.Length > 0 ? " (" + t.Note + ")" : "")}")));
        }
        _hints.Children.Clear();
        foreach (var finding in entry.Problems)
        {
            _hints.Children.Add(Hint((finding.Error ? "Error: " : "Warning: ") + finding.Text, finding.Error ? WorkshopTheme.Bad : WorkshopTheme.Warn, "alert"));
        }
        foreach (var line in lines)
        {
            var glossary = line.StartsWith("Glossary", StringComparison.Ordinal);
            _hints.Children.Add(Hint(line, glossary ? WorkshopTheme.Muted : WorkshopTheme.Warn, glossary ? "book" : "alert"));
        }
        _hints.IsVisible = _hints.Children.Count > 0;
    }

    // a hint's line: its icon in its colour, its words
    private static DockPanel Hint(string words, Color colour, string icon)
    {
        var mark = WorkshopIcons.Make(icon, 14, WorkshopTheme.Brush(colour));
        mark.VerticalAlignment = VerticalAlignment.Top;
        mark.Margin = new Thickness(0, 1, 8, 0);
        DockPanel.SetDock(mark, Dock.Left);
        var text = new TextBlock { Text = words, FontSize = 12, Foreground = WorkshopTheme.Brush(colour == WorkshopTheme.Muted ? WorkshopTheme.Muted : WorkshopTheme.Text), TextWrapping = TextWrapping.Wrap };
        return new DockPanel { Children = { mark, text } };
    }

    // the preview of the words typed (or the English) and how wide they are against the box
    private void Draw()
    {
        if (Current is not { } entry)
        {
            return;
        }
        PreviewPicture picture;
        try
        {
            picture = _preview.Draw(entry, entry.Translation, _hd.IsChecked == true, Project.Variables);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or IndexOutOfRangeException)
        {
            _measure.Text = "The preview cannot be drawn: " + e.Message;
            return;
        }
        _picture.Source = Bitmap(picture);
        // the game's pixel fonts sharp; an HD picture wider than the pane made smaller smoothly
        RenderOptions.SetBitmapInterpolationMode(_picture, picture.Hd && _hd.IsChecked == true ? BitmapInterpolationMode.HighQuality : BitmapInterpolationMode.None);
        var box = entry.Template.Box;
        var room = box is null ? "no screen of the tour measured its box" : box.Windowed ? $"broken at {box.Room} px in its window" : $"its box is {box.Room} px";
        _measure.Text = (box is { Windowed: false } b && picture.Measured > b.Room
                ? $"{picture.Measured} px wide in a box of {b.Room} px: the game narrows it to fit (as shown); a shorter wording reads better."
                : $"{picture.Measured} px wide; {room}.")
            + (picture.Lacking.Length > 0 ? $" No face draws: {picture.Lacking}." : "") + (picture.Hd && _hd.IsChecked != true ? " Drawn in HD: it has letters past the game's fonts." : "");
        _measure.Foreground = WorkshopTheme.Brush(box is { Windowed: false } w && picture.Measured > w.Room || picture.Lacking.Length > 0 ? WorkshopTheme.Warn : WorkshopTheme.Muted);
    }

    // the preview's pixels as a bitmap
    private static WriteableBitmap Bitmap(PreviewPicture picture)
    {
        var bitmap = new WriteableBitmap(new PixelSize(picture.Width, picture.Height), new Vector(96, 96), PixelFormat.Rgba8888, AlphaFormat.Opaque);
        using var frame = bitmap.Lock();
        for (var y = 0; y < picture.Height; y++)
        {
            Marshal.Copy(picture.Rgba, y * picture.Width * 4, frame.Address + (y * frame.RowBytes), picture.Width * 4);
        }
        return bitmap;
    }

    // a chip of the English at the cursor
    private void InsertChip(int index)
    {
        if (index < 0 || index >= _chipTexts.Count || Current is null)
        {
            return;
        }
        _translation.Insert(_chipTexts[index]);
        _translation.FocusText();
    }

    // the words kept; the next text to do in the list (or the next one)
    private void AcceptAndNext()
    {
        if (Current is not { } entry)
        {
            return;
        }
        Project.Set(entry, _translation.Text);
        var list = _shownTexts.ToList();
        var at = list.IndexOf(entry);
        var next = list.Skip(at + 1).FirstOrDefault(e => !e.Done) ?? list.Skip(at + 1).FirstOrDefault();
        FillSidebar();
        ShowTexts();
        if (next is not null)
        {
            _texts.SelectedItem = _texts.Items.Cast<ListBoxItem>().FirstOrDefault(i => ReferenceEquals(i.Tag, next));
        }
        _translation.FocusText();
    }
}
