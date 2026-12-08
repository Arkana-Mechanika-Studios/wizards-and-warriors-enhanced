using WW.Core.Physics;

namespace WW.Core.SpellAnimation;

/// <summary>
/// What the spell effects call and do not own: the level's line tests, the models' sweep, the spell landing, the accumulated spells, the particle emitters, lights,
/// sound and the graphic objects. Each call stands where the original makes it, with the arguments it passes.
/// </summary>
// new: the boundary of efx.c and spelleff.c's rule halves
public interface IEffectSeams
{
    /// <summary>The line from <paramref name="from"/> to <paramref name="to"/> against the level (no rules, no record, no sliding): its flags (4 a solid hit); <paramref name="to"/> is cut short where it met.</summary>
    // orig: CameraHit_ (collide.c) seam (its ecx 0: the line stops); C#: StraightLine.Hit, behind a concrete class
    int LevelHit(Vec3 from, ref Vec3 to);

    /// <summary>The same line test with <c>g_collRecord</c> set: also the plane it met (<c>g_collNorm</c>, which keeps its last value when nothing is met).</summary>
    // orig: CameraHit_ (collide.c) seam, _g_collRecord, _g_collNorm; the record flag is set around the call
    int LevelHitWithNormal(Vec3 from, ref Vec3 to, out Vec3 normal);

    /// <summary>The line against the level's water too: its flags (4 a hit); <paramref name="to"/> may be cut short.</summary>
    // orig: CameraHitWater_ (collide.c) seam
    int WaterHit(Vec3 from, ref Vec3 to);

    /// <summary>Whether a point is in a liquid.</summary>
    // orig: IsLiquid_ (collide.c) seam
    bool IsLiquid(Vec3 at);

    /// <summary>
    /// The effect's swept line against the creatures' and props' models: a creature met (0 or more), -2 a solid model, -1 nothing; <paramref name="to"/> may be cut
    /// short where it met, and <paramref name="hit"/> is whether anything was met (<c>smcoll_bHit</c>).
    /// </summary>
    // orig: SM_Model_Collide_ (smcoll.c) seam: the object lists' walk; _smcoll_bHit
    int ModelHit(WorldObject? body, Vec3 from, ref Vec3 to, int owner, int target, int flags, out bool hit);

    /// <summary>The spell lands at the effect's tip.</summary>
    // orig: SpellCollide_ (combat.c) seam; C# (SpellCollide.Hit) takes the place as a creature and the effects hand it a point (merge item)
    void LandSpell(int spell, int owner, int target, Vec3 at);

    /// <summary>A spell that builds up while its cloud or beam touches a creature: one step of it.</summary>
    // orig: SpellCollideAccum_ (combat.c); C# (SpellAccumulation.Collide), a seam here so that its callers are tested alone
    void AccumulateSpell(int spell, int owner, int target, Vec3 center, float reach, float strength);

    /// <summary>The splash where an effect meets water: two emitters and a sound.</summary>
    // orig: EFX_Move_Collide_ (spelleff.c); its jp_CreateEmitter_ pair and Audio__WavePlay_Ex_, seams: presentation
    void Splash(Vec3 at);

    /// <summary>The effect's light at a point (its area found by <c>InBSPArea_</c>, <c>InBSPBounds_</c>).</summary>
    // orig: HandleSpellEFX_ (efx.c); seams: presentation
    // orig: Add_DynamicLight_, ptl_add_, ptl_add_objlight_, terlight_add_
    // its calls of the four functions of the second line are the seams
    void Light(Effect effect, Vec3 at);

    /// <summary>The number of frames of an animated texture set (the first word of the effect cache's item).</summary>
    // orig: FXC_GetItemData_ (efxcache.c) seam: the effect cache loads the set; its first int is the frame count the rules read
    int FrameCount(int item);

    /// <summary>A particle emitter starts at a place (along a direction if its type is steered): its handle (0 none).</summary>
    // orig: jp_CreateEmitter_ (jhp_part.c) seam; C# (EmitterSystem.Create); the handle is kept by the effect
    int Emit(Particles.EmitterStart start, Vec3 at, Vec3 direction = default);

    /// <summary>An emitter is moved (1), turned (2) or stopped (4).</summary>
    // orig: jp_UpdateEmitterData_ (jhp_part.c) seam; C# (EmitterSystem.Update)
    void UpdateEmitter(int handle, int what, Vec3 first, Vec3 second);

    /// <summary>A named model's first and last frame (its words +0x82 and +0x84), or its second range (+0x88 and +0x8A).</summary>
    // orig: Fist_Animate_, CSphere_Animate_, ExplodingModel_Animate_ (spelleff.c); seam: the models
    // their reads of the models' frame words
    (int First, int Last) ModelFrames(EffectModelKind model, bool second = false);

    /// <summary>An effect's graphic object takes another of the named models.</summary>
    // orig: CSphere_Animate_ (spelleff.c); its write of the object's model (+0x68), seam: the models
    void SetModel(WorldObject body, EffectModelKind model);

