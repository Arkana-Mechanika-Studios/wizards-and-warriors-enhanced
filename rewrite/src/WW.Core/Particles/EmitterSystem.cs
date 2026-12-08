using WW.Core.Collision;

namespace WW.Core.Particles;

/// <summary>
/// The emitters the spells and the drawing start (64 slots, 2,048 particles) and the props' own: each frame they spawn particles at their interval and move,
/// fade and end them. Every spawned particle draws the game's random numbers (its speed and size, its direction or turn, its scatter, its picture), and a
/// particle that dies or meets the level may start a child emitter, which draws one more: so the emitters' state is the rules', as the seed is. What they
/// look like is presentation's.
/// </summary>
// orig: jp_CreateEmitter_, jp_HandleEmitter_, jp_ProcessEmitters_ (jhp_part.c); the emitters' rule half, as the original behaves
// the drawing (jp_DrawEmitters_, jp_DrawEmitter_) is presentation's
public sealed class EmitterSystem(GameRandom random, IParticleSeams seams)
{
    /// <summary>The emitter slots.</summary>
    public const int Slots = 64;

    /// <summary>The particles they share.</summary>
    public const int PoolSize = 2048;

    // orig: jp_CreateEmitter_ (jhp_part.c); handles count from 1 and wrap back to 1 here
    private const int IdWrap = 0xFFFFFFF;

    // orig: jp_CreateEmitter_ (jhp_part.c); (1000.0) and (0.001): the first spawn's random phase, in thousandths
    private const float PhaseSteps = 1000f, PhaseStep = 0.001f;

    // orig: jp_HandleEmitter_ (jhp_part.c); (2.0) the bounce
    private const float Rebound = 2f;
    private const double BounceSpeed = 0.8;

    // orig: jp_HandleEmitter_ (jhp_part.c); (-1.0): a particle spawned i intervals ago starts its stage that much behind
    private const float Behind = -1f;

    // orig: jp_HandleEmitter_ (jhp_part.c); a turning particle's start: Random_(0x3FF) steps, Random_(0x8000) times
    private const int AngleRange = 0x3FF, TiltRange = 0x8000, TurnMask = 0x3FF;
    private const float TiltStep = 3.0517578125e-05f, QuarterTurn = 1.57f;

    // orig: jp_CreateDirVec_, jp_AdjustBase_ (jhp_part.c); a random direction is 512 - Random_(1024) per axis
    private const int AxisRange = 1024, AxisMiddle = 512;
    private const float ConeStep = 0.01f;

    // orig: jp_ProcessEmitters_ (jhp_part.c); (16.0) and (0.0625): the pictures move 16 frames a second
    private const float FramesPerSecond = 16f, SecondsPerFrame = 0.0625f;

    // orig: jp_UpdateEmitterData_ (jhp_part.c); the bits of its second argument
    private const int MoveTo = 1, TurnTo = 2, Stop = 4, Hold = 0x10, Release = 0x20;

    /// <summary>The emitters (<c>g_jEmitterList</c>).</summary>
    public Emitter[] Emitters { get; } = Enumerable.Range(0, Slots).Select(_ => new Emitter()).ToArray();

    /// <summary>The particles the emitters share.</summary>
    public ParticlePool Pool { get; private set; } = new(PoolSize);

    /// <summary>The next emitter's handle (<c>s_jEmitID</c>).</summary>
    public int NextId { get; set; } = 1;

    /// <summary>The seconds not yet counted as picture frames (<c>s_jAnimAccum</c>).</summary>
    public float FrameSeconds { get; set; }

    /// <summary>The picture frames this frame moves (<c>s_jnumFrames</c>).</summary>
    public int Frames { get; set; }

    /// <summary>The props' emitters, run after these.</summary>
    public PropEmitters Props { get; } = new();

    /// <summary>Every emitter and particle is freed and the handles start over.</summary>
    // orig: jp_ResetEmitterSys_ (jhp_part.c); as the original behaves
    public void Reset()
    {
        Pool = new ParticlePool(PoolSize);
        for (var i = 0; i < Slots; i++)
        {
            Emitters[i] = new Emitter();
        }
        NextId = 1;
    }

