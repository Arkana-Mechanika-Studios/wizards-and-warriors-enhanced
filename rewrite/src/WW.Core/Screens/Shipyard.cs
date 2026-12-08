using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Items;

namespace WW.Core.Screens;

/// <summary>The shops' stock files: a list read from a file of the game's folder, or written to it.</summary>
// new: the file half of LoadYardInventory_ and SaveYardInventory_ (townyard.c), the file format is the content reader's
public interface IShopFiles
{
    /// <summary>Reads the list from the file <paramref name="name"/>: false when there is no such file; a damaged file throws.</summary>
    bool Load(string name, ShopList list);

    /// <summary>Writes the list to the file <paramref name="name"/>.</summary>
    void Save(string name, ShopList list);
}

/// <summary>
/// The shipyard: its stock of items to buy (a file of its own, made on the first visit with one Underwater Helm), the warship for 10,000 gold,
/// the employment question and the exit, the last two through the guildmaster's script.
/// </summary>
/// <param name="yard">The yard's number (<c>gYardNum</c>, the town's).</param>
/// <param name="stock">The shops' lists.</param>
/// <param name="initial">The first stock (<c>gYardInitInv</c>, the EXE's): kinds and counts.</param>
/// <param name="files">The stock's file.</param>
/// <param name="texts">The balls' texts: the yard's six, then the buy screen's four.</param>
/// <param name="buying">The buy screen's rules.</param>
// orig: Deep6Yard_, SetYARDButtons_, GetWarship_, LoadYardInventory_, SaveYardInventory_ (townyard.c)
// orig: CreateYardInventory_, MakeYardInventoryFileName_ (townyard.c) (as the original behaves)
// tests: BuildingTests; WW.FunctionTests Screens6Adapters (GetWarship_, CreateYardInventory_); the yard tour's replay
public sealed class Shipyard(int yard, ShopStock stock, IReadOnlyList<(short Kind, int Count)> initial, IShopFiles files, IReadOnlyList<string> texts,
    ShopBuying buying) : IBuildingRules
{
    /// <summary>The yard's operations: the buy screen, the warship, the employment, the exit.</summary>
    public const int Buy = 3, Warship = 12, Employment = 59, Exit = 20;

    /// <summary>A warship's price (the literal; <c>GetShipPrice_</c> says the same and no one calls it).</summary>
    // orig: GetShipPrice_ (townyard.c)
    public const int ShipPrice = 10000;

    // the guildmaster's buttons: the buy screen opened, the ship bought, the employment, the exit, no gold
    private const int BuyButton = 0, ShipButton = 1, EmploymentButton = 2, ExitButton = 3, NoGold = 900;

    /// <inheritdoc/>
    public BuildingScreen Screen => BuildingScreen.Shipyard;

    /// <summary>The yard's stock (<c>gSmitInfo[gYardNum]</c>).</summary>
    public ShopList Stock => stock.List[yard];

    /// <summary>The stock's file's name.</summary>
    // orig: MakeYardInventoryFileName_ (townyard.c): sprintf("D6YARD%02d.DAT", yard)
    public static string FileName(int yard) => $"D6YARD{yard:00}.DAT";

    /// <summary>The yard's first stock: the list cleared, the EXE's entries copied up to the first without a kind, each not identified.</summary>
    // orig: CreateYardInventory_ (townyard.c)
    public static void Create(ShopList list, IReadOnlyList<(short Kind, int Count)> initial)
    {
        list.Clear();
        for (var e = 0; e < initial.Count && e < ShopList.Entries && initial[e].Kind > 0; e++)
        {
            (list.Ids[e], list.Counts[e]) = initial[e];
            list.Identified[e] = -1;
        }
    }

    /// <summary>The yard opens: its stock made, every entry not identified, then read from its file (written first when there is none).</summary>
    // orig: LoadYardInventory_ (townyard.c)
    public void Open()
    {
        Create(Stock, initial);
        Array.Fill(Stock.Identified, (short)-1);
        if (!files.Load(FileName(yard), Stock))
        {
            files.Save(FileName(yard), Stock);
        }
    }

    /// <summary>The yard closes: its stock written to its file.</summary>
    // orig: SaveYardInventory_ (townyard.c); Deep6Yard_'s epilogue
    public void Close() => files.Save(FileName(yard), Stock);

    /// <inheritdoc/>
    // orig: SetYARDButtons_ (townyard.c): the six balls always
    public IReadOnlyList<BuildingBall> Balls(TownBuilding building) =>
    [
        new(0, Buy, texts[0]), new(1, Warship, texts[1]), new(2, Employment, texts[2]), new(3, TownBuilding.Review, texts[3]), new(4, TownBuilding.Pool, texts[4]),
        new(5, Exit, texts[5]),
    ];

    /// <inheritdoc/>
    // orig: Deep6Yard_ (townyard.c); its ball click: 3 tells the guildmaster (0) and waits, 12 waits unless the party has its ship, 59 waits, 20 the
    // guildmaster's 3
    public bool Click(TownBuilding building, int operation)
    {
        var member = building.Party.Steered;
        switch (operation)
        {
            case Buy:
                building.Talk.Button(member, BuyButton);
                return true;
            case Warship:
                return !building.Party.HasWarship;
            case Employment:
                return true;
            case Exit:
                building.Talk.Button(member, ExitButton);
                break;
        }
        return false;
    }

    /// <inheritdoc/>
    // orig: Deep6Yard_ (townyard.c); the timer's end: 3 the buy screen (Deep6BuySellYard_(gYardNum, 0)), 12 GetWarship_(gConPC), 59 the input blocked
    // 500 ms and the guildmaster's 2
    public void Act(TownBuilding building, int operation)
    {
        var member = building.Party.Steered;
        switch (operation)
        {
            case Buy:
                building.OpenScreen(new YardBuyScreen(Stock, texts.Skip(6).ToList(), buying));
                break;
            case Warship:
                BuyWarship(building.Steered, building.Party, building.Inventory, n => building.Talk.Button(member, n));
                break;
            case Employment:
                building.Talk.Blocked = BuildingTalk.BlockMs;
                building.Talk.Button(member, EmploymentButton);
                break;
        }
    }

    /// <summary>The warship for a member: refused (the guildmaster's 900) under 10,000 gold, else the gold taken, the party's ship, and the guildmaster's 1.</summary>
    // orig: GetWarship_ (townyard.c); tests: WW.FunctionTests Screens6Adapters
    public static bool BuyWarship(PartyMember member, TownParty party, Inventory inventory, Action<int> button)
    {
        if (member.Gold < ShipPrice)
        {
            button(NoGold);
            return false;
        }
        inventory.TakeGold(member, Inventory.None, ShipPrice);
        party.HasWarship = true;
        button(ShipButton);
        return true;
    }
}

