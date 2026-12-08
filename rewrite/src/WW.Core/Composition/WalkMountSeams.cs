using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>The walk's answers to seating a mount's riders (<see cref="MountSeating"/>): the seats from the mounts' table, the saddle and the attach points from
/// the bodies' models.</summary>
// new: gPCMount (pcmounts.c) as MountTable
public sealed class WalkMountSeams(ObjectWorld world, MountTable mounts, Action<int> syncBody) : IMountSeams
{
    private const int SaddleAttach = 24;

    /// <inheritdoc/>
    public void Unlist(WorldObject body, Vec3 at) => world.Grid.Remove(body, at);

    /// <inheritdoc/>
    public void List(WorldObject body, Vec3 at) => world.Grid.Add(body, at);

    /// <inheritdoc/>
    /// <remarks>The mount's body is put by its creature (the walk's SyncCreatureObject).</remarks>
    // orig: SetMonsterGraphObject_ (monster.c); C# (FrameSteps.SyncCreatureObject)
    public void Prepare(int monster) => syncBody(monster);

    /// <inheritdoc/>
    public int Seats(int slot) => mounts.Records[slot].Seats;

    /// <inheritdoc/>
    public int Rider(int slot, int seat) => mounts.Records[slot].Riders[seat];

    /// <inheritdoc/>
    public bool RidersFollowTurns(int slot) => mounts.Records[slot].FollowTurns != 0;

    /// <inheritdoc/>
    /// <remarks>The model's saddle: its attach point 24 (the word at +0x120 of the model's attach table, +0x694) has frames.</remarks>
    // orig: SetMonsterMount_ (monster.c), MountRiderAdjust_ (combat.c); C# (ModelAttachments.Has)
    public bool HasSaddle(int monster) => Body(monster)?.Attachments is { } points && points.Has(SaddleAttach);

    /// <inheritdoc/>
    // orig: GraphObj_CalcAttachBase_ (graphobj.c); C# (ModelAttachments.PointOf); a body without its model's points answers its own place
    public Vec3 AttachBase(int monster, int attach) => Body(monster) is { Attachments: { } points } body ? points.PointOf(body, attach) : Body(monster)?.Position ?? default;

    private WorldObject? Body(int monster) => world.CreatureObjects.TryGetValue(monster, out var body) ? body : null;

    /// <inheritdoc/>
    public void Turn(int monster, int heading)
    {
    }
}
