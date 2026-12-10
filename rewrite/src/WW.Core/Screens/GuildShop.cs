using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Items;

namespace WW.Core.Screens;

/// <summary>
/// A guild of a town building: its number, its menu's, specials', role and training screens, and their balls' texts. The five guilds (the
/// Warriors' in the armory, the Wizards' in the magic shop, the Priests' in the temple, the Thieves' in the pawn shop, the Bushi in the dojo) run the same
/// screens with these values.
/// </summary>
/// <param name="Guild">The guild's number (<see cref="Training.Smith"/> ... <see cref="Training.Dojo"/>), its rank's byte.</param>
/// <param name="Menu">Its menu.</param>
/// <param name="Specials">Its specials shop.</param>
/// <param name="Roles">Its role screen.</param>
/// <param name="Training">Its training screen.</param>
/// <param name="Texts">The balls' texts: the menu's seven, the specials shop's four, the role screen's four, the training screen's four.</param>
// orig: Deep6PAWNGUILD_ (townpawn.c), Deep6DOJOGUILD_ (towndojo.c), Deep6MAGEGUILD_ (townmage.c)
// orig: Deep6TEMPLEGUILD_ (towntmpl.c), Deep6SMITGUILD_ (townsmit.c)
// the same code with these values
public sealed record GuildKind(int Guild, BuildingScreen Menu, BuildingScreen Specials, BuildingScreen Roles, BuildingScreen Training, IReadOnlyList<string> Texts)
{
    /// <summary>The role screen's four balls' texts.</summary>
    public IReadOnlyList<string> RoleTexts => [.. Texts.Skip(11).Take(4)];

    /// <summary>The training screen's four balls' texts.</summary>
    public IReadOnlyList<string> TrainingTexts => [.. Texts.Skip(15).Take(4)];
}

/// <summary>
/// What tells the pawn shop and the dojo apart: their screens, the guild of each (the Thieves Guild, the Bushi Guild), the stock file's name,
/// the first stock, the balls' texts.
/// </summary>
/// <param name="Screen">The shop's screen (its game state).</param>
/// <param name="TradeScreen">Its buy and sell screen.</param>
/// <param name="Guild">Its guild.</param>
/// <param name="FilePrefix">The stock file's name before the town's number (<c>D6PAWN</c>, <c>D6DOJO</c>).</param>
/// <param name="FirstStock">The first stock (<c>gPawnInitInv</c>, <c>gDojoInitInv</c>): kinds and counts.</param>
/// <param name="Texts">The balls' texts: the shop's five and its guild ball's three labels (entered, may join, closed), the trade screen's five.</param>
// orig: Deep6Pawn_ (townpawn.c), Deep6BushiDojo_ (towndojo.c); C (the same code with these values)
public sealed record GuildShopKind(BuildingScreen Screen, BuildingScreen TradeScreen, GuildKind Guild, string FilePrefix,
    IReadOnlyList<(short Kind, int Count)> FirstStock, IReadOnlyList<string> Texts);

/// <summary>
/// A town shop's stock file (the pawn shop's, the dojo's, the magic shop's, the armory's): the stock made from the first stock, every entry
/// not identified, then read from its file (written first when there is none) at the shop's opening; written at its closing.
/// </summary>
// orig: LoadPawnInventory_, MakePawnInventoryFileName_ (townpawn.c), LoadMageInventory_ (townmage.c); the same code with
// the names D6PAWN, D6DOJO, D6MAGE, D6SMIT
public static class TownStockFile
{
    /// <summary>The stock's file's name: the prefix and the town's number, <c>sprintf("D6PAWN%02d.DAT", n)</c>.</summary>
    // orig: MakeSmitInventoryFileName_ (townsmit.c), MakeMageInventoryFileName_ (townmage.c)
    // orig: MakeDojoInventoryFileName_ (towndojo.c)
    public static string Name(string prefix, int town) => $"{prefix}{town:00}.DAT";

