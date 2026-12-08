using WW.Core.Text;

namespace WW.Core.Screens;

/// <summary>The stages of the game the main program moves between: the town's hub, its buildings, the world and the menus.</summary>
// orig: PlayDeep6_ (deep6.c); the values of gGameState its loop branches on
public enum GameStage
{
    /// <summary>The main menu.</summary>
    MainMenu = 0,
    /// <summary>The multiplayer lobby.</summary>
    Multiplayer = 1,
    /// <summary>The town's hub.</summary>
    TownHub = 2,
    /// <summary>The inn: the party is made and assembled.</summary>
    Inn = 3,
    /// <summary>The world: the party leaves by a gate.</summary>
    World = 4,
    /// <summary>The town hall.</summary>
    TownHall = 5,
    /// <summary>The shipyard.</summary>
    Shipyard = 6,
    /// <summary>The armory.</summary>
    Armory = 7,
    /// <summary>The temple.</summary>
    Temple = 8,
    /// <summary>The load screen, then the world from a saved game.</summary>
    LoadGame = 9,
    /// <summary>The magic shop.</summary>
    MagicShop = 10,
    /// <summary>The dojo.</summary>
    Dojo = 11,
    /// <summary>The tavern.</summary>
    Tavern = 12,
    /// <summary>The pawn shop.</summary>
    PawnShop = 13,
}

/// <summary>The named commands of the town's hub: what a click or the cursor on an element of its layout means, whatever the layout looks like.</summary>
// orig: Deep6Town_ (townhub.c); its branches by the group of the mouse field under the cursor
public enum TownCommand
{
    /// <summary>Nothing under the cursor.</summary>
    None = 0,
    /// <summary>An arrow of the view: held, it turns the view (argument 0 left, 1 right).</summary>
    Scroll,
    /// <summary>The town's view: the cursor points at a building or a gate.</summary>
    View,
    /// <summary>A member's portrait (argument: the place in the party): click selects, right click opens the member's sheet.</summary>
    Member,
    /// <summary>The previous or the next member (argument 0 previous, 1 next).</summary>
    StepMember,
    /// <summary>A member's name bar (argument: the place in the party): dragged to another place.</summary>
    DragMember,
    /// <summary>The outline of the place a dragged portrait would land in (shown, not a field).</summary>
    DragTarget,
    /// <summary>The outline of the dragged portrait's box (shown, not a field).</summary>
    DragHolder,
    /// <summary>The ball that opens the selected member's sheet.</summary>
    MemberSheet,
    /// <summary>The ball that gives all the party's gold to the selected member.</summary>
    PoolGold,
    /// <summary>A ball that goes to another town (argument: the town), shown while no party is assembled.</summary>
    GoToTown,
    /// <summary>The option that leaves the game for the main menu.</summary>
    ExitGame,
    /// <summary>The option that opens the game options.</summary>
    GameOptions,
    /// <summary>The option that loads a saved game.</summary>
    LoadGame,
    /// <summary>The dialog window's skull: nothing in the hub; held in the guide's scene, it scrolls the dialog.</summary>
    DialogSkull,
    /// <summary>A line of the guide's dialog in the text window (shown, not a field).</summary>
    DialogLine,
}

/// <summary>What the pointer is on in the hub's layout: the command, its argument, and the field's number as the original counts it.</summary>
/// <param name="Command">The command of the element under the cursor.</param>
/// <param name="Argument">Its argument.</param>
/// <param name="Field">The element's field number (1 the first), 0 for none: read only to tell whether the cursor moved to another element.</param>
// orig: ProcessMouseIO_ (mouse.c); the field number Deep6Town_ (townhub.c) gets and the buttVal it reads for it
public readonly record struct TownPick(TownCommand Command, int Argument, int Field);

/// <summary>The party in town, as the hub reads it.</summary>
// orig: Deep6Town_, TownBuild_ (townhub.c); gLocalN, gLocalI, the members' names and gPartyWarshipFlag
public interface ITownParty
{
    /// <summary>How many members are assembled.</summary>
    int Count { get; }

    /// <summary>The party owns the warship: the wharf gate of the port is open to it.</summary>
    bool HasWarship { get; }

    /// <summary>The member at a place of the party.</summary>
    int Member(int place);

    /// <summary>A member's portrait was dropped on another place: the others move up or down one.</summary>
    // orig: DragLPC_ (deep6.c): gLocalI shifted between the two places
    void Move(int from, int to)
    {
    }

    /// <summary>A member's name.</summary>
    string Name(int member);

    /// <summary>The member can be the selected one (its record's word at +412 is 0).</summary>
    bool CanLead(int member);
}

