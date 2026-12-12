using System.Diagnostics;
using System.Globalization;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Screens;
using WW.Runner.Walk;
using Element = WW.Host.Common.Ui.SkinElement;

namespace WW.Host.Common.Ui;

/// <summary>
/// Draws the game's interface through a skin: the world's interface over the 3D view (<see cref="World"/>) and the 2D screens
/// and our own menus (<see cref="Screen"/>). The layout's elements say what is where on the 640 x 480 screen and in which state; the skin says what each looks
/// like; <see cref="UiPlacement"/> says where the 640 x 480 screen is on the canvas. An element without a rule, or whose picture cannot be read, is drawn
/// plainly (a box and its text in the host's letters), so a missing file never hides a button. The last placement is kept for the pointer's mapping back to
/// the 640 x 480 screen (<see cref="ToScreen"/>). It also draws the screens' values (texts and pictures the elements do not carry) where the skin places them, the
/// pointer by what a click does, and a tooltip with an element's name when the pointer rests on it.
/// </summary>
// new: no original counterpart; replaces the original's drawing of its screens (DrawMain_, PCPartyBox_, SetModeButtons_, OptionMenu_, DrawPCStatusHeader_,
// new: SR_Draw_Save_, DrawMsgReq_, TownBuild_ ...) with a drawing from data
internal sealed partial class SkinPainter(SkinPictures pictures)
{
    private readonly SkinWriter _writer = new(pictures);
    private SkinHover? _hover;

    // the pointer's drawings (the tooltip, the target, the item box), writing with the painter's writer (its text mode)
    private SkinHover Hover => _hover ??= new(pictures, _writer);

    /// <summary>The tooltip the last picture drew (its text and box), or null: for the checks.</summary>
    internal (string Text, (int Left, int Top, int Right, int Bottom) Box)? TooltipShown => _hover?.TooltipShown;

    /// <summary>The screen value that names the pointer a screen shows (<c>Item</c> while the sheet holds an item), empty for the plain one.</summary>
    public const string PointerValue = "pointer";

    /// <summary>The screen value of the item the pointer holds: its icon (the original's item pointer, MakeItemPointer_).</summary>
    public const string HeldValue = "pointer.item";

    // a member's blow number and its splatter picture (WorldValues' "damage")
    private const string DamageValue = "damage";

    private const int ScreenWidth = UiPlacement.ScreenWidth, ScreenHeight = UiPlacement.ScreenHeight, BarRows = 56;
    private static readonly (byte R, byte G, byte B) White = (255, 255, 255), PlainFill = (90, 80, 60), PlainPressed = (190, 160, 70),
        PlainEdge = (200, 190, 150), PlainInk = (240, 232, 200);
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private (int Width, int Height, int Pixels, string Screen, UiScaling Scaling, int Wide) _placedFor;
    private int _set, _frame;                                  // the screen frame's picture set and picture (the town and the panorama's frame)
    private bool _world, _covering;                            // the world is drawn (no picture set matches); a request covers a screen (no frame drawn)

    /// <summary>The skin's pictures.</summary>
    public SkinPictures Pictures => pictures;

    /// <summary>How the 640 x 480 screen is scaled (the display settings', live).</summary>
    public UiScaling Scaling { get; set; } = UiScaling.Sharp;

    /// <summary>How the interface's text is drawn (the display settings' <c>text</c>, live): HD, HD original or the original's bitmap glyphs.</summary>
    public TextMode TextMode { get => _writer.Mode; set => _writer.Mode = value; }

    /// <summary>The language pack the texts are drawn in (null: the English as given): only the drawing changes.</summary>
    public Languages.LanguageOverlay? Language { get => _writer.Language; set => _writer.Language = value; }

    /// <summary>When set, every line of text drawn is added to it (the HD text's checks).</summary>
    public List<WrittenLine>? Written { get => _writer.Written; set => _writer.Written = value; }

    /// <summary>An element's name shows when the pointer rests on it (the interface settings', live).</summary>
    public bool Tooltips { get; set; } = true;

    /// <summary>How long the pointer rests on an element before its name shows, in milliseconds.</summary>
    public int TooltipDelayMs { get; set; } = 500;

    /// <summary>The pointer shows what a click does (the gameplay settings' help cursors); off, the plain pointer always.</summary>
    public bool HelpCursors { get; set; } = true;

