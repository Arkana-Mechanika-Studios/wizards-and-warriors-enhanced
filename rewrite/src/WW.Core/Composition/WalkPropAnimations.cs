using WW.Core.Events;
using WW.Core.Physics;

namespace WW.Core.Composition;

/// <summary>
/// The props' animations the level's load starts: a prop whose record has bit 0x80 plays its model's first sequence over and over, one whose record has bit 0x40 cycles its
/// animated textures. Each is an entry of the props' animation table, which the events' 62 ms step (<see cref="PropAnimation"/>) runs.
/// </summary>
// orig: LoadPropObject_ (scenload.c); as the original behaves: after the object is filed, SetPropAnim_ (object, 0, 0) for bit 0x80 of the record's +0x20
// then SetPropAnt_ (object) for bit 0x40
// orig: SetPropAnim_, SetPropAnt_ (events.c); the entry is appended; the table's last place is kept free
// orig: SetPropAnim_ (events.c): the object is put on the sequence's first frame
// orig: SegRead_ObjectData_ (segwrite.c): the saved frame is written after the load
public static class WalkPropAnimations
{
    private const byte AnimatedModelBit = 0x80, AnimatedTextureBit = 0x40;

    /// <summary>The level's props' entries, in the order of their objects' slots (the order the save lists them).</summary>
    /// <param name="objects">The level's terrain objects by slot.</param>
    /// <param name="records">The props' record facts by slot.</param>
    /// <param name="state">The table the entries go in.</param>
    /// <param name="fresh">The level was never visited: its objects have no saved frame, so a sequence's entry puts its object on the sequence's first frame.</param>
    public static void Start(IReadOnlyDictionary<int, WorldObject> objects, IReadOnlyDictionary<int, StartingProp> records, EventDeedState state, bool fresh)
    {
        foreach (var (slot, body) in objects.OrderBy(o => o.Key))
        {
            if (!records.TryGetValue(slot, out var record))
            {
                continue;
            }
            if ((record.Kind & AnimatedModelBit) != 0 && body.Sequences.Count > 0)
            {
                // a saved level's frame is read after the load (SegRead_ObjectData_ sets the object's +0x20)
                if (fresh)
                {
                    body.Frame = body.Sequences[0].First;
                }
                Add(state, new PropMove { ObjectSlot = slot, Progress = 0, Speed = 0, Kind = EventDeedState.SequenceKind });
            }
            if ((record.Kind & AnimatedTextureBit) != 0 && body.TextureFrames.Count > 0)
            {
                Add(state, new PropMove { ObjectSlot = slot, Kind = EventDeedState.TexturesKind, Textured = body });
            }
        }
    }

    private static void Add(EventDeedState state, PropMove entry)
    {
        state.PropMoves[state.PropMoveCount] = entry;
        if (state.PropMoveCount + 1 < EventDeedState.PropMoveCapacity)
        {
            state.PropMoveCount++;
        }
    }
}
