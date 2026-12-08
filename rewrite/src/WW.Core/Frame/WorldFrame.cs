using WW.Core.Camera;
using WW.Core.Physics;

namespace WW.Core.Frame;

/// <summary>Who this machine is in a network game; single play is the default and keeps every branch the original gives the host.</summary>
/// <param name="MultiPlayer"><c>gMultiPlayer</c>.</param>
/// <param name="Controller"><c>gController</c>.</param>
// orig: _gMultiPlayer, _gController; the flags the frame's branches test
public readonly record struct NetRole(bool MultiPlayer, bool Controller)
{
    /// <summary>This machine runs the rules: <c>!gMultiPlayer || gController</c>.</summary>
    public bool Authority => !MultiPlayer || Controller;

    /// <summary>This machine keeps the world's time: the test of <c>CheckW95Msg_</c>, the same as <see cref="Authority"/>.</summary>
    public bool KeepsTime => Authority;
}

/// <summary>What the world frame takes from outside. Core's own record: the pump makes it from the host's <c>FrameInput</c>, which Core may not name.</summary>
/// <param name="FrameMs">The frame's whole milliseconds (<c>g_frameMS</c>), an input as section 2.4 of the study asks.</param>
/// <param name="FrameSeconds">The frame's seconds (<c>g_sysframetime</c>).</param>
/// <param name="Pick">The object under the cursor (<c>gTargetId</c>), one frame old on the hardware path.</param>
/// <param name="Steered">The party member the player steers (<c>gPCaop</c>).</param>
/// <param name="Net">The network role.</param>
/// <param name="SoundsOff"><c>gQuietFlag &amp; 2</c>: the sound listener is not told.</param>
// new: the world's part of WW.HostApi.FrameInput (stateful-chain.md, fourteenth round)
public readonly record struct WorldFrameInput(int FrameMs, float FrameSeconds, uint Pick, int Steered, NetRole Net, bool SoundsOff);

/// <summary>Which view a world frame is for.</summary>
/// <param name="Camera">The camera: the main view's, or the status screen's.</param>
/// <param name="Member">The member the frame is run for.</param>
/// <param name="IsMain">The main view: <c>D6ProcessSpoke_</c>; otherwise its status-screen twin, which leaves out the NPC message queue.</param>
// orig: D6ProcessSpoke_ (d6spoke.c), D6PCStatusProcessSpoke_ (d6spoke.c); their differences
public readonly record struct FrameView(CameraState Camera, int Member, bool IsMain);

/// <summary>What a frame leaves for Presentation and for the frame after it.</summary>
/// <param name="CameraArea">The interior the camera is in, or -1 outdoors (<c>gBspLevelNum</c>).</param>
/// <param name="Underwater"><c>gUnderwater</c>.</param>
/// <param name="WavePhase"><c>gWavePhase</c>.</param>
/// <param name="SkyType">Which sky the frame has: 0 outdoors, 1 inside, 2 under water (<c>gSkyType</c>).</param>
/// <param name="Tolls">The bell's strokes still to sound (<c>gNumTolls</c>).</param>
/// <param name="Target">The target after the frame's stickiness (<c>gTargetId</c>).</param>
// new: the frame split's output (level3-architecture.md section 2.3); drawing and hosts read this, never the rules' fields
public readonly record struct WorldFramePublished(int CameraArea, bool Underwater, int WavePhase, int SkyType, int Tolls, uint Target);

/// <summary>What the frame reads of the level.</summary>
// new: the level's queries as the world frame asks them
public interface IFrameLevel
{
    /// <summary>The interior by the camera's tile: the frame's <c>gBspLevelNum</c>.</summary>
    // orig: InBSPOnly_ (collisio.c); C#
    int InteriorOnly(Vec3 position);

    /// <summary>The interior that holds a point, or -1.</summary>
    // orig: InBSPArea_ (bsp_phys.c); C#
    int AreaAt(Vec3 position);

    /// <summary>The contents of an interior's leaf at a world point.</summary>
    // orig: bsp_getleafcontents_ (bspfile.c); C#
    int LeafContents(int area, Vec3 point);

    /// <summary>The interior's file is held in the stream (BSPFILE +0x12BBD8).</summary>
    // orig: Terrain_Update_ (terrain.c); what it reads of the BSP
    bool AreaStreamed(int area);

    /// <summary>Whether a point is under the outdoor water at a wave phase.</summary>
    // orig: Terrain_IsUnderwater_ (terrain.c); C#
    bool IsUnderTerrainWater(Vec3 point, int wavePhase);
}

