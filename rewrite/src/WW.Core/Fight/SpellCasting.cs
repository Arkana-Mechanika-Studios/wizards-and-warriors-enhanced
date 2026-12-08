using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Fight;

/// <summary>How a spell's casting went, as far as its line goes.</summary>
// new: the lines OpSpell_ (combat.c) builds with sprintf_ and strcat; the text is presentation's
public enum CastLine
{
    /// <summary>The spell is cast (the spell's or the creature spell's own line).</summary>
    Cast,
    /// <summary>It fizzled: under water, on the dead spoke, or the caster's wisdom failed (a line after the cast's).</summary>
    Fizzled,
    /// <summary>An affliction spoiled it (a line after the cast's).</summary>
    Spoiled,
}

/// <summary>
/// Casting: a creature chooses one of its type's spells it can pay for and aims it (an AI's choice, checked for a clear line), and a caster starts its current
/// spell: the mana is paid (a member may fail by its wisdom; a creature short of mana gathers some instead), water and afflictions may spoil it, and the spell is
/// cast with the caster's voice.
/// </summary>
// orig: MonsterAISpell_, OpSpell_ (combat.c); as the original behaves; tests: WW.FunctionTests SpellAdapters
public sealed class SpellCasting(CreatureTable table, Party party, IReadOnlyList<SpellFacts> spells, FightRules rules, AttackQueue queue,
    SpellRules spellRules, WorldStates states, GameRandom random, IFightSeams seams, IFightDeedSeams deeds)
{
    private const int NoSpell = -1, MonsterSpells = 1000;
    private const int CastGagMessage = 0xC8, SpoiledSound = 0x25E;
    private const int TypeSpellCount = 16, AllyRange = 0x2000;
    private const int RotatingSpell = 1034;
    private const short EndlessMana = 9999;
    private const int WisdomTestFlag = 1, FemaleSex = 1;
    private const int DeadMagicSpoke = 6, DeadMagicState = DeadMagicSpoke * WorldStates.PerSpoke + 1;
    private const double EyeHeight = 0.75;

    /// <summary>
    /// A creature not silenced chooses a spell of its type's sixteen: draws among them (after the first found, each further try only one time in three), skips
    /// one it cannot pay for, aims it (a foe's spell keeps its target, a friend's looks for an ally within 0x2000 unless it is charmed), and keeps the last that
    /// found a target. A spell that needs a clear line is dropped when something else is hit first (a creature for a foe's spell, a member for a friend's). The
    /// target fields are put back when nothing is chosen.
    /// </summary>
    // orig: MonsterAISpell_ (combat.c); as the original behaves
    // C: the line runs between the two creatures' places raised by three quarters of their heights (each sum in the register, stored as a float)
    public int ChooseSpell(int mon)
    {
        var c = table[mon];
        if (c.Afflictions[Affliction.Silenced] != 0)
        {
            return NoSpell;
        }
        var (target, walk, flag) = (c.Target, c.WalkDistance, c.TargetFlag);
        var best = NoSpell;
        var bestKind = 0;
        var known = c.Type!.Spells.Take(TypeSpellCount).Where(s => s > 0).Select(s => (int)s).ToArray();
        if (known.Length == 0)
        {
            return NoSpell;
        }
        for (var i = 0; i < known.Length; i++)
        {
            if (best != NoSpell && random.Next(3) == 0)
            {
                break;
            }
            var pick = known[random.Next(known.Length)];
            if (best != NoSpell && random.Next(3) != 2)
            {
                continue;
            }
            var row = spellRules.ItemSpell(pick);
            if (row == NoSpell)
            {
                deeds.SpellNotFound(pick);
            }
            var spell = spells[row];
            if (spell.ManaCost > spellRules.Mana(mon, spell.School))
            {
                continue;
            }
            var kind = row < MonsterSpells ? spell.Targeting : 1;
            if (kind <= 1)
            {
                (c.Target, c.WalkDistance, c.TargetFlag) = (target, walk, flag);
            }
            else if (kind <= 5 && c.Afflictions[Affliction.Charmed] == 0)
            {
                deeds.FindAllyTarget(mon, AllyRange, spell.Id);
            }
            if (c.Target != CreatureTable.NoTarget)
            {
                best = row;
                bestKind = kind;
            }
        }
        if (best != NoSpell && c.Target != CreatureTable.NoTarget && (spells[best].Flags & SpellFacts.NeedsLine) != 0)
        {
            var t = table[c.Target];
            var from = c.Position with { Y = (float)(c.Height * EyeHeight + c.Position.Y) };
            var to = t.Position with { Y = (float)(t.Height * EyeHeight + t.Position.Y) };
            var hit = deeds.LineHit(mon, from, to);
            if (ObjectRef.Of(hit).IsCreature && ObjectRef.Of(hit).Index != c.Target)
            {
                var member = ObjectRef.Of(hit).Index < CreatureTable.PartySlots;
                if (bestKind == 0 ? !member : member)
                {
                    best = NoSpell;
                }
            }
        }
        if (best == NoSpell)
        {
            (c.Target, c.WalkDistance, c.TargetFlag) = (target, walk, flag);
        }
        return best;
    }

    // a creature spell's voice (GetMonSound_'s kind, -1 none) and whether an affliction cannot spoil it, by spell - 1000; past the table: 8, cannot
    // orig: OpSpell_ (combat.c); its jump table, 47 cases
    private static ReadOnlySpan<sbyte> CreatureVoices =>
    [
        8, 8, 9, 8, 8, 8, 8, 5, -1, -1, -1, -1, -1, -1, -1, 8, 5, 5, 8, 5, 5, 8, 8, 8, 8, 9, 5, 5, 8, 8, 5, 5, 8, 5, 8, 8, 9, 5, 5, 5, -1, -1, -1, -1, 5, 9, 5,
    ];

    private static ReadOnlySpan<byte> CreatureSure =>
    [
        0, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0, 0, 1, 0, 0, 1, 1, 1, 1, 1, 0, 0, 1, 1, 0, 0, 1, 0, 1, 0, 0, 0, 0, 0, 1, 1, 1, 1, 0, 1, 0,
    ];

    private const int MemberSpellVoice = 5;

    /// <summary>
    /// A caster starts its current spell at a target. A member pays the mana (none: nothing happens) and, with the wisdom test, may fail by a draw against its
    /// wisdom; on the dead spoke magic fails until its state is set. A creature with endless mana pays nothing; short of mana it gathers 5 to 14 and does not cast.
    /// Under water the spell may turn on its caster or fizzle. A fizzled spell, or one an affliction spoils, still takes the casting action and sounds; otherwise
    /// the spell is cast with the caster's voice.
    /// </summary>
    // orig: OpSpell_ (combat.c); as the original behaves
    // C: the rotating creature spell 1034 steps its counter (+0x6C) before the animation is chosen, then casts 1003, 1004 or 1021 by it; its line is still
    // C: 1034's (combatstr[43]): the original formats the line before the turn
    public void StartSpell(int mon, int target)
    {
        if (mon < 0 || target == CreatureTable.NoTarget)
        {
            return;
        }
        var c = table[mon];
        if ((c.Action != CreatureAction.Ready && c.Action != CreatureAction.Walking) || c.CurrentSpell == NoSpell || rules.Spoiled(mon, CastGagMessage))
        {
            return;
        }
        if (c.CurrentSpell == RotatingSpell)
        {
            c.CorpseTurn = (short)((c.CorpseTurn + 1) % 3);
        }
        var reported = (int)c.CurrentSpell;
        rules.Animation = deeds.CastAnimation(mon, c.CurrentSpell);
        rules.Animation = deeds.SpellAnimation(mon, rules.Animation);
        var self = false;
        var fail = false;
        c.ExtraActionTime = 0;
        int voice;
        bool sure;
        if (c.CurrentSpell < MonsterSpells)
        {
            var spell = spells[c.CurrentSpell];
            if (mon < CreatureTable.PartySlots)
            {
                var pc = party[mon]!;
                if (pc.Mana[spell.School] < spell.ManaCost)
                {
                    return;
                }
                pc.Mana[spell.School] -= spell.ManaCost;
                if (pc.WisdomTest == WisdomTestFlag)
                {
                    var level = spell.Level > 1 ? (int)spell.Level : 1;
                    var odds = pc.Abilities[WisdomAbility] - level + (pc.Sex == FemaleSex ? 2 : 0);
                    odds += random.Next(3);
                    if (random.Next(pc.Abilities[WisdomAbility] + 1) > odds)
                    {
                        fail = true;
                    }
                }
                if (states.Spoke == DeadMagicSpoke && states.All[DeadMagicState] == 0)
                {
                    fail = true;
                }
            }
            else
            {
                var mana = spellRules.Mana(mon, spell.School);
                if (mana != EndlessMana)
                {
                    if (mana < spell.ManaCost)
                    {
                        spellRules.SetMana(mon, spell.School, (short)(mana + random.Next(10) + 5));
                        return;
                    }
                    spellRules.SetMana(mon, spell.School, (short)(mana - spell.ManaCost));
                }
            }
            if ((c.Flags2 & MoveFlags2.Submerged) != 0)
            {
                if ((spell.Flags & SpellFacts.TurnsOnCasterUnderWater) != 0)
                {
                    self = true;
                }
                else if ((spell.Flags & SpellFacts.FizzlesUnderWater) != 0)
                {
                    fail = true;
                }
            }
            c.ExtraActionTime = spell.CastTimeMs;
            (voice, sure) = (MemberSpellVoice, false);
        }
        else
        {
            var index = c.CurrentSpell - MonsterSpells;
            (voice, sure) = (uint)index < CreatureVoices.Length ? (CreatureVoices[index], CreatureSure[index] != 0) : (8, true);
            if (c.CurrentSpell == RotatingSpell)
            {
                c.CurrentSpell = (ushort)c.CorpseTurn switch { 1 => 1004, 2 => 1021, _ => 1003 };
            }
        }
        var cast = true;
        if (fail || (!sure && c.Afflictions[Affliction.Silenced] != 0))
        {
            Take(mon, c);
            queue.AddSound(mon, rules.Animation, target, SpoiledSound);
            deeds.Log.CastReport(mon, target, fail ? CastLine.Fizzled : CastLine.Spoiled, reported);
            cast = false;
        }
        if (self)
        {
            target = mon;
        }
        if (!cast)
        {
            return;
        }
        Take(mon, c);
        if (voice != -1)
        {
            var sound = seams.CreatureSound(mon, voice);
            if (sound > 0)
            {
                queue.AddSound(mon, rules.Animation, target, sound);
            }
        }
        deeds.CastSpell(c.CurrentSpell, mon, target);
        deeds.Log.CastReport(mon, target, CastLine.Cast, reported);
    }

    private const int WisdomAbility = 1;

    // orig: OpSpell_ (combat.c); the casting action, taken whether the spell goes or fizzles: action and argument 3, the spell, the animation
    private void Take(int mon, Creature c)
    {
        c.Action = (ushort)CreatureAction.Casting;
        c.ActionArg = CreatureAction.Casting;
        c.Gait = (short)c.CurrentSpell;
        c.ActionAnimation = (short)rules.Animation;
        seams.Animations.PlayAnimation(mon, rules.Animation, seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready), -1, -1);
    }
}
