using WW.Core.Collision;
using WW.Core.Physics;

namespace WW.Core.SpellAnimation;

/// <summary>A live spell effect's lifecycle step (<c>state</c>, +0x6C).</summary>
// orig: HandleSpellEFX_ (efx.c); the values it tests (semantics/effect.flags.csv)
public static class EffectState
{
    /// <summary>Running.</summary>
    public const int Alive = 0;

    /// <summary>It hit: the frame lands its spell once at the tip.</summary>
    public const int Hit = 1;

    /// <summary>It ends: the frame frees it and clears the slot.</summary>
    public const int Destroy = 2;
}

/// <summary>The bits of an effect's flags (+0x98).</summary>
// orig: Spell_Track_Base_ (spelleff.c), EFX_Line_Collide_ (spelleff.c); the bits they test and set
public static class EffectFlags
{
    /// <summary>It no longer collides with the world.</summary>
    public const int NoCollide = 0x1;

    /// <summary>It turned too far from its launch heading and stopped homing for good.</summary>
    public const int LostTrack = 0x2;

    /// <summary>A particle trail made with it does not test the level.</summary>
    // orig: HandleParticleEffects_ (particle.c); its test of the trail's +0x302DC
    public const int PassesLevel = 0x4;

    /// <summary>It is drawn in the second pass (<c>EFX_LAST</c>): presentation.</summary>
    public const int DrawnLast = 0x8;

    /// <summary>A particle trail made with it ends at the plane through its target point and neither meets models nor homes.</summary>
    // orig: NewParticleTrailSet_, Particle_Trail_Track_ (particle.c); their tests of the trail's +0x302DC
    public const int EndsAtTargetPlane = 0x20;
}

/// <summary>Which animate half an effect runs each game frame (the function its +0x48 points at).</summary>
// orig: Effect_Create_ (spelleff.c); the Animate pointers it stores, one value per function
public enum EffectAnimation
{
    /// <summary>No animate half (a record not made by <c>Effect_Create_</c>).</summary>
    None,
    /// <summary><c>Lightning_Animate_</c>.</summary>
    Lightning,
    /// <summary><c>MMissile_Animate_</c>.</summary>
    MagicMissile,
    /// <summary><c>Burn_Animate_</c>.</summary>
    Burn,
    /// <summary><c>LightBeam_Animate_</c>.</summary>
    LightBeam,
    /// <summary><c>Zap_Animate_</c>.</summary>
    Zap,
    /// <summary><c>Fist_Animate_</c>.</summary>
    Fist,
    /// <summary><c>Skull_Animate_</c>.</summary>
    Skull,
    /// <summary><c>CSphere_Animate_</c>.</summary>
    Sphere,
    /// <summary><c>Sparkball_Animate_</c>.</summary>
    Sparkball,
    /// <summary><c>Spikeball_Animate_</c>.</summary>
    Spikeball,
    /// <summary><c>FL_Explosion_Animate_</c>.</summary>
    FlameExplosion,
    /// <summary><c>FB_Explosion_Animate_</c>.</summary>
    FireballExplosion,
    /// <summary><c>Star_Explosion_Animate_</c>.</summary>
    StarExplosion,
    /// <summary><c>ER_Explosion_Animate_</c>.</summary>
    EarthExplosion,
    /// <summary><c>PCylinder_Animate_</c>.</summary>
    Cylinder,
    /// <summary><c>BlessCross_Animate_</c>.</summary>
    BlessCross,
    /// <summary><c>BCircle_Animate_</c>.</summary>
    Circle,
    /// <summary><c>UnBCircle_Animate_</c>.</summary>
    Uncircle,
    /// <summary><c>PCollapse_Animate_</c>.</summary>
    Collapse,
    /// <summary><c>Eyeball_Animate_</c>.</summary>
    Eyeball,
    /// <summary><c>Light_Animate_</c>.</summary>
    Light,
    /// <summary><c>Butflow_Animate_</c>.</summary>
    Butterflies,
    /// <summary><c>Vortex_Animate_</c>.</summary>
    Vortex,
    /// <summary><c>Swarm_Animate_</c>.</summary>
    Swarm,
    /// <summary><c>Vomit_Animate_</c>.</summary>
    Vomit,
    /// <summary><c>Scream_Animate_</c>.</summary>
    Scream,
    /// <summary><c>Flare_Animate_</c>.</summary>
    Flare,
    /// <summary><c>FireWall_Animate_</c>.</summary>
    FireWall,
    /// <summary><c>Blood_Animate_</c>.</summary>
    Blood,
    /// <summary><c>Dispell_Animate_</c>.</summary>
    Dispel,
    /// <summary><c>Nuke_Animate_</c>.</summary>
    Nuke,
    /// <summary><c>Portal_Animate_</c>.</summary>
    Portal,
    /// <summary><c>RockStorm_ExpAnim_</c>.</summary>
    RockStormExplosion,
    /// <summary><c>IceStorm_ExpAnim_</c>.</summary>
    IceStormExplosion,
    /// <summary><c>BloodBath_ExpAnim_</c>.</summary>
    BloodBathExplosion,
    /// <summary><c>MagicShield_Animate_</c>.</summary>
    MagicShield,
    /// <summary><c>TMaster_Animate_</c>.</summary>
    TwistedMaster,
    /// <summary><c>Pixie_Animate_</c>.</summary>
    Pixie,
    /// <summary><c>ExplodingModel_Animate_</c>.</summary>
    ExplodingModel,
    /// <summary><c>Blind_Animate_</c>.</summary>
    Blind,
    /// <summary><c>ParticleCloud_Animate_</c>.</summary>
    ParticleCloud,
    /// <summary><c>GasBall_Animate_</c>.</summary>
    GasBall,
    /// <summary><c>Freeze_Animate_</c>.</summary>
    Freeze,
    /// <summary><c>FireDrop_Animate_</c>.</summary>
    FireDrop,
    /// <summary><c>Bubbles_Animate_</c>.</summary>
    Bubbles,
    /// <summary><c>Plasma_Animate_</c>.</summary>
    Plasma,
    /// <summary><c>Firebird_Animate_</c>: does nothing.</summary>
    Firebird,
    /// <summary><c>FireWall_Free_</c> as an animate half (kind 40): does nothing.</summary>
    Idle,
    /// <summary><c>StormSpell_Animate_</c>, <c>FireBreath_Animate_</c>, <c>FireBomb_Animate_</c> and the other halves not ported here (part 2).</summary>
    Elsewhere,
}