/// <summary>What the hub hands to other screens and to the party's records: each a screen or a rule outside the hub.</summary>
// orig: Deep6Town_ (townhub.c); its calls out of the hub
public interface ITownHubSeams
{
    /// <summary>Opens a member's sheet.</summary>
    // orig: PCStatusSwitchBox_ (pcstatus.c)
    void MemberSheet(int member);

    /// <summary>Gives all the party's gold to a member.</summary>
    // orig: PoolPCGold_ (townsmit.c)
    void PoolGold(int member);

    /// <summary>The member before or after the selected one.</summary>
    // orig: LPCSTATUSPrevButton_, LPCSTATUSNextButton_ (pcinvent.c)
    int StepMember(int member, bool next);

    /// <summary>Asks the player yes or no.</summary>
    // orig: YNReq_ (msgreq.c)
    bool Confirm(string question);

    /// <summary>Asks the player yes or no; <paramref name="answered"/> gets the answer once given (at once by <see cref="Confirm"/>, or when a request shown closes).</summary>
    // orig: YNReq_ (msgreq.c); its loop is the request's screen
    void Ask(string question, Action<bool> answered) => answered(Confirm(question));

    /// <summary>Opens the game options.</summary>
    // orig: ConFig_Display_ (config.c)
    void GameOptions(int member);

    /// <summary>The party goes back to the inn's roster (the game is left).</summary>
    // orig: PartyToInn_ (pccreate.c)
    void PartyToInn();
}

/// <summary>The hub's fixed texts, from the game's string table.</summary>
/// <param name="TownCall">A town's full name (the first line of the text box).</param>
/// <param name="TownName">A town's short name (the balls that go to it).</param>
/// <param name="GateLines">Two lines a gate: where it leads; gate g of town t at 2 * (2 * t + g).</param>
/// <param name="ShopNames">A building's name by its number.</param>
/// <param name="EnterFormat">"Enter %s".</param>
/// <param name="QuitQuestion">"Quit The Game?".</param>
/// <param name="ExitHint">The exit option's hint.</param>
/// <param name="LoadHint">The load option's hint.</param>
/// <param name="OptionsHint">The options option's hint.</param>
/// <param name="GoToFormat">"Go To %s".</param>
/// <param name="AssembleHint">The hint while no party is assembled.</param>
/// <param name="StartHint">A gate's hint.</param>
/// <param name="SelectFormat">A portrait's hint, "... %s".</param>
/// <param name="PoolFormat">The gold ball's hint, "... %s".</param>
/// <param name="ReviewHint">The sheet ball's hint.</param>
/// <param name="NeedShip">The wharf gate's hint without a ship.</param>
// orig: LoadStrings_ (d6string.c); the strings Deep6Town_ (townhub.c) shows: 8513 to 8518, 8607 to 8612, 8677, 8700, 8750, 8800, 8850
public sealed record TownHubTexts(
    IReadOnlyList<string> TownCall, IReadOnlyList<string> TownName, IReadOnlyList<string> GateLines, IReadOnlyList<string> ShopNames, string EnterFormat,
    string QuitQuestion, string ExitHint, string LoadHint, string OptionsHint, string GoToFormat, string AssembleHint, string StartHint, string SelectFormat,
    string PoolFormat, string ReviewHint, string NeedShip)
{
    private const int Towns = 3, Gates = 12, Shops = 17;
    private const int HubBase = 8500, TownNameBase = 8700, TownCallBase = 8750, GateBase = 8800, ShopBase = 8850;

    /// <summary>The texts from the string table.</summary>
    public static TownHubTexts From(StringTable strings) => new(
        Run(strings, TownCallBase, Towns), Run(strings, TownNameBase, Towns), Run(strings, GateBase, Gates), Run(strings, ShopBase, Shops),
        strings.Text(HubBase + 13), strings.Text(HubBase + 14), strings.Text(HubBase + 15), strings.Text(HubBase + 17), strings.Text(HubBase + 18),
        strings.Text(HubBase + 107), strings.Text(HubBase + 108), strings.Text(HubBase + 109), strings.Text(HubBase + 110), strings.Text(HubBase + 111),
        strings.Text(HubBase + 112), strings.Text(HubBase + 177));

    private static string[] Run(StringTable strings, int first, int count) => [.. Enumerable.Range(first, count).Select(strings.Text)];

    /// <summary>A format with its one name put in (the original's sprintf with one %s).</summary>
    public static string With(string format, string name)
    {
        var at = format.IndexOf("%s", StringComparison.Ordinal);
        return at < 0 ? format : string.Concat(format.AsSpan(0, at), name, format.AsSpan(at + 2));
    }
}
