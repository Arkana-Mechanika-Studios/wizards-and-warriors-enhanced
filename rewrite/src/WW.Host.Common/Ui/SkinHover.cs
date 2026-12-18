using WW.Fonts;
using System.Diagnostics;
using System.Globalization;
using WW.Runner.Walk;

namespace WW.Host.Common.Ui;

/// <summary>
/// What the screen shows of the element under the pointer: the info bar's line and the text window's help from the screen's values (the screen's own
/// line where the element has none), the item box of a list's entry, and the tooltip (the original's tag where it has one, else the skin's name).
/// </summary>
// new: no original counterpart; replaces DisplayInfoBarLine_, DisplayTextAlign3_, PCShopBoxDisplay_ and SB_DrawTag_'s calls in the screens' loops
internal sealed class SkinHover(SkinPictures pictures, SkinWriter writer)
{
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private string _tipFor = "";                               // the element the pointer rests on (screen, command, argument, place) and since when
    private long _tipSince;
    private ItemBoxPainter? _boxes;

    /// <summary>The info bar's line and the text window's help of the element under the pointer (or the screen's own), and the item box of the entry under it.</summary>
    // orig: DisplayInfoBarLine_ (textmsg.c), WriteInfoBarLine_ (textmsg.c)
    public void Lines(ICanvas canvas, UiPlacement place, ScreenSkin skin, IReadOnlyList<SkinElement> elements, (int X, int Y) at, PanelValues values)
    {
        if (skin.InfoBar is { } bar && Pointed(elements, at, values, HoverSuffix, InfoBarValue) is { } line)
        {
            writer.Text(canvas, place, bar.Text, values.Text(line), (bar.X, bar.Y, bar.X + bar.Width - 1, bar.Y + bar.Height - 1));
        }
        if (skin.TextWindow is { } window && Pointed(elements, at, values, HelpSuffix, HelpValue) is { } help)
        {
            writer.TextWindow(canvas, place, window, values.Text(help));
        }
        if (skin.ItemBox is { } box && Pointed(elements, at, values, BoxSuffix, "") is { Length: > 0 } named)
        {
            (_boxes ??= new ItemBoxPainter(pictures, writer)).Paint(canvas, place, box, values, named[..^NameSuffix.Length]);
        }

    }