/// <summary>Which draw half presentation runs for an effect (the function its +0x4C points at): named here, drawn elsewhere.</summary>
// orig: Effect_Create_ (spelleff.c); the Draw pointers it stores, one value per function
public enum EffectDrawing
{
    /// <summary>No draw half.</summary>
    None,
    /// <summary><c>Lightning_Draw_</c>.</summary>
    LightningDraw,
    /// <summary><c>MMissile_Draw_</c>.</summary>
    MMissileDraw,
    /// <summary><c>Burn_Draw_</c>.</summary>
    BurnDraw,
    /// <summary><c>Zap_Draw_</c>.</summary>
    ZapDraw,
    /// <summary><c>Fist_Draw_</c>.</summary>
    FistDraw,
    /// <summary><c>Skull_Draw_</c>.</summary>
    SkullDraw,
    /// <summary><c>CSphere_Draw_</c>.</summary>
    CSphereDraw,
    /// <summary><c>Sparkball_Draw_</c>.</summary>
    SparkballDraw,
    /// <summary><c>Spikeball_Draw_</c>.</summary>
    SpikeballDraw,
    /// <summary><c>PCylinder_Draw_</c>.</summary>
    PCylinderDraw,
    /// <summary><c>Eyeball_Draw_</c>.</summary>
    EyeballDraw,
    /// <summary><c>Light_Draw_</c>.</summary>
    LightDraw,
    /// <summary><c>Butflow_Draw_</c>.</summary>
    ButflowDraw,
    /// <summary><c>Vortex_Draw_</c>.</summary>
    VortexDraw,
    /// <summary><c>Vomit_Draw_</c>.</summary>
    VomitDraw,
    /// <summary><c>Breath_Free_</c>.</summary>
    BreathFree,
    /// <summary><c>Flare_Draw_</c>.</summary>
    FlareDraw,
    /// <summary><c>Dispell_Draw_</c>.</summary>
    DispellDraw,
    /// <summary><c>Blood_Draw_</c>.</summary>
    BloodDraw,
    /// <summary><c>Nuke_Draw_</c>.</summary>
    NukeDraw,
    /// <summary><c>Portal_Draw_</c>.</summary>
    PortalDraw,
    /// <summary><c>ER_Explosion_Draw_</c>.</summary>
    ERExplosionDraw,
    /// <summary><c>FL_Explosion_Draw_</c>.</summary>
    FLExplosionDraw,
    /// <summary><c>FB_Explosion_Draw_</c>.</summary>
    FBExplosionDraw,
    /// <summary><c>FireWall_Free_</c>.</summary>
    FireWallFree,
    /// <summary><c>Blood_Free_</c>.</summary>
    BloodFree,
    /// <summary><c>Bubbles_Draw_</c>.</summary>
    BubblesDraw,
    /// <summary><c>BlessCross_Draw_</c>.</summary>
    BlessCrossDraw,
    /// <summary><c>LightBeam_Draw_</c>.</summary>
    LightBeamDraw,
    /// <summary><c>Plasma_Draw_</c>.</summary>
    PlasmaDraw,
    /// <summary><c>PCollapse_Draw_</c>.</summary>
    PCollapseDraw,
    /// <summary><c>BCircle_Draw_</c>.</summary>
    BCircleDraw,
    /// <summary><c>Star_Explosion_Draw_</c>.</summary>
    StarExplosionDraw,
    /// <summary><c>RockStorm_ExpDraw_</c>.</summary>
    RockStormExpDraw,
    /// <summary><c>IceStorm_ExpDraw_</c>.</summary>
    IceStormExpDraw,
    /// <summary><c>MagicShield_Draw_</c>.</summary>
    MagicShieldDraw,
    /// <summary><c>TMaster_Draw_</c>.</summary>
    TMasterDraw,
    /// <summary><c>BloodBath_ExpDraw_</c>.</summary>
    BloodBathExpDraw,
    /// <summary><c>Pixie_Draw_</c>.</summary>
    PixieDraw,
    /// <summary><c>ExplodingModel_Draw_</c>.</summary>
    ExplodingModelDraw,
    /// <summary><c>Blind_Draw_</c>.</summary>
    BlindDraw,
    /// <summary><c>ParticleCloud_Draw_</c>.</summary>
    ParticleCloudDraw,
    /// <summary><c>GasBall_Draw_</c>.</summary>
    GasBallDraw,
    /// <summary><c>Gaze_Free_</c>.</summary>
    GazeFree,
    /// <summary><c>Freeze_Draw_</c>.</summary>
    FreezeDraw,
    /// <summary><c>FireDrop_Draw_</c>.</summary>
    FireDropDraw,
}

