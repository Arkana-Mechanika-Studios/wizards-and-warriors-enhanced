using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Frame;

/// <summary>
/// One frame of the world's simulation, in the original's order, with nothing drawn and no host in sight (stateful-chain.md, fourteenth round). Everything not ported is a named seam; the frame's order
/// is the behaviour, so a test fails on any other. Modes and screens stay as flags and callers, as the original has them: the caller of a screen's loop calls <see cref="Step"/>, the movement loop calls
/// <see cref="MovementTurn"/>. The frame's seconds, the pick and who is steered are its input, never read from a host.
/// </summary>
// orig: D6ProcessSpoke_ (d6spoke.c), D6PCStatusProcessSpoke_ (d6spoke.c)
// the simulation order of both, as the original behaves; tests: WorldMoveOracleTests
public sealed class Simulation(ObjectWorld world, CreatureTable table, WorldClock clock, IFrameLevel level, ISimulationChains chains, ISimulationSeams seams) : Creatures.IMonsterTimers
{
    private const int CrushPeriodMs = 500;
    private const int FletchPeriodMs = 60000;
    private const int MostTicks = 4;
    private const int PurgeBatch = 4;
    private const short ActionIdleA = 8;
    private const short ActionIdleB = 9;
    private const short ActionNone = -1;
    private const sbyte NotTalking = -1;
    private const int NoMount = -1;
    private const int Outdoors = -1;
    private const int LeafWater = -3;
    private const int DrowningSpoke = 11;
    private const double WaveStepsPerSecond = 512.0;
    private const byte MoveFlagsKept = 0x3F;
    private const int TypeKeepsCursor = 0x12;
    private const int TargetKeepMs = 100;
    private const int PickSlotMask = 0xFFFF;
    private const int HoursOnTheBell = 12;
    private const int SkyOutdoors = 0, SkyInside = 1, SkyUnderwater = 2;

    /// <summary>The world's clock.</summary>
    public WorldClock Clock => clock;

    /// <summary>The fight ramp (<c>gMonstersRamping</c>).</summary>
    public bool Ramping { get; set; }

    /// <summary>The half-second tick (<c>gCrushFlag</c>).</summary>
    public bool CrushTick { get; private set; }

    /// <summary>Milliseconds to the next half-second tick (<c>gCrushTimer</c>).</summary>
    public int CrushTimer { get; set; }

    /// <summary>The minute tick for arrows (<c>gFletchArrowFlag</c>).</summary>
    public bool FletchTick { get; private set; }

    /// <summary>Milliseconds to the next minute tick (<c>gFletchArrowTimer</c>).</summary>
    public int FletchTimer { get; set; }

    /// <summary>The creatures' tick length in milliseconds (<c>gUPDFreq</c>).</summary>
    public int UpdateFrequency { get; set; } = 50;

    /// <summary>Milliseconds left over from the last tick (<c>gUPDTime</c>).</summary>
    public int UpdateRemainder { get; set; }

    /// <summary>The ticks of the frame's creature passes, at most 4 (a stall over 200 ms loses steps).</summary>
    public int Ticks { get; private set; }

    /// <summary>The interior the camera is in, or -1 (<c>gBspLevelNum</c>).</summary>
    public int CameraArea { get; private set; } = Outdoors;

    /// <summary>The camera is under water (<c>gUnderwater</c>).</summary>
    public bool Underwater { get; set; }

    /// <summary>The water's phase (<c>gWavePhase</c>).</summary>
    public int WavePhase { get; set; }

    /// <summary>The sky must be set up afresh (<c>gResetSkyFlag</c>).</summary>
    public bool ResetSkyFlag { get; set; }

    /// <summary>Which sky stands: <see cref="WorldFramePublished.SkyType"/> (<c>gSkyType</c>).</summary>
    public int SkyType { get; set; }

    /// <summary>The bell's strokes still to sound (<c>gNumTolls</c>).</summary>
    public int Tolls { get; set; }

    /// <summary>The level kind (<c>gSpokeNumber</c>): on one, an interior's own leaf is not the last word on water.</summary>
    public int Spoke { get; set; }

    /// <summary>When the bell last struck (<c>gLastTollTime</c>): cleared at each new hour, kept by the bell seam.</summary>
    public int LastTollTime { get; set; }

    /// <summary>The target held from the last frame (<c>gLastTargetId</c>).</summary>
    public uint LastTarget { get; set; }

    /// <summary>Milliseconds it stays held (<c>gLastTargetTimer</c>).</summary>
    public int LastTargetTimer { get; set; }

    /// <summary>The target after the frame's stickiness (<c>gTargetId</c>).</summary>
    public uint Target { get; private set; }

    /// <summary>The steering's frame: the head of the movement loop, then the world frame.</summary>
    // orig: MovementLoop_ (d6spoke.c); its three calls, as the original behaves; tests: WorldMoveOracleTests
    public WorldFramePublished MovementTurn(in WorldFrameInput input, FrameView view)
    {
        CheckFightRamp();
        chains.Steer(input.Steered);
        return Step(input, view);
    }

