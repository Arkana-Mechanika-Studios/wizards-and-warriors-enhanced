using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.PartyMovement;
using WW.Core.World;

namespace WW.Core.Camera;

/// <summary>The view's own state: the fields of the original's camera that the view code writes. The frustum, the canvases and the projection stay with drawing.</summary>
// new: names the fields of the struct camera at +0x00 .. +0x5F, which PCToCam_ and Camera_UpdateMatrix_ write
public sealed class CameraState
{
    /// <summary>The viewer's place.</summary>
    public Vec3 Position;
    /// <summary><c>orient</c>: the view's orientation.</summary>
    public Mat3 Orientation;
    /// <summary><c>matrix</c>: its transpose, what drawing turns the world with.</summary>
    public Mat3 View;
    /// <summary>Pitch, heading and roll in steps of 1/1024 of a turn.</summary>
    public Vec3 Angles;

    /// <summary>The view stands where <paramref name="other"/> stands, turned as it is.</summary>
    public void Take(CameraState other)
    {
        Position = other.Position;
        Orientation = other.Orientation;
        View = other.View;
        Angles = other.Angles;
    }
}

/// <summary>What the view reads of one frame.</summary>
/// <param name="Seconds"><c>g_sysframetime</c>.</param>
/// <param name="Run"><c>player_run</c>.</param>
/// <param name="ViewOwnCamera"><c>gPCCamFlag</c>: never set by this executable, only loaded from a save.</param>
/// <param name="SmartCamera"><c>g_NewCameraFlag</c>: set at every level start.</param>
// orig: PCToCam_ (d6spoke.c); what it reads besides the creature and the camera
public readonly record struct ViewFrame(float Seconds, bool Run, bool ViewOwnCamera, bool SmartCamera);

/// <summary>The two view modes that no play can reach, left as the seams the flags choose.</summary>
// new: names the branches of PCToCam_ under gPCCamFlag (stateful-chain.md, thirteenth round)
public interface IViewSeams
{
    /// <summary>The third-person camera.</summary>
    // orig: SetRemoteCamera_ (thirdeye.c) seam DORMANT
    void RemoteView(CameraState camera, Creature man);

    /// <summary>The smart camera.</summary>
    // orig: scam_Init_, scam_Process_ (smartcam.c) seam DORMANT
    void SmartView(CameraState camera, Creature man);
}

/// <summary>
/// Puts the view at the camera man each frame: at eye height over its feet, stopped by a ceiling, the height following a step up a little at a time, with the walk's
/// bob and the lean into a sideways step.
/// </summary>
// orig: PCToCam_ (d6spoke.c); as the original behaves; tests: WorldMoveOracleTests
// new: the half of PCToCam_ that makes the view; its other half, the torch and spell lights, is drawing and stays out (the frame split, level3-architecture.md 2.3)
public sealed class ViewCamera(ObjectWorld world, PartyMotion party, TrigTables trig, WorldClip clip, IClipLevel level, IViewSeams seams)
{
    // orig: PCToCam_ (d6spoke.c); the floats, the double, as the original behaves
    private const float EyeHeight = 1536f;
    private const float RiderEyeHeight = 768f;
    private const float MostStepCaughtUp = 1400f;
    private const float CatchAcceleration = 8000f;
    private const float MostCatchSpeed = 1900f;
    private const float BobScale = 6f;
    private const double LeanRate = 0.75;
    private const float RunCatch = 2f;
    private const float WalkCatch = 1f;
    private const int TurnMask = 0x3FF;
    private const byte RideableKind = 2;
    private const byte OnGround = 0x01;
    private const byte InTheAir = 0x80;
    private const int Outdoors = -1;

    /// <summary><c>g_fLastCamBase</c>: the height the view's base stood at last frame.</summary>
    public float LastBase { get; set; }

    /// <summary><c>g_fCamCatchSpeed</c>: how fast the view is catching up with a step up.</summary>
    public float CatchSpeed { get; set; }

