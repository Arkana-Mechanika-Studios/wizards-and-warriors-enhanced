using WW.Core.Creatures;
using WW.Core.Characters;
using WW.Core.Items;
using WW.Core.Text;

namespace WW.Core.Screens;

/// <summary>
/// The temple's rites: one price for all a member needs (its wounds, its afflictions, stone, death or ashes), the rite that heals it whole (from
/// ashes it may lose an ability point, a point of the fifth ability and hit points), and the donation (once a member: the seventh ability and its willpower).
/// </summary>
// orig: GetMorgueRitesPrice_, PerformRosterRite_, MorgueResurrectPrice_, GetDonatePrice_, TempleDonate_
// (towntmpl.c); as the original behaves
// tests: TempleTests; WW.FunctionTests Screens7Adapters
public static class TempleRites
{
    /// <summary>The state word's codes (pc +0x19C): 1 and 2 stone, 3 dead, above 3 ashes.</summary>
    public const int Dead = 3;

    // the afflictions priced: insane and diseased by level, poison by its strength and its period, cursed as a rebirth's half
    private const int HealedAfflictions = 14;      // the rite clears the dwords +0x1A0 to +0x1D4 (14: the function test found the first port stopped at 13)
    private const int LostAbilityWill = 100, Abilities = 8, SkippedAbility = 5, FifthAbility = 5, LeastHitPoints = 10;
    private const int DonationAbility = 7, MostDonationAbility = 18, WillStep = 10, MostWill = 100;
    private const uint Donated = 0x80;

    /// <summary>The rites' price of a member: its wounds, its afflictions, its stone, death or ashes.</summary>
    // orig: GetMorgueRitesPrice_ (towntmpl.c); as the original behaves: the hit points compared as signed words (the original reads them unsigned)
    public static int Price(PartyMember member)
    {
        var level = CharacterSheet.ClassLevel(member, 0);
        var a = member.StatusWords.Afflictions;
        var price = 0;
        if (member.HitPoints < member.MaxHitPoints)
        {
            price += member.MaxHitPoints - member.HitPoints;
        }
        if (a[Affliction.PoisonStrength] != 0)
        {
            var v = 50 * a[Affliction.PoisonStrength] < 50 ? 50 : 50 * a[Affliction.PoisonStrength];
            var time = (uint)a[Affliction.PoisonPeriod] / 1000;
            v *= time <= 10 ? 4 : time <= 20 ? 3 : time <= 40 ? 2 : 1;
            price += v + 50;
        }
        if (a[Affliction.Insane] != 0)
        {
            price += 100 * level;
        }
        if (a[Affliction.Diseased] != 0)
        {
            price += 100 * level;
        }
        if (a[Affliction.Cursed] != 0)
        {
            var half = Rebirth(level) / 2;
            price += half < 100 ? 100 : half;
        }
        var state = member.Petrified;
        if (state is 1 or 2)
        {
            price += (100 * level) + 500;
        }
        else if (state >= Dead)
        {
            price += state > Dead ? 2 * Rebirth(level) : Rebirth(level);
        }
        return price;
    }

    /// <summary>A rebirth's price by level: 25, and 25 more for each level up to it (25 + 25 L (L + 1) / 2).</summary>
    // orig: MorgueResurrectPrice_ (towntmpl.c); the loop GetMorgueRitesPrice_ repeats inline
    public static int Rebirth(int level)
    {
        var (price, step) = (25, 0);
        for (var l = 0; l < level; l++)
        {
            step += 25;
            price += step;
        }
        return price;
    }