    /// <summary>One frame of the world: the game's simulation, the view, the place and the sky, the creatures' objects, the effects, the target, the rest.</summary>
    // orig: D6ProcessSpoke_ (d6spoke.c), D6PCStatusProcessSpoke_ (d6spoke.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the drawing between these calls stays with Presentation (the sky between the object sync and the effects, the world between the effects and CheckTarget_)
    public WorldFramePublished Step(in WorldFrameInput input, FrameView view)
    {
        ProcessSystem(input, view.Member);
        var cameraAt = chains.View(view);
        if (!input.SoundsOff)
        {
            seams.SoundListener(view);
        }
        seams.Reached(FrameStep.Area);
        CameraArea = level.InteriorOnly(cameraAt);
        seams.Reached(FrameStep.TerrainState);
        UpdateTerrainState(cameraAt, input.FrameSeconds);
        seams.Reached(FrameStep.Sky);
        UpdateSky(CameraArea);
        for (var i = 0; i < table.Count; i++)
        {
            if (table[i].InUse != 0)
            {
                seams.SyncCreatureObject(i);
            }
        }
        seams.SpellEffects();
        seams.ParticleEffects(view);
        seams.StormSpells();
        seams.Emitters();
        seams.TurningObjectsDrawn(view);
        seams.ParticleEffectsDrawn(view);
        seams.SpellEffectsDrawn(view);
        CheckTarget(seams.PickAtCheckTarget(input.Pick), input.FrameMs);
        seams.Weather();
        seams.Automap(view.Member);
        if (view.IsMain)
        {
            seams.NpcMessageQueue();
        }
        seams.Ambients();
        return new WorldFramePublished(CameraArea, Underwater, WavePhase, SkyType, Tolls, Target);
    }

    // orig: D6ProcessSystem_ (d6spoke.c); as the original behaves; tests: WorldMoveOracleTests
    internal void ProcessSystem(in WorldFrameInput input, int member)
    {
        var authority = input.Net.Authority;
        if (Ramping)
        {
            seams.HoldEncounterTimer();
        }
        else if (authority)
        {
            seams.FindEncounterTarget(member);
            seams.RollRandomEncounter();
            seams.CheckFauna(member);
        }
        if (authority)
        {
            seams.PropPhysics();
            seams.ItemPhysics();
            seams.SpellAccumulation();
        }
        chains.PartyFollow();
        seams.Reached(FrameStep.Creatures);
        UpdateCreatures(input);
        chains.NpcTimers(input.FrameMs);
        seams.NpcUpdate();
        seams.CheckEvents();
        seams.CheckTextQueue();
        seams.CheckTextQuestQueue();
        seams.CheckDialogQueue();
        seams.CheckSoundQueue();
        if (authority)
        {
            seams.AttackQueue();
        }
        seams.AttackQueueObjects();
        seams.Missiles();
        if (authority)
        {
            seams.PurgeEncounters(PurgeBatch);
            seams.PurgeWorldItems(PurgeBatch);
        }
    }

    /// <summary>Whether the fight ramp runs this frame: a creature not of the party is alive and at something that matters.</summary>
    // orig: GetMonsterRamping_ (d6spoke.c); as the original behaves; tests: WorldMoveOracleTests
    // C: action -1 is read back as the high word of a dword at +0x106, the same word sign-extended; RestUp_ is called every frame, after the flag is stored
    public void CheckFightRamp()
    {
        var ramping = false;
        for (var i = CreatureTable.PartySlots; i < table.Count; i++)
        {
            var c = table[i];
            var action = (short)c.Action;
            if (c.InUse == 0 || c.DeathState != 0 || action is CreatureAction.Walking or CreatureAction.Held or ActionNone or ActionIdleA or ActionIdleB)
            {
                continue;
            }
            var busy = action != 0 || c.PhaseClock != 0;
            if (busy && (c.Species == 0 || (c.Npc?.TalkingTo ?? 0) != NotTalking))
            {
                ramping = true;
            }
        }
        Ramping = ramping;
        seams.RestUp();
    }

