using WW.Core.Sound;
using WW.Core.Characters;
using WW.Core.Items;

namespace WW.Core.Screens;

/// <summary>The named commands of a town building's screen.</summary>
// new: the field groups of the buildings' loops (Deep6Tavern_, Deep6Yard_, Deep6Hall_) as commands; the argument is the field's value
public enum BuildingCommand
{
    /// <summary>Nothing under the cursor.</summary>
    None = 0,
    /// <summary>A party member's name bar (registered; the building does nothing with it).</summary>
    DragMember = 1,
    /// <summary>A party member's portrait (the argument its place): a click steers it, a right click opens its sheet.</summary>
    Member = 2,
    /// <summary>A ball (the argument its number; its operation is the building's).</summary>
    Ball = 3,
    /// <summary>The step buttons (0 previous, 1 next).</summary>
    StepMember = 4,
    /// <summary>The dialog's skull (it opens the dialog large: the host's).</summary>
    DialogSkull = 5,
    /// <summary>An answer of the guildmaster's question (the argument its value).</summary>
    Answer = 6,
    /// <summary>An item of a buy or bank screen's list (the argument its entry in the list).</summary>
    Item = 7,
    /// <summary>The item list's page arrows (0 back, 1 on).</summary>
    Arrow = 8,
    /// <summary>A portrait of the temple's rites list (the argument its entry, the roster's slot).</summary>
    Patient = 9,
}

/// <summary>
/// A building's screens, by the frame's picture set: the buildings by their game state, their sub screens (the original's loops of their own)
/// after them.
/// </summary>
// orig: PlayDeep6_ (deep6.c); gGameState 5 the town hall, 6 the shipyard, 12 the tavern
// orig: Deep6BuySellYard_ (townyard.c), Deep6Bank_, Deep6WorkBank_ (townhall.c); the sub loops
public enum BuildingScreen
{
    /// <summary>The town hall (<c>gGameState</c> 5).</summary>
    TownHall = 5,
    /// <summary>The shipyard (<c>gGameState</c> 6).</summary>
    Shipyard = 6,
    /// <summary>The tavern (<c>gGameState</c> 12).</summary>
    Tavern = 12,
    /// <summary>The town hall's bank.</summary>
    Bank = 15,
    /// <summary>The shipyard's buy screen.</summary>
    YardBuy = 16,
    /// <summary>The bank's deposit screen.</summary>
    Deposit = 17,
    /// <summary>The bank's withdrawal screen.</summary>
    Withdraw = 18,
    /// <summary>The dojo (<c>gGameState</c> 11).</summary>
    Dojo = 11,
    /// <summary>The pawn shop (<c>gGameState</c> 13).</summary>
    PawnShop = 13,
    /// <summary>The pawn shop's buy and sell screen.</summary>
    PawnTrade = 19,
    /// <summary>The Thieves Guild's menu.</summary>
    PawnGuild = 20,
    /// <summary>The Thieves Guild's specials.</summary>
    PawnSpecials = 21,
    /// <summary>The dojo's buy and sell screen.</summary>
    DojoTrade = 22,
    /// <summary>The Bushi Guild's menu.</summary>
    DojoGuild = 23,
    /// <summary>The Bushi Guild's specials.</summary>
    DojoSpecials = 24,
    /// <summary>The Thieves Guild's role screen.</summary>
    PawnRoles = 25,
    /// <summary>The Thieves Guild's training screen.</summary>
    PawnTraining = 26,
    /// <summary>The Bushi Guild's role screen.</summary>
    DojoRoles = 27,
    /// <summary>The Bushi Guild's training screen.</summary>
    DojoTraining = 28,
    /// <summary>The armory (<c>gGameState</c> 7).</summary>
    Armory = 7,
    /// <summary>The temple (<c>gGameState</c> 8).</summary>
    Temple = 8,
    /// <summary>The magic shop (<c>gGameState</c> 10).</summary>
    MagicShop = 10,
    /// <summary>The armory's buy, sell, repair and identify screen.</summary>
    ArmoryList = 29,
    /// <summary>The Warriors' Guild's menu.</summary>
    ArmoryGuild = 30,
    /// <summary>The Warriors' Guild's specials.</summary>
    ArmorySpecials = 31,
    /// <summary>The Warriors' Guild's role screen.</summary>
    ArmoryRoles = 32,
    /// <summary>The Warriors' Guild's training screen.</summary>
    ArmoryTraining = 33,
    /// <summary>The magic shop's buy, sell, enchant and identify screen.</summary>
    MageList = 34,
    /// <summary>The magic shop's enchantment screen.</summary>
    MageEnchant = 35,
    /// <summary>The Wizards' Guild's menu.</summary>
    MageGuild = 36,
    /// <summary>The Wizards' Guild's specials.</summary>
    MageSpecials = 37,
    /// <summary>The Wizards' Guild's role screen.</summary>
    MageRoles = 38,
    /// <summary>The Wizards' Guild's training screen.</summary>
    MageTraining = 39,
    /// <summary>The temple's bless and uncurse lists.</summary>
    TempleList = 40,
    /// <summary>The temple's blessing screen.</summary>
    TempleBless = 41,
    /// <summary>The temple's rites.</summary>
    TempleRites = 42,
    /// <summary>The Priests' Guild's menu.</summary>
    TempleGuild = 43,
    /// <summary>The Priests' Guild's specials.</summary>
    TempleSpecials = 44,
    /// <summary>The Priests' Guild's role screen.</summary>
    TempleRoles = 45,
    /// <summary>The Priests' Guild's training screen.</summary>
    TempleTraining = 46,
}

