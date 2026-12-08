using System.Runtime.CompilerServices;
using WW.Content.Tests;
using WW.Content.Text;
using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Text;

namespace WW.Core.Tests.Text;

/// <summary>
/// The fight's text over the real D6STRING.DAT: each report kind uses the combat string the original's sprintf_ uses, with the names in their places, the blow's
/// lines in OutputFightMsg_'s order, and MyName_'s fallback. The expected lines are formatted here from the same strings; no game text is written in the tests.
/// Without a game the tests return early.
/// </summary>
// new: tests of FightText (orig: OpFight_, ExecFight_, MyName_, AttackString_, combat.c)
public sealed class FightTextTests
{
    private sealed class Names : IFightNames
    {
        public IReadOnlyDictionary<int, string>? RecordNames { get; } = new Dictionary<int, string> { [133] = "the summoned imp" };
        public string MemberName(int member) => "Member" + member;
        public string? TemplateName(int mon) => mon == 7 ? "orc" : null;
        public string KindName(int kind) => kind == 1 ? "bites $ hard" : "Kind" + kind;
        public string KindUnknownName(int kind) => "?Kind" + kind;
        public string? OwnItemName(int member, int slot) => "Own" + slot;
        public string PropName(int slot) => "Crate" + slot;
        public string SpellName(int row) => "Spell" + row;
        public int DamageSurvivalLine { get; set; }
    }

    private static (FightText Text, StringTable S, CreatureTable T)? Make([CallerMemberName] string test = "", IFightNames? names = null)
    {
        var files = GameFiles.Find(TextReaders.StringFile, test: test);
        if (files.Count == 0)
        {
            return null;
        }
        var s = TextReaders.ReadStrings(File.ReadAllBytes(files[0]));
        var table = new CreatureTable();
        var party = new Party { [0] = new PartyMember() };
        party[0]!.Items[3].Flags = 8;
        var items = Enumerable.Range(0, 20).Select(_ => new ItemKind()).ToArray();
        items[2].WeaponKind = ItemKind.ThrownWeapon;
        items[3].Category = ItemKind.Ammunition;
        items[4].StyleB = 8;
        items[5].Category = 15;
        return (new FightText(s, table, party, items, names ?? new Names()), s, table);
    }

    private static string F(StringTable s, int k, params object[] a) => CFormat.Sprintf(s.Combat(k), a);

    [Fact]
    public void MyNameFallsBackToTheTemplateThenCombatString214()
    {
        if (Make() is not var (t, s, _))
        {
            return;
        }
        Assert.Equal("Member0", t.MyName(0));
        Assert.Equal("orc", t.MyName(7));
        Assert.Equal(s.Combat(214), t.MyName(8));
    }

    [Fact]
    public void ItemNameTakesTheHoldersView()
    {
        if (Make() is not var (t, _, _))
        {
            return;
        }
        Assert.Equal("Kind6", t.ItemName(7, 6, 0));
        Assert.Equal("?Kind6", t.ItemName(0, 6, 0));
        Assert.Equal("Own3", t.ItemName(0, 6, 3));
    }

    [Fact]
    public void AttackStringPutsTheTargetAtTheDollar()
    {
        if (Make() is not var (t, s, _))
        {
            return;
        }
        Assert.Equal(F(s, 62, "bites ", "Member0") + "  hard", t.AttackString(0, "bites $ hard"));
        Assert.Equal(F(s, 63, "bites ", s.Text(FightText.ArticleBase + 1), "orc"), t.AttackString(7, "bites $"));
        Assert.Equal(s.Text(FightText.ArticleBase), t.Article("bear"));
        Assert.Equal("plain", t.AttackString(7, "plain"));
    }

