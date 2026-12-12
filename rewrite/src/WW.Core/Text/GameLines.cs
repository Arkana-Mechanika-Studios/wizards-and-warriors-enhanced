using WW.Core.Events;
using WW.Core.Items;
using WW.Core.Fight;

namespace WW.Core.Text;

/// <summary>
/// The dialog window's lines that rules other than the fight write (events, traps, trades, mind reading ...): each is a string of the game's own table formatted as
/// the original's <c>sprintf_</c> does, in the argument order the original gives. The rules say which line and with what; this class owns the texts.
/// </summary>
// new: the game's strings in place of the English paraphrases the walk wrote
// orig: LoadStrings_ (d6string.c), _spokestr (d6string.c), _combatstr (d6string.c)
// spokestr is string 5000 + n, combatstr 3400 + n, abilstr 1100 + n, epowerstr 2400 + n
public sealed class GameLines(StringTable strings, FightText names)
{
    private const int Poisons = 7;
    private const int SpokeBase = 5000, AbilityNames = 1100, TraitNames = 2400;

    // spokestr numbers of the event hazards' lines (the pointers at spokestr +0xC8 to +0xDC and +0x15C)
    private const int PoolVitalizes = 50, PoolPoisons = 51, FireBurns = 52, FireHeals = 53, LavaBurns = 54, EventDamage = 55, FireProtected = 87;

    // combatstr numbers of a shrine's lines (the pointers at combatstr +0x2CC to +0x2DC)
    private const int GainsHitPoints = 179, LosesHitPoints = 180, GainsAbility = 181, GainsTrait = 183;

    // combatstr numbers of an NPC script's change lines (the pointers at combatstr +0x2C4 to +0x2EC), skillstr 1800 + n
    private const int GainsHitPointsByScript = 177, LosesHitPointsByScript = 178, GainsMostHitPoints = 179, LosesMostHitPoints = 180, AbilityRaised = 181, AbilityLowered = 182,
        TraitGiven = 183, TraitTaken = 184, SpellGiven = 185, SpellTaken = 186, SkillRaised = 187, SkillNames = 1800;

    /// <summary>
    /// The line an NPC script's MODPC shows for a change (kinds 1 to 9; poison's is the poisoning's own): a sign picks the hit points' text, an ability, trait or skill
    /// is named by its number, a spell by its row in the spell table.
    /// </summary>
    /// <param name="kind">The MODPC kind.</param>
    /// <param name="who">The member changed.</param>
    /// <param name="value">The amount (kinds 1 and 2), the ability, trait or skill number, or the spell's row.</param>
    // orig: ExecuteCode_ (npc.c); MODPC: combatstr 177 to 187 with the name and the amount, or abilstr, epowerstr, the spell or skillstr
    public string? NpcChange(int kind, int who, int value)
    {
        var name = names.MyName(who);
        return kind switch
        {
            1 => CFormat.Sprintf(strings.Combat(value < 0 ? LosesHitPointsByScript : GainsHitPointsByScript), name, value),
            2 => CFormat.Sprintf(strings.Combat(value < 0 ? LosesMostHitPoints : GainsMostHitPoints), name, value),
            3 => CFormat.Sprintf(strings.Combat(AbilityRaised), name, strings.Text(AbilityNames + value)),
            4 => CFormat.Sprintf(strings.Combat(AbilityLowered), name, strings.Text(AbilityNames + value)),
            5 => CFormat.Sprintf(strings.Combat(TraitGiven), name, strings.Text(TraitNames + value)),
            6 => CFormat.Sprintf(strings.Combat(TraitTaken), name, strings.Text(TraitNames + value)),
            7 => CFormat.Sprintf(strings.Combat(SpellGiven), name, names.SpellName(value)),
            8 => CFormat.Sprintf(strings.Combat(SpellTaken), name, names.SpellName(value)),
            9 => CFormat.Sprintf(strings.Combat(SkillRaised), name, strings.Text(SkillNames + value)),
            _ => null,
        };
    }

    private string Spoke(int n, params object[] args) => CFormat.Sprintf(strings.Text(SpokeBase + n), args);

