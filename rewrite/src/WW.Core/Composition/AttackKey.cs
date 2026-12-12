using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>
/// The attack key's target: what a left click in the view would act on for the steered member. The creature under the pointer when there is one; else the
/// nearest hostile creature the member sees, in reach of its readied weapon (the fight's ready mode) or of a harming spell it readied (the sorcery's), and
/// at most a quarter turn to either side of the way it faces; else none (the caller sounds the refusal). Choosing changes nothing: the caller then gives the
/// same order a click gives (<see cref="WalkClicks.Click(uint)"/>), so every rule, timing and the time-phase stay the click's.
/// </summary>
// new: our own key (GitHub issue #3); the original has no key that strikes (its Cmd_* commands, cmd.c, only choose the ready mode)
public static class AttackKey
{
    // the reach of a member's deed on another as the original's portrait click measures it (ProcessRosterAction_'s 6144 for the spells): the farthest a
    // creature is looked for, whatever the weapon (a bow's reach has no end of its own)
    private const float FarthestReach = 6144f;
    private const int HarmsFoe = 0, HarmsAlso = 1;
    private const uint Fought = 0x80000000;
    private const int NoPartner = -1;
    private const byte Rideable = 0x40, Stationary = 0x80, Animal = 2, Vessel = 1;

    /// <summary>
    /// The tag the key acts on for <paramref name="member"/>: <paramref name="pointed"/> when it is a creature (the pointer's target in the view, 0 for none),
    /// else the nearest hostile creature in reach and in front; 0 when there is none. <paramref name="apart"/> is the distance between two creatures and
    /// whether the level blocks the line between them (<see cref="WalkInterface.Apart"/>).
    /// </summary>
    public static uint Target(WalkWorld world, Func<int, int, (float Distance, bool Blocked)> apart, int member, uint pointed)
    {
        if (new ObjectRef(pointed).IsCreature)
        {
            return pointed;
        }
        var mode = world.Controls.Modes[member];
        Func<int, bool>? reaches = mode switch
        {
            WalkClicks.FightReadyMode => target => WeaponReaches(world, member, target),
            WalkClicks.SpellReadyMode when world.Clicks?.World?.Spells.GoodBadMagic(world.Controls.Data[member]) is HarmsFoe or HarmsAlso => _ => true,
            _ => null,
        };
        if (reaches is null)
        {
            return 0;
        }
        var (best, nearest) = (-1, float.MaxValue);
        for (var slot = CreatureTable.PartySlots; slot < world.Creatures.Count; slot++)
        {
            if (!Hostile(world, slot) || !InFront(world.Creatures[member], world.Creatures[slot]))
            {
                continue;
            }
            var (distance, blocked) = apart(member, slot);
            if (blocked || !X87.Below(distance, FarthestReach) || !X87.Below(distance, nearest) || !reaches(slot))
            {
                continue;
            }
            (best, nearest) = (slot, distance);
        }
        return best < 0 ? 0 : ObjectRef.Creature(best).Value;
    }

    /// <summary>
    /// A creature the party has not made peace with: in play and alive, not a mount, a ship or a wreck, and not an NPC the party has not fought that talks
    /// to nobody (the pointer's peace, <see cref="Interface.TargetCreature.NpcAtPeace"/>).
    /// </summary>
    public static bool Hostile(WalkWorld world, int slot)
    {
        var c = world.Creatures[slot];
        if (c.InUse == 0 || c.DeathState != DeathStates.Alive || c.Type is not { } type)
        {
            return false;
        }
        return (type.KindFlags & (Rideable | Stationary | Animal)) == 0 && (type.KindFlags2 & Vessel) == 0 && !AtPeace(world, slot);
    }

    /// <summary>
    /// The creature has an NPC number the party has not fought (its mind bit 31 clear) and talks to nobody: the pointer's peace. A creature the walk made has no
    /// NPC record and talks to nobody, as a fresh record.
    /// </summary>
    // orig: TargetPointerType_ (d6spoke.c); its NPC test: gNpcMBits[number] bit 31 and the record's partner (+0x65) -1
    public static bool AtPeace(WalkWorld world, int slot)
    {
        var c = world.Creatures[slot];
        var bits = world.Npcs.Npc.MindBits;
        return c.Species > 0 && c.Species < bits.Length && (bits[c.Species] & Fought) == 0 && (c.Npc?.TalkingTo ?? NoPartner) == NoPartner;
    }

    // either of the member's two hand weapons may be used on the target as the fight tests them before a blow (EquipWeaponInRange_'s tests, nothing readied)
    private static bool WeaponReaches(WalkWorld world, int member, int target) =>
        world.Inventory.Members[member] is { } pc
        && (world.Deeds.Weapons.MemberWeapon(member, target, pc.Ready[WeaponChoice.HandSlot]) == WeaponChoice.Fits
            || world.Deeds.Weapons.MemberWeapon(member, target, pc.Ready[WeaponChoice.SecondHandSlot]) == WeaponChoice.Fits);

    // the target is not behind the member: at most a quarter turn to either side of the way it faces, on the ground's plane
    private static bool InFront(Physics.Creature self, Physics.Creature other)
    {
        var facing = self.Facing;
        var (dx, dz) = (other.Position.X - self.Position.X, other.Position.Z - self.Position.Z);
        return (facing.X * dx) + (facing.Z * dz) >= 0;
    }
}
