using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.PartyMovement;
using WW.Core.World;

namespace WW.Core.Fight;

/// <summary>The lines of the fight's log the deeds write: which, about whom, for whose player.</summary>
// new: the reports of OpSteal_, ExecSteal_, OpHide_ and the other deeds (combat.c), in place of their sprintf_ and NetMsg_COMBMSG_ calls; the text is presentation's
public enum DeedLine
{
    /// <summary>A thief reaches out to steal.</summary>
    Stealing,
    /// <summary>The victim's player is busy with its review: nothing can be taken (99).</summary>
    StealVictimBusy,
    /// <summary>The victim is dying or dead (100).</summary>
    StealVictimDown,
    /// <summary>The victim is out of reach (101).</summary>
    StealOutOfReach,
    /// <summary>A creature stole from a member (102).</summary>
    StolenFromMember,
    /// <summary>A member noticed the theft (103), an NPC (105), a creature (107).</summary>
    StealNoticed,
    /// <summary>The theft found nothing or failed unseen (104, 106, 108 by the victim's kind: the report names the victim).</summary>
    StealFailed,
    /// <summary>The creature hides, or is already hidden.</summary>
    Hidden,
    /// <summary>The creature fails to hide.</summary>
    HideFailed,
}

/// <summary>One deed line: which, about whom, and the member whose player is told (-1: every player).</summary>
/// <param name="Line">Which line.</param>
/// <param name="Mon">Who acts.</param>
/// <param name="To">The member whose player sees it, -1 all.</param>
/// <param name="Victim">Whom the theft was from, or -1 (the noticed line's kind: member, NPC, creature).</param>
// new: the arguments of the deeds' sprintf_ and NetMsg_COMBMSG_ calls that are rules (who, and whose player hears it)
public readonly record struct DeedReport(DeedLine Line, int Mon, int To, int Victim = -1);

