namespace WW.Runner.Walk;

/// <summary>
/// What the walk's host draws over the scene: the dialog window's lines, each member's panel values and the world screen's interface, read from the game's
/// state; a host's skin draws them as the original's screen (the dialog window, the portraits and their bars, the parchment).
/// </summary>
/// <param name="Lines">The dialog window's shown lines, oldest first (the game's wording; the colour codes are left out).</param>
/// <param name="Members">The party, in slot order.</param>
/// <param name="Answers">The NPCs' list for the player's pick, in order (a question's answers or the keywords to say), as the frame's hash reads it;
/// the reply and lexicon buttons that show it are elements of <see cref="Interface"/>.</param>
// new: the values the original's dialog window, party panel and interface show; the host draws them
// orig: DisplayDialogText_ (dialog.c); the window's drawing
public sealed record WalkOverlay(IReadOnlyList<string> Lines, IReadOnlyList<MemberPanel> Members, IReadOnlyList<string>? Answers = null)
{
    /// <summary>Nothing to draw.</summary>
    public static WalkOverlay Empty { get; } = new([], []);

    /// <summary>
    /// The dialog window's lines as their colour runs (the dialog colour, 1 to 13, of each part of the text), in the order of <see cref="Lines"/>: a name's
    /// colour is the line's own (an NPC's 7, a member's 10). Drawing only, not in the frame's hash.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<(byte Colour, string Text)>> LineParts { get; init; } = [];

    /// <summary>
    /// The messages the window's lines come from (and those before them, to fill the rows an HD window frees), oldest first, as their colour runs: the
    /// lines the original broke at the window's width joined again (DialogLines.Messages). An HD window breaks them at its own widths; drawing only, not
    /// in the frame's hash.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<(byte Colour, string Text)>> Messages { get; init; } = [];

    /// <summary>
    /// The world screen's interface: the party panel, the options bar, the mode balls and the dialog window's buttons, in the game's 640 x 480, as its
    /// layout has them; the host draws them over the scene its own way and sends the cursor in the same 640 x 480.
    /// </summary>
    public IReadOnlyList<OverlayElement> Interface { get; init; } = [];

    /// <summary>
    /// The pointer's picture by what a click does (<c>WW.Core.Interface.GamePointer</c>'s name: Fight, Sorcery, Talk, Target, BlueTarget, NoTarget, Look,
    /// Point ...), as the original chooses it (PointerRules); drawing only, not in the frame's hash.
    /// </summary>
    public string Pointer { get; init; } = "Point";

    /// <summary>The world screen's named values the skin places (the parchment's ready data or gold), read only; not in the frame's hash.</summary>
    public PanelValues Values { get; init; } = PanelValues.Empty;

    /// <summary>The dialog window's size (<c>gDialogYSizeIndex</c>: 0 the four lines, 2 the trap screen's six narrow lines in its panel).</summary>
    public int DialogWindow { get; init; }

    /// <summary>The game passed control from this recovering member, or -1 for no automatic handover.</summary>
    public int AutomaticTurnFrom { get; init; } = -1;

    /// <summary>The steered member can start a fresh weapon action this turn.</summary>
    public bool CanStrike { get; init; }

    /// <summary>Idle Talk can accept a strategic walk or a checked attack.</summary>
    public bool CanResumeFight { get; init; }
}

/// <summary>
/// Values a screen shows that its elements do not carry, by name, for a skin to place: texts (a header's lines, a
/// statistic, a weight line) and pictures (a role's icon, a member's status icons, an item's icon), each picture a set's name and a number the skin turns into a
/// picture key. Read only: the drawing reads them, no rule does, and no frame's hash sees them.
/// </summary>
// new: what the original's drawing functions read of the game's state (PCPartyBox_, DrawReadyData_, DrawPCStatusHeader_, PCStatBook_ ...), handed to a host
public sealed record PanelValues
{
    /// <summary>No values.</summary>
    public static PanelValues Empty { get; } = new();

    /// <summary>The texts by name.</summary>
    public IReadOnlyDictionary<string, string> Texts { get; init; } = new Dictionary<string, string>();

    /// <summary>The pictures by name, each a list in drawing order.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<PanelPicture>> Pictures { get; init; } = new Dictionary<string, IReadOnlyList<PanelPicture>>();

    /// <summary>Pictures that are no file of the game (a save slot's picture of the view), by name, as RGBA.</summary>
    public IReadOnlyDictionary<string, Assets.TextureImage> Images { get; init; } = new Dictionary<string, Assets.TextureImage>();

    /// <summary>The 3D pictures a screen shows (a building's keeper, the left box's body, the member being made), by name, for a host's renderer.</summary>
    public IReadOnlyDictionary<string, Screens.ScreenModel> Models { get; init; } = new Dictionary<string, Screens.ScreenModel>();

