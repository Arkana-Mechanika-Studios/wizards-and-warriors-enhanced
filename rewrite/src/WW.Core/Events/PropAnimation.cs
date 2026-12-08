using WW.Core.Collision;
using WW.Core.PartyMovement;
using WW.Core.Physics;

namespace WW.Core.Events;

/// <summary>The work of the props' animation that lies outside the rules: the textures of an object cycle.</summary>
// orig: GraphObj_UpdateAnimTextures_ (graphobj.c)
public interface IPropAnimationSeams
{
    /// <summary>The animated textures of an object step.</summary>
    // orig: GraphObj_UpdateAnimTextures_ (graphobj.c)
    void UpdateTextures(WorldObject? textured);
}

/// <summary>
/// The props' animations and walks: a table of entries (<see cref="EventDeedState.PropMoves"/>) each of which plays a model sequence (flag 1), cycles an
/// object's textures (flag 2) or walks an object to a place (flag 4); every 62 ms each entry is stepped.
/// </summary>
// orig: DoPropAnimation_, PropAnimate_, PropMove_, SetPropAnim_, RemovePropAnimAnt_ (events.c)
public sealed class PropAnimation(EventWorld w, EventDeedState state, IEventDeedSeams deed, IPropAnimationSeams seams)
{
    private const int StepMs = 62;
    private const short Sequence = 1, Textures = 2, Walk = 4;

    /// <summary>The time passes: once 62 ms are used every entry is stepped.</summary>
    // orig: DoPropAnimation_ (events.c); as the original behaves: the timer must be above the frame's time to wait, and each step reads the count again
    public void Frame()
    {
        if (state.PropAnimTimer > w.FrameMs)
        {
            state.PropAnimTimer -= w.FrameMs;
            return;
        }
        state.PropAnimTimer = StepMs;
        for (var i = 0; i < state.PropMoveCount; i++)
        {
            var e = state.PropMoves[i]!;
            if ((e.Kind & Sequence) != 0)
            {
                Animate(e);
            }
            if ((e.Kind & Textures) != 0)
            {
                seams.UpdateTextures(e.Textured);
            }
            if ((e.Kind & Walk) != 0 && w.Objects.TerrainObjects.GetValueOrDefault(e.ObjectSlot) is { } o)
            {
                Move(e.ObjectSlot, o, e.Speed, e.Goal);
            }
        }
    }

    /// <summary>
    /// An entry plays its sequence one frame (up, or down when the sequence's last frame is below its first); at the end it goes on with the entry's next
    /// sequence, or starts the same one again.
    /// </summary>
    // orig: PropAnimate_ (events.c); as the original behaves: the first and last frames are unsigned words, the frame a signed int
    public void Animate(PropMove e)
    {
        if (w.Objects.TerrainObjects.GetValueOrDefault(e.ObjectSlot) is not { } o)
        {
            return;
        }
        var s = o.Sequences[e.Progress];
        if (s.First > s.Last)
        {
            o.Frame--;
            if (s.Last <= o.Frame)
            {
                return;
            }
        }
        else
        {
            o.Frame++;
            if (s.Last >= o.Frame)
            {
                return;
            }
        }
        if (e.Speed != 0)
        {
            e.Progress = e.Speed;
        }
        o.Frame = o.Sequences[e.Progress].First;
    }

    /// <summary>An object moves towards a place by <paramref name="delay"/> times the frame's time over the update rate, and stops the entries that move it once within 1 of it.</summary>
    // orig: PropMove_ (events.c); as the original behaves: the step is rounded to a float, and never longer than the distance
    public void Move(int slot, WorldObject o, int delay, Vec3 to)
    {
        var step = (float)((double)delay * w.FrameMs / w.UpdateRate);
        var length = PartyOrders.Distance(o.Position, to);
        if (step > length)
        {
            step = length;
        }
        deed.ObjectLeavesGrid(slot);
        o.Position = VectorMath.Sum(o.Position, VectorMath.Scale(VectorMath.Normalized(VectorMath.Delta(o.Position, to)), step));
        deed.PlaceCollisionBase(slot);
        deed.RegisterOnTerrain(slot);
        deed.ObjectEntersGrid(slot);
        if (w.MultiPlayer && w.Controller)
        {
            deed.TellMoved([slot]);
        }
        if (PartyOrders.Distance(o.Position, to) < 1f)                          // the original compares the bits with 1.0f's: the same for a length
        {
            Remove(o);
        }
    }

    /// <summary>An object is to run a sequence of its model, then another (0 none): a new entry.</summary>
    // orig: SetPropAnim_ (events.c); as the original behaves: the entry's other fields stay as they were; the count never reaches 1,024
    public void SetSequence(int slot, int sequence, int next)
    {
        var e = state.PropMoves[state.PropMoveCount] ??= new PropMove();
        e.ObjectSlot = slot;
        e.Progress = unchecked((short)sequence);
        e.Speed = unchecked((short)next);
        e.Kind = Sequence;
        w.Objects.TerrainObjects[slot].Frame = w.Objects.TerrainObjects[slot].Sequences[e.Progress].First;
        if (state.PropMoveCount + 1 < EventDeedState.PropMoveCapacity)
        {
            state.PropMoveCount++;
        }
    }

    /// <summary>Every entry that animates, textures or moves <paramref name="o"/> goes, the entries after it closing the gap.</summary>
    // orig: RemovePropAnimAnt_ (events.c); as the original behaves: a sequence or a walk is found by the entry's object slot, a textures entry by its object
    public void Remove(WorldObject? o)
    {
        for (var i = 0; i < state.PropMoveCount;)
        {
            var e = state.PropMoves[i]!;
            var entryObject = w.Objects.TerrainObjects.GetValueOrDefault(e.ObjectSlot);
            if (((e.Kind & (Sequence | Walk)) != 0 && ReferenceEquals(o, entryObject)) || ((e.Kind & Textures) != 0 && ReferenceEquals(o, e.Textured)))
            {
                state.PropMoveCount--;
                for (var j = i; j < state.PropMoveCount; j++)
                {
                    state.PropMoves[j]!.CopyFrom(state.PropMoves[j + 1]!);
                }
            }
            else
            {
                i++;
            }
        }
    }
}