    /// <summary>The shop opens: its stock made, every entry not identified, then read from its file (written first when there is none).</summary>
    // orig: LoadPawnInventory_ (townpawn.c); after GMInitGM_
    // orig: LoadSmitInventory_ (townsmit.c); the same for the armory's D6SMITnn.DAT
    public static void Open(ShopList stock, IReadOnlyList<(short Kind, int Count)> first, IShopFiles files, string name)
    {
        Shipyard.Create(stock, first);
        Array.Fill(stock.Identified, (short)-1);
        if (!files.Load(name, stock))
        {
            files.Save(name, stock);
        }
    }

    /// <summary>
    /// An item a member drops in the town goes into the town's armory: its stock read, the item's kind added, the stock written; an empty, unique, priceless or
    /// gold item does not. True when it went.
    /// </summary>
    // orig: PutItemInSmitInventory_ (townsmit.c); as the original behaves: LoadSmitInventory_, AddItemToSmitInventory_, SaveSmitInventory_ of gTownNumber;
    // ReplenishSmitInventory_ after it is empty
    public static bool Dropped(InventoryItem item, IReadOnlyList<ItemKind> kinds, ShopList stock, IReadOnlyList<(short Kind, int Count)> first, IShopFiles files,
        string name, RuleSets.GameRules? rules = null)
    {
        if (item.Id == 0 || (item.Flags & InventoryItem.Unique) != 0 || kinds[item.Id].Price <= 0 || kinds[item.Id].Category == ItemKind.Gold)
        {
            return false;
        }
        Open(stock, first, files, name);
        ShopSelling.Stock(stock, item.Id, (short)(item.Flags & ItemUse.Invoked), rules);
        files.Save(name, stock);
        return true;
    }
}

/// <summary>
/// A building's guild ball: its label by the steered member's rank (unsigned: entered, may join, closed), and its click: a member who may
/// join joins first when its rank is 0 (a poor member's 900 a second time), then a member of the guild has the guildmaster's button and waits its press.
/// </summary>
// orig: SetPAWNButtons_, Deep6Pawn_ (townpawn.c); the magic shop's, the temple's and the armory's the same
// with their own buttons
public static class GuildDoor
{
    /// <summary>The guild's operation.</summary>
    public const int Operation = 56;

    private const int NoGold = 900;

    /// <summary>The guild ball's label of <paramref name="labels"/> (entered, may join, closed).</summary>
    public static string Label(TownBuilding building, Training training, int guild, IReadOnlyList<string> labels) =>
        building.Steered.GuildRanks[guild] > 0 ? labels[0] : training.MayJoin(building.Party.Steered, guild) ? labels[1] : labels[2];

    /// <summary>The guild ball's click: true when the member is of the guild and waits the press (<paramref name="entered"/> told).</summary>
    public static bool Click(TownBuilding building, Training training, int guild, int entered)
    {
        var member = building.Party.Steered;
        if (!training.MayJoin(member, guild))
        {
            return false;
        }
        if (building.Steered.GuildRanks[guild] == 0 && !training.Join(member, guild))
        {
            building.Talk.Button(member, NoGold);
        }
        if (building.Steered.GuildRanks[guild] > 0)
        {
            building.Talk.Button(member, entered);
            return true;
        }
        return false;
    }
}

/// <summary>A guild's special item (<c>_gGuildItemData</c>, 5 dwords each): the kind, the guild, the town (-1 any), the rank column (never read) and the bit.</summary>
/// <param name="Kind">The item's kind.</param>
/// <param name="Guild">The guild's number.</param>
/// <param name="Town">The town, -1 any.</param>
/// <param name="Bit">The member's bit marking it bought, 0 none.</param>
// orig: _gGuildItemData (townsmit.c)
public readonly record struct GuildSpecial(short Kind, int Guild, int Town, int Bit);

