using WW.Core.Automap;
using WW.Core.Sound;

namespace WW.Core.Screens;

/// <summary>What the map's page is doing.</summary>
// orig: CreateMapView_ (levelmap.c); the view's mode at +0
public enum MapMode
{
    /// <summary>Nothing: a click on the map selects a marker.</summary>
    Normal = 0,
    /// <summary>The selected marker's text is typed.</summary>
    Editing = 1,
    /// <summary>The selected marker follows the pointer while the button is held.</summary>
    Dragging = 2,
    /// <summary>A click on the map sets a red marker.</summary>
    PlacingRed = 3,
    /// <summary>A click on the map sets a blue marker.</summary>
    PlacingBlue = 4,
    /// <summary>A click on the map sets a green marker.</summary>
    PlacingGreen = 5,
}

/// <summary>The keys the map's page reads in a turn: the arrow keys held (the walk's forward, back and turning keys) and the keys typed.</summary>
/// <param name="Up">The up arrow.</param>
/// <param name="Down">The down arrow.</param>
/// <param name="Left">The left arrow.</param>
/// <param name="Right">The right arrow.</param>
/// <param name="Typed">The key codes typed since the last turn.</param>
// orig: Levelmap_MapViewHandleKeys_ (IO_KeyDown of 200, 208, 203, 205), Levelmap_MapViewHandleBufferedKeys_ (MyKBGet_)
public readonly record struct MapKeys(bool Up, bool Down, bool Left, bool Right, IReadOnlyList<byte> Typed);

/// <summary>
/// The map book of the member's sheet: the part of the level's map the party stands in, seen pixels only, scaled by the zoom around a centre the arrow keys
/// and the pointer at the window's edges move; the six buttons (zoom in and out, the red, green and blue markers, the skull); markers set by a click after a
/// colour button, picked and dragged, their text typed in the note box and taken away by the skull. The map's pixels and the markers are drawn by the host
/// from <see cref="Part"/>, <see cref="Source"/> and <see cref="Selected"/>.
/// </summary>
// orig: Levelmap_DoMapView_, CreateMapView_, Levelmap_SetMFields_, Levelmap_DoMouseFieldInput_ (levelmap.c)
// orig: Levelmap_OnMouseDown_, Levelmap_OnMouseMove_, Levelmap_ChangeSelectedColor_, UpdateAMOpButtons_
// as the original behaves (scratch's automap-); tests: MapBookTests
public sealed class MapBook : ISheetBook
{
    /// <summary>The map window on the screen (left, top inclusive; right, bottom exclusive).</summary>
    // orig: CreateMapView_ (levelmap.c); +32 .. +44: 153, 119, 348, 342
    public static ScreenArea Window { get; } = new(119, 153, 342, 348);

    /// <summary>The note box a click in edits the selected marker's text (exclusive right and bottom).</summary>
    // orig: Levelmap_OnMouseDown_ (levelmap.c); the page's +294 .. +427, +37 .. +220
    public static ScreenArea NoteBox { get; } = new(394, 173, 527, 356);

    /// <summary>The buttons: zoom in, zoom out, red, green, blue, skull.</summary>
    public const int Buttons = 6;

    private const int ZoomIn = 0, ZoomOut = 1, Red = 2, Skull = 5, PressMs = 200, MostText = 255, CursorMs = 200;
    private const float LeastScale = 0.125f, MostScale = 4f;

    private readonly int _member;
    private readonly ISheetParty _party;
    private readonly SheetPanel _panel;
    private readonly ISheetLayout _layout;
    private readonly LevelAutomap? _map;
    private readonly SoundCues? _sounds;
    private readonly Action? _fullWarning;
    private readonly int[] _press = new int[Buttons];
    private bool _released = true;
    private (int X, int Y) _downAt;
    private int _cursor, _cursorTimer;

