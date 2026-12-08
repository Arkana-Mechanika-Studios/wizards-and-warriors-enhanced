using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Items;

namespace WW.Core.Screens;

/// <summary>
/// The town hall: the town's news and the employment question through the guildmaster's script, and the bank: a member's gold bags deposited
/// into its account (<c>hallGold</c>, in its record) and the account withdrawn as bags of gold.
/// </summary>
/// <param name="stock">The shops' lists (the bank's screens fill the scratch list).</param>
/// <param name="kinds">The item kinds.</param>
/// <param name="texts">The balls' texts: the hall's six, the bank's five, the deposit's four, the withdrawal's four.</param>
// orig: Deep6Hall_, SetHALLButtons_, Deep6Bank_, SetBANKButtons_ (townhall.c)
// tests: BuildingTests; the hall tour's replay
public sealed class TownHall(ShopStock stock, IReadOnlyList<ItemKind> kinds, IReadOnlyList<string> texts) : IBuildingRules
{
    /// <summary>The hall's operations: the news, the bank, the employment, the exit.</summary>
    public const int News = 8, Bank = 10, Employment = 59, Exit = 20;

    // the guildmaster's buttons: the news, the bank opened, the exit, the employment
    private const int NewsButton = 0, BankButton = 1, ExitButton = 2, EmploymentButton = 820;

    /// <inheritdoc/>
    public BuildingScreen Screen => BuildingScreen.TownHall;

    /// <inheritdoc/>
    // orig: SetHALLButtons_ (townhall.c): the six balls always
    public IReadOnlyList<BuildingBall> Balls(TownBuilding building) =>
    [
        new(0, News, texts[0]), new(1, Bank, texts[1]), new(2, Employment, texts[2]), new(3, TownBuilding.Review, texts[3]), new(4, TownBuilding.Pool, texts[4]),
        new(5, Exit, texts[5]),
    ];

    /// <inheritdoc/>
    // orig: Deep6Hall_ (townhall.c); its ball click: 8 the guildmaster's 0, 10 its 1 and a wait, 59 a wait, 20 its 2
    public bool Click(TownBuilding building, int operation)
    {
        var member = building.Party.Steered;
        switch (operation)
        {
            case News:
                building.Talk.Button(member, NewsButton);
                break;
            case Bank:
                building.Talk.Button(member, BankButton);
                return true;
            case Employment:
                return true;
            case Exit:
                building.Talk.Button(member, ExitButton);
                break;
        }
        return false;
    }

    /// <inheritdoc/>
    // orig: Deep6Hall_ (townhall.c); the timer's end: 10 the bank (Deep6Bank_), 59 the input blocked 500 ms and the guildmaster's 820
    public void Act(TownBuilding building, int operation)
    {
        switch (operation)
        {
            case Bank:
                building.OpenScreen(new BankScreen(stock, kinds, texts.Skip(6).ToList()));
                break;
            case Employment:
                building.Talk.Blocked = BuildingTalk.BlockMs;
                building.Talk.Button(building.Party.Steered, EmploymentButton);
                break;
        }
    }
}

/// <summary>The town hall's bank: the deposit and the withdrawal screens, the review, the pool and the way back to the hall.</summary>
// orig: Deep6Bank_, SetBANKButtons_ (townhall.c)
public sealed class BankScreen(ShopStock stock, IReadOnlyList<ItemKind> kinds, IReadOnlyList<string> texts) : IBuildingRules
{
    /// <summary>The bank's operations: the deposit, the withdrawal, the way back.</summary>
    public const int Deposit = 3, Withdraw = 4, Leave = 1;

    /// <inheritdoc/>
    public BuildingScreen Screen => BuildingScreen.Bank;

    /// <inheritdoc/>
    public IReadOnlyList<BuildingBall> Balls(TownBuilding building) =>
    [
        new(0, Deposit, texts[0]), new(1, Withdraw, texts[1]), new(2, TownBuilding.Review, texts[2]), new(3, Leave, texts[3]), new(4, TownBuilding.Pool, texts[4]),
    ];

    /// <inheritdoc/>
    public bool Click(TownBuilding building, int operation) => operation is Deposit or Withdraw or Leave;