    /// <summary>
    /// The name of what the pointer is on in the world, in capitals, centred under the pointer and kept inside the view; a creature's health bar and
    /// state under it. On a member of the party panel, its tag instead (<see cref="Roster"/>).
    /// </summary>
    // orig: DrawTargetName_ (d6spoke.c)
    // the name at the pointer's column less half its width (108 to 532 less its width), 20 rows under it; the bar 12 rows under the name, its frame two wider
    public void Target(ICanvas canvas, UiPlacement place, ScreenSkin skin, PanelValues values, (int X, int Y) at)
    {
        const int ViewLeft = 108, ViewRight = 532, ViewBottom = 370, Below = 20, BarDown = 12, BarHeight = 5, FillHeight = 3, StateDown = 18, Top = 4;
        Roster(canvas, place, skin, values, at);
        if (skin.Target is not { } target || at.X < 0 || values.Text("target.name") is not { Length: > 0 } english)
        {
            return;
        }
        var name = writer.Shown(english);          // measured and drawn in the language pack's words
        var font = pictures.Font(target.Text.Font);
        var width = writer.Measure(font, name);
        var height = font?.Height ?? PixelFont.Height;
        var x = Math.Clamp(at.X - (width / 2), ViewLeft, Math.Max(ViewLeft, ViewRight - width));
        var y = Math.Clamp(at.Y + Below, Top, ViewBottom - height - StateDown - height);
        var box = (x, y, x + width, y + height);
        var style = target.Text with { Align = "Left", X = 0, Y = 0 };
        if (target.Shadow.Length > 0)
        {
            writer.Text(canvas, place, style with { Colour = target.Shadow }, name, box, shadowLayer: font is { Shadow: not null });
        }
        writer.Text(canvas, place, style, name, box);
        if (!int.TryParse(values.Text("target.width"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var bar)
            || !int.TryParse(values.Text("target.filled"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var filled))
        {
            return;
        }
        var third = values.Text("target.third") switch { "low" => target.Low, "middle" => target.Middle, _ => target.High };
        var fill = Colours.Of(third);
        var bx = x + (width / 2) - (bar / 2);
        SkinPainter.Fill(canvas, place, bx - 1, y + BarDown, bx + bar, y + BarDown + BarHeight - 1, Colours.Of(target.Edge));
        if (filled > 0)
        {
            SkinPainter.Fill(canvas, place, bx, y + BarDown + 1, bx + filled - 1, y + BarDown + FillHeight, fill);
        }
        if (values.Text("target.state") is { Length: > 0 } state)
        {
            var stateWidth = writer.Measure(font, state);
            var sx = x + (width / 2) - (stateWidth / 2);
            writer.Text(canvas, place, style with { Colour = third }, state,
                (sx, y + StateDown, sx + stateWidth, y + StateDown + height));
        }
    }

    /// <summary>
    /// The tag of the member the pointer is on on the party panel: its name in capitals, its health bar, its state or hit points, and the help line, centred on
    /// the pointer and kept on the panel's column; in the skin's target style (the help line of the override's key in its low colour, as the original's 0x25).
    /// </summary>
    // orig: DrawRosterTargetName_ (d6spoke.c); as the original behaves: font 4, each line centred on the pointer's column, from 542 and ending before 638, 22 rows
    // under the pointer (from row 4, its bottom above 478 with a tag 23 high, 32 with the help line); the bar 10 rows under the name, the state at 15, the help at 24
    public void Roster(ICanvas canvas, UiPlacement place, ScreenSkin skin, PanelValues values, (int X, int Y) at)
    {
        const int Left = 542, Right = 638, Below = 22, Top = 4, Bottom = 478, BarDown = 10, BarHeight = 5, FillHeight = 3, StateDown = 15, HintDown = 24;
        const int ShortTag = 23, TallTag = 32;
        if (skin.Target is not { } target || at.X < 0 || values.Text("roster.name") is not { Length: > 0 } name)
        {
            return;
        }
        var font = pictures.Font(target.Text.Font);
        var height = font?.Height ?? PixelFont.Height;
        var style = target.Text with { Align = "Left", X = 0, Y = 0 };
        var hint = values.Text("roster.hint");
        var y = at.Y + Below;
        var tall = hint.Length > 0 ? TallTag : ShortTag;
        y = y < Top ? Top : y + tall >= Bottom ? Bottom - tall : y;
        int Width(string text) => writer.Measure(font, text);
        // a line centred on the pointer, from the panel's left; one that would reach its right ends there
        int LineLeft(int width)
        {
            var x = Math.Max(at.X - (width / 2), Left);
            return x + width >= Right ? Right - width : x;
        }
        void Line(string text, int top, string colour)
        {
            var width = Width(text);
            var x = LineLeft(width);
            var box = (x, top, x + width, top + height);
            if (target.Shadow.Length > 0)
            {
                writer.Text(canvas, place, style with { Colour = target.Shadow }, text, box, shadowLayer: font is { Shadow: not null });
            }
            writer.Text(canvas, place, style with { Colour = colour }, text, box);
        }
        Line(name, y, target.Text.Colour);
        if (int.TryParse(values.Text("roster.width"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var bar)
            && int.TryParse(values.Text("roster.filled"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var filled))
        {
            var fill = Colours.Of(values.Text("roster.third") switch { "low" => target.Low, "middle" => target.Middle, _ => target.High });
            var bx = LineLeft(bar + 2) + 1;
            SkinPainter.Fill(canvas, place, bx - 1, y + BarDown, bx + bar, y + BarDown + BarHeight - 1, Colours.Of(target.Edge));
            if (filled > 0)
            {
                SkinPainter.Fill(canvas, place, bx, y + BarDown + 1, bx + filled - 1, y + BarDown + FillHeight, fill);
            }
        }
        if (values.Text("roster.state") is { Length: > 0 } state)
        {
            Line(state, y + StateDown, target.Text.Colour);
        }
        if (hint.Length > 0)
        {
            Line(hint, y + HintDown, values.Text("roster.hint.colour") == "low" ? target.Low : target.Text.Colour);
        }
    }

    /// <summary>The box open over the screen (the sheet's item box, open until it is closed), or null: the skin's box when the values name one.</summary>
    public static ItemBoxSkin? Open(ScreenSkin skin, PanelValues values) =>
        values.Text(OpenBox + NameSuffix).Length > 0 || values.Text(OpenBox + PageSuffix).Length > 0 ? skin.ItemBox : null;

    /// <summary>Whether an element is the open box's: its operations' balls, the sheet's only buttons of the book's own.</summary>
    public static bool OnOpenBox(SkinElement e) => (e.Command is "BookElement" or "DivideControl" or "TextPageTurn") && e.Kind == nameof(WW.HostApi.ScreenElementKind.Button);

    /// <summary>Paints the open box (<see cref="Open"/>), or the item's text page that covers the sheet's page in its place.</summary>
    // orig: PCItemBox_ (pcinvent.c); the text page covers the page, only its turn button is set
    public void PaintOpen(ICanvas canvas, UiPlacement place, ItemBoxSkin box, PanelValues values)
    {
        var painter = _boxes ??= new ItemBoxPainter(pictures, writer);
        if (values.Text(OpenBox + PageSuffix).Length > 0)
        {
            painter.PaintPage(canvas, place, box, values, OpenBox + PageSuffix);
            return;
        }
        painter.Paint(canvas, place, box, values, OpenBox);
    }

    // the values' names of the info bar's line and the text window's help: an element's own by its suffix, the screen's default without one
    private const string OpenBox = "itembox", BoxSuffix = ".box.name", NameSuffix = ".name", PageSuffix = ".page", HoverSuffix = ".hover", HelpSuffix = ".help", InfoBarValue = "infobar", HelpValue = "help";

    /// <summary>The suffix of a value that is an element's tooltip (its key, or "Command:argument", then this).</summary>
    public const string TagSuffix = ".tag";

    /// <summary>Whether the values hold a tooltip of an element (a menu shows tooltips only then: the game room's, v18d).</summary>
    public static bool HasTags(PanelValues values) => values.Texts.Keys.Any(k => k.EndsWith(TagSuffix, StringComparison.Ordinal));

    // the value named for the element under the pointer (its key and the suffix), else the screen's default value; null when neither has a text
    private static string? Pointed(IReadOnlyList<SkinElement> elements, (int X, int Y) at, PanelValues values, string suffix, string fallback)
    {
        for (var i = elements.Count - 1; i >= 0 && at.X >= 0; i--)
        {
            var e = elements[i];
            if (e.Holds(at) && values.Text(e.Key + suffix).Length > 0)
            {
                return e.Key + suffix;
            }
        }
        return values.Text(fallback).Length > 0 ? fallback : null;
    }

    /// <summary>
    /// The name of the element the pointer rests on, once it has rested the delay (<paramref name="delayMs"/>, when <paramref name="shown"/>); a spot of
    /// <paramref name="spots"/> under the pointer, with its own line, comes before the elements. A name wider than <see cref="TipWidth"/> is broken at its spaces
    /// into lines, the box growing upwards (v18d: the game room's tooltips); <paramref name="named"/> false takes the values' tags only (a menu's), not the skin's
    /// names.
    /// </summary>
    // the name of the element the pointer rests on, once it has rested the delay, as the original draws its button tags: a box from the element's middle
    // column, above it, with the name in the tag font (kept inside the screen); the names are ours (the skin's names file)
    // orig: SB_SetTag_, SB_DrawTag_, ButtonTag_ (shopball.c); the tag's place and look, shown at once there
    // orig: ShopTag_, SB_MakeTagArea_ (shopball.c); our renderer's own hover label, repainted each frame
    // orig: SB_DoneTagArea_, SB_FreeTag_ (shopball.c); our renderer's own hover label, repainted each frame
    // orig: SB_EraseTag_ (shopball.c); our renderer's own hover label, repainted each frame
    public void Tooltip(ICanvas canvas, UiPlacement place, string screen, int set, IReadOnlyList<SkinElement> elements, (int X, int Y) at, PanelValues values,
        bool shown, int delayMs, IReadOnlyList<(SkinElement Spot, string Text)>? spots = null, bool named = true)
    {
        TooltipShown = null;
        if (!shown || pictures.Skin.Tooltip is not { } style || at.X < 0)
        {
            _tipFor = "";
            return;
        }
        SkinElement? under = null;
        string? name = null;
        // a spot inside an element with its own line (a member's second bar on its portrait) before the elements
        foreach (var (spot, text) in spots ?? [])
        {
            if (under is null && spot.Holds(at))
            {
                (under, name) = (spot, text);
            }
        }
        for (var i = elements.Count - 1; i >= 0 && under is null; i--)
        {
            var e = elements[i];
            if (e.Holds(at) && (values.Text(e.Key + TagSuffix) is { Length: > 0 } tag ? tag : values.Text($"{e.Command}:{e.Argument}{TagSuffix}") is { Length: > 0 } byArgument ? byArgument : named ? pictures.Skin.NameOf(screen, e.Command, e.Argument, set, e.Variant) : null) is { } text)
            {
                (under, name) = (e, text);
            }
        }
        var key = under is null ? "" : $"{screen}|{under.Command}|{under.Argument}|{under.Left}|{under.Top}";
        if (key != _tipFor)
        {
            (_tipFor, _tipSince) = (key, _clock.ElapsedMilliseconds);
        }
        if (under is null || name is null || _clock.ElapsedMilliseconds - _tipSince < delayMs)
        {
            return;
        }
        name = writer.Shown(name);                 // a tag's game text (an item's name) in the language pack's words, the box sized to them
        var font = pictures.Font(style.Font);
        // the original's box: the name's width and the padding on its left, one column on its right
        Func<string, int> wide = line => font is null ? (int)(line.Length * PixelFont.Advance / Math.Max(0.01f, place.Scale)) + style.PadX + 1 : font.Width(line) + style.PadX + 1;
        // the lines are the original's in every text mode (HD draws the same lines, each in a box its own measure sizes)
        var lines = Lines(name, wide);
        var originalWidth = lines.Max(wide);
        var (height, size) = (style.Height, 1f);
        var hd = font is null ? null : writer.CapSized(font, FontLook.Of(font).CapRows + TipCapStep);
        if (hd is { } capSized)
        {
            // HD (play test 2026-12-06: "too small"): the capitals one of the original's pixels taller than the tag font's, for reading; the box grows to
            // hold the line from the capitals to the descenders, with the same room round the capitals on every side
            var room = (int)MathF.Ceiling((capSized.Rows - (FontLook.Of(font!).CapRows + TipCapStep)) / 2f) + TipRoom;
            (height, size) = (Math.Max(style.Height, (int)MathF.Ceiling(capSized.Rows) + (2 * TipRoom)), capSized.Size);
            wide = line => writer.Measure(font, line, capSized.Size) + (2 * room);
        }
        var width = lines.Max(wide);
        var lineHeight = height;
        height *= lines.Count;
        // at the original's place: a box narrower in HD than the original's keeps the original's left at the screen's edge
        var left = Math.Clamp(((under.Left + under.Right + 1) / 2) + style.X, 0, Math.Max(0, UiPlacement.ScreenWidth - Math.Max(width, originalWidth)));
        // the box's bottom stays the original's (a taller box grows upwards), the whole box inside the screen
        var top = Math.Clamp(under.Top + style.Y - (height - style.Height), 0, UiPlacement.ScreenHeight - height);
        SkinPainter.Fill(canvas, place, left, top, left + width - 1, top + height - 1, Colours.Of(style.Fill));
        if (writer.Mode == TextMode.Hd)
        {
            Edge(canvas, place, (left, top, left + width, top + height), Colours.Of(style.Fill));
        }
        for (var i = 0; i < lines.Count; i++)
        {
            var lineTop = top + (i * lineHeight);
            writer.Label(canvas, place, font, lines[i], (left, lineTop, left + width - 1, lineTop + lineHeight - 1), (style.PadX, style.PadY), Colours.Of(style.Ink), size,
                asGiven: lines.Count > 1);       // a line of a name broken into lines: the name was shown in the pack's words above
        }
        TooltipShown = (name, (left, top, left + width - 1, top + height - 1));
    }

    // HD: a fine edge in a darker shade of the fill, one canvas pixel, so the box reads as a label and not a hole in the picture
    private static void Edge(ICanvas canvas, UiPlacement place, (int Left, int Top, int Right, int Bottom) box, (byte R, byte G, byte B) fill)
    {
        var (x0, y0, x1, y1) = place.ToCanvas(box.Left, box.Top, box.Right, box.Bottom);
        var edge = ((byte)(fill.R * 3 / 5), (byte)(fill.G * 3 / 5), (byte)(fill.B * 3 / 5));
        var (l, t, rt, bt) = ((int)x0, (int)y0, (int)MathF.Ceiling(x1) - 1, (int)MathF.Ceiling(y1) - 1);
        canvas.Fill(l, t, rt, t, edge);
        canvas.Fill(l, bt, rt, bt, edge);
        canvas.Fill(l, t, l, bt, edge);
        canvas.Fill(rt, t, rt, bt, edge);
    }

    /// <summary>The widest a tooltip's line grows (the 640 x 480 screen's pixels) before its name is broken into lines at its spaces.</summary>
    public const int TipWidth = 300;

    // a name in the lines of a tooltip: whole where it fits in TipWidth (every tooltip before v18d), else broken at its spaces, a word wider than the width alone
    private static List<string> Lines(string name, Func<string, int> wide)
    {
        if (wide(name) <= TipWidth)
        {
            return [name];
        }
        var lines = new List<string>();
        var line = "";
        foreach (var word in name.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var longer = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && wide(longer) > TipWidth)
            {
                lines.Add(line);
                longer = word;
            }
            line = longer;
        }
        lines.Add(line);
        return lines;
    }

    // HD tooltips: their capitals this many of the original's pixels taller than the tag font's; the room above the capitals and below the descenders
    // (the fit keeps two rows of the box clear on each side: its border and the letters' shadow)
    private const int TipCapStep = 1, TipRoom = 2;

    /// <summary>The tooltip the last picture drew (its text and its box on the 640 x 480 screen), or null: for the checks.</summary>
    public (string Text, (int Left, int Top, int Right, int Bottom) Box)? TooltipShown { get; private set; }
}