    /// <summary>A text, or empty.</summary>
    public string Text(string name) => Texts.TryGetValue(name, out var text) ? text : "";

    /// <summary>A list of pictures, or none.</summary>
    public IReadOnlyList<PanelPicture> PicturesOf(string name) => Pictures.TryGetValue(name, out var list) ? list : [];
}

/// <summary>A picture of a value: its set (a name the skin maps to a picture key: "role", "afflic", "item" ...) and its number in the set.</summary>
/// <param name="Set">The set's name.</param>
/// <param name="Number">The number (a file's number, an icon's index in the EXE's icon table).</param>
// new: no original counterpart
public readonly record struct PanelPicture(string Set, int Number);

/// <summary>An element of the world screen's interface for the host: its place in the game's 640 x 480, its text, and whether it shows pressed.</summary>
/// <param name="Left">The first column.</param>
/// <param name="Top">The first row.</param>
/// <param name="Right">The last column.</param>
/// <param name="Bottom">The last row.</param>
/// <param name="Text">What it says.</param>
/// <param name="Pressed">It shows pressed or selected.</param>
// new: the host's view of a WW.Core.Screens.ScreenElement (the host does not reference the core)
public sealed record OverlayElement(int Left, int Top, int Right, int Bottom, string Text, bool Pressed)
{
    /// <summary>The command's name (<c>WW.Core.Screens.WorldCommand</c>: Mode, Option, Member ...), "Text" for an element without one; a skin chooses its picture by it.</summary>
    public string Command { get; init; } = "";

    /// <summary>The command's argument (the mode, the place in the party, the option's value).</summary>
    public int Argument { get; init; }

    /// <summary>The element's kind's name (Button, Portrait, NameBar, Text, View).</summary>
    public string Kind { get; init; } = "";

    /// <summary>It shows as chosen without being pressed (the steered member's ready mode's ball glows: <c>gBallIcon[3 * ball + 1]</c>).</summary>
    public bool Selected { get; init; }

    /// <summary>Which of the element's pictures it shows, -1 for its argument's: the special ball's operation (<c>gPCSpecOpMode</c>, SetSpecOpIcon_).</summary>
    public int Variant { get; init; } = -1;
}

/// <summary>One member's line of the hit point panel.</summary>
/// <param name="Name">The member's name.</param>
/// <param name="HitPoints">Its hit points now (the creature table's).</param>
/// <param name="MaxHitPoints">Its largest hit points, 0 where unknown.</param>
/// <param name="FightMode">Its ready mode is the fight's (<c>gPCReadyMode</c> 0x15).</param>
/// <param name="Steered">It is the member the player steers.</param>
/// <param name="ReadiedItem">The name of the item it readied for use, or empty.</param>
// new: the values a portrait shows, from the game's state
public sealed record MemberPanel(string Name, int HitPoints, int MaxHitPoints, bool FightMode, bool Steered, string ReadiedItem = "")
{
    /// <summary>Its portrait's number (<c>portrait/PCHEADnn.BMP</c>, MyPCPortrait_), -1 when unknown.</summary>
    public int Portrait { get; init; } = -1;

    /// <summary>Its spell points now, all schools together (the panel's mana bar).</summary>
    public int Mana { get; init; }

    /// <summary>Its largest spell points, all schools together; 0 for a member without sorcery.</summary>
    public int MaxMana { get; init; }

    /// <summary>
    /// The second bar (<c>hp5bar6</c>) now and at most: the stamina (the fatigue limit less the fatigue), or the readied spell's school's spell points
    /// while the member's ready mode is the sorcery's (PCPartyBox_).
    /// </summary>
    public int SecondBar { get; init; }

    /// <inheritdoc cref="SecondBar"/>
    public int SecondBarMost { get; init; }

    /// <summary>The readied spell's school's name (the game's text) while the second bar shows its points; null while it shows the stamina.</summary>
    public string? SecondBarSchool { get; init; }

    /// <summary>The dead portrait's number (<c>portrait/PCDEADnn.BMP</c>, GetDeadPortraitNum_) when the member is dead, else -1.</summary>
    public int DeadPortrait { get; init; } = -1;

    /// <summary>The member's creature slot (its body in the scene: the left box draws the steered member's model), -1 when unknown.</summary>
    public int Slot { get; init; } = -1;

    /// <summary>
    /// The left column's box shows this member instead of the steered one (the member whose sheet is open: its name, bars and values; the steered member
    /// keeps its place in the portraits).
    /// </summary>
    // orig: PCInventory_ (pcinvent.c): the sheet's member's box in the left column
    public bool Column { get; init; }

    /// <summary>The member's named values the skin places on its panel (its role's icon and armour, status icons, jewel, level mark, damage number).</summary>
    public PanelValues Values { get; init; } = PanelValues.Empty;
}
