using WW.Core.Camera;
using WW.Core.Frame;
using WW.Core.PartyMovement;
using WW.Core.Physics;

namespace WW.Core.Composition;

// new: the world's half of a movement-loop turn, split from the player's half (WalkWorld.Turn) so a session's world runs while the host's own player is in
// its town
public sealed partial class WalkWorld
{
    /// <summary>
    /// The world's frame while the host's own player is in its town (D2 of the note: the host's world runs whatever its player does): the world half of a
    /// movement-loop turn with the front it rests on in place (the first player in the world), whose view it moves; that player's own half then leaves the view
    /// as it stands.
    /// </summary>
    // orig: MovementLoop_ (d6spoke.c) as the first player in the world runs it: the controller's D6ProcessSpoke_ without the controller's player
    public void ControllerTurn(int frameMs)
    {
        WorldTurn(frameMs, 0, _front!.Run);
        _front.Viewed = true;
    }

    // the world's half of a movement-loop turn: the clock's tick, the frame's facts, the steering and the world frame with the view of the front in place;
    // its clock for the player's half after it
    // orig: MovementLoop_ (d6spoke.c): CheckW95Msg_'s tick and the fight ramp's check, D6ProcessMoveIO_, D6ProcessSpoke_
    private FrameClock WorldTurn(int frameMs, uint pick, bool run)
    {
        _frameMs = frameMs;
        var seconds = (float)(frameMs / MsPerSecond);
        var clock = new FrameClock(frameMs, frameMs / ThrottleBase, seconds);
        Simulation.Clock.PumpTick(frameMs, RunningStatusFlag, _net);
        _partySeams.Physics = new PhysicsFrame(seconds, Gravity, SwimSink, JumpVelocity, DesignPace: true);
        _creatureSeams.Physics = _partySeams.Physics;
        _partyFrame = new PartyFrame(clock, Simulation.Ramping, EncounterState.Distance, _start.Spoke, Time.PhaseMultiplier, run, _start.OwnCamera, Steered);
        _viewFrame = new ViewFrame(seconds, run, _start.OwnCamera, SmartCamera: true);
        Published = Simulation.MovementTurn(new WorldFrameInput(frameMs, seconds, pick, Steered, _net, SoundsOff: false), new FrameView(Camera, CameraMan, IsMain: true));
        return clock;
    }
}