    /// <summary>
    /// An emitter of a type starts at a place (along the caller's direction if its type is steered), with up to three pictures (-1: the type's), its sizes and
    /// speeds scaled: its handle, or 0 when the type is unknown or every slot is used. It draws one random number, its first spawn's phase.
    /// </summary>
    // orig: jp_CreateEmitter_ (jhp_part.c); as the original behaves
    // C: the type is compared signed against 31: a negative one reads before the table; no caller passes one, so it is refused here
    public int Create(int type, Vec3 at, Vec3 direction, int texture0, int texture1, int texture2, float scale, EmitterFlags flags)
    {
        if (type is < 0 or >= EmitterType.Count)
        {
            return 0;
        }
        var e = NewEmitter();
        if (e is null)
        {
            return 0;
        }
        var t = EmitterType.All[type];
        e.Type = t.Number;
        e.Flags = t.Flags;
        e.MaxParticles = t.MaxParticles;
        e.Direction = VectorMath.Normalized((e.Flags & EmitterFlags.Steered) != 0 ? direction : t.Direction);
        e.Spread = t.Spread;
        e.Scatter = X87.Chop((double)t.Scatter * scale);
        e.Life = t.Life;
        e.Gravity = (float)((double)t.Gravity * scale);
        e.Interval = t.Interval;
        t.StageTimes.CopyTo(e.StageTimes, 0);
        e.Speed = X87.Chop((double)t.Speed * scale);
        e.SpeedSpread = X87.Chop((double)t.SpeedSpread * scale);
        e.Size = X87.Chop((double)t.Size * scale);
        e.SizeSpread = X87.Chop((double)t.SizeSpread * scale);
        e.Child = t.Child;
        e.TextureCount = TakeTextures(e, t, [texture0, texture1, texture2]);
        e.Count = 0;
        e.First = -1;
        e.Accumulator = (float)(random.Next(X87.Chop((double)e.Interval * PhaseSteps)) * (double)PhaseStep);
        e.Position = at;
        e.Flags |= EmitterFlags.Used | flags;
        e.Id = NextId;
        NextId++;
        if (NextId >= IdWrap)
        {
            NextId = 1;
        }
        return e.Id;
    }

    /// <summary>The pictures an emitter takes: the caller's, or its type's where the caller's is -1, up to the first -1; how many.</summary>
    // orig: jp_CreateEmitter_ (jhp_part.c), PropEFX_CreateEmitter_ (propefx.c); their loop, as the original behaves
    // C: the -1 that ends the list is written; the slots after it keep the cleared record's 0
    internal static int TakeTextures(Emitter e, EmitterType t, int[] asked)
    {
        var count = 0;
        for (var k = 0; k < 3; k++)
        {
            e.Textures[k] = asked[k] != -1 ? asked[k] : t.Textures[k];
            if (e.Textures[k] == -1)
            {
                break;
            }
            count++;
        }
        return count;
    }

    // orig: jp_NewEmitter_ (jhp_part.c); as the original behaves: the first slot not in use, cleared and marked used, or none
    private Emitter? NewEmitter()
    {
        for (var i = 0; i < Slots; i++)
        {
            if ((Emitters[i].Flags & EmitterFlags.Used) == 0)
            {
                Emitters[i] = new Emitter { Flags = EmitterFlags.Used };
                return Emitters[i];
            }
        }
        return null;
    }

    /// <summary>The emitter with a handle, or none (0 is none).</summary>
    // orig: jp_EmitterFrom_uID_ (jhp_part.c); as the original behaves
    public Emitter? Find(int id)
    {
        if (id == 0)
        {
            return null;
        }
        return Emitters.FirstOrDefault(e => (e.Flags & EmitterFlags.Used) != 0 && e.Id == id);
    }