    /// <summary>Takes the catch-up of another view: body.c's globals live on across a load (the walk's world is a new object).</summary>
    // new: the walk makes a new world where the original keeps g_fLastCamBase and g_fCamCatchSpeed; nothing of a load writes them
    public void CarryFrom(ViewCamera other) => (LastBase, CatchSpeed) = (other.LastBase, other.CatchSpeed);

    /// <summary>Takes the roll the body's lean left in the view and rebuilds its matrices.</summary>
    // orig: ViewCam_Walking_ (body.c); its last lines, gCamera->angle[2] and Camera_UpdateMatrix_; tests: WorldMoveOracleTests
    public void TakeRoll(CameraState camera, float roll)
    {
        camera.Angles = camera.Angles with { Z = roll };
        UpdateMatrix(camera);
    }

    /// <summary>The view for one frame, from the camera man in the given slot.</summary>
    // orig: PCToCam_ (d6spoke.c); as the original behaves; tests: WorldMoveOracleTests
    // DIVERGENCE(not-ported): bspCache_UpdateList_, LightsInRadius_, g_FrustChange and the torch and spell lights after the matrix: drawing
    public void Update(WorldObject manObject, int slot, CameraState camera, BodyInertia body, ViewFrame frame)
    {
        var man = manObject.Creature!;
        camera.Angles = AnglesOf(man, slot);
        var mount = RiddenCreature(man);
        var place = mount is null ? StandingPlace(man) : RidingPlace(man, mount);
        if (frame.ViewOwnCamera)
        {
            camera.Position = place;
            if (frame.SmartCamera)
            {
                seams.SmartView(camera, man);
            }
            else
            {
                seams.RemoteView(camera, man);
            }
        }
        else
        {
            place = place with { Y = Caught(place.Y, manObject, mount is not null, camera, frame) };
            LastBase = place.Y;
            camera.Position = place;
            manObject.Visible = 0;
            if (!CreatureMotion.MountedOnBoat(man, world))
            {
                BobAndLean(camera, body);
            }
        }
        UpdateMatrix(camera);
    }

    // orig: PCToCam_ (d6spoke.c); as the original behaves
    // C: a party member's pitch and roll come from PCCamRotation as integers, its heading through fld and fstp; anyone else's three angles as integers
    private Vec3 AnglesOf(Creature man, int slot)
    {
        if (slot >= PartyMotion.Members)
        {
            return man.Angles;
        }
        var view = party.CameraRotation[slot];
        return new Vec3(view.X, X87.LoadStore(man.Angles.Y), view.Z);
    }

    // orig: PCToCam_ (d6spoke.c); as the original behaves
    // C: only a live creature whose type has the rideable flag counts; a boat's slot has no such type
    private Creature? RiddenCreature(Creature man)
    {
        if (man.Riding == -1 || !world.CreatureObjects.TryGetValue(man.Riding, out var o) || o.Creature is not { Type: not null } mount)
        {
            return null;
        }
        return (mount.Type!.KindFlags & RideableKind) != 0 && mount.DeathState != DeathStates.Mount ? mount : null;
    }

    // orig: PCToCam_ (d6spoke.c); the standing half, as the original behaves
    // C: the height goes through fld and fstp, x and z are copied as integers; the eye is clipped from the feet only inside an interior
    private Vec3 StandingPlace(Creature man)
    {
        var feet = man.Position with { Y = X87.LoadStore(man.Position.Y) };
        var eye = feet with { Y = (float)((double)feet.Y + EyeHeight) };
        return level.AreaAt(eye) != Outdoors ? ClipSegment(feet, eye) : eye;
    }

