using WW.Core.Physics;
using WW.HostApi;

namespace WW.Runner.Walk;

// new: the shadows' part of the scene: the shadow under each creature drawn, as the original's drawing lays it (CreatureShadows)
public sealed unsafe partial class WalkScene
{
    // new: our own bounds on one frame's shadows (more are not drawn): a shadow is at most 6 by 6 tile pieces of two parts
    private const int MostShadowsDrawn = 4096, MostShadowCornersDrawn = 16384;

    private readonly SceneShadow[] _shadows = GC.AllocateArray<SceneShadow>(MostShadowsDrawn, pinned: true);
    private readonly SceneShadowVertex[] _shadowCorners = GC.AllocateArray<SceneShadowVertex>(MostShadowCornersDrawn, pinned: true);
    private readonly List<SceneShadowVertex> _corners = [];
    private readonly List<int> _polygons = [];
    private CreatureShadows? _shadowLaying;

    // the arrays are pinned for this object's life, so their addresses stay valid after the fixed block
    private SceneShadow* ShadowsAt
    {
        get
        {
            fixed (SceneShadow* at = _shadows)
            {
                return at;
            }
        }
    }

    private SceneShadowVertex* ShadowCornersAt
    {
        get
        {
            fixed (SceneShadowVertex* at = _shadowCorners)
            {
                return at;
            }
        }
    }

    // the shadows of the frame's creatures (members, the level's and the made ones) whose body has a shadow, in the objects' order; the count of each array
    // orig: Model_Draw_ (model.c); its step after the attachments: Shadow_Draw_ for every object it draws, the object's shadow byte +0x7E deciding
    private (int Shadows, int Corners) Shadows(int objectCount)
    {
        _shadowLaying ??= new CreatureShadows(_world.AreaAt, _world.DrawnLine, _world.Terrain);
        int shadows = 0, corners = 0;
        for (var i = 0; i < objectCount; i++)
        {
            ref readonly var o = ref _objects[i];
            if (o.Kind != SceneObjectKind.Creature || !o.Parent.IsNone || BodyOf(o.Id) is not { } body)
            {
                continue;
            }
            _corners.Clear();
            _polygons.Clear();
            _shadowLaying.Add(body.ShadowTexture, body.Creature?.Position ?? body.Position, _corners, _polygons);
            var from = 0;
            foreach (var size in _polygons)
            {
                if (shadows >= _shadows.Length || corners + size > _shadowCorners.Length)
                {
                    return (shadows, corners);
                }
                _shadows[shadows++] = new SceneShadow(o.Id, corners, size);
                for (var k = 0; k < size; k++)
                {
                    _shadowCorners[corners++] = _corners[from + k];
                }
                from += size;
            }
        }
        return (shadows, corners);
    }

    // the body a creature's scene id names: a member's, the level's creature's, or a made one's
    private WorldObject? BodyOf(SceneObjectId id)
    {
        int slot;
        if (id.Value < _partyCount)
        {
            slot = id.Value;
        }
        else if (id.Value < _partyCount + _creatures.Count)
        {
            slot = _creatures[id.Value - _partyCount].Slot;
        }
        else if (id.Value >= _madeCreatureIdBase)
        {
            slot = id.Value - _madeCreatureIdBase;
        }
        else
        {
            return null;
        }
        return _world.World.CreatureObjects.GetValueOrDefault(slot);
    }
}