/// <summary>
/// The shipyard's buy screen: the yard's stock five to a page, an item's click buying it for the member steered; its DONE back to the yard. The
/// guildmaster hears only of what is bought.
/// </summary>
// orig: Deep6BuySellYard_, SetYARDBUYSELLButtons_ (townyard.c); with the sell flag 0 (the only call)
public sealed class YardBuyScreen(ShopList stock, IReadOnlyList<string> texts, ShopBuying buying) : IItemScreen
{
    /// <summary>The buy screen's operations: the buy ball (it only glows), DONE.</summary>
    public const int BuyBall = 3, Done = 1;

    /// <inheritdoc/>
    public BuildingScreen Screen => BuildingScreen.YardBuy;

    /// <inheritdoc/>
    public ShopList Items => stock;

    /// <inheritdoc/>
    // orig: SetYARDBUYSELLButtons_ (townyard.c); the buy ball (the sell flag 0), then the review, the pool and the done ball
    public IReadOnlyList<BuildingBall> Balls(TownBuilding building) =>
        [new(0, BuyBall, texts[0]), new(3, TownBuilding.Review, texts[1]), new(4, TownBuilding.Pool, texts[2]), new(5, Done, texts[3])];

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
    public bool ClickItem(TownBuilding building, int entry) => building.ItemPressed(buying.Buy(stock, entry, building));

    /// <inheritdoc/>
    public void Refresh(TownBuilding building)
    {
    }
}
