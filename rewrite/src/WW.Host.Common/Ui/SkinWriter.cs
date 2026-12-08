using WW.Fonts;
using WW.Runner.Assets;
using WW.Runner.Screens;
using WW.Runner.Walk;

namespace WW.Host.Common.Ui;

/// <summary>
/// The skin's texts in the game's fonts: a text in its box (aligned, a smaller font or cut when too wide, a speaker's name in its colour), the dialog
/// window's lines, the text window's help, glyph by glyph; the host's plain letters where a font cannot be read. In <see cref="TextMode.Hd"/> each line
/// (broken as the original breaks it) becomes HD text runs (<see cref="TextLayout"/>) a canvas draws; in <see cref="TextMode.HdOriginal"/> the bitmap
/// lines are drawn smoothed (<see cref="HdOriginalLines"/>); in <see cref="TextMode.Original"/> glyph by glyph as the original.
/// </summary>
// new: no original counterpart; replaces Text_FGSTR_, DisplayDialogText_, DisplayDialogAlign3_ with a drawing from the skin's fonts
internal sealed class SkinWriter(SkinPictures pictures)
{
    private readonly HdOriginalLines _hdOriginal = new();

    /// <summary>How the text is drawn (the setting <c>display.text</c>); the original's bitmap glyphs unless set.</summary>
    public TextMode Mode { get; set; } = TextMode.Original;

    private FontSet? _fonts;

    /// <summary>The faces of the HD text (the shipped set unless set; read when HD text is first drawn).</summary>
    public FontSet Fonts { get => _fonts ??= FontSet.Default; set => _fonts = value; }

    /// <summary>When set, every line written is added to it (the HD text's checks).</summary>
    public List<WrittenLine>? Written { get; set; }

    /// <summary>
    /// The dialog window's lines, the newest at the bottom (DisplayDialogText_); with <paramref name="parts"/> (the lines' colour runs, one list a line) each
    /// part in its dialog colour, colour 1 the skin's. In HD, given the <paramref name="messages"/> the lines come from (DialogLines.Messages), the window
    /// shows those broken afresh at the HD widths; the game's own lines (its ring, the scrolling, the replays) stay the original's.
    /// </summary>
    public void DialogLines(ICanvas canvas, UiPlacement place, DialogSkin dialog, IReadOnlyList<string> lines, IReadOnlyList<IReadOnlyList<(byte Colour, string Text)>>? parts = null,
        IReadOnlyList<IReadOnlyList<(byte Colour, string Text)>>? messages = null)
    {
        var style = new TextStyle(dialog.Font, dialog.Colour, "Left", 0, 0);
        if (parts is null || parts.Count != lines.Count)
        {
            parts = [.. lines.Select(l => (IReadOnlyList<(byte Colour, string Text)>)[(DefaultColour, l)])];
        }
        if (Mode == TextMode.Hd && messages is { Count: > 0 })
        {
            parts = messages;
        }
        var width = dialog.Width > 0 ? dialog.Width : Mode == TextMode.Hd ? WindowWidth : 0;
        var coloured = parts.SelectMany(p => width > 0 ? Broken(style, p, width) : [p]).ToList();
        var shown = Math.Min(dialog.Lines, coloured.Count);
        var font = pictures.Font(style.Font);
        for (var i = 0; i < shown; i++)
        {
            var y = dialog.Bottom - (dialog.Step * i);
            if (coloured[^(i + 1)] is [(DefaultColour, var plain)])
            {
                Text(canvas, place, style, plain, (dialog.X, y, UiPlacement.ScreenWidth - dialog.X, y + dialog.Step));
                continue;
            }
            var runs = coloured[^(i + 1)].Select(p => (p.Text, Tint: p.Colour == DefaultColour || p.Colour >= DialogSpeakers.Colours.Count ? style.Rgb
                : Colours.Of(DialogSpeakers.Colours[p.Colour]))).ToList();
            var room = UiPlacement.ScreenWidth - (2 * dialog.X);
            var box = (dialog.X, y, UiPlacement.ScreenWidth - dialog.X, y + dialog.Step);
            if (Hd(canvas, place, font, runs, new LineFit(dialog.X, y, "Left", room, box), false, "dialog", false, string.Concat(runs.Select(r => r.Text))))
            {
                continue;
            }
            var x = dialog.X;
            foreach (var (text, tint) in runs)
            {
                Write(canvas, place, font, text, x, y, tint);
                // the next run goes on at the cursor, which each glyph moved by its width and the spacing (Font_StrWidth_): no spacing after the run
                // orig: DisplayDialogText_ (dialog.c) Text_STRXY_(12, run, -1, -1); Font_DrawString_ (font.c)
                x += font is null ? text.Length * PixelFont.Advance : font.Width(text);
            }
            var whole = string.Concat(runs.Select(r => r.Text));
            Record("dialog", whole, whole, box, place, (dialog.X, y, x, y + (font?.Height ?? PixelFont.Height)), false, null, false);
        }
    }

