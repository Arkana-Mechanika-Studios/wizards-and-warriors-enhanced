using WW.Core.Collision;

namespace WW.Core.Particles;

/// <summary>What a burst type does (its byte +0x18 in <c>emitters.dat</c>).</summary>
// orig: CreateEmitter_, ProcessEmitter_, AddParticle_, DestroyEmitter_ (particle.c); the bits each tests
[Flags]
public enum BurstTypeFlags : byte
{
    /// <summary>The particles leave around the burst's own direction (else around none).</summary>
    Aimed = 0x1,

    /// <summary>Its child takes its particles.</summary>
    HandsOnParticles = 0x2,

    /// <summary>Its end starts its child.</summary>
    ChildAtEnd = 0x4,

    /// <summary>It spawns a fixed number a frame (else its rate times the frame's time, at random).</summary>
    FixedCount = 0x8,
}

/// <summary>What a burst does (its byte +0x04, the caller's).</summary>
// orig: CreateEmitter_, ProcessEmitter_, UpdateParticle_ (particle.c); the bits each tests
[Flags]
public enum BurstFlags : byte
{
    /// <summary>The particles' places are kept relative to the burst (else they are spread back along its path).</summary>
    Relative = 0x1,

    /// <summary>Where it meets the level, its child takes its particles.</summary>
    HandsOnAtHit = 0x2,

    /// <summary>It does not test the level or the models.</summary>
    Unhindered = 0x4,

    /// <summary>A dying particle's child flies at that particle's speed.</summary>
    ChildKeepsSpeed = 0x10,

    /// <summary>Its child starts where it meets something, not where a particle dies.</summary>
    ChildAtHit = 0x20,

    /// <summary>Its particles bounce off the level.</summary>
    Bouncing = 0x40,
}

/// <summary>One of the 31 burst types (128 bytes each in <c>emitters.dat</c>), the fields the rules read.</summary>
/// <param name="Flags">+0x18.</param>
/// <param name="Yaw">A particle's turn about the vertical: base and spread (+0x1C, +0x20).</param>
/// <param name="Pitch">Its tilt: base and spread (+0x24, +0x28).</param>
/// <param name="Speed">Its speed: base and spread (+0x2C, +0x30).</param>
/// <param name="LifeMs">Its life: base and spread (+0x34, +0x38).</param>
/// <param name="Size">Its size: base and spread (+0x3C, +0x40).</param>
/// <param name="Rate">Particles a second: base and spread (+0x48, +0x4C).</param>
/// <param name="Gravity">Its pull a second (+0x50).</param>
/// <param name="Child">The type its end or a dying particle starts, plus one; 0 none (+0x64).</param>
/// <param name="MaxCount">It is done once it holds this many; 0 never (+0x68).</param>
/// <param name="DurationMs">Its time, 0 or less endless (+0x6C).</param>
/// <param name="FirstStepMs">A new particle's first step (+0x70).</param>
/// <param name="Picture">The effect cache's set of its pictures, -1 none (+0x74, as LoadEmitterDesc_ resolves it).</param>
/// <param name="Glow">Presentation's: the glow each particle also draws, an index of <c>g_particleAlpha</c> (0 to 15), -1 none (+0x7C, as LoadEmitterDesc_ resolves it).</param>
/// <param name="GlowSize">Presentation's: that glow's width and height (+0x44 times 8).</param>
// orig: LoadEmitterDesc_ (particle.c); _g_emitter_desc
public sealed record BurstType(BurstTypeFlags Flags, (float Base, float Spread) Yaw, (float Base, float Spread) Pitch, (float Base, float Spread) Speed,
    (int Base, int Spread) LifeMs, (int Base, int Spread) Size, (float Base, float Spread) Rate, Vec3 Gravity, int Child, int MaxCount, int DurationMs, int FirstStepMs,
    int Picture, int Glow = -1, int GlowSize = 0);

/// <summary>A particle of the bursts (60 bytes in <c>g_particlePoolArray</c>).</summary>
// orig: AddParticle_, UpdateParticle_ (particle.c); the fields as the original reads them
public sealed class BurstParticle
{
    /// <summary>+0x00, or -1.</summary>
    public int Previous { get; set; } = -1;