    /// <summary>
    /// The rite: afflictions 0 to 13 cleared, the hit points whole, the member told healed, turned from stone or alive; from ashes (state above 3) it may
    /// lose an ability point (a draw of 100 above its willpower, then the ability drawn among 8 but the sixth), a point of the fifth ability, and 1 to 3 of
    /// its most hit points. Each line is said before the next is written (<paramref name="say"/>, the guildmaster's message); the state and the tiredness 0.
    /// </summary>
    // orig: PerformRosterRite_ (towntmpl.c); as the original behaves: tshopstr 171 to 176 (texts[0] to [5]); abilstr (abilities)
    // BUG: with switch 1.1.21h on (Fixed) the fifth ability's point is lost only when the draw against the willpower says a point is lost, as the others'
    // (the original takes it at every rebirth from ashes, outside the test); no draw is added
    public static void Perform(PartyMember member, GameRandom random, IReadOnlyList<string> texts, IReadOnlyList<string> abilities, Action<string> say,
        RuleSets.GameRules? rules = null)
    {
        var most = member.MaxHitPoints;
        for (var a = 0; a < HealedAfflictions; a++)
        {
            member.StatusWords.Afflictions[a] = 0;
        }
        member.HitPoints = most;
        var name = member.NameText;
        var line = CFormat.Sprintf(texts[0], name);
        var state = member.Petrified;
        if (state is 1 or 2)
        {
            line = CFormat.Sprintf(texts[1], name);
        }
        if (state >= Dead)
        {
            line = CFormat.Sprintf(texts[2], name);
        }
        if (state > Dead)
        {
            var tested = random.Next(LostAbilityWill) > member.Willpower;
            if (tested)
            {
                int k;
                do
                {
                    k = random.Next(Abilities);
                }
                while (k == SkippedAbility);
                if (member.Abilities[k] > 1)
                {
                    member.Abilities[k]--;
                    say(line);
                    line = CFormat.Sprintf(texts[3], name, abilities[k]);
                }
            }
            if (member.Abilities[FifthAbility] > 1 && (tested || !(rules ?? RuleSets.GameRules.Classic).IsOn(RuleSets.RuleSwitches.RebirthLossTested)))
            {
                member.Abilities[FifthAbility]--;
                say(line);
                line = CFormat.Sprintf(texts[3], name, abilities[FifthAbility]);
            }
            if (member.MaxHitPoints > LeastHitPoints)
            {
                var lost = random.Next(3) + 1;
                member.MaxHitPoints = (short)(member.MaxHitPoints - lost);
                member.HitPoints = member.MaxHitPoints;
                say(line);
                line = CFormat.Sprintf(texts[lost > 1 ? 5 : 4], name, lost);
            }
        }
        say(line);
        member.Petrified = 0;
        member.Fatigue = 0;
    }

    /// <summary>The donation asked of a member: ten times its willpower times its level, and the price of its seventh ability's next point.</summary>
    // orig: GetDonatePrice_ (towntmpl.c); GetTrainAbilPrice_ (C# Training.AbilityPrice)
    public static int DonationPrice(PartyMember member, Training training, int memberNumber) =>
        (10 * member.Willpower * CharacterSheet.ClassLevel(member, 0)) + training.AbilityPrice(memberNumber, DonationAbility);

    /// <summary>
    /// The donation: refused (901) when the member has given, refused (900) for want of gold, else the price taken, the seventh ability one more (below
    /// 18), the willpower 10 more (to 100), the member marked as having given, and the guildmaster's 2. True when given.
    /// </summary>
    // orig: TempleDonate_ (towntmpl.c); the mark is bit 0x80 of pc +0x27BC (the trainings' word)
    public static bool Donate(PartyMember member, int price, Inventory inventory, Action<int> button)
    {
        const int Given = 901, NoGold = 900, Thanked = 2;
        if ((member.TrainingsTaken & Donated) != 0)
        {
            button(Given);
            return false;
        }
        if (price > member.Gold)
        {
            button(NoGold);
            return false;
        }
        inventory.TakeGold(member, Inventory.None, price);
        if (member.Abilities[DonationAbility] < MostDonationAbility)
        {
            member.Abilities[DonationAbility]++;
        }
        // the word is added to and tested as a word (the original's add si, 10; cmp si, 100): 0x7FFF + 10 wraps negative and stays
        var will = (short)(member.Willpower + WillStep);
        member.Willpower = will > MostWill ? (short)MostWill : will;
        member.TrainingsTaken |= Donated;
        button(Thanked);
        return true;
    }
}

/// <summary>
/// What the temple needs that is its own: its screen, its guild, its eight balls' texts (ball 5 the guild's label when entered; then the
/// labels when it may join and when closed), its bless and uncurse list screens, its rites screen and its four balls' texts, the rites' lines
/// (<c>tshopstr</c> 171 to 176) and the abilities' names.
/// </summary>
// orig: Deep6Temple_, SetTEMPLEButtons_, SetMORGUEButtons_ (towntmpl.c); B.4
public sealed record TempleKind(GuildKind Guild, IReadOnlyList<string> Texts, ShopListKind Lists, BuildingScreen RitesScreen, IReadOnlyList<string> RitesTexts,
    IReadOnlyList<string> RiteLines, IReadOnlyList<string> Abilities);

