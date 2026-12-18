using WW.Core.Creatures;
using WW.Core.Encounters;
using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>
/// The walk's answers to the party's placing at an entry (<see cref="PartyEntry.PlaceAroundEntry"/>): the ground, the interiors and the grid are
/// the walk's C#, the room test is <see cref="ObjectSpace"/>. Right after the level's load no object has been drawn, so every graphic object stands at height 0 (the
/// original's dump of frame 448 has them all at 0, 0, 0): that is the height the room test compares.
/// </summary>
// new: the composition of IPartyEntrySeams over the walk's level and objects
public sealed class WalkPartyEntrySeams(WalkLevel level, ObjectWorld world, CreatureTable creatures, IGround ground, Func<WorldObject, float>? drawnHeight = null) : IPartyEntrySeams
{
    private readonly WalkObjectSpaceSeams _space = new(level, drawnHeight ?? (_ => 0f));

    // When regrouping, reject a free spot on the other side of a wall or closed door.
    internal Func<Vec3, bool>? InSight { get; init; }

    /// <inheritdoc/>
    public IGround Ground => ground;

    /// <inheritdoc/>
    // orig: InBSPArea_ (collisio.c); C# (InteriorMap.AreaAt), named as the room test names an interior
    public int InteriorAt(Vec3 at) => _space.Interior(level.AreaAt(at));

    /// <inheritdoc/>
    // orig: ObjectSpaceOK_ (genenc.c); C# (ObjectSpace)
    public bool SpaceFree(Vec3 at, float margin, int interior) =>
        ObjectSpace.IsFree(at, margin, interior, world.Grid, creatures, _space) && (InSight is null || InSight(at));

    /// <inheritdoc/>
    public float ModelLift(int member) => world.CreatureObjects[member].ModelLift;

    /// <inheritdoc/>
    // orig: RemOList_ (olist.c); C# (ObjectGrid.Remove)
    public void Unfile(int member) => world.Grid.Remove(world.CreatureObjects[member], creatures[member].Position);

    /// <inheritdoc/>
    // orig: AddOList_ (olist.c), GraphObj_CalcCollBase_ (graphobj.c); C# (ObjectGrid.Add, WorldObject.SetCollisionBase)
    public void Refile(int member)
    {
        var body = world.CreatureObjects[member];
        world.Grid.Add(body, creatures[member].Position);
        body.SetCollisionBase(creatures[member].Position);
    }
}
