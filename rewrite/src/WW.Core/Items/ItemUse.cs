using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Fight;

namespace WW.Core.Items;

/// <summary>What an invoked item taught.</summary>
/// <param name="What">Which of the four teachings (the item kind's invoke kind).</param>
/// <param name="Number">The ability, skill, trait or spell id it taught.</param>
/// <param name="Row">A spell's row in the spell table.</param>
/// <param name="School">A spell's school (its type string).</param>
/// <param name="Practised">A skill the member already had points in (its second line says so).</param>
// orig: InvokeTheItem_ (pcinvent.c); the values its four branches build the box's two lines from
public readonly record struct Teaching(int What, int Number, int Row, int School, bool Practised);

/// <summary>What using items and wearing cursed ones call that is not theirs.</summary>
// new: the seams of ItemUse, by the original callee each stands for
public interface IItemUseSeams
{
    /// <summary>The item box shows what an invoked item taught (its words are GameLines.Taught's) for four seconds.</summary>
    // orig: InvokeTheItem_ (pcinvent.c) seam: its sprintf into gItemBoxMessage and the timer
    void Taught(int kind, Teaching how);

    /// <summary>A worn slot is drawn again.</summary>
    // orig: RedrawEquipSlot_ (pcinvent.c) seam: the screen
    void RedrawWornSlot(PartyMember member, int slot);

    /// <summary>
    /// A line of the fight's log about a member (a curse took an ability or life, or killed it); <paramref name="value"/> is the ability lost, the points of
    /// life lost, or the worn slot of the cursed item.
    /// </summary>
    // orig: CombatMessage_ (combat.c) seam: messages (MyName_, InvName_, sprintf_ are the text's)
    void CurseLine(int member, CurseLine line, int value);

    /// <summary>A curse kills the member: the fight's damage of 1,000 with no attacker.</summary>
    // orig: DamageMonster_ (combat.c) seam: the fight's (C# in Fight.Damage; for the merge, wire it)
    void CurseKills(int member);

    /// <summary>The member's sheet is told to the others.</summary>
    // orig: NetMsg_PCDATA_ (network.c) seam: the network
    void TellSheet(int member);

    /// <summary>The member's creature takes the ability's new score (the creature's copy at +0x1CC).</summary>
    // orig: CheckPCItemCurses_ (d6spoke.c) seam: the creature's abilities are the Creatures' (only Strength is named there)
    void CopyAbilityToCreature(int member, int ability, short score);

    /// <summary>The character sheet's trait tests (<c>HasTrait_</c>, <c>OKHasTrait_</c>).</summary>
    // new: the one service in place of the per-caller HasTrait_ and OKHasTrait_ seams
    ITraitQueries Traits { get; }
}

/// <summary>The fight's log lines of the curses.</summary>
// orig: CheckPCItemCurses_ (d6spoke.c); the strings it formats
public enum CurseLine
{
    /// <summary>An ability was lost.</summary>
    AbilityLost,
    /// <summary>One point of the most hit points was lost.</summary>
    LifeLostOne,
    /// <summary>Points of the most hit points were lost.</summary>
    LifeLost,
    /// <summary>A cursed item drains a hit point.</summary>
    Drained,
    /// <summary>A cursed item killed the member.</summary>
    Killed,
}

