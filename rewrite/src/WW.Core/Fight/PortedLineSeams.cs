using WW.Core.Physics;
namespace WW.Core.Fight;

/// <summary>The line helpers' seams with summoning answered by the C#: the creatures come at the place the summoning finds. The rest go on to the seams it wraps.</summary>
// new: the composition of the line helpers with summoning; each call stands where the original makes it
public sealed class PortedLineSeams(ISpellLineSeams inner, Summoning summoning) : ISpellLineSeams
{
    /// <inheritdoc/>
    public void RegardTold(int npc, int member) => inner.RegardTold(npc, member);

    /// <inheritdoc/>
    public void StartEffect(int caster, int target, int effect) => inner.StartEffect(caster, target, effect);

    /// <inheritdoc/>
    public void ShadowRestored(int mon) => inner.ShadowRestored(mon);

    /// <inheritdoc/>
    public ICombatLog Log => inner.Log;

    /// <inheritdoc/>
    public Vec3? BanishPlace(int mon) => inner.BanishPlace(mon);

    /// <inheritdoc/>
    public void TeleportGroup(int mon, Vec3 to) => inner.TeleportGroup(mon, to);

    /// <inheritdoc/>
    public ILevelAreas Areas => inner.Areas;

    /// <inheritdoc/>
    public bool SpaceFree(Vec3 at, float radius, int area) => inner.SpaceFree(at, radius, area);

    /// <inheritdoc/>
    public void ReverseShape(int member, int shape) => inner.ReverseShape(member, shape);

    /// <inheritdoc/>
    public MemberVitals ApplyShape(int member, int shape) => inner.ApplyShape(member, shape);

    /// <inheritdoc/>
    public void ShapeTold(int member) => inner.ShapeTold(member);

    /// <inheritdoc/>
    public int MemberModel(int member) => inner.MemberModel(member);

    /// <inheritdoc/>
    public void ShapeModel(int member, int model) => inner.ShapeModel(member, model);

    /// <inheritdoc/>
    // orig: SummonMonsters_ (genenc.c); C# (Summoning.Summon) with what SummonSpell_ passes: a zero place and heading (the caster's are used)
    public int SummonCreatures(int caster, int kind, int count, int how)
    {
        var at = default(Vec3);
        return summoning.Summon(caster, kind, count, ref at, 0, how);
    }
}
