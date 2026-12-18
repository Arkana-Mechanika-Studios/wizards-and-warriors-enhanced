using WW.Core.Camera;
using WW.Core.Frame;
using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.Walking;

namespace WW.Core.Composition;

// new: the world's frames without the steering (behind a member's sheet, in a loop the world loop enters), what moves the view besides the steering, the
// party's end
public sealed partial class WalkWorld
{
    /// <summary>
    /// One world frame behind the member's sheet: the clock and the simulation run as in the world, viewed by the sheet's own camera on the member;
    /// no steering, no keys, no target (the books clear it). The state trace's line is taken at its start, as the original's status frame writes it.
    /// </summary>
    /// <param name="frameMs">The frame's whole milliseconds.</param>
    /// <param name="member">The member the sheet shows.</param>
    // orig: ShowWorldView_ (pccreate.c) -> GetMonsterRamping_ (the ramp, RestUp_), D6PCStatusProcessSpoke_ (d6spoke.c)
    public void StatusTurn(int frameMs, int member) => UnsteeredTurn(frameMs, new FrameView(StatusCamera, member, IsMain: false));

    /// <summary>
    /// One turn of a loop the world loop enters while the button is held (the tilt slider's): the clock, the fight's ramp and the world frame in the main view;
    /// no steering, no keys.
    /// </summary>
    /// <param name="frameMs">The frame's whole milliseconds.</param>
    // orig: ScrollCamUD_ (d6spoke.c); each pass: CheckW95Msg_, GetMonsterRamping_, D6ProcessSpoke_
    public void LoopTurn(int frameMs) => UnsteeredTurn(frameMs, new FrameView(Camera, CameraMan, IsMain: true));

    // a world frame without the steering: the pump, the ramp, the frame's facts, the frame
    private void UnsteeredTurn(int frameMs, FrameView view)
    {
        _frameMs = frameMs;
        var seconds = (float)(frameMs / MsPerSecond);
        var clock = new FrameClock(frameMs, frameMs / ThrottleBase, seconds);
        Simulation.Clock.PumpTick(frameMs, RunningStatusFlag, _net);
        _partySeams.Physics = new PhysicsFrame(seconds, Gravity, SwimSink, JumpVelocity, DesignPace: true);
        _creatureSeams.Physics = _partySeams.Physics;
        Simulation.CheckFightRamp();
        _partyFrame = new PartyFrame(clock, Simulation.Ramping, EncounterState.Distance, _start.Spoke, Time.PhaseMultiplier, false, _start.OwnCamera, Steered);
        _viewFrame = new ViewFrame(seconds, false, _start.OwnCamera, SmartCamera: true);
        FrameStarting?.Invoke();
        Published = Simulation.Step(new WorldFrameInput(frameMs, seconds, 0, Steered, _net, SoundsOff: false), view);
    }

    /// <summary>The camera of the sheet's world view (<c>WVCamera</c>).</summary>
    public CameraState StatusCamera { get; private set; } = new();

    /// <summary>The sheet opens on a member: its camera starts at the member's place raised to its eyes, turned by its heading and its view's pitch and roll.</summary>
    /// <param name="member">The member the sheet shows.</param>
    // orig: InitWVCamera_ (pccreate.c); as the original behaves: the place +0x10, its y plus the height +0x5C plus -113.0; angle[0] and
    // C: angle[2] PCCamRotation[3m] and [3m + 2], angle[1] the creature's heading +0x20; the camera's +0x64 (gCamera's copied) is not a field kept here
    public void OpenStatusView(int member)
    {
        const float EyeDrop = -113f;
        var c = Creatures[member];
        var turn = Motion.CameraRotation[member];
        _viewCamera.Place(StatusCamera, c.Position with { Y = (float)((double)c.Height + EyeDrop + c.Position.Y) }, new Vec3(turn.X, c.Angles.Y, turn.Z));
    }

    /// <summary>The straight line from one place to another against the level, stopping where it meets (no sliding, hull 0): its flags.</summary>
    // orig: CameraHit_ (collide.c); C# (StraightLine.Hit) as WalkCreatureSeams.LevelLineStopping holds it
    public int LevelLine(Vec3 from, Vec3 to) => _creatureSeams.LevelLineStopping(from, ref to);

    // A portrait action across groups needs a clear line between the two collision bases.
    internal bool PartySightBlocked(Vec3 from, Vec3 to) => (LevelLine(from, to) & 0xC) != 0;

    /// <summary>
    /// The straight line from one place down to the ground as the drawing follows it (a shadow's), stopping where it meets: its flags; <paramref name="to"/> becomes
    /// where it stopped. The rules' state is left as it was.
    /// </summary>
    // orig: CameraHit_ (collide.c); C# (WalkCreatureSeams.DrawnLine)
    public int DrawnLine(Vec3 from, ref Vec3 to) => _creatureSeams.DrawnLine(from, ref to);

    /// <summary>The interior holding a place, -1 outdoors.</summary>
    // orig: InBSPArea_ (collisio.c); C# (WalkLevel.AreaAt)
    public int AreaAt(Vec3 at) => _level.AreaAt(at);

    /// <summary>The outdoor map, null in a level without one.</summary>
    public TerrainTiles? Terrain => _level.Terrain;

    /// <summary>The party's end in this level: the grave time and the graveyard's game state.</summary>
    public PartyWipe Wipe { get; private set; } = new();

    /// <summary>The frame's check of the party's end: true the frame the warning is due.</summary>
    /// <param name="frameMs">The frame's whole milliseconds.</param>
    // orig: CheckPartyWipe_ (d6spoke.c); the player and life state are pc +0 and +0x19C
    public bool CheckPartyWipe(int frameMs) => !TryRecoverParty() && Wipe.Check(PartyLives(), LocalPlayerInPlace, frameMs);

    /// <summary>A rescue in a session cancels this player's countdown or warning. Single play keeps its remaining grave time.</summary>
    public bool TryRecoverParty() => InSession && (Wipe.Over || Wipe.GraveTime != PartyWipe.StartMs) && Wipe.TryRecover(PartyLives(), LocalPlayerInPlace);

    private IEnumerable<(int Player, short LifeState)> PartyLives() => World.Party.Select(s => Party[s]!).Select(m => (m.Player, m.Petrified));

    /// <summary>The steered member's view is levelled: its pitch and roll 0, its heading kept (the centre-view key).</summary>
    // orig: MovementLoop_ (d6spoke.c); Cmd_CenterView_ (cmd.c)
    // the flag Cmd_CenterView_ sets (gResetRotationFlag) zeroes the first and third angles of the steered member's PCCamRotation
    public void CenterView() => Motion.CameraRotation[Steered] = Motion.CameraRotation[Steered] with { X = 0f, Z = 0f };

    /// <summary>Whether a BSP entity target has a name in this level (<c>GetBspEntityName_</c>).</summary>
    // orig: GetBspEntityName_ (bentname.c)
    public bool EntityNamed(uint target) => BspEntityName.Of(_start.EntityNames, _start.Spoke, BspEntityName.KeyOf(target)).Length > 0;

    /// <summary>The move arrows and the tilt slider beside the view (<c>gMoveArrowFlag</c>, <c>gMoveArrowY</c>): the interface registers them, the look walks by them.</summary>
    public Screens.MoveArrowPanel MoveArrows { get; } = new();
}
