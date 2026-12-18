using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Fight;

/// <summary>The fight's own steps that a blow calls after it lands: damage and the special attacks. The C#'s fight answers them; the tests stand in for them.</summary>
// new: the boundary between the blow and the damage it does (fight.md)
public interface IFightSteps
{
    /// <summary>The victim takes damage; true when it took any (the hit message names the amount).</summary>
    // orig: DamageMonster_ (combat.c); C# (Damage.Hurt)
    bool Hurt(int victim, int amount, int attacker, int sound, int kind);

    /// <summary>A weapon's special attacks on the victim: poison, paralysis, draining and the rest; <paramref name="extra"/> 1 for a missile's.</summary>
    // orig: SpecialAttacks_ (combat.c); C# (SpecialAttacks.Strike)
    void SpecialAttacks(int victim, int attacker, int weapon, int extra);

    /// <summary>The last damage wrote a line for its victim (a death, or death cheated): a missile's hit shows it after its own.</summary>
    // orig: ExecMissile_ (combat.c); its test of the text DamageMonster_ (combat.c) wrote; C# (Damage.MadeLine)
    bool HurtWroteLine();
}

/// <summary>The fight's state that lies outside the creatures: the vampire's flag for one blow, and the bytes that say which quest creatures were killed.</summary>
// orig: _gVampireDrainFlag, _gVampireHealFlag, _gNoMerlinFlag (combat.c)
// orig: QuestKillTest_ (combat.c); writes the quest kill bytes (events.c reads them)
// orig: _WState (events.c); the kill bytes are part of it: byte n is state 200 + n of the whole array (16 spokes of 256)
// C: the C# keeps them
// C: apart from the WorldStates the quest kills write (a state error found by wiring), so they are now a window onto that array
public sealed class FightFlags(byte[]? worldStates = null)
{
    private const int KillFlagsFrom = 200, WorldStateBytes = 4096;
    private readonly byte[] _states = worldStates ?? new byte[WorldStateBytes];

    /// <summary>How many kill bytes there are.</summary>
    public const int KillFlagCount = 0xC00;

    /// <summary>The blow is the attacker's natural weapon: a vampire's bite drains (<c>gVampireDrainFlag</c>).</summary>
    public bool VampireDrain { get; set; }

    /// <summary>A vampire heals by its bite now (<c>gVampireHealFlag</c>), for the healing's own rules.</summary>
    public bool VampireHeal { get; set; }

    /// <summary>A weapon's specials are rolling: resistance leaves out the Merlin bonus (<c>gNoMerlinFlag</c>).</summary>
    public bool NoMerlin { get; set; }

    /// <summary>How many summoned creatures are listed.</summary>
    public const int ConjuredCount = 10;
    /// <summary>The slots of the summoned creatures, -1 none (<c>gConjureSlot</c>).</summary>
    // orig: _gConjureSlot (genenc.c)
    public short[] Conjured { get; } = [.. Enumerable.Repeat((short)-1, ConjuredCount)];

    /// <summary>The world states' array the kill bytes are part of (all spokes' 4,096 bytes): what <see cref="Events.WorldStates"/> is built over.</summary>
    public byte[] WorldStates => _states;

    /// <summary>The quest kill bytes, from the first; a quest creature cannot be hurt while its byte is 0.</summary>
    public ArraySegment<byte> KillFlags => new(_states, KillFlagsFrom, KillFlagCount);
}

/// <summary>The sound tables a blow draws its hit sounds from: presentation's data, indexed by the fight's draws.</summary>
/// <param name="Hit">Any hit (<c>hitASfx</c>, ten).</param>
/// <param name="HitStone">A hit on a creature of class 9 or 10 (<c>hitSSfx</c>, three).</param>
/// <param name="HitGhost">A hit on a creature of class 2 or 3 (<c>hitGSfx</c>, three).</param>
/// <param name="HitPunch">A punch, a kick, a claw (<c>hitPSfx</c>, three).</param>
/// <param name="Armor">A blow on armour or one that cannot hurt (<c>armorSfx</c>, nine).</param>
// orig: _hitASfx (combat.c), _hitSSfx (combat.c), _hitGSfx (combat.c), _hitPSfx (combat.c)
// orig: _armorSfx (combat.c)
public sealed record FightSounds(IReadOnlyList<int> Hit, IReadOnlyList<int> HitStone, IReadOnlyList<int> HitGhost, IReadOnlyList<int> HitPunch, IReadOnlyList<int> Armor)
{
    /// <summary>The spells' hit sounds (<c>_hitMSfx</c>, five): a spell's damage draws one of the first four, or five against heavy armour.</summary>
    // orig: _hitMSfx (combat.c); read by SpellDamage_ (combat.c) and RadialDamage_ (combat.c)
    public IReadOnlyList<int> MagicHit { get; init; } = [];
}

