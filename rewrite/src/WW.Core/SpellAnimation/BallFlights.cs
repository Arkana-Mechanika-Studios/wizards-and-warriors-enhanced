using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.SpellAnimation;

/// <summary>
/// The flying balls and the fire bomb (piece 0 of their records) and the trails behind them (pieces 1 to 31). A ball flies straight on and lands its spell on
/// what it meets, or fizzles in water; the bomb falls, bounces off the level toward its target, and explodes on a creature or model or when its time is up,
/// with a ring of sparks. Trail pieces rise and shrink away.
/// </summary>
// new: spelleff.c's ball and bomb functions, each method citing its function; as the original behaves; tests: WW.FunctionTests SpellsAdapters
public sealed class BallFlights(EffectTable effects, CreatureTable creatures, StormAiming aiming, StormMaking making, GameRandom random, IEffectSeams seams)
{
    private const int Solid = 4, NoOne = -1, NoModel = -2;

    // the bursts: the fireball's explosion (38) and sparks (0x12), the ice balls' (65), the others' (64)
    // orig: IceBall_Handle_ (spelleff.c); its switch on the kind
    private const int FireBurst = 38, IceBurst = 65, RockBurst = 64;

    // orig: IceBall_Handle_ (spelleff.c); its jp_CreateEmitter_ at the ball's end: type 0x12, set 0x4A
    private static readonly Particles.EmitterStart FireSparks = new(0x12, 0x4A);

    // orig: FireBomb_Bouncing_ (spelleff.c); the fall's scale, the speed's; its burst (38), sparks (8), ring (kind 71,
    // 4,096 a second for 2 seconds)
    private const double FallScale = 100f, SpeedScale = 2f;
    private const int RingKind = 71;

    // orig: FireBomb_Bouncing_ (spelleff.c); its jp_CreateEmitter_: type 8, the type's pictures
    private static readonly Particles.EmitterStart BombSparks = new(8);
    private const float RingSpeed = 4096f, RingTime = 2f;

    // ten trail pieces a second, spaced by a tenth of the speed; kind 8's trail starts 256 further back; a piece rises at 64 (a ball's) or 1,024 (the bomb's), lives 1.5
    // orig: IceBall_CreateTrail_ (spelleff.c)
    // orig: FireBomb_CreateTrail_ (spelleff.c)
    private const double TrailRate = 10f, TrailTime = 0.1f, FrozenBack = 256f;
    private const float BallRise = 64f, BombRise = 1024f, TrailLife = 1.5f;

    // orig: IceBall_HandleTrail_, FireBomb_HandleTrail_ (spelleff.c); a trail piece's size is two thirds of its life
    private const double SizeShare = 0.6666667f;

    // orig: Explosion_SetBase_ (spelleff.c); half a creature's height; 1,024 down and up
    private const double HalfHeight = 0.5f, Down = -1024f, Up = 1024f;

    /// <summary>
    /// One frame of a ball: it flies on along the record's way, meets the level (and water), then a creature or model; on what it met its spell lands (the
    /// machine with the rules only) and it bursts, or in water it splashes; else it glows and leaves trail. Whether the ball or any trail piece was alive.
    /// </summary>
    // orig: IceBall_Handle_ (spelleff.c); as the original behaves. Kinds other than 0, 8, 73, 74 and 77 do nothing and answer 0
    public bool Ball(StormRecord r)
    {
        if (r.Kind is not (0 or 8 or 73 or 74 or 77))
        {
            return false;
        }
        var p = r.Pieces[0];
        var alive = false;
        if ((p.Flags & StormPiece.Alive) != 0)
        {
            alive = true;
            var moved = (p.Flags & StormPiece.Hit) == 0;
            if (moved)
            {
                FlyBall(r, p);
            }
            else
            {
                seams.Light(p.Position);
            }
            if (moved && (p.Flags & StormPiece.Hit) != 0)
            {
                LandBall(r, p);
            }
            if ((p.Flags & StormPiece.Hit) != 0)
            {
                p.Flags = 0;
                r.Count--;
            }
            else
            {
                BallTrail(r);
            }
        }
        return Trail(r) | alive;
    }