/// <summary>A building's ball: its number (the picture set's index) and the operation it runs (<c>gShopOpVal</c>).</summary>
/// <param name="Number">The ball's number (0 to 7).</param>
/// <param name="Operation">Its operation.</param>
/// <param name="Text">Its tag's text (<c>bopstr</c>).</param>
// new: a ball as SetSHOPOPField_'s arguments name it (its picture's index, its op value, its text)
public sealed record BuildingBall(int Number, int Operation, string Text);

/// <summary>Where a building's elements are: a replacement layout implements it; the original's is <see cref="ClassicBuildingLayout"/>.</summary>
// new: the door between a building's rules and their places
public interface IBuildingLayout
{
    /// <summary>
    /// The fields of <paramref name="screen"/>: the party's name bars and portraits, the items of the list shown and its arrows (<paramref name="items"/>,
    /// the entries; null on a screen without a list), the balls, the step buttons, the skull, the answers of the member's list.
    /// </summary>
    /// <remarks><paramref name="portraits"/> are the entries of a list of portraits (the temple's rites), or null.</remarks>
    ScreenLayout Build(BuildingScreen screen, int partyCount, IReadOnlyList<BuildingBall> balls, IReadOnlyList<int>? items, IReadOnlyList<string> answers,
        IReadOnlyList<int>? portraits = null);

    /// <summary>The dialog window, where a click fast-forwards the guildmaster's lines.</summary>
    ScreenArea DialogWindow { get; }
}

/// <summary>What one building's screen does with its balls: its own rules (<see cref="Tavern"/>, <see cref="Shipyard"/>, <see cref="TownHall"/>, their sub screens).</summary>
// new: the per-building half of the buildings' common loop
public interface IBuildingRules
{
    /// <summary>Which screen it is.</summary>
    BuildingScreen Screen { get; }

    /// <summary>The party's fields and the step buttons only sound (a guild's screens keep the member who entered).</summary>
    bool KeepsMember => false;

    /// <summary>The balls registered now, in order.</summary>
    IReadOnlyList<BuildingBall> Balls(TownBuilding building);

    /// <summary>A ball's click: an operation that waits its press returns true (<c>gJumpModule</c>); the others act at once.</summary>
    bool Click(TownBuilding building, int operation);

    /// <summary>A waiting operation acts (its press has shown).</summary>
    void Act(TownBuilding building, int operation);

    /// <summary>The turn's guildmaster frame has run (the script's effects of the last turn's click are in the records): a screen that waits for them looks again.</summary>
    void AfterTalk(TownBuilding building)
    {
    }
}

/// <summary>
/// A building's screen with a list of fields under the view, five to a page with its two arrows (<c>NewITEMREQ_</c>, <c>NewROLEREQ_</c>,
/// <c>NewTRAINREQ_</c>): a click on one acts on its entry.
/// </summary>
// new: the list half of the buy, bank, role and training screens' loops (Deep6BuySellYard_, Deep6WorkBank_, Deep6PAWNGUILDRole_, Deep6PAWNGUILDTrain_)
public interface IListScreen : IBuildingRules
{
    /// <summary>The entries page <paramref name="page"/> shows (each field's argument).</summary>
    IReadOnlyList<int> Shown(int page);