    private const byte DefaultColour = 1;

    /// <summary>The message window's text width (<c>gDialogLineW[0]</c>): the ring's lines are broken at it, and HD breaks the window's messages at it again.</summary>
    // orig: _gDialogLineW (dialog.c)
    public const int WindowWidth = 408;

    // a line's colour runs broken at the width as Broken breaks its text, each piece keeping its characters' colours
    private IEnumerable<IReadOnlyList<(byte Colour, string Text)>> Broken(TextStyle style, IReadOnlyList<(byte Colour, string Text)> line, int width)
    {
        var text = string.Concat(line.Select(p => p.Text));
        var colours = line.SelectMany(p => Enumerable.Repeat(p.Colour, p.Text.Length)).ToArray();
        var at = 0;
        foreach (var piece in Broken(style, text, width))
        {
            at = piece.Length == 0 ? at : text.IndexOf(piece, at, StringComparison.Ordinal);
            var parts = new List<(byte Colour, string Text)>();
            for (var i = 0; i < piece.Length; i++)
            {
                if (parts.Count > 0 && parts[^1].Colour == colours[at + i])
                {
                    parts[^1] = parts[^1] with { Text = parts[^1].Text + piece[i] };
                }
                else
                {
                    parts.Add((colours[at + i], piece[i].ToString()));
                }
            }
            at += piece.Length;
            yield return parts.Count > 0 ? parts : [(DefaultColour, "")];
        }
    }

    /// <summary>
    /// A line broken at <paramref name="width"/> pixels in the style's font: at its last space that fits, the rest on the next lines; by the bitmap font's
    /// widths, in HD by the HD line's (<see cref="Measure"/>). Only the drawing breaks here: the game's own lines (the message ring, its scrolling, the
    /// replays) are broken in the core and the runner by the original's measure in every mode.
    /// </summary>
    // orig: ReformDialogStrings_ (dialog.c)
    public IEnumerable<string> Broken(TextStyle style, string line, int width)
    {
        var font = pictures.Font(style.Font);
        while (font is not null && line.Length > 0 && Measure(font, line, style.HdSize) > width)
        {
            var fits = line.Length;
            while (fits > 0 && Measure(font, line[..fits], style.HdSize) > width)
            {
                fits--;
            }
            var cut = line.LastIndexOf(' ', Math.Max(0, fits - 1), Math.Max(0, fits));
            cut = cut <= 0 ? Math.Max(1, fits) : cut;
            yield return line[..cut].TrimEnd(' ');
            line = line[cut..].TrimStart(' ');
        }
        yield return line;
    }

