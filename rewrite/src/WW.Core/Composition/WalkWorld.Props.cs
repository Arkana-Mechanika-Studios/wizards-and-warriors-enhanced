using WW.Core.Events;
using WW.Core.Physics;

namespace WW.Core.Composition;

// new: the world's props: what smashing one does, what a moving door does to the party, the lava an item floats on, a trap's flying spell, and the bodies the load placed.
public sealed partial class WalkWorld
{
    /// <summary>The turning objects (rafts, ships, the turning kind) as the world meets them through the object grid.</summary>
    public TurningObjects TurningObjects { get; }

    /// <summary>A smashed crate's effect, replacement and treasure.</summary>
    public WalkCrates Crates { get; private set; } = null!;

    /// <summary>The level's props and items as the load placed their bodies, in the order its list gives them (the trees first); set by the host that builds the world.</summary>
    public IReadOnlyList<WorldObject> PlacedProps { get; set; } = [];

    // orig: ExecSmash_ (combat.c), bsp_floatlava_ (bsp.c), MoveEntity_ (entity.c), TrapSpell_ (traps.c)
    // the dead creature's loot is the items' too (AddMonTreasure_); C# as wired here
    private void WireProps(StartingGame start, WalkDeedSeams deedSeams)
    {
        FightSeams.Loot = Items.DropLoot;
        WireTheSounds(start);
        deedSeams.Crates = Crates = new WalkCrates(start, ItemObjects, Load.PlaceObject, () => Events?.Instructions._effects, () => Items.Boxes);
        ItemObjects.WaterSurface = point => _creatureSeams.BspWaterY(point);
        if (Events is { } doorEvents && start.Events?.Hulls is { } hulls)
        {
            // a moving door pushes the party and the creatures in its way (EntityPushing, over the walk's clip, object test, push list and grid)
            var push = new WalkDoorPush(_clip, Collider, World, _registry, _mover.PushList) { SeatRiders = SeatRiders };
            doorEvents.Pusher = new EntityPushing(World, push, entities => _level.Area(doorEvents.Doors.First(d => ReferenceEquals(d.Value, entities)).Key).Mover, hulls);
        }
        // TrapSpell_'s facing: VecBaseToDestDirMat_ of its two ends (C#: MissileGeometry.Facing)
        Items.TrapEffect = (kind, from, to, owner, target, spell) => Effects.Making.Tell(kind, from, Missiles.MissileGeometry.Facing(from, to), to, owner, target, spell, 0);
    }

    // orig: ExecMissileBomb_, FinalCetDeath_ (combat.c); EFX_Camera's first view
    // a bomb's explosion and fire cloud and the beast's final blast start in the effects; a trail's start draws by the main camera until a frame runs
    private void WireEffects(WalkSpellEffectSeams spellSeams, WalkMissileSeams missileSeams, WalkDeedSeams deedSeams)
    {
        spellSeams.Effects = Effects;
        Effects.ViewCamera = Camera;
        missileSeams.Effects = Effects;
        missileSeams.Sounds = Sounds;
        deedSeams.FinalBlast = mon => Effects.Accumulation.FinalBlast(mon, _start.Spoke);
    }

    // BreathUnderwater_'s bubbles: NetMsg_EFX_(0x2B) from and to one place, owner, target and spell -1, flag 0; ProcMsgEFX_'s C# (EffectMaking.Tell).
    // UNCERTAIN: the place is the creature's x and z at the top of its body (the original's y is the place's plus a lift of its own locals, not read)
    // orig: BreathUnderwater_ (monster.c)
    private const int BubblesKind = 0x2B;

    // C: the facing BreathUnderwater_ tells is a local it never writes; the bubbles do not read it
    private static readonly Mat3 NoFacing = default;

    private void Bubbles(int mon)
    {
        var c = _roster[mon];
        var at = c.Position with { Y = c.Position.Y + c.Height };
        Effects.Making.Tell(BubblesKind, at, NoFacing, at, -1, -1, -1, 0);
    }
}