/// <summary>
/// Theft and hiding: a creature starts a theft (its animation and the queued deed), the theft itself when the animation reaches its frame (the chance from the
/// thief's and victim's skills, levels and traits, the item drawn from the victim's pack, an NPC's stock or a creature's loot), hiding in the shadows, and being
/// revealed by a foe that sees through it.
/// </summary>
// orig: OpSteal_ (combat.c), ExecSteal_ (combat.c), GetStealPCSlot_ (combat.c), GetStealNPCSlot_ (combat.c)
// as the original behaves
// orig: GetStealMONSlot_ (combat.c), OpHide_ (combat.c), RevealFromShadow_ (combat.c)
// as the original behaves; tests: WW.FunctionTests DeedAdapters
public sealed class Deeds(CreatureTable table, ObjectWorld world, Party party, IReadOnlyList<ItemKind> items, FightRules rules, AttackQueue queue, BlowLanding landing,
    CharacterSheet sheet, KillBook book, KillBookkeeping bookkeeping, CreatureDecisions decisions, GameRandom random, IFightSeams seams, IFightDeedSeams deeds)
{
    private const int Everyone = -1;
    private const int StealSequence = 0xAA, SwingVariants = 50, SwingVariantCount = 3, StealGagMessage = 0xCA;
    private const int FadeOut = 1, FadeIn = -1, HiddenFade = 6, FadePeriod = 500;
    private const int LightDimmedBit = 0x08;
    private const int FighterRoles = CharacterSheet.FighterRoles;

    /// <summary>The quest items a thief never takes from a member (G27, fixed in both modes); none: the original's test alone (the function tests).</summary>
    public Scripts.QuestKinds? QuestItems { get; set; }
    private const int ThiefClass = 3, RangerClass = 5, BardClass = 10;
    private const int WaryKind = 3;
    private const int HideFloor = 5, HideCeiling = 95, StealFloor = 2, StealCeiling = 95;
    private const float StealReach = 1536f;
    private const int PackSlots = 56, NpcStockSlots = 8, LootSlots = 4;
    private const short CannotBeStolen = 0x1000, Bulky = 1;
    private const short QuestCategory = 13;
    private const byte BoundToOwner = 8;
    private const int GiveFromTheft = 2, StolenNpcAct = 3;
    private const int EnchantShadow = 3;

    /// <summary>
    /// A creature starts to steal from a target in play: unless it is busy, may not steal, or an affliction spoils it, its theft (or a swing) animation plays,
    /// the theft is queued for the animation's frame, and a member's player is told.
    /// </summary>
    // orig: OpSteal_ (combat.c); as the original behaves
    public void StartTheft(int mon, int target)
    {
        if (mon < 0 || target == CreatureTable.NoTarget || table[target].InUse == 0)
        {
            return;
        }
        var c = table[mon];
        if ((c.Action != CreatureAction.Ready && c.Action != CreatureAction.Walking) || (c.AiFlags & CreatureFlags.NoReward) != 0 || rules.Spoiled(mon, StealGagMessage))
        {
            return;
        }
        rules.Animation = deeds.Animations.StealAnimation(mon, StealSequence);
        if (!seams.Animations.HasAnimation(mon, rules.Animation))
        {
            rules.Animation = seams.Animations.AnimationVariant(mon, SwingVariants, SwingVariantCount) + SwingVariants;
            rules.Animation = seams.Animations.SwingAnimation(mon, rules.Animation);
        }
        c.Action = (ushort)CreatureAction.Stealing;
        c.ActionArg = CreatureAction.Stealing;
        c.Gait = 0;
        c.ActionAnimation = (short)rules.Animation;
        seams.Animations.PlayAnimation(mon, rules.Animation, seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready), -1, -1);
        queue.AddDeed(mon, rules.Animation, target, AttackQueue.DeedSteal, -1);
        Tell(DeedLine.Stealing, mon, mon);
    }

    /// <summary>
    /// The theft happens: the chance is the thief's sleight plus its perception against the victim's, the nimble trait on either side, the thief's level and skill
    /// against the victim's (classes and a wary creature kind count), then a draw of 100. The item is drawn from the victim's pack, an NPC's stock or a creature's
    /// loot; worn, unstealable and quest items are not taken (nor, by a creature, bound or bulky ones it has no room for). A theft above the draw moves the item and
    /// trains the thief; a bad miss is noticed (the victim turns on a member thief, an NPC remembers it); a near miss fails unseen.
    /// </summary>
    // orig: ExecSteal_ (combat.c)
    // as the original behaves; C: the reach compares the float's bits with 1536.0 as signed integers; the chance is clamped only on the
    // branch of the victim's kind, after the item is drawn; "noticed" is a roll above 100 - (100 - chance) / 2 (signed division)
    public void Steal(int thief, int victim)
    {
        if ((book.MultiPlayer && !book.Controller) || thief < 0 || victim == CreatureTable.NoTarget || table[victim].InUse == 0)
        {
            return;
        }
        table[thief].ActionTimer = 0;
        if (victim is >= 0 and < CreatureTable.PartySlots && book.PlayerReview[victim] != 0)
        {
            Tell(DeedLine.StealVictimBusy, thief, thief);
            return;
        }
        if (table[victim].DeathState != 0)
        {
            Tell(DeedLine.StealVictimDown, thief, thief);
            return;
        }
        var reach = PartyOrders.Distance(world.CreatureObjects[thief].CollisionBase, world.CreatureObjects[victim].CollisionBase);
        if (X87.BitsAbove(reach, StealReach))
        {
            Tell(DeedLine.StealOutOfReach, thief, thief);
            return;
        }
        var t = table[thief];
        var v = table[victim];
        var chance = t.Sleight + (t.Spot - v.Spot);
        if (sheet.TraitUsable(thief, (int)Trait.Trickery))
        {
            chance += 15;
        }
        if (sheet.TraitUsable(victim, (int)Trait.Trickery))
        {
            chance -= 15;
        }
        var level = 1;
        var skill = 0;
        if (thief < CreatureTable.PartySlots)
        {
            var pc = party[thief]!;
            level = CharacterSheet.ClassLevel(pc, FighterRoles);
            skill = pc.SkillLevel(Skill.Pickpocket);
            if (pc.ClassCode == ThiefClass)
            {
                chance += 5;
            }
        }
        else if (t.Type is { } tt)
        {
            level = tt.Level;
            skill = level / 2 + 1;
        }
        int victimLevel;
        if (victim < CreatureTable.PartySlots)
        {
            var pv = party[victim]!;
            victimLevel = CharacterSheet.ClassLevel(pv, FighterRoles);
            if (pv.ClassCode == ThiefClass)
            {
                chance -= 10;
            }
            else if (pv.ClassCode is RangerClass or BardClass)
            {
                chance -= 5;
            }
            skill -= pv.SkillLevel(Skill.Pickpocket);
        }
        else
        {
            victimLevel = 1;
            if (v.Type is { } vt)
            {
                victimLevel = vt.Level;
                if (vt.Wariness == WaryKind)
                {
                    chance -= 25;
                }
            }
        }
        chance += skill * 10;
        chance += level > victimLevel ? (level - victimLevel) * 2 : -(victimLevel - level) * 5;
        var roll = random.Next(100);
        var room = thief >= CreatureTable.PartySlots ? FreeSlot(t) : CreatureTable.NoTarget;
        if (victim < CreatureTable.PartySlots)
        {
            StealFromMember(thief, victim, skill, chance, roll, room);
        }
        else if (v.Species != 0)
        {
            StealFromStock(thief, victim, skill, chance, roll, room);
        }
        else
        {
            StealFromLoot(thief, victim, skill, chance, roll, room);
        }
    }

    // orig: ExecSteal_ (combat.c); a creature thief's room for the item: the first empty slot of its NPC stock (an NPC), else of its loot, or -1
    private static int FreeSlot(Creature t)
    {
        var slots = t.Species != 0 ? t.NpcStock : t.Loot;
        for (var i = 0; i < slots.Length; i++)
        {
            if (slots[i] == 0)
            {
                return i;
            }
        }
        return CreatureTable.NoTarget;
    }

    // orig: ExecSteal_ (combat.c); the branch of a member victim
    private void StealFromMember(int thief, int victim, int skill, int chance, int roll, int room)
    {
        var pv = party[victim]!;
        var slot = DrawSlot(skill, PackSlots, s => pv.Items[s].Id != 0);
        var item = slot == CreatureTable.NoTarget ? 0 : (int)pv.Items[slot].Id;
        if (item != 0)
        {
            // BUG G27 (fixed in both modes, RuleSwitches.Notes): the original keeps only kinds of flag 0x1000 and category 13 from a thief, so a key, an idol or a
            // quest's potion or ring can be stolen and the quest stalls until the thief is found; a quest item (QuestKinds) is never taken
            if ((pv.Items[slot].Flags & InventoryItem.Equipped) != 0 || (items[item].Flags & CannotBeStolen) != 0 || items[item].Category == QuestCategory
                || QuestItems?.Is(item) == true)
            {
                item = 0;
            }
            if (thief >= CreatureTable.PartySlots)
            {
                if ((pv.Items[slot].Flags & BoundToOwner) != 0)
                {
                    item = 0;
                }
                if ((items[item].Flags & Bulky) != 0 && room == CreatureTable.NoTarget)
                {
                    item = 0;
                }
            }
        }
        chance = chance < StealFloor ? StealFloor : chance > StealCeiling ? StealCeiling : chance;
        if (item > 0 && chance > roll)
        {
            if (thief >= CreatureTable.PartySlots)
            {
                Tell(DeedLine.StolenFromMember, thief, victim);
            }
            var taken = pv.Items[slot].Copy();
            deeds.ItemGone(victim, slot);
            Take(thief, victim, item, room, taken);
            return;
        }
        Missed(thief, victim, chance, roll, false);
    }

    // orig: ExecSteal_ (combat.c); the branch of an NPC victim: its stock
    private void StealFromStock(int thief, int victim, int skill, int chance, int roll, int room)
    {
        var stock = table[victim].NpcStock;
        var slot = DrawSlot(skill, NpcStockSlots, s => stock[s] != 0);
        var item = slot == CreatureTable.NoTarget ? 0 : Positive(stock[slot]);
        item = Unstealable(thief, item, room) ? 0 : item;
        chance = chance < StealFloor ? StealFloor : chance > StealCeiling ? StealCeiling : chance;
        if (item > 0 && chance > roll)
        {
            stock[slot] = 0;
            table[victim].NpcPrices[slot] = 0;
            Take(thief, victim, item, room, null);
            return;
        }
        Missed(thief, victim, chance, roll, true);
    }

    // orig: ExecSteal_ (combat.c); the branch of a creature victim: its loot
    private void StealFromLoot(int thief, int victim, int skill, int chance, int roll, int room)
    {
        var loot = table[victim].Loot;
        var slot = DrawSlot(skill, LootSlots, s => loot[s] != 0);
        var item = slot == CreatureTable.NoTarget ? 0 : Positive(loot[slot]);
        item = Unstealable(thief, item, room) ? 0 : item;
        chance = chance < StealFloor ? StealFloor : chance > StealCeiling ? StealCeiling : chance;
        if (item > 0 && chance > roll)
        {
            loot[slot] = 0;
            Take(thief, victim, item, room, null);
            return;
        }
        Missed(thief, victim, chance, roll, false);
    }

    // the kind in an NPC's or a creature's slot: a negative kind (sold, or counted) is its own kind made positive
    private static int Positive(short kind) => kind < 0 ? -kind : kind;

    // orig: ExecSteal_ (combat.c); an NPC's or a creature's item: unstealable, a quest's, or bulky for a creature thief with no room
    // C: the bulky test reads Item[0] when the item was already cleared, as the original does
    private bool Unstealable(int thief, int item, int room)
    {
        if (item <= 0)
        {
            return false;
        }
        var cleared = (items[item].Flags & CannotBeStolen) != 0 || items[item].Category == QuestCategory;
        var kind = cleared ? 0 : item;
        return cleared || (thief >= CreatureTable.PartySlots && (items[kind].Flags & Bulky) != 0 && room == CreatureTable.NoTarget);
    }

    /// <summary>A slot drawn up to <paramref name="tries"/> times among <paramref name="slots"/>, the first that holds an item, or -1.</summary>
    // orig: GetStealPCSlot_, GetStealNPCSlot_, GetStealMONSlot_ (combat.c); checked against the original
    private int DrawSlot(int tries, int slots, Func<int, bool> holds)
    {
        for (; tries > 0; tries--)
        {
            var slot = random.Next(slots);
            if (holds(slot))
            {
                return slot;
            }
        }
        return CreatureTable.NoTarget;
    }

    // orig: ExecSteal_ (combat.c); a theft that worked: a member thief is given the item and trains (5 to 9 points), a creature puts it in its room
    private void Take(int thief, int victim, int item, int room, InventoryItem? taken)
    {
        if (thief < CreatureTable.PartySlots)
        {
            deeds.GiveItem(thief, item, GiveFromTheft, taken);
            landing.Practice(thief, (int)Skill.Pickpocket, random.Next(5) + 5, victim);
            return;
        }
        if (room == CreatureTable.NoTarget)
        {
            return;
        }
        var t = table[thief];
        if (t.Species != 0)
        {
            t.NpcStock[room] = (short)item;
            t.NpcPrices[room] = deeds.NpcPrice(thief, item);
        }
        else
        {
            t.Loot[room] = (short)item;
        }
    }

    // orig: ExecSteal_ (combat.c); a theft that did not work: noticed when the roll is above 100 - (100 - chance) / 2, else it failed unseen
    private void Missed(int thief, int victim, int chance, int roll, bool npc)
    {
        if (100 - (100 - chance) / 2 < roll)
        {
            deeds.Log.Report(new DeedReport(DeedLine.StealNoticed, thief, Everyone, victim));
            if (thief is >= 0 and < CreatureTable.PartySlots && victim >= CreatureTable.PartySlots)
            {
                decisions.SetTarget(victim, thief, 1);
            }
            if (thief < CreatureTable.PartySlots)
            {
                if (npc)
                {
                    bookkeeping.NpcReacts(victim, thief, StolenNpcAct, 0);
                }
                landing.Practice(thief, (int)Skill.Pickpocket, random.Next(3) + 1, victim);
            }
            return;
        }
        Tell(DeedLine.StealFailed, thief, thief, victim);
    }

    // orig: PCOwnerMessage_ (combat.c); as the original behaves: a line for a member's player, none for a creature
    private void Tell(DeedLine line, int mon, int member, int victim = CreatureTable.NoTarget)
    {
        if (member < CreatureTable.PartySlots)
        {
            deeds.Log.Report(new DeedReport(line, mon, member, victim));
        }
    }

    /// <summary>
    /// A creature tries to hide: not while busy, out of play or dying; already hidden it is told so. Otherwise it takes the hiding action for a ramp's time, its
    /// ready stance plays, and a draw of 100 against its stealth (a member's skill times 10 plus its sixth score, a creature's level times 10 plus its composure,
    /// 5 to 95) decides: it hides (and fades unless it may not) or fails.
    /// </summary>
    // orig: OpHide_ (combat.c); as the original behaves
    // C: the wait is (int)(t * (UserPhaseMult * 1e-4f)), chopped and stored with fistp qword (the low word); a creature with no type keeps 5
    public void Hide(int mon)
    {
        if (mon < 0)
        {
            return;
        }
        var c = table[mon];
        if ((c.Action != CreatureAction.Ready && c.Action != CreatureAction.Walking) || c.InUse == 0 || c.DeathState != 0)
        {
            return;
        }
        if ((c.AiFlags & (CreatureFlags.Unseen | CreatureFlags.Hidden | CreatureFlags.Hiding)) != 0)
        {
            deeds.Log.Report(new DeedReport(DeedLine.Hidden, mon, Everyone));
            return;
        }
        c.Action = (ushort)CreatureAction.Waiting;
        var t = rules.ActionTimeOf(mon);
        c.ActionArg = CreatureAction.Waiting;
        c.Gait = 0;
        c.PhaseClock = (uint)X87.ChopLowWord(t * ((double)rules.PhaseMultiplier * (float)HideWaitScale));
        rules.Animation = seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready);
        c.ActionAnimation = (short)rules.Animation;
        seams.Animations.PlayAnimation(mon, rules.Animation, -1, -1, -1);
        var stealth = HideFloor;
        if (mon < CreatureTable.PartySlots)
        {
            var pc = party[mon]!;
            stealth = pc.SkillLevel(Skill.Stealth) * 10 + pc.Abilities[StealthAbility];
        }
        else if (c.Type is { } type)
        {
            stealth = type.Level * 10 + c.Composure;
        }
        stealth = stealth > HideCeiling ? HideCeiling : stealth < HideFloor ? HideFloor : stealth;
        if (random.Next(100) > stealth)
        {
            deeds.Log.Report(new DeedReport(DeedLine.HideFailed, mon, Everyone));
            return;
        }
        c.AiFlags |= CreatureFlags.Hiding;
        if ((c.AiFlags & CreatureFlags.GhostLike) == 0)
        {
            deeds.Fade(mon, FadeOut, (sbyte)c.FadeLevel, HiddenFade, FadePeriod);
        }
        seams.StateTold(mon);
        deeds.Log.Report(new DeedReport(DeedLine.Hidden, mon, Everyone));
    }

    private const float HideWaitScale = 1e-4f;
    private const int StealthAbility = 6;

    /// <summary>
    /// A hidden creature may be revealed by one that fights it: a member hidden by its stealth stays hidden while its skill and a draw of its sneak beat the foe's
    /// perception; one with the shadow trait has a second draw. Otherwise its shadow enchantments end, it comes out of hiding (and fades back unless it may not),
    /// and the network is told.
    /// </summary>
    // orig: RevealFromShadow_ (combat.c); as the original behaves
    // C: an enchantment removed is not passed over: the list moves up under the same index; the object's dimmed bit is cleared with the hidden flag
    public void Reveal(int mon, int by)
    {
        if (mon == CreatureTable.NoTarget)
        {
            return;
        }
        var c = table[mon];
        if (c.InUse == 0 || (c.AiFlags & CreatureFlags.Hidden) == 0)
        {
            return;
        }
        if (mon is >= 0 and < CreatureTable.PartySlots)
        {
            var skill = party[mon]!.SkillLevel(Skill.Stealth);
            if (by != CreatureTable.NoTarget)
            {
                var spot = table[by].Spot;
                if (random.Next(c.Sneak) + skill > spot)
                {
                    return;
                }
            }
        }
        if (sheet.TraitUsable(mon, (int)Trait.Sneak) && by != CreatureTable.NoTarget)
        {
            var spot = table[by].Spot;
            if (random.Next(c.Sneak) > spot)
            {
                return;
            }
        }
        var changed = false;
        for (var i = 0; i < c.EnchantCount;)
        {
            if (c.EnchantKinds[i] == EnchantShadow)
            {
                changed = true;
                deeds.RemoveEnchant(mon, i);
                continue;
            }
            i++;
        }
        if ((c.AiFlags & CreatureFlags.Hidden) != 0)
        {
            changed = true;
            c.AiFlags &= ~CreatureFlags.Hidden;
            if ((c.AiFlags & CreatureFlags.GhostLike) == 0)
            {
                deeds.Fade(mon, FadeIn, (sbyte)c.FadeLevel, 0, FadePeriod);
            }
            world.CreatureObjects[mon].LightFlags &= unchecked((byte)~LightDimmedBit);
        }
        if (changed)
        {
            seams.StateTold(mon);
        }
    }
}