/// <summary>
/// The pawn shop or the dojo: its stock to buy and the member's pack to sell (a file of its own, made on the first visit), its guild to join
/// for 500 gold and to enter, the exit through the guildmaster's script. The guild's menu offers its roles, its training, its special items and its quests.
/// </summary>
/// <param name="kind">Which shop.</param>
/// <param name="town">The town (<c>gPawnNum</c>, <c>gDojoNum</c>).</param>
/// <param name="stock">The shops' lists.</param>
/// <param name="files">The stock's file.</param>
/// <param name="trade">The trade's rules.</param>
// orig: Deep6Pawn_, SetPAWNButtons_, LoadPawnInventory_, SavePawnInventory_
// orig: CreatePawnInventory_ (townpawn.c)
// orig: Deep6BushiDojo_, SetDOJOButtons_, LoadDojoInventory_, SaveDojoInventory_
// orig: CreateDojoInventory_ (towndojo.c)
// tests: GuildShopTests
public sealed class GuildShop(GuildShopKind kind, int town, ShopStock stock, IShopFiles files, ShopTrade trade) : IBuildingRules
{
    /// <summary>The shop's operations: buy, sell, the guild, the exit.</summary>
    public const int Buy = 3, Sell = 4, Guild = GuildDoor.Operation, Exit = 20;

    // the guildmaster's buttons: the buy screen, the sell screen, the guild entered, the exit
    private const int BuyButton = 0, SellButton = 1, GuildButton = 2, ExitButton = 3;

    /// <inheritdoc/>
    public BuildingScreen Screen => kind.Screen;

    /// <summary>The town's stock (<c>gSmitInfo[gTownNumber]</c>).</summary>
    public ShopList Stock => stock.List[town];

    /// <summary>The stock's file's name.</summary>
    // orig: MakePawnInventoryFileName_ (townpawn.c): sprintf("D6PAWN%02d.DAT", n); the dojo's "D6DOJO%02d.DAT"
    public string FileName => TownStockFile.Name(kind.FilePrefix, town);

    /// <summary>The shop opens: its stock made, then read from its file (<see cref="TownStockFile.Open"/>).</summary>
    // orig: LoadPawnInventory_ (townpawn.c); after GMInitGM_
    public void Open() => TownStockFile.Open(Stock, kind.FirstStock, files, FileName);

    /// <summary>The shop closes: its stock written to its file.</summary>
    // orig: SavePawnInventory_ (townpawn.c); the loop's epilogue, before GMDoneGM_
    public void Close() => files.Save(FileName, Stock);

    /// <inheritdoc/>
    // orig: SetPAWNButtons_ (townpawn.c): the six balls; the guild ball's label by the steered member's rank (unsigned) and whether it may join
    public IReadOnlyList<BuildingBall> Balls(TownBuilding building)
    {
        var label = GuildDoor.Label(building, trade.Training(building), kind.Guild.Guild, [.. kind.Texts.Skip(5).Take(3)]);
        return [new(0, Buy, kind.Texts[0]), new(1, Sell, kind.Texts[1]), new(2, TownBuilding.Review, kind.Texts[2]), new(3, Guild, label),
            new(4, TownBuilding.Pool, kind.Texts[3]), new(5, Exit, kind.Texts[4])];
    }

    /// <inheritdoc/>
    // orig: Deep6Pawn_ (townpawn.c); its ball click: 3 and 4 tell the guildmaster (0, 1) and wait; 56 for a member who may join:
    // joined first when its rank is 0 (a poor member's 900 a second time), then for a member of the guild the guildmaster's 2 and a wait; 20 its 3
    public bool Click(TownBuilding building, int operation)
    {
        var member = building.Party.Steered;
        switch (operation)
        {
            case Buy:
                building.Talk.Button(member, BuyButton);
                return true;
            case Sell:
                building.Talk.Button(member, SellButton);
                return true;
            case Guild:
                return GuildDoor.Click(building, trade.Training(building), kind.Guild.Guild, GuildButton);
            case Exit:
                building.Talk.Button(member, ExitButton);
                break;
        }
        return false;
    }

    /// <inheritdoc/>
    // orig: Deep6Pawn_ (townpawn.c); the timer's end: 3 Deep6BuySellPawn_(n, 0), 4 Deep6BuySellPawn_(n, 1), 56 Deep6PAWNGUILD_
    public void Act(TownBuilding building, int operation)
    {
        switch (operation)
        {
            case Buy or Sell:
                building.OpenScreen(new ShopTradeScreen(kind, operation == Sell, Stock, stock, trade, building));
                break;
            case Guild:
                building.OpenScreen(new GuildMenuScreen(kind.Guild, town, stock, trade));
                break;
        }
    }
}