    // the ball flies on; inside an interior the line from where it was (and water), outside the ground above it, a wall or tree, or the line (and water); then
    // the creatures' and models' sweep, which marks it met and takes the creature it met as its target; a ball that met none of them glows
    // orig: IceBall_Handle_ (spelleff.c)
    // C: the step's length is the speed times the frame's seconds stored as a float; the line cuts the ball's place where it met
    private void FlyBall(StormRecord r, StormPiece p)
    {
        p.Previous = p.Position;
        p.Position = VectorMath.Sum(p.Position, VectorMath.Scale(r.Forward, (float)((double)p.Speed * effects.FrameSeconds)));
        if (seams.Areas.AreaOrBoundsAt(p.Position) != NoOne)
        {
            MeetLevel(r, p);
        }
        else
        {
            if (X87.Above(seams.TerrainBase(p.Position, force: false).Y, p.Position.Y))
            {
                p.Flags |= StormPiece.Hit;
            }
            if (seams.TreeWall(p.Position))
            {
                p.Flags |= StormPiece.Hit;
            }
            else
            {
                MeetLevel(r, p);
            }
        }
        var to = p.Position;
        var met = seams.ModelHit(null, p.Previous, ref to, p.Owner, p.Target, 0, out _);
        if (met == NoOne)
        {
            seams.Light(p.Position);
            return;
        }
        p.Target = met == NoModel ? NoOne : met;
        p.Flags |= StormPiece.Hit;
    }

    // the line against the level, then, for a kind that meets water and a ball in a liquid, the line against the water too: met either way, it is marked as in
    // water
    // orig: IceBall_Handle_ (spelleff.c);: CameraHit_, IsLiquid_, CameraHitWater_
    // C: the water mark is set when the level's line or the water's met, once the ball is in a liquid
    private void MeetLevel(StormRecord r, StormPiece p)
    {
        var met = seams.LevelHit(p.Previous, ref p.Position) & Solid;
        if (EffectSteering.ReactsToLiquid(r.Kind) && seams.IsLiquid(p.Position))
        {
            met |= seams.WaterHit(p.Previous, ref p.Position) & Solid;
            if (met != 0)
            {
                p.Flags |= StormPiece.InWater;
            }
        }
        if (met != 0)
        {
            p.Flags |= StormPiece.Hit;
        }
    }

    // in water the spell is lost and the ball splashes; else its spell lands where it is and it bursts where it was
    // orig: IceBall_Handle_ (spelleff.c)
    // C: the splash is EFX_Move_Collide_'s pair of emitters and sound (0x19, 0x1B raised by 32, _sfxHandle+0xC8)
    private void LandBall(StormRecord r, StormPiece p)
    {
        if ((p.Flags & StormPiece.InWater) != 0)
        {
            p.Spell = NoOne;
            seams.Splash(p.Position);
            return;
        }
        LandSpell(p);
        switch (r.Kind)
        {
            case 8 or 73:
                Explode(IceBurst, p.Previous);
                break;
            case 74 or 77:
                Explode(RockBurst, p.Previous);
                break;
            case 0:
                Explode(FireBurst, p.Previous);
                seams.Emit(FireSparks, p.Previous);
                break;
        }
    }

    /// <summary>
    /// One frame of the fire bomb: it flies on and falls, slowing as its time runs; it explodes on a creature or model, or when its time is up; meeting the level
    /// it bounces up toward its target. Exploding, its spell lands, it is set on the ground or on the creature, and it bursts with a ring of sparks; else it
    /// leaves trail. Whether the bomb or any trail piece was alive.
    /// </summary>
    // orig: FireBomb_Bouncing_ (spelleff.c); as the original behaves. Kinds other than 4 do nothing and answer 0
    public bool Bomb(StormRecord r)
    {
        if (r.Kind != 4)
        {
            return false;
        }
        var p = r.Pieces[0];
        var alive = false;
        if ((p.Flags & StormPiece.Alive) != 0)
        {
            alive = true;
            var moved = (p.Flags & StormPiece.Hit) == 0;
            if (moved)
            {
                FlyBomb(r, p);
            }
            if (moved && (p.Flags & StormPiece.Hit) != 0)
            {
                LandSpell(p);
                p.Position = SetBase(p.Position, p.Target);
                Explode(FireBurst, p.Position);
                seams.Emit(BombSparks, p.Position);
                making.NewRing(RingKind, p.Position, RingSpeed, RingTime);
            }
            if ((p.Flags & StormPiece.Hit) != 0)
            {
                p.Flags = 0;
                r.Count--;
            }
            else
            {
                BombTrail(r);
            }
        }
        return Trail(r) | alive;
    }

