using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Physics;
using WW.Core.SpellAnimation;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>The effect told: its kind, its start, the facing its particle trail takes, its end, its caster, target and spell, its flags, and the attach point it started from (-1 none).</summary>
// orig: NetMsg_EFX_ (network.c); its arguments (eax kind, edx from, ebx the facing, ecx to; owner, target, spell, flags and attach on the stack)
public delegate void EffectTold(int kind, Vec3 from, Mat3 facing, Vec3 to, int owner, int target, int spell, short flags, int attach);

/// <summary>
/// A queued effect fires (the effect half of <c>ATQCheck_</c>): its two ends are found and it is told (<c>NetMsg_EFX_</c>, which makes it here: the walk passes
/// <see cref="EffectMaking.Tell"/>). It starts at the caster's attach point, or 128 ahead of its chest; it goes to a scene object's collision base, or the target's
/// chest, or, with neither, 8,192 ahead of the caster.
/// </summary>
// orig: ATQCheck_ (atqlist.c); as the original behaves: the ends and the NetMsg_EFX_ (network.c) call with its facing
// (VecBaseToDestDirMat_ of the two ends, C# MissileGeometry.Facing; with no target, the caster's matrix); tests: WW.FunctionTests Window9Adapters
public sealed class QueuedEffectStart(CreatureTable table, ObjectWorld world, EffectTold tell)
{
    // orig: ATQCheck_ (atqlist.c); the chest's share of the height, the double 0.75 it reads
    private const float AheadOfTheChest = 128f, FarAhead = 8192f;
    private const int NoAttach = -1, NumberMask = 0xFFFF;

    /// <summary>The effect starts from the entry's creature at the attach point given (-1: none, as the queue found it).</summary>
    // orig: ATQCheck_ (atqlist.c); as the original behaves. The attach point is tested again (GraphObj_ValidAttach_): one the body lacks counts as none
    // orig: Vec3_MulMat3_, Vec3_AddVec3_ (vector.c); C# (ModelAttachments.Turned, VectorMath.Sum)
    // C: the place in front is the creature's position plus (0, height * 0.75, 128) turned by its matrix (+0x28), the turn's sums as Turned's;
    // C: the target's chest is its height times 0.75 (in extended precision) plus its position's y, stored as a float
    public void Start(in EffectEvent effect, int attach)
    {
        var mon = effect.Creature;
        var c = table[mon];
        var body = world.CreatureObjects[mon];
        if (attach != NoAttach && body.Attachments?.Has(attach) != true)
        {
            attach = NoAttach;
        }
        var from = attach != NoAttach
            ? body.Attachments!.PointOf(body, attach)
            : VectorMath.Sum(c.Position, ModelAttachments.Turned(new Vec3(0f, (float)(c.Height * Creature.ChestShare), AheadOfTheChest), c.Orientation));
        Vec3? aimed = null;
        if (((byte)effect.Flags & AttackQueue.EffectAtSceneObject) != 0)
        {
            if (world.TerrainObjects.TryGetValue(effect.Target & NumberMask, out var scene))
            {
                aimed = scene.CollisionBase;
            }
        }
        else if (effect.Target != CreatureTable.NoTarget)
        {
            var t = table[effect.Target];
            aimed = t.Position with { Y = (float)(t.Height * Creature.ChestShare + t.Position.Y) };
        }
        if (aimed is { } to)
        {
            tell(effect.Effect, from, Missiles.MissileGeometry.Facing(from, to), to, mon, effect.Target, effect.Argument, effect.Flags, attach);
            return;
        }
        tell(effect.Effect, from, c.Orientation, Ahead(c), mon, effect.Target, effect.Argument, effect.Flags, attach);
    }

    // orig: ATQCheck_ (atqlist.c)
    // with no target (or a scene object gone), 8,192 ahead of the caster's position, turned by its matrix
    private static Vec3 Ahead(Creature c) => VectorMath.Sum(c.Position, ModelAttachments.Turned(new Vec3(0f, 0f, FarAhead), c.Orientation));
}
