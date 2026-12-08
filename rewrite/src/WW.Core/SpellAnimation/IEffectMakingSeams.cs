using WW.Core.Physics;

namespace WW.Core.SpellAnimation;

/// <summary>
/// What making an effect calls and does not own: the graphic objects and polygon models it draws with (their creation and orientation), the bubble sets and
/// plasma bitmaps, the network, the kinds that are not effect records (particle trails, storm records, emitters, chain lightning), and the explosions' rings.
/// </summary>
// new: the boundary of EFX_Init_ (particle.c), Effect_Create_ and StartSpellEFX_
public interface IEffectMakingSeams
{
    /// <summary>A graphic object of a named model (at its default frame); the effect then places it.</summary>
    // orig: GraphObj_Create_ (graphobj.c) seam: the models
    WorldObject CreateBody(EffectModelKind model);

    /// <summary>A named model's first frame (its word +0x82).</summary>
    // orig: Effect_Create_ (spelleff.c); its reads of the models' frame words, seam: the models
    int ModelFirstFrame(EffectModelKind model);

    /// <summary>A named model's last frame (its word +0x84).</summary>
    // orig: Effect_Create_ (spelleff.c); its read for kind 50, seam: the models
    int ModelLastFrame(EffectModelKind model);

    /// <summary>A particle emitter at a place: its handle.</summary>
    // orig: jp_CreateEmitter_ (jhp_part.c) seam; C# (EmitterSystem.Create)
    int Emit(Particles.EmitterStart start, Vec3 at);

    /// <summary>A polygon model of a named model, with the effect cache's animated set and a size.</summary>
    // orig: PModel_Create_ (pmodel.c) and FXC_GetItemData_ (efxcache.c) seams: the models
    EffectModel CreateModel(EffectModelKind model, int item, float size);

    /// <summary>A graphic object or polygon model is turned to face from one point to another, or set <paramref name="upright"/> (the points are not read).</summary>
    // orig: matrixFromVectors_ (spelleff.c), Identity_ (mathlib.c) seams: the drawing's matrix
    void Face(WorldObject? body, EffectModel? model, Vec3 from, Vec3 to, bool upright = false);

    /// <summary>The vortex's graphic object is drawn see-through (level 8).</summary>
    // orig: GraphObj_SetTL_ (graphobj.c) seam: presentation
    void SeeThrough(WorldObject body, int level);

    /// <summary>The burning hoop's animation starts over.</summary>
    // orig: Effect_Create_ (spelleff.c); its write into _burnHoop's animation, seam: the models
    void RestartBurnHoop();

    /// <summary>A set of bubbles rises from a place: its number, or -1.</summary>
    // orig: BubbleSet_Create_ (spelleff.c); C# (BubbleEffects.Create), a seam here so that EFX_Init_ is tested alone
    int CreateBubbles(Vec3 at);

    /// <summary>A plasma bitmap of a kind, rise, spread and time: its number, or -1.</summary>
    // orig: CreatePlasmaBitmap_ (spelleff.c); C# (PlasmaEffects.Create), a seam here so that EFX_Init_ is tested alone
    int CreatePlasma(PlasmaKind kind, float rise, int spread, int timeMs);

    /// <summary>Chain lightning starts (kind 46: a bolt and its forks); <c>EFX_Init_</c> then answers -1.</summary>
    // orig: init_chain_lightning_ (particle.c); C# (ChainLightning.Start), a seam here so that EFX_Init_ is tested alone
    void ChainLightning(Vec3 from, Vec3 to, int owner, int target, int spell, short flags);

    /// <summary>
    /// An effect of a kind that is not an effect record (a particle trail, a storm record, an emitter): its slot or -1. <paramref name="attach"/> is the caster's
    /// attach point it starts from (-1 none), which the breaths, bombs and balls keep; a trail flies along <paramref name="facing"/>'s third row.
    /// </summary>
    // orig: EFX_Init_ (particle.c); its branches for those kinds, seams (the storm records: C#, StormMaking.Start; the trails: ParticleTrails.Start)
    int StartOther(int kind, Vec3 from, Mat3 facing, Vec3 to, int owner, int target, int spell, short flags, int attach);

    /// <summary>A burst of particles of a kind at a place (lightning of kind 70 starts with one).</summary>
    // orig: CreateEmitter_ (particle.c) seam: particles (presentation)
    void Burst(int kind, Vec3 at);

    /// <summary>The particle trail with the effect's slot number loses its mark (+0x0C).</summary>
    // orig: EFX_Init_ (particle.c); its write into _g_particleTrail for lightning, seam: the trails (ParticleTrails.ClearMark)
    void ClearTrailMark(int slot);

    /// <summary>Whether the local player is in the level (only then does a told effect start here).</summary>
    // orig: ProcMsgEFX_ (network.c); its PlayerIndex_ and _gPlayerLoc test, seam: the network's players
    bool LocalPlayerHere();

    /// <summary>An effect is told to the other players (a network game with more than one).</summary>
    // orig: NetMsg_EFX_ (network.c); its Network_Send_ call, seam: the network
    void TellOthers(int kind, Vec3 from, Mat3 facing, Vec3 to, int owner, int target, int spell, short flags);

    /// <summary>An explosion's ring.</summary>
    // orig: ExplosionRing_New_ (spelleff.c); C# (StormMaking.NewRing), a seam here so that its callers are tested alone
    void Ring(int kind, Vec3 at, float radius, float speed);
}
