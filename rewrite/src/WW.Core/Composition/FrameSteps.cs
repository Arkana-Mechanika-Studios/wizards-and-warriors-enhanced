using WW.Core.Creatures;
using WW.Core.Frame;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>
/// The world frame's steps that are not the frame's own (<see cref="ISimulationSeams"/>): most hand on to the ported system the world wires in (the
/// encounters, the fauna, the spells, the fight, the missiles, the NPCs, the events, the rest, the queues, the sky, the sounds); a step whose system is not ported
/// yet does nothing, and its member says so with a stand-in label naming the original function. the project's design notes lists
/// what each of those gets wrong.
/// </summary>
// new: the steps D6ProcessSpoke_ (d6spoke.c) calls that the frame itself does not own, per member a forward to the ported system or a stand-in
public sealed class FrameSteps(WalkWorld w, ObjectWorld world, TerrainRegistry registry) : ISimulationSeams
{
    /// <inheritdoc />
    public void Reached(FrameStep step)
    {
    }

    private int _encounterTarget;

    /// <inheritdoc />
    // orig: D6ProcessSystem_ (d6spoke.c): gGenEncTime = gGenEncNextRoll while the fight ramps
    public void HoldEncounterTimer()
    {
        var state = w.EncounterState;
        state.Time = state.NextRoll;
    }

    /// <inheritdoc />
    // orig: FindATarget_ (genenc.c): the ported PartyTargets through the events (the original draws here); none without events
    public void FindEncounterTarget(int member) => _encounterTarget = w.Events?.FindATarget(member) ?? member;

    /// <inheritdoc />
    // orig: RollForRandomEncounter_ (genenc.c); C# (RandomEncounters.Roll)
    public void RollRandomEncounter() => w.Encounters.Roll(_encounterTarget, force: false, w.EncounterFacts());

    /// <inheritdoc />
    // orig: CheckFauna_ (genenc.c); C# (Fauna.Check, through Fauna)
    public void CheckFauna(int member) => w.Fauna.Check(member, new Encounters.FaunaFrame(w.FrameMs, w.Spoke, (int)w.Simulation.Clock.Hhmm, w.OwnsTheWorld));

    /// <inheritdoc />
    // orig: HandlePropPhysics_ (wcoll.c); C# (LooseObjects.Props)
    public void PropPhysics() => w.Loose.Props();

    /// <inheritdoc />
    // orig: HandleItemPhysics_ (wcoll.c); C# (LooseObjects.Items)
    public void ItemPhysics() => w.Loose.Items();

    /// <inheritdoc />
    // orig: CheckSpellAccum_ (combat.c); C# (SpellAccumulation.Run)
    public void SpellAccumulation() => w.Effects.Accumulation.Run(w.FrameMs, w.Spoke);

    /// <inheritdoc />
    // orig: MonsterUpdate_ (monster.c); C# (MovementSounds.CartFrame): the cart's rolling sound changed, started or stopped
    public void CartSound() => w.MoveSound.CartFrame();

    /// <inheritdoc />
    // orig: GetPartyMarchOrder_ (monster.c); C# (MarchOrder.Update; FindATarget_ re-rolls by it)
    public void MarchOrder() => w.MarchOrder.Update(world.Party);

    /// <inheritdoc />
    // orig: UpdateMonAnt_ (monant.c); advance the loaded creature textures on the world timer
    public void MonsterAntagonism() => world.MonsterTextures.Tick(w.FrameMs);

    /// <inheritdoc />
    // orig: AwardExp_ (monster.c); C# (Experience.Award: an NPC's GIVEEXP and the kills' shares are paid here)
    public void AwardExperience() => w.Items.Experience.Award();

    /// <inheritdoc />
    // orig: MonsterUpdate_ (monster.c);: C# (GameTime.Run)
    public void RampClock(bool ramping) =>
        w.Time.Run(ramping, w.FrameMs, world.Party, slot => w.Party[slot]?.FightJumpState ?? 0, w.TurnOrder, w.Steered);

