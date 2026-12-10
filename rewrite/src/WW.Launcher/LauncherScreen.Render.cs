using WW.Runner.Menus;

namespace WW.Launcher;

// new: the launcher's drawing: a 1280 x 720 design scaled to the window, TrueType text, the art slots with their stand-ins (LauncherScreen.Art.cs); after Darklands
// Restoration's LauncherScreen.Render.cs (the user's own code, GPL-3): rewrite/PROVENANCE.md; the colours are the game's dark stone and gold, not Darklands' parchment
internal sealed partial class LauncherScreen
{
    /// <summary>The design's size in design pixels; the picture is drawn at the scale that fits the surface and centred (the painting covers all of it).</summary>
    public const int DesignWidth = 1280;

    /// <summary>The design's height.</summary>
    public const int DesignHeight = 720;

    private const uint Black = 0x000000;
    private const uint PanelFill = 0x1A1714;
    private const uint RowFill = 0x24201B;
    private const uint FocusFill = 0x3A3022;
    private const uint HoverFill = 0x2D261D;
    private const uint FieldFill = 0x110E0B;
    private const uint Gold = 0xE3B64F;
    private const uint GoldDim = 0x8C6B2E;
    private const uint Cream = 0xEADFC8;
    private const uint Label = 0xB59F78;
    private const uint Grey = 0x9A8F7C;
    private const uint Green = 0x8FCB6A;
    private const uint PaleRed = 0xF0907A;
    private const uint LampLight = 0xFFF4DA;
    private const uint GlowLight = 0xFFD98A;

    // the layout, in design pixels
    private static readonly (int X, int Y, int Width, int Height) PanelBox = (64, 214, 1152, 376);
    private const int TabsY = 168, TabHeight = 46, TabGap = 8;
    private const int RowsTop = 230, RowsBottom = 576, RowLeft = 76, RowWidth = 1128, LabelX = 100, ValueX = 420, ValueRight = 1188;
    /// <summary>Where the line under the painting's logo starts (design y); the tabs follow below it.</summary>
    private const int SubtitleY = 136;
    // a tall row's status line starts HintTop below the row's top, under its 40-high field, and ends inside the row's band (TallRow - 4)
    private const int TallRow = 80, SettingsRow = 52, HintTop = 46;
    private static readonly (int X, int Y, int Width, int Height) NoticeBox = (64, 600, 676, 56);
    private static readonly (int X, int Y, int Width, int Height) ReportLink = (66, 658, 420, 24);
    private static readonly (int X, int Y, int Width, int Height) QuitBox = (756, 606, 204, 52);
    private static readonly (int X, int Y, int Width, int Height) PlayBox = (984, 598, 232, 66);

    // new: struct, after Darklands Restoration's launcher drawing code (the user's own code, GPL-3): rewrite/PROVENANCE.md
    /// <summary>A scale and an offset: design pixels to the surface's.</summary>
    private readonly record struct View(double Scale, int OffsetX, int OffsetY)
    {
        public int Len(double length) => (int)Math.Round(length * Scale);

        public Rect Rect(double x, double y, double width, double height) => new(OffsetX + Len(x), OffsetY + Len(y), Len(width), Len(height));
    }

    private readonly Dictionary<(TrueTypeFont, int), TextFace> _faces = [];
    private Canvas? _backdrop;
    private IReadOnlyList<string> _noticeLines = [];

    /// <summary>The lines the notice shows (what an action said, or why the launcher is shown); none when it shows nothing.</summary>
    internal IReadOnlyList<string> NoticeLines => _noticeLines;

    /// <summary>Draws the whole screen into <paramref name="canvas"/> and notes where its controls are.</summary>
    public void Render(Canvas canvas)
    {
        var scale = Math.Min((double)canvas.Width / DesignWidth, (double)canvas.Height / DesignHeight);
        var v = new View(scale, (int)((canvas.Width - (DesignWidth * scale)) / 2), (int)((canvas.Height - (DesignHeight * scale)) / 2));
        // what never changes (the painting, the panel, the title) is drawn once for each size
        if (_backdrop is null || _backdrop.Width != canvas.Width || _backdrop.Height != canvas.Height)
        {
            _backdrop = new Canvas(canvas.Width, canvas.Height);
            DrawBackdrop(_backdrop, v);
        }
        _backdrop.Pixels.CopyTo(canvas.Pixels, 0);
        _hotspots = [];
        DrawTabs(canvas, v);
        DrawRows(canvas, v);
        DrawNotice(canvas, v);
        DrawButtons(canvas, v);
    }

