using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.SpellAnimation;

/// <summary>
/// Aims a storm record again from where its caster and target now are: it starts at the caster's attach point (its hand or mouth), or 128 ahead of its chest,
/// and goes to the target's body, or 8,192 ahead of the caster. A caster or target out of play counts as none.
/// </summary>
// new: spelleff.c's two end-point functions, each method citing its function; as the original behaves; tests: WW.FunctionTests SpellsAdapters
public sealed class StormAiming(CreatureTable creatures, IEffectSeams seams)
{
    // orig: FireBreath_ReCalcEndPoints_ (spelleff.c); the chest's share of the height, the body's of the target
    // orig: FireCloud_ReCalcEndPoints_ (spelleff.c); the same two
    private const double ChestShare = 0.75, BodyShare = 0.4;
    private const float AheadOfTheChest = 128f, FarAhead = 8192f;

    // orig: FireBreath_ReCalcEndPoints_ (spelleff.c); the way's y beyond which the sideways direction is fixed
    private const double SteepWay = 0.96875;
    private const int None = -1;

    /// <summary>
    /// A breath's, bomb's or ball's two ends found again, and its sideways direction: the way's (z, 0, -x), or (1, 0, 0) for a way nearly straight up or down.
    /// With neither caster nor target in play nothing changes.
    /// </summary>
    // orig: FireBreath_ReCalcEndPoints_ (spelleff.c); as the original behaves
    // C: fabs, fcomp qword, jae: a NaN y takes the way's sideways direction
    public void Breath(StormRecord r)
    {
        var owner = InPlay(r.Owner);
        var target = InPlay(r.Target);
        if (owner == None && target == None)
        {
            return;
        }
        Ends(r, owner, target);
        var way = VectorMath.Normalized(VectorMath.Delta(r.Start, r.End));
        r.Across = X87.Below(X87.Abs(way.Y), SteepWay) ? new Vec3(way.Z, 0f, -way.X) : new Vec3(1f, 0f, 0f);
    }

    /// <summary>A cloud's two ends found again (its centre drifts toward the end).</summary>
    // orig: FireCloud_ReCalcEndPoints_ (spelleff.c); as the original behaves
    // C: unlike the breath's, it goes on with neither in play (see Ends)
    public void Cloud(StormRecord r)
    {
        Ends(r, InPlay(r.Owner), InPlay(r.Target));
    }

    // the start from the caster (its attach point when its model has it, else 128 ahead of its chest), the end at the target's body or far ahead of the caster
    // orig: FireBreath_ReCalcEndPoints_, FireCloud_ReCalcEndPoints_ (spelleff.c)
    // orig: Vec3_MulMat3_, Vec3_AddVec3_ (vector.c); C# (ModelAttachments.Turned, VectorMath.Sum)
    // C: the chest's height is the height times 0.75 stored as a float; the body's is height times 0.4 plus the y, in the register; a slot below -1 counts as none
    // DIVERGENCE(not-representable): with no target and no caster in play the original reads below gMonster; the end then stays
    private void Ends(StormRecord r, int owner, int target)
    {
        if (owner >= 0)
        {
            if (r.Attach != None && seams.HasAttach(owner, r.Attach))
            {
                seams.AttachPoint(owner, r.Attach, ref r.Start);
            }
            else
            {
                var c = creatures[owner];
                r.Start = VectorMath.Sum(c.Position, ModelAttachments.Turned(new Vec3(0f, (float)(c.Height * ChestShare), AheadOfTheChest), c.Orientation));
            }
        }
        if (target >= 0)
        {
            var t = creatures[target];
            r.End = t.Position with { Y = (float)(t.Height * BodyShare + t.Position.Y) };
            return;
        }
        if (owner < 0)
        {
            return;
        }
        var caster = creatures[owner];
        r.End = VectorMath.Sum(caster.Position, ModelAttachments.Turned(new Vec3(0f, 0f, FarAhead), caster.Orientation));
    }

    // a creature slot that is in play, or none
    // orig: FireBreath_ReCalcEndPoints_ (spelleff.c); its test of gMonster's word +8
    private int InPlay(int slot) => slot >= 0 && creatures[slot].InUse == 0 ? None : slot;
}