/// <summary>The steps of the frame that have no seam of their own.</summary>
// new: names for ISimulationSeams.Reached
public enum FrameStep
{
    /// <summary><c>MonsterUpdate_</c> begins.</summary>
    Creatures,
    /// <summary><c>InBSPOnly_</c> for the camera.</summary>
    Area,
    /// <summary><c>Terrain_Update_</c>.</summary>
    TerrainState,
    /// <summary><c>SkyUpdate_</c>.</summary>
    Sky,
}

/// <summary>The chains that are C#: the frame decides who and when; what a creature's turn computes before its walking is not ported, so it stays behind these calls.</summary>
// new: the frame's calls of the ported chains
public interface ISimulationChains
{
    /// <summary>Party members who lead a row follow the steered member, or stand.</summary>
    // orig: PartyFollow_ (monster.c); C# (CreatureDecisions.Follow)
    void PartyFollow();

    /// <summary>The party's steering for the member the player steers.</summary>
    // orig: D6ProcessMoveIO_ (d6spoke.c); C#
    void Steer(int member);

    /// <summary>One creature's turn.</summary>
    // orig: MonsterUpdateMON_ (monster.c); C# 20 and 24 (CreatureTurn), the fight a seam
    void CreatureTurn(int creature, int ticks);

    /// <summary>One party member's turn.</summary>
    // orig: MonsterUpdatePC_ (monster.c); C# (the marching, the orders, the order walk) 18 and 19, the rest a seam
    void MemberTurn(int member, int ticks);

    /// <summary>The NPCs' clocks run down, before their scripts.</summary>
    // orig: NpcUpdate_ (npc.c); its first loop; C# (NpcTimers)
    void NpcTimers(int frameMs);

    /// <summary>The view of the frame; returns where the camera stands.</summary>
    // orig: PCToCam_ (d6spoke.c); C#
    Vec3 View(FrameView view);
}

/// <summary>The simulation still in the original: each a call the frame makes in its place, with what the original passes.</summary>
// new: the named seams of the world frame (stateful-chain.md, fourteenth round)
public interface ISimulationSeams
{
    /// <summary>A ported step of the frame is about to run: no work here, it lets the order of the frame be seen from outside.</summary>
    // new: the order oracle's and a tracer's view of the steps that have no seam of their own
    void Reached(FrameStep step);

    /// <summary>The fight ramp is on: the encounter timer stands (<c>gGenEncTime := gGenEncNextRoll</c>).</summary>
    // orig: D6ProcessSystem_ (d6spoke.c); seam: the encounter chain's timers
    void HoldEncounterTimer();

    /// <summary>The target search of the encounter code.</summary>
    // orig: FindATarget_ (genenc.c) seam
    void FindEncounterTarget(int member);

    /// <summary>Rolls for a random encounter.</summary>
    // orig: RollForRandomEncounter_ (genenc.c) seam
    void RollRandomEncounter();

    /// <summary>Wildlife.</summary>
    // orig: CheckFauna_ (genenc.c) seam
    void CheckFauna(int member);

    /// <summary>The props' physics.</summary>
    // orig: HandlePropPhysics_ (wcoll.c) seam
    void PropPhysics();

    /// <summary>The items' physics.</summary>
    // orig: HandleItemPhysics_ (wcoll.c) seam
    void ItemPhysics();

    /// <summary>Spell accumulation.</summary>
    // orig: CheckSpellAccum_ (spells.c) seam
    void SpellAccumulation();

    /// <summary>The looping cart sound.</summary>
    // orig: MonsterUpdate_ (monster.c); its cart block, presentation
    void CartSound();

    /// <summary>The party's banner leaders.</summary>
    // orig: GetPartyMarchOrder_ (monster.c) seam
    void MarchOrder();

    /// <summary>Advance the animated textures of registered creature bodies.</summary>
    // orig: UpdateMonAnt_ (monant.c)
    void MonsterAntagonism();

    /// <summary>Experience awarded for the frame.</summary>
    // orig: AwardExp_ (monster.c) seam
    void AwardExperience();

    /// <summary>How much game time passes: the fight's phase clocks. <paramref name="ramping"/> is <c>gMonstersRamping</c>.</summary>
    // orig: MonsterUpdate_ (monster.c); the fight's time; a seam (the fight is not ported)
    void RampClock(bool ramping);

    /// <summary>NPCs that have said goodbye.</summary>
    // orig: CheckNpcBye_ (monster.c) seam
    void CheckNpcBye();

    /// <summary>The ending of a rest, every frame.</summary>
    // orig: RestUp_ (d6spoke.c) seam
    void RestUp();

    /// <summary>The NPCs' scripts, and what they make of the party leaving.</summary>
    // orig: NpcUpdate_ (npc.c);, seam: the NPC interpreter
    void NpcUpdate();

    /// <summary>Events of the level.</summary>
    // orig: CheckEvents_ (events.c) seam
    void CheckEvents();

