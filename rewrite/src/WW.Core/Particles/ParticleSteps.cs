using WW.Core.Collision;

namespace WW.Core.Particles;

/// <summary>A particle's steps that need no generator or seam: its stages, its fall, its opacity and a turning particle's place.</summary>
// orig: jp_SetPBitTrans_, jp_SetRotParticlePos_, jp_HandleEmitter_ (jhp_part.c); as the original behaves
internal static class ParticleSteps
{
    // orig: jp_HandleEmitter_ (jhp_part.c); the gravity's scale
    private const float GravityScale = 100f;

    // orig: jp_SetPBitTrans_ (jhp_part.c)
    private const float Opaque = 255f;

    // orig: jp_SetRotParticlePos_ (jhp_part.c)
    private const double TwoPi = 6.28, PerStep = 0.0009765625, RingTilt = 1.57;
    private const float RingFlatten = 999999f;

    // orig: jp_HandleEmitter_ (jhp_part.c);: the stages a particle's time runs past, while it is in one of three
    internal static void NextStages(Emitter e, Particle p)
    {
        while (p.Stage <= 2)
        {
            p.StageTime = (float)((double)e.StageTimes[p.Stage] + p.StageTime);
            if (X87.Below(0, p.StageTime))
            {
                return;
            }
            p.Stage++;
        }
    }

    // C: (((gravity * 100) * age) * age) * seconds, unrounded
    internal static double Fall(Emitter e, Particle p, float seconds) => (double)e.Gravity * GravityScale * p.Age * p.Age * seconds;

    // orig: jp_SetPBitTrans_ (jhp_part.c); as the original behaves: fading in 1 - t / in, holding 1, fading out t / out, else 0; times 255, chopped
    // C: the stage is compared unsigned; the fraction is stored as a float before the product
    internal static void SetOpacity(Emitter e, Particle p)
    {
        var fraction = (uint)p.Stage switch
        {
            0 => (float)(1.0 - (double)p.StageTime / e.StageTimes[0]),
            1 => 1f,
            2 => (float)((double)p.StageTime / e.StageTimes[2]),
            _ => 0f,
        };
        p.Opacity = X87.Chop((double)fraction * Opaque);
    }

    // orig: jp_SetRotParticlePos_ (jhp_part.c); as the original behaves: the angle's point on the unit circle; a cone's is put at its radius, lifted by its
    // offset, about the emitter; a ring's is tilted by its offset and put at its radius about the emitter; neither leaves the circle's point
    // C: the angle is (angle * 6.28) / 1024 in doubles; the ring's tilt scales x and z by cos * 999999 and adds sin to y, between two normalizations
    internal static void SetTurningPlace(Emitter e, Particle p)
    {
        var theta = (double)p.Angle * TwoPi * PerStep;
        var circle = new Vec3((float)X87.Sin(theta), 0f, (float)X87.Cos(theta));
        if ((e.Flags & EmitterFlags.Cone) != 0)
        {
            var c = VectorMath.Scale(circle, p.Radius);
            var y = (float)((double)e.Position.Y + c.Y);
            p.Position = new Vec3((float)((double)e.Position.X + c.X), (float)((double)p.Offset + y), (float)((double)e.Position.Z + c.Z));
        }
        else if ((e.Flags & EmitterFlags.Ring) != 0)
        {
            var tilt = X87.Abs(p.Offset) * RingTilt;
            var rise = (float)X87.Sin(tilt);
            var flat = VectorMath.Normalized(VectorMath.Scale(circle, (float)(X87.Cos(tilt) * RingFlatten)));
            var y = X87.Above(0, p.Offset) ? (float)(flat.Y - (double)rise) : (float)(flat.Y + (double)rise);
            var c = VectorMath.Scale(VectorMath.Normalized(flat with { Y = y }), p.Radius);
            p.Position = VectorMath.Sum(e.Position, c);
        }
        else
        {
            p.Position = circle;
        }
    }
}
