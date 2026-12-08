using WW.Core.Particles;
using WW.Core.Physics;

namespace WW.Core.Composition;

/// <summary>
/// The props' fires in the walk: a level's Mystic Fire and Black Fire props start their emitter with the level, as the prop's load does; the Black Fire's
/// burns always, the Mystic Fire's while its object was saved visible, and an event's twiddle turns it on or off. While on, each draws the game's random
/// numbers every frame.
/// </summary>
// orig: LoadPropObject_ (scenload.c), SegRead_ObjectData_ (segwrite.c); the prop effects they start and turn off
// orig: PropEFX_CreateEmitter_, PropEFX_ActivateEmitter_ (propefx.c), ProcMsgOBJTWID_ (network.c)
public sealed class WalkPropEmitters(PropEmitters props)
{
    // orig: LoadPropObject_ (scenload.c); the records with a fire (0x1D Mystic Fire, 0x4E The Black Fire), the type 0x14 both take, pictures 0 and 1
    // orig: LoadPropObject_ (scenload.c); the Black Fire's rise (1024.0)
    private const int MysticFire = 0x1D, BlackFire = 0x4E, FireType = 0x14, MysticPicture = 0, BlackPicture = 1;
    private const float BlackFireRise = 1024f;

    // orig: ProcMsgOBJTWID_ (network.c); the twiddle that switches a Mystic Fire
    private const int SwitchTwiddle = 1;

    private readonly Dictionary<int, int> _effects = [];
    private readonly HashSet<int> _switched = [];

    /// <summary>The level's fires start, in the order of their objects' slots (the order the save lists them).</summary>
    // orig: SegRead_ObjectData_ (segwrite.c); as the original behaves: LoadPropObject_ makes the effect on, then a Mystic Fire whose saved visible byte (+0x7D)
    // is 0 is turned off
    public void Start(IReadOnlyDictionary<int, WorldObject> objects, IReadOnlyDictionary<int, StartingProp> records)
    {
        props.DestroyAll();
        _effects.Clear();
        _switched.Clear();
        foreach (var (slot, body) in objects.OrderBy(o => o.Key))
        {
            if (!records.TryGetValue(slot, out var record) || record.Record is not (MysticFire or BlackFire))
            {
                continue;
            }
            var up = new Vec3(0f, 1f, 0f);
            var effect = record.Record == BlackFire
                ? props.Create(FireType, body.Position with { Y = (float)(body.Position.Y + BlackFireRise) }, up, BlackPicture, -1, -1, true)
                : props.Create(FireType, body.Position, up, MysticPicture, -1, -1, true);
            if (effect == -1)
            {
                continue;
            }
            _effects[slot] = effect;
            if (record.Record != MysticFire)
            {
                continue;
            }
            _switched.Add(slot);
            if (body.Visible == 0)
            {
                props.Activate(effect, false);
            }
        }
    }

    /// <summary>An event twiddles a prop: a Mystic Fire's first twiddle word 1 turns its fire on or off by the second.</summary>
    // orig: ProcMsgOBJTWID_ (network.c); its branch for record 29, from its code
    public void Twiddle(int slot, int what, int on)
    {
        if (what == SwitchTwiddle && _switched.Contains(slot) && _effects.TryGetValue(slot, out var effect))
        {
            props.Activate(effect, on != 0);
        }
    }
}
