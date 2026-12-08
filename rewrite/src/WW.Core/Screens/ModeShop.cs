using WW.Core.Characters;
using WW.Core.Items;

namespace WW.Core.Screens;

/// <summary>What a list screen of the magic shop, the armory or the temple is for (<c>gSellFlag</c>).</summary>
// orig: Deep6BuySellSmit_ (townsmit.c), Deep6BuySellMage_ (townmage.c), Deep6BuySellTemple_ (towntmpl.c); their edx
public enum ShopMode
{
    /// <summary>The town's stock to buy.</summary>
    Buy = 0,
    /// <summary>The member's pack to sell.</summary>
    Sell = 1,
    /// <summary>The armory's repairs.</summary>
    Repair = 2,
    /// <summary>The identification.</summary>
    Identify = 3,
    /// <summary>The magic shop's enchanting.</summary>
    Enchant = 4,
    /// <summary>The temple's blessing.</summary>
    Bless = 5,
    /// <summary>The temple's uncursing.</summary>
    Uncurse = 6,
}

/// <summary>
/// The list screens of one building: their picture set, the operation of each of the four mode balls (by ball, 0 where none), the balls' texts
/// (the four modes', the review's, the pool's, DONE's), and for an enchanting or blessing building its enchantment screen, that screen's four balls' texts
/// and the naming request's title.
/// </summary>
/// <param name="Screen">The list screen's picture set.</param>
/// <param name="Operations">The operation of balls 0 to 3.</param>
/// <param name="Texts">The texts of balls 0 to 3, the review's, the pool's and DONE's.</param>
/// <param name="EnchantScreen">The enchantment screen's picture set.</param>
/// <param name="EnchantTexts">Its four balls' texts: the mode's, the review's, the pool's, DONE's.</param>
/// <param name="NameTitle">The naming request's title (<c>tshopstr[24]</c>, the temple's <c>[88]</c>).</param>
// orig: SetSMITBUYSELLButtons_ (townsmit.c), SetMAGEBUYSELLButtons_, SetMAGEENCHANTITEMButtons_ (townmage.c)
// orig: SetTEMPLEBUYSELLButtons_, SetTEMPLEBLESSITEMButtons_ (towntmpl.c); C.2
public sealed record ShopListKind(BuildingScreen Screen, IReadOnlyList<int> Operations, IReadOnlyList<string> Texts, BuildingScreen EnchantScreen,
    IReadOnlyList<string> EnchantTexts, string NameTitle)
{
    /// <summary>The balls' operations by mode: buy 3, sell 4, repair 5, identify 7, enchant 61, bless 54, uncurse 73.</summary>
    public static IReadOnlyList<int> ModeOperations { get; } = [3, 4, 5, 7, 61, 54, 73];

    /// <summary>The mode a ball's operation opens, or null.</summary>
    public static ShopMode? ModeOf(int operation) => Array.IndexOf([.. ModeOperations], operation) is var m and >= 0 ? (ShopMode)m : null;

    /// <summary>The ball of a mode.</summary>
    public int BallOf(ShopMode mode) => Array.IndexOf([.. Operations], ModeOperations[(int)mode]);
}

/// <summary>
/// What tells the magic shop and the armory apart: their screens, their guild, the stock file's name, the first stock, the main screen's balls'
/// texts and its guildmaster's buttons, and their list screens.
/// </summary>
/// <param name="Screen">The shop's screen (its game state: 10 the magic shop, 7 the armory).</param>
/// <param name="Guild">Its guild (the Wizards', the Warriors').</param>
/// <param name="FilePrefix">The stock file's name before the town's number (<c>D6MAGE</c>, <c>D6SMIT</c>).</param>
/// <param name="FirstStock">The first stock (<c>gMageInitInv</c>, <c>gSmitInitInv</c>).</param>
/// <param name="Texts">The main screen's eight balls' texts (ball 5 the guild's label when entered), then the guild's labels when it may join, when closed.</param>
/// <param name="Lists">Its list screens.</param>
// orig: Deep6Mage_, SetMAGEButtons_ (townmage.c), Deep6Smit_, SetSMITButtons_ (townsmit.c)
// C.1
public sealed record ModeShopKind(BuildingScreen Screen, GuildKind Guild, string FilePrefix, IReadOnlyList<(short Kind, int Count)> FirstStock,
    IReadOnlyList<string> Texts, ShopListKind Lists);

