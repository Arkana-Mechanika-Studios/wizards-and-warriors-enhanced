using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Fight;

/// <summary>How a use of an item ended, as far as its line goes: the line names the item, then what follows it.</summary>
// new: the lines OpUse_ (combat.c) builds with sprintf_ and strcat; the text is presentation's
public enum UseLine
{
    /// <summary>The use's line alone (an item whose kind says nothing more).</summary>
    Used,
    /// <summary>It failed: the spell fizzled or the scroll could not be read.</summary>
    Failed,
    /// <summary>A plain use.</summary>
    Plain,
    /// <summary>Any other kind of use.</summary>
    Other,
    /// <summary>A lock pick: its line is shown before the pick is tried, and nothing after.</summary>
    Pick,
}

/// <summary>How a creature's special deed ended; the original's third ending (the cast line with combatstr[51] after it) cannot happen: its "done" flag is set in every case.</summary>
// orig: OpSpecOp_ (combat.c); as the original behaves: ecx is 8 or 1 in all three cases, so the branch always casts
public enum SpecialDeedLine
{
    /// <summary>The deed is cast (combatstr 169 to 171 by the deed).</summary>
    Cast,
    /// <summary>It was resisted (172 to 174).</summary>
    Resisted,
}

/// <summary>A crate's or other prop's facts the smash reads (<c>Prop</c>[<c>gTerrObjData</c>[slot]]).</summary>
/// <param name="Number">The prop's number (its index in <c>Prop</c>): 13 and 14 smash with spell 75.</param>
/// <param name="Smashable">The prop can be smashed (byte +0x21, bit 0x40).</param>
/// <param name="Replacement">What it is replaced by (word +0x2C).</param>
/// <param name="Effect">Its crate effect, 0 none (word +0x2E; <c>gCrateEfx</c>).</param>
// orig: ExecSmash_ (combat.c); the prop record's fields it reads
public readonly record struct SmashProp(int Number, bool Smashable, short Replacement, short Effect);