    /// <summary>The page opens on the member: the map's view taken as the last frame left it, then the map told where the member stands.</summary>
    /// <param name="member">The member.</param>
    /// <param name="party">The party.</param>
    /// <param name="panel">The sheet's panel.</param>
    /// <param name="layout">The layout.</param>
    /// <param name="map">The level's map, null where there is none (a town): the page is then empty.</param>
    /// <param name="ground">The member's place on the ground, null outside the world (a town: the place is 0, 0, 0).</param>
    /// <param name="sounds">The interface's sounds.</param>
    /// <param name="fullWarning">Shows the warning a full part gives (<c>journalstr</c>[13], a card with a button the walk puts over the sheet); none: the refusal sound is played instead.</param>
    // orig: Levelmap_DoMapView_ (levelmap.c); jhpMap_InitDedrickSupport_ first (the part and the viewer's pixel of the last frame)
    // orig: jhpMap_UpdateMapPos_ (jhpmap.c) with the member's place; CreateMapView_ (levelmap.c), the centre the viewer's pixel
    // orig: Automap_RWCToMapC_ (automap.c) for the arrow
    // orig: Levelmap_Create_ (levelmap.c); the host's own map page and viewport
    public MapBook(int member, ISheetParty party, SheetPanel panel, ISheetLayout layout, LevelAutomap? map, Vec3? ground, SoundCues? sounds, Action? fullWarning = null)
    {
        _fullWarning = fullWarning;
        _member = member;
        _party = party;
        _panel = panel;
        _layout = layout;
        _map = map;
        _sounds = sounds;
        Part = map?.CurrentPart;
        if (Part is not null)
        {
            (CentreX, CentreY) = (map!.ViewX, map.ViewY);
        }
        Scale = map?.ViewScale ?? 1f;
        map?.Move(ground ?? default);
        PlayerAt = Part is not null && ground is { } at ? MapPlace(Part, at) : (0, 0);
    }

    /// <inheritdoc/>
    public SheetBook Book => SheetBook.Map;

    /// <inheritdoc/>
    public int Member => _member;

    /// <inheritdoc/>
    public ScreenLayout Layout { get; private set; } = ScreenLayout.Empty;

    /// <inheritdoc/>
    public SheetPick LastPick { get; private set; }

    /// <summary>The part of the map the page shows, null none (nothing drawn).</summary>
    public AutomapPart? Part { get; }

    /// <summary>The map's pixels per screen pixel (0.0625 to 8).</summary>
    public float Scale { get; private set; }

    /// <summary>The map's pixel at the window's centre: its column.</summary>
    public int CentreX { get; private set; }

    /// <summary>The map's pixel at the window's centre: its row.</summary>
    public int CentreY { get; private set; }

    /// <summary>The member's pixel on the map (where the arrow is drawn).</summary>
    public (int X, int Y) PlayerAt { get; }

    /// <summary>What the page is doing.</summary>
    public MapMode Mode { get; private set; }

    /// <summary>The colour of the next marker set (0 red, 1 green, 2 blue).</summary>
    public int Colour { get; private set; }

    /// <summary>The selected marker's slot, -1 none (a failed setting leaves -1 or -2).</summary>
    public int Selected { get; private set; } = -1;

    /// <summary>The note box's text: the selected marker's, or what is being typed.</summary>
    public string Text { get; private set; } = "";

    /// <summary>The note's cursor shows (it blinks while the text is typed).</summary>
    public bool CursorShown { get; private set; }

    /// <summary>Each button shows pressed.</summary>
    public bool[] ButtonDown { get; } = new bool[Buttons];

    /// <summary>The keys of the next turn.</summary>
    public MapKeys Keys { get; set; } = new(false, false, false, false, []);

    /// <summary>The part of the map in the window: (left, top, right, bottom) in the map's pixels, the window's size times the scale around the centre.</summary>
    // orig: Levelmap_RectSizeToRect_ (levelmap.c); the sizes (int)(223 * scale), (int)(195 * scale), chopped
    public ScreenArea Source
    {
        get
        {
            var w = X87.Chop((Window.Right - Window.Left) * (double)Scale);
            var h = X87.Chop((Window.Bottom - Window.Top) * (double)Scale);
            var top = CentreY - h / 2;
            var left = CentreX - w / 2;
            return new ScreenArea(left, top, left + w, top + h);
        }
    }

    /// <summary>The part of the map the window draws: the window's size times the scale, half each way around the centre (one less at an odd size).</summary>
    // orig: Levelmap_Draw_ (levelmap.c); top = y - h / 2, left = x - w / 2, bottom = y + h / 2, right = x + w / 2
    public ScreenArea DrawnSource
    {
        get
        {
            var s = Source;
            int w = s.Right - s.Left, h = s.Bottom - s.Top;
            return new ScreenArea(CentreX - w / 2, CentreY - h / 2, CentreX + w / 2, CentreY + h / 2);
        }
    }

