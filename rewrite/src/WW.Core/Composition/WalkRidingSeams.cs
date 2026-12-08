using WW.Core.Characters;
using WW.Core.PartyMovement;

namespace WW.Core.Composition;

/// <summary>The walk's answers to riding: a rider's fitting to its mount (<see cref="MountRider"/>) and its party's flight (<see cref="PartyFlight"/>).</summary>
// new: the composition of MountRiderAdjust_ (combat.c) and PCFlyMode_ (d6spoke.c) over the walk
public sealed class WalkRidingSeams(WalkWorld w, IMountSeams mounts) : IMountRiderSeams, IFlightSeams
{
    // ---- IMountRiderSeams ----

    /// <inheritdoc/>
    public void Land(int rider) => PartyFlight.Toggle(w.Creatures, this, rider, 1);

    /// <inheritdoc/>
    public bool HasAnimation(int creature, int sequence) => w.Animations.HasAnimation(creature, sequence);

    /// <inheritdoc/>
    public int FirstFrame(int creature, int sequence) =>
        w.World.CreatureObjects.TryGetValue(creature, out var body) && body.Animations is { } sets ? sets.Sequences[sequence].First : 0;

    /// <inheritdoc/>
    /// <remarks>The frame's height as the body's model keeps it; a body without the frames' heights gives frame 0's (its lift is half of it).</remarks>
    // orig: CalcModelHeight_ (model.c); C# (ModelFrameMotion.Height)
    public float ModelHeight(int creature, int frame) =>
        w.World.CreatureObjects.TryGetValue(creature, out var body) ? body.FrameMotion?.Height(frame) ?? body.ModelLift * 2f : 0f;

    /// <inheritdoc/>
    public bool HasSaddle(int mount) => mounts.HasSaddle(mount);

    /// <inheritdoc/>
    public Vec3 AttachBase(int creature, int attach) => mounts.AttachBase(creature, attach);

    // ---- IFlightSeams ----

    /// <inheritdoc/>
    public IReadOnlyList<int> Party => w.World.Party;

    /// <inheritdoc/>
    public int PlayerOf(int member) => w.Creatures[member].Player;

    /// <inheritdoc/>
    public bool HasTrait(int member, Trait trait) => w.Inventory.Members[member]?.HasTrait(trait) ?? false;

    /// <inheritdoc/>
    public string Name(int member) => w.Messages?.Text.MyName(member) ?? "";

    /// <inheritdoc/>
    public string Text(int line) => w.Messages?.Text.SpokeLine(line) ?? "";

    /// <inheritdoc/>
    public int ReadyAnimation(int member) => w.Animations.ReadyAnimation(member, 0);

    /// <inheritdoc/>
    public void PlayAnimation(int member, int sequence) => w.Animations.PlayAnimation(member, sequence, -1, -1, -1);

    /// <inheritdoc/>
    public void Say(string line) => w.Messages?.Line(line);
}