    /// <inheritdoc/>
    // orig: Deep6Bank_ (townhall.c); the timer's end: 3 Deep6WorkBank_(0), 4 Deep6WorkBank_(1), 1 the bank closes
    public void Act(TownBuilding building, int operation)
    {
        switch (operation)
        {
            case Deposit or Withdraw:
                building.OpenScreen(new BankWorkScreen(operation == Withdraw, stock, kinds, texts.Skip(5).Skip(operation == Withdraw ? 4 : 0).Take(4).ToList(),
                    building));
                break;
            case Leave:
                building.CloseScreen();
                break;
        }
    }
}

/// <summary>
/// The bank's deposit or withdrawal screen: the steered member's gold bags (a deposit) or its account in bags of at most 10,000,000 (a
/// withdrawal) as the scratch list, a click on one moving its gold; the list is made again for each member steered and after the sheet.
/// </summary>
// orig: Deep6WorkBank_, SetWORKBANKButtons_, BankDeposit_, BankWithdraw_ (townhall.c)
// orig: ConvertPCGoldToHall_, ConvertBANKGoldToHall_ (townhall.c)
// tests: BuildingTests; WW.FunctionTests Screens6Adapters (the four rules)
public sealed class BankWorkScreen : IItemScreen
{
    /// <summary>The screen's operations: the deposit ball, the withdrawal ball (they only glow), DONE.</summary>
    public const int DepositBall = 3, WithdrawBall = 4, Done = 1;

    /// <summary>A withdrawal's bag holds at most this much gold.</summary>
    public const int MostInABag = 10000000;

    // the guildmaster's buttons: deposited, withdrawn, not everything fitted
    private const int Deposited = 710, Withdrawn = 711, NoRoom = 909;
    private const int GoldKind = 50, PackSlots = 56;
    private readonly bool _withdraw;
    private readonly ShopStock _stock;
    private readonly IReadOnlyList<ItemKind> _kinds;
    private readonly IReadOnlyList<string> _texts;

    /// <summary>A deposit (<paramref name="withdraw"/> false) or withdrawal screen for the member steered in <paramref name="building"/>.</summary>
    /// <param name="withdraw">The withdrawal (the original's mode 1).</param>
    /// <param name="stock">The shops' lists.</param>
    /// <param name="kinds">The item kinds.</param>
    /// <param name="texts">The four balls' texts: the mode's, the review, DONE, the pool.</param>
    /// <param name="building">The hall.</param>
    // orig: Deep6WorkBank_ (townhall.c); its prologue: the list made for gConPC
    public BankWorkScreen(bool withdraw, ShopStock stock, IReadOnlyList<ItemKind> kinds, IReadOnlyList<string> texts, TownBuilding building)
    {
        _withdraw = withdraw;
        _stock = stock;
        _kinds = kinds;
        _texts = texts;
        Refresh(building);
    }

    /// <inheritdoc/>
    public BuildingScreen Screen => _withdraw ? BuildingScreen.Withdraw : BuildingScreen.Deposit;

    /// <inheritdoc/>
    public ShopList Items => _stock.List[ShopStock.Scratch];