    /// <inheritdoc />
    /// <remarks>The NPCs' farewells (WalkNpcTalk.Farewells: NpcReach's C#).</remarks>
    public void CheckNpcBye() => w.Npcs.Farewells();

    /// <inheritdoc />
    // orig: RestUp_ (d6spoke.c); C# (PartyRest.Run: its forgetting draws 160 numbers every second game minute)
    public void RestUp() => w.PartyRest.Run(w.FrameMs, w.Simulation.Clock.Speed, w.OwnsTheWorld, w.Simulation.Ramping, world.Party, WalkWorld.LocalPlayer);

    /// <inheritdoc />
    /// <remarks>The NPCs' scripts (WalkNpcTalk.Frame: NPCCodeLoop_'s C# for each NPC).</remarks>
    public void NpcUpdate() => w.Npcs.Frame(w.FrameMs);

    /// <inheritdoc />
    // orig: CheckEvents_ (events.c); C# (WalkEvents.Frame), where the save has events
    public void CheckEvents() => w.Events?.Frame(w.FrameMs, w.Simulation.UpdateFrequency, w.Simulation.Clock.Hhmm);

    /// <inheritdoc />
    /// <remarks>Nothing, as in the original: its info bar queue (gQueueMsgN, gQueueMsg) is never filled. No instruction outside textmsg.c touches the
    /// queue, its only pusher <c>QueueCombatMsg_</c> hands the line to the dialog queue (<c>QueueDialogMsgString_</c>, CheckDialogQueue below), and
    /// gScribeFlag, set only by <c>ScribeMessage_</c> under this queue, is cleared by <c>InitStuff_</c> and <c>InitSpoke_</c>; so every frame takes the
    /// function's first test (gQueueMsgN 0) and its last (gScribeFlag 0) and changes nothing.</remarks>
    // orig: CheckTextQueue_ (textmsg.c); tests: WW.FunctionTests TextQueueAdapters (the states the game reaches)
    public void CheckTextQueue()
    {
    }

    /// <inheritdoc />
    /// <remarks>Nothing, as in the original: its narration queue (gQuTxtMsgN, gQuTextMsg) is never filled. No instruction outside textmsg.c touches it
    /// and its only pusher <c>QueueTextMsg_</c> hands the message to the dialog queue (<c>QueueDialogMsgText_</c>, CheckDialogQueue below), so every
    /// frame returns at the function's first test (gQuTxtMsgN 0).</remarks>
    // orig: CheckTextQuTxt_ (textmsg.c); tests: WW.FunctionTests TextQueueAdapters (the states the game reaches)
    public void CheckTextQuestQueue()
    {
    }

    /// <inheritdoc />
    // orig: CheckDialogQueue_ (dialog.c); C# (WalkMessages.Frame), none where the game's texts are missing
    // C: each machine runs its own window's queue: in a session every player's, its front in place (WalkWorld.OnEachMachine)
    public void CheckDialogQueue() => w.OnEachMachine(() => w.Messages?.Frame(w.FrameMs));

    /// <inheritdoc />
    // orig: CheckSFXQueue_ (soundefx.c); the speech queue (SpeechQueue.Check) after the driver's time passed; it is the only sound the function makes
    // C: the CD music's pause while a line speaks (gRestartCDROMTime) needs the music and the speech on one drive: never on this install
    public void CheckSoundQueue()
    {
        w.SpeechDriver.Advance(w.FrameMs);
        w.Speech.Check();
    }

    /// <inheritdoc />
    // orig: ATQCheck_ (atqlist.c); C# (Fight.CheckQueue: the entries whose animation has reached its frame fire)
    public void AttackQueue() => w.Fight.CheckQueue();

    /// <inheritdoc />
    // orig: CheckATQAnimObjects_ (atqlist.c); C# (AttackQueue.StepSceneAnimations)
    public void AttackQueueObjects() => w.Fight.Queue.StepSceneAnimations(w.FrameMs, (int)w.Simulation.UpdateFrequency);

    /// <inheritdoc />
    // orig: Missile_Update_ (missile.c); C# (MissileFlight.Update)
    public void Missiles() => w.Deeds.Launcher!.Flight.Update(w.FrameMs);