    /// <summary>The text queue.</summary>
    // orig: CheckTextQueue_ (textmsg.c) seam
    void CheckTextQueue();

    /// <summary>The text-quest queue.</summary>
    // orig: CheckTextQuTxt_ (textmsg.c) seam
    void CheckTextQuestQueue();

    /// <summary>The dialog queue.</summary>
    // orig: CheckDialogQueue_ (textmsg.c) seam
    void CheckDialogQueue();

    /// <summary>The sound queue.</summary>
    // orig: CheckSFXQueue_ (audio.c) seam
    void CheckSoundQueue();

    /// <summary>The attack queue.</summary>
    // orig: ATQCheck_ (atqlist.c) seam
    void AttackQueue();

    /// <summary>The attack queue's animated objects.</summary>
    // orig: CheckATQAnimObjects_ (atqlist.c) seam
    void AttackQueueObjects();

    /// <summary>Missiles.</summary>
    // orig: Missile_Update_ (missile.c) seam
    void Missiles();

    /// <summary>Removes finished encounter slots.</summary>
    // orig: PurgeGenEncSlots_ (genenc.c) seam
    void PurgeEncounters(int count);

    /// <summary>Removes finished world items.</summary>
    // orig: PurgeWorldItemList_ (treasure.c) seam
    void PurgeWorldItems(int count);

    /// <summary>The sound listener follows the camera.</summary>
    // orig: Audio__Update_ (audio.c) seam: presentation
    void SoundListener(FrameView view);

    /// <summary>The sky is set up afresh for the place; returns the sky type it set.</summary>
    // orig: ResetTheSky_ (d6spoke.c) seam: presentation; it writes gSkyType
    int ResetSky(int area);

    /// <summary>Sounds the bell; returns the strokes left.</summary>
    // orig: TollTheBell_ (d6spoke.c) seam: the sound
    int TollBell(int tolls);

    /// <summary>The outdoor sky's colours, fog and palettes from the clock.</summary>
    // orig: SkyUpdate_ (d6spoke.c); SetSkyColor_ and all that follows it to the palette, a seam: presentation
    void OutdoorSkyColors();

    /// <summary>The palette's cycling colours.</summary>
    // orig: RPal__Update_ (rpal.c) seam: presentation
    void CyclePalette();

    /// <summary>Copies a creature's place, angles and animation to its object and relinks it.</summary>
    // orig: SetMonsterGraphObject_ (monster.c) seam: the animation's root motion and the matrix
    void SyncCreatureObject(int creature);

    /// <summary>Spell effects' simulation.</summary>
    // orig: HandleSpellEFX_ (effects.c) seam
    void SpellEffects();

    /// <summary>Particle effects' simulation.</summary>
    // orig: HandleParticleEffects_ (effects.c) seam
    void ParticleEffects(FrameView view);

    /// <summary>Storm spells.</summary>
    // orig: StormSpell_Handle_ (effects.c) seam
    void StormSpells();

    /// <summary>Particle emitters.</summary>
    // orig: jp_ProcessEmitters_ (jp.c) seam
    void Emitters();

    /// <summary>The terrain's drawing: the part that writes the turning objects near the camera (a ship's rocking on its body), for this view.</summary>
    // orig: Terrain_Draw_ (terrain.c) seam
    void TurningObjectsDrawn(FrameView view);

    /// <summary>The particle trails' drawing: the part that frees a spent trail or draws the random, for this view.</summary>
    // orig: DrawParticleEffects_ (particle.c) seam
    void ParticleEffectsDrawn(FrameView view);

    /// <summary>The spell effects' drawing: the part of their draw halves that writes them or draws the random, for this view.</summary>
    // orig: DrawSpellEFX_ (efx.c) seam
    void SpellEffectsDrawn(FrameView view);

    /// <summary>The pick the frame's <c>CheckTarget_</c> sees: the input's in play; on the software path the drawing just before it wrote it, so the test hands the recorded value here.</summary>
    // new: the test's stand-in for the draw that writes gTargetId on the software path
    uint PickAtCheckTarget(uint inputPick);

    /// <summary>Weather: its simulation and drawing are one call.</summary>
    // orig: HandleWeather_ (atmos.c) seam
    void Weather();

    /// <summary>The level's map: the member's place and the view's heading uncover what it sees.</summary>
    // orig: D6ProcessAutomap_ (d6spoke.c) seam
    void Automap(int member);

    /// <summary>The NPC message queue; the main view only.</summary>
    // orig: CheckNpcMsgQueue_ (npc.c) seam
    void NpcMessageQueue();

    /// <summary>Ambient sounds.</summary>
    // orig: PlayAmbients_ (d6spoke.c) seam
    void Ambients();
}
