using WW.Core.Collision;
using WW.Core.Physics;

namespace WW.Core.SpellAnimation;

/// <summary>
/// A breath's flames: new flames leave the mouth toward a point that sweeps from side to side across the target, fly out, and a flame that meets a creature
/// builds up the breath's spell on it; a flame that meets anything turns back at random and fades.
/// </summary>
// new: spelleff.c's breath functions, each method citing its function; as the original behaves; tests: WW.FunctionTests SpellsAdapters
public sealed class BreathFlames(EffectTable effects, GameRandom random, IEffectSeams seams)
{
    private const int Solid = 4, NoOne = -1, NoModel = -2;

    // orig: FireBreath_CreateBits_ (spelleff.c); the sweep's speed and ends (the bits 0x44000000, 0xC4000000)
    private const double SweepSpeed = 1024.0, SweepLow = -512.0;
    private const float SweepHigh = 512f, SweepFloor = -512f;

    // orig: FireBreath_CreateBits_ (spelleff.c); a flame lives three quarters of the way's length
    private const double LifeShare = 0.75;

    // orig: FireBreath_HandleBits_ (spelleff.c); a fading flame drifts at 1,024 a second and is gone after 1.5 (the bits 0x3FC00000)
    private const double FadeSpeed = 1024.0;
    private const float FadeEnd = 1.5f;

    // orig: FireBreath_NewDirVec_ (spelleff.c); the turn back's random spread
    private const int Spread = 0x400, HalfSpread = 0x200, Rise = 0x200;

    /// <summary>
    /// New flames for the time passed: the sweep moves on (and turns at its ends), and each flame starts along the way from the mouth to the swept point, the
    /// later ones further along, on a random frame of its kind's set.
    /// </summary>
    // orig: FireBreath_CreateBits_ (spelleff.c); as the original behaves
    // C: the length is VectorMagnitude_ stored as a float before it is taken by 0.75; only kinds 24, 25 and 67 come here (another would read a stale register)
    public void Create(StormRecord r)
    {
        var count = StormRain.PiecesDue(r, effects.FrameSeconds);
        if (count == 0)
        {
            return;
        }
        MoveSweep(r);
        var aim = VectorMath.Sum(VectorMath.Scale(r.Across, r.Sweep), r.End);
        var way = VectorMath.Delta(r.Start, aim);
        var life = (float)((float)VectorMath.Magnitude(way) * LifeShare);
        way = VectorMath.Normalized(way);
        for (var k = 0; k < count; k++)
        {
            if (r.FreePiece(0) is not { } p)
            {
                return;
            }
            p.Direction = VectorMath.Scale(way, (float)(k * (double)r.Interval * r.Speed));
            p.Position = VectorMath.Sum(p.Direction, r.Start);
            p.Speed = 0f;
            p.Previous = p.Position;
            var frames = seams.FrameCount(SetOf(r.Kind));
            p.Frame = random.Next(frames);
            if (p.Frame >= frames)
            {
                p.Frame = frames - 1;
            }
            p.Direction = way;
            p.Flags = StormPiece.Alive;
            p.Life = life;
            p.Spell = r.Spell;
            p.Owner = r.Owner;
            p.Target = r.Target;
            r.Count++;
        }
    }

    // the sweep moves by 1,024 a second, the other way when it turns back; past -512 it turns forward, at 512 or more it turns back
    // orig: FireBreath_CreateBits_ (spelleff.c)
    // C: the step is the seconds times 1,024 stored as a float and negated whole; the sum is compared unrounded; the bounds are tested on the float's bits as
    // a signed integer; at the low end the sweep becomes (-512 - sweep) + sweep in the register
    private void MoveSweep(StormRecord r)
    {
        var step = (float)(effects.FrameSeconds * SweepSpeed);
        if (r.SweepBack != 0)
        {
            step = -step;
        }
        var sum = (double)r.Sweep + step;
        r.Sweep = (float)sum;
        if (!X87.Above(sum, SweepLow))
        {
            r.Sweep = (float)(SweepLow - r.Sweep + r.Sweep);
            r.SweepBack = 0;
            if (X87.BitsAbove(r.Sweep, SweepHigh))
            {
                r.Sweep = SweepHigh;
            }
            return;
        }
        if (X87.BitsBelow(r.Sweep, SweepHigh))
        {
            return;
        }
        var turned = r.Sweep - (r.Sweep + SweepLow);
        r.SweepBack = 1;
        r.Sweep = (float)turned;
        if (!X87.AboveOrEqual(turned, SweepLow))
        {
            r.Sweep = SweepFloor;
        }
    }

