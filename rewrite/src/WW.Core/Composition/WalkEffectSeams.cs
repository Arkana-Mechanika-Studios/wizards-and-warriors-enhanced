using WW.Core.Missiles;
using WW.Core.Particles;
using WW.Core.Physics;
using WW.Core.SpellAnimation;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>A named effect model's two first animation ranges (the model's words +0x82, +0x84, +0x88 and +0x8A), which the effects read as frame numbers.</summary>
/// <param name="First">Animation 0's first frame (+0x82).</param>
/// <param name="Last">Animation 0's last frame (+0x84).</param>
/// <param name="SecondFirst">Animation 1's first frame (+0x88).</param>
/// <param name="SecondLast">Animation 1's last frame (+0x8A).</param>
// orig: Fist_Animate_, CSphere_Animate_, Effect_Create_ (spelleff.c)
// their reads of the models' frame words (the model's animation table at +0x82)
public readonly record struct EffectModelFrames(int First, int Last, int SecondFirst, int SecondLast)
{
    /// <summary>The frame counts of the animated textures its loader adds to it (<c>Model_AddAnimTex_</c>), in the order the body's phases take them.</summary>
    public IReadOnlyList<int> TextureFrames { get; init; } = [];
}

/// <summary>What an effect's graphic object is drawn with: one of the named models, or the burning effect's collapse (<c>_burnColl</c>) once it has begun.</summary>
/// <param name="Model">The named model.</param>
/// <param name="Collapsing">The burn's collapsing model has replaced it.</param>
/// <param name="SeeThrough">How see-through it is, 0 (solid) to 8 (the vortex's fade).</param>
// new: the walk's note of the model each effect body shows (the original writes the model into the GRAPHOBJ, +0x68) and its see-through level (its translucency bits)
public readonly record struct EffectLook(EffectModelKind Model, bool Collapsing, int SeeThrough = 0);