/// <summary>
/// The magic shop or the armory: eight balls; the four mode balls (buy, sell, and the magic shop's enchant and identify or the armory's repair
/// and identify) tell the guildmaster their number and open their list screen after the press; the guild's ball joins and enters the guild; the exit
/// through the guildmaster's script. Its stock has its own file, made on the first visit.
/// </summary>
/// <param name="kind">Which shop.</param>
/// <param name="town">The town (<c>gMageNum</c>, <c>gSmitNum</c>).</param>
/// <param name="stock">The shops' lists.</param>
/// <param name="files">The stock's file.</param>
/// <param name="trade">The trade's rules.</param>
// orig: Deep6Mage_, LoadMageInventory_, SaveMageInventory_, CreateMageInventory_ (townmage.c)
// orig: Deep6Smit_, CreateSmitInventory_ (townsmit.c); C.1
// tests: ModeShopTests
public sealed class ModeShop(ModeShopKind kind, int town, ShopStock stock, IShopFiles files, ShopTrade trade) : IBuildingRules
{
    /// <summary>The shop's own operations: the guild, the exit.</summary>
    public const int Guild = GuildDoor.Operation, Exit = 20;

    // the guildmaster's buttons: the four mode balls tell their number (0 to 3), the guild entered 4, the exit 5
    private const int GuildButton = 4, ExitButton = 5, GuildBall = 5;

    /// <inheritdoc/>
    public BuildingScreen Screen => kind.Screen;

    /// <summary>The town's stock (<c>gSmitInfo[gTownNumber]</c>).</summary>
    public ShopList Stock => stock.List[town];

    /// <summary>The stock's file's name.</summary>
    public string FileName => TownStockFile.Name(kind.FilePrefix, town);

    /// <summary>The shop opens: its stock made, then read from its file.</summary>
    // orig: LoadMageInventory_ (townmage.c); after GMInitGM_
    public void Open() => TownStockFile.Open(Stock, kind.FirstStock, files, FileName);

    /// <summary>The shop closes: its stock written to its file.</summary>
    // orig: SaveMageInventory_ (townmage.c); the loop's epilogue, before GMDoneGM_
    // orig: SaveSmitInventory_ (townsmit.c); the armory's the same
    public void Close() => files.Save(FileName, Stock);

    /// <inheritdoc/>
    // orig: SetMAGEButtons_ (townmage.c), SetSMITButtons_ (townsmit.c); the four mode balls; the review; the guild; the pool; the exit
    public IReadOnlyList<BuildingBall> Balls(TownBuilding building)
    {
        var balls = new List<BuildingBall>();
        for (var b = 0; b < kind.Lists.Operations.Count; b++)
        {
            balls.Add(new(b, kind.Lists.Operations[b], kind.Texts[b]));
        }
        var label = GuildDoor.Label(building, trade.Training(building), kind.Guild.Guild, [kind.Texts[GuildBall], kind.Texts[8], kind.Texts[9]]);
        balls.AddRange([new(4, TownBuilding.Review, kind.Texts[4]), new(GuildBall, Guild, label), new(6, TownBuilding.Pool, kind.Texts[6]), new(7, Exit, kind.Texts[7])]);
        return balls;
    }

    /// <inheritdoc/>
    // orig: Deep6Mage_ (townmage.c); its ball click: a mode ball tells the guildmaster its number and waits; 56 the guild (its 4); 20 its 5
    public bool Click(TownBuilding building, int operation)
    {
        var member = building.Party.Steered;
        var ball = Array.IndexOf([.. kind.Lists.Operations], operation);
        if (ball >= 0)
        {
            building.Talk.Button(member, ball);
            return true;
        }
        switch (operation)
        {
            case Guild:
                return GuildDoor.Click(building, trade.Training(building), kind.Guild.Guild, GuildButton);
            case Exit:
                building.Talk.Button(member, ExitButton);
                break;
        }
        return false;
    }