    /// <summary>
    /// One frame of the flames: a fading flame drifts and ends after its time; another flies on along its way and meets a creature or model, else the level. A
    /// flame that met a creature builds up the spell on it (the machine with the rules only); one that met anything turns back and fades. Whether any was alive.
    /// </summary>
    // orig: FireBreath_HandleBits_ (spelleff.c); as the original behaves. Kinds other than 24, 25 and 67 do nothing and answer 0
    public bool Handle(StormRecord r)
    {
        if (r.Kind is not (24 or 25 or 67))
        {
            return false;
        }
        var alive = false;
        foreach (var p in r.Pieces)
        {
            if ((p.Flags & StormPiece.Alive) == 0)
            {
                continue;
            }
            alive = true;
            var moved = false;
            if ((p.Flags & StormPiece.Fading) != 0)
            {
                Drift(p, effects.FrameSeconds);
            }
            else if ((p.Flags & StormPiece.Hit) == 0)
            {
                Fly(r, p);
                moved = true;
            }
            if (moved && (p.Flags & StormPiece.Hit) != 0 && p.Spell != NoOne && p.Target >= 0)
            {
                if (effects.Authority)
                {
                    seams.AccumulateSpell(p.Spell, p.Owner, p.Target, p.Position, r.Interval, r.Duration);
                }
                p.Spell = NoOne;
            }
            End(r, p);
        }
        return alive;
    }

    /// <summary>A fading flame drifts along its way at 1,024 a second and its fade time grows.</summary>
    // orig: FireBreath_HandleBits_ (spelleff.c); FireCloud_HandleBits_ has the same drift
    // C: the drift's length is the seconds times 1,024 stored as a float
    public static void Drift(StormPiece p, float seconds)
    {
        p.Previous = p.Position;
        p.Speed = (float)((double)seconds + p.Speed);
        p.Position = VectorMath.Sum(p.Position, VectorMath.Scale(p.Direction, (float)(seconds * FadeSpeed)));
    }

    // the flame flies along its way at the speed, its travelled length growing; then it meets a creature or model, else the level
    // orig: FireBreath_HandleBits_ (spelleff.c)
    // C: the level's line and the ground clear the flame's target; the tree wall and the ground leave it
    private void Fly(StormRecord r, StormPiece p)
    {
        p.Previous = p.Position;
        var step = (float)((double)r.Speed * effects.FrameSeconds);
        p.Position = VectorMath.Sum(p.Position, VectorMath.Scale(p.Direction, step));
        p.Speed = (float)((double)p.Speed + step);
        var to = p.Position;
        var met = seams.ModelHit(null, p.Previous, ref to, p.Owner, p.Target, 0, out _);
        if (met != NoOne)
        {
            p.Target = met == NoModel ? NoOne : met;
            p.Flags |= StormPiece.Hit;
            return;
        }
        if (seams.Areas.AreaOrBoundsAt(p.Position) != NoOne)
        {
            LineHit(p);
            return;
        }
        if (X87.Above(seams.TerrainBase(p.Position, force: false).Y, p.Position.Y))
        {
            p.Flags |= StormPiece.Hit;
        }
        if (seams.TreeWall(p.Position))
        {
            p.Flags |= StormPiece.Hit;
            return;
        }
        LineHit(p);
    }

    private void LineHit(StormPiece p)
    {
        if ((seams.LevelHit(p.Previous, ref p.Position) & Solid) != 0)
        {
            p.Target = NoOne;
            p.Flags |= StormPiece.Hit;
        }
    }

    // a flame that met something turns back and fades; a fading flame ends after 1.5
    // orig: FireBreath_HandleBits_ (spelleff.c)
    // C: the fade's end is tested on the float's bits as a signed integer
    private void End(StormRecord r, StormPiece p)
    {
        if ((p.Flags & StormPiece.Hit) != 0)
        {
            p.Direction = TurnBack(p.Direction);
            p.Flags = (p.Flags & ~(StormPiece.Hit | StormPiece.Fading)) | StormPiece.Fading;
            p.Speed = 0f;
            return;
        }
        if ((p.Flags & StormPiece.Fading) != 0 && !X87.BitsBelow(p.Speed, FadeEnd))
        {
            p.Flags = 0;
            r.Count--;
        }
    }

    /// <summary>A way turned back and scattered: reversed, then each axis moved by a random amount (up only), at length one.</summary>
    // orig: FireBreath_NewDirVec_ (spelleff.c); as the original behaves: VectorInverse_, Random_(1024) - 512, Random_(512), Random_(1024) - 512, VectorNormalize_
    public Vec3 TurnBack(Vec3 way)
    {
        var back = VectorMath.Negated(way);
        var x = (float)(random.Next(Spread) - HalfSpread + (double)back.X);
        var y = (float)(random.Next(Rise) + (double)back.Y);
        var z = (float)(random.Next(Spread) - HalfSpread + (double)back.Z);
        return VectorMath.Normalized(new Vec3(x, y, z));
    }

    // orig: FireBreath_CreateBits_ (spelleff.c); the sets by kind (25: 0, 24: 1, 67: 2)
    private static int SetOf(int kind) => kind switch { 25 => 0, 24 => 1, _ => 2 };
}