    /// <summary>+0x04, or -1.</summary>
    public int Next { get; set; } = -1;

    /// <summary>A byte only the drawing reads (+0x08), cleared when it starts.</summary>
    public byte Mark { get; set; }

    /// <summary>+0x0C.</summary>
    public Vec3 Position { get; set; }

    /// <summary>A second's move (+0x18).</summary>
    public Vec3 Velocity { get; set; }

    /// <summary>+0x30.</summary>
    public float Size { get; set; }

    /// <summary>Milliseconds left (+0x34).</summary>
    public int LifeMs { get; set; }

    /// <summary>Its picture's frame (+0x38).</summary>
    public int Frame { get; set; }
}

/// <summary>A live burst (92 bytes in <c>g_emitters</c>): its type, its flight from a place toward another, its particles and the spell it carries.</summary>
// orig: CreateEmitter_ (particle.c); _g_emitters, the fields as the original reads them
public sealed class Burst
{
    /// <summary>+0x00.</summary>
    public bool Used { get; set; }

    /// <summary>+0x04 (its low byte; the others are not written).</summary>
    public BurstFlags Flags { get; set; }

    /// <summary>Its first particle (+0x08), or -1.</summary>
    public int First { get; set; } = -1;

    /// <summary>+0x0C, always 4,096.</summary>
    public int MaxParticles { get; set; }

    /// <summary>+0x10.</summary>
    public int Count { get; set; }

    /// <summary>The fraction of a particle not yet spawned (+0x14).</summary>
    public float Remainder { get; set; }

    /// <summary>+0x18.</summary>
    public int Type { get; set; }

    /// <summary>+0x1C.</summary>
    public Vec3 Position { get; set; }

    /// <summary>+0x28, of length one.</summary>
    public Vec3 Direction { get; set; }

    /// <summary>The place it was aimed at (+0x34).</summary>
    public Vec3 Goal { get; set; }

    /// <summary>A frame's move along its direction (+0x40).</summary>
    public float Speed { get; set; }

    /// <summary>It spawns no more and ends with its last particle (+0x44 is 1).</summary>
    public bool Done { get; set; }

    /// <summary>A byte only the drawing reads (+0x48), cleared when it starts.</summary>
    public byte Mark { get; set; }

    /// <summary>Milliseconds left, -1 endless (+0x4C).</summary>
    public int DurationMs { get; set; }

    /// <summary>+0x50.</summary>
    public int Owner { get; set; }

    /// <summary>+0x54.</summary>
    public int Target { get; set; }

    /// <summary>+0x58.</summary>
    public int Spell { get; set; }
}

/// <summary>What the bursts call and do not own: the level's line, the models' sweep, a spell landing, and the sets' frame counts.</summary>
// new: the boundary of particle.c's emitters
public interface IBurstSeams
{
    /// <summary>The line from <paramref name="from"/> to <paramref name="to"/>: <paramref name="to"/> is cut where it meets; the flags (4: it met).</summary>
    // orig: CameraHit_ (collide.c) seam (ecx 0)
    int LevelHit(Vec3 from, ref Vec3 to);

    /// <summary>The models along the line (no body of its own, flags 0): the creature or object met (its slot), or below 0.</summary>
    // orig: SM_Model_Collide_ (smcoll.c) seam
    int ModelHit(Vec3 from, ref Vec3 to, int owner, int target);

    /// <summary>A spell lands at a place.</summary>
    // orig: SpellCollide_ (combat.c) seam
    void LandSpell(int spell, int owner, int target, Vec3 at);

    /// <summary>The number of frames of an effect cache's set.</summary>
    // orig: FXC_GetItemData_ (efxcache.c) seam
    int FrameCount(int item);
}

/// <summary>
/// The bursts of particle.c (1,024 slots, 4,096 particles): spells and the drawing start them at a place, aimed at another; each frame a burst flies, spawns
/// particles at its rate (each draws five or six of the C run time's numbers, which the bubbles share), ages them, and where it meets the level or a model it
/// lands its spell; when it ends it lands it too. The particles' looks are presentation's.
/// </summary>
// orig: CreateEmitter_, ProcessEmitter_ (particle.c); the bursts' rule half, as the original behaves
public sealed class Bursts(IReadOnlyList<BurstType> types, Func<int> crt, IBurstSeams seams)
{
    /// <summary>The burst slots.</summary>
    public const int Slots = 1024;