    /// <summary>The text window's lines, centred, each too wide broken at its last space that fits and the rest carried to the next.</summary>
    // orig: DisplayDialogAlign3_, FixFormatDialogWindow_, ReformDialogStrings_ (dialog.c)
    public void TextWindow(ICanvas canvas, UiPlacement place, TextWindowSkin window, string text)
    {
        var font = pictures.Font(window.Font);
        var lines = text.Split('~').ToList();
        for (var i = 0; i < window.Rows.Count && i < lines.Count; i++)
        {
            var line = lines[i];
            var fits = line.Length;
            while (font is not null && fits > 0 && Measure(font, line[..fits]) > window.Width)
            {
                fits--;
            }
            if (fits < line.Length)
            {
                // the break at the last space within what fits; the rest (with a space) goes in front of the next line
                var cut = line.LastIndexOf(' ', Math.Max(0, fits - 1), Math.Max(0, fits));
                cut = cut <= 0 ? fits : cut;
                var rest = line[cut..].TrimStart(' ');
                var next = i + 1 < lines.Count ? lines[i + 1] : "";
                lines.Insert(i + 1, "");
                lines[i + 1] = rest + (next.Length > 0 ? " " + next : "");
                if (i + 2 < lines.Count)
                {
                    lines.RemoveAt(i + 2);
                }
                line = line[..cut].TrimEnd(' ');
            }
            var width = font?.Width(line) ?? line.Length * PixelFont.Advance;
            var colour = Colours.Of(window.Colour);
            var box = (window.Centre - (window.Width / 2), window.Rows[i], window.Centre + (window.Width / 2), window.Rows[i] + (font?.Height ?? PixelFont.Height));
            if (!Hd(canvas, place, font, [(line, colour)], new LineFit(window.Centre, window.Rows[i], "Centre", window.Width, box) { Free = true }, false, "window",
                false, line))
            {
                Write(canvas, place, font, line, window.Centre - (width / 2), window.Rows[i], colour);
                var left = window.Centre - (width / 2);
                Record("window", line, line, box, place, (left, window.Rows[i], left + width, window.Rows[i] + (font?.Height ?? PixelFont.Height)), false, null, false);
            }
        }
    }