    /// <inheritdoc/>
    // orig: Levelmap_DoMapView_ (levelmap.c); one pass of its loop
    public SheetTurn Turn(ScreenPointer pointer, int elapsedMs)
    {
        _panel.CountDown(elapsedMs);
        CountDownButtons(elapsedMs);
        var e = new List<ScreenElement>();
        _layout.PartyFields(e, _party, _member);
        _layout.MapButtons(e, ButtonDown);
        _layout.BookFields(e, _party, _member, _panel, Book);
        Layout = new ScreenLayout(e);
        LastPick = _layout.Pick(Layout, pointer);
        Blink(elapsedMs);
        if (_panel.WaitingDeed(_member, elapsedMs) is { } deed)
        {
            return deed;
        }
        if (Mode == MapMode.Editing)
        {
            Type(Keys.Typed);
        }
        else
        {
            Scroll(Keys, pointer, elapsedMs);
        }
        if (LastPick.Field != 0)
        {
            return FieldInput(pointer);
        }
        if (pointer.Clicked || pointer.Held)
        {
            if (_released)
            {
                _released = false;
                MouseDown(pointer.X, pointer.Y);
            }
        }
        else if (!_released)
        {
            _released = true;
            Mode = AfterRelease(Mode);
        }
        MouseMove(pointer.X, pointer.Y);
        return SheetTurn.Stay;
    }

    /// <summary>Releasing the map pointer ends an active drag.</summary>
    // orig: Levelmap_OnMouseUp_ (levelmap.c)
    public static MapMode AfterRelease(MapMode mode) => mode == MapMode.Dragging ? MapMode.Normal : mode;

    // a field under the pointer: a click first ends the typing (the text kept) and any placing or drag; the map's buttons act, the rest is the panel's
    // orig: Levelmap_DoMouseFieldInput_, TerminateEdit_ (levelmap.c)
    private SheetTurn FieldInput(ScreenPointer pointer)
    {
        if (pointer.Clicked)
        {
            if (Mode == MapMode.Editing)
            {
                EndTyping();
            }
            Mode = MapMode.Normal;
            if (LastPick.Command == SheetCommand.BookElement)
            {
                _sounds?.Play(InterfaceSounds.Click);
                Press(LastPick.Argument);
                return SheetTurn.Stay;
            }
        }
        return LastPick.Command == SheetCommand.BookElement ? SheetTurn.Stay : _panel.Command(Book, _member, LastPick, pointer) ?? SheetTurn.Stay;
    }

    // a button's deed
    // orig: Levelmap_DoMouseFieldInput_ (levelmap.c); the map buttons' values 0 to 5; the zoom's limits compared as floats (0.125, 4.0)
    private void Press(int button)
    {
        switch (button)
        {
            case ZoomIn:
                Scale = Scale >= LeastScale ? Scale * 0.5f : Scale;
                Hold(ZoomIn);
                break;
            case ZoomOut:
                Scale = Scale <= MostScale ? Scale * 2f : Scale;
                Hold(ZoomOut);
                break;
            case Skull:
                Array.Fill(ButtonDown, false, Red, 3);
                Hold(Skull);
                if (Selected >= 0)
                {
                    Part?.DeleteMarker(Selected);
                    Selected = -1;
                    Text = "";
                }
                break;
            default:
                ChooseColour(button - Red);
                break;
        }
        if (_map is not null)
        {
            _map.ViewScale = Scale;
        }
    }

    // the zoom and the skull show pressed for 200 ms of frame time
    private void Hold(int button)
    {
        ButtonDown[button] = true;
        _press[button] = PressMs;
    }

    // orig: UpdateAMOpButtons_ (levelmap.c); AMOpPress counted down by g_frameMS, the zoom and skull buttons let up when it ends
    private void CountDownButtons(int elapsedMs)
    {
        for (var i = 0; i < Buttons; i++)
        {
            if (_press[i] == 0)
            {
                continue;
            }
            _press[i] = _press[i] > elapsedMs ? _press[i] - elapsedMs : 0;
            if (_press[i] == 0 && i is ZoomIn or ZoomOut or Skull)
            {
                ButtonDown[i] = false;
            }
        }
    }