    /// <summary>
    /// An event's line for a member, or none: the pools', fires' and shrines' texts and the damage line of a DAMAGEPC.
    /// <see cref="EventLine.CalleeLine"/> is the line the damage or the poison wrote itself (the death's, or the poison's).
    /// </summary>
    /// <param name="line">Which line.</param>
    /// <param name="who">The creature slot the event acts on.</param>
    /// <param name="value">The amount, the ability's or the trait's number.</param>
    // orig: ExecuteEventCode_, InPool_, InFire_ (events.c)
    // hit points (a gain above 0, a loss below, 0 sends the last text again), then ability, trait, and DAMAGEPC's damage
    // as the original behaves; UNCERTAIN: a hit-points line of 0 sends the global text buffer as it stands (what earlier code left there): nothing is shown
    public IReadOnlyList<string> Event(EventLine line, int who, int value)
    {
        var name = names.MyName(who);
        return line switch
        {
            EventLine.BlessingHitPoints when value > 0 => [CFormat.Sprintf(strings.Combat(GainsHitPoints), name, value)],
            EventLine.BlessingHitPoints when value < 0 => [CFormat.Sprintf(strings.Combat(LosesHitPoints), name, value)],
            EventLine.BlessingAbility => [CFormat.Sprintf(strings.Combat(GainsAbility), name, strings.Text(AbilityNames + value))],
            EventLine.BlessingTrait => [CFormat.Sprintf(strings.Combat(GainsTrait), name, strings.Text(TraitNames + value))],
            EventLine.Damage => [Spoke(EventDamage, name, value)],
            // DamageMonster_'s text buffer: the death's line (or the last stand's); PoisonMonster_'s: combatstr 71 (FightText's effect line of the poison, verb 7)
            EventLine.CalleeLine => names.Fight(new FightReport(FightLine.Death, who, -1, 0, 0, -1, 0)),
            EventLine.PoisonLine => names.Fight(new FightReport(FightLine.Effect, who, -1, 0, 0, Poisons, 0)),
            EventLine.PoolRestores => [Spoke(PoolVitalizes, name)],
            EventLine.PoolPoisons => [Spoke(PoolPoisons, name)],
            EventLine.FireBurns => [Spoke(FireBurns, name)],
            EventLine.FireHeals => [Spoke(FireHeals, name)],
            EventLine.LavaBurns => [Spoke(LavaBurns, name)],
            EventLine.FireProtected => [Spoke(FireProtected, name)],
            _ => [],
        };
    }

    // ---- traps and locks (traps.c) ----

    private const int PrefixCapital = 3900, TrapNames = 9900, ObjectName = 83;

    /// <summary>A box's name for the trap lines: the item's unknown name, the prop's name, or "Object"; the composition sets it.</summary>
    // orig: PryTheBox_ (traps.c)
    // the tag's item (bit 0x40000000: the record's +0x16), else the prop (bit 0x8000000: its name), else spokestr 83
    public Func<int, string> BoxName { get; set; } = _ => string.Empty;

    /// <summary>A trap's or lock's line; the trap line names the trap kind, the box lines name the box by its tag.</summary>
    /// <param name="line">Which line.</param>
    /// <param name="member">Who.</param>
    /// <param name="what">The trap's kind (Blown, Disarmed) or the box's tag (Pried, NotPried, SprungFromAfar).</param>
    // orig: BlowTheTrap_, PryTheBox_, ExamineTrap_, DisarmTheTrap_, SetOffTheTrap_ (traps.c)
    // the strings and their arguments as the original behaves; UNCERTAIN: the trap kinds' names (gTrapName) are string 9900 + kind, the only run of fourteen trap names
    public string Trap(TrapLine line, int member, int what)
    {
        var name = names.MyName(member);
        // the trap's kind names Blown's and Disarmed's trap; the other lines carry a box's tag there
        var trap = line is TrapLine.Blown or TrapLine.Disarmed ? strings.Text(TrapNames + what) : string.Empty;
        return line switch
        {
            TrapLine.Blown => Spoke(81, name, strings.Text(PrefixCapital + (names.Article(trap) == strings.Text(FightText.ArticleBase + 1) ? 1 : 0)), trap),
            TrapLine.Pried => Spoke(157, BoxLabel(what)),
            TrapLine.NotPried => Spoke(158, BoxLabel(what)),
            TrapLine.Jammed => strings.Text(SpokeBase + 143),
            TrapLine.Disarmed => Spoke(85, name, trap),
            TrapLine.NoTrap => Spoke(115, name),
            TrapLine.NothingQuiet => Spoke(141, name),
            TrapLine.JammedNow => Spoke(144, name),
            TrapLine.StillShutQuiet => Spoke(145, name),
            TrapLine.StillShut => Spoke(84, name),
            TrapLine.SprungFromAfar => Spoke(142, name, BoxLabel(what)),
            _ => string.Empty,
        };
    }

