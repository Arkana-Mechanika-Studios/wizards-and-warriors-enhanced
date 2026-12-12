using Avalonia.Controls;
using Avalonia.Layout;
using WW.Workshop.Text;

namespace WW.Workshop;

/// <summary>What a new pack is: its folder, its language tag, its name and its author.</summary>
/// <param name="Folder">Its folder (made).</param>
/// <param name="Language">Its language tag.</param>
/// <param name="Name">The name players see.</param>
/// <param name="Author">Its author, or empty.</param>
/// <param name="BuildFont">Whether its pixel fonts are built from the game's fonts as it is made ("Build a matching font").</param>
// new: the new pack dialog's answer
internal sealed record NewPack(string Folder, string Language, string Name, string Author, bool BuildFont);

/// <summary>
/// A new language pack: its language from a searchable list (each by its own name, its English name and its tag) or another tag, checked as a BCP 47 tag;
/// its name and author; where it goes (the game's <c>packs/languages</c> by default, where the game lists packs); "Build a matching font" when the
/// language's letters are missing from the game's fonts (Chinese, Japanese and Korean: a sentence instead).
/// </summary>
// new: Darklands Restoration's Darklands.Workshop.NewPackDialog (the same author's, GPL-3.0; rewrite/PROVENANCE.md)
internal sealed class NewPackDialog : WorkshopDialog
{
    private readonly string _packs;
    private readonly TextBox _search = new() { Watermark = "Search by name or tag" };
    private readonly ListBox _list = new() { Height = 168 };
    private readonly TextBox _tag = new() { Watermark = "the language tag: de, pt-BR, sr-Latn …" };
    private readonly TextBox _name = new();
    private readonly TextBox _author = new() { Watermark = "optional" };
    private readonly TextBox _folder = new();
    private readonly TextBlock _problem = WorkshopTheme.Note("");
    private readonly CheckBox _font = new() { Content = "Build a matching font", IsChecked = true, IsVisible = false };
    private readonly TextBlock _fontNote = WorkshopTheme.Note("");
    private string _written = "";

    /// <summary>A new pack in the packs folder <paramref name="packsFolder"/>, by <paramref name="author"/> (the last one given).</summary>
    public NewPackDialog(string packsFolder, string? author)
        : this(packsFolder, author, new StackPanel { Spacing = 10 })
    {
    }

    private NewPackDialog(string packsFolder, string? author, StackPanel body)
        : base("New language pack", body, 560)
    {
        _packs = packsFolder;
        _author.Text = author ?? "";
        _problem.Foreground = WorkshopTheme.Brush(WorkshopTheme.Bad);
        body.Children.Add(WorkshopTheme.Field("Language", new StackPanel { Spacing = 6, Children = { _search, _list, _tag } }));
        body.Children.Add(WorkshopTheme.Field("Name players see", _name));
        body.Children.Add(WorkshopTheme.Field("Author", _author));
        body.Children.Add(WorkshopTheme.Field("Folder", _folder));
        body.Children.Add(new StackPanel { Spacing = 4, Children = { _font, _fontNote } });
        body.Children.Add(_problem);
        _search.TextChanged += (_, _) => Fill();
        _list.SelectionChanged += (_, _) =>
        {
            if (_list.SelectedItem is ListBoxItem { Tag: Language l })
            {
                _tag.Text = l.Tag;
                _name.Text = l.Native;
            }
        };
        _tag.TextChanged += (_, _) => Chosen();
        Fill();
        Answer("Cancel", false);
        Answer("Create pack", true, primary: true);
    }

    /// <summary>The pack asked for, or null when cancelled.</summary>
    public async Task<NewPack?> Ask(Window owner) =>
        await ShowDialog<bool>(owner)
            ? new NewPack(_folder.Text!.Trim(), _tag.Text!.Trim(), _name.Text!.Trim(), _author.Text?.Trim() ?? "", _font.IsVisible && _font.IsChecked == true)
            : null;

    /// <inheritdoc />
    protected override bool Accept()
    {
        _problem.Text = Problem() ?? "";
        _problem.IsVisible = _problem.Text.Length > 0;
        return _problem.Text.Length == 0;
    }

    // what keeps the pack from being made, or null
    private string? Problem()
    {
        var tag = _tag.Text?.Trim() ?? "";
        var folder = _folder.Text?.Trim() ?? "";
        return !Languages.IsWellFormed(tag) ? "Give the language's tag (de, fr, pt-BR …)."
            : string.IsNullOrWhiteSpace(_name.Text) ? "Give the pack a name."
            : folder.Length == 0 ? "Give the pack's folder."
            : Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any() ? $"{folder} is not empty: choose another folder."
            : null;
    }

    // the list for the search
    private void Fill()
    {
        _list.Items.Clear();
        foreach (var language in Languages.Find(_search.Text))
        {
            _list.Items.Add(new ListBoxItem { Content = language.ToString() + "  ·  " + language.Tag, Tag = language });
        }
    }

    // the tag chosen or typed: the folder follows it while the translator has not written one
    private void Chosen()
    {
        var tag = _tag.Text?.Trim() ?? "";
        if (string.IsNullOrEmpty(_folder.Text) || _folder.Text == _written)
        {
            _written = Languages.IsWellFormed(tag) ? Path.Combine(_packs, tag.ToLowerInvariant()) : "";
            _folder.Text = _written;
        }
        _problem.Text = Problem() ?? "";
        _problem.IsVisible = _problem.Text.Length > 0 && tag.Length > 0;
        Offer(Languages.IsWellFormed(tag) ? tag : "");
    }

    // the font offer for the language: its accented Latin letters the game's fonts lack, built from them; a sentence for a language drawn in HD (Greek,
    // Cyrillic, Chinese, Japanese, Korean)
    private void Offer(string tag)
    {
        var lacked = tag.Length > 0 ? FontNeeds.LackedByTheGame(tag) : "";
        var refused = tag.Length > 0 ? WW.Host.Common.Languages.PixelFonts.PixelFontPack.Refusal(tag) : null;
        _font.IsVisible = lacked.Length > 0;
        _fontNote.Text = refused is not null ? refused
            : lacked.Length > 0 ? $"The game's fonts lack {lacked}: the Workshop builds them in the game's own look from your game files (… › Font pack… later)."
            : "";
        _fontNote.IsVisible = _fontNote.Text.Length > 0;
    }
}