/// <summary>
/// The walk's answers to the spells' effects' seams: the level's line tests are the ported straight line (stopping where it meets; sliding for the fire bomb's bounce only), the models' sweep is
/// <see cref="ModelSweep"/> over the object sweep, the ground is the walk's, a landing spell is the fight's <c>SpellCollide_</c>, a spell that builds up is the
/// C# accumulation, and a new effect is <see cref="EffectMaking"/>'s. The set lengths are read from the game's <c>.ant</c> files and the models' frames from the
/// effect models. Particles, lights, sound, texture animation and the network are presentation's: each is a labelled stand-in. The models each body or polygon
/// model shows are kept for the scene.
/// </summary>
// new: the composition of IEffectSeams and IEffectMakingSeams over the started world
public sealed class WalkEffectSeams(LevelLine line, LevelLine slidingLine, Func<Vec3, bool> isWater, ModelSweep sweep, IGround ground, Action<int, int, int, Vec3> landSpell,
    IReadOnlyList<int> setFrames, IReadOnlyDictionary<EffectModelKind, EffectModelFrames> modelFrames, WalkLevel level, ObjectWorld world) : IEffectSeams, IEffectMakingSeams,
    IParticleSeams, IBurstSeams
{

    private readonly Dictionary<WorldObject, EffectLook> _bodies = [];
    private readonly Dictionary<int, EffectModelKind> _models = [];
    private readonly List<EffectLight> _lights = [];

    // the most lights kept in a frame (the scene draws the nearest few)
    private const int MostLights = 64;
    private readonly WorldObject _noBody = new();
    private int _handles;

    /// <summary>The effects: new effects are made and spells accumulated through them; set once they are built over these seams.</summary>
    public WalkEffects? Effects { get; set; }

    /// <summary>How many spells the effects have landed (a count for the hosts' reports).</summary>
    public int Landed { get; private set; }

    /// <summary>How many bubble sets were asked for (a count for the hosts' reports).</summary>
    public int BubbleSetsMade { get; private set; }

    /// <summary>How many plasma bitmaps were asked for.</summary>
    public int PlasmasMade { get; private set; }

    /// <summary>How many chain lightnings started.</summary>
    public int ChainsStarted { get; private set; }

    /// <summary>Each live effect body and the model it shows.</summary>
    public IReadOnlyDictionary<WorldObject, EffectLook> Bodies => _bodies;

    /// <summary>Each live polygon model's named model, by its handle.</summary>
    public IReadOnlyDictionary<int, EffectModelKind> Models => _models;

    // ---- IEffectSeams ----

    /// <inheritdoc/>
    // orig: CameraHit_ (collide.c); C# (StraightLine.Hit, stopping, hull 0), as spelleff.c calls it (ecx 0)
    public int LevelHit(Vec3 from, ref Vec3 to) => line(from, ref to);

    /// <inheritdoc/>
    // orig: CameraHit_ (collide.c); C# (StraightLine.Hit) with _g_collRecord set around it; the normal is _g_collNorm
    public int LevelHitWithNormal(Vec3 from, ref Vec3 to, out Vec3 normal)
    {
        Clip.RecordsNormal = true;
        var flags = line(from, ref to);
        Clip.RecordsNormal = false;
        normal = Clip.MetNormal;
        return flags;
    }

    /// <summary>The level's clip, whose <c>g_collRecord</c> and <c>g_collNorm</c> the bouncing lines set and read (set by the walk).</summary>
    public WorldClip Clip { get; init; } = new(null!);

    /// <summary>The globals the level's clip reads as the last move left them (<c>g_SlopeCorrect</c>; set by the walk).</summary>
    // orig: collide_seg2world_ (collide.c); its reads of g_SlopeCorrect, g_fakeplane, g_bSpecialHit
    public Func<ClipOptions> ClipOptionsNow { get; init; } = () => default;

    /// <summary>The effect cache's sets' picture sizes and kinds by item (presentation's: the draw halves read them).</summary>
    public IReadOnlyList<EffectSetPicture> SetPictures { get; init; } = [];

    /// <summary>The twisted master's picture's width and height (presentation's).</summary>
    public (int Width, int Height) MasterPicture { get; init; }

    /// <summary>A set's picture size and kind; none (0 by 0) for an item with no file.</summary>
    // orig: FXC_GetItemData_ (efxcache.c); the set record's sprites (+4) and trans the draw halves read the size from
    public EffectSetPicture SetPicture(int item) => item >= 0 && item < SetPictures.Count ? SetPictures[item] : default;

    /// <summary>The lines that stop at a liquid, and the liquid test (<see cref="Camera.SurfaceLines"/>); null: answered by the level's line and the walk's water test.</summary>
    public Camera.SurfaceLines? Surfaces { get; set; }

    /// <inheritdoc/>
    // orig: CameraHitWater_ (collide.c); C# (SurfaceLines.WaterHit), hull 0 as every caller passes
    public int WaterHit(Vec3 from, ref Vec3 to) => Surfaces?.WaterHit(from, ref to, 0) ?? line(from, ref to);

    /// <inheritdoc/>
    // orig: CameraHit_ (collide.c); C# (StraightLine.Hit, stopping, hull 0), as jp_HandleEmitter_ calls it, g_collRecord set around it
    public int LevelHit(Vec3 from, ref Vec3 to, out Vec3 normal) => LevelHitWithNormal(from, ref to, out normal);

    /// <inheritdoc/>
    // orig: CameraHitWater_ (collide.c); C# (SurfaceLines.WaterHit), hull 0, with _g_collRecord set around it
    // C: its ep_Move_ and CameraTerrainHit_ write the normal
    public int WaterHit(Vec3 from, ref Vec3 to, out Vec3 normal)
    {
        Clip.RecordsNormal = true;
        var flags = WaterHit(from, ref to);
        Clip.RecordsNormal = false;
        normal = Clip.MetNormal;
        return flags;
    }

    /// <inheritdoc/>
    // orig: SM_Model_Collide_ (smcoll.c); as ProcessEmitter_ calls it: no body of its own, flags 0
    public int ModelHit(Vec3 from, ref Vec3 to, int owner, int target) => ModelHit(null, from, ref to, owner, target, 0, out _);

    /// <inheritdoc/>
    // orig: IsLiquid_ (collide.c); C# (SurfaceLines.IsLiquid)
    public bool IsLiquid(Vec3 at) => Surfaces?.IsLiquid(at) ?? isWater(at);

    /// <inheritdoc/>
    // orig: SM_Model_Collide_ (smcoll.c); C# (ModelSweep.Sweep over LevelObjectSweep), _smcoll_bHit its HitSomething
    public int ModelHit(WorldObject? body, Vec3 from, ref Vec3 to, int owner, int target, int flags, out bool hit)
    {
        var met = sweep.Sweep(body ?? _noBody, from, ref to, owner, target, flags);
        hit = sweep.HitSomething;
        return met;
    }

    /// <inheritdoc/>
    /// <remarks>The place is the effect's (its tip or its position), as the draw halves pass a pointer to it: the area effects centre on it and a hit pushes
    /// the target away from it. A spell with no target does nothing, as in the original.</remarks>
    // orig: SpellCollide_ (combat.c); C# (SpellCollide.Hit through FightDeeds.SpellHitsAt)
    public void LandSpell(int spell, int owner, int target, Vec3 at)
    {
        Landed++;
        landSpell(spell, owner, target, at);
    }

    /// <inheritdoc/>
    // orig: SpellCollideAccum_ (combat.c); C# (SpellAccumulation.Collide)
    public void AccumulateSpell(int spell, int owner, int target, Vec3 center, float reach, float strength) =>
        Effects!.Accumulation.Collide(spell, owner, target, reach, strength, Effects.Table.FrameMs);

    /// <inheritdoc/>
    /// <remarks>The two emitters and the splash sound (50, type 4, a point) at the second's place.</remarks>
    // orig: EFX_Move_Collide_ (spelleff.c); as the original behaves: type 0x19 (set 0x58) at the place, type 0x1B (set 0x5C) and the sound 32 above it
    public void Splash(Vec3 at)
    {
        Emit(new EmitterStart(SplashType, SplashSet), at);
        var raised = at with { Y = at.Y + SplashRise };
        Emit(new EmitterStart(SplashMistType, SplashMistSet), raised);
        Sounds?.Point(SplashSound, raised);
    }

    /// <summary>The world's sounds the splash makes (set by the world); null: silent.</summary>
    public Sound.WorldSounds? Sounds { get; set; }

    // orig: EFX_Move_Collide_ (spelleff.c); its jp_CreateEmitter_ arguments and the rise
    private const int SplashType = 0x19, SplashSet = 0x58, SplashMistType = 0x1B, SplashMistSet = 0x5C, SplashSound = 50;
    private const float SplashRise = 32f;

    /// <inheritdoc/>
    // orig: HandleSpellEFX_ (efx.c), SpellEff_AddDynamicLight_ (spelleff.c)
    // C: the light of each lit effect is kept for the scene (the radii and strength are the scene's)
    public void Light(Effect effect, Vec3 at) => Light(at);

    /// <inheritdoc/>
    /// <remarks>The set's frames, read from its <c>.ant</c> file (0 where the item has none).</remarks>
    // orig: FXC_GetItemData_ (efxcache.c); the first int of the set Anim_Load_ (animtex.c) loads
    public int FrameCount(int item) => item >= 0 && item < setFrames.Count ? setFrames[item] : 0;

    /// <inheritdoc/>
    // orig: jp_CreateEmitter_ (jhp_part.c); C# (EmitterSystem.Create)
    public int Emit(EmitterStart start, Vec3 at, Vec3 direction = default) =>
        Effects!.Emitters.Create(start.Type, at, direction, start.Texture0, start.Texture1, start.Texture2, start.Scale, start.Flags);

    /// <inheritdoc/>
    // orig: jp_CreateEmitter_ (jhp_part.c); C# (EmitterSystem.Create)
    int IEffectMakingSeams.Emit(EmitterStart start, Vec3 at) => Emit(start, at);

    /// <inheritdoc/>
    // orig: jp_UpdateEmitterData_ (jhp_part.c); C# (EmitterSystem.Update)
    public void UpdateEmitter(int handle, int what, Vec3 first, Vec3 second) => Effects!.Emitters.Update(handle, what, first, second);

    /// <inheritdoc/>
    // orig: Fist_Animate_, CSphere_Animate_, ExplodingModel_Animate_ (spelleff.c); the model's words +0x82/+0x84 or +0x88/+0x8A
    public (int First, int Last) ModelFrames(EffectModelKind model, bool second = false)
    {
        var f = modelFrames.GetValueOrDefault(model);
        return second ? (f.SecondFirst, f.SecondLast) : (f.First, f.Last);
    }

    /// <inheritdoc/>
    // orig: CSphere_Animate_ (spelleff.c); its write of the object's model (+0x68), kept for the scene
    public void SetModel(WorldObject body, EffectModelKind model) => _bodies[body] = _bodies.GetValueOrDefault(body) with { Model = model, Collapsing = false };

    /// <inheritdoc/>
    /// <remarks>The body shows the collapse; its length is the collapse's set's frame count (burn.ant, which Burn_Load_ adds to the hoop too).</remarks>
    // orig: Burn_Animate_ (spelleff.c); its writes of the model (+0x68, _burnColl) and the animation's restart
    public int StartCollapse(WorldObject body)
    {
        _bodies[body] = _bodies.GetValueOrDefault(body) with { Collapsing = true };
        return FirstSetFrames(EffectModelKind.BurnHoop);
    }

    /// <inheritdoc/>
    // orig: Eyeball_Animate_ (spelleff.c); its read of _eyeModel's animated texture (eyeblink.ant, Eyeball_Load_)
    public int BlinkLength() => FirstSetFrames(EffectModelKind.Eye);

    // the frame count of a model's first animated set (0 where the game folder has none)
    private int FirstSetFrames(EffectModelKind model) => modelFrames.GetValueOrDefault(model).TextureFrames is [var n, ..] ? n : 0;

    /// <inheritdoc/>
    // orig: GraphObj_UpdateAnimTextures_ (graphobj.c); C# (WorldObject.StepTextures)
    public void AnimateTextures(WorldObject body) => body.StepTextures();

    /// <inheritdoc/>
    /// <remarks>A bouncing burst that stays where it starts; its aim is no place (the original's lightning burst aims from its end to its start, which only turns
    /// its particles).</remarks>
    // orig: CreateEmitter_ (particle.c); C# (Bursts.Create), as Sparkball_Animate_, PCylinder_Animate_ and EFX_Init_ call it:
    // speed 0, flags 0x40, no owner, target or spell
    public void Burst(int kind, Vec3 at) => Effects!.Bursts.Create(kind, at, at, 0f, BurstFlags.Bouncing, -1, -1, -1, -1);

    /// <inheritdoc/>
    public IGround Ground => ground;

    /// <inheritdoc/>
    // orig: EFX_Init_ (particle.c); C# (EffectMaking.Make)
    public int StartEffect(int kind, Vec3 from, Vec3 to, int owner, int target, int spell, short flags) => Effects!.Making.Make(kind, from, to, owner, target, spell, flags);

    /// <inheritdoc/>
    /// <remarks>Never reached: <c>Effect_Create_</c> gives every record kind a ported half (the storms', breaths' and bombs' halves run on the storm records,
    /// <see cref="StormFrame"/>); a record that had none would end.</remarks>
    // new: the fallback of an animate half no record takes
    public void AnimateElsewhere(Effect effect) => effect.State = EffectState.Destroy;

    /// <inheritdoc/>
    // orig: GraphObj_Free_ (graphobj.c); the body leaves the scene
    public void FreeBody(WorldObject body) => _bodies.Remove(body);

    /// <inheritdoc/>
    // orig: PModel_Free_ (pmodel.c); the model leaves the scene
    public void FreeModel(EffectModel model) => _models.Remove(model.Handle);

    // ---- IEffectMakingSeams ----

    /// <inheritdoc/>
    // orig: GraphObj_Create_ (graphobj.c); a world object the scene draws with the named model
    public WorldObject CreateBody(EffectModelKind model)
    {
        // its phases start at 0 (GraphObj_Create_'s cleared block, as long as Model_NumberOfModelAnimTextures_ says)
        var frames = modelFrames.GetValueOrDefault(model).TextureFrames;
        var body = new WorldObject { Visible = 1, TileX = -1, TextureFrames = frames, TexturePhases = new short[frames.Count] };
        _bodies[body] = new EffectLook(model, false);
        return body;
    }

    /// <inheritdoc/>
    // orig: Effect_Create_ (spelleff.c); its read of the model's word +0x82
    public int ModelFirstFrame(EffectModelKind model) => modelFrames.GetValueOrDefault(model).First;

    /// <inheritdoc/>
    // orig: Effect_Create_ (spelleff.c); its read of the model's word +0x84
    public int ModelLastFrame(EffectModelKind model) => modelFrames.GetValueOrDefault(model).Last;

    /// <inheritdoc/>
    // orig: PModel_Create_ (pmodel.c); a handle the scene draws with the named model
    public EffectModel CreateModel(EffectModelKind model, int item, float size)
    {
        var made = new EffectModel { Handle = ++_handles };
        _models[made.Handle] = model;
        return made;
    }

    /// <inheritdoc/>
    /// <remarks>The body's or the polygon model's matrix (the scene draws each turned by it).</remarks>
    // orig: matrixFromVectors_ (spelleff.c), Identity_ (mathlib.c); C# (EffectFacing.FromVectors)
    public void Face(WorldObject? body, EffectModel? model, Vec3 from, Vec3 to, bool upright = false)
    {
        var turn = upright ? Mat3.Identity : EffectFacing.FromVectors(from, to);
        if (body is not null)
        {
            body.Orientation = turn;
        }
        if (model is not null)
        {
            model.Orientation = turn;
        }
    }

    /// <inheritdoc/>
    // orig: GraphObj_SetTL_ (graphobj.c); the body's see-through level, 0 to 8, which the scene draws as the object's translucency
    public void SeeThrough(WorldObject body, int level) => _bodies[body] = _bodies.GetValueOrDefault(body) with { SeeThrough = Math.Clamp(level, 0, 8) };

    /// <inheritdoc/>
    /// <remarks>STAND-IN(Effect_Create_): the hoop's animation is the scene's.</remarks>
    public void RestartBurnHoop()
    {
    }

    /// <inheritdoc/>
    // orig: BubbleSet_Create_ (spelleff.c); C# (BubbleEffects.Create). The bubbles are drawn by the scene as labelled stand-in points
    public int CreateBubbles(Vec3 at)
    {
        BubbleSetsMade++;
        return Effects!.Bubbles.Create(at);
    }

    /// <inheritdoc/>
    // orig: CreatePlasmaBitmap_ (spelleff.c); C# (PlasmaEffects.Create). The bitmap's pixels are presentation's: the scene shows a labelled marker
    public int CreatePlasma(PlasmaKind kind, float rise, int spread, int timeMs)
    {
        PlasmasMade++;
        return Effects!.Plasmas.Create(kind, rise, spread, timeMs);
    }

    /// <inheritdoc/>
    // orig: init_chain_lightning_ (particle.c); C# (ChainLightning.Start): the bolt and its forks are lightning effects (kind 2)
    public void ChainLightning(Vec3 from, Vec3 to, int owner, int target, int spell, short flags)
    {
        ChainsStarted++;
        Effects!.Chain.Start(from, to, owner, target, spell, flags);
    }

    /// <inheritdoc/>
    /// <remarks>The level's clip, as the vortex calls it: not sliding, a step-up of 768, the end put on the ground.</remarks>
    // orig: collide_seg2world_ (collide.c); C# (WorldClip.Clip); Vortex_Animate_ passes ecx 0, then 1 and 768.0 on the stack
    public Vec3 Settle(Vec3 from, Vec3 to) => Clip.Clip(from, to, slides: false, stepUp: VortexStepUp, ClipOptionsNow(), forceGround: true).End;

    // orig: Vortex_Animate_ (spelleff.c); its push 0x44400000 (768.0) before collide_seg2world_
    private const float VortexStepUp = 768f;

    /// <inheritdoc/>
    /// <remarks>The twisted master's ring (two bursts), a particle trail (its slot) or a storm record (<see cref="StormMaking.Start"/>, -1).</remarks>
    // orig: EFX_Init_ (particle.c); its ring, trail and storm-record branches, C# (Bursts.StartRing, ParticleTrails.Start, StormMaking.Start)
    public int StartOther(int kind, Vec3 from, Mat3 facing, Vec3 to, int owner, int target, int spell, short flags, int attach)
    {
        if (kind == Bursts.RingKind)
        {
            Effects!.Bursts.StartRing(to, owner, target, spell);
            return -1;
        }
        if (ParticleTrails.Makes(kind))
        {
            return Effects!.Trails.Start(kind, from, facing, to, owner, target, spell, flags, Effects.ViewCamera);
        }
        Effects!.StormMaking.Start(kind, from, to, owner, target, spell, attach);
        return -1;
    }

    /// <inheritdoc/>
    // orig: EFX_Init_ (particle.c); C# (ParticleTrails.ClearMark)
    public void ClearTrailMark(int slot) => Effects!.Trails.ClearMark(slot);

    /// <inheritdoc/>
    /// <remarks>Single play: the player is always in the level.</remarks>
    public bool LocalPlayerHere() => true;

    /// <inheritdoc/>
    /// <remarks>Single play: no other player to tell.</remarks>
    public void TellOthers(int kind, Vec3 from, Mat3 facing, Vec3 to, int owner, int target, int spell, short flags)
    {
    }

    /// <inheritdoc/>
    // orig: ExplosionRing_New_ (spelleff.c); C# (StormMaking.NewRing)
    public void Ring(int kind, Vec3 at, float radius, float speed) => Effects!.StormMaking.NewRing(kind, at, radius, speed);

    // ---- the storm records' seams ----

    /// <inheritdoc/>
    public ILevelAreas Areas => level;

    /// <inheritdoc/>
    // orig: CameraHit_ (collide.c); C# (StraightLine.Hit, sliding, hull 0), as FireBomb_Bouncing_ calls it (ecx 1)
    public int LevelHitSliding(Vec3 from, ref Vec3 to) => slidingLine(from, ref to);

    /// <inheritdoc/>
    // orig: Terrain_AdjustBase_ (terrain.c); C# (TerrainTiles.AdjustBase)
    public Vec3 TerrainBase(Vec3 at, bool force)
    {
        level.Terrain?.AdjustBase(ref at, force);
        return at;
    }

    /// <inheritdoc/>
    // orig: SM_TreeWall_Collide_ (smcoll.c); C# (TerrainTiles.TreeWallHit)
    public bool TreeWall(Vec3 at) => TerrainTiles.TreeWallHit(level, level.Terrain, at);

    /// <inheritdoc/>
    /// <remarks>
    /// Outside every interior (its area and its rectangle) only the terrain's light, 2,048 far; in one, the interior's light (<c>Add_DynamicLight_</c> or
    /// <c>ptl_add_</c>, 128 far) and the objects' (<c>ptl_add_objlight_</c>, 4,096 far). The lists themselves are presentation's: the light is kept with its reaches.
    /// </remarks>
    // orig: SpellEff_AddDynamicLight_ (spelleff.c); InBSPArea_, then InBSPBounds_; strength 5.0 in every list
    // C: an interior whose BSPFILE +0x12BBD8 is set also adds the terrain's light: the loader drops that word (0 in the walk's levels), so it is not added here
    public void Light(Vec3 at)
    {
        if (_lights.Count < MostLights)
        {
            var outdoors = level.AreaAt(at) == -1 && level.AreaBoundsAt(at) == -1;
            _lights.Add(outdoors ? new EffectLight(at, 0f, TerrainLightReach) : new EffectLight(at, ObjectLightReach, InteriorLightReach));
        }
    }

    // orig: SpellEff_AddDynamicLight_ (spelleff.c); the reaches it passes
    // C: terlight_add_ 2048.0, Add_DynamicLight_ and ptl_add_ 128.0, ptl_add_objlight_ 4096.0
    private const float TerrainLightReach = 2048f, InteriorLightReach = 128f, ObjectLightReach = 4096f;

    /// <summary>This frame's effect lights: every lit effect, trail and ball, as the rules lit them since <see cref="ClearLights"/>.</summary>
    public IReadOnlyList<EffectLight> Lights => _lights;

    /// <summary>Forgets the lights: the frame's effects step starts with none, as the original's light lists are emptied each frame.</summary>
    // new: the original's lists are cleared where the frame is drawn; the walk keeps one list
    public void ClearLights() => _lights.Clear();

    /// <inheritdoc/>
    /// <remarks>Presentation's: the ticks are counted (<see cref="StormTicks"/>); the scene turns them into the five objects' frames and texture phases.</remarks>
    // orig: StormSpell_Animate_ (spelleff.c); g_EFX_Frame_Count steps of each object a frame, no random number
    public void AnimateStormModels() => StormTicks += Effects?.Table.FrameCount ?? 0;

    /// <summary>The named models' animated textures' frame counts (as the bodies' phases take them).</summary>
    public IReadOnlyDictionary<EffectModelKind, IReadOnlyList<int>> TextureFrames { get; } = modelFrames.ToDictionary(p => p.Key, p => p.Value.TextureFrames);

    /// <summary>The effect ticks (<c>g_EFX_Frame_Count</c>) the storms' five drawing objects have been stepped by since the walk began.</summary>
    public long StormTicks { get; private set; }

    /// <inheritdoc/>
    // orig: GraphObj_ValidAttach_ (graphobj.c); C# (ModelAttachments.Has), the same test FireBreath_ReCalcEndPoints_ makes inline
    public bool HasAttach(int creature, int part) =>
        world.CreatureObjects.TryGetValue(creature, out var body) && body.Attachments?.Has(part) == true;

    /// <inheritdoc/>
    // orig: GraphObj_CalcAttachBase_ (graphobj.c); C# (ModelAttachments.PointOf)
    public void AttachPoint(int creature, int part, ref Vec3 at)
    {
        var body = world.CreatureObjects[creature];
        at = body.Attachments!.PointOf(body, part);
    }
}

/// <summary>An effect's light as the original adds it to its lists: its place, how far it lights the objects (0: not at all) and the level's surfaces.</summary>
/// <param name="At">Its place.</param>
/// <param name="ObjectReach">The objects' list's reach (<c>ptl_add_objlight_</c>), 0 when it is not added there.</param>
/// <param name="WorldReach">The terrain's (<c>terlight_add_</c>) or the interior's (<c>Add_DynamicLight_</c>, <c>ptl_add_</c>) reach.</param>
// orig: SpellEff_AddDynamicLight_ (spelleff.c)
public readonly record struct EffectLight(Vec3 At, float ObjectReach, float WorldReach);