    /// <summary>The placement of the last picture painted, or null before the first.</summary>
    public UiPlacement? Placement { get; private set; }

    /// <summary>The skin draws the game's pointer (the window then hides the system's).</summary>
    public bool DrawsPointer => pictures.Pointer() is not null;

    /// <summary>
    /// The world's interface over the 3D view: the frame's pictures in their anchored regions, the party's panels, the balls and buttons in their states, the
    /// dialog window's lines, the pointer. <paramref name="pointer"/> is the pointer in canvas pixels, null when it is not over the window.
    /// </summary>
    // orig: DrawMain_, DrawMainLip_ (deep6.c); our renderer's own panel and scroll art, the lip hook returns immediately
    // orig: DrawPCScroll_, UpdateReadyData_ (d6spoke.c); our renderer's own world panel and scroll art
    // orig: LexiRefresh_ (d6spoke.c); our renderer's own world panel and scroll art
    public void World(WalkOverlay overlay, ICanvas canvas, int pixelsPerCanvas, (float X, float Y)? pointer)
    {
        const string Name = "World";
        BeginSeen();
        _world = true;
        overlay = Language?.Talk.Over(overlay) ?? overlay;      // a language pack's typed line in the talk's input
        PlayerWords(overlay.Members);
        _writer.Speakers(overlay.Values);
        var skin = pictures.Skin.Screen(Name);
        var place = Place(canvas, pixelsPerCanvas, Name, skin);
        if (place.Border >= 1)
        {
            // integer scaling leaves rows above and below the panels: a border in the screen's background, the 3D view between
            var (border, background) = ((int)MathF.Ceiling(place.Border), Colours.Of(skin.Background));
            canvas.Fill(0, 0, canvas.Width - 1, border - 1, background);
            canvas.Fill(0, canvas.Height - border, canvas.Width - 1, canvas.Height - 1, background);
        }
        Backdrop(canvas, place, [.. skin.Backdrop, .. skin.DialogBackdrops.GetValueOrDefault(overlay.DialogWindow.ToString(CultureInfo.InvariantCulture)) ?? []]);   // + the pulled-up window's top
        LeftBox(canvas, place, skin, overlay.Members, overlay.Values);
        var at = pointer is { } p ? place.ToScreen(p.X, p.Y) : (-1, -1);
        var elements = overlay.Interface.Select(e => new Element(e.Command, e.Argument, e.Kind, e.Left, e.Top, e.Right, e.Bottom, e.Text, e.Pressed, e.Selected)
        {
            Variant = e.Variant,
        }).ToList();
        _reportScreen = Name;
        Elements(canvas, place, skin, elements, overlay.Members, at, overlay.Values);
        _reportScreen = "";
        _lastWorld = new Shown(Name, -1, 0, elements, overlay.Members, overlay.Values);      // its left column stays under the save screen
        _under = null;                                                                          // a request opened now opens over the world, not a 2D screen left before
        SteeredMember(canvas, place, skin, overlay.Members);
        Images(canvas, place, skin.Images, overlay.Values, 0, 0, "");
        Values(canvas, place, skin.Labels, skin.Icons, overlay.Values, 0, 0, skin.Fills);
        if ((skin.DialogWindows.GetValueOrDefault(overlay.DialogWindow.ToString(CultureInfo.InvariantCulture)) ?? skin.Dialog) is { } dialog)
        {
            _writer.DialogLines(canvas, place, dialog, overlay.Lines, overlay.LineParts, overlay.Messages);
        }
        Hover.Target(canvas, place, skin, overlay.Values, at);
        Hover.Tooltip(canvas, place, Name, _set, elements, at, overlay.Values, Tooltips, TooltipDelayMs, _barTips);
        Pointer(canvas, place, pointer, overlay.Pointer, overlay.Values);
    }