    /// <inheritdoc/>
    // orig: Deep6Mage_ (townmage.c); the timer's end: a mode's Deep6BuySellMage_(gMageNum, mode), 56 Deep6MAGEGUILD_
    public void Act(TownBuilding building, int operation)
    {
        if (ShopListKind.ModeOf(operation) is { } mode)
        {
            building.OpenScreen(new ShopListScreen(kind.Lists, mode, Stock, stock, trade, building));
        }
        else if (operation == Guild)
        {
            building.OpenScreen(new GuildMenuScreen(kind.Guild, town, stock, trade));
        }
    }
}

/// <summary>
/// A list screen of the magic shop, the armory or the temple, by its mode: the town's stock to buy, or a list of the steered member's items (to
/// sell, repair, identify, enchant, bless or uncurse) made at its opening, after a sale, for each member steered and after the sheet. A sale, a repair and
/// an identification act at once; an enchanting, a blessing or an uncursing waits a press's time, then opens the enchantment screen or uncurses. DONE back.
/// </summary>
// orig: Deep6BuySellSmit_, SmitFetchPCInventory_ (townsmit.c), Deep6BuySellMage_
// orig: MageFetchPCInventory_ (townmage.c)
// orig: Deep6BuySellTemple_, TempleFetchPCInventory_ (towntmpl.c); C.2 (no list made again after a repair,
// an identification or the enchantment screen)
public sealed class ShopListScreen : IItemScreen
{
    /// <summary>The screen's operations: DONE, and the wait of an enchanting or a blessing (<c>gJumpModule</c> 0x3E; the uncursing's is 0x49).</summary>
    public const int Done = 1, ItemChosen = 0x3E;

    // the temple's uncurse waits on its own module: Deep6BuySellTemple_ sets gJumpModule 0x49 for a cursed item chosen (0x3E is the blessing's)
    // orig: Deep6BuySellTemple_ (towntmpl.c); its timer's end: 0x49 runs Deep6TEMPLEUNCURSEItem_
    private const int UncurseChosen = 0x49;

    private readonly ShopListKind _kind;
    private readonly ShopList _town;
    private readonly ShopStock _stock;
    private readonly ShopTrade _trade;
    // the item chosen to enchant, bless or uncurse (gEnchantItemSlot), -1 none
    private int _chosen = -1;

    /// <summary>The list screen of <paramref name="mode"/> over the town's stock and the shops' lists.</summary>
    // orig: Deep6BuySellMage_ (townmage.c); its prologue: the mode's ball glows, gSellFlag the mode, the list fetched, page 0
    public ShopListScreen(ShopListKind kind, ShopMode mode, ShopList town, ShopStock stock, ShopTrade trade, TownBuilding building)
    {
        (_kind, Mode, _town, _stock, _trade) = (kind, mode, town, stock, trade);
        Refresh(building);
    }

    /// <summary>The screen's mode.</summary>
    public ShopMode Mode { get; }

    /// <inheritdoc/>
    public BuildingScreen Screen => _kind.Screen;

    /// <inheritdoc/>
    public ShopList Items => Mode == ShopMode.Buy ? _town : _stock.List[ShopStock.Scratch];

    /// <inheritdoc/>
    // orig: SetMAGEBUYSELLButtons_ (townmage.c); the mode's ball only; then the review (4); the pool (6); DONE (7)
    public IReadOnlyList<BuildingBall> Balls(TownBuilding building)
    {
        var ball = _kind.BallOf(Mode);
        return [new(ball, _kind.Operations[ball], _kind.Texts[ball]), new(4, TownBuilding.Review, _kind.Texts[4]), new(6, TownBuilding.Pool, _kind.Texts[5]),
            new(7, Done, _kind.Texts[6])];
    }

    /// <inheritdoc/>
    public bool Click(TownBuilding building, int operation) => operation == Done;