    /// <summary>The effect kind whose start is two bursts (the twisted master's ring).</summary>
    public const int RingKind = 51;

    // orig: EFX_Init_ (particle.c); its branch for kind 51: types 8 and 10, a rise of (1024.0, a double)
    private const int RingSparks = 8, RingBurst = 10;
    private const double RingRise = 1024.0;

    /// <summary>The particles.</summary>
    public const int PoolSize = 4096;

    // orig: CreateEmitter_ (particle.c); the slot's particle limit 0x1000 and its first remainder 0x3F4CCCCD
    private const int SlotParticles = 0x1000;
    private const float FirstRemainder = 0.8f;

    // orig: CreateEmitter_, AddParticle_, ProcessEmitter_ (particle.c); a spread's share: (rand_ % 1024 - 512) / 512
    // orig: CreateEmitter_ (particle.c); its doubles (-512.0) and (1/512)
    private const double Middle = -512.0, PerStep = 0.001953125;
    private const int Steps = 1024;

    // orig: ProcessEmitter_, UpdateParticle_ (particle.c); (0.001): milliseconds to seconds
    private const double PerMs = 0.001;

    // orig: UpdateParticle_ (particle.c); a bounce lifts the particle by (128.0) and keeps 0x3F19999A (0.6) of its speed
    private const double BounceLift = 128.0;
    private const float BounceKeep = 0.6f;

    // orig: UpdateParticle_ (particle.c); a particle with no set loops its frame past 255
    private const int LastFrame = 255;

    // orig: DirectionToRotation_ (particle.c)
    // orig: DirectionToRotation_ (particle.c); the float 0x40490FDB (pi)
    private const double Tiny = 1e-6, FullTurn = 6.2831853, HalfTurn = 3.14159265;
    private const float Pi = 3.1415927f;

    /// <summary>The bursts (<c>g_emitters</c>).</summary>
    public Burst[] All { get; } = Enumerable.Range(0, Slots).Select(_ => new Burst()).ToArray();

    /// <summary>The particles (<c>g_particlePoolArray</c>).</summary>
    public BurstParticle[] Particles { get; } = NewPool();

    /// <summary>The burst types (<c>emitters.dat</c>), which the drawing reads too.</summary>
    public IReadOnlyList<BurstType> Types => types;

    /// <summary>The first free particle (<c>g_particlePool</c>), or -1.</summary>
    public int Free { get; set; }

    // orig: InitParticlePool_ (particle.c); as the original behaves: each linked to the next, the first free
    private static BurstParticle[] NewPool() =>
        Enumerable.Range(0, PoolSize).Select(i => new BurstParticle { Previous = i - 1, Next = i + 1 < PoolSize ? i + 1 : -1 }).ToArray();

    /// <summary>Every burst ends and every particle is free (a level's load).</summary>
    // orig: InitParticlePool_, ClearParticleSystem_ (particle.c); as the original behaves
    public void Clear()
    {
        foreach (var b in All)
        {
            b.Used = false;
        }
        var fresh = NewPool();
        Array.Copy(fresh, Particles, PoolSize);
        Free = 0;
    }

    /// <summary>
    /// A burst of a type starts at a place aimed at another, at a speed a frame, carrying a spell; it may take over a list of particles, each given a new
    /// velocity (three of the C run time's numbers each). Its slot, or -1 when every slot is used.
    /// </summary>
    // orig: CreateEmitter_ (particle.c); as the original behaves
    // C: only the flags' low byte is written; the type is not checked (its callers pass a file's type); the places' z is loaded and stored through the x87
    public int Create(int type, Vec3 from, Vec3 to, float speed, BurstFlags flags, int owner, int target, int spell, int carried)
    {
        var slot = Array.FindIndex(All, b => !b.Used);
        if (slot == -1)
        {
            return -1;
        }
        var b = All[slot];
        var t = types[type];
        b.Used = true;
        b.Done = false;
        b.Flags = flags;
        b.Remainder = FirstRemainder;
        b.DurationMs = t.DurationMs > 0 ? t.DurationMs : -1;
        b.First = carried;
        b.Count = 0;
        for (var p = carried; p != -1; p = Particles[p].Next)
        {
            var yaw = Share(t.Yaw);
            var pitch = Share(t.Pitch);
            Particles[p].Velocity = VectorMath.Scale(Direction(pitch, yaw), Share(t.Speed));
            b.Count++;
        }
        b.Type = type;
        b.MaxParticles = SlotParticles;
        b.Position = @from with { Z = X87.LoadStore(@from.Z) };
        b.Direction = VectorMath.Normalized(VectorMath.Delta(from, to));
        b.Goal = to with { Z = X87.LoadStore(to.Z) };
        b.Speed = speed;
        b.Mark = 0;
        b.Owner = owner;
        b.Target = target;
        b.Spell = spell;
        return slot;
    }

