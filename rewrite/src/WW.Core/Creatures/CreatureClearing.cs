using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Creatures;

/// <summary>What clearing a creature's slot asks of the rest of the game.</summary>
// orig: MonsterClear_ (monster.c); its callees
public interface ICreatureClearSeams
{
    /// <summary>The hold triggers forget the creature.</summary>
    // orig: DelHoldTrigger_ (monster.c) seam
    void DeleteHoldTriggers(int mon);

    /// <summary>The NPC's record is given up: its queued messages, its queued actions' texts and its script.</summary>
    // orig: NpcDoneNPC_ (npc.c) seam
    void NpcDone(int mon);

    /// <summary>The NPCs that run a script, in order: the cleared creature is taken out, the ones after it moving up.</summary>
    // orig: _ActiveNpc, _numActiveNpc (d6glob.c)
    List<int> ActiveNpcs { get; }

    /// <summary>The attack queue forgets everything of the creature.</summary>
    // orig: ClearATQMonster_ (atqlist.c) seam; its second argument is 1
    void ClearAttackQueue(int mon);

    /// <summary>What hangs on the creature's object is freed.</summary>
    // orig: FreeMonsterAttachments_ (monster.c) seam
    void FreeAttachments(int mon);

    /// <summary>The object is taken off the object list at a place.</summary>
    // orig: RemOList_ (olist.c) seam
    void RemoveFromObjectList(WorldObject body, Vec3 place);

    /// <summary>The object is taken off its leaf's list, when it is filed in a leaf of an interior, and off its tile's list, when it is filed on a tile.</summary>
    // orig: bsp_remove_object_ (bspobj.c), Tile_RemoveObject_ (terrain.c) seams; each only when both of the object's words are not -1
    void RemoveFromRegistry(WorldObject body);

    /// <summary>The creature's object, or null when it has none; <see cref="FreeObject"/> frees it.</summary>
    // orig: _gMonster (monster.c); the record's pointer +4
    WorldObject? ObjectOf(int mon);

    /// <summary>The creature's object is freed: the slot has none after it.</summary>
    // orig: GraphObj_Free_ (graphobj.c) seam
    void FreeObject(int mon);

    /// <summary>What the pointer is on (<c>gTargetId</c>).</summary>
    // orig: _gTargetId (mpoly.c)
    uint Target { get; }

    /// <summary>The pointer is on nothing, and remembers nothing.</summary>
    // orig: ClearTarget_ (d6spoke.c) seam
    void ClearTarget();
}

/// <summary>
/// A creature's slot is cleared: its hold triggers, its NPC record and its place among the NPCs in play, its queued attacks, what hangs on it and its object go;
/// the slot is no longer in use and has no type; the pointer lets go of it. The rest of its record stays as it was.
/// </summary>
// orig: MonsterClear_ (monster.c); as the original behaves
// C: the network message (NetMsg_MONCLEAR_) is sent only by a network game's controller: single play sends none
public sealed class CreatureClearing(CreatureTable table, ICreatureClearSeams seams)
{
    /// <summary>Clears slot <paramref name="mon"/>.</summary>
    public void Clear(int mon)
    {
        seams.DeleteHoldTriggers(mon);
        var c = table[mon];
        if (c.Npc is not null || c.Mind is not null)
        {
            // orig: NpcDoneNPC_ (npc.c); purge dialogue before releasing the record, its script and its queued actions
            seams.NpcDone(mon);
            c.Npc = null;
            c.Mind = null;
            // every entry of the list that names it goes, the entries after it moving up
            seams.ActiveNpcs.RemoveAll(npc => npc == mon);
        }
        seams.ClearAttackQueue(mon);
        if (seams.ObjectOf(mon) is { } body)
        {
            Detach(seams, mon, body, c.Position);
            seams.FreeObject(mon);
        }
        c.InUse = 0;
        c.HasTemplate = false;
        c.Type = null;
        if (seams.Target == ObjectRef.Creature(mon).Value)
        {
            seams.ClearTarget();
        }
    }

    /// <summary>What hangs on a creature's object is freed and the object leaves the object list and the registry (its leaf and its tile), still allocated.</summary>
    // orig: FreeMonsterAttachments_ (monster.c), RemOList_ (olist.c), bsp_remove_object_ (bspobj.c)
    // orig: Tile_RemoveObject_ (terrain.c); C: the run that MonsterClear_, PCMonsterRemove_ and RemoveMonsterModel_ share
    public static void Detach(ICreatureClearSeams seams, int mon, WorldObject body, Vec3 place)
    {
        seams.FreeAttachments(mon);
        seams.RemoveFromObjectList(body, place);
        seams.RemoveFromRegistry(body);
    }
}