    /// <inheritdoc/>
    // orig: SetWORKBANKButtons_ (townhall.c); the mode's ball only (0 the deposit's, 1 the withdrawal's), then the review, the done ball and the pool
    public IReadOnlyList<BuildingBall> Balls(TownBuilding building) =>
    [
        _withdraw ? new(1, WithdrawBall, _texts[0]) : new(0, DepositBall, _texts[0]), new(2, TownBuilding.Review, _texts[1]), new(3, Done, _texts[2]),
        new(4, TownBuilding.Pool, _texts[3]),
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
    // orig: Deep6WorkBank_ (townhall.c); the item's click: BankDeposit_ or BankWithdraw_, then the list made again
    public bool ClickItem(TownBuilding building, int entry)
    {
        var member = building.Party.Steered;
        var gone = _withdraw
            ? Withdraw(Items, entry, building.Steered, building.Inventory, n => building.Talk.Button(member, n))
            : Deposit(Items, _stock.Slots, entry, building.Steered, _kinds, n => building.Talk.Button(member, n));
        Refresh(building);
        return building.ItemPressed(gone);
    }

    /// <inheritdoc/>
    public void Refresh(TownBuilding building)
    {
        if (_withdraw)
        {
            AccountToList(building.Steered, Items, _stock.Slots);
        }
        else
        {
            BagsToList(building.Steered, Items, _stock.Slots, _kinds);
        }
    }

    /// <summary>A member's gold bags as a list: each pack slot with a bag of gold in it, its gold, the slot kept; the rest of the list cleared.</summary>
    // orig: ConvertPCGoldToHall_ (townhall.c); the list and correspondingPCSlot zeroed, then a row {50, the bag's value} per bag
    public static void BagsToList(PartyMember member, ShopList list, int[] slots, IReadOnlyList<ItemKind> kinds)
    {
        list.Clear();
        Array.Clear(slots);
        var n = 0;
        for (var slot = 0; slot < PackSlots; slot++)
        {
            var item = member.Items[slot];
            if (item.Id != 0 && kinds[item.Id].Category == ItemKind.Gold && item.Charges > 0)
            {
                (list.Ids[n], list.Counts[n], list.Identified[n], slots[n]) = (GoldKind, item.Charges, -1, slot);
                n++;
            }
        }
    }

    /// <summary>A member's account as a list: bags of at most 10,000,000 gold until the account is spent; the rest of the list cleared.</summary>
    // orig: ConvertBANKGoldToHall_ (townhall.c)
    public static void AccountToList(PartyMember member, ShopList list, int[] slots)
    {
        list.Clear();
        Array.Clear(slots);
        var gold = member.HallGold;
        for (var n = 0; gold > 0; n++)
        {
            var bag = gold < MostInABag ? gold : MostInABag;
            (list.Ids[n], list.Counts[n], list.Identified[n]) = (GoldKind, bag, -1);
            gold -= bag;
        }
    }

    /// <summary>
    /// A bag deposited: an entry that is no bag of gold, or has no slot, is struck off (false); else the bag's gold goes from the member's gold to its account,
    /// the bag emptied (and gone, but for the purse in slot 0), and the guildmaster's 710.
    /// </summary>
    // orig: BankDeposit_ (townhall.c); tests: WW.FunctionTests Screens6Adapters
    public static bool Deposit(ShopList list, int[] slots, int entry, PartyMember member, IReadOnlyList<ItemKind> kinds, Action<int> button)
    {
        var slot = slots[entry];
        if (kinds[list.Ids[entry]].Category != ItemKind.Gold || slot == -1)
        {
            list.Counts[entry] = 0;
            list.Ids[entry] = 0;
            return false;
        }
        var bag = member.Items[slot];
        var gold = bag.Charges;
        member.HallGold += gold;
        member.Gold -= gold;
        bag.Charges = 0;
        if (slot != 0)
        {
            bag.Id = 0;
        }
        button(Deposited);
        return true;
    }

    /// <summary>
    /// A bag withdrawn: an entry that is no bag of gold is struck off (false); else as much of its gold as the member can carry is given it and taken from the
    /// account and the entry, the guildmaster's 711 for any, its 909 when some is left (true).
    /// </summary>
    // orig: BankWithdraw_ (townhall.c); ItemToInv_(&item, 50, 1) with the value the entry's count, GiveItemToPC_ mode 2; tests:
    // WW.FunctionTests Screens6Adapters
    public static bool Withdraw(ShopList list, int entry, PartyMember member, Inventory inventory, Action<int> button)
    {
        if (inventory.Maker.Kinds[list.Ids[entry]].Category != ItemKind.Gold)
        {
            list.Counts[entry] = 0;
            list.Ids[entry] = 0;
            return false;
        }
        var bag = new InventoryItem();
        inventory.Maker.Make(bag, GoldKind, MakeMode.Whole);
        bag.Charges = list.Counts[entry];
        inventory.Give(member, Inventory.None, GoldKind, ItemSource.Handed, bag, out var amount);
        member.HallGold -= amount;
        list.Counts[entry] -= amount;
        if (list.Counts[entry] <= 0)
        {
            list.Ids[entry] = 0;
        }
        if (amount > 0)
        {
            button(Withdrawn);
        }
        if (list.Ids[entry] != 0)
        {
            button(NoRoom);
        }
        return true;
    }
}
