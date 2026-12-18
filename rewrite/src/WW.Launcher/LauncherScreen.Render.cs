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
    // the scroll mark at the rows' right (their bands give it ScrollRoom, clear of the › plates that end at ValueRight, 1188)
    private const int ScrollRoom = 14, ScrollMarkX = RowLeft + RowWidth - 9, ScrollMarkWidth = 6;
    // the rows' labels and values, in design pixels per em
    private const int LabelSize = 25;
    // the notice, Save and quit and Play as the design has them (a button grows to the left for a longer word, the notice gives it the room)
    private static readonly (int X, int Y, int Width, int Height) NoticeBox = (64, 600, 676, 56);
    private static readonly (int X, int Y, int Width, int Height) QuitBox = (756, 606, 204, 52);
    private static readonly (int X, int Y, int Width, int Height) PlayBox = (984, 598, 232, 66);
    // the room a button's word keeps each side, the most a button grows, the gaps between the notice and the buttons; the foot line (the problem report's
    // link at its left, the keys' help at its right) under them, clear of the window's edge
    private const int ButtonMargin = 20, QuitGrows = 140, PlayGrows = 100, NoticeGap = 16, ButtonGap = 24, FootY = 670, FootLeft = 66;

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
        var version = T.Of("launcher.subtitle", _context.Version);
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
        title.Draw(canvas, T["launcher.title"], v.OffsetX + v.Len(64), v.OffsetY + v.Len(14), Gold, Math.Max(1, v.Len(2)), Black);
        subtitle.Draw(canvas, version, v.OffsetX + v.Len(68), v.OffsetY + v.Len(86), Label, Math.Max(1, v.Len(1)), Black);
        Fleuron(canvas, v, v.OffsetX + v.Len(DesignWidth / 2), v.OffsetY + v.Len(118), v.Len(576), GoldDim);
    }

    private TextFace Face(TrueTypeFont font, double designSize, View v) => FaceAt(font, Math.Max(6, Math.Round(designSize * v.Scale)));

    // a word of the launcher's in a language pack's words wider than its room (pixels): the face narrowed across to the room; English as it is
    private TextFace Fitted(TextFace face, string text, int room) => _model.Settings.Packs.Language.Length > 0 ? face.FittedTo(text, room) : face;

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
            var page = LauncherModel.Pages[i];
            var icon = v.Rect(x + 20, TabsY + ((TabHeight - 22) / 2), 22, 22);
            Icon(canvas, "icon-" + page.ToLowerInvariant(), icon, open ? Gold : Label);
            var name = PageName(page, T);
            var room = area.Width - v.Len(70);
            var fitted = Fitted(face, name, room);
            fitted.Draw(canvas, name, area.X + v.Len(56) + ((room - fitted.Measure(name)) / 2), area.Y + ((area.Height - face.LineHeight) / 2), open ? Gold : Label,
                open ? Math.Max(1, v.Len(1)) : 0, Black);
        }
    }

    // the row slots shown, from the scroll's first: each its row (or AdvancedSlot, the heading), its top and its height (design pixels)
    private IEnumerable<(int Row, int Y, int Height)> ShownSlots()
    {
        var (slots, height, shown) = SlotLayout();
        var y = RowsTop;
        foreach (var row in slots.Skip(_scroll).Take(shown))
        {
            var h = Page == LauncherModel.FilesPage && row is >= 0 and < 3 ? TallRow : height;
            yield return (row, y, h);
            y += h;
        }
    }

    private void DrawRows(Canvas canvas, View v)
    {
        KeepFocusInView();
        if (Page == LauncherModel.ModsPage && RowCount == 0)
        {
            DrawHeading(canvas, v, T["launcher.heading.noMods"], RowsTop, SettingsRow - 4);
        }
        foreach (var (i, y, height) in ShownSlots())
        {
            if (i == AdvancedSlot)
            {
                // a page's launcher-only rows follow an "Advanced" heading, which takes a row's room
                DrawHeading(canvas, v, T["launcher.heading.advanced"], y, height - 4);
                continue;
            }
            var focused = _focus == (Kind.Row, i);
            // a page that scrolls gives the scroll mark room at the bands' right
            var band = Hot(v, RowLeft, y, RowWidth - (Scrolls ? ScrollRoom : 0), height - 4, Kind.Row, i, Part.Body);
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
        }
        DrawScrollMark(canvas, v);
    }

    /// <summary>The rows the page shows now (all of them unless it scrolls), from the top.</summary>
    internal IReadOnlyList<int> ShownRows => [.. ShownSlots().Select(s => s.Row).Where(r => r != AdvancedSlot)];

    /// <summary>Whether the page shown has more rows than its room shows (it scrolls).</summary>
    internal bool Scrolls => SlotLayout() is var (slots, _, shown) && shown < slots.Count;

    // where the rows go on: a thin gold bar beside them, its lit part the rows shown (none when every row shows)
    private void DrawScrollMark(Canvas canvas, View v)
    {
        var (slots, height, shown) = SlotLayout();
        if (!Scrolls)
        {
            return;
        }
        var track = (Top: RowsTop, Height: (shown * height) - 4);
        Shade(canvas, v.Rect(ScrollMarkX, track.Top, ScrollMarkWidth, track.Height), GoldDim, 150);
        var thumb = Math.Max(12.0, track.Height * shown / (double)slots.Count);
        var at = track.Top + ((track.Height - thumb) * _scroll / Math.Max(1, slots.Count - shown));
        canvas.Fill(v.Rect(ScrollMarkX, at, ScrollMarkWidth, thumb), Gold);
    }

    /// <summary>The heading over a page's launcher-only rows, in English.</summary>
    internal static string AdvancedHeading => MenuTexts.English["launcher.heading.advanced"];

    /// <summary>The Mods page's line when no mod is installed, in English.</summary>
    internal static string NoModsHeading => MenuTexts.English["launcher.heading.noMods"];

    /// <summary>A page's name on its tab: the settings menu's for the pages it shares, the launcher's own for the Files and Mods pages.</summary>
    internal static string PageName(string page, MenuTexts texts) =>
        texts[page is LauncherModel.FilesPage or LauncherModel.ModsPage ? $"launcher.page.{page.ToLowerInvariant()}" : $"settings.page.{page.ToLowerInvariant()}"];

    // a heading in the rows' column: the word in gold, a thin gold line after it
    private void DrawHeading(Canvas canvas, View v, string text, int y, int height)
    {
        var face = Fitted(Face(Assets.Display, 20, v), text, v.Len(ValueRight - LabelX - 40));
        var centre = y + (height / 2.0);
        WriteAt(canvas, v, face, text, LabelX, centre, Gold);
        var after = LabelX + (face.Measure(text) / v.Scale) + 16;
        canvas.Fill(v.Rect(after, centre, ValueRight - after, Math.Max(1, 1.5)), GoldDim);
    }

    // a row's label in the labels' column, fitted to it (a language pack's words)
    private void LabelAt(Canvas canvas, View v, string text, double centreY) =>
        WriteAt(canvas, v, Fitted(Face(Assets.Strong, LabelSize, v), text, v.Len(ValueX - LabelX - 8)), text, LabelX, centreY, Cream);

    // text with its line centred on a design y
    private static void WriteAt(Canvas canvas, View v, TextFace face, string text, double x, double centreY, uint colour) =>
        face.Draw(canvas, text, v.OffsetX + v.Len(x), v.OffsetY + v.Len(centreY) - (face.LineHeight / 2), colour);

    private void DrawSettingRow(Canvas canvas, View v, SettingRow row, int index, int y, int height)
    {
        var name = row.NameIn(T);
        var label = Fitted(Face(Assets.Strong, LabelSize, v), name, v.Len(ValueX - LabelX - (row.Restart ? 24 : 8)));
        var value = Face(Assets.Strong, LabelSize, v);
        var centre = y + (height / 2.0);
        var greyed = _model.Greyed(row);
        WriteAt(canvas, v, label, name, LabelX, centre, greyed ? Grey : Cream);
        if (row.Restart)
        {
            WriteAt(canvas, v, label, "*", LabelX + (label.Measure(name) / v.Scale) + 6, centre, Grey);
        }
        var by = _model.FixedBy(row.Label);
        var shown = row.Shows(_model.Settings, T);
        if (by is not null)
        {
            var setBy = T.Of("launcher.value.setBy", shown, by);
            WriteAt(canvas, v, Fitted(value, setBy, v.Len(ValueRight - ValueX)), setBy, ValueX, centre, Grey);
            return;
        }
        if (greyed)
        {
            WriteAt(canvas, v, Fitted(value, shown, v.Len(ValueRight - ValueX)), shown, ValueX, centre, Grey);   // nothing to step: no arrows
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
        var inner = next.X - previous.Right;
        var face = Fitted(Face(Assets.Strong, LabelSize, v), shown, inner - v.Len(8));
        face.Draw(canvas, shown, previous.Right + ((inner - face.Measure(shown)) / 2), v.OffsetY + v.Len(y + (height / 2.0)) - (face.LineHeight / 2), colour);
    }

    // a small plate with a word or a sign on it, lit under the pointer
    private void Plate(Canvas canvas, View v, Rect area, string text, Part part, int index)
    {
        DrawSmallPlate(canvas, v, area, IsHover(Kind.Row, index, part), IsPressed(Kind.Row, index, part));
        var face = Fitted(Face(Assets.Strong, 24, v), text, area.Width - v.Len(8));
        var shown = Fit(face, text, area.Width - v.Len(8), fromEnd: false);
        var sink = IsPressed(Kind.Row, index, part) ? Math.Max(1, v.Len(1)) : 0;
        face.Draw(canvas, shown, area.X + ((area.Width - face.Measure(shown)) / 2) + sink, area.Y + ((area.Height - face.LineHeight) / 2) + sink, Cream);
    }

    private void DrawFileRow(Canvas canvas, View v, int index, int y, int height)
    {
        switch (index)
        {
            case 0:
                DrawFolder(canvas, v, SettingNames.GameFolder, 0, y, height, _model.GameFolder ?? T["launcher.value.notSet"], GameFolderStatus(), _model.CanPlay ? Green : PaleRed);
                break;
            case 1:
                var saves = _model.SaveFolder is null ? T.Of("launcher.value.default", _model.SaveFolderShown) : _model.SaveFolder;
                DrawFolder(canvas, v, SettingNames.SaveFolder, 1, y, height, saves, T["launcher.hint.saves"], Grey);
                break;
            case 2:
                DrawSavesKept(canvas, v, y, height);
                break;
            default:
                var centre = y + (height / 2.0);
                LabelAt(canvas, v, T[SettingNames.TextKey(SettingNames.SettingsFile)], centre);
                var face = Face(Assets.Text, 22, v);
                face.Draw(canvas, Fit(face, _context.SettingsFile, v.Len(ValueRight - ValueX), fromEnd: true), v.OffsetX + v.Len(ValueX), v.OffsetY + v.Len(centre) - (face.LineHeight / 2), Grey);
                break;
        }
    }


    // the saves place: beside the program, or the original's own saves folder (arrows, Enter or a click steps it)
    private void DrawSavesKept(Canvas canvas, View v, int y, int height)
    {
        var label = Face(Assets.Strong, LabelSize, v);
        var hintFace = Face(Assets.Italic, 21, v);
        LabelAt(canvas, v, T[SettingNames.TextKey(SettingNames.SavesKept)], y + 24);
        var fixedBy = _model.FixedBy(SettingNames.SavesKept);
        var value = T[_model.SavesInGameFolder ? "launcher.value.savesInGame" : "launcher.value.savesBeside"];
        string hint;
        if (fixedBy is not null)
        {
            var setBy = T.Of("launcher.value.setBy", value, fixedBy);
            WriteAt(canvas, v, Fitted(label, setBy, v.Len(ValueRight - ValueX)), setBy, ValueX, y + 24, Grey);
            hint = T.Of("launcher.hint.setBy", fixedBy);
        }
        else
        {
            ValueWithArrows(canvas, v, 2, y, 48, value, Gold);
            hint = T[!_model.SavesInGameFolder ? "launcher.hint.besideProgram" : _model.InGameSavesUnavailable ? "launcher.hint.gameFolderNotWritable" : "launcher.hint.sharedWithOriginal"];
        }
        hintFace.Draw(canvas, Fit(hintFace, hint, v.Len(ValueRight - ValueX), fromEnd: false), v.OffsetX + v.Len(ValueX), v.OffsetY + v.Len(y + HintTop), Grey);
    }

    /// <summary>The game folder row's line when no game was found anywhere, in English.</summary>
    internal static string NoGameFoundHint => MenuTexts.English["launcher.hint.noGameFound"];

    /// <summary>The game folder row's line when the folder named holds no game, in English.</summary>
    internal static string NoGameInFolderHint => MenuTexts.English["launcher.hint.noGameInFolder"];

    /// <summary>The game folder row's line when the folder holds the game but its deep6.exe is refused (the notice says why), in English.</summary>
    internal static string ExeRefusedHint => MenuTexts.English["launcher.hint.exeRefused"];

    /// <summary>The game folder row's line when GOG lists the game at a folder that is gone, in English.</summary>
    internal static string GogFolderGoneHint => MenuTexts.English["launcher.hint.gogFolderGone"];

    internal string GameFolderStatus() =>
        _model.CanPlay
            ? (_model.GameFolderSource is { } source ? T.Of("launcher.hint.found", T.Shown(source, LauncherTexts.SourceSection))
                : _model.GameFolderChecked == _model.GameFolder ? T["launcher.hint.aGameFolder"] : T.Of("launcher.hint.uses", _model.GameFolderChecked!))
            : T[_model.ExeRefusal is not null ? "launcher.hint.exeRefused"
                : _model.GameFolder is null ? (GogGone() is null ? "launcher.hint.noGameFound" : "launcher.hint.gogFolderGone") : "launcher.hint.noGameInFolder"];


    // where GOG lists the game when nothing is there any more, or null
    private string? GogGone() => _context.GogListedGone?.Invoke();

    /// <summary>The notice when GOG's registration lists the game at a folder that no longer holds it.</summary>
    internal static string GogGoneLine(string folder, MenuTexts texts) => texts.Of("launcher.notice.gogGone", folder);

    // a folder row: its label, the value in a field (typed in while edited), the status line under it, ‹ › through the folders found, and Browse
    private void DrawFolder(Canvas canvas, View v, string label, int index, int y, int height, string value, string status, uint statusColour)
    {
        LabelAt(canvas, v, T[SettingNames.TextKey(label)], y + 24);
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
            Plate(canvas, v, Hot(v, ValueRight - 128, y + 4, 128, 40, Kind.Row, index, Part.Browse), T["launcher.button.browse"], Part.Browse, index);
        }
        var statusFace = Face(Assets.Italic, 21, v);
        var line = fixedBy is null ? status : T.Of("launcher.hint.setBy", fixedBy);
        statusFace.Draw(canvas, Fit(statusFace, line, v.Len(ValueRight - ValueX), fromEnd: false), v.OffsetX + v.Len(ValueX + 4), v.OffsetY + v.Len(y + HintTop),
            fixedBy is null ? statusColour : Grey);
    }

    // why the launcher showed, until an action says something else
    private string? ReasonLine() => _context.Reason switch
    {
        _ when _model.ExeRefusal is { } refusal => refusal(T),
        _ when !_model.CanPlay && GogGone() is { } gone => GogGoneLine(gone, T),
        LauncherReason.FirstRun when _model.CanPlay => T["launcher.reason.welcome"],
        LauncherReason.FirstRun or LauncherReason.GameNotFound when !_model.CanPlay => T["launcher.reason.notFound"],
        _ => null,
    };

    /// <summary>The explanation of the settings row under the pointer, else of the row in focus; null on a folder row or off the rows.</summary>
    internal string? RowHelp()
    {
        var at = _hover.Kind == Kind.Row ? _hover.Index : _focus.Kind == Kind.Row ? _focus.Index : -1;
        return at >= 0 && at < RowCount && SettingRowAt(at) is { Help.Length: > 0 } row ? _model.HelpOf(row, T) : null;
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
        var bar = v.Rect(NoticeBox.X, NoticeBox.Y, Buttons().Notice, NoticeBox.Height);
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

    /// <summary>
    /// The widths of the notice, Save and quit and Play (design pixels): a button as the design has it, or as wide as its word with <see cref="ButtonMargin"/>
    /// each side (up to its growth: a longer word is narrowed with that margin), Play at the right, Save and quit left of it, the notice the rest.
    /// </summary>
    // new: v14e (issue #1: "Сохранить и выйти" filled its button edge to edge)
    private (int Notice, int Quit, int Play) Buttons()
    {
        var quit = Math.Clamp(FaceAt(Assets.Strong, QuitSize).Measure(T["launcher.button.quit"]) + (2 * ButtonMargin), QuitBox.Width, QuitBox.Width + QuitGrows);
        var play = Math.Clamp(FaceAt(Assets.Display, PlaySize).Measure(T["launcher.button.play"]) + PlayDiamonds + (2 * ButtonMargin), PlayBox.Width,
            PlayBox.Width + PlayGrows);
        return (PlayBox.X + PlayBox.Width - play - ButtonGap - quit - NoticeGap - NoticeBox.X, quit, play);
    }

    // the buttons' words in design pixels per em; the room the Play button's diamonds take beside its word (22 beyond it each side, 5 across)
    private const int QuitSize = 22, PlaySize = 28, PlayDiamonds = 64;

    private void DrawButtons(Canvas canvas, View v)
    {
        var (_, quit, play) = Buttons();
        var right = PlayBox.X + PlayBox.Width;
        var reportEnd = DrawReportLink(canvas, v);
        // the keys' help at the foot line's right (narrowed to its room past the report's link, if a language's words need it)
        var hint = Face(Assets.Italic, 19, v);
        var keys = T["launcher.keys"];
        var room = v.Len(right - (reportEnd > 0 ? reportEnd + ButtonGap : FootLeft));
        var fitted = Fitted(hint, keys, room);
        fitted.Draw(canvas, keys, v.OffsetX + v.Len(right) - fitted.Measure(keys), v.OffsetY + v.Len(FootY), Label, Math.Max(1, v.Len(1)), Black);
        Button(canvas, v, Hot(v, right - play - ButtonGap - quit, QuitBox.Y, quit, QuitBox.Height, Kind.Quit, 0, Part.Body), T["launcher.button.quit"], Kind.Quit,
            enabled: true);
        Button(canvas, v, Hot(v, right - play, PlayBox.Y, play, PlayBox.Height, Kind.Play, 0, Part.Body), T["launcher.button.play"], Kind.Play, enabled: _model.CanPlay);
    }

    // "Something broken? make a problem report": at the foot line's left, where the host offers a report; returns where it ends (design x), 0 when none
    private int DrawReportLink(Canvas canvas, View v)
    {
        if (_context.ReportProblem is null)
        {
            return 0;
        }
        var face = Face(Assets.Italic, 19, v);
        var lead = T["launcher.report.lead"];
        var link = T["launcher.report.link"];
        var design = FaceAt(Assets.Italic, 19);
        var width = design.Measure(lead) + design.Measure(link);
        var area = Hot(v, FootLeft, FootY, width, design.LineHeight, Kind.Report, 0, Part.Body);
        var lit = IsHover(Kind.Report, 0, Part.Body) || _focus.Kind == Kind.Report;
        face.Draw(canvas, lead, area.X, area.Y, Label, Math.Max(1, v.Len(1)), Black);
        var x = area.X + face.Measure(lead);
        face.Draw(canvas, link, x, area.Y, lit ? Cream : Gold, Math.Max(1, v.Len(1)), Black);
        Shade(canvas, new Rect(x, area.Y + face.LineHeight - Math.Max(1, v.Len(2)), face.Measure(link), Math.Max(1, v.Len(1))), lit ? Cream : Gold, 255);
        return FootLeft + width;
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
        // the play button's diamonds stand 22 beyond the word each side
        var face = Fitted(Face(red ? Assets.Display : Assets.Strong, red ? PlaySize : QuitSize, v), text, area.Width - v.Len((red ? PlayDiamonds : 0) + (2 * ButtonMargin)));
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