    [Fact]
    public void AttackLinesUseTheWeaponsString()
    {
        if (Make() is not var (t, s, table))
        {
            return;
        }
        string W(int v) => s.Text(FightText.WeaponVerbBase + v);
        // a plain weapon, a thrown one, a bow's ammunition, a natural weapon (verb -1), the special blow
        Assert.Equal([F(s, 70, "orc", F(s, 67, W(1), "Kind6"))], t.Fight(new FightReport(FightLine.Attack, 7, 0, 6, 0, 1, 0)));
        Assert.Equal([F(s, 70, "orc", F(s, 68, W(4), "Kind2"))], t.Fight(new FightReport(FightLine.Attack, 7, 0, 2, 0, 1, 0)));
        Assert.Equal([F(s, 70, "orc", F(s, 69, W(5), "Kind3"))], t.Fight(new FightReport(FightLine.Attack, 7, 0, 3, 0, 0, 0)));
        Assert.Equal([F(s, 70, "orc", F(s, 62, "bites ", "Member0") + "  hard")], t.Fight(new FightReport(FightLine.Attack, 7, 0, 1, 0, -1, 0)));
        Assert.Equal([F(s, 70, "orc", F(s, 161, "Kind6"))], t.Fight(new FightReport(FightLine.Attack, 7, 0, 6, 0, 0, 1)));
        // a stab shown as a stab, and one that fell back to a swing
        table[7].ActionAnimation = 57;
        Assert.Equal([F(s, 70, "orc", F(s, 66, W(1), "Kind4"))], t.Fight(new FightReport(FightLine.Attack, 7, 0, 4, 0, 1, 0)));
        table[7].ActionAnimation = 51;
        Assert.Equal([F(s, 70, "orc", F(s, 65, W(1), "Kind4"))], t.Fight(new FightReport(FightLine.Attack, 7, 0, 4, 0, 1, 0)));
        Assert.Equal([F(s, 64, "Member0")], t.Fight(new FightReport(FightLine.NoAmmunition, 0, 7, 0, 0, -1, 0)));
        Assert.Equal([F(s, 199, "orc", s.Combat(203))], t.Fight(new FightReport(FightLine.Spoiled, 7, -1, 0, 0, 199, 9)));
    }

    [Fact]
    public void ABlowsLinesComeInOutputFightMsgsOrder()
    {
        if (Make() is not var (t, s, table))
        {
            return;
        }
        table[7].DeathState = 3;
        var lines = t.Blow(new BlowMessage(BlowLine.Hit, -1, 12, true), 0, 7, 6, false, ["effect"], hurtWroteLine: true, brokenArmor: 9);
        Assert.Equal([F(s, 85, "orc", 12), "effect", F(s, 75, "orc", "?Kind9"), F(s, 1, "orc"), F(s, 81, "Member0", "?Kind6")], lines);
        Assert.Equal([F(s, 94, "orc", s.Text(FightText.ParryWordBase + 2))], t.Blow(new BlowMessage(BlowLine.Parried, 2, 0, false), 0, 7, 6, true));
        Assert.Equal([F(s, 76, "Member0")], t.Blow(new BlowMessage(BlowLine.OutOfReach, -1, 0, false), 0, 7, 6, false));
        // a missile that missed by its hit mode has its own line (ExecMissile_ writes combatstr[87]); a plain miss keeps [92]
        Assert.Equal([F(s, 87, "Member0")], t.Blow(new BlowMessage(BlowLine.MissedByMode, -1, 0, false), 0, 7, 6, true));
        Assert.Equal([F(s, 92, "Member0")], t.Blow(new BlowMessage(BlowLine.Miss, -1, 0, false), 0, 7, 6, true));
        Assert.Equal([F(s, 85, "orc", 120)], t.Blow(new BlowMessage(BlowLine.Unhurt, -1, 120, false), 0, 7, 6, false));
    }

    [Fact]
    public void AnEffectsLineIsTheOneItsRuleWrote()
    {
        var names = new Names();
        if (Make(names: names) is not var (t, s, table))
        {
            return;
        }
        // StoneMonster_: combatstr[139] when it turned the creature to stone (Special 1), [11] when it resisted
        Assert.Equal([F(s, 139, "orc")], t.Fight(new FightReport(FightLine.Effect, 7, 0, 0, 0, 8, 1)));
        Assert.Equal([F(s, 11, "orc")], t.Fight(new FightReport(FightLine.Effect, 7, 0, 0, 0, 8, 0)));
        // SlayMonster_'s buffers: the report's Special is the SlayLine it wrote
        Assert.Equal([F(s, 141, "orc")], t.Fight(new FightReport(FightLine.Effect, 7, 0, 0, 0, 9, (int)SlayLine.Struck)));
        Assert.Equal([F(s, 140, "orc")], t.Fight(new FightReport(FightLine.Effect, 7, 0, 0, 0, 9, (int)SlayLine.Resisted)));
        Assert.Equal([F(s, 142, "orc")], t.Fight(new FightReport(FightLine.Effect, 7, 0, 0, 0, 9, (int)SlayLine.Died)));
        // DamageMonster_'s line in the caller's buffer: the survival's when the victim lived on, else the death's
        names.DamageSurvivalLine = 131;
        Assert.Equal([F(s, 131, "orc")], t.Fight(new FightReport(FightLine.Death, 7, -1, 0, 0, -1, 0)));
        names.DamageSurvivalLine = 163;
        Assert.Equal(F(s, 163, "orc"), t.DamageLine(7));
        Assert.Equal([F(s, 163, "orc")], t.Spell(new SpellReport(SpellLineKind.Effect, 0, 7, 0)));
        names.DamageSurvivalLine = 0;
        Assert.Equal([F(s, 1, "orc")], t.Spell(new SpellReport(SpellLineKind.Effect, 0, 7, 0)));
        Assert.Equal([F(s, 1, "orc")], t.Fight(new FightReport(FightLine.Death, 7, -1, 0, 0, -1, 0)));
        Assert.Equal([F(s, 0, "Member0")], t.Fight(new FightReport(FightLine.Death, 0, -1, 0, 0, -1, 0)));
        // a special deed: the cast line, or the resisted one in its place
        Assert.Equal([F(s, 172, "orc")], t.SpecialDeed(7, 0, SpecialDeedLine.Resisted));
    }