    /// <summary>The last page's number.</summary>
    int LastPage();

    /// <summary>An entry's click: true when the entry went (the page may then be one less); an operation done calls <see cref="TownBuilding.ItemPressed"/>.</summary>
    bool ClickItem(TownBuilding building, int entry);

    /// <summary>Another member is steered, or the sheet closed: the list is made again where it is the member's.</summary>
    void Refresh(TownBuilding building);
}

/// <summary>
/// A building's screen with an item list (<c>NewITEMREQ_</c>): the shipyard's buy screen, the bank's deposit and withdrawal, the shops' trade
/// screens. Its list's present entries are shown five to a page.
/// </summary>
// new: the item half of the buy and bank screens' loops (Deep6BuySellYard_, Deep6WorkBank_)
public interface IItemScreen : IListScreen
{
    /// <summary>The list shown.</summary>
    ShopList Items { get; }

    IReadOnlyList<int> IListScreen.Shown(int page) => Items.Shown(page);

    int IListScreen.LastPage() => Items.LastPage();
}

/// <summary>A building's screen with a list of portraits (the temple's rites): a click on one acts on its entry.</summary>
// new: the portrait half of Deep6TEMPLEMorgue_'s loop (towntmpl.c: the gPicButt fields)
public interface IPortraitScreen : IBuildingRules
{
    /// <summary>The entries shown, in order (each field's argument).</summary>
    IReadOnlyList<int> Portraits { get; }

    /// <summary>An entry's click.</summary>
    void ClickPortrait(TownBuilding building, int entry);
}

/// <summary>What a building opens that is another screen: each ends by calling back.</summary>
// new: the seams of the buildings, by the original callee each stands for
public interface ITownBuildingSeams
{
    /// <summary>The steered member's sheet over the town's party (CHARACTER REVIEW, a portrait's right click).</summary>
    // orig: PCStatusSwitchBox_ (pcstatus.c) with the mode 2
    void Review(int member, Action closed);

    /// <summary>The name of a member's item edited (the enchanted item's, 20 characters, asked again while empty, then raised).</summary>
    // orig: GetEnchantItemName_ (townmage.c): MsgReqInputStrVerify_ over the item's name; then UpperCaseName_
    void NameItem(Fight.InventoryItem item, string title, Action closed) => closed();
}

/// <summary>
/// A town building: the loop the tavern, the shipyard and the town hall share. The guildmaster greets the member steered and answers each
/// ball through its script (<see cref="BuildingTalk"/>); a ball's operation either acts at once or waits its 200 ms press; the party panel steers and opens
/// the member's sheet; the guildmaster's question is answered by its answer lines; input is blocked 500 ms after the guildmaster acts. Only the script's
/// EXIT leaves the building. The drawing, the animation, the tags, the info line's texts and the sounds are the host's.
/// </summary>
// orig: Deep6Tavern_ (towntvrn.c); its prologue and its turn (the same shape as the yard's and the hall's loops)
// orig: Deep6Yard_ (townyard.c), Deep6Hall_, SwapLocalReplyLock_ (townhall.c)
// orig: LPCSTATUSNextButton_, LPCSTATUSPrevButton_ (pcinvent.c); C# TownParty.Step
// tests: TavernTests, the tour's replay
public sealed partial class TownBuilding : IBuildingSeams
{
    /// <summary>How long a ball shows pressed before a waiting operation acts (ms).</summary>
    public const int PressMs = 200;

    /// <summary>The common operations: the review, the gold pooled.</summary>
    public const int Review = 37, Pool = 68;

    private const int None = -1;
    // the building's own screen at the bottom, its sub screens over it (the original's nested loops)
    private readonly Stack<IBuildingRules> _screens = new();
    private readonly IBuildingLayout _layout;
    // a sub screen opened or closed in this turn: the bottom of the turn of the screen under it is put off until the sub screen ends (its loop runs inside)
    private bool _opened;
    private int _closed;
    private readonly ITownBuildingSeams _seams;
    private readonly SoundCues? _sounds;