    /// <summary>
    /// An effect moves (1), turns (2), stops (4), holds (0x10) or releases (0x20) its emitter. A move takes the particles along if the emitter carries them; a fixed
    /// emitter does not move.
    /// </summary>
    // orig: jp_UpdateEmitterData_ (jhp_part.c); as the original behaves
    // C: the direction's x is loaded and stored through the x87 (fld, fstp), y and z are copied
    public void Update(int id, int what, Vec3 place, Vec3 direction)
    {
        var e = Find(id);
        if (e is null)
        {
            return;
        }
        if ((what & Stop) != 0)
        {
            e.Life = 0f;
            return;
        }
        if ((what & MoveTo) != 0 && (e.Flags & EmitterFlags.Fixed) == 0)
        {
            if ((e.Flags & EmitterFlags.CarriesParticles) != 0)
            {
                CarryParticles(e, VectorMath.Delta(e.Position, place));
            }
            e.Position = place;
        }
        if ((what & TurnTo) != 0)
        {
            e.Direction = VectorMath.Normalized(direction with { X = X87.LoadStore(direction.X) });
        }
        if ((what & Hold) != 0)
        {
            e.Flags |= EmitterFlags.Held;
        }
        if ((what & Release) != 0)
        {
            e.Flags &= ~EmitterFlags.Held;
        }
    }

    // orig: jp_MoveBits_ (jhp_part.c); as the original behaves: each particle of the list moves by the step
    private void CarryParticles(Emitter e, Vec3 step)
    {
        for (var p = e.First; p != -1; p = Pool.Items[p].Next)
        {
            Pool.Items[p].Position = VectorMath.Sum(step, Pool.Items[p].Position);
        }
    }

    /// <summary>The frame's emitters: the picture frames the seconds make, each live emitter, then the props'.</summary>
    // orig: jp_ProcessEmitters_ (jhp_part.c); as the original behaves
    // C: the sum is stored as a float but multiplied unrounded; floor_ then the chop
    public void Process(float seconds)
    {
        var sum = (double)seconds + FrameSeconds;
        FrameSeconds = (float)sum;
        Frames = X87.Chop(X87.Floor(sum * FramesPerSecond));
        if (Frames != 0)
        {
            FrameSeconds = (float)(FrameSeconds - Frames * (double)SecondsPerFrame);
        }
        foreach (var e in Emitters)
        {
            if ((e.Flags & EmitterFlags.Used) != 0)
            {
                Handle(e, Frames, Pool, seconds);
            }
        }
        Props.Animate(this, seconds);
    }

    /// <summary>
    /// One emitter's frame over its pool: its particles age through their stages and move (falling, bouncing, stopping at the level, or turning), those past
    /// their last stage end (starting the child emitter); then, while it lives, the particles its interval allows start; its life runs down. Whether it lives on;
    /// one that does not frees its particles and its slot.
    /// </summary>
    // orig: jp_HandleEmitter_ (jhp_part.c); as the original behaves
    public bool Handle(Emitter e, int frames, ParticlePool pool, float seconds)
    {
        if (e.Flags != 0)
        {
            e.Accumulator = (float)((double)seconds + e.Accumulator);
            if (!X87.Below(0, e.Life) && e.Count == 0)
            {
                if ((e.Flags & EmitterFlags.Lasting) == 0)
                {
                    e.Flags &= ~EmitterFlags.Used;
                }
            }
            else
            {
                MoveParticles(e, frames, pool, seconds);
                if (Spawn(e, pool, seconds))
                {
                    SpendLife(e, seconds);
                }
            }
        }
        if ((e.Flags & EmitterFlags.Used) != 0)
        {
            return true;
        }
        var p = e.First;
        while (p != -1)
        {
            var first = e.First;
            p = pool.Give(p, ref first);
            e.First = first;
        }
        e.Flags = 0;
        e.Count = 0;
        return false;
    }

    // orig: jp_HandleEmitter_ (jhp_part.c);: the life runs down unless it lasts or is endless
    private static void SpendLife(Emitter e, float seconds)
    {
        if ((e.Flags & (EmitterFlags.Lasting | EmitterFlags.Endless)) == 0)
        {
            e.Life = (float)(e.Life - (double)seconds);
        }
    }

