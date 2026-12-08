using WW.Core.Characters;
using WW.Core.Composition;
using WW.Core.Creatures;
using WW.Core.Fight;

namespace WW.Core.Tests;

/// <summary>
/// Plain tests of the services the rules' seams hand out (the trait tests, the item spells' index, the fight's log): each pins today's answers without the
/// original's tools, so that a change of a rule shows what changed.
/// </summary>
public sealed class FoldedServicesTests
{
    private const int Member = 2;

    // a table with member 2 in play and a party whose member 2 has the trait
    private static (CreatureTable Table, CharacterSheet Sheet) SheetWith(Trait trait, short deathState = 0)
    {
        var table = new CreatureTable();
        table[Member].InUse = 1;
        table[Member].DeathState = deathState;
        var party = new Party();
        var pc = new PartyMember();
        pc.TraitWords[(int)trait >> 5] |= 1u << ((int)trait & 31);
        party[Member] = pc;
        return (table, new CharacterSheet(table, party));
    }

    /// <summary>A member in play has its trait (HasTrait_); a usable trait also needs it alive (OKHasTrait_); a slot past 6 or out of play has none.</summary>
    [Fact]
    public void TheSheetAnswersTheTraitTests()
    {
        ITraitQueries alive = SheetWith(Trait.Vampirism).Sheet;
        Assert.True(alive.HasTrait(Member, (int)Trait.Vampirism));
        Assert.True(alive.TraitUsable(Member, (int)Trait.Vampirism));
        Assert.False(alive.HasTrait(Member, (int)Trait.Healer));
        Assert.False(alive.HasTrait(7, (int)Trait.Vampirism));

        ITraitQueries dying = SheetWith(Trait.Vampirism, deathState: 1).Sheet;
        Assert.True(dying.HasTrait(Member, (int)Trait.Vampirism));
        Assert.False(dying.TraitUsable(Member, (int)Trait.Vampirism));

        var (table, sheet) = SheetWith(Trait.Vampirism);
        table[Member].InUse = 0;
        Assert.False(sheet.HasTrait(Member, (int)Trait.Vampirism));
    }

    /// <summary>The walk's stand-ins answer no trait and no spell.</summary>
    [Fact]
    public void TheStandInsAnswerNothing()
    {
        Assert.False(NoTraits.Instance.HasTrait(0, 0));
        Assert.False(NoTraits.Instance.TraitUsable(0, 0));
        Assert.Equal(-1, NoItemSpells.Instance.ItemSpell(5));
    }

    /// <summary>An item's spell id is its row in the spell table; 0 and below none; a creature spell (1000 on) is itself; an id not in the table none.</summary>
    [Fact]
    public void AnItemSpellIsItsRowInTheTable()
    {
        SpellFacts[] spells = [new(10, 1, 0), new(20, 2, 0), new(30, 3, 0)];
        Assert.Equal(1, SpellRules.ItemSpellRow(spells, 20));
        Assert.Equal(-1, SpellRules.ItemSpellRow(spells, 0));
        Assert.Equal(-1, SpellRules.ItemSpellRow(spells, 25));
        Assert.Equal(1013, SpellRules.ItemSpellRow(spells, 1013));
    }

    /// <summary>The walk's log hands every line to the messages and keeps the fight's last 64, oldest first; with no messages it still keeps them.</summary>
    [Fact]
    public void TheCombatLogForwardsAndKeepsTheLast64()
    {
        var messages = new Recorded();
        var log = new CombatLog(messages);
        for (var i = 0; i < 70; i++)
        {
            log.Report(new FightReport(FightLine.Attack, i, 0, 0, 0, 0, 0));
        }
        log.Report(new DeedReport(default, 1, 2));
        log.SmashReport(3, 4);
        log.ShowMessages();
        Assert.Equal(64, log.Reports.Count);
        Assert.Equal(6, log.Reports.First().Mon);
        Assert.Equal(new[] { "fight", "deed", "smash", "show" }, messages.Kinds.Distinct());
        Assert.Equal(73, messages.Kinds.Count);

        var silent = new CombatLog(null);
        silent.Report(new FightReport(FightLine.Attack, 9, 0, 0, 0, 0, 0));
        silent.ShowMessages();
        Assert.Single(silent.Reports);
    }

    // the lines a log was handed, by kind
    private sealed class Recorded : ICombatLog
    {
        public List<string> Kinds { get; } = [];
        public void Report(in FightReport report) => Kinds.Add("fight");
        public void Report(in DeedReport report) => Kinds.Add("deed");
        public void Report(in SpellReport report) => Kinds.Add("spell");
        public void UseReport(int mon, int item, int slot, UseLine line) => Kinds.Add("use");
        public void SpecialDeedReport(int mon, int deed, SpecialDeedLine line) => Kinds.Add("special");
        public void SmashReport(int attacker, int slot) => Kinds.Add("smash");
        public void CastReport(int mon, int target, CastLine line, int spell) => Kinds.Add("cast");
        public void ShowMessages() => Kinds.Add("show");
    }
}