/// <summary>
/// The rules the shops' screens share: the prices, the buying, the item kinds, the pack's rules, and the guilds' training and specials.
/// </summary>
/// <param name="Prices">The prices.</param>
/// <param name="Buying">The buying.</param>
/// <param name="Kinds">The item kinds.</param>
/// <param name="Equipment">The use rules (a special's restriction).</param>
/// <param name="Specials">The guilds' special items.</param>
/// <param name="Training">Makes the guilds' rules over the building's party (the join, who may join).</param>
// new: the shops' shared rules in one place
public sealed record ShopTrade(ShopPrices Prices, ShopBuying Buying, IReadOnlyList<ItemKind> Kinds, Equipment Equipment, IReadOnlyList<GuildSpecial> Specials,
    Func<TownBuilding, Training> Training)
{
    /// <summary>The magic shop's enchanting and the temple's blessing.</summary>
    public required Enchanting Enchanting { get; init; }
}

/// <summary>
/// The pawn shop's or the dojo's buy or sell screen: the town's stock to buy, or the steered member's pack to sell (made again after each sale,
/// for each member steered and after the sheet); its DONE back to the shop.
/// </summary>
// orig: Deep6BuySellPawn_, SetPAWNBUYSELLButtons_, BuySellPawnReq_ (townpawn.c)
// orig: Deep6BuySellDojo_, BuySellDojoReq_ (towndojo.c); the pawn's code but its sell line (8640, TownInfoLines)
public sealed class ShopTradeScreen : IItemScreen
{
    /// <summary>The screen's operations: the buy ball, the sell ball (they only glow), DONE.</summary>
    public const int BuyBall = 3, SellBall = 4, Done = 1;

    private readonly GuildShopKind _kind;
    private readonly bool _sell;
    private readonly ShopList _town;
    private readonly ShopStock _stock;
    private readonly ShopTrade _trade;

    /// <summary>The buy screen (<paramref name="sell"/> false) over the town's stock, or the sell screen over the steered member's pack.</summary>
    public ShopTradeScreen(GuildShopKind kind, bool sell, ShopList town, ShopStock stock, ShopTrade trade, TownBuilding building)
    {
        (_kind, _sell, _town, _stock, _trade) = (kind, sell, town, stock, trade);
        Refresh(building);
    }

    /// <inheritdoc/>
    public BuildingScreen Screen => _kind.TradeScreen;

    /// <inheritdoc/>
    public ShopList Items => _sell ? _stock.List[ShopStock.Scratch] : _town;

    /// <inheritdoc/>
    // orig: SetPAWNBUYSELLButtons_ (townpawn.c); the mode's ball only, then the review, the pool and the done ball
    public IReadOnlyList<BuildingBall> Balls(TownBuilding building) =>
    [
        _sell ? new(1, SellBall, _kind.Texts[9]) : new(0, BuyBall, _kind.Texts[8]), new(2, TownBuilding.Review, _kind.Texts[10]),
        new(4, TownBuilding.Pool, _kind.Texts[11]), new(5, Done, _kind.Texts[12]),
    ];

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
    // orig: Deep6BuySellPawn_ (townpawn.c); the item's click: BuyItem_ on the town's list, or SellItem_ on list 3 and the sell list made again
    public bool ClickItem(TownBuilding building, int entry)
    {
        if (!_sell)
        {
            return building.ItemPressed(_trade.Buying.Buy(_town, entry, building));
        }
        var member = building.Party.Steered;
        var sold = ShopSelling.Sell(Items, _stock.Slots, entry, _town, building.Steered, _trade.Prices, _trade.Kinds, building.Inventory,
            (n, k) => building.Talk.ItemButton(member, n, k));
        Refresh(building);
        return building.ItemPressed(sold);
    }

    /// <inheritdoc/>
    public void Refresh(TownBuilding building)
    {
        if (_sell)
        {
            ShopSelling.PackToList(building.Steered, Items, _stock.Slots, _trade.Kinds);
        }
    }
}