    private void DrawBackdrop(Canvas canvas, View v)
    {
        DrawPainting(canvas, v);
        DrawPanel(canvas, v, v.Rect(PanelBox.X, PanelBox.Y, PanelBox.Width, PanelBox.Height));
        var subtitle = Face(Assets.Italic, 22, v);
        var version = $"Enhanced – setup   v{_context.Version}";
        if (HasPainting)
        {
            // the painting carries the game's logo: only the line under it, centred, on a dark band so it reads on the paint
            var width = subtitle.Measure(version);
            var line = new Rect(v.OffsetX + v.Len(DesignWidth / 2) - (width / 2) - v.Len(18), v.OffsetY + v.Len(SubtitleY) - v.Len(2), width + v.Len(36), subtitle.LineHeight + v.Len(4));
            Shade(canvas, line, Black, 150);
            subtitle.Draw(canvas, version, line.X + v.Len(18), v.OffsetY + v.Len(SubtitleY), Cream, Math.Max(1, v.Len(1)), Black);
            return;
        }
        var title = Face(Assets.Display, 54, v);
        title.Draw(canvas, "WIZARDS & WARRIORS", v.OffsetX + v.Len(64), v.OffsetY + v.Len(14), Gold, Math.Max(1, v.Len(2)), Black);
        subtitle.Draw(canvas, version, v.OffsetX + v.Len(68), v.OffsetY + v.Len(86), Label, Math.Max(1, v.Len(1)), Black);
        Fleuron(canvas, v, v.OffsetX + v.Len(DesignWidth / 2), v.OffsetY + v.Len(118), v.Len(576), GoldDim);
    }

    private TextFace Face(TrueTypeFont font, double designSize, View v) => FaceAt(font, Math.Max(6, Math.Round(designSize * v.Scale)));

    // a font at a size in pixels per em (kept for each size); the text font stands in for a character another lacks
    private TextFace FaceAt(TrueTypeFont font, double pixels)
    {
        var key = (font, (int)Math.Round(pixels * 10));
        if (!_faces.TryGetValue(key, out var face))
        {
            face = _faces[key] = new TextFace(font, (float)pixels, font == Assets.Text ? null : FaceAt(Assets.Text, pixels));
        }
        return face;
    }

    // a hotspot is a part of the drawing a click or the pointer can hit
    private Rect Hot(View v, double x, double y, double width, double height, Kind kind, int index, Part part)
    {
        var area = v.Rect(x, y, width, height);
        _hotspots.Add((area, kind, index, part));
        return area;
    }

    private bool IsHover(Kind kind, int index, Part part) => _hover == (kind, index, part);

    private bool IsPressed(Kind kind, int index, Part part) => _pressed is { } p && p == (kind, index, part);

    private void DrawTabs(Canvas canvas, View v)
    {
        var width = (PanelBox.Width - ((LauncherModel.Pages.Count - 1) * TabGap)) / LauncherModel.Pages.Count;
        var face = Face(Assets.Display, 21, v);
        for (var i = 0; i < LauncherModel.Pages.Count; i++)
        {
            var x = PanelBox.X + (i * (width + TabGap));
            var area = Hot(v, x, TabsY, width, TabHeight, Kind.Tab, i, Part.Body);
            var open = i == _page;
            DrawSmallPlate(canvas, v, area, open || IsHover(Kind.Tab, i, Part.Body), IsPressed(Kind.Tab, i, Part.Body));
            var name = LauncherModel.Pages[i];
            var icon = v.Rect(x + 20, TabsY + ((TabHeight - 22) / 2), 22, 22);
            Icon(canvas, "icon-" + name.ToLowerInvariant(), icon, open ? Gold : Label);
            var room = area.Width - v.Len(70);
            face.Draw(canvas, name, area.X + v.Len(56) + ((room - face.Measure(name)) / 2), area.Y + ((area.Height - face.LineHeight) / 2), open ? Gold : Label,
                open ? Math.Max(1, v.Len(1)) : 0, Black);
        }
    }

