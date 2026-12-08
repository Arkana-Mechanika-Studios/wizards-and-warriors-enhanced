using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>
/// A hit's visual (the blood of a blow, a struck creature's spark): the effect is told at the victim, at the attach point given when its body has it, else 128
/// from the victim towards the attacker raised by three quarters of the victim's height, or with no attacker 128 ahead of the victim's chest. It is told with no
/// owner, the victim as its target, no spell and no flags (<c>NetMsg_EFX_</c>, which makes it here: the walk passes <see cref="SpellAnimation.EffectMaking.Tell"/>).
/// </summary>
// orig: CombatEffect_ (combat.c); as the original behaves: eax the attacker, edx the victim, ebx the effect, ecx the attach point
// C: the ends are one place (edx and ecx both point at it); the facing NetMsg_EFX_ gets is the victim's matrix (+0x28)
public sealed class CombatEffectStart(CreatureTable table, ObjectWorld world, EffectTold tell)
{
    // orig: CombatEffect_ (combat.c); the double 0.75 and the float 128.0 (0x43000000) it pushes
    private const double HeightShare = 0.75;
    private const float Reach = 128f;
    private const int NoOne = -1, NoAttach = -1, NoSpell = -1;

    /// <summary>The effect <paramref name="effect"/> starts at <paramref name="victim"/> (none for -1).</summary>
    // orig: CombatEffect_ (combat.c); as the original behaves
    // orig: GraphObj_ValidAttach_, GraphObj_CalcAttachBase_ (graphobj.c); C# (ModelAttachments.Has, PointOf), tested only for a victim in use
    // orig: VectorNormalize_, VectorScale_ (mathlib.c), Vec3_MulMat3_, Vec3_AddVec3_ (vector.c)
    // C# (VectorMath, ModelAttachments.Turned)
    // C: towards the attacker, each difference is rounded to a float before the normalising; the height's share is added to y in extended precision and stored
    public void Start(int attacker, int victim, int effect, int attach)
    {
        if (victim == NoOne)
        {
            return;
        }
        var v = table[victim];
        var body = world.CreatureObjects[victim];
        if (attach != NoAttach && (v.InUse == 0 || body.Attachments?.Has(attach) != true))
        {
            attach = NoAttach;
        }
        Vec3 at;
        if (attach != NoAttach)
        {
            at = body.Attachments!.PointOf(body, attach);
        }
        else
        {
            Vec3 offset;
            if (attacker >= 0)
            {
                var towards = VectorMath.Scale(VectorMath.Normalized(VectorMath.Delta(v.Position, table[attacker].Position)), Reach);
                offset = towards with { Y = (float)(v.Height * HeightShare + towards.Y) };
            }
            else
            {
                offset = ModelAttachments.Turned(new Vec3(0f, (float)(v.Height * HeightShare), Reach), v.Orientation);
            }
            at = VectorMath.Sum(v.Position, offset);
        }
        tell(effect, at, v.Orientation, at, NoOne, victim, NoSpell, 0, attach);
    }
}
