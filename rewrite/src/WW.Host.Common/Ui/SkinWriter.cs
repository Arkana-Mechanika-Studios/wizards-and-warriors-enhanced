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
internal sealed partial class SkinWriter(SkinPictures pictures)
{
    private readonly HdOriginalLines _hdOriginal = new();

    private TextMode _mode = TextMode.Original;

    /// <summary>
    /// How the text is drawn (the setting <c>display.text</c>); the original's bitmap glyphs unless set; HD whatever it is set to while a language pack
    /// uses letters the game's fonts lack (<see cref="Languages.LanguageOverlay.NeedsHd"/>).
    /// </summary>
    public TextMode Mode { get => Language is { NeedsHd: true } ? TextMode.Hd : _mode; set => _mode = value; }

    private FontSet? _fonts;

    /// <summary>The faces of the HD text (the shipped set unless set; read when HD text is first drawn).</summary>
    public FontSet Fonts { get => _fonts ??= FontSet.Default; set => _fonts = value; }

    private Languages.LanguageOverlay? _language;

    /// <summary>
    /// The language pack the texts are drawn in (null: the English as given): each text is turned into the pack's words here, where it is drawn, and
    /// nowhere else; its own HD fonts draw it where it brings them.
    /// </summary>
    public Languages.LanguageOverlay? Language
    {
        get => _language;
        set
        {
            _language = value;
            _fonts = value?.Fonts;
        }
    }

    /// <summary>
    /// Whether a line is drawn in HD: in HD lettering; else, with a language pack, a line holding a letter its font lacks (a letter the pack's own pixel fonts
    /// do not draw: the HD text is the fallback for it).
    /// </summary>
    private bool InHd(FontImage? font, string text) =>
        Mode == TextMode.Hd || ((Language is not null || HdFallback) && font is not null && text.Any(c => c > '~' && !font.Has(c)));

    /// <summary>Whether a line holding a letter its font lacks is drawn in HD without a language pack set (the translators' preview of a pack's texts).</summary>
    public bool HdFallback { get; init; }

    /// <summary>A text as it is drawn: the language pack's words for it, or the text itself (no pack, or none of its words for it).</summary>
    public string Shown(string text) => Language?.Overlay.Translate(text) ?? text;

    /// <summary>
    /// Whether the message windows show their messages broken afresh (HD, or any language pack: a translated message is broken at the window's width in
    /// the font that draws it), not the game's own broken lines.
    /// </summary>
    public bool Rebreaks => Mode == TextMode.Hd || Language is not null;

    /// <summary>
    /// A text broken at <paramref name="width"/> as <see cref="Broken(TextStyle, string, int)"/> breaks it, in the language pack's words: the pieces of a
    /// translated text are marked as the pack's (drawn as they are, never looked up again).
    /// </summary>
    public IEnumerable<string> ShownBroken(TextStyle style, string text, int width)
    {
        var shown = Shown(text);
        foreach (var piece in Broken(style, shown, width))
        {
            if (!ReferenceEquals(shown, text))
            {
                Language?.Overlay.Drawn(piece);
            }
            yield return piece;
        }
    }