    // orig: jp_HandleEmitter_ (jhp_part.c);: each particle's stage, motion and picture
    private void MoveParticles(Emitter e, int frames, ParticlePool pool, float seconds)
    {
        var at = e.First;
        while (at != -1)
        {
            var p = pool.Items[at];
            p.StageTime = (float)(p.StageTime - (double)seconds);
            // C: the stage is only tested once the time has run past it; a particle whose time still runs lives on whatever its stage
            if (!X87.Below(0, p.StageTime))
            {
                p.Stage++;
                ParticleSteps.NextStages(e, p);
                if (p.Stage > 2)
                {
                    if ((e.Flags & (EmitterFlags.Lasting | EmitterFlags.StopsAtLevel)) == 0 && e.Child != -1)
                    {
                        Create(e.Child, p.Position, default, -1, -1, -1, 1f, 0);
                    }
                    var first = e.First;
                    at = pool.Give(at, ref first);
                    e.First = first;
                    e.Count--;
                    continue;
                }
            }
            ParticleSteps.SetOpacity(e, p);
            p.Age = (float)((double)seconds + p.Age);
            if ((e.Flags & (EmitterFlags.Cone | EmitterFlags.Ring)) != 0)
            {
                Turn(e, p, seconds);
            }
            else
            {
                Fly(e, p, seconds);
            }
            if ((e.Flags & EmitterFlags.StillPictures) == 0)
            {
                p.Frame += frames;
                var count = seams.FrameCount(e.Textures[p.Texture]);
                // C: idiv by the set's frame count: a set of no frames would fault; here the frame stays
                p.Frame = count == 0 ? p.Frame : p.Frame % count;
            }
            at = p.Next;
        }
    }

    // orig: jp_HandleEmitter_ (jhp_part.c);: a straight particle moves and falls; it bounces off or stops at the level
    private void Fly(Emitter e, Particle p, float seconds)
    {
        var from = p.Position;
        var step = VectorMath.Scale(p.Direction, (float)((double)p.Speed * seconds));
        var to = VectorMath.Sum(p.Position, step);
        p.Position = to with { Y = (float)(to.Y - ParticleSteps.Fall(e, p, seconds)) };
        if ((e.Flags & EmitterFlags.Bounces) != 0)
        {
            Bounce(e, p, from);
        }
        else if ((e.Flags & EmitterFlags.StopsAtLevel) != 0)
        {
            var position = p.Position;
            var met = Line(e, from, ref position, out var normal);
            p.Position = position;
            if ((met & 4) != 0)
            {
                p.Stage = 2;
                p.StageTime = 0f;
                if ((e.Flags & EmitterFlags.Lasting) == 0 && e.Child != -1)
                {
                    var child = Create(e.Child, p.Position, default, -1, -1, -1, 1f, 0);
                    Update(child, TurnTo, normal, normal);
                }
            }
        }
    }

    // orig: jp_HandleEmitter_ (jhp_part.c);: the line from where it was; where it met, it is thrown back along the normal
    // by twice its depth past the plane, takes that way, slows to 0.8 and its age starts over; then the line from the plane to its new place, whose answer is not read
    // C: each dot product adds y and x first, then z; the depth's sign is flipped after the difference, then doubled
    private void Bounce(Emitter e, Particle p, Vec3 from)
    {
        var past = p.Position;
        var position = p.Position;
        var met = Line(e, from, ref position, out var normal);
        p.Position = position;
        if ((met & 4) == 0)
        {
            return;
        }
        var depth = -(VectorMath.Dot(past, normal) - VectorMath.Dot(p.Position, normal)) * Rebound;
        var push = VectorMath.Scale(normal, (float)depth);
        var plane = p.Position;
        p.Position = VectorMath.Sum(p.Position, push);
        p.Direction = VectorMath.Normalized(VectorMath.Delta(plane, p.Position));
        p.Speed = (float)(p.Speed * BounceSpeed);
        p.Age = 0f;
        position = p.Position;
        Line(e, plane, ref position, out _);
        p.Position = position;
    }