/// <summary>The models the effects name (globals of spelleff.c pointing at loaded models).</summary>
// orig: _burnHoop, _vortexModel, _eyeModel, _fistModel, _skullModel, _discModel
// orig: _sphereModel, _crateExpModel, _barrelExpModel, _cylinderModel, _blesscrossModel
// orig: _bcircleModel, _collapseModel
public enum EffectModelKind
{
    /// <summary>The burning hoop (the burn and the nuke).</summary>
    BurnHoop,
    /// <summary>The vortex.</summary>
    Vortex,
    /// <summary>The eye (the eyeball and the butterflies).</summary>
    Eye,
    /// <summary>The fist.</summary>
    Fist,
    /// <summary>The skull.</summary>
    Skull,
    /// <summary>The disc a sphere flies as.</summary>
    Disc,
    /// <summary>The sphere it opens into.</summary>
    Sphere,
    /// <summary>The exploding crate.</summary>
    Crate,
    /// <summary>The exploding barrel.</summary>
    Barrel,
    /// <summary>The cylinder of light (a polygon model).</summary>
    Cylinder,
    /// <summary>The blessing's cross (a polygon model).</summary>
    BlessCross,
    /// <summary>The binding circle (a polygon model).</summary>
    Circle,
    /// <summary>The collapse (a polygon model).</summary>
    Collapse,
    /// <summary>The fire storm's pieces and the fireball record's (<c>s_FireStorm_Model</c>, drawn by <c>_g_FireStorm</c>).</summary>
    FireStorm,
    /// <summary>The rock storm's (<c>s_RockStorm_Model</c>).</summary>
    RockStorm,
    /// <summary>The ice storm's (<c>s_IceStorm_Model</c>).</summary>
    IceStorm,
    /// <summary>The ice raven's (<c>fbirdModel</c>).</summary>
    IceRaven,
}

/// <summary>The part of an effect's polygon model (<c>PMODEL</c>, +0x80) the rules read and write. The model itself belongs to presentation.</summary>
// orig: PModel_Create_ (pmodel.c); the fields of its record the effects' animate halves touch
public sealed class EffectModel
{
    /// <summary>Presentation's handle of the model (what <c>PModel_Create_</c> returned).</summary>
    public int Handle { get; init; }

    /// <summary>Where it is (+0x08).</summary>
    public Vec3 Position;

    /// <summary>Its model frame (+0x20).</summary>
    public int Frame;

    /// <summary>How it is turned (+0x2C), as <c>Effect_Create_</c> set it (<see cref="EffectFacing.FromVectors"/>); presentation's.</summary>
    public Mat3 Orientation = Mat3.Identity;
}

/// <summary>
/// A live spell effect: one record of <c>gEffect[32]</c>, 156 bytes in the original (semantics/effect.csv). Many fields mean different things by kind; each animate half
/// says which it uses. Every effect moves, homes, tests the world and counts down in its animate half; the frame lands its spell when it hits.
/// </summary>
// orig: Effect_Create_ (spelleff.c); the record it allocates (semantics/effect.csv); tests: WW.FunctionTests EffectAdapters
public sealed class Effect
{
    /// <summary><c>pos</c> (+0x00): where it is; the kinds that sit at the target start there.</summary>
    public Vec3 Position;