    /// <inheritdoc/>
    // orig: Deep6BuySellMage_ (townmage.c); the timer's end: 1 the screen closes; 0x3E Deep6MAGEENCHANTItem_ (the temple's Deep6TEMPLEBLESSItem_ or
    // Deep6TEMPLEUNCURSEItem_) for the item chosen, then no item chosen
    public void Act(TownBuilding building, int operation)
    {
        if (operation == Done)
        {
            building.CloseScreen();
            return;
        }
        if (operation != (Mode == ShopMode.Uncurse ? UncurseChosen : ItemChosen) || _chosen < 0)
        {
            return;
        }
        var slot = _chosen;
        _chosen = -1;
        if (Mode == ShopMode.Uncurse)
        {
            var member = building.Party.Steered;
            ShopServices.Uncurse(building.Steered, slot, _trade.Prices, building.Inventory, _trade.Equipment, n => building.Talk.Button(member, n));
            return;
        }
        building.OpenScreen(new EnchantScreen(_kind, (int)Mode, slot, _trade, building));
    }

    /// <inheritdoc/>
    // orig: Deep6BuySellSmit_ (townsmit.c); the item's click by gSellFlag: BuyItem_, SellItem_ (the list made again), RepairItem_, IdentifyItem_;
    // Deep6BuySellMage_'s 4 and Deep6BuySellTemple_'s 5 and 6: an item the member may enchant (ICanEnchant_ above 0) or any item chosen, and the wait
    public bool ClickItem(TownBuilding building, int entry)
    {
        var member = building.Party.Steered;
        var pc = building.Steered;
        void Button(int n) => building.Talk.Button(member, n);
        void ItemButton(int n, int k) => building.Talk.ItemButton(member, n, k);
        var slots = _stock.Slots;
        switch (Mode)
        {
            case ShopMode.Buy:
                return building.ItemPressed(_trade.Buying.Buy(_town, entry, building));
            case ShopMode.Sell:
                var sold = ShopSelling.Sell(Items, slots, entry, _town, pc, _trade.Prices, _trade.Kinds, building.Inventory, ItemButton);
                Refresh(building);
                return building.ItemPressed(sold);
            case ShopMode.Repair:
                return building.ItemPressed(ShopServices.Repair(Items, slots, entry, pc, _trade.Prices, _trade.Kinds, building.Inventory, Button, ItemButton));
            case ShopMode.Identify:
                return building.ItemPressed(ShopServices.Identify(Items, slots, entry, pc, _trade.Prices, building.Inventory, Button, ItemButton));
            case ShopMode.Enchant or ShopMode.Bless:
                if (Items.Ids[entry] > 0 && _trade.Enchanting.MayEnchant(pc, Items.Ids[entry], slots[entry], (int)Mode) > 0)
                {
                    building.ItemPressed();
                    Choose(building, slots[entry]);
                }
                return false;
            case ShopMode.Uncurse:
                if (Items.Ids[entry] > 0 && pc.Items[slots[entry]].Id != 0)
                {
                    building.ItemPressed();
                    Choose(building, slots[entry]);
                }
                return false;
        }
        return false;
    }

    // the item chosen and the wait (gJumpModule 0x3E, 200 ms)
    private void Choose(TownBuilding building, int slot)
    {
        _chosen = slot;
        building.Wait(Mode == ShopMode.Uncurse ? UncurseChosen : ItemChosen);
    }

    /// <inheritdoc/>
    // orig: SmitFetchPCInventory_ (townsmit.c), MageFetchPCInventory_ (townmage.c), TempleFetchPCInventory_ (towntmpl.c)
    public void Refresh(TownBuilding building)
    {
        var (pc, list, slots, kinds) = (building.Steered, _stock.List[ShopStock.Scratch], _stock.Slots, _trade.Kinds);
        switch (Mode)
        {
            case ShopMode.Sell:
                ShopSelling.PackToList(pc, list, slots, kinds);
                break;
            case ShopMode.Repair:
                ShopServices.RepairList(pc, list, slots, kinds);
                break;
            case ShopMode.Identify:
                ShopServices.IdentifyList(pc, list, slots, kinds);
                break;
            case ShopMode.Enchant or ShopMode.Bless:
                ShopServices.EnchantList(pc, list, slots, kinds, _trade.Enchanting, (int)Mode);
                break;
            case ShopMode.Uncurse:
                ShopServices.UncurseList(pc, list, slots);
                break;
        }
    }
}

