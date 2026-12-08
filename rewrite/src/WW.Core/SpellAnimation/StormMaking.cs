using WW.Core.Collision;

namespace WW.Core.SpellAnimation;

/// <summary>
/// Makes the storm records: a storm over its target, a breath, a cloud (and its twin), a fire bomb, a ball, or a ring of sparks. Each takes the first free record
/// of the 32 (none: nothing is made), fills it from the effect's two ends and its kind's numbers, and counts it.
/// </summary>
// new: spelleff.c's storm-record makers and EFX_Init_'s branches for them, each method citing its function; as the original behaves; tests: WW.FunctionTests SpellsAdapters
public sealed class StormMaking(EffectTable effects, StormAiming aiming, GameRandom random, TrigTables trig, IEffectSeams seams)
{
    // orig: EFX_Init_ (particle.c); the numbers its storm-record branches push (the jump table)
    private const float StormInterval = 0.25f, StormLeast = 4096f, StormSpeed = 8192f, StormSpread = 4096f, StormDuration = 7f;
    private const float RainSpread = 3096f, RainDuration = 5f;
    private const float FlameInterval = 0.125f, FlameLeast = 96f, FlameSpread = 640f, BreathSpeed = 4096f, BreathDuration = 3f;
    private const float CloudInterval = 0.1f, CloudSpeed = 2048f, CloudArgDuration = 20f;
    private const float BombSpeed = 6000f, BallSpeed = 4096f, BallDuration = 10f, BoltInterval = 0.1f;
    private const int SporeCloud = 96, OneCloud = 1, TwinClouds = 2;

    // orig: FireCloud_New_ (spelleff.c); _g_fTime_GasClouds (20.0) and _g_fTime_SporeCloud (5.0), their initial values
    private const float GasCloudTime = 20f, SporeCloudTime = 5f;

    // orig: StormSpell_New_ (spelleff.c); the storm's sky point lies 5,000 back toward the caster and 10,000 up
    private const float SkyBack = 5000f;
    private const double SkyRise = 10000.0;

    // orig: FireBomb_New_ (spelleff.c); what the bomb's way gets added to its y before it is set at length one again
    private const float BombLift = -1f;

    // orig: ExplosionRing_New_ (spelleff.c); the sparks go out at every 32nd step of the sine table
    private const int RingStep = 32;

    /// <summary>
    /// The storm-record kinds of <c>EFX_Init_</c>: storms 61, 62, 63, 75, 82, breaths 24, 25, 67, clouds 68, 69, 96, the fire bomb 4, balls 0, 8, 73, 74, 77. Whether
    /// <paramref name="kind"/> was one (it then answers -1, as <c>EFX_Init_</c> does for them).
    /// </summary>
    // orig: EFX_Init_ (particle.c); as the original behaves, its branches
    // C: every branch passes the kind's own low word where the others pass the flags (the signed word at the local that holds the kind)
    public bool Start(int kind, Vec3 from, Vec3 to, int owner, int target, int spell, int attach)
    {
        var word = (short)kind;
        switch (kind)
        {
            case 61 or 62 or 63:
                NewStorm(kind, from, to, new(StormInterval, StormLeast, StormSpeed, StormSpread, StormDuration), spell, owner, target, word);
                return true;
            case 75 or 82:
                NewStorm(kind, from, to, new(StormInterval, StormLeast, StormSpeed, RainSpread, RainDuration), spell, owner, target, word);
                return true;
            case 24 or 25 or 67:
                NewBreath(kind, from, to, new(FlameInterval, FlameLeast, BreathSpeed, FlameSpread, BreathDuration), spell, owner, target, word, attach);
                return true;
            case 68 or 69 or 96:
                NewCloud(kind, from, to, new(CloudInterval, FlameLeast, CloudSpeed, FlameSpread, CloudArgDuration), spell, owner, target, word,
                    kind == SporeCloud ? OneCloud : TwinClouds);
                return true;
            case 4:
                NewBomb(kind, from, to, new(FlameInterval, FlameLeast, BombSpeed, FlameSpread, BallDuration), spell, owner, target, word, attach);
                return true;
            case 0 or 8 or 73 or 74 or 77:
                NewBall(kind, from, to, new(kind == 77 ? BoltInterval : FlameInterval, FlameLeast, BallSpeed, FlameSpread, BallDuration), spell, owner, target, word, attach);
                return true;
            default:
                return false;
        }
    }

    /// <summary>The five numbers every maker takes: the time between pieces, a storm piece's least speed, the speed, the spread and the duration.</summary>
    // orig: StormSpell_New_ (spelleff.c); its five float arguments, as every maker takes them (+0x850 to +0x860)
    public readonly record struct Numbers(float Interval, float LeastSpeed, float Speed, float Spread, float Duration);