/// <summary>
/// The temple: no stock; its rites, blessing, donation and uncursing wait their press with no word to the guildmaster, then open the rites
/// screen, the bless or uncurse list, or give the donation; the guild's ball joins and enters the Priests' guild; the exit through the guildmaster's script.
/// </summary>
/// <param name="kind">Its values.</param>
/// <param name="town">The town (<c>gTempleNum</c>).</param>
/// <param name="stock">The shops' lists (the scratch list of the bless and uncurse screens).</param>
/// <param name="trade">The trade's rules.</param>
/// <param name="roster">The roster: members outside the party who need the rites are listed and healed in their records.</param>
/// <param name="random">The game's generator (a rebirth's losses).</param>
// orig: Deep6Temple_, SetTEMPLEButtons_ (towntmpl.c)
// tests: TempleTests
public sealed class Temple(TempleKind kind, int town, ShopStock stock, ShopTrade trade, IRoster roster, GameRandom random) : IBuildingRules
{
    /// <summary>The temple's operations: the rites, the blessing, the donation, the uncursing, the guild, the exit.</summary>
    public const int Rites = 53, Bless = 54, Donation = 55, Uncurse = 73, Guild = GuildDoor.Operation, Exit = 20;

    // the guildmaster's buttons: the guild entered, the exit
    private const int GuildButton = 3, ExitButton = 4, GuildBall = 5;

    /// <inheritdoc/>
    public BuildingScreen Screen => BuildingScreen.Temple;

    /// <inheritdoc/>
    // orig: SetTEMPLEButtons_ (towntmpl.c); the rites; the blessing; the donation; the uncursing; the review; the guild; the pool; the exit
    public IReadOnlyList<BuildingBall> Balls(TownBuilding building)
    {
        var label = GuildDoor.Label(building, trade.Training(building), kind.Guild.Guild, [kind.Texts[GuildBall], kind.Texts[8], kind.Texts[9]]);
        return [new(0, Rites, kind.Texts[0]), new(1, Bless, kind.Texts[1]), new(2, Donation, kind.Texts[2]), new(3, Uncurse, kind.Texts[3]),
            new(4, TownBuilding.Review, kind.Texts[4]), new(GuildBall, Guild, label), new(6, TownBuilding.Pool, kind.Texts[6]), new(7, Exit, kind.Texts[7])];
    }

    /// <inheritdoc/>
    // orig: Deep6Temple_ (towntmpl.c); its ball click: 53, 54, 55, 73 wait their press (no guildmaster's word); 56 the guild (its 3); 20 its 4
    public bool Click(TownBuilding building, int operation)
    {
        switch (operation)
        {
            case Rites or Bless or Donation or Uncurse:
                return true;
            case Guild:
                return GuildDoor.Click(building, trade.Training(building), kind.Guild.Guild, GuildButton);
            case Exit:
                building.Talk.Button(building.Party.Steered, ExitButton);
                break;
        }
        return false;
    }

    /// <inheritdoc/>
    // orig: Deep6Temple_ (towntmpl.c); the timer's end: 53 Deep6TEMPLEMorgue_, 54 Deep6BuySellTemple_(n, 5), 73 its 6, 55 TempleDonate_, 56 the guild
    public void Act(TownBuilding building, int operation)
    {
        var member = building.Party.Steered;
        switch (operation)
        {
            case Rites:
                building.OpenScreen(new RitesScreen(kind, roster, random, building) { GameRules = trade.Prices.GameRules });
                break;
            case Bless or Uncurse:
                building.OpenScreen(new ShopListScreen(kind.Lists, operation == Bless ? ShopMode.Bless : ShopMode.Uncurse, stock.List[town], stock, trade, building));
                break;
            case Donation:
                var training = trade.Training(building);
                TempleRites.Donate(building.Steered, TempleRites.DonationPrice(building.Steered, training, member), building.Inventory,
                    n => building.Talk.Button(member, n));
                break;
            case Guild:
                building.OpenScreen(new GuildMenuScreen(kind.Guild, town, stock, trade));
                break;
        }
    }
}

/// <summary>
/// The temple's rites screen: the roster's members outside the party who are stone, dead or ashes, and the party's members who need any rite,
/// each a portrait with its price, by its roster slot; a click on one has the steered member pay for its rites (902: none needed; 900: too dear) and the
/// rite done, in the roster's record for a member outside the party. DONE back.
/// </summary>
// orig: Deep6TEMPLEMorgue_, CreateMorgueList_, MorgueRites_, PerformMorgueRites_, DoTheRosterRite_
// (towntmpl.c)
public sealed class RitesScreen : IPortraitScreen
{
    /// <summary>The screen's operations: the rites' ball (it only glows), DONE.</summary>
    public const int RitesBall = 53, Done = 1;