/// <summary>
/// A guild's menu in the pawn shop or the dojo: its role and training screens, its quests through the guildmaster's script, its
/// special items' shop, and its way back; the member who entered stays steered.
/// </summary>
// orig: Deep6PAWNGUILD_, SetPAWNGUILDButtons_, PAWNGUILDReq_, LoadPAWNGUILDButtons_ (townpawn.c)
// orig: Deep6DOJOGUILD_, DOJOGUILDReq_, LoadDOJOGUILDButtons_ (towndojo.c)
// orig: MAGEGUILDReq_, LoadMAGEGUILDButtons_ (townmage.c)
// orig: TEMPLEGUILDReq_, LoadTEMPLEGUILDButtons_, SetTEMPLEGUILDButtons_ (towntmpl.c)
// orig: SMITGUILDReq_, LoadSMITGUILDButtons_, SetSMITGUILDButtons_ (townsmit.c)
// orig: Deep6GUILDSpecial_, CreateGuildSpecials_ (townsmit.c)
public sealed class GuildMenuScreen(GuildKind kind, int town, ShopStock stock, ShopTrade trade) : IBuildingRules
{
    /// <summary>The menu's operations: the roles, the training, the quests, the specials, the way back.</summary>
    public const int Roles = 57, Train = 58, Quests = 59, Specials = 60, Done = 1;

    // the guildmaster's buttons: the quests, the specials offered, none to offer
    private const int QuestButton = 820, SpecialsButton = 821, NoSpecials = 822;

    /// <inheritdoc/>
    public BuildingScreen Screen => kind.Menu;

    /// <inheritdoc/>
    public bool KeepsMember => true;

    /// <inheritdoc/>
    // orig: SetPAWNGUILDButtons_ (townpawn.c): the seven balls
    public IReadOnlyList<BuildingBall> Balls(TownBuilding building) =>
    [
        new(0, Roles, kind.Texts[0]), new(1, Train, kind.Texts[1]), new(2, Quests, kind.Texts[2]), new(3, Specials, kind.Texts[3]),
        new(4, TownBuilding.Review, kind.Texts[4]), new(5, TownBuilding.Pool, kind.Texts[5]), new(6, Done, kind.Texts[6]),
    ];

    /// <inheritdoc/>
    public bool Click(TownBuilding building, int operation) => operation is Roles or Train or Quests or Specials or Done;

    /// <inheritdoc/>
    // orig: Deep6PAWNGUILD_ (townpawn.c); the timer's end: 57 Deep6PAWNGUILDRole_, 58 Deep6PAWNGUILDTrain_, 59 the input blocked and the
    // guildmaster's 820, 60 the specials, 1 the menu closes
    public void Act(TownBuilding building, int operation)
    {
        var member = building.Party.Steered;
        switch (operation)
        {
            case Quests:
                building.Talk.Blocked = BuildingTalk.BlockMs;
                building.Talk.Button(member, QuestButton);
                break;
            case Specials:
                // orig: Deep6GUILDSpecial_ (townsmit.c): the guild's specials listed; some: the guildmaster's 821 and the shop, none: its 822
                if (Offer(building.Steered, stock.List[ShopStock.Scratch], kind.Guild, town, trade.Specials, trade.Equipment) > 0)
                {
                    building.Talk.Button(member, SpecialsButton);
                    building.OpenScreen(new GuildSpecialsScreen(kind, town, stock.List[ShopStock.Scratch], trade));
                }
                else
                {
                    building.Talk.Button(member, NoSpecials);
                }
                break;
            case Roles:
                building.OpenScreen(new GuildRolesScreen(kind.Roles, kind.Guild, kind.RoleTexts, trade.Training(building), building));
                break;
            case Train:
                building.OpenScreen(new GuildTrainingScreen(kind.Training, kind.Guild, kind.TrainingTexts, trade.Training(building), building));
                break;
            case Done:
                building.CloseScreen();
                break;
        }
    }