/// <summary>
/// A blow lands: who it angers, the weapon used, to hit against dodge, the damage and the wear of the weapon, then the shield and the parry, the traits' bonuses and the
/// critical, the damage itself and the special attacks; a close blow may earn an off-hand blow next.
/// </summary>
// orig: ExecFight_ (combat.c), ExecMissile_ (combat.c), NaturalLeader_ (combat.c), ArmorDamage_ (combat.c)
// orig: OpBlock_ (combat.c), SkillPlusTest_ (combat.c), SkillPlus_ (combat.c)
// as the original behaves; tests: WW.FunctionTests FightAdapters
public sealed class BlowLanding(CreatureTable table, ObjectWorld world, Party party, PartyMotion motion, IReadOnlyList<ItemKind> items, FightSounds sounds, FightFlags flags,
    CreatureDecisions decisions, GameRandom random, IFightSeams seams, IFightSteps steps)
{
    private const int Magical = 15;
    private const int SlayerItem = 196, SlayerSpecies = 52, TrainingSpecies = 128;
    private const short ClassStoneA = 9, ClassStoneB = 10, ClassGhostA = 2, ClassGhostB = 3;
    private const byte StyleClaw = 2, StyleNatural = 0x10, StylePunch = 0x40, StyleKick = 0x80;
    private const int ThrownHitSound = 9, DeadSound = 4;
    private const int ModeOffHand = 1, ModeMain = 0;
    private const int Reaching = 3;
    private const float ReachScale = 1f / 2048;
    private const int AlwaysHits = 0, AlwaysMisses = 19;
    private const int CriticalChance = 10, MostCritical = 3;
    private const float LeaderReach = 6144f;
    private const int NoDeed = -1;
    private const short DeedBlow = 21;
    private const byte FollowsOffHand = 2;
    private const int WearRoll = 400, WearFloor = 300, MostSkillLevel = 12;

    /// <summary>The message of the last blow, for the fight's log, with who struck whom and with which slot.</summary>
    public BlowMessage Message { get => _message; private set => _message = value with { Attacker = _attacker, Defender = _defender, WeaponSlot = _weaponSlot }; }

    // who the blow being landed is between, and the weapon's slot, for its message
    private BlowMessage _message;
    private int _attacker, _defender, _weaponSlot;

    /// <summary>The blow lands; false when nothing could happen (no attacker or no target in play), true when there is a line for the fight's log.</summary>
    // orig: ExecFight_ (combat.c); as the original behaves
    // C: the draws are, in order: the hit sound, the class's sound, the style's sound, the wording, the range, the miss roll, the sham damage or the armour's sound,
    // the to-hit and dodge draws of the members' skills, the d20, the damage dice, the damage bonus, the wear, the practice, the traits' draws, the criticals, the off-hand
    public bool Land(int att, int def, int mode)
    {
        if (att < 0 || def == CreatureTable.NoTarget || table[def].InUse == 0)
        {
            return false;
        }
        var a = table[att];
        var d = table[def];
        a.ActionTimer = 0;
        (_attacker, _defender, _weaponSlot) = (att, def, 0);
        Message = default;
        if (att < CreatureTable.PartySlots && def >= CreatureTable.PartySlots && d.Species != 0 && d.DeathState == 0)
        {
            // C: the original writes its NPC record (+0x118, +0x65) without a test: every creature with a species has one there; a creature the walk made with a
            // C: species has none. STAND-IN(-): WalkWorld.NpcEntry omits the record, so the partner is kept only where the record exists.
            if (d.Npc is { } npc)
            {
                d.Npc = npc with { TalkingTo = (sbyte)att };
            }
            decisions.SetTarget(def, att, 1);
            seams.NpcReacts(def, att, 0, 0);
        }
        // the weapon: the hand the attack chose, when the action is an attack
        int choice = a.ActionArg == CreatureAction.Attacking ? a.AttackHand : 0;
        if (choice is < 0 or > 3)
        {
            choice = 0;
        }
        var kind = CreatureTable.NoTarget;
        int weaponSlot = 0, ammoSlot = 0, weapon, weapon2;
        PartyMember? pc = null;
        if (att < CreatureTable.PartySlots)
        {
            pc = party[att]!;
            weaponSlot = pc.Ready[choice];
            _weaponSlot = weaponSlot;
            ammoSlot = pc.Ready[4];
            weapon = pc.ItemAt(weaponSlot).Id;
            weapon2 = pc.ItemIdAt(ammoSlot);
            if ((pc.ItemAt(weaponSlot).Flags & InventoryItem.Magical) != 0)
            {
                kind = Magical;
            }
            if (pc.ItemAt(weaponSlot).Id == SlayerItem && d.Species == SlayerSpecies)
            {
                kind = Magical;
            }
        }
        else
        {
            weapon = a.Equipment[choice];
            weapon2 = a.Equipment[4];
        }
        var hitSound = sounds.Hit[random.Next(10)];
        var bane = false;
        var size = 0;
        if (def >= CreatureTable.PartySlots && d.Type is { } dt)
        {
            if (dt.Class is ClassStoneA or ClassStoneB)
            {
                hitSound = sounds.HitStone[random.Next(3)];
            }
            if (dt.Class is ClassGhostA or ClassGhostB)
            {
                hitSound = sounds.HitGhost[random.Next(3)];
                bane = true;
            }
            size = dt.Size;
        }
        var w = items[weapon];
        var special = 0;
        var variant = 0;
        var natural = false;
        var twoPart = false;
        var reach = 0;
        switch (w.WeaponKind)
        {
            case ItemKind.CloseWeapon:
                if ((w.StyleB & StyleClaw) != 0 || (w.StyleA & (StylePunch | StyleKick)) != 0)
                {
                    hitSound = sounds.HitPunch[random.Next(3)];
                }
                if ((w.StyleA & (StylePunch | StyleKick)) != 0)
                {
                    special = pc is not null ? pc.SkillLevel(Skill.KungFu) : a.Type?.Skill ?? 0;
                }
                if ((w.StyleB & StyleNatural) != 0)
                {
                    natural = true;
                    if (pc is not null)
                    {
                        special += seams.ClassLevel(att, 0) / 3;
                    }
                    else if (a.Type is { } at)
                    {
                        special += at.Level / 3;
                    }
                }
                variant = random.Next(2);
                break;
            case ItemKind.ThrownWeapon:
                variant = random.Next(2) + 1;
                hitSound = ThrownHitSound;
                break;
            case ItemKind.Bow:
                twoPart = true;
                reach = Reaching;
                variant = random.Next(2) + 1;
                hitSound = ThrownHitSound;
                break;
        }
        var distance = PartyOrders.Distance(world.CreatureObjects[att].CollisionBase, world.CreatureObjects[def].CollisionBase);
        var rangePenalty = 0;
        if (!seams.WeaponReaches(att, def, weapon))
        {
            if (reach == 0)
            {
                Message = new BlowMessage(BlowLine.OutOfReach, -1, 0, false);
                return true;
            }
            rangePenalty = X87.Chop((distance - (double)w.Reach) * ReachScale);
            if (rangePenalty < 0)
            {
                rangePenalty = 0;
            }
        }
        if (d.DeathState is 2 or 1 || Invulnerable(def, kind))
        {
            Message = d.Species == TrainingSpecies
                ? new BlowMessage(BlowLine.Unhurt, -1, random.Next(32) + 112, false)
                : new BlowMessage(BlowLine.Unhurt, random.Next(2) + 1, 0, false);
            seams.Sound(sounds.Armor[random.Next(9)], def);
            return true;
        }
        if (d.HitPoints <= 0)
        {
            Message = new BlowMessage(BlowLine.AlreadyDead, -1, 0, false);
            seams.Sound(DeadSound, def);
            return true;
        }
        if (X87.Above(w.MinimumReach, distance) && reach != 0)
        {
            Message = new BlowMessage(BlowLine.TooClose, -1, 0, false);
            return true;
        }
        // to hit
        var acc = (pc is not null ? pc.ItemAt(weaponSlot).HitBonus : w.HitBonus) + a.Accuracy;
        if (twoPart)
        {
            acc += pc is not null ? pc.ItemAt(ammoSlot).HitBonus : items[weapon2].HitBonus;
        }
        if (size != 0)
        {
            int heft = pc is not null ? pc.ItemAt(weaponSlot).Heft : w.Heft;
            if (twoPart)
            {
                heft += pc is not null ? pc.ItemAt(ammoSlot).Heft : items[weapon2].Heft;
            }
            acc = HeftAgainstSize(acc, heft, size, a.Might);
        }
        if (special != 0)
        {
            acc += special;
        }
        else if (w.Skill > 0 && pc is not null)
        {
            acc += pc.SkillLevel((Skill)w.Skill);
        }
        var strength = 0;
        if (pc is not null && w.StrengthNeeded != 0)
        {
            strength = a.Strength - w.StrengthNeeded;
            if (strength > 0)
            {
                strength = w.StrengthNeeded <= 11 ? 0 : strength / 4;
            }
            acc += strength;
        }
        acc += a.Might;
        acc += NaturalLeader(att);
        if ((a.AiFlags & CreatureFlags.Unseen) != 0)
        {
            acc += 6;
        }
        else if ((a.AiFlags & CreatureFlags.Hidden) != 0)
        {
            acc += 3;
        }
        acc -= rangePenalty;
        if (a.Afflictions[Affliction.Blinded] != 0)
        {
            acc -= 10;
        }
        else if (a.Afflictions[Affliction.Frightened] != 0)
        {
            acc -= 2;
        }
        else if ((a.Status & CreatureStatus.Reckless) != 0)
        {
            acc += 2;
        }
        if (pc is not null)
        {
            acc -= seams.Encumbrance(att);
        }
        // the defender's posture: 0 helpless, -1 hampered, 1 free
        int posture;
        if (d.Afflictions[Affliction.Asleep] != 0 || d.Afflictions[Affliction.Paralyzed] != 0 || d.DeathState != 0)
        {
            acc += 10;
            posture = 0;
        }
        else if (d.Afflictions[Affliction.Blinded] != 0)
        {
            posture = -1;
            acc += 8;
        }
        else if (d.Afflictions[Affliction.Frightened] != 0)
        {
            posture = -1;
            acc += 4;
        }
        else if ((d.Status & CreatureStatus.Reckless) != 0)
        {
            posture = -1;
            acc += 6;
        }
        else
        {
            posture = 1;
        }
        if ((d.AiFlags & CreatureFlags.Unseen) != 0)
        {
            acc -= 6;
        }
        else if ((d.AiFlags & CreatureFlags.Hidden) != 0)
        {
            acc -= 3;
        }
        if (mode == ModeOffHand && pc is not null)
        {
            var off = pc.SkillLevel(Skill.SecondWeapon) / 2;
            acc -= 4;
            acc += off > 4 ? 4 : off;
        }
        var armor = d.ArmorClass + d.ArmorBonus;
        int shield = d.ShieldValue;
        var dodge = 0;
        if (posture != 0)
        {
            dodge = d.Defense;
            dodge += posture > 0 || d.Agility <= 0 ? d.Agility : d.Agility / 2;
            if (seams.Traits.TraitUsable(def, (int)Trait.Dodge))
            {
                dodge += posture > 0 ? 4 : 2;
            }
        }
        if (def < CreatureTable.PartySlots)
        {
            dodge -= 2 * seams.Encumbrance(def);
        }
        if (seams.Traits.TraitUsable(att, (int)Trait.NobleCause) && bane)
        {
            acc += 3;
        }
        if (seams.Traits.TraitUsable(att, (int)Trait.AncestralGuide))
        {
            acc += 2;
        }
        if (pc is not null)
        {
            acc += random.Next(pc.SkillLevel(Skill.Gallantry));
        }
        if (def < CreatureTable.PartySlots)
        {
            acc -= random.Next(party[def]!.SkillLevel(Skill.Leadership));
        }
        var roll = random.Next(20);
        if (def >= CreatureTable.PartySlots && d.Species == TrainingSpecies)
        {
            roll = AlwaysHits;
        }
        if (roll != AlwaysHits && (roll == AlwaysMisses || acc - dodge <= roll))
        {
            Message = new BlowMessage(BlowLine.Miss, -1, 0, false);
            return true;
        }
        // damage
        var dice = twoPart ? (pc is not null ? pc.ItemAt(ammoSlot).Damage : items[weapon2].Damage) : (pc is not null ? pc.ItemAt(weaponSlot).Damage : w.Damage);
        var rolled = Dice(dice);
        var dmg = rolled;
        if (!natural)
        {
            if (strength > 0)
            {
                dmg = rolled + strength;
            }
            else if (strength < 0)
            {
                var lack = Abs(strength) / 2;
                var half = rolled / 2;
                dmg -= lack > half ? half : lack;
            }
            if (a.DamageBonus > 0)
            {
                dmg += random.Next(a.DamageBonus) + 1;
            }
            else if (a.DamageBonus < 0)
            {
                dmg -= random.Next(Abs(a.DamageBonus)) + 1;
            }
        }
        var broke = false;
        if (!natural && pc is not null)
        {
            var full = w.Durability.Count * w.Durability.Sides + w.Durability.Bonus;
            if (full > 0)
            {
                var it = pc.ItemAt(weaponSlot);
                dmg -= (dmg - it.Condition * dmg / full) / 2;
                broke = Wear(att, weaponSlot, it, full, armor);
            }
        }
        var parry = (twoPart ? (pc is not null ? pc.ItemAt(ammoSlot).Parry : items[weapon2].Parry) : (pc is not null ? pc.ItemAt(weaponSlot).Parry : w.Parry)) + special;
        if (roll != AlwaysHits && (roll == AlwaysMisses || parry + acc - armor - shield <= roll))
        {
            var byShield = shield > 0 && parry + acc - armor > roll;
            if (!natural)
            {
                WearArmor(def, dmg, byShield);
            }
            Message = new BlowMessage(byShield ? BlowLine.ShieldBlocks : BlowLine.Parried, variant, 0, broke);
            Block(def);
            return true;
        }
        if (!natural)
        {
            WearArmor(def, dmg, false);
        }
        if (special != 0)
        {
            dmg += Dice(new Dice(2, special, 0));
            Practice(att, (int)Skill.KungFu, random.Next(2) + 1, def);
        }
        else if (w.Skill != 0)
        {
            Practice(att, w.Skill, random.Next(2) + 1, def);
        }
        if (mode == ModeOffHand)
        {
            Practice(att, (int)Skill.SecondWeapon, random.Next(2) + 1, def);
        }
        if (!natural)
        {
            dmg = Bonuses(att, def, dmg, bane, a, d);
        }
        if (dmg <= 0)
        {
            Message = new BlowMessage(BlowLine.NoDamage, -1, 0, broke);
            return true;
        }
        if ((a.AiFlags & CreatureFlags.Hidden) != 0)
        {
            seams.RevealFromShadow(att, def);
        }
        if ((d.AiFlags & CreatureFlags.Hidden) != 0)
        {
            seams.RevealFromShadow(def, att);
        }
        flags.VampireDrain = natural;
        var hurt = steps.Hurt(def, dmg, att, hitSound, kind);
        Message = new BlowMessage(hurt ? BlowLine.Hit : BlowLine.HitNothing, -1, dmg, broke);
        flags.VampireDrain = false;
        steps.SpecialAttacks(def, att, weapon, 0);
        if (w.Provokes == 2 && d.Species != 0 && d.Npc is not null)
        {
            seams.NpcReacts(def, att, 2, weapon);
        }
        if (mode == ModeMain && pc is not null && d.DeathState < 3 && w.WeaponKind == ItemKind.CloseWeapon)
        {
            OffHandFollows(att, def, pc, special);
        }
        return true;
    }

    // a weapon too light for a big foe counts against the blow, a heavier one for it; with no heft at all three or five times the size
    // C: the might's sign decides; equal heft and size change nothing
    private static int HeftAgainstSize(int acc, int heft, int size, short might)
    {
        if (heft <= 0)
        {
            return acc - (might > 0 ? 3 * size : 5 * size);
        }
        if (size > heft)
        {
            return might > 0 ? acc : acc - 2;
        }
        if (size < heft && might >= 0)
        {
            return acc + 2;
        }
        return acc;
    }

    /// <summary>What a missile brings to its hit: the item it is, the special item, its parry, to-hit, heft and damage dice.</summary>
    /// <param name="Item">The item kind that hits: reach, sound, skill and strength.</param>
    /// <param name="Special">The item whose special attacks it carries.</param>
    /// <param name="Parry">The parry it adds.</param>
    /// <param name="Accuracy">Its bonus to hit.</param>
    /// <param name="Heft">Its heft against the target's size.</param>
    /// <param name="Damage">Its damage dice.</param>
    // orig: ExecMissile_ (combat.c); its stack arguments
    public readonly record struct MissileHit(int Item, int Special, int Parry, int Accuracy, int Heft, Dice Damage);

    /// <summary>
    /// A missile reaches its target: 0 nothing could happen, 1 nothing happened (a miss, a block, no harm), 2 the hit was resolved. <paramref name="hitMode"/> 1: it
    /// never connected; 2: it could not hurt.
    /// </summary>
    // orig: ExecMissile_ (combat.c); as the original behaves
    // C: like the blow, without wear, criticals or the off-hand; the shadows count 8 and 4; the traits are HasTrait_'s; a miss is a d20 at or above the to-hit less the
    // dodge; a strength shortfall takes a third of itself off the damage, at most half; the range penalty is not held at 0
    public int LandMissile(int att, int def, int hitMode, in MissileHit hit)
    {
        if (def == CreatureTable.NoTarget || table[def].InUse == 0)
        {
            return 0;
        }
        var d = table[def];
        if (att >= 0)
        {
            table[att].ActionTimer = 0;
        }
        (_attacker, _defender, _weaponSlot) = (att, def, 0);
        Message = default;
        if (att is >= 0 and < CreatureTable.PartySlots && def >= CreatureTable.PartySlots && d.Species != 0 && d.DeathState == 0)
        {
            // C: the original writes its NPC record (+0x118, +0x65) without a test: every creature with a species has one there; a creature the walk made with a
            // C: species has none. STAND-IN(-): WalkWorld.NpcEntry omits the record, so the partner is kept only where the record exists.
            if (d.Npc is { } npc)
            {
                d.Npc = npc with { TalkingTo = (sbyte)att };
            }
            decisions.SetTarget(def, att, 1);
            seams.NpcReacts(def, att, 0, 0);
        }
        if (hitMode == 1)
        {
            Message = new BlowMessage(BlowLine.MissedByMode, -1, 0, false);
            return 1;
        }
        if (hitMode == 2 || d.DeathState is 2 or 1 || Invulnerable(def, 0))
        {
            Message = new BlowMessage(BlowLine.Unhurt, random.Next(2) + 1, 0, false);
            seams.Sound(sounds.Armor[random.Next(9)], def);
            return 1;
        }
        var a = table[att];
        var hitSound = sounds.Hit[random.Next(10)];
        var bane = false;
        var size = 0;
        if (def >= CreatureTable.PartySlots && d.Type is { } dt)
        {
            if (dt.Class is ClassStoneA or ClassStoneB)
            {
                hitSound = sounds.HitStone[random.Next(3)];
            }
            if (dt.Class is ClassGhostA or ClassGhostB)
            {
                hitSound = sounds.HitGhost[random.Next(3)];
                bane = true;
            }
            size = dt.Size;
        }
        var w = items[hit.Item];
        var special = 0;
        var reach = 0;
        var variant = 0;
        switch (w.WeaponKind)
        {
            case ItemKind.CloseWeapon:
                if ((w.StyleB & StyleClaw) != 0 || (w.StyleA & StylePunch) != 0)
                {
                    hitSound = sounds.HitPunch[random.Next(3)];
                }
                if ((w.StyleA & (StylePunch | StyleKick)) != 0)
                {
                    special = att < CreatureTable.PartySlots ? party[att]!.SkillLevel(Skill.KungFu) : a.Type?.Skill ?? 0;
                }
                variant = random.Next(2);
                break;
            case ItemKind.ThrownWeapon:
                reach = 2;
                variant = random.Next(2) + 1;
                hitSound = ThrownHitSound;
                break;
            case ItemKind.Bow:
                reach = Reaching;
                variant = random.Next(2) + 1;
                hitSound = ThrownHitSound;
                break;
        }
        var rangePenalty = 0;
        if (!seams.WeaponReaches(att, def, hit.Item))
        {
            if (reach == 0)
            {
                Message = new BlowMessage(BlowLine.OutOfReach, -1, 0, false);
                return 1;
            }
            var distance = PartyOrders.Distance(world.CreatureObjects[att].CollisionBase, world.CreatureObjects[def].CollisionBase);
            rangePenalty = X87.Chop((distance - (double)w.Reach) * ReachScale);
        }
        if (d.HitPoints <= 0)
        {
            Message = new BlowMessage(BlowLine.AlreadyDead, -1, 0, false);
            seams.Sound(DeadSound, def);
            return 2;
        }
        var acc = a.Accuracy + hit.Accuracy;
        if (size != 0)
        {
            acc = HeftAgainstSize(acc, hit.Heft, size, a.Might);
        }
        if (special != 0)
        {
            acc += special;
        }
        else if (w.Skill > 0 && att < CreatureTable.PartySlots)
        {
            acc += party[att]!.SkillLevel((Skill)w.Skill);
        }
        var shortfall = 0;
        if (att < CreatureTable.PartySlots && w.StrengthNeeded != 0)
        {
            shortfall = a.Strength - w.StrengthNeeded;
            if (shortfall > 0)
            {
                shortfall = 0;
            }
            acc += shortfall;
        }
        acc += a.Might;
        acc += NaturalLeader(att);
        acc -= rangePenalty;
        if (a.Afflictions[Affliction.Blinded] != 0)
        {
            acc -= 10;
        }
        else if (a.Afflictions[Affliction.Frightened] != 0)
        {
            acc -= 2;
        }
        int posture;
        if (d.Afflictions[Affliction.Asleep] != 0 || d.Afflictions[Affliction.Paralyzed] != 0 || d.DeathState != 0)
        {
            acc += 10;
            posture = 0;
        }
        else if (d.Afflictions[Affliction.Blinded] != 0)
        {
            acc += 8;
            posture = -1;
        }
        else if (d.Afflictions[Affliction.Frightened] != 0)
        {
            acc += 4;
            posture = -1;
        }
        else
        {
            posture = 1;
        }
        if ((d.AiFlags & CreatureFlags.Unseen) != 0)
        {
            acc -= 8;
        }
        else if ((d.AiFlags & CreatureFlags.Hidden) != 0)
        {
            acc -= 4;
        }
        var armor = d.ArmorClass + d.ArmorBonus;
        int shield = d.ShieldValue;
        var dodge = 0;
        if (posture != 0)
        {
            dodge = d.Defense;
            dodge += posture > 0 || d.Agility <= 0 ? d.Agility : d.Agility / 2;
            if (seams.Traits.TraitUsable(def, (int)Trait.Dodge))
            {
                dodge += posture > 0 ? 4 : 2;
            }
        }
        if (def < CreatureTable.PartySlots)
        {
            dodge -= 2 * seams.Encumbrance(def);
        }
        if (seams.Traits.HasTrait(att, (int)Trait.NobleCause) && bane)
        {
            acc += 3;
        }
        if (seams.Traits.HasTrait(att, (int)Trait.HawksBrow))
        {
            acc += 3;
        }
        if (seams.Traits.HasTrait(att, (int)Trait.AncestralGuide))
        {
            acc += 2;
        }
        var roll = random.Next(20);
        if (roll != AlwaysHits && (roll == AlwaysMisses || roll >= acc - dodge))
        {
            Message = new BlowMessage(BlowLine.Miss, -1, 0, false);
            return 1;
        }
        var parry = hit.Parry + special;
        if (roll != AlwaysHits && (roll == AlwaysMisses || parry + acc - armor - shield <= roll))
        {
            var byShield = shield > 0 && parry + acc - armor > roll;
            Message = new BlowMessage(byShield ? BlowLine.ShieldBlocks : BlowLine.Parried, variant, 0, false);
            Block(def);
            return 1;
        }
        var rolled = Dice(hit.Damage);
        var dmg = rolled;
        if (shortfall < 0)
        {
            var cut = Abs(shortfall) / 3;
            var half = rolled / 2;
            dmg -= cut > half ? half : cut;
        }
        if (special != 0)
        {
            dmg += Dice(new Dice(2, special, 0));
            Practice(att, (int)Skill.KungFu, random.Next(2) + 1, def);
        }
        else if (w.Skill != 0)
        {
            Practice(att, w.Skill, random.Next(2) + 1, def);
        }
        if (seams.Traits.HasTrait(att, (int)Trait.HawksBrow))
        {
            dmg += dmg / 5 + 1;
        }
        if (seams.Traits.HasTrait(att, (int)Trait.NobleCause) && bane)
        {
            dmg += dmg / 5 + 1;
        }
        if (seams.Traits.HasTrait(def, (int)Trait.OathOfScrolls))
        {
            var fifth = dmg / 5;
            dmg += random.Next(2) + fifth;
        }
        if (seams.Traits.HasTrait(def, (int)Trait.GuardianWard))
        {
            var fifth = dmg / 5;
            dmg -= random.Next(2) + fifth;
        }
        if (seams.Traits.HasTrait(def, (int)Trait.OathOfSwords))
        {
            var fifth = dmg / 5;
            dmg -= random.Next(2) + fifth;
        }
        if (seams.Traits.HasTrait(def, (int)Trait.Berserk))
        {
            dmg += dmg / 4 + 1;
        }
        if ((d.Status & CreatureStatus.Reckless) != 0)
        {
            dmg += dmg;
        }
        if (dmg <= 0)
        {
            Message = new BlowMessage(BlowLine.NoDamage, -1, 0, false);
            return 1;
        }
        flags.VampireDrain = false;
        var hurt = steps.Hurt(def, dmg, att, hitSound, -1);
        Message = new BlowMessage(hurt ? BlowLine.Hit : BlowLine.HitNothing, -1, dmg, false);
        steps.SpecialAttacks(def, att, hit.Special, 1);
        if (steps.HurtWroteLine())
        {
            seams.Log.Report(new FightReport(FightLine.Attack, def, att, 0, 0, -1, 0));
        }
        return 2;
    }

    // the traits' bonuses, the members' skills and the critical
    // C: each trait asks the sheet in this order; the criticals of attacker and defender each draw only when the trait is there
    private int Bonuses(int att, int def, int dmg, bool bane, Creature a, Creature d)
    {
        if (seams.Traits.TraitUsable(att, (int)Trait.ArmOfArgus))
        {
            dmg += random.Next(5) + 4;
        }
        if (seams.Traits.TraitUsable(att, (int)Trait.Ironmight))
        {
            dmg += dmg / 10 + 1;
        }
        if (seams.Traits.TraitUsable(att, (int)Trait.Berserk))
        {
            dmg += dmg / 4;
        }
        if (seams.Traits.TraitUsable(att, (int)Trait.NobleCause) && bane)
        {
            dmg += dmg / 5 + 1;
        }
        if (att < CreatureTable.PartySlots)
        {
            dmg += random.Next(party[att]!.SkillLevel(Skill.Gallantry) / 2);
        }
        if (def < CreatureTable.PartySlots)
        {
            dmg -= random.Next(party[def]!.SkillLevel(Skill.Leadership) / 2);
        }
        if (seams.Traits.TraitUsable(def, (int)Trait.Berserk))
        {
            dmg += dmg / 4 + 1;
        }
        if (seams.Traits.HasTrait(def, (int)Trait.OathOfScrolls))
        {
            var fifth = dmg / 5;
            dmg += random.Next(2) + fifth;
        }
        if (seams.Traits.HasTrait(def, (int)Trait.GuardianWard))
        {
            var fifth = dmg / 5;
            dmg -= random.Next(2) + fifth;
        }
        if (seams.Traits.HasTrait(def, (int)Trait.OathOfSwords))
        {
            var fifth = dmg / 5;
            dmg -= random.Next(2) + fifth;
        }
        var critical = 0;
        if (seams.Traits.TraitUsable(att, (int)Trait.Fury) && random.Next(100) < CriticalChance)
        {
            critical = 1;
        }
        if (seams.Traits.TraitUsable(def, (int)Trait.Fury) && random.Next(100) < CriticalChance)
        {
            critical = 1;
        }
        if ((a.BlowFlags & 1) != 0)
        {
            critical = 1;
        }
        if ((a.Status & CreatureStatus.Reckless) != 0)
        {
            critical = 1;
        }
        if ((a.AiFlags & (CreatureFlags.Unseen | CreatureFlags.Hidden)) != 0 && seams.Traits.TraitUsable(att, (int)Trait.Backstab))
        {
            critical++;
        }
        if (critical > MostCritical)
        {
            critical = MostCritical;
        }
        if ((d.Status & CreatureStatus.Reckless) != 0)
        {
            critical++;
        }
        return critical != 0 ? dmg * (critical + 1) : dmg;
    }

    // a close blow by a member with a close weapon in the other hand may earn an off-hand blow; a member with nothing queued queues it
    // C: the draw is of 12 against the off-hand skill plus the special skill
    private void OffHandFollows(int att, int def, PartyMember pc, int special)
    {
        var second = pc.Ready[1];
        if (second == -1)
        {
            return;
        }
        var id = pc.Items[second].Id;
        if (id <= 0 || items[id].Category != ItemKind.Weapon || items[id].WeaponKind != ItemKind.CloseWeapon)
        {
            return;
        }
        if (random.Next(12) >= pc.SkillLevel(Skill.SecondWeapon) + special)
        {
            return;
        }
        table[att].BlowFlags |= FollowsOffHand;
        if (motion.ActionQueue[att].Action == NoDeed)
        {
            motion.ActionQueue[att] = new QueuedDeed(DeedBlow, (short)def, 0, 0);
        }
    }

    // C: cdq, xor, sub: the smallest int stays itself
    private static int Abs(int v) => v < 0 ? -v : v;     // the original's neg: int.MinValue stays itself (Math.Abs would throw)

    // the sum of the dice
    private int Dice(Dice dice)
    {
        var sum = dice.Bonus;
        for (var n = dice.Count; n > 0; n--)
        {
            sum += random.Next(dice.Sides) + 1;
        }
        return sum;
    }

    /// <summary>Whether a creature cannot be hurt by a blow of this kind: two quest creatures until their quests allow it, and creatures that only magic hurts.</summary>
    // orig: MonsterInvulnerable_ (combat.c); as the original behaves
    // C: the second quest creature is healed to 1,000 hit points and brought back to life once its quest allows it to be hurt
    public bool Invulnerable(int mon, int kind)
    {
        var c = table[mon];
        if (table.Shield.Covers(mon) || (c.Species == QuestGuardian && flags.KillFlags[GuardianFlag] == 0))   // DIVERGENCE (D17): a talker shielded
        {
            return true;
        }
        if (c.Species == QuestWarden)
        {
            if (flags.KillFlags[WardenFlag] == 0)
            {
                return true;
            }
            if (c.HitPoints < WardenHitPoints)
            {
                c.DeathState = 0;
                c.HitPoints = WardenHitPoints;
            }
        }
        if ((c.AiFlags & CreatureFlags.SpecialKind) != 0)
        {
            return c.Type is not { Class: MagicClass } || kind != Magical;
        }
        return false;
    }

    private const short QuestGuardian = 0x49, QuestWarden = 0x48, WardenHitPoints = 1000, MagicClass = 12;
    private const int GuardianFlag = 0xB78, WardenFlag = 0xB73;

    /// <summary>A party member gets a leader's bonus of 1 when another member who leads (trait 64) stands within 6,144 units; a leader gets none.</summary>
    // orig: NaturalLeader_ (combat.c); as the original behaves; C: the distance's float is compared as an integer of its bits (signed): a negative one is near
    public int NaturalLeader(int member)
    {
        if (member is < 0 or >= CreatureTable.PartySlots || seams.Traits.TraitUsable(member, (int)Trait.NaturalLeader))
        {
            return 0;
        }
        foreach (var other in world.Party)
        {
            if (other != member && seams.Traits.TraitUsable(other, (int)Trait.NaturalLeader)
                && X87.BitsBelow(PartyOrders.Distance(world.CreatureObjects[member].CollisionBase, world.CreatureObjects[other].CollisionBase), LeaderReach))
            {
                return 1;
            }
        }
        return 0;
    }

    // the wear of an item: a draw against its toughness, then a part of the damage; true when it broke (a draw of 400 below toughness + 300 spares it)
    // C: the part is the draw of a third of the armour plus 2, times 100 less the toughness, over 100; it breaks when what is left is not above half its full condition
    private bool Wear(int member, int slot, InventoryItem it, int full, int against)
    {
        var tough = (int)it.Toughness;
        if (random.Next(WearRoll) < tough + WearFloor)
        {
            return false;
        }
        var wear = random.Next(against / 3 + 2) * (100 - tough) / 100;
        if (full / 2 < it.Condition - wear)
        {
            it.Condition -= (short)wear;
            return false;
        }
        seams.BreakItem(member, slot);
        return true;
    }

    /// <summary>A blow wears the defender's armour: a party member's shield when the shield stopped it, otherwise one of its worn armour pieces at random.</summary>
    // orig: ArmorDamage_ (combat.c)
    // as the original behaves; C: only the first worn shield counts, but its draw of 1 is still made; the pack's 56 slots are searched
    public bool WearArmor(int def, int dmg, bool byShield)
    {
        if (dmg <= 0 || def >= CreatureTable.PartySlots)
        {
            return false;
        }
        if (byShield && table[def].ShieldValue == 0)
        {
            return false;
        }
        var pc = party[def]!;
        var worn = new List<int>();
        for (var slot = 0; slot < PackSlots && !(byShield && worn.Count > 0); slot++)
        {
            var it = pc.Items[slot];
            if (it.Id != 0 && items[it.Id].Category == (byShield ? ItemKind.Shield : ItemKind.Armor) && (it.Flags & InventoryItem.Equipped) != 0)
            {
                worn.Add(slot);
            }
        }
        if (worn.Count == 0)
        {
            return false;
        }
        var pick = worn[random.Next(worn.Count)];
        var piece = pc.Items[pick];
        var k = items[piece.Id];
        var full = k.Durability.Count * k.Durability.Sides + k.Durability.Bonus;
        return full > 0 && Wear(def, pick, piece, full, dmg);
    }

    private const int PackSlots = 56;

    /// <summary>The defender stops the blow: a ready or walking one takes its blocking stance; the armour's sound plays.</summary>
    // orig: OpBlock_ (combat.c); as the original behaves; C: without a blocking sequence it plays its action's sequence, then nothing
    public void Block(int mon)
    {
        var c = table[mon];
        if (c.Action is 0 or 1)
        {
            c.Action = 5;
            c.ActionArg = 0;
            c.ActionAnimation = (short)seams.Animations.ReadyAnimation(mon, 47);
            var sequence = seams.Animations.BlockAnimation(mon, 85);
            int next = c.ActionAnimation;
            if (!seams.Animations.HasAnimation(mon, sequence))
            {
                sequence = c.ActionAnimation;
                next = -1;
            }
            seams.Animations.PlayAnimation(mon, sequence, next, -1, -1);
            seams.StateTold(mon);
        }
        seams.Sound(sounds.Armor[random.Next(9)], mon);
    }

    /// <summary>A party member is given skill points (a quarter more with trait 35) while the skill is below level 12 and has any points.</summary>
    // orig: SkillPlus_ (combat.c); as the original behaves; C: any amount but 0 is given, a negative one too
    public void Train(int member, int skill, int amount)
    {
        if (member is < 0 or >= CreatureTable.PartySlots || amount == 0)
        {
            return;
        }
        var pc = party[member]!;
        if (pc.BaseSkillLevel(skill) >= MostSkillLevel || pc.SkillPoints[skill] <= 0)
        {
            return;
        }
        if (seams.Traits.HasTrait(member, (int)Trait.QuickLearner))
        {
            amount += amount / 4;
        }
        pc.SkillPoints[skill] += (short)amount;
        seams.SkillTold(member, skill);
    }

    /// <summary>A party member practises a skill against a foe: points are added while its level is below 12 and below half the foe's level plus one (a quarter more with trait 35).</summary>
    // orig: SkillPlusTest_ (combat.c)
    // as the original behaves; C: a skill with no points is not practised; the level against the foe includes the bonus trait, the limit of 12 does not
    public void Practice(int member, int skill, int amount, int foe)
    {
        if (member is < 0 or >= CreatureTable.PartySlots || foe == CreatureTable.NoTarget || amount <= 0)
        {
            return;
        }
        var pc = party[member]!;
        if (pc.BaseSkillLevel(skill) >= MostSkillLevel || table[foe].Type is not { } ft)
        {
            return;
        }
        var limit = ft.Level / 2 + 1;
        var level = pc.SkillLevel((Skill)skill);
        if (pc.SkillPoints[skill] <= 0 || level >= limit)
        {
            return;
        }
        if (seams.Traits.HasTrait(member, (int)Trait.QuickLearner))
        {
            amount += amount / 4;
        }
        pc.SkillPoints[skill] += (short)amount;
        seams.SkillTold(member, skill);
    }
}