    // the bomb flies along its way and falls by the pull times its fall time squared; its speed is twice the record's times the time left (at most the
    // record's); then the creatures' and models' sweep, the end of its time, and the level, off which it bounces
    // orig: FireBomb_Bouncing_ (spelleff.c)
    // C: the fall uses the fall time before it grows, in the register; y is rounded before the fall comes off; the time left is stored as a float and
    // the speed compared unrounded
    private void FlyBomb(StormRecord r, StormPiece p)
    {
        var seconds = effects.FrameSeconds;
        p.Previous = p.Position;
        var step = VectorMath.Scale(p.Direction, (float)((double)p.Life * seconds));
        var fall = (double)effects.Gravity * FallScale * p.Speed * p.Speed * seconds;
        var moved = VectorMath.Sum(p.Position, step);
        p.Speed = (float)((double)seconds + p.Speed);
        p.Position = moved with { Y = (float)(moved.Y - fall) };
        var left = (float)(1.0 - (double)r.Age / r.Duration);
        var speed = (double)r.Speed * left * SpeedScale;
        p.Life = X87.Above(speed, r.Speed) ? r.Speed : (float)speed;
        var to = p.Position;
        var met = seams.ModelHit(null, p.Previous, ref to, p.Owner, p.Target, 0, out _);
        if (met != NoOne)
        {
            p.Target = met == NoModel ? NoOne : met;
            p.Flags |= StormPiece.Hit;
            return;
        }
        if (!X87.Below(r.Age, r.Duration))
        {
            p.Target = NoOne;
            p.Flags |= StormPiece.Hit;
            return;
        }
        var outside = seams.Areas.AreaOrBoundsAt(p.Position) == NoOne;
        var bounced = (seams.LevelHitSliding(p.Previous, ref p.Position) & Solid) != 0;
        if (outside)
        {
            p.Position = seams.TerrainBase(p.Position, force: false);
        }
        if (!bounced)
        {
            return;
        }
        aiming.Breath(r);
        var way = VectorMath.Normalized(VectorMath.Delta(p.Position, r.End));
        p.Direction = VectorMath.Normalized(way with { Y = (float)((double)way.Y + left) });
        p.Speed = 0f;
    }

    /// <summary>
    /// Where an explosion sits: on a creature in play, at half its height; else lifted to 1,024 above a floor less than 1,024 under it, and outside the
    /// interiors at least 1,024 above the ground.
    /// </summary>
    // orig: Explosion_SetBase_ (spelleff.c); as the original behaves
    // C: fld y, fcomp, jae: a NaN height is lifted onto the ground's
    public Vec3 SetBase(Vec3 at, int target)
    {
        if (target >= 0 && creatures[target].InUse != 0)
        {
            var c = creatures[target];
            return at with { Y = (float)(c.Height * HalfHeight + c.Position.Y) };
        }
        var below = at with { Y = (float)(at.Y + Down) };
        if ((seams.LevelHit(at, ref below) & Solid) != 0)
        {
            at = at with { Y = (float)(below.Y + Up) };
        }
        if (seams.Areas.AreaOrBoundsAt(at) == NoOne)
        {
            var ground = (float)(seams.TerrainBase(at, force: true).Y + Up);
            if (X87.Below(at.Y, ground))
            {
                at = at with { Y = ground };
            }
        }
        return at;
    }