    /// <summary>
    /// A guild's specials for a member as the scratch list: each of the guild's items for the town (or any town) not yet bought for good (its bit) and not
    /// restricted to the member, one each. The rank column is never read: a member of the guild sees them all. The count.
    /// </summary>
    // orig: CreateGuildSpecials_ (townsmit.c); the rank test compares the rank byte with itself, so it never skips
    // as the original behaves: any nonzero ItemIsRestricted_ skips, its -1 too (a wand of a spell the member knows)
    public static int Offer(PartyMember member, ShopList list, int guild, int town, IReadOnlyList<GuildSpecial> specials, Equipment equipment)
    {
        list.Clear();
        var n = 0;
        foreach (var s in specials)
        {
            if (s.Guild == guild && (s.Bit <= 0 || (member.GuildPurchases[guild] & (1 << s.Bit)) == 0) && (s.Town == town || s.Town == -1) && equipment.Restricted(member, s.Kind) == 0 && n < ShopList.Entries)
            {
                (list.Ids[n], list.Counts[n], list.Identified[n]) = (s.Kind, 1, -1);
                n++;
            }
        }
        return n;
    }
}

/// <summary>
/// A guild's specials shop: the scratch list of the guild's items, one each, bought by the member who entered (it stays steered); DONE back to the
/// guild's menu. A bought special is offered again at once unless its bit marks it bought for good (the shipped data marks none).
/// </summary>
// orig: Deep6BuySellGuild_, SetGUILDBUYSELLButtons_ (townsmit.c)
//
public sealed class GuildSpecialsScreen(GuildKind kind, int town, ShopList list, ShopTrade trade) : IItemScreen
{
    /// <summary>The screen's operations: the buy ball (it only glows), DONE.</summary>
    public const int BuyBall = 3, Done = 1;

    /// <summary>The buy ball's number: its picture, the guild's eighth.</summary>
    public const int SpecialsBuyBall = 7;

    /// <inheritdoc/>
    public BuildingScreen Screen => kind.Specials;

    /// <inheritdoc/>
    public bool KeepsMember => true;

    /// <inheritdoc/>
    public ShopList Items => list;

    /// <inheritdoc/>
    // orig: SetGUILDBUYSELLButtons_ (townsmit.c); the buy ball is picture 7 (ICLBUY, the guild loader's eighth: its field's value) at the first
    // ball's place; 4 reviews, 5 pools, 6 is the done ball (the tour's replay found the 7; it was 0)
    public IReadOnlyList<BuildingBall> Balls(TownBuilding building) =>
        [new(SpecialsBuyBall, BuyBall, kind.Texts[7]), new(4, TownBuilding.Review, kind.Texts[8]), new(5, TownBuilding.Pool, kind.Texts[9]), new(6, Done, kind.Texts[10])];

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
    // orig: Deep6BuySellGuild_ (townsmit.c); the item's click: BuyItem_, then (bought) MarkGuildSpecial_, PressITEMREQButt_, the page one back
    // when past SmitNumPages_ of the list BuyItem_ left, and CreateGuildSpecials_ again with the member's rank: a special without a bit is offered again
    public bool ClickItem(TownBuilding building, int entry)
    {
        var item = list.Ids[entry];
        var bought = trade.Buying.Buy(list, entry, building);
        if (bought)
        {
            MarkPurchased(building.Steered, kind.Guild, town, item, trade.Specials);
            building.ItemPressed(true);
            if (building.Page > list.LastPage())
            {
                building.PageBack();
            }
            GuildMenuScreen.Offer(building.Steered, list, kind.Guild, town, trade.Specials, trade.Equipment);
            return false;
        }
        return building.ItemPressed(false);
    }

    /// <summary>Record the first matching offer's positive bit in the buying member's guild mask.</summary>
    // orig: MarkGuildSpecial_ (townsmit.c)
    public static void MarkPurchased(PartyMember member, int guild, int town, int item, IReadOnlyList<GuildSpecial> specials)
    {
        foreach (var special in specials)
        {
            if (special.Kind == 0)
            {
                break;
            }
            if (special.Kind == item && special.Guild == guild && (special.Town == town || special.Town == -1))
            {
                if (special.Bit > 0)
                {
                    member.GuildPurchases[guild] |= 1 << special.Bit;
                }
                break;
            }
        }
    }

    /// <inheritdoc/>
    public void Refresh(TownBuilding building)
    {
    }
}