    // a colour chosen: the selection dropped, the next click on the map sets a marker of it; its button stays pressed
    // orig: Levelmap_ChangeSelectedColor_ (levelmap.c)
    private void ChooseColour(int colour)
    {
        Selected = -1;
        Text = "";
        Colour = colour;
        Mode = colour switch { 0 => MapMode.PlacingRed, 1 => MapMode.PlacingGreen, _ => MapMode.PlacingBlue };
        for (var i = 0; i < 3; i++)
        {
            ButtonDown[Red + i] = i == colour;
        }
        ButtonDown[Skull] = false;
    }

    // the scroll: the arrow keys, or a button held in the window's outer quarters, move the centre by 0.16 map pixels a millisecond at scale 1,
    // chopped after the move (a step under one pixel is lost going up, kept going down)
    // orig: Levelmap_MapViewHandleKeys_ (levelmap.c); step = scale * 16.0f * g_frameMS * 0.01f, gProcButtons &amp; 0xC for the pointer
    private void Scroll(MapKeys keys, ScreenPointer pointer, int elapsedMs)
    {
        bool up = keys.Up, down = keys.Down, left = keys.Left, right = keys.Right;
        if ((pointer.Buttons & (ScreenButtons.LeftHeld | ScreenButtons.RightHeld)) != 0 && InWindow(pointer.X, pointer.Y))
        {
            var column = (pointer.X - Window.Left) / ((Window.Right - Window.Left) >> 2);
            var row = (pointer.Y - Window.Top) / ((Window.Bottom - Window.Top) >> 2);
            (left, right, up, down) = (left || column == 0, right || column == 3, up || row == 0, down || row == 3);
        }
        var step = Scale * 16.0 * elapsedMs * (double)0.01f;
        CentreY = up ? X87.Chop(CentreY - step) : CentreY;
        CentreY = down ? X87.Chop(CentreY + step) : CentreY;
        CentreX = left ? X87.Chop(CentreX - step) : CentreX;
        CentreX = right ? X87.Chop(CentreX + step) : CentreX;
    }

    // the keys typed into the note: backspace takes the last character, Enter ends the typing (the marker takes the text), any other code is added
    // orig: Levelmap_MapViewHandleBufferedKeys_ (levelmap.c)
    private void Type(IReadOnlyList<byte> typed)
    {
        foreach (var key in typed)
        {
            if (key == 8)
            {
                Text = Text.Length > 0 ? Text[..^1] : Text;
            }
            else if (key == 13)
            {
                EndTyping();
                Mode = MapMode.Normal;
                return;
            }
            else if (Text.Length < MostText)
            {
                Text += (char)key;
            }
        }
    }

    // the typed text given to the selected marker; the cursor off
    // orig: TerminateEdit_ (levelmap.c)
    private void EndTyping()
    {
        if (Selected >= 0)
        {
            Part?.EditMarker(Selected, Text);
        }
        _cursor = 0;
    }

    // a press: on the map, a marker set (placing) or picked to drag; in the note box with a marker selected, its text typed
    // orig: Levelmap_OnMouseDown_ (levelmap.c)
    // a full part (128 markers) shows the warning card (D6WarnSpoke_, journalstr[13]) and the three marker buttons are let go
    private void MouseDown(int x, int y)
    {
        _downAt = (x, y);
        if (InWindow(x, y))
        {
            var (px, py) = ScreenToMap(x, y);
            if (Part is null || !AutomapPart.ValidPoint(px, py, Part.Width, Part.Height))
            {
                return;
            }
            if (Mode is MapMode.PlacingRed or MapMode.PlacingGreen or MapMode.PlacingBlue)
            {
                Selected = Part.AddMarker(px, py, Colour, "");
                if (Selected < 0)
                {
                    Warn();
                }
                else
                {
                    Mode = MapMode.Editing;
                    Text = "";
                    _cursor = -1;
                }
                Array.Fill(ButtonDown, false, Red, 3);
                return;
            }
            var picked = Part.MarkerAt(px, py);
            if (picked >= 0)
            {
                Text = Part.MarkerSlots[picked]!.Text;
                Mode = MapMode.Dragging;
                Selected = picked;
                Array.Fill(ButtonDown, false, Red, 3);
            }
        }
        else if (Selected >= 0 && x >= NoteBox.Left && x < NoteBox.Right && y >= NoteBox.Top && y < NoteBox.Bottom)
        {
            Mode = MapMode.Editing;
            _cursor = -1;
        }
    }