    /// <summary>A text in a box: its lines ('~' parts them, as the requests' and the save slots' texts) in the style's font, placed in the box.</summary>
    // orig: Font_RevStrMax_, Text_XY_ (font.c); our renderer's own glyph widths, truncation and pen coordinates
    // orig: Text_GetXY_ (font.c); our renderer's own glyph widths, truncation and pen coordinates
    // orig: PlotScrollName_, PlotDoubleName_ (d6spoke.c); our renderer's own glyph widths, truncation and pen coordinates
    public void Text(ICanvas canvas, UiPlacement place, TextStyle style, string text, (int Left, int Top, int Right, int Bottom) e, bool shadowLayer = false)
    {
        var font = pictures.Font(style.Font);
        var lines = text.Split('~');
        var step = style.Step > 0 ? style.Step : (font?.Height ?? PixelFont.Height) + 2;
        var height = (lines.Length - 1) * step + (font?.Height ?? PixelFont.Height);
        var top = style.Y < 0 ? ((e.Top + e.Bottom + 1) / 2) - (height / 2) : e.Top + style.Y;
        var room = e.Right - e.Left + 1 - (2 * Math.Max(0, style.X));
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var lineFont = font;
            if (font is not null && font.Width(line) > room && style.Small.Length > 0 && pictures.Font(style.Small) is { } small)
            {
                lineFont = small;                         // too wide: the smaller font, then cut to the room
            }
            var cuts = lineFont is not null && line.Length > 1 && lineFont.Width(line) > room && style.Align != "Left";
            var fit = new LineFit(Anchor(style, e), top + (i * step), style.Align, room, e)
            {
                Tail = i == lines.Length - 1 ? style.Cursor.Length : 0, Size = style.HdSize > 0 ? style.HdSize : 1, Centred = style.Fit == "box" && lines.Length == 1,
                Free = style.Fit == "box",
            };
            if (Hd(canvas, place, font, HdParts(style, line, i == lines.Length - 1), fit, shadowLayer, "text", cuts, line))
            {
                continue;                                 // HD: the whole line (a name the original cuts fits whole where it can), fitted to the room
            }
            var given = line;
            while (lineFont is not null && line.Length > 1 && lineFont.Width(line) > room && style.Align != "Left")
            {
                line = line[..^1];
            }
            var shown = line;
            var width = lineFont?.Width(line) ?? (int)(line.Length * PixelFont.Advance / Math.Max(0.01f, place.Scale));
            var left = style.Align.Equals("Centre", StringComparison.OrdinalIgnoreCase) ? ((e.Left + e.Right + 1) / 2) - (width / 2)
                : style.Align.Equals("Right", StringComparison.OrdinalIgnoreCase) ? e.Right - style.X - width : e.Left + style.X;
            var lineTop = top + (i * step) + (lineFont is not null && font is not null ? (font.Height - lineFont.Height) / 2 : 0);
            var start = left;
            if (style.Align.Equals("Left", StringComparison.OrdinalIgnoreCase) && Speaker(line) is { } spoken)
            {
                // the speaker's name in its colour, the rest in the line's
                var name = line[..spoken.Length];
                Write(canvas, place, lineFont, name, left, lineTop, spoken.Colour);
                // the rest at the cursor the name's glyphs left (Font_DrawString_: each glyph's width and the spacing), as the dialog window's runs
                left += lineFont?.Width(name) ?? (int)(name.Length * PixelFont.Advance / Math.Max(0.01f, place.Scale));
                line = line[spoken.Length..];
            }
            Write(canvas, place, lineFont, line, left, lineTop, style.Rgb, shadowLayer);
            if (i == lines.Length - 1 && style.Cursor.Length > 0)
            {
                // the cursor at the pen's place after the line (Text_CHXY_ at the text's x plus Font_StrWidth_)
                // orig: MsgReqInputStrVerify_, MsgReqSpokeInputStrVerify_ (msgreq.c)
                Write(canvas, place, lineFont, style.Cursor, left + width, lineTop, style.Rgb, shadowLayer);
            }
            Record("text", given, shown, e, place,
                (start, lineTop, start + width, lineTop + (lineFont?.Height ?? PixelFont.Height)), shadowLayer, null, cuts);
        }
    }

    /// <summary>
    /// The columns of the 640 x 480 screen a one-line text's ink covers as <see cref="Text"/> writes it in the box <paramref name="e"/>: the bitmap
    /// glyphs' (with <paramref name="bitmap"/>, or outside HD), else the HD line's (its letters' and the original's symbols'); null with no ink.
    /// </summary>
    public (float Left, float Right)? InkSpan(UiPlacement place, TextStyle style, string text, (int Left, int Top, int Right, int Bottom) e, bool bitmap)
    {
        if (pictures.Font(style.Font) is not { } font || text.Length == 0)
        {
            return null;
        }
        var look = FontLook.Of(font);
        if (bitmap || Mode != TextMode.Hd || pictures.KeyOf(font) is not { } key)
        {
            var width = font.Width(text);
            var x = style.Align.Equals("Centre", StringComparison.OrdinalIgnoreCase) ? ((e.Left + e.Right + 1) / 2) - (width / 2)
                : style.Align.Equals("Right", StringComparison.OrdinalIgnoreCase) ? e.Right - style.X - width : e.Left + style.X;
            (float, float)? span = null;
            foreach (var c in text)
            {
                if (look.Ink(c) is { } ink)
                {
                    span = (span?.Item1 ?? x + ink.First, x + ink.Last + 1);
                }
                x += (c < font.Widths.Count ? font.Widths[c] : 0) + font.Spacing;
            }
            return span;
        }
        var top = style.Y < 0 ? ((e.Top + e.Bottom + 1) / 2) - (font.Height / 2) : e.Top + style.Y;
        var fit = new LineFit(Anchor(style, e), top, style.Align, e.Right - e.Left + 1 - (2 * Math.Max(0, style.X)), e)
        {
            Size = style.HdSize > 0 ? style.HdSize : 1, Centred = style.Fit == "box", Free = style.Fit == "box",
        };
        if (TextLayout.Line(Fonts, key, font, HdParts(style, text, true), fit, place, false) is not { } laid)
        {
            return null;
        }
        var spans = laid.Runs.Select(r => GlyphAtlas.Shared.Ink(r, 1)).OfType<(int L, int T, int R, int B)>().Select(r => ((float)r.L, (float)r.R + 1))
            .Concat(laid.Symbols.Select(m => (m.X, Ink: look.Ink(m.C))).Where(m => m.Ink is not null)
                .Select(m => (m.X + (m.Ink!.Value.First * place.Scale), m.X + ((m.Ink.Value.Last + 1) * place.Scale)))).ToList();
        if (spans.Count == 0)
        {
            return null;
        }
        // canvas columns back to the screen's, in the box's region (UiPlacement.ToCanvas places a box by its region)
        var (x0, _, x1, _) = place.ToCanvas(e.Left, e.Top, e.Right + 1, e.Bottom + 1);
        float Screen(float cx) => e.Left + ((cx - x0) * (e.Right + 1 - e.Left) / Math.Max(0.001f, x1 - x0));
        return (Screen(spans.Min(s => s.Item1)), Screen(spans.Max(s => s.Item2)));
    }

    // the HD line's anchor in its box: its left, centre or right as the style aligns it
    private static float Anchor(TextStyle style, (int Left, int Top, int Right, int Bottom) e) =>
        style.Align.Equals("Centre", StringComparison.OrdinalIgnoreCase) ? (e.Left + e.Right + 1) / 2f
        : style.Align.Equals("Right", StringComparison.OrdinalIgnoreCase) ? e.Right - style.X : e.Left + style.X;

    // an HD line's colour parts: a speaker's name in its colour, the rest in the style's, the cursor after the last line
    private List<(string Text, (byte R, byte G, byte B) Colour)> HdParts(TextStyle style, string line, bool last)
    {
        var parts = new List<(string Text, (byte R, byte G, byte B) Colour)>();
        if (Mode != TextMode.Hd)
        {
            return parts;
        }
        if (style.Align.Equals("Left", StringComparison.OrdinalIgnoreCase) && Speaker(line) is { } spoken)
        {
            parts.Add((line[..spoken.Length], spoken.Colour));
            line = line[spoken.Length..];
        }
        parts.Add((line, style.Rgb));
        if (last && style.Cursor.Length > 0)
        {
            parts.Add((style.Cursor, style.Rgb));
        }
        return parts;
    }

    // the speakers' colours of the values shown (DialogSpeakers: "speaker:NAME", "speaker:*" for any other name)
    private Dictionary<string, (byte R, byte G, byte B)> _speakers = [];

    // orig: SetDialogFontColor_ (font.c); our renderer's own per-speaker text colours
    public void Speakers(PanelValues values) =>
        _speakers = values.Texts.Where(t => t.Key.StartsWith(DialogSpeakers.Prefix, StringComparison.Ordinal))
            .ToDictionary(t => t.Key[DialogSpeakers.Prefix.Length..], t => Colours.Of(t.Value));

    // a line said by someone ("NAME: ..."): its "NAME: " part's length and the speaker's colour, or null
    private (int Length, (byte R, byte G, byte B) Colour)? Speaker(string line)
    {
        const int LongestName = 32;
        var colon = line.IndexOf(": ", StringComparison.Ordinal);
        if (_speakers.Count == 0 || colon <= 0 || colon > LongestName)
        {
            return null;
        }
        var name = line[..colon];
        return _speakers.TryGetValue(name, out var colour) ? (colon + 2, colour) : null;
    }

    // a line in HD (Hd mode, a font of the skin the font set draws): its runs drawn, or its outline plane's plate; false: drawn the original's way.
    // given: the line as the checks name it (without the cursor the parts may end with)
    private bool Hd(ICanvas canvas, UiPlacement place, FontImage? font, IReadOnlyList<(string Text, (byte R, byte G, byte B) Colour)> parts, LineFit fit,
        bool outlineLayer, string kind, bool originalCuts, string given)
    {
        if (Mode != TextMode.Hd || font is null || parts.Count == 0 || pictures.KeyOf(font) is not { } key)
        {
            return false;
        }
        if (outlineLayer && font.Shadow is null)
        {
            return true;                                  // no outline plane: nothing to draw (as the bitmap's shadow layer)
        }
        if (TextLayout.Line(Fonts, key, font, parts, fit, place, outlineLayer) is not { } laid)
        {
            return false;
        }
        if (laid.Plate is { } plate)
        {
            canvas.Fill(plate.X0, plate.Y0, plate.X1, plate.Y1, plate.Colour);
        }
        foreach (var run in laid.Runs)
        {
            canvas.Text(run);
        }
        foreach (var (c, x, y, colour) in laid.Symbols)
        {
            // a character the face has no letter for: the original font's own glyph, smoothed (its outline plane on the outline layer)
            if ((outlineLayer ? font.Shadow : font.Picture) is { } strip)
            {
                _hdOriginal.DrawAt(canvas, place, font, strip, c.ToString(), x, y, colour);
            }
        }
        Record(kind, given, laid.Shown, fit.Box, place, default, outlineLayer, laid, originalCuts);
        return true;
    }

    // a line drawn, for the checks (only when Written is set): a bitmap line's rectangle on the 640 x 480 screen, an HD line's fit and runs
    private void Record(string kind, string text, string shown, (int, int, int, int) box, UiPlacement place, (int X0, int Y0, int X1, int Y1) rect, bool outline,
        LaidLine? laid, bool originalCuts)
    {
        if (Written is null)
        {
            return;
        }
        var (x0, y0, x1, y1) = laid is null ? place.ToCanvas(rect.X0, rect.Y0, rect.X1, rect.Y1) : default;
        Written.Add(new WrittenLine(kind, text, shown, box, (x0, y0, x1, y1), laid?.Shrink ?? 1, laid?.Squeeze ?? 1, laid?.Runs ?? [], outline, originalCuts));
    }

    /// <summary>
    /// A line in a game font at a place of the 640 x 480 screen: in HD mode an HD line from there (its room the line's own width: the boxes drawn round
    /// it are the bitmap's), else glyph by glyph (smoothed in HD original mode); without the font, the host's plain letters at the same place.
    /// </summary>
    // orig: Font_DrawString_, Text_FGSTR_ (font.c); our renderer's own tinted glyph strips and shadow pass
    // orig: Text_FGSGSTR_, Text_DSTR_ (font.c); our renderer's own tinted glyph strips and shadow pass
    // orig: Text_CHXY_, Text_STRXY_ (font.c); our renderer's own tinted glyph strips and shadow pass
    // orig: Font_FgBgSg_ (font.c); our renderer's own tinted glyph strips and shadow pass
    public void Line(ICanvas canvas, UiPlacement place, FontImage? font, string line, int x, int y, (byte R, byte G, byte B) tint)
    {
        var width = Measure(font, line);
        var box = (x, y, x + width - 1, y + (font?.Height ?? PixelFont.Height) - 1);
        if (!Hd(canvas, place, font, [(line, tint)], new LineFit(x, y, "Left", width, box) { Free = true }, false, "line", false, line))
        {
            Write(canvas, place, font, line, x, y, tint);
            Record("line", line, line, box, place, (x, y, x + width, y + (font?.Height ?? PixelFont.Height)), false, null, false);
        }
    }

    /// <summary>
    /// A line's width in the 640 x 480 screen's pixels as it is drawn: the HD line's at its role's size (times <paramref name="size"/>, 0: 1) in HD, else the
    /// bitmap font's (the host's plain letters without a font). What boxes are sized to and lines broken by.
    /// </summary>
    public int Measure(FontImage? font, string text, float size = 0)
    {
        if (Mode == TextMode.Hd && font is not null && pictures.KeyOf(font) is { } key && TextLayout.Width(Fonts, key, font, text, size > 0 ? size : 1) is { } hd)
        {
            return (int)MathF.Ceiling(hd);
        }
        return font?.Width(text) ?? text.Length * PixelFont.Advance;
    }

    /// <summary>
    /// HD: the size factor that draws the font's capitals <paramref name="capRows"/> of the 640 x 480 screen's pixels high and the rows its line needs
    /// (capitals to descenders); null outside HD or for a font the set does not draw.
    /// </summary>
    public (float Size, float Rows)? CapSized(FontImage? font, int capRows) =>
        Mode == TextMode.Hd && font is not null && pictures.KeyOf(font) is { } key ? TextLayout.CapSized(Fonts, key, font, capRows) : null;

    /// <summary>
    /// A label in a box (a tooltip): in HD centred in the box both ways (the box sized by <see cref="Measure"/> with even room round it); else the bitmap
    /// line at the box's left and top plus the padding, as the original.
    /// </summary>
    public void Label(ICanvas canvas, UiPlacement place, FontImage? font, string text, (int Left, int Top, int Right, int Bottom) box, (int X, int Y) pad,
        (byte R, byte G, byte B) tint, float size = 1)
    {
        var fit = new LineFit((box.Left + box.Right + 1) / 2f, box.Top + pad.Y, "Centre", box.Right - box.Left + 1, box) { Centred = true, Free = true, Size = size };
        if (!Hd(canvas, place, font, [(text, tint)], fit, false, "label", false, text))
        {
            Line(canvas, place, font, text, box.Left + pad.X, box.Top + pad.Y, tint);
        }
    }

    // a bitmap line glyph by glyph (or smoothed whole: HD original), or the host's plain letters where there is no font
    private void Write(ICanvas canvas, UiPlacement place, FontImage? font, string line, int x, int y, (byte R, byte G, byte B) tint, bool shadowLayer = false)
    {
        var strip = shadowLayer ? font?.Shadow : font?.Picture;
        if (shadowLayer && strip is null)
        {
            return;
        }
        if (font is null || strip is null)
        {
            var (cx, cy) = place.ToCanvas(x, y);
            canvas.Write(line, (int)cx, (int)cy, tint);
            return;
        }
        if (Mode == TextMode.HdOriginal)
        {
            _hdOriginal.Draw(canvas, place, font, strip, line, x, y, tint);
            return;
        }
        foreach (var c in line)
        {
            var glyph = c < font.Widths.Count ? c : '?';
            var width = font.Widths[glyph];
            if (width > 0)
            {
                var (x0, y0, x1, y1) = place.ToCanvas(x, y, x + width, y + font.Height);
                canvas.Image(strip, font.Left[glyph], 0, width, font.Height, x0, y0, x1, y1, tint, place.Sampling);
            }
            x += width + font.Spacing;
        }
    }
}