    /// <summary>
    /// A 2D screen of the game or one of our menus over the whole canvas; <paramref name="members"/> are the party's panels it shows (the world's last),
    /// <paramref name="values"/> the screen's values (a sheet's header and page, the save slots' pictures ...).
    /// </summary>
    public void Screen(in ScreenFrame frame, ICanvas canvas, int pixelsPerCanvas, (float X, float Y)? pointer, IReadOnlyList<MemberPanel> members,
        PanelValues? values = null)
    {
        values ??= PanelValues.Empty;
        BeginSeen();
        _writer.Speakers(values);
        var name = frame.Kind.ToString();
        var skin = pictures.Skin.Screen(name);
        PlayerWords(members);
        var place = Place(canvas, pixelsPerCanvas, name, skin, frame.WideColumns);
        canvas.Clear(Colours.Of(skin.Background));
        var at = pointer is { } p ? place.ToScreen(p.X, p.Y) : (-1, -1);
        var elements = new List<Element>(frame.ElementCount);
        foreach (ref readonly var e in frame.ElementSpan)
        {
            elements.Add(new Element(ScreenCommandNames.Of(frame.Kind, e.Command), e.Argument, e.Kind.ToString(), e.Left, e.Top, e.Right, e.Bottom,
                frame.TextOf(e).ToString(), e.Pressed != 0, false) { Variant = e.Variant });
        }
        if (skin.Party is { } column && !elements.Any(e => e.Command == "Member"))
        {
            // the party's column the original leaves shown under this screen: its panels, without fields
            for (var place2 = 0; place2 < members.Count; place2++)
            {
                var (x, y) = (column.X, column.Y + (column.Step * place2));
                elements.Add(new Element("Member", place2, nameof(ScreenElementKind.Portrait), x, y, x + column.Width, y + column.Height, "", false, false));
                elements.Add(new Element("DragMember", place2, nameof(ScreenElementKind.NameBar), x + column.NameX, y + column.NameY, x + column.NameX + column.NameWidth,
                    y + column.NameY + column.NameHeight, "", false, false));
            }
        }
        var shown = new Shown(name, frame.PictureSet, frame.Picture, elements, members, values, frame.WideColumns);
        // the screen the request opened over stays under it (MsgReqWindow_ saves the area it covers and FreeMsgReqWindow_ puts it back): a 2D screen, or the world's panels
        var beneath = frame.Kind == ScreenKind.Request ? _under ?? _lastWorld : null;
        Bands(canvas, place, beneath ?? shown, Colours.Of(skin.Background));
        if (beneath is not null)
        {
            Paint(canvas, place, beneath, (-1, -1));
        }
        (_reportScreen, _covering) = (name, beneath is not null);
        BookOver(frame.Kind);
        var wiping = Wipe(canvas, place, frame.Kind, shown, at);
        if (!wiping)
        {
            Paint(canvas, place, shown, at);
        }
        (_reportScreen, _covering) = ("", false);
        if (_lastWorld is { } world && (frame.Kind == ScreenKind.SaveLoad || (frame.Kind == ScreenKind.Request && _under?.Name == nameof(ScreenKind.SaveLoad))))
        {
            // the world's balls stay in the left column under the save screen (SaveRestore_Display_ draws its own parts over the world's last canvas)
            // orig: SaveRestore_Display_ (sr_game.c)
            _clip = (WorldColumnLeft, WorldBallsTop, WorldColumnRight, UiPlacement.ScreenHeight);
            Paint(canvas, place, world, (-1, -1));
            _clip = null;
        }
        BookUnder(canvas, place, frame.Kind);
        if (frame.Kind is not (ScreenKind.Request or ScreenKind.Menu))
        {
            _under = shown;
            if (frame.Kind != ScreenKind.MemberSheet)
            {
                _town = shown;
            }
        }
        (_set, _frame, _world) = (frame.PictureSet, frame.Picture, false);
        if (frame.Kind != ScreenKind.Menu && !wiping)
        {
            Hover.Lines(canvas, place, skin, elements, at, values);
            Hover.Tooltip(canvas, place, name, _set, elements, at, values, Tooltips, TooltipDelayMs, _barTips);       // our own menus' rows need none
        }
        Fade(canvas);
        Pointer(canvas, place, pointer, values.Text(PointerValue) is { Length: > 0 } chosen ? chosen : "Point", values);
    }

    // a screen as it was painted: the screen under a request is painted again under it, the town's last screen in the town sheet's view
    // new: no original counterpart
    private sealed record Shown(string Name, int Set, int Picture, IReadOnlyList<Element> Elements, IReadOnlyList<MemberPanel> Members, PanelValues Values, int Wide = 0);
    private Shown? _under, _town, _lastWorld;

    // the world's left column below the steered member's box: its balls, the parchment's scroll buttons and the options bar
    private const int WorldColumnLeft = 0, WorldColumnRight = 100, WorldBallsTop = 200;