    private void DrawRows(Canvas canvas, View v)
    {
        var y = RowsTop;
        // a page's launcher-only rows follow an "Advanced" heading, which takes a row's room
        var advancedAt = Page == LauncherModel.FilesPage ? -1 : LauncherModel.RowsOf(Page).ToList().FindIndex(r => r.Place == RowPlace.Advanced);
        var slots = RowCount + (advancedAt >= 0 ? 1 : 0);
        var normal = Page == LauncherModel.FilesPage ? SettingsRow : Math.Min(SettingsRow, (RowsBottom - RowsTop) / Math.Max(1, slots));
        for (var i = 0; i < RowCount; i++)
        {
            if (i == advancedAt)
            {
                DrawHeading(canvas, v, AdvancedHeading, y, normal - 4);
                y += normal;
            }
            var height = Page == LauncherModel.FilesPage && i < 3 ? TallRow : normal;
            var focused = _focus == (Kind.Row, i);
            var band = Hot(v, RowLeft, y, RowWidth, height - 4, Kind.Row, i, Part.Body);
            // over the painting the bands let it show faintly through (the text stays on a mostly dark ground)
            Shade(canvas, band, focused ? FocusFill : IsHover(Kind.Row, i, Part.Body) ? HoverFill : RowFill, HasPainting ? (focused ? 215 : 150) : 255);
            if (focused)
            {
                canvas.Frame(band, Math.Max(1, v.Len(1.5)), Gold);
            }
            if (SettingRowAt(i) is { } row)
            {
                DrawSettingRow(canvas, v, row, i, y, height - 4);
            }
            else
            {
                DrawFileRow(canvas, v, i, y, height - 4);
            }
            y += height;
        }
    }

    /// <summary>The heading over a page's launcher-only rows.</summary>
    internal const string AdvancedHeading = "Advanced";

    // a heading in the rows' column: the word in gold, a thin gold line after it
    private void DrawHeading(Canvas canvas, View v, string text, int y, int height)
    {
        var face = Face(Assets.Display, 20, v);
        var centre = y + (height / 2.0);
        WriteAt(canvas, v, face, text, LabelX, centre, Gold);
        var after = LabelX + (face.Measure(text) / v.Scale) + 16;
        canvas.Fill(v.Rect(after, centre, ValueRight - after, Math.Max(1, 1.5)), GoldDim);
    }

    // text with its line centred on a design y
    private static void WriteAt(Canvas canvas, View v, TextFace face, string text, double x, double centreY, uint colour) =>
        face.Draw(canvas, text, v.OffsetX + v.Len(x), v.OffsetY + v.Len(centreY) - (face.LineHeight / 2), colour);

    private void DrawSettingRow(Canvas canvas, View v, SettingRow row, int index, int y, int height)
    {
        var label = Face(Assets.Strong, 25, v);
        var value = Face(Assets.Strong, 25, v);
        var centre = y + (height / 2.0);
        WriteAt(canvas, v, label, row.Label, LabelX, centre, Cream);
        if (row.Restart)
        {
            WriteAt(canvas, v, label, "*", LabelX + (label.Measure(row.Label) / v.Scale) + 6, centre, Grey);
        }
        var by = _model.FixedBy(row.Label);
        var shown = row.Value(_model.Settings);
        if (by is not null)
        {
            WriteAt(canvas, v, value, $"{shown}  (set by {by})", ValueX, centre, Grey);
            return;
        }
        ValueWithArrows(canvas, v, index, y, height, shown, Gold);
    }

    // the value between a ‹ at the start of the value area and a › at its end
    private void ValueWithArrows(Canvas canvas, View v, int index, int y, int height, string shown, uint colour)
    {
        // the plates fit the row: a page with many rows gives each less than the plates' 40
        var plate = Math.Min(40, height - 4);
        var top = y + ((height - plate) / 2.0);
        var previous = Hot(v, ValueX, top, 48, plate, Kind.Row, index, Part.Previous);
        var next = Hot(v, ValueRight - 48, top, 48, plate, Kind.Row, index, Part.Next);
        Plate(canvas, v, previous, "‹", Part.Previous, index);
        Plate(canvas, v, next, "›", Part.Next, index);
        var face = Face(Assets.Strong, 25, v);
        var inner = next.X - previous.Right;
        face.Draw(canvas, shown, previous.Right + ((inner - face.Measure(shown)) / 2), v.OffsetY + v.Len(y + (height / 2.0)) - (face.LineHeight / 2), colour);
    }

    // a small plate with a word or a sign on it, lit under the pointer
    private void Plate(Canvas canvas, View v, Rect area, string text, Part part, int index)
    {
        DrawSmallPlate(canvas, v, area, IsHover(Kind.Row, index, part), IsPressed(Kind.Row, index, part));
        var face = Face(Assets.Strong, 24, v);
        var shown = Fit(face, text, area.Width - v.Len(8), fromEnd: false);
        var sink = IsPressed(Kind.Row, index, part) ? Math.Max(1, v.Len(1)) : 0;
        face.Draw(canvas, shown, area.X + ((area.Width - face.Measure(shown)) / 2) + sink, area.Y + ((area.Height - face.LineHeight) / 2) + sink, Cream);
    }

