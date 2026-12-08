namespace WW.Core.Physics;

/// <summary>
/// One motion profile of a ship (<c>PHYSBODY</c>, 28 bytes): a speed that runs from <see cref="From"/> to <see cref="To"/> in <see cref="Time"/> seconds, adding
/// the way it covers to <see cref="Distance"/>; at the end the two speeds swap, so the body swings to and fro (the heave and the roll of a ship).
/// </summary>
// orig: PhysicsBody_Init_ (rotobj.c); the fields +0 from, +4 to, +8 dist, +12 accel, +16 time, +20 dir, +24 vel
public sealed class PhysicsBody
{
    private const uint LastMode = 2;
    // orig: PhysicsBody_Handle_ (rotobj.c); the float 0.5
    private const float Half = 0.5f;

    /// <summary>+0: the speed at the start of a leg.</summary>
    public float From;
    /// <summary>+4: the speed at its end.</summary>
    public float To;
    /// <summary>+8: the way covered, signed by <see cref="Direction"/>.</summary>
    public float Distance;
    /// <summary>+12: the change of speed per second.</summary>
    public float Acceleration;
    /// <summary>+16: how long a leg lasts.</summary>
    public float Time;
    /// <summary>+20: +1 or -1, flipped after a slowing leg.</summary>
    public float Direction;
    /// <summary>+24: the speed now.</summary>
    public float Speed;

    // orig: PhysicsBody_Init_ (rotobj.c); its five cases: the speeds at the start and end of a leg, the leg's time and the direction
    private static ReadOnlySpan<float> Profiles => [250f, 0f, 1f, 1f, 3f, 0f, 2f, 1f, 10f, 0f, 1.5f, 1f, 0f, 10f, 0.75f, 1f];
    private static ReadOnlySpan<float> OtherProfile => [250f, 0f, 1f, 0f];

    /// <summary>A profile as a new ship starts it: profile 0 the heave, 1 and 2 the swings, 3 the fourth (which never runs); any other number a still one.</summary>
    // orig: PhysicsBody_Init_ (rotobj.c)
    // C: the speed starts at the start speed, the way at 0; the acceleration is (to - speed) / time, stored as a float
    public static PhysicsBody Initial(int profile)
    {
        var p = profile is >= 0 and <= 3 ? Profiles.Slice(profile * 4, 4) : OtherProfile;
        var b = new PhysicsBody { From = p[0], To = p[1], Time = p[2], Direction = p[3] };
        b.Speed = b.From;
        b.Acceleration = (float)(((double)b.To - b.Speed) / b.Time);
        return b;
    }

    /// <summary>The profile's seven fields, as a save keeps them.</summary>
    public MotionProfile State => new(From, To, Distance, Acceleration, Time, Direction, Speed);

    /// <summary>Takes the seven fields a save kept.</summary>
    public void Take(MotionProfile p) => (From, To, Distance, Acceleration, Time, Direction, Speed) = (p.From, p.To, p.Distance, p.Acceleration, p.Time, p.Direction, p.Speed);

    /// <summary>
    /// Runs the profile on by <paramref name="seconds"/>, leg after leg. A mode above 2 does nothing (the fourth call of <see cref="TurningObject.SetPhysics"/>).
    /// </summary>
    // orig: PhysicsBody_Handle_ (rotobj.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the leg's time is stored as a float but compared unrounded (fst, fcomp, ja: a NaN ends the leg); the distances keep everything in the register
    // until the store; arg3 is never read
    public void Advance(float seconds, uint mode)
    {
        while (mode <= LastMode)
        {
            var left = ((double)To - Speed) / Acceleration;
            var leftStored = (float)left;
            if (X87.Above(left, seconds))
            {
                var half = (double)Acceleration * Half;
                var way = half * ((double)seconds * seconds) + (double)Speed * seconds;
                Speed = (float)((double)Acceleration * seconds + Speed);
                Distance = (float)(way * Direction + Distance);
                return;
            }
            seconds = (float)((double)seconds - leftStored);
            // C: fcomp, jae: a slowing leg (to below from, or a NaN) adds its way and turns the direction round; any other starts the distance again
            if (!X87.AboveOrEqual(To, From))
            {
                var half = (double)Acceleration * Half;
                Distance = (float)((half * ((double)leftStored * leftStored) + (double)leftStored * Speed) * Direction + Distance);
                Direction = -Direction;
            }
            else
            {
                Distance = 0f;
            }
            var oldFrom = From;
            From = To;
            To = oldFrom;
            Speed = From;
            Acceleration = (float)(((double)oldFrom - Speed) / Time);
        }
    }
}

/// <summary>A motion profile's 28 bytes as a save holds them (<c>PHYSBODY</c>: +0 from, +4 to, +8 dist, +12 accel, +16 time, +20 dir, +24 vel).</summary>
// orig: RObj_Write_, RObj_Read_ (rotobj.c); the 28 bytes each writes of a profile
public readonly record struct MotionProfile(float From, float To, float Distance, float Acceleration, float Time, float Direction, float Speed);
