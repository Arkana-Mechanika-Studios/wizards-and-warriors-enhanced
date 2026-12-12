using WW.HostApi;

namespace WW.Host.Common.Ui;

// the options book over the screen it opened from: the original draws the book's parts over that screen as it was, so the screen's left column below the
// member's box (the hub's town balls, the options bar) and its dialog line stay shown around the book
// orig: ConFig_Display_ (config.c); its drawing leaves the rest of the screen as the hub or the world drew it, and in the world its top right box
// shows the member's view of the world as the member's sheet does (gWVFlag: InitWVCamera_, ShowWorldView_, D6StatusUpdateWorldView_)
internal sealed partial class SkinPainter
{
    // the screen the book opened over (the hub's, or the world's last), kept while the book's frames come
    private Shown? _book;

    // the parts of the screen under the book that stay shown: the left column from the balls down, the dialog window's box above the info bar
    private static IReadOnlyList<(int Left, int Top, int Right, int Bottom)> BookUnderParts { get; } = [(0, 200, 100, 480), (100, 374, 540, 445)];

    // the screen the book opens over, kept while its frames come: the world's last, or the hub's
    private void BookOver(ScreenKind kind) =>
        _book = kind != ScreenKind.Options ? null : _book ?? (_world ? _lastWorld : _under is { Name: nameof(ScreenKind.TownHub) } hub ? hub : null);

    /// <summary>
    /// A text's width on the book's page of ours as it is drawn (the pack's words for it, looked up uncounted, in the drop list's text style: HD where the
    /// lettering is), in the 640 x 480 screen's pixels: the book lays its page out for the shown words (<c>OptionsBook.ShownWidth</c>).
    /// </summary>
    public int BookTextWidth(string text)
    {
        var style = pictures.Skin.Screens.GetValueOrDefault(nameof(ScreenKind.Options))?.Elements
            .FirstOrDefault(r => r.Text is not null && r.Matches("Text", (int)WW.Core.Screens.OptionsText.DropBox, nameof(ScreenElementKind.Text)))?.Text;
        // looked up without being counted: a choice not shown (a driver's name) is no text the player saw in English
        return _writer.Measure(style is null ? null : pictures.Font(style.Font), Language?.Overlay.Try(text) ?? text, style?.HdSize ?? 0);
    }

    private void BookUnder(ICanvas canvas, UiPlacement place, ScreenKind kind)
    {
        if (kind != ScreenKind.Options || _book is not { } under)
        {
            return;
        }
        foreach (var part in BookUnderParts)
        {
            _clip = part;
            Paint(canvas, place, under, (-1, -1));
        }
        _clip = null;
    }
}