    // the part holds all the markers it can: the warning card (D6WarnSpoke_ is modal inside the press; the walk holds the sheet while its card is open); a
    // host without one refuses with the sound
    private void Warn()
    {
        if (_fullWarning is null)
        {
            _sounds?.Play(InterfaceSounds.Refuse);
            return;
        }
        _fullWarning();
    }

    // a drag moves the selected marker to the pointer's pixel; off the picture the drag ends
    // orig: Levelmap_OnMouseMove_ (levelmap.c)
    private void MouseMove(int x, int y)
    {
        if (Mode != MapMode.Dragging || Selected < 0 || x == _downAt.X && y == _downAt.Y)
        {
            return;
        }
        var (px, py) = ScreenToMap(x, y);
        if (Part is not null && AutomapPart.ValidPoint(px, py, Part.Width, Part.Height))
        {
            Part.MoveMarker(Selected, px, py);
        }
        else
        {
            Mode = MapMode.Normal;
        }
    }

    // the note's cursor: on for 200 ms, off for 200 ms while the text is typed (reset to on when the typing starts)
    // orig: UpdateMapNoteCursor_ (levelmap.c); gTalkCursorFlag, gCursorFlag, gCursorTimer
    private void Blink(int elapsedMs)
    {
        if (_cursor == 0)
        {
            CursorShown = false;
            return;
        }
        var timer = _cursorTimer;
        if (_cursor == -1)
        {
            timer = CursorMs;
            CursorShown = true;
            _cursor = 1;
        }
        if (timer > elapsedMs)
        {
            _cursorTimer = timer - elapsedMs;
            return;
        }
        CursorShown = !CursorShown;
        _cursorTimer = CursorMs;
    }

    private static bool InWindow(int x, int y) => x >= Window.Left && x < Window.Right && y >= Window.Top && y < Window.Bottom;

    /// <summary>The map's pixel under a place of the window.</summary>
    // orig: Levelmap_ScreenToMap_ (levelmap.c); doubles, chopped
    public (int X, int Y) ScreenToMap(int x, int y)
    {
        var s = Source;
        var rx = (double)(Window.Right - Window.Left) / (s.Right - s.Left);
        var ry = (double)(Window.Bottom - Window.Top) / (s.Bottom - s.Top);
        return (s.Left + X87.Chop((x - Window.Left) / rx), s.Top + X87.Chop((y - Window.Top) / ry));
    }

    /// <summary>The window's place of a map pixel (its centre's).</summary>
    // orig: Levelmap_MapToScreen_ (levelmap.c); Automap_Draw_ (automap.c) places the markers so
    public (int X, int Y) MapToScreen(int x, int y, ScreenArea source)
    {
        var rx = (double)(Window.Right - Window.Left) / (source.Right - source.Left);
        var ry = (double)(Window.Bottom - Window.Top) / (source.Bottom - source.Top);
        return (Window.Left + X87.Chop(0.5 * rx + X87.Chop((x - source.Left) * rx)), Window.Top + X87.Chop(0.5 * ry + X87.Chop((y - source.Top) * ry)));
    }

    /// <summary>A world place as a pixel of a part's picture (x from the west side, y from the north side).</summary>
    // orig: Automap_RWCToMapC_ (automap.c); outside the box (a negative difference) the differences stay as they are
    public static (int X, int Y) MapPlace(AutomapPart part, Vec3 at)
    {
        var dx = X87.Chop(at.X - part.Min.X);
        var dz = X87.Chop(at.Z - part.Min.Z);
        if (dx < 0 || dz < 0)
        {
            return (dx, dz);
        }
        return (X87.Chop((double)part.Width / (part.Max.X - part.Min.X) * dx), part.Height - X87.Chop((double)part.Height / (part.Max.Z - part.Min.Z) * dz));
    }
}
