using WW.Core.Sound;
using WW.Core.Characters;
using WW.Core.Items;

namespace WW.Core.Screens;

/// <summary>
/// The tavern's rules: ale for the member steered (10 gold a round while it is not drunk; the drink tires it), a chat with the barkeeper, and
/// the exit, both through the guildmaster's script.
/// </summary>
// orig: Deep6Tavern_, SetTAVERNButtons_, GetDrinkPrice_, DrinkAle_ (towntvrn.c); from the original
//
// tests: TavernTests; WW.FunctionTests Screens5Adapters (GetDrinkPrice_, DrinkAle_)
public sealed class Tavern(IReadOnlyList<string> ballTexts, GameRandom random) : IBuildingRules
{
    /// <inheritdoc/>
    public BuildingScreen Screen => BuildingScreen.Tavern;

    /// <summary>The tavern's operations: a round of ale, the chat, the exit.</summary>
    public const int Drink = 63, Chat = 64, Exit = 20;

    /// <summary>A round's price.</summary>
    public const int Price = 10;

    // the guildmaster's buttons: the chat, the exit, no ale served, no gold, and 1000 + the rounds served
    private const int ChatButton = 0, ExitButton = 2, NotServed = 910, NoGold = 900, Served = 1000;

    /// <summary>The rounds served in this visit, the party's together (<c>gDrinksServed</c>).</summary>
    public int DrinksServed { get; set; }

    /// <inheritdoc/>
    // orig: SetTAVERNButtons_ (towntvrn.c): the five balls always
    public IReadOnlyList<BuildingBall> Balls(TownBuilding building) =>
    [
        new(0, Drink, ballTexts[0]), new(1, Chat, ballTexts[1]), new(2, TownBuilding.Review, ballTexts[2]), new(3, TownBuilding.Pool, ballTexts[3]),
        new(4, Exit, ballTexts[4]),
    ];

    /// <inheritdoc/>
    // orig: Deep6Tavern_ (towntvrn.c); its ball click: 63 waits 200 ms, 64 GMProcessButton_(gConPC, 0), 20
    // GMProcessButton_(gConPC, 2)
    public bool Click(TownBuilding building, int operation)
    {
        switch (operation)
        {
            case Drink:
                return true;
            case Chat:
                building.Talk.Button(building.Party.Steered, ChatButton);
                break;
            case Exit:
                building.Talk.Button(building.Party.Steered, ExitButton);
                break;
        }
        return false;
    }

    /// <inheritdoc/>
    // orig: Deep6Tavern_ (towntvrn.c); the timer's end: DrinkAle_(gConPC, gTavernNum)
    public void Act(TownBuilding building, int operation)
    {
        if (operation == Drink)
        {
            DrinkAle(building, building.Party.Steered);
        }
    }

    /// <summary>A round's price for a member: 10 while it is not drunk (no more rounds served than its word +0x28 and one, its fatigue under three quarters of its limit), else 0.</summary>
    // orig: GetDrinkPrice_ (towntvrn.c); from the original: the word at +0x28 is an ability (index 5 of +0x1E: UNCERTAIN which)
    public int DrinkPrice(PartyMember member) => DrinkPrice(member, DrinksServed);

    private const int DrinkAbility = 5;

    /// <summary>A round for a member: refused (the guildmaster's 910) when it is drunk, refused (900) without the gold, else 10 gold taken, a round served, the
    /// member steered tired by 10 to 19, and the guildmaster told the round's number (1000 + rounds). True when served.</summary>
    // orig: DrinkAle_ (towntvrn.c); from the original: the fatigue is the steered member's (gConPC), its limit caps it
    public bool DrinkAle(TownBuilding building, int member)
    {
        var party = building.Party;
        var served = DrinksServed;
        var ok = DrinkAle(party.Records[member]!, party.Records[party.Steered]!, ref served, random, building.Inventory, n => building.Talk.Button(party.Steered, n));
        DrinksServed = served;
        return ok;
    }

    /// <summary><c>DrinkAle_</c> over its inputs: the member served, the member steered (who is tired), the rounds served, the generator, the gold's rules and the
    /// guildmaster's button (<c>GMProcessButton_(gConPC, n)</c>).</summary>
    // orig: DrinkAle_ (towntvrn.c); from the original; tests: WW.FunctionTests Screens5Adapters
    public static bool DrinkAle(PartyMember member, PartyMember steered, ref int drinksServed, GameRandom random, Inventory inventory, Action<int> button)
    {
        if (DrinkPrice(member, drinksServed) == 0)
        {
            button(NotServed);
            return false;
        }
        if (member.Gold < Price)
        {
            button(NoGold);
            return false;
        }
        inventory.TakeGold(member, Inventory.None, Price);
        drinksServed++;
        steered.Fatigue = (short)(steered.Fatigue + random.Next(10) + 10);
        if (steered.Fatigue > steered.FatigueLimit)
        {
            steered.Fatigue = steered.FatigueLimit;
        }
        button(drinksServed + Served);
        return true;
    }

    /// <summary><c>GetDrinkPrice_</c> over its inputs: the member and the rounds served.</summary>
    // orig: GetDrinkPrice_ (towntvrn.c); tests: WW.FunctionTests Screens5Adapters
    public static int DrinkPrice(PartyMember member, int drinksServed) =>
        member.Abilities[DrinkAbility] + 1 >= drinksServed && member.Fatigue <= 3 * member.FatigueLimit / 4 ? Price : 0;
}