    /// <summary>A storm: its sky point 10,000 up and 5,000 back toward the caster (cut where the level is in the way), its pieces' way down at the target.</summary>
    // orig: StormSpell_New_ (spelleff.c); as the original behaves
    // C: the flat distance's VectorMagnitude_ is compared with 5,000 and the answer dropped; the sky point's y is end.y + 0 + 10,000 in the register
    public void NewStorm(int kind, Vec3 from, Vec3 to, Numbers n, int spell, int owner, int target, short word)
    {
        if (Begin(kind, from, to, n, spell, owner, target, word) is not { } r)
        {
            return;
        }
        var back = VectorMath.Delta(r.End, r.Start) with { Y = 0f };
        back = VectorMath.Scale(VectorMath.Normalized(back), SkyBack);
        var sky = new Vec3((float)((double)r.End.X + back.X), (float)((double)r.End.Y + back.Y + SkyRise), (float)((double)r.End.Z + back.Z));
        seams.LevelHit(to, ref sky);
        r.Start = sky;
        SetMatrix(r, VectorMath.Normalized(VectorMath.Delta(r.Start, r.End)));
        Count(r);
    }

    /// <summary>A breath: from the caster's mouth or hand (or chest) to the target's body, its sweep at rest.</summary>
    // orig: FireBreath_New_ (spelleff.c); as the original behaves
    public void NewBreath(int kind, Vec3 from, Vec3 to, Numbers n, int spell, int owner, int target, short word, int attach)
    {
        if (Begin(kind, from, to, n, spell, owner, target, word) is not { } r)
        {
            return;
        }
        r.Attach = attach;
        ClearCounters(r);
        aiming.Breath(r);
        Count(r);
    }

    /// <summary>
    /// A cloud: with <paramref name="clouds"/> above one, that many less one extra clouds are made first (each numbered 0); the cloud's centre starts at its
    /// caster and drifts to the target. Its duration is the kind's (spores 5, gas 20), not the number passed.
    /// </summary>
    // orig: FireCloud_New_ (spelleff.c); as the original behaves: it calls itself for the extra clouds with the same numbers and a count of 0
    public void NewCloud(int kind, Vec3 from, Vec3 to, Numbers n, int spell, int owner, int target, short word, int clouds)
    {
        if (clouds > 1)
        {
            clouds--;
            for (var i = 0; i < clouds; i++)
            {
                NewCloud(kind, from, to, n, spell, owner, target, word, 0);
            }
        }
        if (Begin(kind, from, to, n with { Duration = kind == SporeCloud ? SporeCloudTime : GasCloudTime }, spell, owner, target, word) is not { } r)
        {
            return;
        }
        r.CloudAge = 0f;
        r.Attach = clouds;
        ClearCounters(r);
        r.Centre = r.Start;
        Count(r);
    }

    /// <summary>A fire bomb: piece 0 is the bomb, thrown from the caster toward the target with a lift.</summary>
    // orig: FireBomb_New_ (spelleff.c); as the original behaves
    public void NewBomb(int kind, Vec3 from, Vec3 to, Numbers n, int spell, int owner, int target, short word, int attach)
    {
        if (Begin(kind, from, to, n, spell, owner, target, word) is not { } r)
        {
            return;
        }
        r.Attach = attach;
        ClearCounters(r);
        aiming.Breath(r);
        var bomb = Launch(r);
        bomb.Speed = 0f;
        bomb.Life = r.Speed;
        var way = VectorMath.Normalized(VectorMath.Delta(r.Start, r.End));
        bomb.Direction = VectorMath.Normalized(way with { Y = (float)((double)way.Y + BombLift) });
        Count(r);
    }

    /// <summary>A ball: piece 0 flies straight from the caster to the target at the speed; the matrix's last row is its way.</summary>
    // orig: IceBall_New_ (spelleff.c); as the original behaves
    public void NewBall(int kind, Vec3 from, Vec3 to, Numbers n, int spell, int owner, int target, short word, int attach)
    {
        if (Begin(kind, from, to, n, spell, owner, target, word) is not { } r)
        {
            return;
        }
        r.Attach = attach;
        ClearCounters(r);
        aiming.Breath(r);
        var ball = Launch(r);
        ball.Speed = r.Speed;
        ball.Life = r.Speed;
        ball.Direction = VectorMath.Normalized(VectorMath.Delta(r.Start, r.End));
        SetMatrix(r, VectorMath.Normalized(VectorMath.Delta(r.Start, r.End)));
        Count(r);
    }