    private string BoxLabel(int tag) => BoxName(tag) is { Length: > 0 } n ? n : strings.Text(SpokeBase + ObjectName);

    // ---- trades, gifts, curses, rest, falls, refusals ----

    /// <summary>A trade's line: the member buys or sells an item for a price (a plain decimal), or the NPC does not take it.</summary>
    // orig: NPCBuyItem_, NPCSellItem_ (npc.c); combatstr 175 and 176 (%s buys/sells %s for $%s), 60 (%s doesn't take %s)
    public string Trade(TradeLine line, int member, string item, int price) => line switch
    {
        TradeLine.Bought => CFormat.Sprintf(strings.Combat(175), names.MyName(member), item, price.ToString(System.Globalization.CultureInfo.InvariantCulture)),
        TradeLine.Sold => CFormat.Sprintf(strings.Combat(176), names.MyName(member), item, price.ToString(System.Globalization.CultureInfo.InvariantCulture)),
        TradeLine.PouchNotEmpty => Items.PouchLines.Say(Items.PouchLines.NotEmpty, names.MyName(member), item),
        _ => CFormat.Sprintf(strings.Combat(60), names.MyName(member), item),
    };

    /// <summary>A fall's damage line.</summary>
    // orig: FallDamage_ (combat.c); combatstr 9 (%s takes %d damage!)
    public string Fall(int member, int amount) => CFormat.Sprintf(strings.Combat(9), names.MyName(member), amount);

    /// <summary>
    /// A curse's line: an ability lost (combatstr 205 with its name), one or more points of life lost (206, 207 with the count), or a cursed item draining or
    /// killing the member (spokestr 125, 124 with the item's name, <paramref name="item"/>).
    /// </summary>
    // orig: CheckPCItemCurses_ (d6spoke.c); as the original behaves: sprintf_(zStr, fmt, MyName_, abilstr[a] | count | InvName_), then CombatMessage_
    public string Curse(Items.CurseLine line, int member, int value, string item) => line switch
    {
        Items.CurseLine.AbilityLost => CFormat.Sprintf(strings.Combat(205), names.MyName(member), strings.Text(AbilityNames + value)),
        Items.CurseLine.LifeLostOne => CFormat.Sprintf(strings.Combat(206), names.MyName(member), value),
        Items.CurseLine.LifeLost => CFormat.Sprintf(strings.Combat(207), names.MyName(member), value),
        Items.CurseLine.Drained => Spoke(125, names.MyName(member), item),
        _ => Spoke(124, names.MyName(member), item),
    };

    /// <summary>The vampire's rest lines: dead of bloodthirst, or dying of it.</summary>
    // orig: RestUp_ (d6spoke.c); spokestr 88 and 89
    public string Vampire(int member, bool dead) => Spoke(dead ? 88 : 89, names.MyName(member));

    /// <summary>The line of a refused selection: the member is possessed (charmed) or insane.</summary>
    // orig: SelectNewPC_ (d6spoke.c); combatstr 150 (%s possessed by Twisted Master!) and 154 (%s is insane!)
    public string Refusal(int member, bool charmed) => CFormat.Sprintf(strings.Combat(charmed ? 150 : 154), names.MyName(member));