    // a ball's trail: ten pieces a second, each further back along the way the ball came by a tenth of its speed, on a random frame
    // orig: IceBall_CreateTrail_ (spelleff.c); as the original behaves: the sets by kind (8, 73: 1; 74, 77: 2; 0: 0x58), fetched before the count
    private void BallTrail(StormRecord r)
    {
        var set = r.Kind switch { 8 or 73 => 1, 74 or 77 => 2, _ => 0x58 };
        var frames = seams.FrameCount(set);
        MakeTrail(r, frames, BallRise, r.Kind == 8 ? FrozenBack : 0.0);
    }

    // the bomb's trail
    // orig: FireBomb_CreateTrail_ (spelleff.c); as the original behaves: the flames' set (0), fetched before the count
    private void BombTrail(StormRecord r) => MakeTrail(r, seams.FrameCount(0), BombRise, 0.0);

    // orig: IceBall_CreateTrail_, FireBomb_CreateTrail_ (spelleff.c); their shared body
    // C: the time's sum stays unrounded for floor_; a trail piece with no free piece is skipped, not the rest; kind 8's distance is rounded to a float, then
    // 256 added and rounded again; the size word sets only the previous place's x
    private void MakeTrail(StormRecord r, int frames, float rise, double further)
    {
        var sum = (double)effects.FrameSeconds + r.Timer;
        r.Timer = (float)sum;
        var count = X87.Chop(X87.Floor(sum * TrailRate));
        if (count == 0)
        {
            return;
        }
        r.Timer = (float)(r.Timer - count * TrailTime);
        var ball = r.Pieces[0];
        for (var k = 0; k < count; k++)
        {
            if (r.FreePiece(1) is not { } t)
            {
                continue;
            }
            var back = VectorMath.Normalized(VectorMath.Delta(ball.Position, ball.Previous));
            var distance = (float)(k * TrailTime * ball.Life);
            if (further != 0.0)
            {
                distance = (float)(distance + further);
            }
            t.Position = VectorMath.Sum(ball.Position, VectorMath.Scale(back, distance));
            t.Size = 1f;
            t.Speed = rise;
            t.Flags = StormPiece.Alive;
            t.Frame = random.Next(frames);
            if (t.Frame >= frames)
            {
                t.Frame = frames - 1;
            }
            t.Direction = new Vec3(0f, 1f, 0f);
            t.Life = TrailLife;
        }
    }

    /// <summary>One frame of a trail: each piece rises at its speed and shrinks as its life runs out; at no life left it ends. Whether any was alive.</summary>
    // orig: IceBall_HandleTrail_, FireBomb_HandleTrail_ (spelleff.c); as the original behaves, the same code
    // C: the rise is computed before the life comes off; fldz, fcomp, jbe: a NaN life stays; the end is tested on the float's bits without the sign (+0 or -0)
    public bool Trail(StormRecord r)
    {
        var alive = false;
        var seconds = effects.FrameSeconds;
        for (var i = 1; i < StormRecord.PieceCount; i++)
        {
            var t = r.Pieces[i];
            if ((t.Flags & StormPiece.Alive) == 0)
            {
                continue;
            }
            alive = true;
            var rise = (double)t.Speed * seconds;
            t.Life = (float)(t.Life - (double)seconds);
            t.Position = t.Position with { Y = (float)(rise + t.Position.Y) };
            if (X87.Above(0.0, t.Life))
            {
                t.Life = 0f;
            }
            t.Size = (float)(t.Life * SizeShare);
            if (t.Life == 0f)
            {
                t.Flags = 0;
                r.Count--;
            }
        }
        return alive;
    }

    // the piece's spell lands where it is (the machine with the rules only), once
    // orig: IceBall_Handle_, FireBomb_Bouncing_ (spelleff.c); their SpellCollide_ (combat.c) call
    private void LandSpell(StormPiece p)
    {
        if (p.Spell == NoOne)
        {
            return;
        }
        if (effects.Authority)
        {
            seams.LandSpell(p.Spell, p.Owner, p.Target, p.Position);
        }
        p.Spell = NoOne;
    }

    private void Explode(int kind, Vec3 at) => seams.StartEffect(kind, at, at, NoOne, NoOne, NoOne, 0);
}