    private void DrawFileRow(Canvas canvas, View v, int index, int y, int height)
    {
        switch (index)
        {
            case 0:
                DrawFolder(canvas, v, SettingNames.GameFolder, 0, y, height, _model.GameFolder ?? "(not set)", GameFolderStatus(), _model.CanPlay ? Green : PaleRed);
                break;
            case 1:
                var saves = _model.SaveFolder is null ? _model.SaveFolderShown + "  (default)" : _model.SaveFolder;
                DrawFolder(canvas, v, SettingNames.SaveFolder, 1, y, height, saves, "Your saves go here.", Grey);
                break;
            case 2:
                DrawSavesKept(canvas, v, y, height);
                break;
            default:
                var centre = y + (height / 2.0);
                WriteAt(canvas, v, Face(Assets.Strong, 25, v), SettingNames.SettingsFile, LabelX, centre, Cream);
                var face = Face(Assets.Text, 22, v);
                face.Draw(canvas, Fit(face, _context.SettingsFile, v.Len(ValueRight - ValueX), fromEnd: true), v.OffsetX + v.Len(ValueX), v.OffsetY + v.Len(centre) - (face.LineHeight / 2), Grey);
                break;
        }
    }

    /// <summary>The line under the saves place when the game folder is chosen but cannot hold the saves.</summary>
    internal const string GameFolderNotWritableHint = "Game folder is read-only: saves stay by the program.";

    /// <summary>The line under the saves place: the original's saves are shared with it.</summary>
    internal const string SharedWithOriginalHint = "In the original's save folder: both games use it.";

    /// <summary>The line under the saves place when they stay beside the program.</summary>
    internal const string BesideProgramHint = "Saves go to the saves folder next to this program.";

    // the saves place: beside the program, or the original's own saves folder (arrows, Enter or a click steps it)
    private void DrawSavesKept(Canvas canvas, View v, int y, int height)
    {
        var label = Face(Assets.Strong, 25, v);
        var hintFace = Face(Assets.Italic, 21, v);
        WriteAt(canvas, v, label, SettingNames.SavesKept, LabelX, y + 24, Cream);
        var fixedBy = _model.FixedBy(SettingNames.SavesKept);
        var value = _model.SavesInGameFolder ? "in the game folder" : "beside the program";
        string hint;
        if (fixedBy is not null)
        {
            WriteAt(canvas, v, label, $"{value}  (set by {fixedBy})", ValueX, y + 24, Grey);
            hint = $"Set by {fixedBy}: change it there.";
        }
        else
        {
            ValueWithArrows(canvas, v, 2, y, 48, value, Gold);
            hint = !_model.SavesInGameFolder ? BesideProgramHint : _model.InGameSavesUnavailable ? GameFolderNotWritableHint : SharedWithOriginalHint;
        }
        hintFace.Draw(canvas, Fit(hintFace, hint, v.Len(ValueRight - ValueX), fromEnd: false), v.OffsetX + v.Len(ValueX), v.OffsetY + v.Len(y + HintTop), Grey);
    }

    /// <summary>The game folder row's line when no game was found anywhere.</summary>
    internal const string NoGameFoundHint = "Not found: Browse, type or drop the folder here.";

    /// <summary>The game folder row's line when the folder named holds no game.</summary>
    internal const string NoGameInFolderHint = "No game here (needs deep6.exe and the data files).";

    /// <summary>The game folder row's line when the folder holds the game but its deep6.exe is refused (the notice says why).</summary>
    internal const string ExeRefusedHint = "This deep6.exe is not supported (see the note below).";

    /// <summary>The game folder row's line when GOG lists the game at a folder that is gone.</summary>
    internal const string GogFolderGoneHint = "GOG's folder is gone: Browse to where the game is now.";

    internal string GameFolderStatus() =>
        _model.CanPlay
            ? WithMod(_model.GameFolderSource is { } source ? $"Found: {source}." : _model.GameFolderChecked == _model.GameFolder ? "A game folder." : $"Uses {_model.GameFolderChecked}.")
            : _model.ExeRefusal is not null ? ExeRefusedHint
            : _model.GameFolder is null ? (GogGone() is null ? NoGameFoundHint : GogFolderGoneHint) : NoGameInFolderHint;