    /// <summary><c>dir</c> (+0x0C): the unit vector it travels or points along.</summary>
    public Vec3 Direction;

    /// <summary><c>travel</c> (+0x18): how far along <see cref="Direction"/> is live; the tip is <c>pos + dir * travel</c>.</summary>
    public float Travel;

    /// <summary><c>speed</c> (+0x1C): world units a second, from the kind's table.</summary>
    public float Speed;

    /// <summary><c>kind</c> (+0x20): the effect's number.</summary>
    public int Kind;

    /// <summary><c>phase</c> (+0x24): the kind's lifecycle step (0 start).</summary>
    public int Phase;

    /// <summary><c>dir_initial</c> (+0x28): the launch heading; homing may not turn further than a cone from it.</summary>
    public Vec3 LaunchDirection;

    /// <summary><c>owner_dy</c> (+0x34): the effect's height over its owner.</summary>
    public float OwnerRise;

    /// <summary><c>owner_dist</c> (+0x38): its distance from its owner.</summary>
    public float OwnerDistance;

    /// <summary>The three words at +0x3C (-1, -1, 2000 when made by <c>EFX_Init_</c>).</summary>
    public int Word3C, Word40, Word44;

    /// <summary><c>animate</c> (+0x48): which animate half runs.</summary>
    public EffectAnimation Animation;

    /// <summary><c>draw</c> (+0x4C): presentation's draw half.</summary>
    public EffectDrawing Drawing;

    /// <summary><c>scale</c> (+0x50).</summary>
    public float Scale;

    /// <summary><c>size</c> (+0x54): a size, alpha or second scale by kind.</summary>
    public float Size;

    /// <summary><c>length0</c> (+0x58): the distance to the target at the start; many kinds count it down as a timer.</summary>
    public float Length;

    /// <summary><c>frame</c> (+0x5C): the animation frame.</summary>
    public int Frame;

    /// <summary><c>extra</c> (+0x60): a counter or a handle by kind.</summary>
    public int Extra;

    /// <summary>The words at +0x64 and +0x68, by kind.</summary>
    public int Aux0, Aux1;

    /// <summary><c>state</c> (+0x6C): <see cref="EffectState"/>.</summary>
    public int State;

    /// <summary><c>owner</c> (+0x70): the caster's creature slot, below 0 none.</summary>
    public int Owner;

    /// <summary><c>target</c> (+0x74): the victim's creature slot; -2 none yet, -1 a beam cut at its range.</summary>
    public int Target;

    /// <summary><c>spell_info</c> (+0x78): the spell it lands, -1 once landed.</summary>
    public int Spell;

    /// <summary><c>gobj</c> (+0x7C): its graphic object, or none; its place (+0x08) and frame (+0x20) are the rules', the rest presentation's.</summary>
    public WorldObject? Body;

    /// <summary><c>pmodel</c> (+0x80): its polygon model, or none.</summary>
    public EffectModel? Model;

    /// <summary><c>range</c> (+0x84): the longest a beam reaches.</summary>
    public float Range;

    /// <summary>The words at +0x88..+0x94, by kind.</summary>
    public int[] Aux { get; } = new int[4];

    /// <summary>The vortex's age in seconds: for a vortex, the float in the bytes of <see cref="Aux"/>[0] (+0x88); 0 when it is made.</summary>
    // orig: Vortex_Animate_ (spelleff.c); its float at +0x88, as the original behaves; Effect_Create_ zeroes the word
    public float VortexAge;

    /// <summary>The vortex's sideways swing from its path: for a vortex, the floats in the bytes of <see cref="Aux"/>[1..3] (+0x8C..+0x94); 0 when it is made.</summary>
    // orig: Vortex_Animate_ (spelleff.c); its vector at +0x8C, as the original behaves; Effect_Create_ zeroes the words
    public Vec3 VortexSwing;

    /// <summary>The eye's blink frame: the word the graphic object's +0x9C points at (the eyeball's only).</summary>
    public short Blink;

    /// <summary><c>flags</c> (+0x98): <see cref="EffectFlags"/>.</summary>
    public int Flags;

    /// <summary>The tip: <c>pos + dir * travel</c>, as <c>Vec3_MulScalarCopy_</c> then <c>Vec3_AddVec3_</c> round it.</summary>
    // orig: HandleSpellEFX_ (efx.c); its two calls before SpellCollide_
    public Vec3 Tip => VectorMath.Sum(VectorMath.Scale(Direction, Travel), Position);
}