    // the left column's box: the member's dressed snapshot when the values carry one, else its body in the world (the original's model there: PCBox_)
    private static void LeftBox(ICanvas canvas, UiPlacement place, ScreenSkin skin, IReadOnlyList<MemberPanel> members, PanelValues values)
    {
        if (skin.Body is not { } body || !members.Any(m => m.Steered))
        {
            return;
        }
        var (x0, y0, x1, y1) = place.ToCanvas(body.X, body.Y, body.X + body.Width, body.Y + body.Height);
        if (!values.Models.TryGetValue(ScreenModels.Body, out var model))
        {
            canvas.Body(x0, y0, x1, y1);
            return;
        }
        canvas.Model(ScreenModels.Body, model, x0, y0, x1, y1);
    }

    // a screen's parts in order: its backdrop, its 3D pictures, the body and view boxes, its pictures and elements, its texts
    private void Paint(ICanvas canvas, UiPlacement place, Shown shown, (int X, int Y) at)
    {
        place = place.Widened(shown.Wide);                                  // the wide hub under a request or a building's wipe keeps its own width
        var (skin, values) = (pictures.Skin.Screen(shown.Name), shown.Values);
        _painting = shown.Name;
        Back(canvas, place, shown);
        Backdrop(canvas, place, Set(skin, shown).Skip(1), shown.Name);
        if (_clip is not null)
        {
            Elements(canvas, place, skin, shown.Elements, shown.Members, at, values);
            return;
        }
        // the pictures our renderer draws under the screen's parts: the left box's body (the member's dressed model), the world's small view (the sheet's);
        // a request over a screen draws no left box of its own: the screen beneath keeps its box (creation's member being made; marks 1, mark 1)
        // orig: GetNewPCName_ (pccreate.c): MsgReqWindow_ and DrawMsgReq_ draw only the request's window over the creation screen
        if (!_covering)
        {
            LeftBox(canvas, place, skin, shown.Members, values);
        }
        if (skin.View is { } view)
        {
            if (values.Text(ScreenValues.TownViewValue).Length > 0 && _town is { } town)
            {
                // in a town the sheet's view is the town's last screen, reduced (CreateTownThumb_)
                // orig: CreateTownThumb_ (pcstatus.c), DrawTownThumb_ (pcstatus.c)
                _clip = (TownViewLeft, TownViewTop, TownViewLeft + TownViewWidth, TownViewTop + TownViewHeight);
                var into = place.Within((TownViewLeft, TownViewTop, TownViewWidth, TownViewHeight), (view.X, view.Y, view.Width, view.Height));
                Paint(canvas, into, Narrowed(town), (-1, -1));
                (_clip, _set, _frame, _world, _painting) = (null, shown.Set, shown.Picture, false, shown.Name);
            }
            else if (shown.Name != nameof(ScreenKind.Options) || _book is { Name: "World" })
            {
                // the sheet's small view of the world; the book's top right box shows it in the world only (the hub's is black)
                var (vx0, vy0, vx1, vy1) = place.ToCanvas(view.X, view.Y, view.X + view.Width, view.Y + view.Height);
                canvas.View(vx0, vy0, vx1, vy1);
            }
        }
        // the screen's pictures first (a page's contents, a thumbnail), then its elements over them, then its texts
        // a screen whose picture is a view element (the hub's panorama) draws its 3D pictures (the guide) over the view, then its pictures (the dialog window
        // pulled up over the view), then the rest
        Images(canvas, place, skin.Images, values, 0, 0, "");
        void Icons() => Values(canvas, place, [], skin.Icons, values, 0, 0);
        var overView = HasView(shown);
        if (!overView)
        {
            Icons();
        }
        var box = SkinHover.Open(skin, values);
        Elements(canvas, place, skin, box is null ? shown.Elements : [.. shown.Elements.Where(e => !SkinHover.OnOpenBox(e))], shown.Members, at, values,
            overView ? () => ModelsOverView(canvas, place, skin, shown, Icons) : null);
        if (box is not null)
        {
            // orig: ItemBoxReq_ (pcinvent.c); an open box covers the page's elements, the box's balls go over it
            Hover.PaintOpen(canvas, place, box, values);
            Elements(canvas, place, skin, [.. shown.Elements.Where(SkinHover.OnOpenBox)], shown.Members, at, values);
        }
        SteeredMember(canvas, place, skin, shown.Members);
        Values(canvas, place, skin.Labels, [], values, 0, 0);
    }