/// <summary>
/// Using items: invoking one that teaches (an ability, a skill, a trait, a spell), the list of what a member can use, and what worn items do as time goes
/// by (regeneration, cursed items that drain, the draining affliction).
/// </summary>
// orig: InvokeTheItem_ (pcinvent.c), MakeUseItemList_, CheckPCItemCurses_ (d6spoke.c), GivePCTrait_ (pcskill.c)
// orig: LearnSpell_ (pccreate.c), PCInRobes_ (pcmodel.c)
// as the original behaves; tests: WW.FunctionTests ItemAdapters
public sealed class ItemUse(IReadOnlyList<ItemKind> kinds, IReadOnlyList<SpellPlace> spells, Func<int, int> itemSpell, Equipment equipment, CreatureTable table,
    IReadOnlyList<PartyMember?> party, GameRandom random, IItemNoticeSeams notices, IItemUseSeams seams)
{
    /// <summary>Flag (instance +4): invoked once; it cannot teach again.</summary>
    public const byte Invoked = 0x10;
    /// <summary>The kinds of invocation (kind +0x34).</summary>
    public const byte TeachesAbility = 1, TeachesSkill = 2, GivesTrait = 3, TeachesSpell = 4;

    private const int AbilityCap = 24, SkillLevelCap = 12, SkillStep = 100, Traits = 0x42, SpellIds = 105, AbilityCount = 8, Skills = 0x21;
    private const short LeastMana = 20, ManaStep = 10;

    /// <summary>
    /// The member invokes the item in a slot: an item invoked before only fails; else it teaches by its kind (an ability point up to 24, 100 skill points
    /// while the skill's level is below 12, a trait, a spell with its school's most mana), is marked invoked, and is used up if its kind says so (the
    /// member's worn items are then worked out again).
    /// </summary>
    // orig: InvokeTheItem_ (pcinvent.c); as the original behaves; C: a teaching that did nothing still marks the item invoked and shows the failure;
    // the screen's flags gNewEquipmentFlag and gNewPCInRobesFlag (PCInRobes_) are the sheet's (InventoryBook.Turn)
    public void Invoke(PartyMember member, int slot, bool statusScreen)
    {
        var it = member.Items[slot];
        var kind = it.Id;
        if (kind == 0)
        {
            return;
        }
        if ((it.Flags & Invoked) != 0)
        {
            notices.Notice(ItemNotice.Failed);
            return;
        }
        var k = kinds[kind];
        var p = k.InvokeParameter;
        var taught = false;
        int row = 0, school = 0;
        var practised = false;
        switch (k.InvokeKind)
        {
            case TeachesAbility:
                if (p < AbilityCount && member.Abilities[p] < AbilityCap)
                {
                    member.Abilities[p]++;
                    taught = true;
                }
                break;
            case TeachesSkill:
                if (p is > 0 and < Skills && member.BaseSkillLevel(p) < SkillLevelCap)
                {
                    practised = member.SkillPoints[p] > 0;
                    member.SkillPoints[p] += SkillStep;
                    taught = true;
                }
                break;
            case GivesTrait:
                if (p < Traits)
                {
                    member.TraitWords[p >> 5] |= 1u << (p & 31);
                    taught = true;
                }
                break;
            case TeachesSpell:
                if (p is > 0 and <= SpellIds)
                {
                    LearnSpell(member, p);
                    row = itemSpell(p);
                    school = spells[row].School;
                    var mana = spells[row].Mana;
                    var most = member.MaxMana[school];
                    var raised = (short)(most + ManaStep);
                    most = most == 0 ? (mana < LeastMana ? LeastMana : mana) : raised < mana ? mana : raised;
                    member.MaxMana[school] = most;
                    if (!statusScreen)
                    {
                        member.Mana[school] = most;
                    }
                    taught = true;
                }
                break;
        }
        it.Flags |= Invoked;
        if (k.InvokeConsumes != 0)
        {
            it.Id = 0;
            equipment.Wear(member);
            if (slot is >= Equipment.FirstWorn and <= Equipment.Slots)
            {
                seams.RedrawWornSlot(member, slot);
            }
        }
        if (taught)
        {
            seams.Taught(kind, new Teaching(k.InvokeKind, p, row, school, practised));
        }
        else
        {
            notices.Notice(ItemNotice.Failed);
        }
    }

    /// <summary>The member learns a spell: its bit in the spells known of its school and level.</summary>
    // orig: LearnSpell_ (pccreate.c); as the original behaves: the first row of the id, any id (no range test); an id not in the table teaches nothing
    public void LearnSpell(PartyMember member, int id) => LearnSpell(member, spells, id);

    /// <summary>The member learns a spell of a spell table (party creation's, with no item rules).</summary>
    // orig: LearnSpell_ (pccreate.c); as the original behaves, as above
    public static void LearnSpell(PartyMember member, IReadOnlyList<SpellPlace> spells, int id)
    {
        foreach (var s in spells)
        {
            if (s.Id == id)
            {
                member.SpellsKnown[s.School * PartyMember.SpellWordsPerSchool + s.Level] |= 1u << (s.Slot - 1);
                return;
            }
        }
    }

    /// <summary>
    /// The slots a member can use, in the use menu's order: with <paramref name="mode"/> 0, the belt (75 to 77), the pack's usable items of types 0 and
    /// 9, the pack's other usable items, the pack's items with a spell in them, then the worn ones; with mode 1, every pack slot that holds an item.
    /// </summary>
    // orig: MakeUseItemList_ (d6spoke.c); as the original behaves; the list is the use menu's global (gUseItemCount and its slots)
    public List<int> UseList(PartyMember member, int mode)
    {
        var list = new List<int>();
        var items = member.Items;
        if (mode == 1)
        {
            for (var s = 0; s < Equipment.PackSlots; s++)
            {
                if (items[s].Id != 0)
                {
                    list.Add(s);
                }
            }
            return list;
        }
        if (mode != 0)
        {
            return list;
        }
        for (var s = Equipment.FirstBelt; s <= Equipment.LastBelt; s++)
        {
            if (items[s].Id != 0)
            {
                list.Add(s);
            }
        }
        bool Usable(int s, int id) => equipment.Restricted(member, id) < 1;
        for (var s = 0; s < Equipment.PackSlots; s++)
        {
            var id = items[s].Id;
            if (id != 0 && kinds[id].Category is 0 or Potion && kinds[id].UseKind > 0 && Usable(s, id))
            {
                list.Add(s);
            }
        }
        for (var s = 0; s < Equipment.PackSlots; s++)
        {
            var id = items[s].Id;
            if (id != 0 && kinds[id].Category is not (0 or Potion) && kinds[id].UseKind > 0 && Usable(s, id))
            {
                list.Add(s);
            }
        }
        for (var s = 0; s < Equipment.PackSlots; s++)
        {
            var id = items[s].Id;
            if (id != 0 && items[s].Spell > 0 && kinds[id].UseKind == 0 && Usable(s, id))
            {
                list.Add(s);
            }
        }
        for (var s = Equipment.FirstWorn; s < Equipment.Slots; s++)
        {
            var id = items[s].Id;
            if (s is >= Equipment.FirstBelt and <= Equipment.LastBelt || id == 0)
            {
                continue;
            }
            if ((items[s].Spell > 0 || kinds[id].UseKind > 0) && Usable(s, id))
            {
                list.Add(s);
            }
        }
        return list;
    }

    private const short Potion = 9;

    /// <summary>The rules the game plays with (Classic when none is given): the worn items' tick asks switch H-4b.</summary>
    public RuleSets.GameRules GameRules { get; set; } = RuleSets.GameRules.Classic;

    // a cursed kind's drain period: its own; with switch H-4b on (Fixed) a period of 0 is the most common period of the draining cursed kinds in the data
    // BUG: the Vampire's Ring (200) and the Stone of Clover (261) have period 0: the CD game divided by it and crashed, v1.00 skips them (CheckPCItemCurses_'s
    // jl), so their curse never comes; their meant period is unknown. When no period is the most common alone, the Ludmeister mod's 10 (cdmod.md)
    private int CursePeriod(ItemKind k) =>
        k.CurseTicks >= 1 || !GameRules.IsOn(RuleSets.RuleSwitches.CursePeriodFromData) ? k.CurseTicks : _commonCursePeriod ??= CommonCursePeriod(kinds);

    private int? _commonCursePeriod;

    /// <summary>The most common curse period of the draining cursed kinds (cursed 1, effect 1, period 1 or more); the fallback 10 when none is most common alone.</summary>
    // new: switch H-4b's period, from the data (in the shipped data periods 2 and 30 come 4 times each: the fallback)
    public static int CommonCursePeriod(IReadOnlyList<ItemKind> kinds)
    {
        var counts = kinds.Where(k => k is { Cursed: 1, CurseEffect: 1, CurseTicks: >= 1 }).GroupBy(k => (int)k.CurseTicks).Select(g => (Period: g.Key, Count: g.Count()))
            .OrderByDescending(p => p.Count).ToList();
        return counts.Count > 0 && (counts.Count == 1 || counts[0].Count > counts[1].Count) ? counts[0].Period : FallbackCursePeriod;
    }

    private const int FallbackCursePeriod = 10;

    /// <summary>
    /// What a member's state and worn items do at a tick: the draining affliction may take an ability point or some of the most hit points once in 360
    /// minutes on average; every third tick a worn item's regeneration heals; a worn cursed item of the draining kind takes a hit point at its own pace,
    /// and kills at the last. Returns 1 when something changed (3 when a curse drained).
    /// </summary>
    // orig: CheckPCItemCurses_ (d6spoke.c)
    // as the original behaves; C: the minute is the world clock's seconds / 60, unsigned; each draw is the original's, in its order
    public int WornTick(int memberNumber, int tick, uint worldSeconds)
    {
        var member = party[memberNumber]!;
        var c = table[memberNumber];
        var changed = 0;
        var minute = (int)(worldSeconds / 60);
        if (c.Afflictions[Affliction.Diseased] != 0)
        {
            if (minute % DrainPeriod == random.Next(DrainPeriod))
            {
                var a = random.Next(AbilityCount);
                if (member.Abilities[a] > 1)
                {
                    seams.CurseLine(memberNumber, CurseLine.AbilityLost, a);
                    member.Abilities[a]--;
                    seams.CopyAbilityToCreature(memberNumber, a, member.Abilities[a]);
                    changed = 1;
                }
            }
            if (minute % DrainPeriod == random.Next(DrainPeriod) && member.MaxHitPoints > 1)
            {
                var lost = random.Next(3) + 1;
                if (member.MaxHitPoints - lost < 1)
                {
                    lost = member.MaxHitPoints - 1;
                }
                seams.CurseLine(memberNumber, lost == 1 ? CurseLine.LifeLostOne : CurseLine.LifeLost, lost);
                var most = (short)(member.MaxHitPoints - lost);      // C: 16-bit subtractions, compared signed
                member.MaxHitPoints = most < 1 ? (short)1 : most;
                var now = (short)(c.MemberHitPoints - lost);
                c.MemberHitPoints = now < 1 ? (short)1 : now;
                c.MaxHitPoints = member.MaxHitPoints;
                c.HitPoints = c.MemberHitPoints;
                changed |= 1;
            }
            if (changed != 0)
            {
                seams.TellSheet(memberNumber);
            }
        }
        for (var s = Equipment.FirstWorn; s < Equipment.Slots; s++)
        {
            var it = member.Items[s];
            if (it.Id == 0)
            {
                continue;
            }
            if (it.Regeneration > 0 && !seams.Traits.TraitUsable(memberNumber, (int)Trait.Vampirism) && tick % 3 == 0)
            {
                var healed = (short)(c.MemberHitPoints + it.Regeneration);
                c.MemberHitPoints = healed > member.MaxHitPoints ? member.MaxHitPoints : healed;
                c.HitPoints = c.MemberHitPoints;
                changed |= 1;
            }
            var k = kinds[it.Id];
            var period = CursePeriod(k);
            if ((it.Flags & InventoryItem.CursedWorn) == 0 || k.Cursed != 1 || k.CurseEffect != 1 || period < 1 || tick % period != 0)
            {
                continue;
            }
            if (c.HitPoints > 1)
            {
                c.HitPoints--;
                c.MemberHitPoints = c.HitPoints;
                seams.CurseLine(memberNumber, CurseLine.Drained, s);
            }
            else
            {
                c.HitPoints = 1;
                seams.CurseKills(memberNumber);
                if (c.DeathState != 0)
                {
                    seams.CurseLine(memberNumber, CurseLine.Killed, s);
                }
            }
            changed |= 3;
        }
        return changed;
    }

    private const int DrainPeriod = 360;
}