    // a message's colour parts in the pack's words: each part's own when every part with letters is translated; else a speaker's "NAME:" part its own
    // and the line after it whole in its last part's colour (a line with a keyword in its own colour); else the whole in its last part's colour; else the
    // parts the pack translates
    private IReadOnlyList<(byte Colour, string Text)> ShownParts(IReadOnlyList<(byte Colour, string Text)> parts)
    {
        // the parts looked up without counting a part no key gives (the line or the whole may be one); counted when drawn as they are
        var shown = parts.Select(p => (p.Colour, Text: Language?.Overlay.Try(p.Text) ?? p.Text)).ToList();
        var changed = shown.Select((p, i) => !ReferenceEquals(p.Text, parts[i].Text)).ToList();
        if (changed.Contains(true) && parts.Select((p, i) => changed[i] || !p.Text.Any(char.IsLetter)).All(c => c))
        {
            return shown;
        }
        if (parts.Count >= 2)
        {
            var line = string.Concat(parts.Skip(1).Select(p => p.Text));
            if (parts[0].Text.TrimEnd(' ').EndsWith(':') && Language?.Overlay.Try(line) is { } said)
            {
                return [shown[0], (parts[^1].Colour, said)];
            }
            var whole = string.Concat(parts.Select(p => p.Text));
            if (Language?.Overlay.Try(whole) is { } words)
            {
                return [(parts[^1].Colour, words)];
            }
        }
        foreach (var (_, text) in parts)
        {
            Shown(text);                       // drawn as they are: counted where no key gives them
        }
        return changed.Contains(true) ? shown : parts;
    }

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
        var translated = new HashSet<int>();
        if (Rebreaks && messages is { Count: > 0 })
        {
            parts = Language is null ? messages : [.. messages.Select(ShownParts)];
            translated = [.. Enumerable.Range(0, messages.Count).Where(i => !ReferenceEquals(parts[i], messages[i]))];
        }
        var width = dialog.Width > 0 ? dialog.Width : Rebreaks ? WindowWidth : 0;
        var coloured = new List<IReadOnlyList<(byte Colour, string Text)>>();
        for (var m = 0; m < parts.Count; m++)
        {
            var pieces = width > 0 ? Broken(style, parts[m], width).ToList() : [parts[m]];
            // a translated message's lines are the pack's words: drawn as they are, never looked up again
            foreach (var text in translated.Contains(m) ? pieces.SelectMany(p => p.Select(r => r.Text).Append(string.Concat(p.Select(r => r.Text)))) : [])
            {
                Language?.Overlay.Drawn(text);
            }
            coloured.AddRange(pieces);
        }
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
            Record("dialog", whole, whole, box, place, (dialog.X, y, x, y + (font?.Height ?? PixelFont.Height)), false, null, false, font);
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
        text = Shown(text);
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
                Record("window", line, line, box, place, (left, window.Rows[i], left + width, window.Rows[i] + (font?.Height ?? PixelFont.Height)), false, null, false, font);
            }
        }
    }

    /// <summary>
    /// A text in a box: its lines ('~' parts them, as the requests' and the save slots' texts) in the style's font, placed in the box; as typed when asTyped
    /// (a name, a map note); as given when asGiven (in the pack's words already, or a player's: never looked up, fitted whole as the pack's words are).
    /// </summary>
    // orig: Font_RevStrMax_, Text_XY_ (font.c); our renderer's own glyph widths, truncation and pen coordinates
    // orig: Text_GetXY_ (font.c); our renderer's own glyph widths, truncation and pen coordinates
    // orig: PlotScrollName_, PlotDoubleName_ (d6spoke.c); our renderer's own glyph widths, truncation and pen coordinates
    public void Text(ICanvas canvas, UiPlacement place, TextStyle style, string text, (int Left, int Top, int Right, int Bottom) e, bool shadowLayer = false,
        bool asTyped = false, bool asGiven = false)
    {
        var words = asTyped || asGiven ? text : Shown(text);
        // the pack's words (translated here, or already the pack's: a broken message's line, our own words, a text given as it is): fitted to the box whole
        // (no longer the original's line)
        var translated = !asTyped && (asGiven ? Language is not null : !ReferenceEquals(words, text) || Language?.IsPacks(text) == true);
        text = words;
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
                Free = style.Fit == "box" || translated, Whole = translated,
            };
            if (Hd(canvas, place, font, HdParts(style, line, i == lines.Length - 1), fit, shadowLayer, "text", cuts, line))
            {
                continue;                                 // HD: the whole line (a name the original cuts fits whole where it can), fitted to the room
            }
            var given = line;
            // a tight style's line too wide: its glyphs set closer, a pixel a gap at a time down to touching (the font's own glyphs kept whole)
            while (style.Tight && lineFont is not null && lineFont.Spacing > 0 && room > 0 && lineFont.Width(line) - lineFont.Spacing > room)
            {
                lineFont = lineFont with { Spacing = lineFont.Spacing - 1 };
            }
            // the pack's words (or a tight line) wider than the room: narrowed to it, never cut (LanguageCheck's warning); the game's English is cut as
            // the original cuts
            var narrow = (translated || style.Tight) && lineFont is not null && room > 0 && lineFont.Width(line) > room ? room / (float)lineFont.Width(line) : 1f;
            while (narrow == 1f && lineFont is not null && line.Length > 1 && lineFont.Width(line) > room && style.Align != "Left")
            {
                line = line[..^1];
            }
            var shown = line;
            var width = narrow < 1f ? room : lineFont?.Width(line) ?? (int)(line.Length * PixelFont.Advance / Math.Max(0.01f, place.Scale));
            // a narrowed line fills the room: it starts at the room's left whatever the alignment
            var left = narrow < 1f ? e.Left + Math.Max(0, style.X)
                : style.Align.Equals("Centre", StringComparison.OrdinalIgnoreCase) ? ((e.Left + e.Right + 1) / 2) - (width / 2)
                : style.Align.Equals("Right", StringComparison.OrdinalIgnoreCase) ? e.Right - style.X - width : e.Left + style.X;
            var lineTop = top + (i * step) + (lineFont is not null && font is not null ? (font.Height - lineFont.Height) / 2 : 0);
            var start = left;
            float pen = left;
            if (style.Align.Equals("Left", StringComparison.OrdinalIgnoreCase) && Speaker(line) is { } spoken)
            {
                // the speaker's name in its colour, the rest in the line's
                var name = line[..spoken.Length];
                Write(canvas, place, lineFont, name, pen, lineTop, spoken.Colour, narrow: narrow);
                // the rest at the cursor the name's glyphs left (Font_DrawString_: each glyph's width and the spacing), as the dialog window's runs
                pen += (lineFont?.Width(name) ?? (int)(name.Length * PixelFont.Advance / Math.Max(0.01f, place.Scale))) * narrow;
                line = line[spoken.Length..];
            }
            Write(canvas, place, lineFont, line, pen, lineTop, style.Rgb, shadowLayer, narrow);
            if (i == lines.Length - 1 && style.Cursor.Length > 0)
            {
                // the cursor at the pen's place after the line (Text_CHXY_ at the text's x plus Font_StrWidth_)
                // orig: MsgReqInputStrVerify_, MsgReqSpokeInputStrVerify_ (msgreq.c)
                Write(canvas, place, lineFont, style.Cursor, pen + width, lineTop, style.Rgb, shadowLayer);
            }
            Record("text", given, shown, e, place,
                (start, lineTop, start + width, lineTop + (lineFont?.Height ?? PixelFont.Height)), shadowLayer, null, cuts, lineFont);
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
                x += font.Widths[font.Glyph(c)] + font.Spacing;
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
        if (!InHd(pictures.Font(style.Font), line))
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

    // a line in HD (Hd mode, a font of the skin the font set draws): its runs drawn, or its outline plane's plate; false: drawn the original's way.
    // given: the line as the checks name it (without the cursor the parts may end with)
    private bool Hd(ICanvas canvas, UiPlacement place, FontImage? font, IReadOnlyList<(string Text, (byte R, byte G, byte B) Colour)> parts, LineFit fit,
        bool outlineLayer, string kind, bool originalCuts, string given)
    {
        if (font is null || parts.Count == 0 || !InHd(font, string.Concat(parts.Select(p => p.Text))) || pictures.KeyOf(font) is not { } key)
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
        Record(kind, given, laid.Shown, fit.Box, place, default, outlineLayer, laid, originalCuts, font);
        return true;
    }

    // a line drawn, for the checks (only when Written is set): a bitmap line's rectangle on the 640 x 480 screen, an HD line's fit and runs
    private void Record(string kind, string text, string shown, (int, int, int, int) box, UiPlacement place, (int X0, int Y0, int X1, int Y1) rect, bool outline,
        LaidLine? laid, bool originalCuts, FontImage? font)
    {
        if (Written is null)
        {
            return;
        }
        var (x0, y0, x1, y1) = laid is null ? place.ToCanvas(rect.X0, rect.Y0, rect.X1, rect.Y1) : default;
        Written.Add(new WrittenLine(kind, text, shown, box, (x0, y0, x1, y1), laid?.Shrink ?? 1, laid?.Squeeze ?? 1, laid?.Runs ?? [], outline, originalCuts)
        {
            Font = font is null ? "" : pictures.KeyOf(font) ?? "",
        });
    }

    /// <summary>
    /// A line in a game font at a place of the 640 x 480 screen: in HD mode an HD line from there (its room the line's own width: the boxes drawn round
    /// it are the bitmap's), else glyph by glyph (smoothed in HD original mode); without the font, the host's plain letters at the same place. With a
    /// <paramref name="room"/> (above 0), a line wider than it is narrowed to fit it whole, as <see cref="Text"/> draws a pack's words in their box.
    /// </summary>
    // orig: Font_DrawString_, Text_FGSTR_ (font.c); our renderer's own tinted glyph strips and shadow pass
    // orig: Text_FGSGSTR_, Text_DSTR_ (font.c); our renderer's own tinted glyph strips and shadow pass
    // orig: Text_CHXY_, Text_STRXY_ (font.c); our renderer's own tinted glyph strips and shadow pass
    // orig: Font_FgBgSg_ (font.c); our renderer's own tinted glyph strips and shadow pass
    public void Line(ICanvas canvas, UiPlacement place, FontImage? font, string line, int x, int y, (byte R, byte G, byte B) tint, int room = 0)
    {
        var measured = Measure(font, line);
        var fits = room > 0 && measured > room;
        var box = (x, y, x + (fits ? room : measured) - 1, y + (font?.Height ?? PixelFont.Height) - 1);
        if (!Hd(canvas, place, font, [(line, tint)], new LineFit(x, y, "Left", fits ? room : measured, box) { Free = true, Whole = fits }, false, "line", false, line))
        {
            // the bitmap line narrowed by its glyphs' own width, as Text narrows it
            var narrow = room > 0 && font is not null && font.Width(line) > room ? room / (float)font.Width(line) : 1f;
            var width = narrow < 1f ? room : measured;
            Write(canvas, place, font, line, x, y, tint, narrow: narrow);
            Record("line", line, line, box, place, (x, y, x + width, y + (font?.Height ?? PixelFont.Height)), false, null, false, font);
        }
    }

    /// <summary>
    /// A line's width in the 640 x 480 screen's pixels as it is drawn: the HD line's at its role's size (times <paramref name="size"/>, 0: 1) in HD, else the
    /// bitmap font's (the host's plain letters without a font). What boxes are sized to and lines broken by.
    /// </summary>
    public int Measure(FontImage? font, string text, float size = 0)
    {
        if (InHd(font, text) && font is not null && pictures.KeyOf(font) is { } key && TextLayout.Width(Fonts, key, font, text, size > 0 ? size : 1) is { } hd)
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
    /// line at the box's left and top plus the padding, as the original. As given when asGiven (a line of a text shown already: never looked up).
    /// </summary>
    public void Label(ICanvas canvas, UiPlacement place, FontImage? font, string text, (int Left, int Top, int Right, int Bottom) box, (int X, int Y) pad,
        (byte R, byte G, byte B) tint, float size = 1, bool asGiven = false)
    {
        text = asGiven ? text : Shown(text);
        var fit = new LineFit((box.Left + box.Right + 1) / 2f, box.Top + pad.Y, "Centre", box.Right - box.Left + 1, box) { Centred = true, Free = true, Size = size };
        if (!Hd(canvas, place, font, [(text, tint)], fit, false, "label", false, text))
        {
            Line(canvas, place, font, text, box.Left + pad.X, box.Top + pad.Y, tint);
        }
    }

    // a bitmap line glyph by glyph (or smoothed whole: HD original), or the host's plain letters where there is no font; narrow (below 1: a language
    // pack's line wider than its box) scales each glyph and its advance across, placed at the window's pixels, its height kept
    private void Write(ICanvas canvas, UiPlacement place, FontImage? font, string line, float x, int y, (byte R, byte G, byte B) tint, bool shadowLayer = false,
        float narrow = 1f)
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
            _hdOriginal.Draw(canvas, place, font, strip, line, x, y, tint, narrow);
            return;
        }
        foreach (var c in line)
        {
            var glyph = font.Glyph(c);
            var width = font.Widths[glyph];
            if (width > 0)
            {
                var (x0, y0, x1, y1) = place.ToCanvas(x, y, x + (width * narrow), y + font.Height);
                canvas.Image(strip, font.Left[glyph], 0, width, font.Height, x0, y0, x1, y1, tint, place.Sampling);
            }
            x += (width + font.Spacing) * narrow;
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
    float Shrink, float Squeeze, IReadOnlyList<TextRun> Runs, bool Outline, bool OriginalCuts)
{
    /// <summary>The skin's key of the font the line is drawn in ("" without one).</summary>
    public string Font { get; init; } = "";
}