    // orig: PCToCam_ (d6spoke.c); the riding half, as the original behaves
    // C: fld const, fld camera y, fadd st(0),st(1), fstp, then fadd of the rider's own height: the same constant added to each, each rounded to a float
    private Vec3 RidingPlace(Creature man, Creature mount)
    {
        var seat = mount.Position with { Z = X87.LoadStore(mount.Position.Z) };
        var lifted = (float)((double)RiderEyeHeight + man.Position.Y);
        var overSeat = seat with { Y = lifted };
        var rider = man.Position with { Y = lifted };
        // inside an interior: from the mount's feet up over it, then across to the rider's eye; the end of the second is the view
        return level.AreaAt(overSeat) != Outdoors ? ClipSegment(ClipSegment(seat, overSeat), rider) : rider;
    }

    // orig: collide_seg2world_ (collide.c); as PCToCam_ calls it: not sliding, no step-up, no forced ground
    private Vec3 ClipSegment(Vec3 from, Vec3 to) => clip.Clip(from, to, false, 0f, default).End;

    // orig: PCToCam_ (d6spoke.c); the catch-up, as the original behaves
    // C: only on the ground, not in the air, not riding; a step up within 1,400 is followed at a speed that grows with the frame and is limited; a NaN goes through both tests
    private float Caught(float height, WorldObject manObject, bool riding, CameraState camera, ViewFrame frame)
    {
        var state = (byte)manObject.State;
        if ((state & OnGround) == 0 || (state & InTheAir) != 0 || riding)
        {
            return height;
        }
        var rise = (float)((double)height - LastBase);
        if (X87.AboveOrEqual(0.0, rise) || X87.Above(rise, MostStepCaughtUp))
        {
            CatchSpeed = 0f;
            return height;
        }
        // C: fst keeps the unrounded product on the stack for the speed; the limit comes from the stored float
        var tilt = (double)(frame.Run ? RunCatch : WalkCatch) * X87.Abs(camera.Orientation.M11);
        var limit = (float)((double)(float)tilt * MostCatchSpeed);
        var speed = tilt * CatchAcceleration * frame.Seconds + CatchSpeed;
        CatchSpeed = X87.Above(speed, limit) ? limit : (float)speed;
        var climbed = (double)CatchSpeed * frame.Seconds + LastBase;
        if (X87.AboveOrEqual(climbed, height))
        {
            CatchSpeed = 0f;
            return height;
        }
        return (float)climbed;
    }

    // orig: PCToCam_ (d6spoke.c); the bob and the lean, as the original behaves
    // C: fld the bob, fmul 6, fmul the cosine, fadd the height; then roll - left * 0.75 stored, and that plus right * 0.75 stored
    private void BobAndLean(CameraState camera, BodyInertia body)
    {
        var pitch = X87.Chop(camera.Angles.X) & TurnMask;
        var bob = (double)BodyInertia.BobHeight[body.Bob] * BobScale * trig.Cosine(pitch);
        camera.Position = camera.Position with { Y = (float)(bob + camera.Position.Y) };
        var leftened = (float)((double)camera.Angles.Z - BodyInertia.Lean[body.Left] * LeanRate);
        camera.Angles = camera.Angles with { Z = (float)((double)BodyInertia.Lean[body.Right] * LeanRate + leftened) };
    }

    /// <summary>A camera set at a place and turned by its angles, its matrices made from them.</summary>
    // orig: InitWVCamera_ (pccreate.c); its writes of the camera, then Camera_UpdateMatrix_ (camera.c)
    public void Place(CameraState camera, Vec3 at, Vec3 angles)
    {
        camera.Position = at;
        camera.Angles = angles;
        UpdateMatrix(camera);
    }

    // orig: Camera_UpdateMatrix_ (camera.c); tests: WorldMoveOracleTests
    private void UpdateMatrix(CameraState camera)
    {
        var turned = trig.TurnZ(trig.TurnY(Mat3.Identity, X87.Chop(camera.Angles.Y)), X87.Chop(camera.Angles.Z));
        camera.Orientation = trig.TurnX(turned, X87.Chop(camera.Angles.X));
        camera.View = camera.Orientation.Transposed();
    }
}
