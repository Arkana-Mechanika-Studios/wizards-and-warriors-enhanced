using WW.Core.Collision;
using WW.Core.Events;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>What a door's push asks of the walk's world: its clip, its object test, its push list, its object grid and its terrain registry.</summary>
// orig: liftpush_r_, rotpush_r_ (pushy.c), Ent_RestoreObjPositions_ (entity.c): the callees EntityPushing leaves to the world
// new: the walk's answers to IDoorPushSeams
public sealed class WalkDoorPush(WorldClip clip, ObjectCollider collider, ObjectWorld world, TerrainRegistry registry, List<WorldObject> pushList) : IDoorPushSeams
{
    private const float NoStepUp = 0f;

    /// <inheritdoc/>
    // orig: collide_seg2world_ (collide.c); the door's own model is skipped as g_collSkipModel skips it; not sliding, no step up
    public ClipResult Clip(Vec3 from, Vec3 to, int skipModel)
    {
        var before = clip.SkippedModel;
        clip.SkippedModel = skipModel;
        try
        {
            return clip.Clip(from, to, false, NoStepUp, default);
        }
        finally
        {
            clip.SkippedModel = before;
        }
    }

    /// <inheritdoc/>
    // orig: ObjectCollision_nof_ (obj_phys.c) when not on a tile; C# (ObjectCollider.Stop)
    public int Stop(WorldObject moving, Vec3 baseBefore) => collider.Stop(moving, baseBefore, false);

    /// <inheritdoc/>
    // orig: push_addpushlist_ (pushy.c)
    public void AddToPushList(WorldObject o)
    {
        if (!pushList.Contains(o))
        {
            pushList.Add(o);
        }
    }

    /// <inheritdoc/>
    // orig: RemOList_ (olist.c); C# (ObjectGrid.Remove)
    public void Unfile(WorldObject o, Vec3 at) => world.Grid.Remove(o, at);

    /// <inheritdoc/>
    // orig: GraphObj_CalcCollBase_ (graphobj.c); C# (WorldObject.SetCollisionBase)
    public void SetBase(WorldObject o, Vec3 at) => o.SetCollisionBase(at);

    /// <inheritdoc/>
    // orig: AddOList_ (olist.c); C# (ObjectGrid.Add)
    public void File(WorldObject o, Vec3 at) => world.Grid.Add(o, at);

    /// <inheritdoc/>
    // orig: Terrain_MoveObject_ (terrain.c); C# (TerrainRegistry.Move)
    public void MoveOnTerrain(WorldObject o, Vec3 at) => registry.Move(o, at);

    /// <summary>The riders of a mount are seated on it (set by the walk once its mount table is built); null: nothing rides.</summary>
    public Action<int, int>? SeatRiders { get; set; }

    /// <inheritdoc/>
    // orig: SetMonsterMount_ (monster.c); C# (MountSeating.Seat), with the creature's mount word (+0x276) as Ent_RestoreObjPositions_ passes it
    public void Mount(int slot) => SeatRiders?.Invoke(slot, world.CreatureObjects[slot].Creature!.Mount);
}