    /// <summary>A building over the town's party, its guildmaster's talk and its rules.</summary>
    /// <param name="party">The town's party.</param>
    /// <param name="inventory">The items and gold rules (the pool).</param>
    /// <param name="talk">Makes the guildmaster's talk over this building (its EXIT, the rules it asks for).</param>
    /// <param name="rules">The building's own rules.</param>
    /// <param name="layout">Where the elements are.</param>
    /// <param name="seams">The screens it opens.</param>
    /// <param name="sounds">Where the interface sounds go; none for a building without sound.</param>
    // orig: Deep6Tavern_ (towntvrn.c); its prologue: GMInitSpoke_, GMInitGM_, GMGreet_(gConPC), gJumpModule -1
    public TownBuilding(TownParty party, Inventory inventory, Func<IBuildingSeams, BuildingTalk> talk, IBuildingRules rules, IBuildingLayout layout,
        ITownBuildingSeams seams, SoundCues? sounds = null)
    {
        _sounds = sounds;
        Party = party;
        Inventory = inventory;
        _screens.Push(rules);
        _layout = layout;
        _seams = seams;
        Talk = talk(this);
        Talk.Greet(Party.Steered);
    }

    /// <summary>The town's party.</summary>
    public TownParty Party { get; }

    /// <summary>The items and gold rules.</summary>
    public Inventory Inventory { get; }

    /// <summary>The guildmaster's talk.</summary>
    public BuildingTalk Talk { get; }

    /// <summary>The scrollable dialogue history while the skull is held.</summary>
    public DialogDrag Dialog { get; } = new();

    /// <summary>The operation waiting for its ball's press (<c>gJumpModule</c>), -1 none.</summary>
    public int Pending { get; private set; } = None;

    /// <summary>Its time left (<c>gJumpTime</c>).</summary>
    public int PendingLeft { get; private set; }

    /// <summary>The script's EXIT left the building.</summary>
    public bool Left { get; private set; }

    /// <summary>Another screen is open over the building (the sheet): its turns wait for it.</summary>
    public bool Busy { get; private set; }

    /// <summary>The layout as last built, the field pressed a moment ago shown pressed.</summary>
    public ScreenLayout Layout { get => Shown(_built); private set => _built = value; }

    /// <summary>The field the last turn read under the pointer (its number, 1 the first; 0 none).</summary>
    public int LastField { get; private set; }

    /// <summary>What the building asked for that is not ported, by name.</summary>
    public List<string> Asked { get; } = [];

    /// <summary>Called once a turn where the original's screen trace writes the building's line; null in a game.</summary>
    // new: an observer, no work of the original's
    public Action? InputRead { get; set; }

    /// <summary>The member steered (<c>gConPC</c>).</summary>
    public PartyMember Steered => Party.Records[Party.Steered]!;

    /// <summary>The screen shown: the building's own, or the sub screen open over it.</summary>
    public IBuildingRules Rules => _screens.Peek();

    /// <summary>The building's own screen, under any sub screen (read only: its keeper's model is the building's).</summary>
    public BuildingScreen FirstScreen => _screens.Last().Screen;

    /// <summary>The item list's page (the buy and bank screens' local <c>page</c>).</summary>
    public int Page { get; private set; }

    /// <summary>The list's page one back (not before the first): a list screen whose click made the page past its last.</summary>
    // orig: Deep6BuySellGuild_ (townsmit.c); the item's click after BuyItem_: the page less one, not below 0
    public void PageBack() => Page = Page > 0 ? Page - 1 : 0;

    /// <summary>A sub screen opens over the building's (its loop runs inside the operation that opened it), at its first page.</summary>
    // orig: Deep6BuySellYard_ (townyard.c), Deep6Bank_, Deep6WorkBank_ (townhall.c); their prologues: page 0, gJumpModule -1
    public void OpenScreen(IBuildingRules screen)
    {
        _screens.Push(screen);
        _opened = true;
        DefaultLineShown = true;            // the sub screen's loop draws its own default line at its start (no dialog window drawn whole)
        Page = 0;
        Pending = None;
        PendingLeft = 0;
    }

    /// <summary>An operation waits a press's time and then acts (an item's click that opens a screen: <c>gJumpModule</c> set by the list).</summary>
    public void Wait(int operation)
    {
        Pending = operation;
        PendingLeft = PressMs;
    }