    // orig: MonsterUpdate_ (monster.c); as the original behaves, less the network's messages and the fight's clock (a seam); tests: WorldMoveOracleTests
    /// <summary>One <c>MonsterUpdate_</c>: the timers, the ticks and the two passes over the creatures.</summary>
    public void UpdateCreatures(in WorldFrameInput input)
    {
        var ms = input.FrameMs;
        seams.CartSound();
        seams.MarchOrder();
        CrushTick = false;
        if (CrushTimer > ms)
        {
            CrushTimer -= ms;
        }
        else
        {
            CrushTick = true;
            CrushTimer = CrushPeriodMs;
        }
        FletchTick = false;
        if (Ramping)
        {
            FletchTimer = FletchPeriodMs;
        }
        else if (FletchTimer > ms)
        {
            FletchTimer -= ms;
        }
        else
        {
            FletchTick = true;
            FletchTimer = FletchPeriodMs;
        }
        seams.MonsterAntagonism();
        var total = ms + UpdateRemainder;
        var ticks = total / UpdateFrequency;
        UpdateRemainder = total - UpdateFrequency * ticks;
        if (ticks > MostTicks)
        {
            ticks = MostTicks;
        }
        Ticks = ticks;
        if (input.Net.Authority)
        {
            seams.AwardExperience();
            seams.RampClock(Ramping);
        }
        // mounts go first, so that their riders can follow them
        for (var i = 0; i < table.Count; i++)
        {
            if (table[i].InUse != 0 && table[i].Mount != NoMount)
            {
                chains.CreatureTurn(i, ticks);
            }
        }
        for (var i = 0; i < table.Count; i++)
        {
            var c = table[i];
            if (c.InUse == 0)
            {
                continue;
            }
            if (i < CreatureTable.PartySlots)
            {
                chains.MemberTurn(i, ticks);
            }
            else if ((short)c.Action != CreatureAction.Held && c.Mount == NoMount)
            {
                chains.CreatureTurn(i, ticks);
            }
        }
        for (var i = 0; i < table.Count; i++)
        {
            if (world.CreatureObjects.TryGetValue(i, out var o) && o.Creature is { } creature)
            {
                creature.Flags = (MoveFlags)((byte)creature.Flags & MoveFlagsKept);
                creature.AiFlags &= ~CreatureFlags.FrameOnly;
            }
        }
        if (input.Net.Authority)
        {
            seams.CheckNpcBye();
        }
    }

    // orig: Terrain_Update_ (terrain.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the phase steps by the seconds times the double 512.0 from g_sysframetime as a float, chopped by __CHP; the water test sees the phase before this frame's step
    /// <summary>The camera's water and the wave phase.</summary>
    public void UpdateTerrainState(Vec3 cameraAt, float frameSeconds)
    {
        Underwater = false;
        var area = level.AreaAt(cameraAt);
        if (area == Outdoors)
        {
            Underwater = level.IsUnderTerrainWater(cameraAt, WavePhase);
        }
        else if (level.LeafContents(area, cameraAt) == LeafWater)
        {
            Underwater = true;
        }
        else if (level.AreaStreamed(area) && Spoke == DrowningSpoke)
        {
            Underwater = level.IsUnderTerrainWater(cameraAt, WavePhase);
        }
        WavePhase = unchecked(WavePhase + X87.Chop(frameSeconds * WaveStepsPerSecond));
    }

    // orig: SkyUpdate_ (d6spoke.c); as the original behaves, its colour half a seam; tests: WorldMoveOracleTests
    /// <summary>The sky's state and the bell.</summary>
    public void UpdateSky(int area)
    {
        if (ResetSkyFlag)
        {
            SkyType = seams.ResetSky(area);
            ResetSkyFlag = false;
        }
        if (Underwater)
        {
            if (SkyType != SkyUnderwater)
            {
                seams.ResetSky(area);
                ResetSkyFlag = false;
                SkyType = SkyUnderwater;
            }
        }
        else if (area == Outdoors)
        {
            if (clock.NewHour != 0)
            {
                var strokes = (int)(clock.Hhmm / 100 % HoursOnTheBell);
                Tolls = strokes != 0 ? strokes : HoursOnTheBell;
                clock.NewHour = 0;
                LastTollTime = 0;
            }
            if (Tolls > 0)
            {
                Tolls = seams.TollBell(Tolls);
            }
            seams.OutdoorSkyColors();
            SkyType = SkyOutdoors;
        }
        else if (SkyType != SkyInside)
        {
            seams.ResetSky(area);
            ResetSkyFlag = false;
            SkyType = SkyInside;
        }
        seams.CyclePalette();
    }

    /// <summary>The pointer is on nothing and remembers nothing.</summary>
    // orig: ClearTarget_ (d6spoke.c); as the original behaves (its g_NumModSel is the drawing's)
    public void ClearTarget()
    {
        Target = 0;
        LastTarget = 0;
        LastTargetTimer = 0;
    }

    // orig: CheckTarget_ (d6spoke.c); as the original behaves; tests: WorldMoveOracleTests
    /// <summary>The cursor stays on a creature for a moment after leaving it.</summary>
    public void CheckTarget(uint pick, int frameMs)
    {
        Target = pick;
        if (pick != 0)
        {
            LastTarget = pick;
            LastTargetTimer = TargetKeepMs;
            return;
        }
        if (new ObjectRef(LastTarget).IsCreature)
        {
            var slot = (int)(LastTarget & PickSlotMask);
            if (slot < table.Count && table[slot].InUse != 0 && table[slot].Type?.TypeId == TypeKeepsCursor)
            {
                Target = LastTarget;
                if (LastTargetTimer > frameMs)
                {
                    LastTargetTimer -= frameMs;
                    return;
                }
            }
        }
        LastTargetTimer = 0;
        LastTarget = 0;
    }
}