    private const int NoRites = 902, NoGold = 900, RiteDone = 0, Slots = RosterRules.Slots;
    private readonly TempleKind _kind;
    private readonly IRoster _roster;
    private readonly GameRandom _random;

    /// <summary>Per roster slot: 0 not listed, -1 a member outside the party, else the party member's number and 1 (<c>gRitesFlag</c>).</summary>
    public int[] Listed { get; } = new int[Slots];

    /// <summary>Per roster slot: its rites' price (<c>gRitesPrice</c>).</summary>
    public int[] Prices { get; } = new int[Slots];

    /// <summary>Per roster slot: its state word (<c>gRitesStatus</c>).</summary>
    public int[] States { get; } = new int[Slots];

    /// <summary>The rules the game plays with (Classic when none is given): the rite asks switch 1.1.21h.</summary>
    public RuleSets.GameRules GameRules { get; init; } = RuleSets.GameRules.Classic;

    /// <summary>Per roster slot: the member listed (its record, for its portrait and name), or null.</summary>
    public PartyMember?[] Members { get; } = new PartyMember?[Slots];

    /// <summary>The rites screen over the roster and the town's party, its list made.</summary>
    // orig: CreateMorgueList_ (towntmpl.c): the roster's members out of the party whose state is not 0; then the party's members with a price
    public RitesScreen(TempleKind kind, IRoster roster, GameRandom random, TownBuilding building)
    {
        (_kind, _roster, _random) = (kind, roster, random);
        for (var slot = 0; slot < Slots; slot++)
        {
            if (roster.Places[slot] != 0 && roster.Values[slot] == 0 && roster.Read(slot) is { Petrified: not 0 } other)
            {
                (Listed[slot], States[slot], Members[slot], Prices[slot]) = (-1, other.Petrified, other, TempleRites.Price(other));
            }
        }
        foreach (var m in building.Party.Order)
        {
            var pc = building.Party.Records[m]!;
            var price = TempleRites.Price(pc);
            if (price > 0)
            {
                var slot = pc.RosterSlot;
                (Listed[slot], States[slot], Members[slot], Prices[slot]) = (m + 1, pc.Petrified, pc, price);
            }
        }
    }

    /// <inheritdoc/>
    public BuildingScreen Screen => _kind.RitesScreen;

    /// <inheritdoc/>
    public bool KeepsMember => false;

    /// <inheritdoc/>
    // orig: TEMPLEMorgueReq_ (towntmpl.c): the slots listed (in order)
    public IReadOnlyList<int> Portraits => [.. Enumerable.Range(0, Slots).Where(s => Listed[s] != 0)];

    /// <inheritdoc/>
    // orig: SetMORGUEButtons_ (towntmpl.c): ball 0 the rites; 4 the review; 6 the pool; 7 DONE
    public IReadOnlyList<BuildingBall> Balls(TownBuilding building) =>
        [new(0, RitesBall, _kind.RitesTexts[0]), new(4, TownBuilding.Review, _kind.RitesTexts[1]), new(6, TownBuilding.Pool, _kind.RitesTexts[2]),
            new(7, Done, _kind.RitesTexts[3])];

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
    // orig: MorgueRites_, PerformMorgueRites_, DoTheRosterRite_ (towntmpl.c); the payer is the steered member (gConPC)
    public void ClickPortrait(TownBuilding building, int entry)
    {
        var payer = building.Party.Steered;
        void Button(int n) => building.Talk.Button(payer, n);
        if (Prices[entry] == 0)
        {
            Button(NoRites);
            return;
        }
        if (Prices[entry] > building.Steered.Gold)
        {
            Button(NoGold);
            return;
        }
        building.Inventory.TakeGold(building.Steered, Inventory.None, Prices[entry]);
        void Say(string text) => building.Talk.Notice(text);
        if (Listed[entry] < 0)
        {
            var record = _roster.Read(entry);
            TempleRites.Perform(record, _random, _kind.RiteLines, _kind.Abilities, Say, GameRules);
            _roster.Write(entry, record, _roster.Values[entry]);
        }
        else if (Listed[entry] > 0)
        {
            TempleRites.Perform(building.Party.Records[Listed[entry] - 1]!, _random, _kind.RiteLines, _kind.Abilities, Say, GameRules);
        }
        Button(RiteDone);
        (Listed[entry], Prices[entry]) = (0, 0);
    }
}
