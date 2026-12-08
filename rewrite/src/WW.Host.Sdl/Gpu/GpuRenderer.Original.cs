namespace WW.Host.Sdl.Gpu;

// The original's drawing of the spells' effects, the creatures' animated textures and the books' view, and its loads and frees of the level's objects and
// models: the product's renderer draws and loads these its own way (checked in the original: none changes a rule's state)
// orig: DrawTransAnim_, UNProjectVert3_, drawSpriteAnim_ (spelleff.c): the renderer's own effects
// orig: matrixFromVectors_, drawSprite_, drawSpriteRotated_, DeInitPlasma_ (spelleff.c): the renderer's own effects
// orig: Bubbles_Load_, Bubbles_Free_, Bubbles_Draw_, Fireball_Load_ (spelleff.c): the renderer's own effects
// orig: Fireball_Free_, Fireball_Create_, Fireball_Destroy_ (spelleff.c): the renderer's own effects
// orig: Fireball_Animate_, DrainLife_Free_, Lightning_DrawSegment_ (spelleff.c): the renderer's own effects
// orig: MMissile_Load_, MMissile_Free_, MMissile_Draw_, Burn_Load_ (spelleff.c): the renderer's own effects
// orig: Burn_Free_, Burn_Draw_, Firebird_Load_, Firebird_Free_ (spelleff.c): the renderer's own effects
// orig: LightBeam_Load_, LightBeam_Free_, Zap_Free_, Fist_Load_ (spelleff.c): the renderer's own effects
// orig: Fist_Free_, Fist_Draw_, Skull_Load_, Skull_Free_ (spelleff.c): the renderer's own effects
// orig: Skull_Draw_, CSphere_Load_, CSphere_Free_, Sparkball_Load_ (spelleff.c): the renderer's own effects
// orig: Sparkball_Free_, Spikeball_Free_, Spikeball_Draw_ (spelleff.c): the renderer's own effects
// orig: FL_Explosion_Draw_, FB_Explosion_Draw_, Star_Explosion_Free_ (spelleff.c): the renderer's own effects
// orig: Star_Explosion_Draw_, ER_Explosion_Draw_, PCylinder_Load_ (spelleff.c): the renderer's own effects
// orig: PCylinder_Free_, PCylinder_Draw_, BlessCross_Load_ (spelleff.c): the renderer's own effects
// orig: BlessCross_Free_, BlessCross_Draw_, BCircle_Load_, BCircle_Free_ (spelleff.c): the renderer's own effects
// orig: BCircle_Draw_, PCollapse_Load_, PCollapse_Free_, PCollapse_Draw_ (spelleff.c): the renderer's own effects
// orig: Eyeball_Load_, Eyeball_Free_, Eyeball_Draw_, Light_Free_ (spelleff.c): the renderer's own effects
// orig: Butflow_Free_, Butflow_Draw_, Vortex_Load_, Vortex_Free_ (spelleff.c): the renderer's own effects
// orig: Vortex_Draw_, Gaze_Free_, Vomit_Draw_, Scream_Load_ (spelleff.c): the renderer's own effects
// orig: Scream_Free_, Breath_Free_, Flare_Draw_, FireWall_Free_ (spelleff.c): the renderer's own effects
// orig: FireWall_InitItemLists_, Blood_Free_, Blood_Draw_, Dispell_Free_ (spelleff.c): the renderer's own effects
// orig: Dispell_Draw_, Nuke_Load_, Nuke_Free_, Nuke_Draw_ (spelleff.c): the renderer's own effects
// orig: Portal_Free_, Portal_Draw_, StormSpell_Init_, StormSpell_Free_ (spelleff.c): the renderer's own effects
// orig: StormSpell_Animate_, StormSpell_Draw_ (spelleff.c): the renderer's own effects
// orig: IceStorm_ExpDraw_, BloodBath_ExpDraw_, MagicShield_Free_ (spelleff.c): the renderer's own effects
// orig: TMaster_Load_, TMaster_Free_, Pixie_Draw_, Exploding_Model_Load_ (spelleff.c): the renderer's own effects
// orig: Exploding_Model_Free_, ExplodingModel_Draw_, Blind_Draw_ (spelleff.c): the renderer's own effects
// orig: ParticleCloud_Draw_, GasBall_Draw_, Freeze_Draw_, FireDrop_Draw_ (spelleff.c): the renderer's own effects
// orig: SpellEff_AddDynamicLight_ (spelleff.c): the renderer's own effects
// orig: UpdateMonAnt_, RemoveMonAnt_, InitMonAnt_ (monant.c): the renderer's own animated textures
// orig: FreeTerrainObjects_, LoadShipWheelAttachObject_, LoadAllBspObjects_ (scenload.c): the loader's own
// orig: InitWorldObjects_ (scenload.c): the loader's own
// orig: FreeRotObject_ (rotobj.c): the loader's own
// orig: DoneSpokeTraps_ (traps.c): the loader's own
// orig: InitWVCamera_, UpdateWVWindow_ (pccreate.c): the renderer's own view of the world in the books
internal sealed unsafe partial class GpuRenderer;
