using WW.Core;
using WW.Core.Items;
using WW.Core.Physics;
using WW.Core.World;
using WW.HostApi;

namespace WW.Runner.Walk;

// new: a session's frame can still be on the way when the same slot gets another item.
public sealed partial class WalkScene
{
    // Reserve the range just below the host's BSP picks (0x40000000). Keep ordinary picks until the slot is reused.
    private const int ReplacementBase = 0x20000000;
    private const int Revisions = ReplacementBase / LevelObjects.Capacity;

    internal bool LegacyItemPicks { get; set; }

    /// <summary>The pick shown to every player for the item currently in this slot.</summary>
    public int MadeItemPick(int slot)
    {
        var revision = _world.ItemRevision(slot);
        return revision == 0 || LegacyItemPicks ? _madeIdBase + slot :
            ReplacementBase + (revision % Revisions) * LevelObjects.Capacity + slot;
    }

    private int NearbyProps(int count, Vec3 eye)
    {
        var mover = _world.World.CreatureObjects.GetValueOrDefault(_world.Steered);
        for (var i = 0; i < _props.Count; i++)
        {
            var body = _props[i].Body;
            if (Near(body.Position, eye) && _world.ItemObjects.Exists(body.Slot))
            {
                _objects[count++] = PlacedProp(i, mover);
            }
        }
        return count;
    }

    // A long walk can pass a prop before it enters the near list. Keep
    // its identity and clearance the same on both sides of that boundary.
    private SceneObject PlacedProp(int i, WorldObject? mover)
    {
        var (modelId, body, orientation) = _props[i];
        var id = new SceneObjectId(_partyCount + _creatures.Count + i);
        var kind = new ObjectRef(body.ObjectTag).IsItem ? SceneObjectKind.Item : SceneObjectKind.Prop;
        return new SceneObject(id, kind, modelId, Vec3(body.Position), Matrix(orientation), body.Frame,
            0, body.Visible != 0, PropLight(i, body), 0, SceneObjectId.None, -1, Phases(body), Hidden(body), FullyLit: FullyLit(body))
        {
            IsTree = i < _trees,
            PropHeight = 2 * body.ModelLift,
            PropClearance = kind == SceneObjectKind.Prop && mover is not null && body.ModelRadius >= 1 && !body.HasTurningObject
                ? ObjectCollider.Separation(mover, body) : 0,
        };
    }

    private uint MadeItemTag(int pick, int slot)
    {
        if (!_world.InSession || LegacyItemPicks)
        {
            return ObjectRef.Item(slot).Value;
        }
        return _world.ItemObjects.Exists(slot) && MadeItemPick(slot) == pick ? ObjectRef.Item(slot).Value : 0;
    }

    private uint OriginalTag(WorldObject body) =>
        !LegacyItemPicks && _world.InSession && _world.ItemObjects.Body(body.Slot) != body ? 0 : body.ObjectTag;
}