    // orig: jp_HandleEmitter_ (jhp_part.c); the emitter's flag 0x4000 picks CameraHitWater_ over CameraHit_
    private int Line(Emitter e, Vec3 from, ref Vec3 to, out Vec3 normal) =>
        (e.Flags & EmitterFlags.StopsAtWater) != 0 ? seams.WaterHit(from, ref to, out normal) : seams.LevelHit(from, ref to, out normal);

    // orig: jp_HandleEmitter_ (jhp_part.c);: a turning particle's radius grows by its fall and its angle by its speed,
    // kept below 1,024 with its fraction
    // C: the angle's sum is floored unrounded, the fraction taken from its float; the radius adds the unrounded fall
    private void Turn(Emitter e, Particle p, float seconds)
    {
        var angle = (double)p.Speed * seconds + p.Angle;
        p.Radius = (float)(ParticleSteps.Fall(e, p, seconds) + p.Radius);
        var whole = X87.Chop(X87.Floor(angle));
        var fraction = (float)((float)angle - (double)whole);
        p.Angle = (float)((whole & TurnMask) + (double)fraction);
        ParticleSteps.SetTurningPlace(e, p);
    }

    // orig: jp_HandleEmitter_ (jhp_part.c);: while it lives and its time reaches an interval, the particles that time
    // allows; false when no interval has passed (the life is then not spent this frame)
    private bool Spawn(Emitter e, ParticlePool pool, float seconds)
    {
        if (X87.AboveOrEqual(0, e.Life) || X87.Below(e.Accumulator, e.Interval))
        {
            return true;
        }
        var due = X87.Chop(X87.Floor((double)e.Accumulator / e.Interval));
        if (due == 0)
        {
            return false;
        }
        if ((e.Flags & EmitterFlags.Held) != 0)
        {
            for (var i = 0; i < due; i++)
            {
                e.Accumulator = (float)(e.Accumulator - (double)e.Interval);
            }
            return true;
        }
        for (var i = 0; i < due; i++)
        {
            if (e.MaxParticles <= e.Count)
            {
                continue;
            }
            var at = pool.Take();
            if (at == -1)
            {
                continue;
            }
            e.Accumulator = (float)(e.Accumulator - (double)e.Interval);
            var p = pool.Items[at];
            p.Previous = -1;
            p.Next = e.First;
            if (e.First != -1)
            {
                pool.Items[e.First].Previous = at;
            }
            var ago = (double)i * e.Interval;
            e.First = at;
            e.Count++;
            p.Age = (float)ago;
            p.Stage = 0;
            p.StageTime = (float)(ago * Behind);
            ParticleSteps.NextStages(e, p);
            if (p.Stage > 2)
            {
                var first = e.First;
                pool.Give(at, ref first);
                e.First = first;
                e.Count--;
                continue;
            }
            Start(e, p, seconds);
        }
        return true;
    }

    // orig: jp_HandleEmitter_ (jhp_part.c);: a new particle's opacity, speed, size, way and picture, in the original's
    // order of random draws
    private void Start(Emitter e, Particle p, float seconds)
    {
        ParticleSteps.SetOpacity(e, p);
        if ((e.Flags & EmitterFlags.Steered) == 0)
        {
            var r = random.Next(e.SpeedSpread * 2);
            p.Speed = unchecked(e.SpeedSpread - r + e.Speed);
        }
        else
        {
            p.Speed = e.Speed;
            p.Swing = e.SpeedSpread;
            e.SpeedSpread = -e.SpeedSpread;
        }
        var s = random.Next(e.SizeSpread * 2);
        p.Size = unchecked(e.SizeSpread - s + e.Size);
        if ((e.Flags & (EmitterFlags.Cone | EmitterFlags.Ring)) == 0)
        {
            p.Direction = NewDirection(e);
            var step = VectorMath.Scale(p.Direction, (float)((double)p.Speed * p.Age));
            var start = VectorMath.Sum(e.Position, step);
            p.Position = start with { Y = (float)(start.Y - ParticleSteps.Fall(e, p, seconds)) };
            if ((e.Flags & EmitterFlags.Steered) == 0 && e.Scatter != 0)
            {
                p.Position = Scattered(e, p.Position);
            }
        }
        else
        {
            StartTurning(e, p, seconds);
        }
        p.Texture = random.Next(e.TextureCount);
        p.Frame = random.Next(seams.FrameCount(e.Textures[p.Texture]));
    }

