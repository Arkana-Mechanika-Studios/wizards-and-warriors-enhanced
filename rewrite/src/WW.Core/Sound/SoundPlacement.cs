using WW.Core.Collision;

namespace WW.Core.Sound;

/// <summary>The listener a sound's place is heard from: the camera's position and the way it faces.</summary>
/// <param name="Position">Where the listener is (<c>aud_Base</c>).</param>
/// <param name="Front">The way it faces (<c>aud_Front</c>); only x and z count.</param>
// orig: _aud_Base (audioc.c), _aud_Front (audioc.c); set from the camera by Audio__Update_ (audioc.c)
public readonly record struct SoundListener(Vec3 Position, Vec3 Front);

/// <summary>
/// How loud and to which side a sound with a place is heard: its pan from the angle between the listener's front and the sound, its volume from its distance
/// beyond a near radius over a far one, quieter again when it is behind. Volume and pan in hundredths of a decibel, before the player's volumes.
/// </summary>
// orig: Audio__SetPanANDVolume_ (audioc.c), Audio__VecAngle_ (audioc.c); as the original behaves
public static class SoundPlacement
{
    private const int TurnSteps = 1024, QuarterTurn = 256, HalfTurn = 512, StepMask = 0x3FF, AtanScale = 64;
    // orig: Audio__VecAngle_ (audioc.c); its factor, 32768 / pi
    private const double RadiansToSteps = 10430.37835047045;
    // orig: Audio__SetPanANDVolume_ (audioc.c); its floats: 1/256, 4.6875, -10000, 1200
    private const float BehindScale = 1f / 256f, PanPerStep = 4.6875f, Silence = -10000f, BehindDrop = 1200f;

    /// <summary>The heading from (x1, z1) to (x2, z2) in steps of 1/1024 of a turn (+x 256; +z, -z and -x 1, 511 and 769: their exact turns are cut just short); 0 when the two are the same point.</summary>
    // orig: Audio__VecAngle_ (audioc.c); as the original behaves
    // C: the arguments are floats; the differences are their doubles' (fsub of a float in the register), tested by their bits (a minus zero is zero);
    // C: Watcom's IF@ATAN2 takes y from st(0): the z difference, loaded last; the same rule as deep6.c's VecAngle_ over integers (CreatureMotion.Heading)
    public static int Heading(float x1, float z1, float x2, float z2)
    {
        var dx = (double)x2 - x1;
        var dz = (double)z2 - z1;
        if (dx == 0.0 && dz == 0.0)
        {
            return 0;
        }
        return (TurnSteps - X87.Chop(X87.Atan2(dz, dx) * RadiansToSteps) / AtanScale + QuarterTurn) & StepMask;
    }

    /// <summary>
    /// The pan and the volume of a sound at <paramref name="source"/>: with a far radius of zero, none (0 and 0: a sound of no place); with a far radius below zero
    /// (a big creature's speech), the pan only; else the volume falls from 0 at the near radius to -10,000 at the far radius from the listener (the distance less the
    /// near radius, kept within 0 and the far radius), and up to 1,200 more when the sound is behind (so as low as -11,200: the player's volumes are added before
    /// the original stops it at -10,000; a host hears anything at -10,000 or below as silence).
    /// </summary>
    // orig: Audio__SetPanANDVolume_ (audioc.c); as the original behaves; the player's volumes (gSoundVolumeControl) it adds next are the host's
    // C: the far radius of zero is tested by its bits (either sign); a negative one gives the volume 0, a NaN one (unordered: "above 0") goes on to a cut NaN
    // C: the front point is the listener plus its front, each rounded to a float before the heading; the angle difference folds to -511..512, the back half onto
    // C: the front (behind: its excess over a quarter turn, in 256ths, kept as a float); the pan is the folded difference times 4.6875, cut
    // C: the distance is the magnitude of the float differences less the near radius, rounded to a float; a NaN one is kept; the volume is cut
    public static (int Pan, int Volume) Levels(SoundListener listener, Vec3 source, float near, float far)
    {
        if (far == 0f)
        {
            return (0, 0);
        }
        var at = listener.Position;
        var front = Heading(at.X, at.Z, (float)((double)at.X + listener.Front.X), (float)((double)at.Z + listener.Front.Z));
        var turn = (Heading(at.X, at.Z, source.X, source.Z) - front) & StepMask;
        if (turn > HalfTurn)
        {
            turn -= TurnSteps;
        }
        var behind = 0f;
        var isBehind = false;
        if (turn > QuarterTurn)
        {
            var excess = turn - QuarterTurn;
            behind = (float)(excess * (double)BehindScale);
            turn = QuarterTurn - excess;
            isBehind = true;
        }
        else if (turn < -QuarterTurn)
        {
            var excess = -turn - QuarterTurn;
            behind = (float)(excess * (double)BehindScale);
            turn = -HalfTurn - turn;
            isBehind = true;
        }
        var pan = X87.Chop(turn * (double)PanPerStep);
        if (far <= 0f)
        {
            return (pan, 0);
        }
        var distance = (float)(VectorMath.Magnitude(VectorMath.Delta(at, source)) - near);
        if (distance < 0f)
        {
            distance = 0f;
        }
        else if (distance > far)
        {
            distance = far;
        }
        var volume = X87.Chop((double)distance * Silence / far);
        if (isBehind)
        {
            volume -= X87.Chop(behind * (double)BehindDrop);
        }
        return (pan, volume);
    }
}
