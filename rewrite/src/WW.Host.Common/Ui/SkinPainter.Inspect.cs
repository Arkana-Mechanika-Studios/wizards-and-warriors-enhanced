using WW.Fonts;

namespace WW.Host.Common.Ui;

// Notices, inspection and glitch marks drawn over the finished picture in the interface's own font.
// new: no original counterpart
internal sealed partial class SkinPainter
{
    /// <summary>The elements of each picture are kept for <see cref="ElementAt"/> (the inspect overlay and the glitch marker ask for them).</summary>
    public bool KeepsElements { get; set; }

    private List<DrawnElement>? _seen;

    /// <summary>
    /// The smallest visible element (one that drew something, or a gap) the last picture painted over a point of the 640 x 480 screen (a button, a portrait, a text box), with the picture file its rule drew
    /// it with; where none drew there, the smallest empty one (a field over the backdrop, such as a save slot); null where there is no element, or where
    /// <see cref="KeepsElements"/> was off.
    /// </summary>
    public DrawnElement? ElementAt((int X, int Y) at) =>
        _seen?.Where(e => at.X >= e.Left && at.X <= e.Right && at.Y >= e.Top && at.Y <= e.Bottom)
            .MinBy(e => (e.As == DrawnAs.Empty ? 1 : 0, (e.Right - e.Left + 1) * (e.Bottom - e.Top + 1)));

    // a new picture is begun: the elements seen so far are dropped
    // a picture begins: the elements it shows (when kept) and its second bars' help lines afresh
    private void BeginSeen()
    {
        _seen = KeepsElements ? [] : null;
        _barTips.Clear();
    }

    private const string InspectFont = "dialog";
    private const int BoxPad = 4, BoxGap = 14;
    private static readonly (byte R, byte G, byte B) BoxBack = (14, 10, 6), BoxEdge = (176, 140, 70), BoxInk = (238, 224, 184), MarkInk = (255, 90, 60);

    /// <summary>
    /// A box of lines of text near a point of the 640 x 480 screen (beside it, or the other side where it would leave the screen), in the dialog window's font,
    /// at least <paramref name="textWidth"/> wide inside (the glitch marker's box keeps its width while the note is typed); nothing before a first picture
    /// was painted (the placement is not known).
    /// </summary>
    public void InspectBox(ICanvas canvas, IReadOnlyList<string> lines, (int X, int Y) at, int textWidth = 0)
    {
        if (Placement is not { } place || lines.Count == 0)
        {
            return;
        }
        var font = Pictures.Font(InspectFont);
        var (height, step) = (font?.Height ?? PixelFont.Height, (font?.Height ?? PixelFont.Height) + 2);
        var width = Math.Max(textWidth, lines.Max(TextWidth)) + (2 * BoxPad);
        var boxHeight = (lines.Count * step) + (2 * BoxPad) - (step - height);
        var x = at.X + BoxGap + width > UiPlacement.ScreenWidth ? at.X - BoxGap - width : at.X + BoxGap;
        var y = at.Y + BoxGap + boxHeight > UiPlacement.ScreenHeight ? at.Y - BoxGap - boxHeight : at.Y + BoxGap;
        (x, y) = (Math.Clamp(x, 0, Math.Max(0, UiPlacement.ScreenWidth - width)), Math.Clamp(y, 0, Math.Max(0, UiPlacement.ScreenHeight - boxHeight)));
        var (x0, y0, x1, y1) = place.ToCanvas(x, y, x + width, y + boxHeight);
        canvas.Shade((int)x0, (int)y0, (int)(x1 - x0), (int)(y1 - y0), BoxBack);
        canvas.Fill((int)x0, (int)y0, (int)x1, (int)y0, BoxEdge);
        canvas.Fill((int)x0, (int)y1, (int)x1, (int)y1, BoxEdge);
        canvas.Fill((int)x0, (int)y0, (int)x0, (int)y1, BoxEdge);
        canvas.Fill((int)x1, (int)y0, (int)x1, (int)y1, BoxEdge);
        for (var i = 0; i < lines.Count; i++)
        {
            _writer.Line(canvas, place, font, lines[i], x + BoxPad, y + BoxPad + (i * step), BoxInk);
        }
    }

    /// <summary>Keep the camera warning between the two party columns, including at the original 640 by 480.</summary>
    public void CameraNotice(ICanvas canvas, string text)
    {
        if (Placement is not { } place) return;
        var font = Pictures.Font(InspectFont);
        var room = ScreenWidth - 2 * (WorldColumnRight + 2 * BoxPad);
        var width = Math.Min(room, TextWidth(text));
        var left = (ScreenWidth - width) / 2;
        var height = (font?.Height ?? PixelFont.Height) + 2 * BoxPad;
        var (x0, y0, x1, y1) = place.ToCanvas(left - BoxPad, 0, left + width + BoxPad, height);
        canvas.Shade((int)x0, (int)y0, (int)(x1 - x0), (int)(y1 - y0), BoxBack);
        _writer.Line(canvas, place, font, text, left, BoxPad, BoxInk, room);
    }

    /// <summary>A text's width in the box's font (the dialog font), in the 640 x 480 screen's pixels.</summary>
    public int TextWidth(string text) => _writer.Measure(Pictures.Font(InspectFont), text);

    /// <summary>A small cross at a point of the 640 x 480 screen: a spot the player marked.</summary>
    public void InspectCross(ICanvas canvas, (int X, int Y) at)
    {
        if (Placement is not { } place)
        {
            return;
        }
        const int Arm = 6;
        var (x0, y0, x1, y1) = place.ToCanvas(at.X - Arm, at.Y - Arm, at.X + Arm, at.Y + Arm);
        var (cx, cy) = ((int)((x0 + x1) / 2), (int)((y0 + y1) / 2));
        canvas.Fill((int)x0, cy, (int)x1, cy, MarkInk);
        canvas.Fill(cx, (int)y0, cx, (int)y1, MarkInk);
    }
}