    /// <summary>
    /// The ring's two bursts start 1,024 above a place: the first with its owner and target, the second carrying its spell too (it lands it where it ends).
    /// </summary>
    // orig: EFX_Init_ (particle.c); as the original behaves, its branch for kind 51: speed 0, flags 0, no particles handed over
    public void StartRing(Vec3 at, int owner, int target, int spell)
    {
        var place = at with { Y = (float)(at.Y + RingRise) };
        Create(RingSparks, place, place, 0f, 0, owner, target, -1, -1);
        Create(RingBurst, place, place, 0f, 0, owner, target, spell, -1);
    }

    // a base plus a random share of a spread: (rand_ % 1024 - 512) / 512 * spread + base, in doubles, stored as a float
    private float Share((float Base, float Spread) range) => (float)((crt() % Steps + Middle) * PerStep * range.Spread + range.Base);

    // the same with integer fields, unrounded
    private double Share((int Base, int Spread) range) => (crt() % Steps + Middle) * PerStep * range.Spread + range.Base;

    /// <summary>Each live burst's frame.</summary>
    // orig: HandleParticleEffects_ (particle.c); its last loop, as the original behaves
    public void Run(int frameMs)
    {
        foreach (var b in All)
        {
            if (b.Used)
            {
                Process(b, frameMs);
            }
        }
    }

    /// <summary>
    /// A burst's frame: it flies a step, ages its particles, spawns those its rate allows (spread back along the step unless relative), and unless unhindered,
    /// lands its spell where the step meets the level or a model; its time runs out; done with no particle left, it ends.
    /// </summary>
    // orig: ProcessEmitter_ (particle.c); as the original behaves
    public void Process(Burst b, int frameMs)
    {
        var t = types[b.Type];
        var from = b.Position;
        b.Position = VectorMath.Sum(VectorMath.Scale(b.Direction, b.Speed), b.Position);
        var to = b.Position;
        for (var p = b.First; p != -1;)
        {
            var next = Particles[p].Next;
            Age(p, b, frameMs);
            p = next;
        }
        var moved = VectorMath.Delta(from, b.Position);
        if (!b.Done)
        {
            Spawn(b, t, frameMs, moved);
            if ((b.Flags & BurstFlags.Unhindered) == 0)
            {
                Hit(b, t, from, to);
            }
        }
        if (b.DurationMs > 0)
        {
            if (b.DurationMs > frameMs)
            {
                b.DurationMs -= frameMs;
            }
            else
            {
                b.Done = true;
                b.DurationMs = 0;
            }
        }
        if (b.Done && b.First == -1)
        {
            End(b);
        }
    }

    // orig: ProcessEmitter_ (particle.c);: the count, each new particle placed back along the step and given its first
    // step; a type with a most stops at it
    // C: a fixed count leaves the step's start unset (stack garbage in the original); no type in emitters.dat has the flag, so the step is the move here
    private void Spawn(Burst b, BurstType t, int frameMs, Vec3 moved)
    {
        int count;
        var step = moved;
        if ((t.Flags & BurstTypeFlags.FixedCount) != 0)
        {
            count = X87.Chop(t.Rate.Base);
        }
        else
        {
            var seconds = frameMs * PerMs;
            var due = seconds * ((crt() % Steps + Middle) * PerStep * t.Rate.Spread + t.Rate.Base);
            var total = due + b.Remainder;
            count = X87.Chop(total);
            b.Remainder = (float)(total - count);
            moved = VectorMath.Scale(moved, (float)(1.0 / count));
            step = moved;
        }
        for (var i = 0; i < count; i++)
        {
            Add(b, t);
            if ((b.Flags & BurstFlags.Relative) == 0 && b.First != -1)
            {
                var p = Particles[b.First];
                p.Position = VectorMath.Delta(step, VectorMath.Sum(p.Position, b.Position));
                step = VectorMath.Sum(step, moved);
            }
            if (b.First != -1)
            {
                Age(b.First, b, t.FirstStepMs);
            }
            if (t.MaxCount != 0 && t.MaxCount <= b.Count)
            {
                b.Done = true;
                return;
            }
        }
    }

