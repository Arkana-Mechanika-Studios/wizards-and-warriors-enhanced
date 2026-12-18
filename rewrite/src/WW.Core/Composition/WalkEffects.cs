using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Particles;
using WW.Core.SpellAnimation;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>
/// The spells' effects in the walk: the AI part 1's C# put together over the walk's world. The frame animates every live effect, lands its spell
/// at its tip and ends it (<c>HandleSpellEFX_</c>); a cast makes one through <see cref="EffectMaking"/>; a cloud's or a beam's spell builds up on its creature
/// (<c>CheckSpellAccum_</c>). The world's and presentation's answers are <see cref="WalkEffectSeams"/>'.
/// </summary>
// new: the composition of WW.Core.SpellAnimation over the started world; the frame calls HandleSpellEFX_, StormSpell_Handle_ and CheckSpellAccum_ in
// MovementLoop_'s order (Simulation)
public sealed class WalkEffects
{
    /// <summary>Builds them over the world, its random stream, the second stream (the emitters') and the seams; the seams are told of them.</summary>
    public WalkEffects(CreatureTable table, ObjectWorld world, GameRandom random, GameRandom forked, IReadOnlyList<SpellFacts> spells, WalkEffectSeams seams,
        ISpellAccumulationSeams accumulation, WalkEffectPoolSeams pool, IReadOnlyList<BurstType> burstTypes, RuleSets.GameRules? rules = null)
    {
        rules ??= RuleSets.GameRules.Classic;
        // the particles the rules see: the emitters draw the second stream, the bursts the C
        // run time's and land spells
        Creatures = table;
        Emitters = new EmitterSystem(forked, seams);
        Bursts = new Bursts(burstTypes, pool.Crt.Next, seams);
        Trails = new ParticleTrails(table, spells, random, seams);
        Seams = seams;
        Pool = pool;
        // the plasma bitmaps, bubble sets and chain lightning over the walk's level; the making seams reach them through these
        Plasmas = new PlasmaEffects(Table, pool);
        Bubbles = new BubbleEffects(Table, pool);
        Chain = new ChainLightning(table, world, seams);
        var steering = new EffectSteering(table, world, Table, seams) { GameRules = rules };
        var animator = new EffectAnimator(Table, new FramedEffects(Table, table, seams), new MovingEffects(Table, table, steering, random, seams),
            new BeamEffects(Table, table, steering, seams), new ModelEffects(Table, table, seams), new FieldEffects(Table, table, world, steering, random, TrigTables.Game, seams),
            Plasmas, Bubbles, seams);
        Frame = new EffectFrame(Table, animator, seams);
        Making = new EffectMaking(Table, Frame, table, world, seams) { GameRules = rules };
        // the storm records (storms, breaths, clouds, bombs, balls, rings): EFX_Init_'s other kinds, run by the frame after the effects
        var aiming = new StormAiming(table, seams);
        StormMaking = new StormMaking(Table, aiming, random, TrigTables.Game, seams);
        Storms = new StormFrame(Table, aiming, new StormRain(Table, random, TrigTables.Game, seams), new BreathFlames(Table, random, seams),
            new CloudFlames(Table, aiming, steering, random, TrigTables.Game, seams), new BallFlights(Table, table, aiming, StormMaking, random, seams), seams);
        // what the effects' drawing does that the rules see (the beams' random numbers and shortening, the shield's and master's ends), after the storms; the
        // draw halves draw the second stream (the oracle forks Lightning_Draw_'s, Zap_Draw_'s, LightBeam_Draw_'s and Sparkball_Draw_'s Random_ calls)
        Drawn = new DrawnEffects(Table, table, forked, seams, pool);
        Accumulation = new SpellAccumulation(table, world, spells, random, accumulation);
        Accumulation.Start();
        seams.Effects = this;
    }

    /// <summary>The creatures the effects act on (<c>gMonster</c>), which the draw halves read too.</summary>
    public CreatureTable Creatures { get; }

    /// <summary>The emitters (jhp_part.c) and the props' (propefx.c).</summary>
    public EmitterSystem Emitters { get; }

    /// <summary>The bursts (particle.c's emitters).</summary>
    public Bursts Bursts { get; }

    /// <summary>The particle trails (effect kinds 1, 3, 5 and 39).</summary>
    public ParticleTrails Trails { get; }

    /// <summary>The camera a trail's start draws by (<c>EFX_Camera</c>): that of the view whose frame ran last, as it stands when the trail starts.</summary>
    // orig: _EFX_Camera (efx.c); D6ProcessSpoke_ points it at gCamera before HandleSpellEFX_ and DrawParticleEffects_
    public Camera.CameraState ViewCamera { get; set; } = new();

