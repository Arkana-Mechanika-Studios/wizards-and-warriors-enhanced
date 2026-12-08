using WW.Core.Composition;
using WW.Core.SpellAnimation;
using WW.HostApi;

namespace WW.Runner.Walk;

/// <summary>
/// The sprite of an explosion effect: one frame of an effect-cache set at the effect's place, drawn as the effect's draw half draws it (the set, its lift, its
/// size and its blend). The frame is the effect's own (<see cref="Effect.Frame"/>) modulo the set's frames.
/// </summary>
// orig: FB_Explosion_Draw_, ER_Explosion_Draw_, Star_Explosion_Draw_, FL_Explosion_Draw_ (spelleff.c)
// orig: RockStorm_ExpDraw_, IceStorm_ExpDraw_, BloodBath_ExpDraw_ (spelleff.c)
// C: as the original behaves, the software path's drawSprite_ call
// C: the card path's drawSpriteAnim_ draws the same picture
// new: the sprites of the explosions as data for a host
public static class ExplosionSprites
{
    // new: what a draw half asks for: the effect cache's item, how far above the effect's place it is drawn, drawSprite_'s half-width and its mode (4 a glow)
    private readonly record struct Look(int Item, float Lift, float HalfSize, SceneSpriteBlend Blend);

    // C: the items 0x33 explosion.ant, 0x22 greenexp.ant, 0x34 meteorex.ant, 0x35 iexplode.ant and the constants of the calls (lift 256.0, size 1024.0)
    private const float Lift = 256f, HalfSize = 1024f;

    /// <summary>The sprite of an effect whose draw half is one of the explosions' that this draws; null for any other, or when its set has no frame.</summary>
    // orig: FB_Explosion_Draw_ (spelleff.c); and the other draw halves listed above
    public static SceneSprite? Of(Effect e, IEffectSeams seams)
    {
        if (LookOf(e) is not { } look)
        {
            return null;
        }
        var frames = seams.FrameCount(look.Item);
        if (frames <= 0)
        {
            return null;
        }
        return new SceneSprite(new SceneVec3(e.Position.X, e.Position.Y + look.Lift, e.Position.Z), look.Item, e.Frame % frames, look.HalfSize * 2f, look.HalfSize * 2f, look.Blend, 1f);
    }

    /// <summary>Whether an effect's draw half is one this class draws as a sprite (so that it needs no marker).</summary>
    // orig: FB_Explosion_Draw_ (spelleff.c); and the other draw halves listed above
    public static bool Draws(Effect e) => LookOf(e) is not null;

    // the draw half's look, or null
    // orig: BloodBath_ExpDraw_ (spelleff.c); effect kind 0x4C draws item 0x36 at 1,024 opaque, any other kind item 0x37 at 650.0 as a glow
    // orig: FL_Explosion_Draw_ (spelleff.c); item 0xF (poof.ant, a compressed set) at 1,024 opaque, at the effect's place
    private static Look? LookOf(Effect e) => e.Drawing switch
    {
        EffectDrawing.FBExplosionDraw or EffectDrawing.StarExplosionDraw or EffectDrawing.RockStormExpDraw or EffectDrawing.IceStormExpDraw =>
            new Look(ItemOf(e.Drawing), Lift, HalfSize, SceneSpriteBlend.IndexWeighted),
        EffectDrawing.ERExplosionDraw => new Look(0x22, 0f, HalfSize, SceneSpriteBlend.Opaque),
        EffectDrawing.FLExplosionDraw => new Look(0xF, 0f, HalfSize, SceneSpriteBlend.Opaque),
        EffectDrawing.BloodBathExpDraw => e.Kind == 0x4C
            ? new Look(0x36, Lift, HalfSize, SceneSpriteBlend.Opaque)
            : new Look(0x37, Lift, 650f, SceneSpriteBlend.IndexWeighted),
        _ => null,
    };

    // the item of the four glow explosions: FB and Star 0x33, the rock storm's 0x34, the ice storm's 0x35
    private static int ItemOf(EffectDrawing drawing) => drawing switch
    {
        EffectDrawing.RockStormExpDraw => 0x34,
        EffectDrawing.IceStormExpDraw => 0x35,
        _ => 0x33,
    };
}
