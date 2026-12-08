namespace WW.HostApi;

/// <summary>What the mouse buttons did since the last frame, as bits of <see cref="FrameInput.Pointer"/>: a 2D screen reads them once a turn of its loop.</summary>
// new: replaces the original's reading of the mouse buttons through DirectInput (GetMouseButton_, which ProcessMouseIO_ asks once a turn)
[Flags]
public enum PointerButtons : byte
{
    /// <summary>No button.</summary>
    None = 0,
    /// <summary>The left button went down since the last frame.</summary>
    LeftPressed = 1,
    /// <summary>The right button went down since the last frame.</summary>
    RightPressed = 2,
    /// <summary>The left button is down, or went down since the last frame.</summary>
    LeftHeld = 4,
    /// <summary>The right button is down, or went down since the last frame.</summary>
    RightHeld = 8,
    /// <summary>The wheel turned away from the user since the last frame (a 2D screen's list scrolls up).</summary>
    // new: the original reads no wheel; ours scrolls the lists longer than their page (original-register 8.8)
    WheelUp = 16,
    /// <summary>The wheel turned toward the user since the last frame (a list scrolls down).</summary>
    WheelDown = 32,
}

/// <summary>Which 2D screen a frame shows.</summary>
// new: the game's 2D screens by name; the original runs each as its own loop
public enum ScreenKind : byte
{
    /// <summary>No screen: the world.</summary>
    None = 0,
    /// <summary>The town's hub: the turning view of the town with its buildings and gates.</summary>
    TownHub = 1,
    /// <summary>A member's sheet: its book's page, the party panel and the tabs; <see cref="ScreenFrame.PictureSet"/> is the book, <see cref="ScreenFrame.Picture"/> the member.</summary>
    MemberSheet = 2,
    /// <summary>The save/load screen: its slots and buttons; <see cref="ScreenFrame.PictureSet"/> is 0 to save, 1 to load.</summary>
    SaveLoad = 3,
    /// <summary>A request over the screen: a yes/no question, a warning or a text to type, with its two buttons.</summary>
    Request = 4,
    /// <summary>One of the host's own menus: the main menu, the in-game menu, the settings. Not a screen of the game: no frame of the game carries it.</summary>
    Menu = 5,
    /// <summary>The town's inn: the roster's pictures, the party, the balls.</summary>
    Inn = 6,
    /// <summary>Party creation: a section's pictures, abilities, skills or spells; <see cref="ScreenFrame.PictureSet"/> is the section, <see cref="ScreenFrame.Picture"/> the picture shown pressed (-1 none).</summary>
    Creation = 7,
    /// <summary>A town building: its picture set the building's game state (12 the tavern), its picture the member steered.</summary>
    Building = 8,
    /// <summary>The front end: the logo at start, the main menu, the credits; <see cref="ScreenFrame.PictureSet"/> is which (0 the logo, 1 the menu, 2 the credits).</summary>
    Front = 9,
    /// <summary>The options book over the town or the world; <see cref="ScreenFrame.PictureSet"/> is the page (0 sound, 1 graphics, 2 game, 3 keyboard, 4 ours).</summary>
    Options = 10,
    /// <summary>The temple's graveyard after a party wipe: each dead member's grave and the exit ball.</summary>
    Graveyard = 11,
}

/// <summary>What an element of a screen is, for a host that draws it its own way.</summary>
// new: the kinds of thing a screen shows
public enum ScreenElementKind : byte
{
    /// <summary>A button.</summary>
    Button = 0,
    /// <summary>A view the player points into (the town's panorama).</summary>
    View = 1,
    /// <summary>A member's portrait.</summary>
    Portrait = 2,
    /// <summary>A member's name bar.</summary>
    NameBar = 3,
    /// <summary>Text only.</summary>
    Text = 4,
}

