using Avalonia.Controls;
using Avalonia.Media.Imaging;
using WW.Host.Common.Languages.PixelFonts;
using WW.Runner.Assets;
using WW.Workshop.Text;

namespace WW.Workshop;

/// <summary>
/// The pack's pixel fonts (… › Font pack…): what the language needs of the game's fonts, a Build button that makes the letters from the player's own game
/// fonts into the pack, and the chart of the dialogue face once built. Greek, Cyrillic, Chinese, Japanese and Korean get a sentence instead: they are drawn
/// in HD (<see cref="PixelFontPack.Refusal"/>).
/// </summary>
// new: Darklands Restoration's Darklands.Workshop font pack dialog (the same author's, GPL-3.0; rewrite/PROVENANCE.md)
internal sealed class FontPackDialog : WorkshopDialog
{
    private readonly IGameFiles _game;
    private readonly string _folder;
    private readonly string _language;
    private readonly TextBlock _state = WorkshopTheme.Note("", 13);
    private readonly Image _chart = new() { MaxHeight = 300, Stretch = Avalonia.Media.Stretch.Uniform };

    /// <summary>
    /// The pixel fonts of the pack at <paramref name="folder"/> (its language <paramref name="language"/>), built from <paramref name="game"/>; its charts'
    /// folder opened by <paramref name="reveal"/>.
    /// </summary>
    public FontPackDialog(IGameFiles game, string folder, string language, Action<string> reveal)
        : this(game, folder, language, reveal, new StackPanel { Spacing = 10 })
    {
    }

    private FontPackDialog(IGameFiles game, string folder, string language, Action<string> reveal, StackPanel body)
        : base("Font pack", body, 640)
    {
        (_game, _folder, _language) = (game, folder, language);
        var lacked = FontNeeds.LackedByTheGame(language);
        var refused = PixelFontPack.Refusal(language);
        body.Children.Add(WorkshopTheme.Note(refused
            ?? "The game's fonts hold English letters only. The Workshop builds the accented Latin letters your language needs in the look of "
                + "each of the game's fonts, from your own game files, into the pack's pixel-fonts folder: the game then draws them like its own. A pack you share may include them, so players need not build them. "
                + (lacked.Length > 0 ? $"Your language's letters the game lacks: {lacked}." : "Your language may need none of them."), 13));
        body.Children.Add(_state);
        body.Children.Add(_chart);
        Answer("Close", false);
        if (refused is null)
        {
            Action("Open the charts", () => reveal(Path.Combine(folder, PixelFontPack.Charts.TrimEnd('/'))));
            Action(FontNeeds.HasPixelFonts(folder) ? "Build again" : "Build", Build);
        }
        ShowCharts();
    }

    // builds the pack's pixel fonts and shows the result
    private void Build()
    {
        try
        {
            _state.Text = FontNeeds.Build(_game, _folder, _language);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            _state.Text = "The fonts cannot be built: " + e.Message;
        }
        ShowCharts();
    }

    // what the pack has: its chart of the dialogue face (the first script's), or that it has none yet
    private void ShowCharts()
    {
        var charts = FontNeeds.Charts(_folder);
        if (charts.Count == 0)
        {
            _state.Text = _state.Text is { Length: > 0 } said ? said : "The pack has no pixel fonts yet.";
            return;
        }
        var chart = charts.FirstOrDefault(c => Path.GetFileName(c).StartsWith("D6FNT57-", StringComparison.OrdinalIgnoreCase)) ?? charts[0];
        _chart.Source = new Bitmap(chart);
        _state.Text = (_state.Text is { Length: > 0 } s ? s + " " : "") + $"{charts.Count} charts; this one is {Path.GetFileName(chart)}.";
    }

    /// <summary>Opens the dialog over <paramref name="owner"/> until it is closed.</summary>
    public async Task Ask(Window owner) => await ShowDialog<bool>(owner);
}