    /// <inheritdoc />
    // orig: PurgeGenEncSlots_ (genenc.c); C# (CreaturePurges.PurgeEncounters: the encounters' and the summons' slots)
    public void PurgeEncounters(int count) => w.Purges.PurgeEncounters(count, w.FrameMs);

    /// <inheritdoc />
    // orig: PurgeWorldItemList_ (treasure.c); C# (WorldItems.Purge)
    public void PurgeWorldItems(int count) => w.Items.World.Purge(count, w.Steered);

    /// <inheritdoc />
    // orig: Audio__Update_ (audioc.c); C# (WorldSounds.Listen), heard from the main view's camera
    public void SoundListener(FrameView view)
    {
        if (view.IsMain)
        {
            w.Sounds.Listen(view.Camera.Position, view.Camera.Orientation, w.FrameMs);
        }
    }

    /// <summary>The sky's and the fog's colours (the ported sky).</summary>
    public Atmosphere.Sky Sky { get; } = new();

    /// <inheritdoc />
    // orig: ResetTheSky_ (d6spoke.c); C# (Sky.Reset)
    public int ResetSky(int area)
    {
        return Sky.Reset(area, w.Simulation.Underwater, w.Simulation.SkyType, w.Simulation.Clock.Hhmm);
    }

    /// <summary>The bell tolls: a stroke when more than 1,500 ms have passed since the last, and the strokes still to sound.</summary>
    // orig: TollTheBell_ (d6spoke.c); C# (WorldSounds.Toll), counted by the game's time in place of MMClockTicks_
    public int TollBell(int tolls)
    {
        var last = w.Simulation.LastTollTime;
        var left = w.Sounds.Toll(tolls, ref last, w.Sounds.BellClock);
        w.Simulation.LastTollTime = last;
        return left;
    }

    /// <inheritdoc />
    // orig: SkyUpdate_ (d6spoke.c) the outdoor colours; C# (Sky.UpdateOutdoors)
    public void OutdoorSkyColors() => Sky.UpdateOutdoors(w.Simulation.Clock.Hhmm);

    /// <inheritdoc />
    // orig: RPal__Update_ (rpal.c); C# (Sky.UpdatePalettes)
    public void CyclePalette() => Sky.UpdatePalettes();

    /// <summary>
    /// The object follows its creature: unless it left the grid, at its creature's place, plus the depth of one held under ground, turned to its heading, its matrix
    /// rebuilt from its angles (the attach points turn with it), then moved and turned by the frame it shows (the animation's root motion; a walking creature
    /// keeps its forward move out, its walk moves it).
    /// </summary>
    // orig: SetMonsterGraphObject_ (monster.c); steps 1 to 4, and its GraphObj_UpdateMatrix_ (graphobj.c) call (C#: MissileBody.Turn)
    // C: its swim tilt (members, _PCSwimRot) runs only when _g_SwimRot_ENABLE is set; the image holds 0 and no instruction writes it (its two reads are
    // C: this function's and BreathUnderwater_'s), so it never runs and is left out
    public void SyncCreatureObject(int creature)
    {
        var body = world.CreatureObjects[creature];
        var c = body.Creature!;
        if ((c.AiFlags & CreatureFlags.Gone) != 0)
        {
            return;
        }
        body.Position = (c.AiFlags & CreatureFlags.HasPositionOffset) != 0 ? c.Position with { Y = (float)((double)c.Position.Y + c.ShadowOffset) } : c.Position;
        // C: a body with a turning object (+0xA0) has its pitch and roll zeroed: a ship's rocking is the drawing's (DrawnTurning), each frame afresh
        var level = body.Turning is not null;
        new Missiles.MissileBody(body).Turn(level ? 0f : body.Pitch, c.Angles.Y, level ? 0f : body.Roll, TrigTables.Game);
        ModelFrameMotion.Follow(body, c, TrigTables.Game);
        registry.Move(body, c.Position);
    }

