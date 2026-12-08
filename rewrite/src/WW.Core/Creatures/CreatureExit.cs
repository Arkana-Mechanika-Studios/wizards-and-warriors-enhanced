using WW.Core.World;

namespace WW.Core.Creatures;

/// <summary>A creature leaves play for good (it vanishes), and whether a creature of a kind is still about.</summary>
// orig: MonsterVanishRemove_ (monster.c), WorldMonsterExists_ (monster.c); as the original behaves; tests: WW.FunctionTests AiAdaptersC
public sealed class CreatureExit(CreatureTable creatures, ObjectWorld world, ICreatureAiSeams seams)
{
    // the action and argument a vanished creature keeps: out of the story's way

    // AiFlags: bit 6 cleared, bit 1 (gone) set, bit 24 cleared; the picked target's tag bit for a creature

    /// <summary>
    /// A creature (not a party member) leaves play: the attack queue forgets it, its attachments are freed, its action becomes "gone", its object is hidden and leaves
    /// the grid, the interior and the tile it is filed in, its place is zeroed and it is marked gone. The player's picked target is dropped if it was this creature;
    /// a controlling machine of a network game tells the others.
    /// </summary>
    /// <param name="mon">The creature's slot.</param>
    /// <param name="pickedTarget">The player's picked target (<c>gTargetId</c>).</param>
    /// <param name="multiPlayer"><c>gMultiPlayer</c>.</param>
    /// <param name="controller"><c>gController</c>.</param>
    // orig: MonsterVanishRemove_ (monster.c); as the original behaves
    public void Vanish(int mon, uint pickedTarget, bool multiPlayer, bool controller)
    {
        if (mon < CreatureTable.PartySlots)
        {
            return;
        }
        seams.ForgetAttacks(mon);
        seams.FreeAttachments(mon);
        var c = creatures[mon];
        c.AnimSeq = 0;
        c.ActionAnimation = 0;
        c.AiFlags &= ~CreatureFlags.Vanishing;
        c.Action = (ushort)CreatureAction.Held;
        c.ActionArg = CreatureAction.Held;
        var obj = world.CreatureObjects[mon];
        obj.Visible = 0;
        world.Grid.Remove(obj, c.Position);
        if (obj.Leaf != -1 && obj.LeafInterior != -1)
        {
            seams.LeaveInterior(obj);
        }
        if (obj.TileX != -1 && obj.TileZ != -1)
        {
            seams.LeaveTile(obj);
        }
        c.Position = default;
        c.AiFlags |= CreatureFlags.Gone;
        c.AiFlags &= ~CreatureFlags.VanishStarted;
        if (pickedTarget == ObjectRef.Creature(mon).Value)
        {
            seams.ClearPickedTarget();
        }
        if (multiPlayer && controller)
        {
            seams.NetVanish(mon);
        }
    }

    /// <summary>Whether a creature of a kind (not the party) is in play, alive and not gone.</summary>
    // orig: WorldMonsterExists_ (monster.c); as the original behaves
    public bool Exists(int kind) => Exists(creatures, kind);

    /// <summary>Whether a creature of a kind (not the party) is in the table, in use, alive and not gone.</summary>
    // orig: WorldMonsterExists_ (monster.c); as the original behaves
    public static bool Exists(CreatureTable creatures, int kind)
    {
        for (var slot = CreatureTable.PartySlots; slot < creatures.Count; slot++)
        {
            var c = creatures[slot];
            if (c.InUse != 0 && c.Kind == kind && c.DeathState < 3 && (c.AiFlags & CreatureFlags.Gone) == 0)
            {
                return true;
            }
        }
        return false;
    }
}