    /// <summary>The 640 x 480 screen's point under a canvas pixel, by the last placement; the stretched screen before any.</summary>
    public (int X, int Y) ToScreen(ICanvas canvas, float x, float y) =>
        Placement?.ToScreen(x, y) ?? ((int)Math.Clamp(x * ScreenWidth / Math.Max(1, canvas.Width), 0, ScreenWidth - 1),
            (int)Math.Clamp(y * ScreenHeight / Math.Max(1, canvas.Height), 0, ScreenHeight - 1));

    // a screen's backdrop pictures in order; a town building's (screen) pictures placed in the town's view are cut at the view (InView)
    private void Backdrop(ICanvas canvas, UiPlacement place, IEnumerable<Placed> backdrop, string screen = "")
    {
        foreach (var placed in backdrop.Where(p => !(p.Frame && _covering)))
        {
            if (Pictures.Picture(placed.Picture) is { } image)
            {
                var clip = _clip;
                _clip = CutAtView(screen, placed) ? Within(clip, (TownViewLeft, TownViewTop, TownViewLeft + TownViewWidth, TownViewTop + TownViewHeight)) : clip;
                Backdrop(canvas, place, image, placed.X, placed.Y);
                _clip = clip;
            }
        }
    }

    // each 3D picture the screen's values give and its skin places (a keeper, the member being made): our renderer draws the model into the box
    private void Models(ICanvas canvas, UiPlacement place, ScreenSkin skin, PanelValues values)
    {
        foreach (var (name, box) in skin.Models)
        {
            if (values.Models.TryGetValue(name, out var model) && Inside(box.X, box.Y, box.X + box.Width, box.Y + box.Height))
            {
                var x = box.X + ModelShift(place, box.X);                               // over the wide hub's view: with the original's frame
                var (x0, y0, x1, y1) = place.ToCanvas(x, box.Y, x + box.Width, box.Y + box.Height);
                canvas.Model(_clip is null ? name : name + ".small", model, x0, y0, x1, y1);      // a nested painting's own picture
            }
        }
    }

    // the large elements first (the view, the portraits), so that the buttons and name bars laid over them show
    // orig: D6HandleDrawList_ (d6spoke.c); our renderer's own ordered interface elements
    // the large elements (views, portraits) first, then `overLarge` (pictures over a view), then the rest
    private void Elements(ICanvas canvas, UiPlacement place, ScreenSkin skin, IReadOnlyCollection<Element> elements, IReadOnlyList<MemberPanel> members, (int X, int Y) at,
        PanelValues values, Action? overLarge = null)
    {
        var wrapped = Wrapped(skin, Rewrapped(skin, elements, values));
        foreach (var large in new[] { true, false })
        {
            foreach (var e in wrapped)
            {
                if (large == e.Kind is nameof(ScreenElementKind.View) or nameof(ScreenElementKind.Portrait))
                {
                    One(canvas, place, skin, e, members, at, values);
                }
            }
            if (large)
            {
                overLarge?.Invoke();
            }
        }
    }