    // orig: ProcessEmitter_ (particle.c);: the step's line through the level and the models; where it meets, the burst
    // stands there, lands its spell, is done, and may start its child there (handing on its particles)
    private void Hit(Burst b, BurstType t, Vec3 from, Vec3 to)
    {
        var met = (seams.LevelHit(from, ref to) & 4) != 0;
        var model = seams.ModelHit(from, ref to, b.Owner, b.Target);
        if (model >= 0)
        {
            b.Target = model;
            met = true;
        }
        if (!met)
        {
            return;
        }
        b.Position = to;
        seams.LandSpell(b.Spell, b.Owner, b.Target, b.Position);
        b.Done = true;
        if ((b.Flags & BurstFlags.ChildAtHit) == 0 || t.Child == 0)
        {
            return;
        }
        if ((b.Flags & BurstFlags.HandsOnAtHit) != 0)
        {
            Create(t.Child - 1, b.Position, b.Position, 0f, b.Flags, -1, -1, -1, b.First);
            b.First = -1;
        }
        else
        {
            Create(t.Child - 1, b.Position, b.Position, 0f, 0, -1, -1, -1, -1);
        }
    }

    // orig: AddParticle_ (particle.c); as the original behaves: whether a free particle was put at the list's head, at no place yet; its velocity from the turn
    // (about the burst's own if the type is aimed), its size, life and picture's frame; five or six of the C run time's numbers
    // C: the free list's new first keeps its link back; the turn and tilt are stored as floats before they are added
    private bool Add(Burst b, BurstType t)
    {
        if (Free == -1 || b.MaxParticles <= b.Count)
        {
            return false;
        }
        var at = Free;
        var p = Particles[at];
        Free = p.Next;
        p.Previous = -1;
        p.Next = b.First;
        if (b.First != -1)
        {
            Particles[b.First].Previous = at;
        }
        b.First = at;
        p.Mark = 0;
        p.Position = default;
        var (ownPitch, ownYaw) = Rotation(b.Direction);
        var yaw = Share(t.Yaw);
        var pitch = Share(t.Pitch);
        if ((t.Flags & BurstTypeFlags.Aimed) != 0)
        {
            yaw = (float)((double)yaw + ownYaw);
            pitch = (float)((double)pitch + ownPitch);
        }
        p.Velocity = VectorMath.Scale(Direction(pitch, yaw), Share(t.Speed));
        p.Size = (float)Share(t.Size);
        p.LifeMs = X87.Chop(Share(t.LifeMs));
        if (t.Picture == -1)
        {
            p.Frame = 0;
        }
        else
        {
            var frames = seams.FrameCount(t.Picture);
            p.Frame = crt() % frames;
        }
        b.Count++;
        return true;
    }