/// <summary>
/// The enchantment screen of the magic shop (mode 4) or the temple's blessing (mode 5): the enchantments the member may add to the item chosen,
/// five to a page; one bought is laid and the item is named (a request); the offers made again, the screen closes by itself after a press's time when
/// none is left or the member may add no more. DONE back to the list.
/// </summary>
// orig: Deep6MAGEENCHANTItem_, MAGEENCHANTITEMReq_, GetEnchantItemName_ (townmage.c)
// orig: Deep6TEMPLEBLESSItem_ (towntmpl.c), NewENCHANTREQ_ (townsmit.c); B.3
public sealed class EnchantScreen : IListScreen
{
    /// <summary>The screen's operations: DONE (also the wait when it closes by itself).</summary>
    public const int Done = 1;

    private readonly ShopListKind _kind;
    private readonly ShopTrade _trade;

    /// <summary>The enchantment screen of <paramref name="mode"/> for the item in <paramref name="slot"/> of the member steered.</summary>
    public EnchantScreen(ShopListKind kind, int mode, int slot, ShopTrade trade, TownBuilding building)
    {
        (_kind, Mode, Slot, _trade) = (kind, mode, slot, trade);
        Refresh(building);
    }

    /// <summary>The mode: 4 enchanting, 5 blessing.</summary>
    public int Mode { get; }

    /// <summary>The item's slot (<c>gEnchantItemSlot</c>).</summary>
    public int Slot { get; }

    /// <summary>The enchantments offered (<c>itemEnchantType</c>).</summary>
    public IReadOnlyList<int> Offers { get; private set; } = [];

    /// <inheritdoc/>
    public BuildingScreen Screen => _kind.EnchantScreen;

    /// <inheritdoc/>
    // orig: Deep6MAGEENCHANTItem_ (townmage.c); its party and step fields only sound (no GMGreet_)
    public bool KeepsMember => true;

    /// <inheritdoc/>
    // orig: SetMAGEENCHANTITEMButtons_ (townmage.c); the mode's ball (the list's); the review (4); the pool (6); DONE (7)
    public IReadOnlyList<BuildingBall> Balls(TownBuilding building)
    {
        var ball = _kind.BallOf((ShopMode)Mode);
        return [new(ball, _kind.Operations[ball], _kind.EnchantTexts[0]), new(4, TownBuilding.Review, _kind.EnchantTexts[1]),
            new(6, TownBuilding.Pool, _kind.EnchantTexts[2]), new(7, Done, _kind.EnchantTexts[3])];
    }

    /// <inheritdoc/>
    public bool Click(TownBuilding building, int operation) => operation == Done;

    /// <inheritdoc/>
    public void Act(TownBuilding building, int operation)
    {
        if (operation == Done)
        {
            building.CloseScreen();
        }
    }

    /// <inheritdoc/>
    // orig: NewENCHANTREQ_ (townsmit.c); offers 5p to 5p + 4
    public IReadOnlyList<int> Shown(int page) => [.. Enumerable.Range(0, Offers.Count).Skip(page * PerPage).Take(PerPage)];

    /// <inheritdoc/>
    public int LastPage() => (Offers.Count - 1) / PerPage;

    /// <inheritdoc/>
    // orig: Deep6MAGEENCHANTItem_ (townmage.c); the item's click: BlessEnchantItem_; bought: the naming (GetEnchantItemName_); then the offers again,
    // and gJumpModule 1 when none is left or ICanEnchant_ is not above 0
    public bool ClickItem(TownBuilding building, int entry)
    {
        if (entry >= Offers.Count)
        {
            return false;
        }
        var member = building.Party.Steered;
        var pc = building.Steered;
        if (_trade.Enchanting.Buy(pc, Slot, Offers[entry], Mode, building.Inventory, n => building.Talk.Button(member, n)))
        {
            building.ItemPressed();
            building.NameItem(pc.Items[Slot], _kind.NameTitle);
        }
        Refresh(building);
        if (Offers.Count == 0 || _trade.Enchanting.MayEnchant(pc, pc.Items[Slot].Id, Slot, Mode) <= 0)
        {
            building.Wait(Done);
        }
        return false;
    }

    /// <inheritdoc/>
    // orig: GetItemEnchantFlags_ (townmage.c) in MAGEENCHANTITEMReq_
    public void Refresh(TownBuilding building) =>
        Offers = _trade.Enchanting.Offers(building.Steered, building.Steered.Items[Slot].Id, Slot, Mode);

    private const int PerPage = 5;
}