    private void One(ICanvas canvas, UiPlacement place, ScreenSkin skin, Element e, IReadOnlyList<MemberPanel> members, (int X, int Y) at, PanelValues values)
    {
        if (!Inside(e.Left, e.Top, e.Right, e.Bottom))
        {
            return;
        }
        var rule = skin.Rule(e.Command, e.Argument, e.Kind, _world ? -1 : _set, e.Variant);
        if (rule is null)
        {
            Plain(canvas, place, e);
            Note(e, DrawnAs.Plain, "no rule");
            return;
        }
        if (rule.Hidden)
        {
            Note(e, DrawnAs.Empty, "hidden");
            return;
        }
        var drawn = new List<string>();
        _files = "";
        // a party's panel goes on the party's own elements only (the inn's roster pictures are portraits of another kind)
        var member = e.Command is "Member" or "DragMember" && e.Argument >= 0 && e.Argument < members.Count ? members[e.Argument] : null;
        var down = e.Pressed;
        var over = !down && (e.Selected || (at.X >= e.Left && at.X <= e.Right && at.Y >= e.Top && at.Y <= e.Bottom));
        var key = down && rule.Down.Length > 0 ? rule.Down : over && rule.Over.Length > 0 ? rule.Over : rule.Up;
        if (key.Contains('{', StringComparison.Ordinal))
        {
            // a key numbered by the element's variant (the special ball's operation) or its argument
            key = string.Format(CultureInfo.InvariantCulture, key, e.Variant >= 0 ? e.Variant : e.Argument);
        }
        if (key.Length > 0)
        {
            // a view's picture is the frame's own (the town's panorama: the town, the view's frame); any other is numbered by the argument
            var view = e.Kind == nameof(ScreenElementKind.View);
            if (pictures.Picture(key, view ? _set + 1 : e.Argument, _frame) is not { } image)
            {
                Plain(canvas, place, e);
                Note(e, DrawnAs.Plain, $"picture {key} not read");
                return;
            }
            var side = view ? BlurredView(canvas, place, image, e) : 0;           // the wide hub: the frame's blurred enlargement beside it
            Draw(canvas, place, image, e.Left + side + rule.X, e.Top + rule.Y);
            Ghost(canvas, place, rule, image, e);
            drawn.Add(key);
            _files = pictures.Skin.Pictures.TryGetValue(key, out var source) ? source.File : "";
        }
        else
        {
            var fill = down && rule.DownFill.Length > 0 ? rule.DownFill : over && rule.OverFill.Length > 0 ? rule.OverFill : rule.Fill;
            if (fill.Length > 0)
            {
                Fill(canvas, place, e.Left, e.Top, e.Right, e.Bottom, Colours.Of(fill));
            }
            var edge = down && rule.DownEdge.Length > 0 ? rule.DownEdge : rule.Edge;
            if (edge.Length > 0)
            {
                Outline(canvas, place, e.Left, e.Top, e.Right, e.Bottom, Colours.Of(edge)); drawn.Add("edge");
            }
        }
        if (skin.Members is { } panel && member is not null)
        {
            if (e.Kind == nameof(ScreenElementKind.Portrait))
            {
                // the element's own images (the busy veil, the lost air) over the portrait, under the member's values (PCPartyBox_'s order)
                MemberPanel(canvas, place, skin, panel, member, e, () => ElementImages(canvas, place, rule, values, e, drawn));
                drawn.Add("member");
            }
            else if (e.Kind == nameof(ScreenElementKind.NameBar) && rule.Text is null && panel.Name is { } name)
            {
                _writer.Text(canvas, place, name, member.Name.ToUpperInvariant(), e.Box, asTyped: true);
                drawn.Add("name");
            }
        }
        var (iconValue, iconMissing) = ValueParts(canvas, place, rule, e, over, values, drawn);
        NoteDrawn(e, rule, drawn, iconMissing ? iconValue : null);
    }

    // the element's images from the screen's values, at its place
    private void ElementImages(ICanvas canvas, UiPlacement place, ElementRule rule, PanelValues values, Element e, List<string> drawn)
    {
        if (Images(canvas, place, rule.Images, values, e.Left, e.Top, e.Argument.ToString(CultureInfo.InvariantCulture)) > 0)
        {
            drawn.Add("image");
        }
    }

    // the element's parts from the screen's values: its icon (an item's in its cell; its text then stays unwritten), its text, images, bars and labels;
    // what each drew into drawn; the icon's value name, and whether the values name a picture for it that was not drawn
    private (string IconValue, bool IconMissing) ValueParts(ICanvas canvas, UiPlacement place, ElementRule rule, Element e, bool over, PanelValues values,
        List<string> drawn)
    {
        var elementKey = e.Key;
        var iconValue = rule.Icon is { Value.Length: > 0 } keyed ? keyed.Value.Replace(KeyName, elementKey, StringComparison.Ordinal)
            : $"{e.Command}:{e.Argument.ToString(CultureInfo.InvariantCulture)}";
        var drewIcon = rule.Icon is { } icon && Icons(canvas, place, icon with { Value = iconValue }, values, e.Left, e.Top) > 0;
        if (drewIcon)
        {
            drawn.Add("icon " + iconValue);
        }
        var iconMissing = rule.Icon is not null && !drewIcon && values.PicturesOf(iconValue).Count > 0;
        // the element's text from the values (named by its place), and its own texts and bars
        var text = rule.TextValue && values.Text(elementKey) is { Length: > 0 } named ? named : e.Text;
        // an item's icon (the element's own value, "Command:argument") stands for its name; a keyed picture (a skill's box) does not
        if ((over && rule.OverText is not null ? rule.OverText : rule.Text) is { } style && text.Length + style.Cursor.Length > 0 && !(drewIcon && rule.Icon is { Value.Length: 0 }))
        {
            _writer.Text(canvas, place, style, text, e.Box, asTyped: Languages.PlayerTexts.IsTyped(_painting, e.Command, e.Argument));
            drawn.Add($"text \"{text}\"");
        }
        if (!drawn.Contains("member"))
        {
            ElementImages(canvas, place, rule, values, e, drawn);
        }
        Bars(canvas, place, [.. rule.Fills.Where(f => over || !f.Over).Select(f => f with { Value = f.Value.Replace(KeyName, elementKey, StringComparison.Ordinal) })],
            values, e.Left, e.Top);
        if (rule.Labels.Count > 0 && Values(canvas, place, [.. rule.Labels.Where(l => over || !l.Over)
            .Select(l => l with { Value = l.Value.Replace(KeyName, elementKey, StringComparison.Ordinal), Beside = l.Beside.Replace(KeyName, elementKey, StringComparison.Ordinal) })], [], values, e.Left, e.Top) > 0)
        {
            drawn.Add("labels");
        }
        return (iconValue, iconMissing);
    }

