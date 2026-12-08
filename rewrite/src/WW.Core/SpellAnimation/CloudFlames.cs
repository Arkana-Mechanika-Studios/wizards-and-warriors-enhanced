using WW.Core.Collision;

namespace WW.Core.SpellAnimation;

/// <summary>
/// A cloud's flames: the cloud's centre drifts from its caster to its target; new flames start at random within a spread that grows over its first three
/// seconds and rise; each frame the cloud works its spell on every creature near its target, and each flame fades out after 1.5 seconds.
/// </summary>
// new: spelleff.c's cloud functions, each method citing its function; as the original behaves; tests: WW.FunctionTests SpellsAdapters
public sealed class CloudFlames(EffectTable effects, StormAiming aiming, EffectSteering steering, GameRandom random, TrigTables trig, IEffectSeams seams)
{
    // the spread grows by a third a second to 1 after 3 (tested on the bits 0x40400000), times 1,200; the centre drifts at 4,096 a second and has arrived
    // within 1,024; a flame starts 200 above to 200 below
    // orig: FireCloud_CreateBits_ (spelleff.c)
    private const int Turn = 1023, Heights = 400;
    private const float FullSpread = 1f, FullSpreadAge = 3f;
    private const double SpreadGrowth = 0.33333334f, SpreadScale = 1200.0, DriftSpeed = 4096.0, ArrivedWithin = 1024.0, Highest = 200.0;

    // orig: FireCloud_HandleBits_ (spelleff.c); a flame fades after 1.5 and is gone 1.5 later (the bits 0x3FC00000)
    private const float FadeTime = 1.5f;

    /// <summary>
    /// The centre drifts toward the target (until it has arrived), then new flames for the time passed: each at a random place within the spread around the
    /// centre, a random height, raised the more the later it comes, on a random frame of the kind's set.
    /// </summary>
    // orig: FireCloud_CreateBits_ (spelleff.c); as the original behaves
    // C: the spread's age test is on the float's bits; fldz, fcomp, jbe: a NaN spread stays; an arrival with the target still away goes on drifting from the
    // target; a kind other than 68, 69 and 96 leaves at its first flame
    public void Create(StormRecord r)
    {
        var count = StormRain.PiecesDue(r, effects.FrameSeconds);
        if (count == 0)
        {
            return;
        }
        var radius = (float)(Spread(r) * SpreadScale);
        if (r.Arrived == 0)
        {
            Drift(r);
        }
        for (var k = 0; k < count; k++)
        {
            if (r.FreePiece(0) is not { } p)
            {
                return;
            }
            var angle = random.Next(Turn);
            var distance = random.Next(X87.Chop(radius));
            var at = VectorMath.Sum(r.Centre, VectorMath.Scale(new Vec3(trig.Sine(angle), 0f, trig.Cosine(angle)), distance));
            at = at with { Y = (float)(Highest - random.Next(Heights) + at.Y) };
            var up = new Vec3(0f, 1f, 0f);
            p.Direction = VectorMath.Scale(up, (float)(k * (double)r.Interval * r.Speed));
            p.Position = VectorMath.Sum(p.Direction, at);
            p.Previous = p.Position;
            if (SetOf(r.Kind) is not { } set)
            {
                return;
            }
            var frames = seams.FrameCount(set);
            p.Frame = random.Next(frames);
            if (p.Frame >= frames)
            {
                p.Frame = frames - 1;
            }
            p.Direction = up;
            p.Life = 0f;
            p.Speed = 0f;
            p.Flags = StormPiece.Alive;
            p.Spell = r.Spell;
            p.Owner = r.Owner;
            p.Target = r.Target;
            r.Count++;
        }
    }

    // the share of the full spread: the age over 3, 0 to 1
    // orig: FireCloud_CreateBits_ (spelleff.c)
    private static float Spread(StormRecord r)
    {
        if (!X87.BitsBelow(r.Age, FullSpreadAge))
        {
            return FullSpread;
        }
        var share = (float)(r.Age * SpreadGrowth);
        return X87.Above(0.0, share) ? 0f : share;
    }

    // the ends aimed again; the centre set on the end when within 1,024 of it (then it has arrived), and on the end again when the two are the same point,
    // else moved toward it at 4,096 a second
    // orig: FireCloud_CreateBits_ (spelleff.c);: FireCloud_ReCalcEndPoints_, VectorMagnitude_, VectorCompare_
    // C: the distance is compared unrounded (fcomp, jae: a NaN arrives); the drift is the seconds times 4,096 stored as a float
    private void Drift(StormRecord r)
    {
        aiming.Cloud(r);
        var toEnd = VectorMath.Delta(r.Centre, r.End);
        if (X87.Below(VectorMath.Magnitude(toEnd), ArrivedWithin))
        {
            r.Arrived = 1;
            r.Centre = OnEnd(r);
        }
        if (VectorMath.IsAboutZero(toEnd))
        {
            r.Centre = OnEnd(r);
            return;
        }
        var step = VectorMath.Scale(VectorMath.Normalized(toEnd), (float)(effects.FrameSeconds * DriftSpeed));
        r.Centre = VectorMath.Sum(step, r.Centre);
    }

    // C: x and z go through fld and fstp, y is copied
    private static Vec3 OnEnd(StormRecord r) => new(X87.LoadStore(r.End.X), r.End.Y, X87.LoadStore(r.End.Z));

    /// <summary>
    /// One frame of the cloud: its spell works on every creature near its target (the machine with the rules only); each flame ages, fades after 1.5 and is gone
    /// 1.5 after. Whether any flame was alive.
    /// </summary>
    // orig: FireCloud_HandleBits_ (spelleff.c); as the original behaves: jp_ApplyRadialDamage_ on the record first (C#: EffectSteering.RadialSpell)
    // C: the fade's tests are on the floats' bits as signed integers
    public bool Handle(StormRecord r)
    {
        steering.RadialSpell(r.Owner, r.Spell, r.End, r.Duration, effects.Authority);
        var alive = false;
        foreach (var p in r.Pieces)
        {
            if ((p.Flags & StormPiece.Alive) == 0)
            {
                continue;
            }
            alive = true;
            if ((p.Flags & StormPiece.Fading) != 0)
            {
                BreathFlames.Drift(p, effects.FrameSeconds);
                if (!X87.BitsBelow(p.Speed, FadeTime))
                {
                    p.Flags = 0;
                    r.Count--;
                }
                continue;
            }
            p.Life = (float)((double)effects.FrameSeconds + p.Life);
            if (!X87.BitsBelow(p.Life, FadeTime))
            {
                p.Speed = 0f;
                p.Flags |= StormPiece.Fading;
            }
        }
        return alive;
    }

    // orig: FireCloud_CreateBits_ (spelleff.c); the sets by kind (69: 0, 68: 2, 96: 0x5D)
    private static int? SetOf(int kind) => kind switch { 69 => 0, 68 => 2, 96 => 0x5D, _ => null };
}