    // a playable folder's line, naming the mod it holds: "Found: GOG, with Ludmeister mod v1.1."
    private string WithMod(string status) => _model.ModName is { } mod ? $"{status[..^1]}, with {mod}." : status;

    // where GOG lists the game when nothing is there any more, or null
    private string? GogGone() => _context.GogListedGone?.Invoke();

    /// <summary>The notice when GOG's registration lists the game at a folder that no longer holds it.</summary>
    internal static string GogGoneLine(string folder) => $"GOG lists the game at {folder}, which is no longer there: Browse to where it is now.";

    // a folder row: its label, the value in a field (typed in while edited), the status line under it, ‹ › through the folders found, and Browse
    private void DrawFolder(Canvas canvas, View v, string label, int index, int y, int height, string value, string status, uint statusColour)
    {
        WriteAt(canvas, v, Face(Assets.Strong, 25, v), label, LabelX, y + 24, Cream);
        var fixedBy = _model.FixedBy(label);
        var editing = _editing && _focus.Index == index;
        var fieldWidth = fixedBy is null ? (index == 0 && _model.Found.Count > 1 ? 520 : 616) : ValueRight - ValueX;
        var field = v.Rect(ValueX, y + 4, fieldWidth, 40);
        canvas.Fill(field, FieldFill);
        canvas.Frame(field, Math.Max(1, v.Len(editing ? 2 : 1)), editing ? Gold : GoldDim);
        var text = Face(Assets.Text, 24, v);
        var inside = field.Width - v.Len(20);
        var shown = editing ? Fit(text, _editText + "_", inside, fromEnd: true) : Fit(text, value, inside, fromEnd: true);
        text.Draw(canvas, shown, field.X + v.Len(10), field.Y + ((field.Height - text.LineHeight) / 2), editing ? Gold : fixedBy is null ? Cream : Grey);
        if (fixedBy is null)
        {
            if (index == 0 && _model.Found.Count > 1)
            {
                Plate(canvas, v, Hot(v, 950, y + 4, 44, 40, Kind.Row, index, Part.Previous), "‹", Part.Previous, index);
                Plate(canvas, v, Hot(v, 998, y + 4, 44, 40, Kind.Row, index, Part.Next), "›", Part.Next, index);
            }
            Plate(canvas, v, Hot(v, ValueRight - 128, y + 4, 128, 40, Kind.Row, index, Part.Browse), "Browse…", Part.Browse, index);
        }
        var statusFace = Face(Assets.Italic, 21, v);
        var line = fixedBy is null ? status : $"Set by {fixedBy}: change it there.";
        statusFace.Draw(canvas, Fit(statusFace, line, v.Len(ValueRight - ValueX), fromEnd: false), v.OffsetX + v.Len(ValueX + 4), v.OffsetY + v.Len(y + HintTop),
            fixedBy is null ? statusColour : Grey);
    }

    // why the launcher showed, until an action says something else
    private string? ReasonLine() => _context.Reason switch
    {
        _ when _model.ExeRefusal is { } refusal => refusal,
        _ when !_model.CanPlay && GogGone() is { } gone => GogGoneLine(gone),
        LauncherReason.FirstRun when _model.CanPlay => "Welcome. Check the folders, then press Play. Hold Shift at the start, or run with --setup, to come back here.",
        LauncherReason.FirstRun or LauncherReason.GameNotFound when !_model.CanPlay => "Wizards & Warriors was not found. Browse to your Wizards & Warriors folder (the one with deep6.exe).",
        _ => null,
    };

    /// <summary>The explanation of the settings row under the pointer, else of the row in focus; null on a folder row or off the rows.</summary>
    internal string? RowHelp()
    {
        var at = _hover.Kind == Kind.Row ? _hover.Index : _focus.Kind == Kind.Row ? _focus.Index : -1;
        return at >= 0 && at < RowCount && SettingRowAt(at) is { Help.Length: > 0 } row ? row.Help : null;
    }