    // orig: UpdateParticle_ (particle.c); as the original behaves: a live particle moves (bouncing if the burst says so), falls and turns its frame, losing the
    // milliseconds; one with none left leaves for the free list and may start the type's child where it would have gone next
    // C: the move takes the time left if it is shorter, the fall the whole step; a dying particle keeps its link back in the free list
    private bool Age(int at, Burst b, int ms)
    {
        var p = Particles[at];
        var t = types[b.Type];
        if (p.LifeMs > 0)
        {
            var from = p.Position;
            var seconds = (float)((ms < p.LifeMs ? ms : p.LifeMs) * PerMs);
            var position = VectorMath.Sum(p.Position, VectorMath.Scale(p.Velocity, seconds));
            p.Position = position;
            if ((b.Flags & BurstFlags.Bouncing) != 0 && (seams.LevelHit(from, ref position) & 4) != 0)
            {
                p.Velocity = p.Velocity with { Y = -p.Velocity.Y };
                p.Position = position with { Y = (float)(position.Y + BounceLift) };
                p.Velocity = VectorMath.Scale(p.Velocity, BounceKeep);
            }
            else
            {
                p.Position = position;
            }
            p.Velocity = VectorMath.Sum(p.Velocity, VectorMath.Scale(t.Gravity, (float)(ms * PerMs)));
            p.Frame++;
            if (t.Picture != -1 ? p.Frame >= seams.FrameCount(t.Picture) : p.Frame > LastFrame)
            {
                p.Frame = 0;
            }
            p.LifeMs -= ms;
            return true;
        }
        if (p.Previous != -1)
        {
            Particles[p.Previous].Next = p.Next;
        }
        else
        {
            b.First = p.Next;
        }
        if (p.Next != -1)
        {
            Particles[p.Next].Previous = p.Previous;
        }
        p.Next = Free;
        b.Count--;
        Free = at;
        if (t.Child <= 0 || (b.Flags & BurstFlags.ChildAtHit) != 0)
        {
            return false;
        }
        var ahead = VectorMath.Sum(p.Position, p.Velocity);
        var speed = (b.Flags & BurstFlags.ChildKeepsSpeed) != 0 ? (float)VectorMath.Magnitude(p.Velocity) : 0f;
        Create(t.Child - 1, p.Position, ahead, speed, b.Flags, -1, -1, -1, -1);
        return false;
    }

    // orig: DestroyEmitter_ (particle.c); as the original behaves: a type that starts its child at the end starts it a step ahead (handing on the particles if
    // it says so); the particles left go back to the free list; the spell lands where the burst is; the slot is freed
    private void End(Burst b)
    {
        var t = types[b.Type];
        var handed = -1;
        if (t.Child > 0 && (t.Flags & BurstTypeFlags.ChildAtEnd) != 0)
        {
            handed = (t.Flags & BurstTypeFlags.HandsOnParticles) != 0 ? b.First : -1;
            var ahead = VectorMath.Sum(b.Position, b.Direction);
            Create(t.Child - 1, b.Position, ahead, 0f, BurstFlags.Relative, -1, -1, -1, handed);
        }
        if (handed == -1 && b.First != -1)
        {
            var last = b.First;
            while (Particles[last].Next != -1)
            {
                last = Particles[last].Next;
            }
            Particles[last].Next = Free;
            Free = b.First;
            b.First = -1;
        }
        seams.LandSpell(b.Spell, b.Owner, b.Target, b.Position);
        b.Used = false;
    }

    // orig: RotationToDirection_ (particle.c); as the original behaves: (-sin yaw cos pitch, sin pitch, cos yaw cos pitch)
    private static Vec3 Direction(float pitch, float yaw)
    {
        var cosPitch = X87.Cos(pitch);
        return new Vec3((float)(cosPitch * -X87.Sin(yaw)), (float)X87.Sin(pitch), (float)(X87.Cos(yaw) * cosPitch));
    }

    // orig: DirectionToRotation_ (particle.c); as the original behaves: the tilt is asin y; the turn atan(-x / z), a turn or a half added by the quadrant;
    // with z within a millionth of 0, pi or 0 by the sign of x
    // C: the turn is stored as a float before the quadrant's addition; NaNs take the atan branch (z) and pi (x)
    private static (float Pitch, float Yaw) Rotation(Vec3 d)
    {
        var pitch = (float)X87.Asin(d.Y);
        float yaw;
        if (X87.Above(d.Z, Tiny) || X87.Below(d.Z, -Tiny))
        {
            yaw = (float)X87.Atan2(-d.X / (double)d.Z, 1.0);
            if (X87.Below(d.Z, -Tiny))
            {
                yaw = (float)(yaw + HalfTurn);
            }
            else if (X87.Above(d.X, Tiny))
            {
                yaw = (float)(yaw + FullTurn);
            }
        }
        else
        {
            yaw = X87.Above(0, d.X) ? 0f : Pi;
        }
        return (pitch, yaw);
    }
}