    /// <summary>
    /// The burning effect's graphic object takes the collapsing model, its animation starts over, and the number of the animation's frames comes back.
    /// </summary>
    // orig: Burn_Animate_ (spelleff.c); its writes of the model (+0x68, _burnColl) and the model's animation, seam: the models
    int StartCollapse(WorldObject body);

    /// <summary>The number of frames of the eye model's blink.</summary>
    // orig: Eyeball_Animate_ (spelleff.c); its read of _eyeModel's animation, seam: the models
    int BlinkLength();

    /// <summary>An effect's graphic object's animated textures move on a frame.</summary>
    // orig: GraphObj_UpdateAnimTextures_ (graphobj.c) seam: presentation
    void AnimateTextures(WorldObject body);

    /// <summary>A burst of particles of a kind at a place.</summary>
    // orig: CreateEmitter_ (particle.c) seam: particles (presentation)
    void Burst(int kind, Vec3 at);

    /// <summary>The level's ground (<c>D6_AdjustBase_</c>).</summary>
    // new: the one service in place of the per-caller D6_AdjustBase_ seam
    IGround Ground { get; }

    /// <summary>Another effect starts (through the effects' maker): its slot or -1.</summary>
    // orig: EFX_Init_ (particle.c); C# (EffectMaking.Make), a seam here so that its callers are tested alone
    int StartEffect(int kind, Vec3 from, Vec3 to, int owner, int target, int spell, short flags);

    /// <summary>An animate half that is not ported here (the storms' halves, which are not effect records' kinds of <c>Effect_Create_</c>).</summary>
    // orig: HandleSpellEFX_ (efx.c); its call through an Animate pointer that names no ported half, seam (the storms: not ported yet)
    void AnimateElsewhere(Effect effect);

    /// <summary>The vortex's graphic object is drawn at a level of see-through (0 solid to 8).</summary>
    // orig: GraphObj_SetTL_ (graphobj.c) seam: presentation
    void SeeThrough(WorldObject body, int level);

    /// <summary>A place moved from <paramref name="from"/> toward <paramref name="to"/> until it meets the world: where it ends (the vortex's drop to the ground).</summary>
    // orig: collide_seg2world_ (collide.c) seam: collision (C#: WorldClip, behind a concrete class); the vortex calls it with 0, 1, 768.0
    Vec3 Settle(Vec3 from, Vec3 to);

    /// <summary>The level's areas: which interior holds a point, and whose map rectangle.</summary>
    // new: the one service in place of per-caller InBSPArea_ and InBSPBounds_ seams
    ILevelAreas Areas { get; }

    /// <summary>The line against the level with the sliding trace (the fire bomb's bounce test): its flags (4 a solid hit); <paramref name="to"/> may be cut short.</summary>
    // orig: CameraHit_ (collide.c) seam (its ecx 1: the sliding trace); C#: StraightLine.Hit, behind a concrete class
    int LevelHitSliding(Vec3 from, ref Vec3 to);

    /// <summary>A place on the open terrain stood on the ground: with <paramref name="force"/> always, otherwise only when below it; off the map it stays.</summary>
    // orig: Terrain_AdjustBase_ (terrain.c) seam; C#: TerrainTiles.AdjustBase
    Vec3 TerrainBase(Vec3 at, bool force);

    /// <summary>Whether a place outside the interiors is on a terrain tile with a wall or tree.</summary>
    // orig: SM_TreeWall_Collide_ (smcoll.c); C# (TerrainTiles.TreeWallHit), a seam here so that its callers are tested alone
    bool TreeWall(Vec3 at);

    /// <summary>A light at a point (a ball's glow).</summary>
    // orig: SpellEff_AddDynamicLight_ (spelleff.c) seam: presentation
    void Light(Vec3 at);

    /// <summary>The five graphic objects that draw the storms' pieces move their animated textures on by the frame's ticks.</summary>
    // orig: StormSpell_Animate_ (spelleff.c) seam: presentation (_g_FireStorm, _g_RockStorm, _g_IceStorm, _g_BloodBath, _g_IceRaven)
    void AnimateStormModels();

    /// <summary>Whether a creature's body's model has the attach point (its count, byte +0x690, and the point's frame count, word +0x694[n]).</summary>
    // orig: FireBreath_ReCalcEndPoints_ (spelleff.c); its inline test of the model's attach table, seam: the models
    bool HasAttach(int creature, int part);

    /// <summary>Where a creature's body's attach point is in the world, written into <paramref name="at"/> (as the original writes through its pointer).</summary>
    // orig: GraphObj_CalcAttachBase_ (graphobj.c) seam; C#: ModelAttachments.PointOf
    void AttachPoint(int creature, int part, ref Vec3 at);

    /// <summary>An effect's graphic object is freed.</summary>
    // orig: GraphObj_Free_ (graphobj.c) seam
    void FreeBody(WorldObject body);

    /// <summary>An effect's polygon model is freed.</summary>
    // orig: PModel_Free_ (pmodel.c) seam
    void FreeModel(EffectModel model);
}