/// <summary>A line the writer drew (the HD text's checks): what, where, and how the HD fit treated it.</summary>
/// <param name="Kind">Which entry drew it: <c>text</c> (a box's), <c>dialog</c> (a coloured line of the message window), <c>window</c>, <c>line</c> (a direct line), <c>label</c> (an HD tooltip on its own fill).</param>
/// <param name="Text">The line as given (the same in every mode).</param>
/// <param name="Shown">The characters drawn (fewer when cut).</param>
/// <param name="Box">The element's box on the 640 x 480 screen (right and bottom included).</param>
/// <param name="Rect">A bitmap line's canvas rectangle (its glyphs' cells; default for HD: its runs' ink says).</param>
/// <param name="Shrink">The HD fit's size factor.</param>
/// <param name="Squeeze">The HD fit's squeeze.</param>
/// <param name="Runs">The HD runs (empty for a bitmap line).</param>
/// <param name="Outline">The outline plane's layer.</param>
/// <param name="OriginalCuts">The original cuts this line (too wide for its room, centred or right-aligned).</param>
// new: no original counterpart; a check of the drawing
internal sealed record WrittenLine(string Kind, string Text, string Shown, (int Left, int Top, int Right, int Bottom) Box, (float X0, float Y0, float X1, float Y1) Rect,
    float Shrink, float Squeeze, IReadOnlyList<TextRun> Runs, bool Outline, bool OriginalCuts);