    // the notice (a message, the explanation of the row under the pointer or in focus, or the reason line) on a dark bar over the buttons' side, on two lines
    // at most; what does not fit ends in "…"
    private void DrawNotice(Canvas canvas, View v)
    {
        _noticeLines = [];
        var help = _message is null ? RowHelp() : null;
        var text = _message ?? help ?? ReasonLine();
        if (text is null)
        {
            return;
        }
        var colour = help is not null || (_message is not null && !_messageIsProblem) ? Cream : _model.CanPlay && _message is null ? Label : PaleRed;
        var face = Face(Assets.Italic, 21, v);
        var bar = v.Rect(NoticeBox.X, NoticeBox.Y, NoticeBox.Width, NoticeBox.Height);
        var pad = v.Len(14);
        var lines = WrapAll(face, text, bar.Width - (2 * pad));
        if (lines.Count > 2)
        {
            lines = [lines[0], Fit(face, string.Join(" ", lines.Skip(1)), bar.Width - (2 * pad), fromEnd: false)];
        }
        Shade(canvas, bar, 0x0E0C0A, 225);
        canvas.Frame(bar, Math.Max(1, v.Len(1)), GoldDim);
        var top = bar.Y + ((bar.Height - (lines.Count * face.LineHeight)) / 2);
        for (var i = 0; i < lines.Count; i++)
        {
            face.Draw(canvas, lines[i], bar.X + pad, top + (i * face.LineHeight), colour);
        }
        _noticeLines = lines;
    }

    private void DrawButtons(Canvas canvas, View v)
    {
        var hint = Face(Assets.Italic, 19, v);
        hint.Draw(canvas, "Tab: page   Up/Down: row   Left/Right: change   Esc: quit   * after restart", v.OffsetX + v.Len(66), v.OffsetY + v.Len(682), Label, Math.Max(1, v.Len(1)), Black);
        DrawReportLink(canvas, v);
        Button(canvas, v, Hot(v, QuitBox.X, QuitBox.Y, QuitBox.Width, QuitBox.Height, Kind.Quit, 0, Part.Body), "Save and quit", Kind.Quit, enabled: true);
        Button(canvas, v, Hot(v, PlayBox.X, PlayBox.Y, PlayBox.Width, PlayBox.Height, Kind.Play, 0, Part.Body), "Play", Kind.Play, enabled: _model.CanPlay);
    }

    // "Something broken? make a problem report": under the notice, where the host offers a report
    private void DrawReportLink(Canvas canvas, View v)
    {
        if (_context.ReportProblem is null)
        {
            return;
        }
        var face = Face(Assets.Italic, 19, v);
        var lead = "Something broken? ";
        var link = "make a problem report";
        var area = Hot(v, ReportLink.X, ReportLink.Y, ReportLink.Width, ReportLink.Height, Kind.Report, 0, Part.Body);
        var lit = IsHover(Kind.Report, 0, Part.Body) || _focus.Kind == Kind.Report;
        face.Draw(canvas, lead, area.X, area.Y, Label, Math.Max(1, v.Len(1)), Black);
        var x = area.X + face.Measure(lead);
        face.Draw(canvas, link, x, area.Y, lit ? Cream : Gold, Math.Max(1, v.Len(1)), Black);
        Shade(canvas, new Rect(x, area.Y + face.LineHeight - Math.Max(1, v.Len(2)), face.Measure(link), Math.Max(1, v.Len(1))), lit ? Cream : Gold, 255);
    }

    private void Button(Canvas canvas, View v, Rect area, string text, Kind kind, bool enabled)
    {
        var pressed = _pressed is { } p && p.Kind == kind;
        var hovered = _hover.Kind == kind;
        var red = kind == Kind.Play;
        DrawBigPlate(canvas, v, area, red);
        if (enabled && (hovered || _focus.Kind == kind))
        {
            Glow(canvas, v, area, hovered ? 1 : 0.5);
        }
        if (pressed)
        {
            Shade(canvas, area.Inset(Math.Max(1, v.Len(2))), Black, 60);
        }
        var face = Face(red ? Assets.Display : Assets.Strong, red ? 28 : 22, v);
        var sink = pressed ? Math.Max(1, v.Len(1)) : 0;
        var x = area.X + ((area.Width - face.Measure(text)) / 2) + sink;
        var y = area.Y + ((area.Height - face.LineHeight) / 2) + sink;
        face.Draw(canvas, text, x, y, !enabled ? Grey : red ? Cream : Cream, red ? Math.Max(1, v.Len(1.5)) : 0, Black);
        if (red)
        {
            var d = v.Len(5);
            Diamond(canvas, x - v.Len(22), area.Y + (area.Height / 2), d, enabled ? Gold : GoldDim);
            Diamond(canvas, x + face.Measure(text) + v.Len(22), area.Y + (area.Height / 2), d, enabled ? Gold : GoldDim);
        }
    }
}