    /// <summary>The name of a member's item is asked (the turns wait for it).</summary>
    public void NameItem(Fight.InventoryItem item, string title) => Open(closed => _seams.NameItem(item, title, closed));

    /// <summary>The sub screen shown closes (its DONE): the screen under it goes on after the operation that opened it.</summary>
    public void CloseScreen()
    {
        _screens.Pop();
        _closed++;
        DefaultLineShown = true;            // back in the loop under it, its flag still set by the ball's hover
        Page = 0;
    }

    /// <summary>One turn: the guildmaster's frame, the fields and the pointer read, the block, a waiting operation, then the click's group.</summary>
    // orig: Deep6Tavern_ (towntvrn.c); one pass of its loop
    public void Turn(ScreenPointer pointer, int elapsedMs)
    {
        Talk.Hear(elapsedMs);
        if (Busy || Left)
        {
            return;
        }
        (_opened, _closed, var page) = (false, 0, Page);
        if (Dialog.Active)
        {
            WipeInfoBar();
            Dialog.Move(pointer);
            if (Dialog.Active)
            {
                Talk.Frame(elapsedMs);
            }
            Talk.QueueTurn(elapsedMs);
            return;
        }
        TurnBody(pointer, elapsedMs);
        if (Dialog.Active)
        {
            return;
        }
        Pressing(pointer, page, elapsedMs);
        // the bottom of every turn: the message queue (CheckDialogQueue_, CheckShopMsgQueue_); a turn that opened a sub screen has its bottom when the sub
        // screen ends, after the sub screen's last turn's own
        if (!_opened)
        {
            Talk.QueueTurn(elapsedMs);
        }
        for (var screen = 0; screen < _closed; screen++)
        {
            Talk.QueueTurn(elapsedMs);
        }
    }

    private void TurnBody(ScreenPointer pointer, int elapsedMs)
    {
        if (Busy || Left)
        {
            return;
        }
        // the script's EXIT (gGameState 2) ends the loop at its test: the rest of the turn runs
        Talk.Frame(elapsedMs);
        Rules.AfterTalk(this);
        var answers = Talk.Answers(Party.Steered);
        var rules = Rules;
        var list = rules as IListScreen;
        Layout = _layout.Build(rules.Screen, Party.Count, rules.Balls(this), list?.Shown(Page), answers, (rules as IPortraitScreen)?.Portraits);
        LastField = Layout.FieldAt(pointer.X, pointer.Y);
        var field = Layout.Field(LastField);
        InputRead?.Invoke();
        var onAnswer = field is { Command: (int)BuildingCommand.Answer };
        // new: a click on the dialog window (not on its skull) fast-forwards the lines waiting, through the block (both modes; BuildingTalk.FastForward)
        if (pointer.Clicked && field is not { Command: (int)BuildingCommand.DialogSkull } && _layout.DialogWindow.Holds(pointer.X, pointer.Y))
        {
            Talk.FastForward();
        }
        if (Talk.CheckBlock(onAnswer, Party.Steered, queued: Talk.Queued, elapsedMs) != 0)
        {
            field = null;
        }
        ReadInfoBar(field);
        if (Pending != None)
        {
            if (elapsedMs < PendingLeft)
            {
                PendingLeft -= elapsedMs;
                return;
            }
            var operation = Pending;
            Pending = None;
            PendingLeft = 0;
            rules.Act(this, operation);
            return;
        }
        if (field is null)
        {
            return;
        }
        Carry(pointer, field, rules, list);
    }