/// <summary>One element of a screen: where it is on the 640 x 480 screen, what it is and what it says. A host draws it as it likes.</summary>
/// <param name="command">The screen's command a click on it gives, 0 for none (text).</param>
/// <param name="argument">The command's argument (which member, which arrow).</param>
/// <param name="left">The first column.</param>
/// <param name="top">The first row.</param>
/// <param name="right">The last column.</param>
/// <param name="bottom">The last row.</param>
/// <param name="kind">What it is.</param>
/// <param name="pressed">It shows as pressed or selected.</param>
/// <param name="textStart">Where its text starts in <see cref="ScreenFrame.Text"/>.</param>
/// <param name="textLength">The text's length in characters, 0 for none.</param>
// new: replaces the original's drawing of a button, a portrait or a line of text at its place
public readonly struct ScreenElement(int command, int argument, short left, short top, short right, short bottom, ScreenElementKind kind, bool pressed, int textStart, int textLength)
{
    /// <summary>The screen's command a click on it gives, 0 for none.</summary>
    public int Command { get; } = command;

    /// <summary>The command's argument.</summary>
    public int Argument { get; } = argument;

    /// <summary>The first column.</summary>
    public short Left { get; } = left;

    /// <summary>The first row.</summary>
    public short Top { get; } = top;

    /// <summary>The last column.</summary>
    public short Right { get; } = right;

    /// <summary>The last row.</summary>
    public short Bottom { get; } = bottom;

    /// <summary>What it is.</summary>
    public ScreenElementKind Kind { get; } = kind;

    /// <summary>It shows as pressed or selected (1) or not (0).</summary>
    public byte Pressed { get; } = pressed ? (byte)1 : (byte)0;

    /// <summary>Where its text starts in the frame's text.</summary>
    public int TextStart { get; } = textStart;

    /// <summary>The text's length in characters.</summary>
    public int TextLength { get; } = textLength;

    /// <summary>Which of its looks it shows, -1 the usual one (a warning's buttons show their second look, OK).</summary>
    public int Variant { get; init; } = -1;
}

/// <summary>
/// A 2D screen for one frame: its elements in order and their texts, plain data a host draws its own way. The arrays are owned by the runner and valid
/// until the next <c>Advance</c>; each is a pointer and a count so that the struct stays blittable, like <see cref="SceneFrame"/>.
/// </summary>
/// <param name="kind">Which screen.</param>
/// <param name="pictureSet">Which set of pictures the view shows (the town).</param>
/// <param name="picture">Which picture of the set (the panorama's frame).</param>
/// <param name="elements">First of <paramref name="elementCount"/> elements.</param>
/// <param name="elementCount">Number of elements.</param>
/// <param name="text">First of <paramref name="textLength"/> characters: the elements' texts.</param>
/// <param name="textLength">Number of characters.</param>
// new: replaces the 2D drawing of the original's screens (their fields, buttons and lines of text)
public readonly unsafe struct ScreenFrame(ScreenKind kind, int pictureSet, int picture, ScreenElement* elements, int elementCount, char* text, int textLength)
{
    /// <summary>Which screen; <see cref="ScreenKind.None"/> for a frame of the world.</summary>
    public ScreenKind Kind { get; } = kind;

    /// <summary>Which set of pictures the view shows.</summary>
    public int PictureSet { get; } = pictureSet;

    /// <summary>Which picture of the set.</summary>
    public int Picture { get; } = picture;

    /// <summary>First element.</summary>
    public ScreenElement* Elements { get; } = elements;

    /// <summary>Number of elements.</summary>
    public int ElementCount { get; } = elementCount;

    /// <summary>The elements' texts, one after the other.</summary>
    public char* Text { get; } = text;

    /// <summary>Number of characters.</summary>
    public int TextLength { get; } = textLength;

    /// <summary>The elements as a span (valid until the next frame is produced).</summary>
    public ReadOnlySpan<ScreenElement> ElementSpan => Elements == null ? default : new ReadOnlySpan<ScreenElement>(Elements, ElementCount);

    /// <summary>
    /// The columns the screen's elements are laid out on beyond the 640 x 480 screen's width (the town's hub in its wide view): its screen is
    /// 640 + this wide; 0 for every other screen and the original's 4:3.
    /// </summary>
    public int WideColumns { get; init; }

    /// <summary>An element's text (valid until the next frame is produced).</summary>
    public ReadOnlySpan<char> TextOf(in ScreenElement element) =>
        Text == null || element.TextLength == 0 ? default : new ReadOnlySpan<char>(Text + element.TextStart, element.TextLength);
}
