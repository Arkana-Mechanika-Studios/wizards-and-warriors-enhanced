using WW.Core.Events;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>The walk's outside calls of <see cref="BspTranslation"/>: the level's interiors and the object grid are real, the creature's object follows it as every frame does; mounts and network: nothing.</summary>
// new: the composition of TranslateToBSP_'s seams (events.c) in the walk
public sealed class WalkTranslationSeams(WalkLevel level, ObjectWorld world, FrameSteps frame, Action resetSky) : IBspTranslationSeams
{
    /// <inheritdoc/>
    public ILevelAreas Areas => level;

    /// <inheritdoc/>
    public Vec3 Origin(int bsp) => level.Area(bsp).Offset;

    /// <inheritdoc/>
    public bool FindValidSpace(int bsp, Vec3 point, int radius, out Vec3 offset) => BspTranslation.FindValidSpace(point, radius, out offset, level.Area(bsp).IsOpenAt);

    /// <inheritdoc/>
    public void LeaveGrid(int creature) => world.Grid.Remove(world.CreatureObjects[creature], world.CreatureObjects[creature].Creature!.Position);

    /// <inheritdoc/>
    public void EnterGrid(int creature) => world.Grid.Add(world.CreatureObjects[creature], world.CreatureObjects[creature].Creature!.Position);

    /// <inheritdoc/>
    public void PlaceCollisionBase(int creature) => world.CreatureObjects[creature].SetCollisionBase(world.CreatureObjects[creature].Creature!.Position);

    /// <inheritdoc/>
    public void SyncCreatureObject(int creature) => frame.SyncCreatureObject(creature);

    /// <summary>The riders of a mount are seated on it (set by the walk once its mount table is built); null: nothing rides.</summary>
    public Action<int, int>? SeatRiders { get; set; }

    /// <inheritdoc/>
    // orig: SetMonsterMount_ (monster.c); C# (MountSeating.Seat), with the creature's mount word (+0x276) as the events' moves pass it
    public void Mount(int creature) => SeatRiders?.Invoke(creature, world.CreatureObjects[creature].Creature!.Mount);

    /// <inheritdoc/>
    public void ResetSky() => resetSky();

    /// <inheritdoc/>
    /// <remarks>STAND-IN(NetMsg_MONXLATE_): no network.</remarks>
    public void TellTranslate(int creature)
    {
    }
}
