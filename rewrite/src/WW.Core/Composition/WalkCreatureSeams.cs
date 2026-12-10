using WW.Core.Fight;
using WW.Core.Camera;
using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Items;
using WW.Core.Physics;
using WW.Core.Sound;
using WW.Core.Walking;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>
/// What a creature's turn and walk call outside themselves. The level's queries, the turn and the move are the ported C#; the fight, the animations, spells, sound and the network are labelled stand-ins.
/// Without the fight a creature may stand next to the party and do nothing.
/// </summary>
// new: the composition the oracle tests make call by call (WorldMoveOracleTests.Turn.cs, .Walk.cs), without a recording
public sealed class WalkCreatureSeams(CreatureTable table, ObjectWorld world, WalkLevel level, WalkLevelData data, WalkMoveSeams moves, WorldMover mover, WorldClip clip, CreatureTurning turning, TurningObjects turningObjects, IReadOnlyDictionary<int, IReadOnlyList<short>> leaves,
    IAnimationSets animations, GameRandom random, WorldSounds sounds)
    : ICreatureWorldSeams, IWalkSeams, IWaterQueries
{
    private const int NoEffect = -1;
    private readonly StraightLine _line = new(new WalkLineLevel(level, data, turningObjects, moves, clip), clip);
    // the drawing's line (a shadow's ground): a clip of its own, so the drawing leaves the rules' clip as it was
    private readonly StraightLine _drawnLine = DrawingLine(level, data, turningObjects, moves);

    /// <summary>The spells' lines that stop at a liquid or at open air, and the liquid test (<see cref="SurfaceLines"/>), over the same level.</summary>
    public SurfaceLines Surfaces { get; } = new(new WalkLineLevel(level, data, turningObjects, moves, clip), clip);
    private readonly SegmentTrace _trace = new();
    private WaterSense? _water;
    private readonly MonsterAppearance _appearance = new(table, new WalkAppearanceSeams(table));

    /// <summary>The creatures' model kinds, shadows, hair and eyes over the bodies' polygon groups.</summary>
    public MonsterAppearance Appearance => _appearance;

    /// <summary>Set by the world: the walk of one frame.</summary>
    public CreatureWalker? Walker { get; set; }

    /// <summary>Set by the world: the sight between creatures.</summary>
    public TargetSearch? Targets { get; set; }

    /// <summary>The frame's facts, set before every creature's turn.</summary>
    public TurnFrame Frame { get; set; }

    /// <summary>The frame's physics, set by the world before it steps.</summary>
    public PhysicsFrame Physics { get; set; }

    private WaterSense Water => _water ??= new WaterSense(this);

    // ---- the level: real ----

    /// <inheritdoc />
    public int AreaAt(Vec3 position) => level.AreaAt(position);

    /// <inheritdoc />
    public int LeafContents(int area, Vec3 point) => level.LeafContents(area, point);

    /// <inheritdoc />
    public double BspWaterY(Vec3 point) => moves.BspWaterY(point);

    /// <inheritdoc />
    public bool IsUnderTerrainWater(Vec3 point, out float surface) => moves.IsUnderTerrainWater(point, out surface);

    /// <inheritdoc />
    public IGround Ground => mover;

    /// <inheritdoc />
    public bool CanSeeThrough(int area, Vec3 from, Vec3 to) => level.Area(area).CanSee(from, to, _trace);

    /// <inheritdoc />
    public bool CanSeeOpen(int area, Vec3 from, Vec3 to) => InteriorSight.CanSeeOpen(level.Area(area), from, to);

    /// <inheritdoc />
    public Vec3 ClipToBounds(int area, Vec3 from, Vec3 to) => InteriorSight.ClipToBounds(data.Interiors.Interiors[area].Tiles, from, to);

    /// <summary>The nav point of the leaf holding a world point, 0 if none.</summary>
    // orig: FindCurrentNavPt_, FindCurrentNavPt_r_ (nav_sys.c); the leaf as HullQueries finds it
    public int NavPointAt(int area, Vec3 point)
    {
        var bsp = level.Area(area);
        var leaf = HullQueries.DrawLeafAt(bsp.Mover.Hull, bsp.ToBsp(point));
        return leaves.TryGetValue(area, out var points) && leaf < points.Count ? points[leaf] : 0;
    }

    /// <inheritdoc />
    public bool IsOpen(int area, Vec3 point) => level.Area(area).IsOpenAt(point);

    /// <inheritdoc />
    public int StraightLineFlags(Vec3 from, Vec3 to)
    {
        clip.SkippedModel = -1;
        return _line.Hit(from, ref to, false, WorldClip.Hull, default);
    }

    /// <summary>The straight line against the level as the orders aim a member at a prop (no sliding, hull 1): the end it reaches.</summary>
    // orig: CameraHit_ (collide.c); C# (StraightLine.Hit), called as SetPCOrdersDest_ (pcorders.c) calls it (ecx 0, hull 1)
    public Vec3 StraightLineEnd(Vec3 from, Vec3 to)
    {
        clip.SkippedModel = -1;
        _line.Hit(from, ref to, false, WorldClip.Hull, default);
        return to;
    }

    /// <summary>The straight line against the level as a missile's flight and a drop test it (sliding, hull 0, no rules): its flags; <paramref name="to"/> may be cut short.</summary>
    // orig: CameraHit_ (collide.c); C# (StraightLine.Hit), called as Missile_Move_ calls it
    public int LevelLine(Vec3 from, ref Vec3 to)
    {
        clip.SkippedModel = -1;
        return _line.Hit(from, ref to, true, 0, default);
    }

    /// <summary>The straight line against the level as the spells' effects test it (it stops where it meets, hull 0, no rules): its flags; <paramref name="to"/> may be cut short.</summary>
    // orig: CameraHit_ (collide.c); C# (StraightLine.Hit), called as spelleff.c calls it (ecx 0: no sliding trace)
    public int LevelLineStopping(Vec3 from, ref Vec3 to)
    {
        clip.SkippedModel = -1;
        return _line.Hit(from, ref to, false, 0, default);
    }

    /// <summary>The straight line as the drawing follows it down to the ground (it stops where it meets, hull 0, no rules): its flags; <paramref name="to"/> may be cut short.</summary>
    // orig: CameraHit_ (collide.c); C# (StraightLine.Hit), called as Shadow_Draw_ (mshadow.c) calls it (ecx 0, hull 0)
    public int DrawnLine(Vec3 from, ref Vec3 to) => _drawnLine.Hit(from, ref to, false, 0, default);

    private static StraightLine DrawingLine(WalkLevel level, WalkLevelData data, TurningObjects turningObjects, WalkMoveSeams moves)
    {
        var own = new WorldClip(level);
        return new(new WalkLineLevel(level, data, turningObjects, moves, own), own);
    }

    /// <summary>Whether a point is in water.</summary>
    // orig: WaterStatus_ (genenc.c); C# (SurfaceLines.IsWater)
    public bool IsWater(Vec3 point, int creature) => Surfaces.IsWater(point);

    /// <inheritdoc />
    public int MapBuildings => data.Interiors.TerrainCount;

    /// <inheritdoc />
    public int Turn(int creature, int heading) => turning.Rotate(creature, heading, Frame.Walk.FrameMs, Frame.Walk.UpdateFrequency, Frame.Walk.SteeredMember);

    /// <inheritdoc />
    public int FaceTarget(int creature, int target) => turning.Face(creature, target, Frame.Walk.FrameMs, Frame.Walk.UpdateFrequency, Frame.Walk.SteeredMember);

    /// <inheritdoc />
    public bool SensePhysics(int sub) => Water.Sense(table[sub], world.CreatureObjects[sub]).Changed;

    /// <summary>Whether a creature's speech is under way (its talk bit, <c>gTalkBit</c>, not 0); null: none is.</summary>
    public Func<int, bool>? Speaking { get; set; }

    /// <inheritdoc />
    // orig: MonsterUpdateMON_ (monster.c);: an NPC growls only while its talk bit (_gTalkBit) is 0
    // it was whether the NPC talks to someone, so an NPC at a member's side never growled (one draw short)
    public WalkMove? Walk(int mon, int sub, bool headChanged)
    {
        var c = table[mon];
        return Walker!.UpdateMonster(mon, sub, Frame.Walk, headChanged ? 1 : 0, c.Voice ?? new WalkVoice(), Speaking?.Invoke(mon) ?? false);
    }

    /// <inheritdoc />
    public bool CanSee(int mon, int target) => Targets!.Visible(mon, target);

    /// <inheritdoc />
    // orig: MonsterUpdateMON_ (monster.c); its PHYSREQ is a local at [esp+0x100], given to world_move_ and read back at [esp+0x124]
    // (the wall hit) and [esp+0x128] (the object hit). BUG: world_move_ writes neither for a creature whose body turns (the raft's, the ship's) or stands,
    // so such a creature reads what the creature updated before it left in the same stack slot: the raft takes another creature's bump as its own
    // (Monster2MonsterCollideAI_). The request is kept from move to move for that
    // Fixed (1.5.4): every move starts with no hits, so a boat takes only its own bumps
    public (int WallHit, int HitObject) Move(WalkMove move)
    {
        var kept = GameRules.IsOn(RuleSets.RuleSwitches.BoatsTakeOwnBumpsOnly) ? null : _request;
        _request = new MoveRequest
        {
            Object = move.Object, OldPosition = move.OldPosition, Radius = move.Radius, Mode = move.Mode, WallHit = kept?.WallHit ?? 0, HitObject = kept?.HitObject ?? 0,
        };
        mover.Move(_request, Physics);
        return (_request.WallHit, _request.HitObject);
    }

    // the last creature move's request: what its stack slot still holds for the next
    private MoveRequest? _request;

    /// <summary>The rules the game plays with: switch 1.5.4 (Classic, the original's, unless set).</summary>
    public RuleSets.GameRules GameRules { get; init; } = RuleSets.GameRules.Classic;

    // ---- the seams that are not ported: stand-in ----

    /// <summary>The sequence a sinking body plays: the animation sets' dead-down answer for the dead-down action.</summary>
    // orig: Anim_DeadDown_ (asets.c); C# (AnimationSets.DeadDownAnimation)
    public int DyingAnimation(int mon) => animations.DeadDownAnimation(mon, AnimationSequences.DeadDown);

    /// <summary>The body's eye groups show the blink's frame (the scene draws the shown groups only).</summary>
    // orig: TwiddleEyes_ (monster.c); C# (MonsterAppearance.Eyes)
    public void Eyes(int mon, int frame)
    {
        if (world.CreatureObjects.TryGetValue(mon, out var body))
        {
            _appearance.Eyes(body, frame);
        }
    }

    /// <summary>The body takes its template's shadow (the texture is the renderer's: none is drawn).</summary>
    // orig: SetMonsterShadow_ (monster.c); C# (MonsterAppearance.SetShadow)
    public void Shadow(int mon)
    {
        if (world.CreatureObjects.TryGetValue(mon, out var body))
        {
            _appearance.SetShadow(mon, body);
        }
    }

    /// <summary>What hangs on the creatures' models, freed when one is removed; null: nothing hangs.</summary>
    public CreatureAttachments? Attachments { get; set; }

    /// <summary>The fight's attack queue forgets a creature (<c>ClearATQMonster_</c> with 1); null: no fight.</summary>
    public Action<int>? ClearAttackQueue { get; set; }

    /// <summary>
    /// A creature whose fade is done leaves play: its queued attacks and what hangs on it go, it is held (action and argument 13) with no animation, hidden and
    /// taken from the world's lists, placed at the origin, and marked gone (the vanishing bits cleared). The party's members stay.
    /// </summary>
    // orig: MonsterVanishRemove_ (monster.c); as the original behaves
    // C: the creature stays in use: one of the saved level stays so (a departed NPC's script runs on), one made in play is cleared by its maker's purge
    // (PurgeGenEncSlots_, PurgeConjureSlots_, PurgeFaunaSlots_: MonsterClear_ of a gone creature; C#: CreaturePurges, Fauna.Purge)
    public void VanishRemove(int mon)
    {
        if (mon < CreatureTable.PartySlots)
        {
            return;
        }
        ClearAttackQueue?.Invoke(mon);
        Attachments?.Free(mon);
        var c = table[mon];
        c.AnimSeq = 0;
        c.ActionAnimation = 0;
        c.Action = CreatureAction.Held;
        c.ActionArg = CreatureAction.Held;
        if (world.CreatureObjects.TryGetValue(mon, out var body))
        {
            body.Visible = 0;
            if ((c.AiFlags & CreatureFlags.Gone) == 0)
            {
                world.Grid.Remove(body, c.Position);
            }
        }
        c.Position = default;
        c.AiFlags = (c.AiFlags | CreatureFlags.Gone) & ~(CreatureFlags.Vanishing | CreatureFlags.VanishStarted);
    }

    /// <summary>The bubbles' effect (kind 43, set by the walk), or null: no bubbles.</summary>
    public Action<int>? BubblesRule { get; set; }

    /// <summary>A creature breathing under water lets bubbles rise: effect kind 43 (<see cref="BubblesRule"/>).</summary>
    // orig: BreathUnderwater_ (monster.c), NetMsg_EFX_ (network.c); with 0x2B, from and to one place, no owner, target or spell
    public void Bubbles(int mon) => BubblesRule?.Invoke(mon);

    /// <summary>The objects bound to boxes (set by the world); null: a pushed prop carries nothing.</summary>
    public WalkObjectExtensions? Extensions { get; set; }

    /// <summary>What the creature's move pushed carries its own along.</summary>
    // orig: CheckPushyExtObjects_ (objext.c); C# (WalkObjectExtensions.Pushed) over the mover's push list
    public void PushedObjects() => Extensions?.Pushed(mover.PushList);

    /// <summary>The riders of a mount are seated on it after its update (set by the walk once the mounts' table is built); null: nothing rides.</summary>
    public Action<int, int>? SeatRiders { get; set; }

    /// <summary>A mount's riders are seated where it now stands.</summary>
    // orig: SetMonsterMount_ (monster.c); C# (MountSeating.Seat)
    // orig: MonsterUpdateMON_, MonsterUpdatePC_ (monster.c); their ends call it for the host's riders
    public void MountFollows(int mon, int mount) => SeatRiders?.Invoke(mon, mount);

    /// <summary>STAND-IN(NetMsg_PMAN_): there is no network.</summary>
    // new: STAND-IN(NetMsg_PMAN_): see the behaviour above (network.c).
    public void NetState(int mon)
    {
    }

    /// <summary>STAND-IN(NetMsg_AFFLI_): there is no network.</summary>
    // new: STAND-IN(NetMsg_AFFLI_): see the behaviour above (network.c).
    public void NetAfflictions(int mon)
    {
    }

    /// <summary>STAND-IN(NetMsg_MONFADE_): there is no network.</summary>
    // new: STAND-IN(NetMsg_MONFADE_): see the behaviour above (network.c).
    public void NetFade(int mon)
    {
    }

    /// <summary>STAND-IN(NetMsg_PUSHPACK_): there is no network.</summary>
    // new: STAND-IN(NetMsg_PUSHPACK_): see the behaviour above (network.c).
    public void NetPush()
    {
    }

    /// <summary>STAND-IN(NetMsg_DSTACK_): there is no network.</summary>
    // new: STAND-IN(NetMsg_DSTACK_): see the behaviour above (network.c).
    public void PathDropped(int creature)
    {
    }

    /// <summary>The NPCs' talk, null where the walk has none.</summary>
    public WalkNpcTalk? Npcs { get; set; }

    /// <summary>Whether an NPC sees the leader (NpcReach.Sees); false where the walk has no NPCs.</summary>
    // orig: CheckNPCSight_ (monster.c); C# (NpcReach.Sees)
    public bool NpcSees(int mon, int leader) => Npcs?.Reach.Sees(mon, leader) ?? false;

    /// <summary>The NPC greets the leader (NpcConversation.Greet).</summary>
    // orig: NPCGreet_ (npc.c); C# (NpcConversation.Greet)
    public void NpcGreets(int mon, int leader) => Npcs?.Conversation.Greet(mon, leader);

    /// <inheritdoc/>
    // orig: EndFly_ (monster.c); as the original behaves: the hover bit is cleared first, then the landing animation as the walker's own landing does
    public void Land(int mon)
    {
        table[mon].Flags &= ~WW.Core.Physics.MoveFlags.Hover;
        ((IWalkSeams)this).Animate(mon, WalkAnimation.Landing);
    }

    /// <summary>The walk, the run, the take-off or the landing starts, as the animation sets choose it.</summary>
    // orig: IntrMonsterAnimSet_ (monster.c), Anim_Walk_ (asets.c), Anim_Run_ (asets.c), Anim_TakeOff_ (asets.c)
    // orig: Anim_Landing_ (asets.c)
    // the sequences 6, 11, the take-off then the run, the landing then the ready stance 0
    void IWalkSeams.Animate(int creature, WalkAnimation animation)
    {
        var set = animations;
        switch (animation)
        {
            case WalkAnimation.Walk:
                set.PlayAnimation(creature, set.WalkSequence(creature), -1, -1, -1);
                break;
            case WalkAnimation.Run:
                set.PlayAnimation(creature, set.RunSequence(creature), -1, -1, -1);
                break;
            case WalkAnimation.TakeOff:
                set.PlayAnimation(creature, set.TakeOffSequence(creature), set.RunSequence(creature), -1, -1);
                break;
            default:
                set.PlayAnimation(creature, set.LandingSequence(creature), set.ReadyAnimation(creature, 0), -1, -1);
                break;
        }
    }

    /// <summary>The ready animation after a walk stops.</summary>
    // orig: Monster_StopWalk_ (monster.c); its IntrMonsterAnimSet_ (Anim_Ready_ (0)) call
    public void ReadyAnimation(int creature) => animations.PlayAnimation(creature, animations.ReadyAnimation(creature, 0), -1, -1, -1);

    /// <summary>Whether the sequence is one of the ready stances (0, 2, 47, 195, 181, 135, 33): a creature in one may start to walk.</summary>
    // orig: Anim_ISReady_ (asets.c); the creature's short sequence, sign-extended as the callers load it
    public bool AnimationDone(short sequence) => IsReadyStance(sequence);

    /// <summary>Whether a sequence number (the whole register) is a ready stance.</summary>
    // orig: Anim_ISReady_ (asets.c); C# (AnimationChoices.IsReadyStance); tests: WW.FunctionTests Window5Adapters
    public static bool IsReadyStance(int sequence) => AnimationChoices.IsReadyStance(sequence);

    /// <summary>The creature's sound of the kind is picked (one draw when its voice has sounds of the kind) and played at the creature.</summary>
    // orig: PlayMonSound_ (combat.c); C# (CreatureSounds.Play over CreatureSounds.Pick)
    public void Sound(int creature, int kind)
    {
        CreatureSounds.Play(creature, kind, (c, k) => CreatureSounds.Pick(table[c], k, random), sounds.Creature);
    }

    /// <summary>The jump clock's refill (set by the world: the steering's, with the steered member as the flag); null: none.</summary>
    public Action<int>? JumpClock { get; set; }

    /// <summary>An ordered member's step outran its budget: the party's budgets are refilled and the clock set.</summary>
    // orig: MaxMoveJumpClock_ (d6spoke.c); MonsterUpdatePC_ (monster.c) flags the steered member; C# (PartySteering.MaxMoveJumpClock)
    public void AdvanceJumpClock(int member) => JumpClock?.Invoke(member);

    /// <summary>An idle ordered member looks around: its ready animation asked 0.</summary>
    // orig: MonsterUpdatePC_ (monster.c); IntrMonsterAnimSet_ of Anim_Ready_ asked 0 (ReadyAnimation)
    public void LookAround(int member) => ReadyAnimation(member);

    /// <summary>The straight line's level: the same queries as the walk's.</summary>
    // new: the composition of IStraightLineLevel and ISurfaceLineLevel over the started level
    private sealed class WalkLineLevel(WalkLevel level, WalkLevelData data, TurningObjects turningObjects, WalkMoveSeams moves, WorldClip clip) : ISurfaceLineLevel
    {
        public MoveResult MoveThrough(BspMover mover, Vec3 start, Vec3 end, int hull, HullStop stop) => clip.MoveIn(mover, start, end, hull, stop);

        public bool GroundHit(Vec3 from, ref Vec3 to) => StraightLine.GroundHit(data.Tiles, from, ref to, clip);

        public bool HasInteriors => level.HasInteriors;

        public bool HasTerrain => level.HasTerrain;

        public int AreaBoundsAt(Vec3 position) => level.AreaBoundsAt(position);

        public byte TileWater(int x, int z) => data.Water.WaterAt(x, z);

        public int WaterBase(int kind) => data.Water.Tables[kind].Base;

        public int LeafContents(int area, Vec3 point) => level.LeafContents(area, point);

        public bool IsUnderTerrainWater(Vec3 point) => moves.IsUnderTerrainWater(point, out _);

        public int AreaAt(Vec3 position) => level.AreaAt(position);

        public BspArea Area(int index) => level.Area(index);

        public Vec3 ClipToBounds(int area, Vec3 inside, Vec3 outside) => InteriorSight.ClipToBounds(data.Interiors.Interiors[area].Tiles, inside, outside);

        public IReadOnlyList<TurningObject> TurningNear(Vec3 point) => turningObjects.Gather(point);

        public TerrainTiles Terrain => data.Tiles;
    }
}