    /// <inheritdoc />
    // orig: HandleSpellEFX_ (efx.c); C# (WalkEffects.Run)
    public void SpellEffects() => w.Effects.Run(w.FrameMs, w.FrameSeconds);

    /// <inheritdoc />
    // orig: HandleParticleEffects_ (particle.c); C# (ParticleTrails.Run, then Bursts.Run); EFX_Camera is the view's camera from here on
    public void ParticleEffects(FrameView view)
    {
        w.Effects.ViewCamera = view.Camera;
        w.Effects.Trails.Run(w.FrameThrottle);
        w.Effects.Bursts.Run(w.FrameMs);
    }

    /// <inheritdoc />
    // orig: Terrain_Draw_ (terrain.c); C# (DrawnTurning.Run: the turning objects' drawing as the rules see it)
    public void TurningObjectsDrawn(FrameView view) => DrawnTurning.Run(w.TurningObjects, view.Camera.Position);

    /// <inheritdoc />
    // orig: DrawParticleEffects_ (particle.c); C# (ParticleTrails.DrawAll: the trails' drawing as the rules see it)
    public void ParticleEffectsDrawn(FrameView view) => w.Effects.Trails.DrawAll(view.Camera);

    /// <inheritdoc />
    // orig: StormSpell_Handle_ (spelleff.c); C# (StormFrame.Run: storms, breaths, clouds, bombs, balls, rings)
    public void StormSpells() => w.Effects.Storms.Run();

    /// <inheritdoc />
    // orig: jp_ProcessEmitters_ (jhp_part.c); C# (EmitterSystem.Process: the spells' and the props')
    public void Emitters() => w.Effects.Emitters.Process(w.FrameSeconds);

    /// <inheritdoc />
    // orig: DrawSpellEFX_ (efx.c); C# (DrawnEffects.Run: the effects' drawing as the rules see it, for a view)
    public void SpellEffectsDrawn(FrameView view) =>
        w.Effects.Drawn.Run(new SpellAnimation.EffectView(view.Camera.Position, view.Camera.Orientation, w.CameraMan, w.OwnCamera));

    /// <inheritdoc />
    /// <remarks>In play the input's pick is the one the frame's target test sees; only a recording of the software path hands another.</remarks>
    public uint PickAtCheckTarget(uint inputPick) => inputPick;

    /// <inheritdoc />
    // orig: HandleWeather_ (atmos.c), RainDraw_ (rain.c); C# (Weather.Step, then Rain.Draw on the main view, gCamera)
    public void Weather()
    {
        var weather = w.Weather;
        var frame = new Atmosphere.WeatherFrame(w.FrameMs, w.FrameSeconds, w.Simulation.Clock.Speed, w.Simulation.Underwater, w.Simulation.CameraArea);
        var call = weather.Step(frame, w.Random);
        weather.Rain.Draw(call, w.Camera, w.FrameSeconds, Sky.SkyColorPercent, w.Random, w.EffectPool.CrtRandom);
    }

    /// <inheritdoc />
    // orig: D6ProcessAutomap_ (d6spoke.c); C# (LevelAutomap.Update: the view's heading, the member's place on the ground), where the level has a map
    // the wizard eye's radar view it draws after is not ported (no spell sets it)
    public void Automap(int member) => w.Automap?.Update(X87.Chop(w.Camera.Angles.Y), w.Ground.AdjustBase(w.Creatures[member].Position, 0f));

    /// <inheritdoc />
    // orig: CheckNpcMsgQueue_ (npc.c); C# (NpcMessages.Check), called at D6ProcessSpoke_'s end (after the dialog queue: a message picked here
    // starts in the next frame's CheckDialogQueue_)
    public void NpcMessageQueue() => w.OnEachMachine(w.Npcs.Messages.Check);

    /// <inheritdoc />
    // orig: PlayAmbients_ (d6spoke.c); C# (WorldSounds.Ambients)
    public void Ambients() =>
        w.Sounds.Ambients(new Sound.AmbientFrame(w.FrameMs, Sky.AmbientSound, w.Spoke, w.Simulation.CameraArea != -1, w.Camera.Position), w.Simulation.Underwater);
}