    // orig: jp_HandleEmitter_ (jhp_part.c);: a turning particle's angle, radius and tilt
    // C: the angle's sine and cosine are read from gSin and gCos into locals no one reads; a radius whose bits are below 1.0f's (a negative one too) is 1
    private void StartTurning(Emitter e, Particle p, float seconds)
    {
        p.Angle = random.Next(AngleRange);
        var r = random.Next(e.Spread * 2);
        var radius = (float)(unchecked(e.Spread - r) + (double)e.Direction.X);
        var tilt = random.Next(TiltRange);
        if ((e.Flags & EmitterFlags.Cone) != 0)
        {
            var c = (float)X87.Cos((double)tilt * TiltStep * QuarterTurn);
            var lean = (1.0 - c) * radius;
            p.Offset = (float)(random.Next(2) != 0 ? lean : -lean);
            radius = (float)(radius * (double)c);
            if (X87.BitsBelow(radius, 1f))
            {
                radius = 1f;
            }
        }
        else if ((e.Flags & EmitterFlags.Ring) != 0)
        {
            p.Offset = (float)(tilt * (double)TiltStep);
            if ((e.Flags & EmitterFlags.OneWay) == 0 && random.Next(2) != 0)
            {
                p.Offset = -p.Offset;
            }
        }
        else
        {
            ParticleSteps.SetTurningPlace(e, p);
            return;
        }
        p.Radius = (float)(ParticleSteps.Fall(e, p, seconds) + radius);
        ParticleSteps.SetTurningPlace(e, p);
    }

    // orig: jp_CreateDirVec_ (jhp_part.c); as the original behaves: an aimed emitter's particle leaves within its cone (a random direction's part across
    // the emitter's, then a random share of the spread toward it), another's in any direction
    // C: the cross part is the direction minus the emitter's scaled by their dot (y, x, z order), rounded at each store
    private Vec3 NewDirection(Emitter e)
    {
        var any = RandomAxes();
        if ((e.Flags & EmitterFlags.Aimed) == 0)
        {
            return VectorMath.Normalized(any);
        }
        var dot = (double)any.Y * e.Direction.Y + (double)any.X * e.Direction.X + (double)any.Z * e.Direction.Z;
        var across = VectorMath.Normalized(VectorMath.Sum(any, VectorMath.Scale(e.Direction, (float)-dot)));
        var away = VectorMath.Delta(e.Direction, across);
        var length = (float)VectorMath.Magnitude(away);
        away = VectorMath.Normalized(away);
        var share = random.Next(e.Spread);
        away = VectorMath.Scale(away, (float)((double)share * ConeStep * length));
        return VectorMath.Normalized(VectorMath.Sum(e.Direction, away));
    }

    // orig: jp_AdjustBase_ (jhp_part.c); as the original behaves: a scattered start moves a random distance below the scatter in a random direction
    private Vec3 Scattered(Emitter e, Vec3 at)
    {
        if (e.Scatter <= 0)
        {
            return at;
        }
        var distance = random.Next(e.Scatter);
        if (distance == 0)
        {
            return at;
        }
        var step = VectorMath.Scale(VectorMath.Normalized(RandomAxes()), distance);
        return VectorMath.Sum(step, at);
    }

    // orig: jp_CreateDirVec_, jp_AdjustBase_ (jhp_part.c); 512 - Random_(1024) for x, y and z in turn
    private Vec3 RandomAxes()
    {
        float x = AxisMiddle - random.Next(AxisRange);
        float y = AxisMiddle - random.Next(AxisRange);
        float z = AxisMiddle - random.Next(AxisRange);
        return new Vec3(x, y, z);
    }
}