    /// <summary>The live effects by slot.</summary>
    public EffectTable Table { get; } = new();

    /// <summary>The plasma bitmaps' and bubble sets' seams over the walk's level.</summary>
    public WalkEffectPoolSeams Pool { get; }

    /// <summary>The plasma bitmaps (<c>CreatePlasmaBitmap_</c> and <c>Plasma_Animate_</c>).</summary>
    public PlasmaEffects Plasmas { get; }

    /// <summary>The bubble sets (<c>BubbleSet_Create_</c> and <c>Bubbles_Animate_</c>).</summary>
    public BubbleEffects Bubbles { get; }

    /// <summary>Chain lightning's start (<c>init_chain_lightning_</c>).</summary>
    public ChainLightning Chain { get; }

    /// <summary>How many effects the frames have seen made (a count for the hosts' reports).</summary>
    public int Made { get; private set; }

    private readonly Effect?[] _seen = new Effect?[EffectTable.Slots];
    private int _pacedMs;                              // the short frames' time not yet stepped (Run)

    /// <summary>The effects' frame step and slot table.</summary>
    public EffectFrame Frame { get; }

    /// <summary>Making effects: a cast's, a spell landing's, an explosion.</summary>
    public EffectMaking Making { get; }

    /// <summary>Making storm records: <c>EFX_Init_</c>'s storms, breaths, clouds, bombs and balls, and the explosions' rings.</summary>
    public StormMaking StormMaking { get; }

    /// <summary>The storm records' frame step (<c>StormSpell_Handle_</c>).</summary>
    public StormFrame Storms { get; }

    /// <summary>The effects' drawing as the rules see it (<c>DrawSpellEFX_</c>).</summary>
    public DrawnEffects Drawn { get; }

    /// <summary>The spells that build up on creatures.</summary>
    public SpellAccumulation Accumulation { get; }

    /// <summary>The world's and presentation's answers, with what each effect shows.</summary>
    public WalkEffectSeams Seams { get; }

    // A departing member's slot can be reused before the next simulation tick.
    internal void ForgetMember(int member)
    {
        for (var slot = 0; slot < EffectTable.Slots; slot++)
        {
            if (Table[slot] is { } e && (e.Owner == member || (e.Target == member && (e.Flags & AttackQueue.EffectAtSceneObject) == 0)))
            {
                Frame.End(slot);
            }
        }
        foreach (var trail in Trails.All)
        {
            if (trail.Owner == member || (trail.Victim == member && (trail.Flags & EffectFlags.EndsAtTargetPlane) == 0))
            {
                trail.InUse = false;
            }
        }
        Storms.ForgetMember(member);
        Accumulation.ForgetMember(member);
    }

    /// <summary>
    /// The frame's step of the effects: its length set, then every live effect animated, landed and ended. Single play runs the rules. On a frame shorter than
    /// the design frame the step waits until a design frame's time has passed and is then made once with that time (<see cref="Events.EventWorld.ShortFrame"/>).
    /// </summary>
    // orig: HandleSpellEFX_ (efx.c); g_frameMS and g_sysframetime are the frame's
    // BUG 1.1.21d, 1.1.22 (fixed in both modes, RuleSwitches.Notes): the effects count per frame (the timers' 0.0625, the skull's swell, the sets' frames),
    // so at 144 Hz a magic shield lasts a sixth of its time; the step is made once per design frame of time. Frames of 45 ms or more (the original's
    // recordings) and of 0 ms step as the original
    public void Run(int frameMs, float frameSeconds)
    {
        if (frameMs is > 0 and < Events.EventWorld.DesignFrameMs)
        {
            _pacedMs += frameMs;
            if (_pacedMs < Events.EventWorld.DesignFrameMs)
            {
                return;
            }
            frameMs = _pacedMs;
            frameSeconds = (float)(frameMs / 1000.0);
        }
        _pacedMs = 0;
        Table.FrameMs = frameMs;
        Table.FrameSeconds = frameSeconds;
        Seams.ClearLights();
        Count();
        Frame.Run(authority: true);
    }

    // new: the effects made since the last frame (a slot holding another record), counted for the reports
    private void Count()
    {
        for (var slot = 0; slot < EffectTable.Slots; slot++)
        {
            if (Table[slot] is { } e && !ReferenceEquals(e, _seen[slot]))
            {
                Made++;
            }
            _seen[slot] = Table[slot];
        }
    }
}
