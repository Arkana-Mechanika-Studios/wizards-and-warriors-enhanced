using WW.Core.Events;
using WW.Core.Physics;

namespace WW.Core.Composition;

/// <summary>
/// The walk's answers to the obelisk level's and the props' animation's outside work: how many BSPs are loaded, and the light beams' effects (records of
/// kind 45 in the spells' effects, which find and hit their target as a light beam does). The props' textures do not cycle.
/// </summary>
// new: the composition; the rules are WW.Core.Events (Obelisks, PropAnimation)
public sealed class WalkObeliskSeams(Func<int> loadedBsps, Func<int, bool> bspLoaded, Func<int, Vec3> bspOrigin, Func<WalkEffects> effects) : IObeliskSeams, IPropAnimationSeams
{
    private const int NoTargetYet = -2, ShrineBsp = 1, BeamKind = 0x2D;

    /// <inheritdoc/>
    public bool BspLoaded(int bsp) => bspLoaded(bsp);

    /// <inheritdoc/>
    public Vec3 ShrineOrigin() => bspOrigin(ShrineBsp);

    /// <inheritdoc/>
    // orig: _bspListN (bspfile.c); the highest slot in use plus one
    public int BspCount => loadedBsps();

    /// <inheritdoc/>
    // orig: EFX_Init_ (particle.c); C# (EffectMaking.Make), as HandleObelisks_ calls it: kind 0x2D, no owner, target or spell, flags 0
    public int StartBeam(Vec3 from, Vec3 to) => effects().Making.Make(BeamKind, from, to, -1, -1, -1, 0);

    /// <inheritdoc/>
    // orig: EFX_End_ (efx.c); C# (EffectFrame.End)
    public void EndBeam(int effect) => effects().Frame.End(effect);

    /// <inheritdoc/>
    /// <remarks>An empty slot reads as no target yet (the original would read through a null record: the beam's slot is never freed while the level holds it).</remarks>
    // orig: _gEffect (efx.c); the record's +0x74
    public int BeamTarget(int effect) => effects().Table[effect]?.Target ?? NoTargetYet;

    /// <inheritdoc/>
    /// <remarks>STAND-IN(D6Debug_): the original writes a line to its debug log.</remarks>
    public void ShrineNotLoaded()
    {
    }

    /// <inheritdoc/>
    // orig: GraphObj_UpdateAnimTextures_ (graphobj.c)
    public void UpdateTextures(WorldObject? textured) => textured?.StepTextures();
}
