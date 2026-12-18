using WW.Core.Collision;

namespace WW.Core.SpellAnimation;

/// <summary>
/// The storm records' frame: the pieces' frames move on, then each record in use runs by its family (new pieces while it lasts, the pieces moved and landed); a
/// record whose pieces are all gone after its time ends is freed. Every record in use ages by the frame.
/// </summary>
// new: spelleff.c's storm-record frame and its animate halves, each method citing its function; as the original behaves; tests: WW.FunctionTests SpellsAdapters
public sealed class StormFrame(EffectTable effects, StormAiming aiming, StormRain rain, BreathFlames breaths, CloudFlames clouds, BallFlights balls, IEffectSeams seams)
{
    // orig: FireBreath_Animate_, FireBomb_Animate_ (spelleff.c); the pieces' frames step 16 a second
    private const double FramesPerSecond = 16.0, FrameTime = 0.0625f;

    // orig: FireBomb_Animate_ (spelleff.c); the bomb's own set (FXC item 3); the others' and its trail's (item 0)
    private const int BombSet = 3, FlameSet = 0;

    /// <summary>One frame of every storm record, in record order.</summary>
    // orig: StormSpell_Handle_ (spelleff.c); as the original behaves
    // C: a record that is freed this frame still ages; a kind with no family only ages
    public void Run()
    {
        seams.AnimateStormModels();
        AnimateFlames();
        AnimateBombs();
        var seconds = effects.FrameSeconds;
        foreach (var r in effects.Storms)
        {
            if (r.InUse == 0)
            {
                continue;
            }
            if (!RunFamily(r, seconds))
            {
                End(r);
            }
            r.Age2 = (float)((double)seconds + r.Age2);
            r.Age = (float)((double)seconds + r.Age);
        }
    }

    // Explosion rings have no caster or target. Their records retain whatever numbers the preceding storm used.
    internal void ForgetMember(int member)
    {
        foreach (var storm in effects.Storms)
        {
            if (storm.InUse != 0 && storm.Kind != 71 && (storm.Owner == member || storm.Target == member))
            {
                End(storm);
            }
        }
    }

    private void End(StormRecord storm)
    {
        storm.InUse = 0;
        effects.StormCount--;
    }

    // a record's family: whether the record stays in use
    // orig: StormSpell_Handle_ (spelleff.c); its switch on the kind (+0x86C)
    // C: fld age, fcomp duration, jae: new pieces while the age is not at or past the duration (a NaN makes them); it ends only once the age is at or past it
    private bool RunFamily(StormRecord r, float seconds)
    {
        switch (r.Kind)
        {
            case 61 or 62 or 63 or 75 or 82:
                if (X87.Below(r.Age, r.Duration))
                {
                    rain.Create(r);
                }
                return rain.Handle(r) || X87.Below(r.Age, r.Duration);
            case 24 or 25 or 67:
                aiming.Breath(r);
                if (X87.Below(r.Age, r.Duration))
                {
                    breaths.Create(r);
                }
                return breaths.Handle(r) || X87.Below(r.Age, r.Duration);
            case 68 or 69 or 96:
                var age = (double)seconds + r.CloudAge;
                r.CloudAge = (float)age;
                if (X87.Below(age, r.Duration))
                {
                    clouds.Create(r);
                }
                return clouds.Handle(r) || X87.Below(r.CloudAge, r.Duration);
            case 4:
                return balls.Bomb(r);
            case 71:
                return Ring(r);
            case 0 or 8 or 73 or 74 or 77:
                return balls.Ball(r);
            default:
                return true;
        }
    }

    /// <summary>A ring's sparks go out at its speed; once its time is up they all end. Whether any spark was alive.</summary>
    // orig: ExplosionRing_Handle_ (spelleff.c); as the original behaves
    // C: the step is the speed times the frame's seconds stored as a float; fcomp, jb: a NaN age keeps the sparks
    public bool Ring(StormRecord r)
    {
        var step = (float)((double)r.Speed * effects.FrameSeconds);
        var alive = false;
        foreach (var p in r.Pieces)
        {
            if ((p.Flags & StormPiece.Alive) == 0)
            {
                continue;
            }
            p.Position = VectorMath.Sum(p.Position, VectorMath.Scale(p.Direction, step));
            alive = true;
            if (X87.AboveOrEqual(r.Age, r.Duration))
            {
                p.Flags = 0;
                r.Count--;
            }
        }
        return alive;
    }

    /// <summary>The breaths', clouds' and rings' pieces move on through their sets' frames, 16 a second.</summary>
    // orig: FireBreath_Animate_ (spelleff.c); as the original behaves: sets by kind 24: 1; 25, 69, 71: 0; 67, 68: 2; 96: 0x5D
    public void AnimateFlames()
    {
        foreach (var r in effects.Storms)
        {
            if (r.InUse == 0 || FlameSetOf(r.Kind) is not { } set)
            {
                continue;
            }
            var frames = seams.FrameCount(set);
            var steps = Steps(r);
            if (steps == 0)
            {
                continue;
            }
            foreach (var p in r.Pieces)
            {
                if ((p.Flags & StormPiece.Alive) != 0)
                {
                    p.Frame = (p.Frame + steps) % frames;
                }
            }
        }
    }

    /// <summary>The fire bombs' pieces move on through their sets' frames, 16 a second: the bomb through its own set, its trail through the flames'.</summary>
    // orig: FireBomb_Animate_ (spelleff.c); as the original behaves: both sets are fetched (item 3, then item 0) for every bomb in use
    public void AnimateBombs()
    {
        foreach (var r in effects.Storms)
        {
            if (r.InUse == 0 || r.Kind != 4)
            {
                continue;
            }
            var bombFrames = seams.FrameCount(BombSet);
            var flameFrames = seams.FrameCount(FlameSet);
            var steps = Steps(r);
            if (steps == 0)
            {
                continue;
            }
            for (var i = 0; i < StormRecord.PieceCount; i++)
            {
                var p = r.Pieces[i];
                if ((p.Flags & StormPiece.Alive) != 0)
                {
                    p.Frame = (p.Frame + steps) % (i == 0 ? bombFrames : flameFrames);
                }
            }
        }
    }

    // the whole frame steps the record's frame time holds: the time plus the frame's seconds, its steps of 1/16 taken off
    // orig: FireBreath_Animate_, FireBomb_Animate_ (spelleff.c)
    // C: fst keeps the sum unrounded for floor_ and __CHP; the steps come off the stored float
    private int Steps(StormRecord r)
    {
        var sum = (double)effects.FrameSeconds + r.FrameTimer;
        r.FrameTimer = (float)sum;
        var steps = X87.Chop(X87.Floor(sum * FramesPerSecond));
        if (steps != 0)
        {
            r.FrameTimer = (float)(r.FrameTimer - steps * FrameTime);
        }
        return steps;
    }

    // orig: FireBreath_Animate_ (spelleff.c); its switch on the kind
    private static int? FlameSetOf(int kind) => kind switch
    {
        24 => 1,
        25 or 69 or 71 => 0,
        67 or 68 => 2,
        96 => 0x5D,
        _ => null,
    };
}