    // what an element got, for the report: a picture its values name and not drawn, a part its rule needs and not drawn, nothing where the rule is not
    // marked empty: gaps; what it drew otherwise
    private void NoteDrawn(Element e, ElementRule rule, List<string> drawn, string? missingIcon)
    {
        var lacking = rule.Needs.Where(n => !drawn.Any(d => d.StartsWith(n, StringComparison.Ordinal))).ToList();
        var shown = string.Join("; ", drawn);
        if (missingIcon is not null)
        {
            Note(e, DrawnAs.PictureMissing, $"icon {missingIcon} not drawn");
        }
        else if (lacking.Count > 0 || (drawn.Count == 0 && !rule.Empty))
        {
            Note(e, DrawnAs.Blank, lacking.Count > 0 ? $"needs {string.Join(", ", lacking)}; drew {shown}" : rule.Fill.Length + rule.Edge.Length > 0 ? "a plain fill" : "nothing");
        }
        else
        {
            Note(e, drawn.Count > 0 ? DrawnAs.Drawn : DrawnAs.Empty, shown);
        }
    }

    /// <summary>
    /// When set, each element painted from now on is added with what it got (the main screen's elements only, not a screen painted under a request or
    /// into the sheet's view): the screens' check (renderer.md). Null: nothing is kept.
    /// </summary>
    public List<DrawnElement>? Report { get; set; }

    private string _reportScreen = "";


    // an element and what it got, into the report when one is kept
    private void Note(Element e, DrawnAs drawnAs, string detail)
    {
        if (_reportScreen.Length > 0 && _clip is null)
        {
            var drawnElement = new DrawnElement(_reportScreen, e.Command, e.Argument, e.Kind, e.Left, e.Top, e.Right, e.Bottom, drawnAs, detail) { Files = _files };
            Report?.Add(drawnElement);
            _seen?.Add(drawnElement);
        }
    }

    // the picture file of the key the element being painted drew (what a glitch mark names)
    private string _files = "";

    // {key} in a part's value name stands for the element's name among the values (SkinElement.Key)
    private const string KeyName = "{key}";

    // values' texts and pictures where the skin places them, from (x, y) (a member's box; the screen's own at 0, 0)
    // the count of pictures and texts drawn
    private int Values(ICanvas canvas, UiPlacement place, IReadOnlyList<LabelPart> labels, IReadOnlyList<IconPart> icons, PanelValues values, int x, int y,
        IReadOnlyList<FillPart>? bars = null)
    {
        var count = icons.Sum(icon => Icons(canvas, place, icon, values, x, y));
        Bars(canvas, place, bars ?? [], values, x, y);
        foreach (var label in labels)
        {
            var text = values.Text(label.Value);
            if (text.Length == 0)
            {
                continue;
            }
            count++;
            var typed = Typed(label.Value, text);
            (int Left, int Top, int Right, int Bottom) box = (x + label.X, y + label.Y, x + label.X + label.Width - 1, y + label.Y + label.Height - 1);
            var aside = Aside(place, label, labels, values, x, y);
            box = (box.Left + aside, box.Top, box.Right + aside, box.Bottom);
            if (label.Shadow.Length > 0 && pictures.Font(label.Text.Font) is { Shadow: not null })
            {
                _writer.Text(canvas, place, label.Text with { Colour = label.Shadow }, text, box, shadowLayer: true, asTyped: typed);      // the font's own shadow
            }
            else if (label.Shadow.Length > 0)
            {
                _writer.Text(canvas, place, label.Text with { Colour = label.Shadow }, text, (box.Left + 1, box.Top + 1, box.Right + 1, box.Bottom + 1), asTyped: typed);
            }
            _writer.Text(canvas, place, label.Text, text, box, asTyped: typed);
        }
        return count;
    }