    private void Carry(ScreenPointer pointer, ScreenElement field, IBuildingRules rules, IListScreen? list)
    {
        if (field.Command is (int)BuildingCommand.Member or (int)BuildingCommand.StepMember && rules.KeepsMember)
        {
            // orig: Deep6PAWNGUILD_ (townpawn.c); its party and step fields: sfxHandle[22] only, the right button's bit cleared
            if (pointer.Clicked || (pointer.RightClicked && field.Command == (int)BuildingCommand.Member))
            {
                _sounds?.Play(InterfaceSounds.Refuse);
            }
            return;
        }
        switch ((BuildingCommand)field.Command)
        {
            case BuildingCommand.Member when pointer.Clicked:
                // orig: Deep6Tavern_ (towntvrn.c), Deep6Smit_ (townsmit.c) and the other buildings' loops; sfxHandle[43] on a portrait's click
                _sounds?.Play(InterfaceSounds.SelectMember);
                SteerTo(Party.Member(field.Argument));
                break;
            case BuildingCommand.Member when pointer.RightClicked:
                // orig: Deep6Tavern_ (towntvrn.c) and the other buildings' loops; sfxHandle[43] when the portrait right-clicked is another member
                if (Party.Member(field.Argument) != Party.Steered)
                {
                    _sounds?.Play(InterfaceSounds.SelectMember);
                }
                SteerTo(Party.Member(field.Argument));
                Open(closed => _seams.Review(Party.Steered, closed));
                break;
            case BuildingCommand.StepMember when pointer.Clicked:
                // orig: Deep6Tavern_ (towntvrn.c) and the other buildings' loops; sfxHandle[42] on a step button's click
                _sounds?.Play(InterfaceSounds.NextMember);
                SteerTo(Party.Step(Party.Steered, field.Argument == 1));
                break;
            case BuildingCommand.Ball when pointer.Clicked:
                // orig: Deep6Tavern_ (towntvrn.c) and the other buildings' loops; sfxHandle[23] when a ball is pressed
                _sounds?.Play(InterfaceSounds.Click);
                Press(rules.Balls(this).First(b => b.Number == field.Argument).Operation);
                break;
            case BuildingCommand.Item when pointer.Clicked && list is not null:
                // the press's sound is the list's: ItemPressed when its operation was done
                // orig: Deep6BuySellYard_ (townyard.c); the item's click: when the item went and the page is past the last, one page back
                if (list.ClickItem(this, field.Argument) && Page > list.LastPage())
                {
                    Page = Page > 0 ? Page - 1 : 0;
                }
                break;
            case BuildingCommand.Arrow when pointer.Clicked && list is not null:
                // orig: Deep6BuySellYard_ (townyard.c); the arrows: on while the page is before the last, back while it is past the first
                // orig: Deep6BuySellSmit_ (townsmit.c); sfxHandle[23] when the arrow turns the page
                var turned = Page;
                Page = field.Argument == 1 ? Page < list.LastPage() ? Page + 1 : Page : Page > 0 ? Page - 1 : Page;
                if (Page != turned)
                {
                    _sounds?.Play(InterfaceSounds.Click);
                }
                break;
            case BuildingCommand.Patient when pointer.Clicked && rules is IPortraitScreen portraits:
                portraits.ClickPortrait(this, field.Argument);
                break;
            case BuildingCommand.DialogSkull when pointer.Held && pointer.Clicked:
                Dialog.Begin(pointer.Y, trap: false);
                break;
            case BuildingCommand.Answer when pointer.Clicked:
                Talk.Answer(Party.Steered, field.Argument);
                break;
        }
    }

    // a ball's click: the review and the pool are common; the building's rules say whether the rest waits its press
    private void Press(int operation)
    {
        switch (operation)
        {
            case Review:
                // a list screen makes its list again after the sheet (Deep6WorkBank_)
                Open(closed => _seams.Review(Party.Steered, () =>
                {
                    closed();
                    (Rules as IListScreen)?.Refresh(this);
                }));
                break;
            case Pool:
                // orig: PoolPCGold_ (townsmit.c); C#: Inventory.PoolGold
                Inventory.PoolGold(Steered, Inventory.None, Party.Members);
                break;
            default:
                if (Rules.Click(this, operation))
                {
                    Pending = operation;
                    PendingLeft = PressMs;
                }
                break;
        }
    }

    // another member steered: its reply lock goes with it, the guildmaster greets it
    // orig: Deep6Tavern_ (towntvrn.c); the party and step branches: SwapLocalReplyLock_(gConPC, m), gConPC = m, GMGreet_(m) when m is another member
    private void SteerTo(int member)
    {
        if (member == Party.Steered)
        {
            return;
        }
        var from = Party.Steered;
        if (Talk.Replies[from] is { } reply)
        {
            Talk.Replies[member] = reply;
            Talk.Replies[from] = null;
        }
        Party.Steered = member;
        Talk.Greet(member);
        (Rules as IListScreen)?.Refresh(this);
    }

    private void Open(Action<Action> screen)
    {
        Busy = true;
        screen(() => Busy = false);
    }

    /// <inheritdoc/>
    public void Leave() => Left = true;

    void IBuildingSeams.Asked(string what) => Asked.Add(what);
}