/// <summary>
/// Using an item (a member's in hand, a creature's kind), a creature's special deed (a curse, a blessing, a third deed, cast as a spell unless resisted), and
/// smashing a crate.
/// </summary>
// orig: OpUse_, OpSpecOp_, ExecSmash_ (combat.c)
// as the original behaves; tests: WW.FunctionTests DeedAdapters
public sealed class UseDeeds(CreatureTable table, ObjectWorld world, Party party, IReadOnlyList<ItemKind> items, IReadOnlyList<SpellFacts> spells, FightRules rules,
    AttackQueue queue, CharacterSheet sheet, KillBookkeeping bookkeeping, SpellRules spellRules, GameRandom random, IFightSeams seams, IFightDeedSeams deeds)
{
    private const int NoSlot = -1;
    private const int UseSequence = 0x69, PickSequence = 0xAB, WeaponUseSequence = 0x6E, SwingVariants = 50, SwingVariantCount = 3;
    private const int UseGagMessage = 0xC9;
    private const short ScrollCategory = 15, CharmCategory = 6;
    private const int NeverUsedUp = 0x1BA, KeepsSpellA = 0xC4, KeepsSpellB = 0xCC;
    private const int ScrollLevelWithoutSpell = 3, MonsterSpells = 1000;
    private const int FailedUseSound = 0x25E;
    private const byte UsePlain = 1, UseGift = 2, UsePick = 3;
    private const int GiftNpcAct = 2;
    private const float WaitScale = 1e-4f;

    /// <summary>
    /// A creature uses its current item on a target. A member's item may use up a charge (not a scroll, item 442, or a charm the thrifty keep half the time; at 0
    /// charges the item goes, or only its spell for items 196 and 204 and those whose kind casts nothing); a creature's item is its kind. The use's animation is
    /// chosen; under water a spell may fizzle or turn on its user; a scroll asks for skill and costs fatigue. A failed use waits; otherwise the use plays and the
    /// spell is cast, an NPC is given the item, or a lock is picked.
    /// </summary>
    // orig: OpUse_ (combat.c); as the original behaves
    // C: the wait is (int)(t * (UserPhaseMult * 1e-4f)), raised only (unsigned); a creature's lock pick reads the record past the party's (here: no skill)
    public void Use(int mon, int target)
    {
        if (mon < 0 || target == CreatureTable.NoTarget)
        {
            return;
        }
        var c = table[mon];
        if ((c.Action != CreatureAction.Ready && c.Action != CreatureAction.Walking) || c.CurrentItem == NoSlot || rules.Spoiled(mon, UseGagMessage))
        {
            return;
        }
        var self = false;
        var fail = false;
        int item, spell, slot = 0;
        if (mon < CreatureTable.PartySlots)
        {
            var pc = party[mon]!;
            slot = c.CurrentItem;
            item = pc.Items[slot].Id;
            if (item == 0)
            {
                return;
            }
            spell = spellRules.ItemSpell(pc.Items[slot].Spell);
            var usesUp = items[item].Category != ScrollCategory && item != NeverUsedUp;
            if (items[item].Category == CharmCategory && sheet.TraitUsable(mon, (int)Trait.ScrollLore) && random.Next(2) != 0)
            {
                usesUp = false;
            }
            if (usesUp && pc.Items[slot].Charges > 0)
            {
                pc.Items[slot].Charges--;
                if (pc.Items[slot].Charges == 0)
                {
                    if ((spell > 0 && items[item].Spell == 0) || item == KeepsSpellA || item == KeepsSpellB)
                    {
                        pc.Items[slot].Spell = 0;
                    }
                    else
                    {
                        deeds.ItemGone(mon, slot);
                    }
                }
            }
        }
        else
        {
            item = c.CurrentItem;
            spell = spellRules.ItemSpell(items[item].Spell);
        }
        var kind = items[item];
        rules.Animation = deeds.Animations.UseAnimation(mon, UseSequence);
        if (kind.UseKind == UsePick)
        {
            rules.Animation = deeds.Animations.UseAnimation(mon, PickSequence);
        }
        else if (kind.Category == ItemKind.Weapon && (kind.Flags & ItemKind.Thrusts) == 0)
        {
            rules.Animation = deeds.Animations.UseAnimation(mon, WeaponUseSequence);
        }
        if (!seams.Animations.HasAnimation(mon, rules.Animation))
        {
            rules.Animation = seams.Animations.AnimationVariant(mon, SwingVariants, SwingVariantCount) + SwingVariants;
            rules.Animation = seams.Animations.SwingAnimation(mon, rules.Animation);
            if (!seams.Animations.HasAnimation(mon, rules.Animation))
            {
                rules.Animation = seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready);
            }
        }
        var submerged = (c.Flags2 & MoveFlags2.Submerged) != 0;
        if (spell is > 0 and < MonsterSpells && submerged)
        {
            var spellFlags = spells[spell].Flags;
            if ((spellFlags & SpellFacts.TurnsOnCasterUnderWater) != 0)
            {
                self = true;
            }
            else if ((spellFlags & SpellFacts.FizzlesUnderWater) != 0)
            {
                fail = true;
            }
        }
        if (kind.Category == ScrollCategory)
        {
            if (submerged)
            {
                self = false;
                fail = true;
            }
            if (mon < CreatureTable.PartySlots)
            {
                fail |= ReadScroll(mon, c, spell);
            }
        }
        var line = UseLine.Used;
        if (fail)
        {
            c.Action = (ushort)CreatureAction.Waiting;
            c.ActionArg = CreatureAction.Waiting;
            c.Gait = 0;
            var wait = (uint)X87.Chop(rules.ActionTimeOf(mon) * ((double)rules.PhaseMultiplier * WaitScale));
            if (c.PhaseClock < wait)
            {
                c.PhaseClock = wait;
            }
            c.ActionAnimation = (short)rules.Animation;
            seams.Animations.PlayAnimation(mon, rules.Animation, seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready), -1, -1);
            queue.AddSound(mon, rules.Animation, target, FailedUseSound);
            deeds.Log.UseReport(mon, item, slot, UseLine.Failed);
            return;
        }
        if (self)
        {
            target = mon;
        }
        c.Action = (ushort)CreatureAction.Using;
        c.ActionArg = CreatureAction.Using;
        c.Gait = (short)c.CurrentItem;
        c.ActionAnimation = (short)rules.Animation;
        seams.Animations.PlayAnimation(mon, rules.Animation, seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready), -1, -1);
        var plain = kind.UseKind > 0;
        if (spell > 0)
        {
            deeds.CastSpell(spell, mon, target);
            plain = false;
        }
        if (plain || kind.UseKind == UseGift)
        {
            switch (kind.UseKind)
            {
                case UsePlain:
                    line = UseLine.Plain;
                    break;
                case UseGift:
                    if (target != CreatureTable.NoTarget && table[target].InUse != 0 && table[target].Species != 0 && table[target].Npc is not null)
                    {
                        bookkeeping.NpcReacts(target, mon, GiftNpcAct, item);
                    }
                    break;
                case UsePick:
                    deeds.Log.UseReport(mon, item, slot, UseLine.Pick);
                    var skill = mon < CreatureTable.PartySlots ? party[mon]!.SkillLevel(Skill.TrapsAndLocks) : 0;
                    deeds.PickLock(mon, target, kind.StrengthNeeded + skill);
                    return;
                default:
                    line = UseLine.Other;
                    break;
            }
        }
        deeds.Log.UseReport(mon, item, slot, line);
    }

    // orig: OpUse_ (combat.c); a member reads a scroll: its skill must reach the spell's level (3 with no spell), the effort costs fatigue (a draw of 10
    // plus five per level, up to the most it bears, copied to the sheet), and a draw of the most against the fatigue fails it. True when it failed.
    private bool ReadScroll(int mon, Creature c, int spell)
    {
        var pc = party[mon]!;
        var level = ScrollLevelWithoutSpell;
        var fail = false;
        if (spell is > 0 and < MonsterSpells)
        {
            level = spells[spell].Level;
            if (pc.SkillLevel(Skill.Music) < level)
            {
                fail = true;
            }
        }
        c.Fatigue += (short)(random.Next(10) + level * 5);
        if (c.Fatigue > pc.FatigueLimit)
        {
            c.Fatigue = pc.FatigueLimit;
        }
        pc.Fatigue = c.Fatigue;
        return random.Next(pc.FatigueLimit) < c.Fatigue || fail;
    }

    /// <summary>
    /// A creature's special deed on a target in play: a curse (spell 1004, may be resisted), a blessing (1006), or a third (1028, may be resisted). A member tires
    /// (10 to 19) and may resist its own deed by a draw against its fatigue; the deed may also be resisted by water. Resisted, it waits in its ready stance;
    /// otherwise it casts the spell with the voice's sound.
    /// </summary>
    // orig: OpSpecOp_ (combat.c); checked against the original
    // C: "done" is set in every case, so the second test of the resisting branch (an affliction 2 without done) never holds
    public void SpecialDeed(int mon, int target, int deed)
    {
        if (mon < 0 || target == CreatureTable.NoTarget || table[target].InUse == 0)
        {
            return;
        }
        var c = table[mon];
        if (c.Action != CreatureAction.Ready && c.Action != CreatureAction.Walking)
        {
            return;
        }
        int spell;
        bool mayResist;
        switch ((uint)deed)
        {
            case 0:
                (spell, rules.Animation, mayResist) = (1004, 102, true);
                break;
            case 1:
                (spell, rules.Animation, mayResist) = (1006, 100, false);
                break;
            case 2:
                (spell, rules.Animation, mayResist) = (1028, 102, true);
                break;
            default:
                return;
        }
        const int voice = 8;
        rules.Animation = deeds.SpellAnimation(mon, rules.Animation);
        var resist = mayResist && (c.Flags2 & MoveFlags2.Submerged) != 0;
        if (mon < CreatureTable.PartySlots)
        {
            var pc = party[mon]!;
            c.Fatigue += (short)(random.Next(10) + 10);
            if (c.Fatigue > pc.FatigueLimit)
            {
                c.Fatigue = pc.FatigueLimit;
            }
            pc.Fatigue = c.Fatigue;
            if (random.Next(pc.FatigueLimit) < c.Fatigue)
            {
                resist = true;
            }
        }
        if (resist)
        {
            c.Action = (ushort)CreatureAction.Waiting;
            c.ActionArg = CreatureAction.Waiting;
            c.Gait = 0;
            var wait = (uint)X87.Chop(rules.ActionTimeOf(mon) * ((double)rules.PhaseMultiplier * WaitScale));
            if (c.PhaseClock < wait)
            {
                c.PhaseClock = wait;
            }
            c.ActionAnimation = (short)rules.Animation;
            seams.Animations.PlayAnimation(mon, rules.Animation, seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready), -1, -1);
            queue.AddSound(mon, rules.Animation, target, FailedUseSound);
            deeds.Log.SpecialDeedReport(mon, deed, SpecialDeedLine.Resisted);
            return;
        }
        c.Action = (ushort)CreatureAction.Casting;
        c.ActionArg = CreatureAction.Casting;
        c.Gait = (short)spell;
        c.ActionAnimation = (short)rules.Animation;
        seams.Animations.PlayAnimation(mon, rules.Animation, seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready), -1, -1);
        var sound = seams.CreatureSound(mon, voice);
        if (sound > 0)
        {
            queue.AddSound(mon, rules.Animation, target, sound);
        }
        deeds.CastSpell(spell, mon, target);
        deeds.Log.SpecialDeedReport(mon, deed, SpecialDeedLine.Cast);
    }

    /// <summary>
    /// A creature smashes a prop: one in play, at a smashable prop. A crash sounds (one of two by a draw) at the prop raised by 512, the line is told, the crate's
    /// effect plays, the prop goes and its replacement is loaded, and the crate's treasure is set (spell 75 for props 13 and 14, else 74).
    /// </summary>
    // orig: ExecSmash_ (combat.c); as the original behaves
    // C: the raised height is y + 512.0 stored as a float; the spoke's jump table sends every spoke to the same code
    public void Smash(int attacker, int target)
    {
        if (attacker == CreatureTable.NoTarget || table[attacker].InUse == 0)
        {
            return;
        }
        var slot = ObjectRef.Of(target).Index;
        if (!world.TerrainObjects.TryGetValue(slot, out var thing))
        {
            return;
        }
        var prop = deeds.PropAt(slot);
        if (!prop.Smashable)
        {
            return;
        }
        var at = thing.Position with { Y = (float)((double)thing.Position.Y + CrashHeight) };
        var crash = random.Next(2) != 0 ? CrashA : CrashB;
        deeds.SmashSound(crash, target, at);
        deeds.Log.SmashReport(attacker, slot);
        if (prop.Effect != 0)
        {
            deeds.CrateEffect(prop.Effect, thing.Position, at);
        }
        var plain = prop.Number != 13 && prop.Number != 14;
        deeds.PropRemoved(slot);
        if (deeds.LoadProp(slot, prop.Replacement) != NoSlot)
        {
            deeds.PropTold(slot);
        }
        deeds.CrateTreasure(attacker, target, plain ? CrateSpell : CrateSpell + 1);
    }

    /// <summary>
    /// A creature starts to smash a prop: a prop in the world that can be smashed, by a creature standing ready or walking. It swings (its ready stance when
    /// its model has no swing), the smash is queued for the swing's frame and a crash sound with it (none, or sound 0x243, by a draw).
    /// </summary>
    // orig: SmashTheCrate_ (combat.c); as the original behaves
    // C: Anim_Ready_ is asked first and its answer overwritten (gIAnimset); the draw comes between it and the swing's choice
    public void StartSmash(int mon, int target)
    {
        var slot = ObjectRef.Of(target).Index;
        if (!world.TerrainObjects.ContainsKey(slot) || !deeds.PropAt(slot).Smashable)
        {
            return;
        }
        var c = table[mon];
        if (c.Action != CreatureAction.Ready && c.Action != CreatureAction.Walking)
        {
            return;
        }
        rules.Animation = seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready);
        var sound = random.Next(2) != 0 ? NoSmashSound : SmashSound;
        rules.Animation = seams.Animations.SwingAnimation(mon, SwingVariants);
        if (!seams.Animations.HasAnimation(mon, rules.Animation))
        {
            rules.Animation = seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready);
        }
        c.Action = (ushort)CreatureAction.Smashing;
        c.ActionArg = CreatureAction.Smashing;
        c.Gait = 0;
        c.ActionAnimation = (short)rules.Animation;
        seams.Animations.PlayAnimation(mon, rules.Animation, seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready), -1, -1);
        queue.AddDeed(mon, rules.Animation, target, AttackQueue.DeedSmash, 0);
        queue.AddSound(mon, rules.Animation, target, sound);
    }

    private const int NoSmashSound = 0, SmashSound = 0x243;
    private const double CrashHeight = 512.0;
    private const int CrashA = 2, CrashB = 0x13, CrateSpell = 0x4A;
}