    /// <summary>A picture at a place of the 640 x 480 screen, at its own size (or its draw size).</summary>
    internal static void Draw(ICanvas canvas, UiPlacement place, SkinImage image, int x, int y)
    {
        var (width, height) = image.DrawSize is { Width: > 0 } size ? size : (image.Width, image.Height);
        var (x0, y0, x1, y1) = place.ToCanvas(x, y + image.OffsetY, x + width, y + image.OffsetY + height);
        canvas.Image(image.Image, image.X, image.Y, image.Width, image.Height, x0, y0, x1, y1, White, place.Sampling);
    }

    // an element without a picture: a box with its text in the host's letters (the screens' plain drawing)
    private static void Plain(ICanvas canvas, UiPlacement place, Element e)
    {
        if (e.Kind != nameof(ScreenElementKind.Text))
        {
            Fill(canvas, place, e.Left, e.Top, e.Right, e.Bottom, e.Pressed ? PlainPressed : PlainFill);
            Outline(canvas, place, e.Left, e.Top, e.Right, e.Bottom, PlainEdge);
        }
        if (e.Text.Length > 0)
        {
            var (x0, y0, x1, y1) = place.ToCanvas(e.Left, e.Top, e.Right, e.Bottom);
            var fits = Math.Max(0, (int)((x1 - x0 - 4) / WW.Fonts.PixelFont.Advance));
            var text = e.Text.Length <= fits ? e.Text : e.Text[..fits];
            canvas.Write(text, (int)x0 + 3, (int)((y0 + y1 - WW.Fonts.PixelFont.Height) / 2), PlainInk);
        }
    }

    // bars of the values placed from (x, y): a share of a value's percent in its width (from the left), or the whole width under the pointer (no value)
    private static void Bars(ICanvas canvas, UiPlacement place, IReadOnlyList<FillPart> bars, PanelValues values, int x, int y)
    {
        foreach (var bar in bars)
        {
            var percent = bar.Over && bar.Value.Length == 0 ? 100 : int.TryParse(values.Text(bar.Value), NumberStyles.Integer, CultureInfo.InvariantCulture, out var given) ? given : 0;
            var width = Math.Min(bar.Width, bar.Width * percent / 100);
            if (width > 0)
            {
                Fill(canvas, place, x + bar.X, y + bar.Y, x + bar.X + width - 1, y + bar.Y + bar.Height - 1, Colours.Of(bar.Colour));
            }
        }
    }

    /// <summary>Fills a rectangle of the 640 x 480 screen, both corners included.</summary>
    internal static void Fill(ICanvas canvas, UiPlacement place, int left, int top, int right, int bottom, (byte R, byte G, byte B) colour)
    {
        var (x0, y0, x1, y1) = place.ToCanvas(left, top, right + 1, bottom + 1);
        canvas.Fill((int)MathF.Round(x0), (int)MathF.Round(y0), (int)MathF.Round(x1) - 1, (int)MathF.Round(y1) - 1, colour);
    }

    private static void Outline(ICanvas canvas, UiPlacement place, int left, int top, int right, int bottom, (byte R, byte G, byte B) colour)
    {
        var (x0, y0, x1, y1) = place.ToCanvas(left, top, right + 1, bottom + 1);
        var (l, t, r, b) = ((int)MathF.Round(x0), (int)MathF.Round(y0), (int)MathF.Round(x1) - 1, (int)MathF.Round(y1) - 1);
        canvas.Fill(l, t, r, t, colour);
        canvas.Fill(l, b, r, b, colour);
        canvas.Fill(l, t, l, b, colour);
        canvas.Fill(r, t, r, b, colour);
    }
}