    /// <summary>The phase clock toggle's line.</summary>
    // orig: Cmd_TogglePhaseClock_ (cmd.c); strings 2900 (Turn-Base Mode *ON*) and 2901 (Real-Time Mode *ON*)
    public string PhaseClock(bool turnBased) => strings.Text(turnBased ? 2900 : 2901);

    /// <summary>A mind-reading line: the NPC's name and its thought in the mind-leech format, and the failed spell's line.</summary>
    // orig: PCMindMsg_, NpcMindRead_ (npc.c)
    // the name in colour 8, upper-cased, then colour 1, then combatstr 155 "(MINDLEECH) %s..."
    public string Thought(int npc, string thought) => $"{NpcColour}{names.MyName(npc).ToUpperInvariant()}: {DefaultColour}" + CFormat.Sprintf(strings.Combat(155), thought);

    // orig: SetDialogStringColor_ (dialog.c)
    // it appends a colour code: 8 (an NPC's name) and 1 (the text)
    private const char NpcColour = (char)8, DefaultColour = (char)1;

    /// <summary>The failed mind reading's line.</summary>
    // orig: NpcMindRead_ (npc.c); combatstr 193 (The spell fails!)
    public string NoThought() => strings.Combat(193);

    /// <summary>The line of a trap inspected from afar.</summary>
    // orig: RateTrap_ (traps.c); spokestr 82 (%s inspects the %s...)
    public string Rate(int member, int tag) => Spoke(82, names.MyName(member), BoxLabel(tag));

    /// <summary>The giving deed's line: the giver gives the item, the NPC refuses it, or a creature that is no NPC ignores it.</summary>
    // orig: OpGiveItem_ (combat.c); combatstr 58 and 59 (%s gives %s), 60 (%s doesn't take %s), 61 (%s ignores %s)
    public string Give(GiveLine line, int giver, int receiver, string item) => line switch
    {
        GiveLine.MemberGives => CFormat.Sprintf(strings.Combat(58), names.MyName(giver), item),
        GiveLine.CreatureGives => CFormat.Sprintf(strings.Combat(59), names.MyName(giver), item),
        GiveLine.Refused => CFormat.Sprintf(strings.Combat(60), names.MyName(receiver), item),
        _ => CFormat.Sprintf(strings.Combat(61), names.MyName(receiver), item),
    };

    /// <summary>The line of an item or gold that reaches a member, or none (an item picked up is only spoken of).</summary>
    // orig: ProcMsgGIVEITEMTOPC_ (network.c); combatstr 114 (%s gets %d Gold), 115 (%s steals %d Gold!), 116 (%s's %s returns!), 119 (%s steals %s %s!),
    // 121 (%s gets nothing)
    public string? Receipt(Receipt how, int member, string item, bool fits, int gold)
    {
        var name = names.MyName(member);
        return how switch
        {
            Items.Receipt.Stolen when gold > 0 => CFormat.Sprintf(strings.Combat(115), name, gold),
            Items.Receipt.Stolen => fits ? CFormat.Sprintf(strings.Combat(119), name, names.Article(item).ToLowerInvariant(), item) : CFormat.Sprintf(strings.Combat(121), name),
            Items.Receipt.Returned when gold <= 0 => CFormat.Sprintf(strings.Combat(116), name, item),
            _ when gold > 0 => CFormat.Sprintf(strings.Combat(114), name, gold),
            _ => null,
        };
    }

    /// <summary>The line of an item handed on the sheet: equipped and not given, the receiver's pack full, or taken.</summary>
    // orig: GiveTheItem_ (pcinvent.c); spokestr 90 (%s is equipped!), 91 (%s can't carry any more!), 92 (%s takes the %s...)
    public string Hand(Items.GiveResult result, int receiver, string item) => result switch
    {
        Items.GiveResult.Equipped => Spoke(90, item),
        Items.GiveResult.NotTaken => Spoke(91, names.MyName(receiver)),
        _ => Spoke(92, names.MyName(receiver), item),
    };

    /// <summary>The experience award's line.</summary>
    // orig: ProcMsgAWARDEXP_ (network.c)
    // combatstr 113 (%s Earns %d Exp)
    public string Award(int member, int amount) => CFormat.Sprintf(strings.Combat(113), names.MyName(member), amount);
}