    [Fact]
    public void DeedsUsesSmashesAndSpellsNameTheirStrings()
    {
        if (Make() is not var (t, s, table))
        {
            return;
        }
        table[8].Species = 4;
        Assert.Equal([F(s, 105, "orc")], t.Deed(new DeedReport(DeedLine.StealNoticed, 7, -1, 8)));
        Assert.Equal([F(s, 108, "orc")], t.Deed(new DeedReport(DeedLine.StealFailed, 7, 0, 9)));
        Assert.Equal([F(s, 167, "orc")], t.Deed(new DeedReport(DeedLine.Hidden, 7, -1)));
        Assert.Equal([F(s, 52, "Member0", "?Kind6")], t.Use(0, 6, 0, UseLine.Used));
        Assert.Equal([F(s, 224, "orc", "Kind5")], t.Use(7, 5, 0, UseLine.Used));
        Assert.Equal([F(s, 170, "orc")], t.SpecialDeed(7, 1, SpecialDeedLine.Cast));
        Assert.Equal([F(s, 189, "orc", "Crate4")], t.Smash(7, 4));
        Assert.Equal([F(s, 158, 3, "the summoned imp")], t.Spell(new SpellReport(SpellLineKind.Summoned, 158, 133, 3)));
        Assert.Equal([F(s, 158, 1, s.Text(5162))], t.Spell(new SpellReport(SpellLineKind.Summoned, 158, 900, 1)));
        Assert.Equal([F(s, 225, "orc", 20)], t.Spell(new SpellReport(SpellLineKind.Text, 225, 7, 20)));
        Assert.Equal([F(s, 142, "orc")], t.Spell(new SpellReport(SpellLineKind.Slay, (int)SlayLine.Died, 7, 0)));
        Assert.Equal([CFormat.Sprintf(s.Text(FightText.CreatureTextBase + 58), "orc", 3)], t.Fight(new FightReport(FightLine.Poisoned, 7, -1, 0, 0, -1, 3)));
    }

    [Fact]
    public void ACastNamesItsSpellOrAbilityAndAFailureIsJoinedOn()
    {
        if (Make() is not var (t, s, _))
        {
            return;
        }
        // a spell: combatstr[38] with the caster and the spell's name; a fizzle or a spoiled cast joins combatstr[166] or [51] to it (strcat, one line)
        Assert.Equal([F(s, 38, "Member0", "Spell12")], t.Cast(0, 7, CastLine.Cast, 12));
        Assert.Equal([F(s, 38, "Member0", "Spell12") + s.Combat(166)], t.Cast(0, 7, CastLine.Fizzled, 12));
        Assert.Equal([F(s, 38, "orc", "Spell3") + s.Combat(51)], t.Cast(7, 0, CastLine.Spoiled, 3));
        // abilities by OpSpell_'s jump table; 1005 and those above 1046 take combatstr[50]
        Assert.Equal([F(s, 39, "orc")], t.Cast(7, 0, CastLine.Cast, 1000));
        Assert.Equal([F(s, 217, "orc")], t.Cast(7, 0, CastLine.Cast, 1046));
        Assert.Equal([F(s, 50, "orc")], t.Cast(7, 0, CastLine.Cast, 1005));
        Assert.Equal([F(s, 50, "orc")], t.Cast(7, 0, CastLine.Cast, 1047));
        // the charm names a party member target, else not; 1017 names any target
        Assert.Equal([F(s, 191, "orc", "Member0")], t.Cast(7, 0, CastLine.Cast, 1014));
        Assert.Equal([F(s, 192, "orc")], t.Cast(7, 8, CastLine.Cast, 1014));
        Assert.Equal([F(s, 192, "orc")], t.Cast(7, -1, CastLine.Cast, 1014));
        Assert.Equal([F(s, 215, "orc", "Member0")], t.Cast(7, 0, CastLine.Cast, 1017));
        Assert.Equal([F(s, 216, "orc")], t.Cast(7, -1, CastLine.Cast, 1017));
    }
}