    /// <summary>A ring of 32 sparks going out from a place along the ground at a speed, for a duration; each spark's frame is drawn at random.</summary>
    // orig: ExplosionRing_New_ (spelleff.c); as the original behaves. Its owner, target, spell and other numbers are left as the record had them
    // C: the frame is Random_ of the first set's frame count (FXC_GetItemData_(0), kept in _s_pAnimA), not kept below it
    // orig: _s_pAnimA (spelleff.c)
    public void NewRing(int kind, Vec3 at, float speed, float duration)
    {
        if (FreeRecord() is not { } r)
        {
            return;
        }
        r.Kind = kind;
        r.Start = at with { Z = X87.LoadStore(at.Z) };
        r.Speed = speed;
        r.Duration = duration;
        r.ClearPieces();
        r.Count = 0;
        r.Age = 0f;
        r.Timer = 0f;
        r.FrameTimer = 0f;
        var frames = seams.FrameCount(0);
        for (var i = 0; i < StormRecord.PieceCount; i++)
        {
            var p = r.Pieces[i];
            p.Flags = StormPiece.Alive;
            p.Position = r.Start;
            p.Frame = random.Next(frames);
            p.Direction = new Vec3(trig.Sine(i * RingStep), 0f, trig.Cosine(i * RingStep));
        }
        r.InUse = 1;
        effects.StormCount++;
    }

    /// <summary>Every storm record cleared and none counted (a level's start).</summary>
    // orig: StormSpell_Clear_ (spelleff.c); as the original behaves
    public void Clear()
    {
        foreach (var r in effects.Storms)
        {
            r.Clear();
        }
        effects.StormCount = 0;
    }

    // orig: StormSpell_New_, FireBreath_New_, FireCloud_New_, FireBomb_New_, IceBall_New_ (spelleff.c)
    // their shared first part: the first free record, the kind, the ends, who, the numbers, the pieces and counters cleared
    // C: the start's z goes through fld and fstp
    private StormRecord? Begin(int kind, Vec3 from, Vec3 to, Numbers n, int spell, int owner, int target, short word)
    {
        if (FreeRecord() is not { } r)
        {
            return null;
        }
        r.Kind = kind;
        r.End = to;
        r.Start = new Vec3(from.X, from.Y, X87.LoadStore(from.Z));
        r.Owner = owner;
        r.Spell = spell;
        r.Target = target;
        r.KindWord = word;
        (r.Interval, r.LeastSpeed, r.Speed, r.Spread, r.Duration) = (n.Interval, n.LeastSpeed, n.Speed, n.Spread, n.Duration);
        r.ClearPieces();
        r.Count = 0;
        r.Age = 0f;
        r.Timer = 0f;
        return r;
    }

    // the counters the makers but the storm's clear: +0x878 and +0x88C to +0x898
    // orig: FireBreath_New_, FireCloud_New_, FireBomb_New_, IceBall_New_ (spelleff.c)
    private static void ClearCounters(StormRecord r)
    {
        r.FrameTimer = 0f;
        r.SweepBack = r.Arrived = 0;
        r.Sweep = r.Age2 = 0f;
    }

    // the first record not in use, or none when 32 are counted
    // orig: StormSpell_New_ (spelleff.c); its search, which every maker repeats inline
    private StormRecord? FreeRecord()
    {
        if (effects.StormCount >= EffectTable.Slots)
        {
            return null;
        }
        foreach (var r in effects.Storms)
        {
            if (r.InUse == 0)
            {
                return r;
            }
        }
        return null;
    }

    // piece 0 set out from the start: alive, its spell, caster and target the record's, not yet moved, on frame 0
    // orig: FireBomb_New_, IceBall_New_ (spelleff.c); their piece 0
    private static StormPiece Launch(StormRecord r)
    {
        var p = r.Pieces[0];
        p.Flags = StormPiece.Alive;
        p.Spell = r.Spell;
        p.Owner = r.Owner;
        p.Target = r.Target;
        p.Frame = 0;
        p.Position = r.Start;
        p.Previous = r.Start;
        return p;
    }

    // the matrix from the way: across is (way.z, 0, -way.x), up is the way crossed with it, at length one
    // orig: StormSpell_New_, IceBall_New_ (spelleff.c); their CrossProduct_ and VectorNormalize_ (mathlib.c)
    private static void SetMatrix(StormRecord r, Vec3 way)
    {
        var side = new Vec3(way.Z, 0f, -way.X);
        r.Side = side;
        r.Up = VectorMath.Normalized(VectorMath.Cross(way, side));
        r.Forward = way;
    }

    private void Count(StormRecord r)
    {
        r.InUse = 1;
        effects.StormCount++;
    }
}
