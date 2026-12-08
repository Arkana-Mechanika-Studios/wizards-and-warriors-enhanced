using WW.Core.Camera;
using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Physics;
using WW.Core.SpellAnimation;

namespace WW.Core.Particles;

/// <summary>
/// The particle trails (effect kinds 1, 3, 5 and 39): a head that leaves its caster along the facing it was told with, homes on its victim, and at each step
/// leaves a set of points scattered round it (three of the game's random numbers a point) that age and rise (one a point a step). It lands its spell where it
/// meets the level, a tree wall, the ground, a model or its target's plane; past its reach from the caster it ends without landing. Its drawing draws one
/// random number for each glow sprite in front of the view, and frees the trail once no set is left.
/// </summary>
// orig: EFX_Init_ (particle.c); its branches for kinds 39, 5, 3 and 1, as the original behaves
// orig: InitParticleTrail_, NewParticleTrailSet_, AdvanceParticleTrail_ (particle.c)
// orig: Particle_Trail_Track_, ThrottleParticleTrail_, Check_Max_Distance_ (particle.c)
// orig: HandleParticleEffects_, DrawParticleTrail_, DrawParticleEffects_ (particle.c); their trail loops
public sealed class ParticleTrails(CreatureTable creatures, IReadOnlyList<SpellFacts> spells, GameRandom random, IEffectSeams seams)
{
    /// <summary>The trails' slots (<c>g_particleTrail</c>).</summary>
    public const int Count = 8;

    /// <summary>The trails by slot.</summary>
    public ParticleTrail[] All { get; } = [.. Enumerable.Range(0, Count).Select(_ => new ParticleTrail())];

    // orig: EFX_Init_ (particle.c); InitParticleTrail_'s arguments: the glow trails' and kind 1's spread, sets, points, rise and look
    private const int GlowSpread = 1536, GlowPoints = 8, GlowRise = 4, GlowLook = 3;
    private const int PlainSpread = 256, PlainPoints = 16, PlainRise = 1, PlainLook = 2;
    private const int Sets = 16;
    private const float StepLength = 256f;

    // orig: EFX_Init_ (particle.c); the effect cache's sets of the glow sprites (+0x302D0) and kind 1's landing (+0x302CC)
    private const int KindOne = 1, Kind39Pictures = 0x2C, Kind5Pictures = 0x2B, Kind3Pictures = 0x2D, BurstLanding = 4;

    // orig: InitParticleTrail_ (particle.c); the speed's scale (the double 0.001) and the glow sprites' size (0x43000000)
    private const double StepRateScale = 0.001;
    private const float GlowSize = 128f;

    // orig: ThrottleParticleTrail_ (particle.c); the double 45.0 that turns time_throttle back into milliseconds
    private const double ThrottleUnit = 45.0;

    // orig: Particle_Trail_Track_ (particle.c); the cone -1.0 its caller passes taken as 0.9 (0x3F666666), the chest 0.75
    private const float HomingCone = 0.9f;
    private const double ChestShare = 0.75;

    // orig: Particle_Trail_Track_ (particle.c); the spells whose victim it aims at the feet (their external ids), and the creature spells' start
    private const int AimLow1 = 11, AimLow2 = 15, CreatureSpells = 1000;

    // orig: _gSpellData (spells.c); with no spell (-1) the trail reads the word 0x10 before the table (4 in the EXE; nothing writes it)
    private const int NoSpellReads = 4;

    // orig: AdvanceParticleTrail_, DrawParticleTrail_ (particle.c); a sprite's size draw Random_(8), the near limit (0x40A00000)
    private const int SpriteSizes = 8;
    private const float NearLimit = 5f;

    // orig: HandleParticleEffects_ (particle.c); the burst its landing starts (CreateEmitter_ type 0)
    private const int LandingBurst = 0;

    /// <summary>Whether an effect kind is a trail's.</summary>
    // orig: EFX_Init_ (particle.c); the jump table's branches that make a trail
    public static bool Makes(int kind) => kind is 1 or 3 or 5 or 39;

    /// <summary>
    /// A trail starts in the first free slot: from a place along the facing's third row toward a target point, its first set made and drawn by the camera of
    /// the moment; then its owner, victim, spell, flags and kind are set. The slot, or -1.
    /// </summary>
    // orig: EFX_Init_ (particle.c); its branches for kinds 39, 5, 3 and 1; speed g_VelocityInitArray[kind]
    // C: the first set is made and drawn before the owner, victim, flags and kind are written: it reads those of the slot's last trail (the model test's victim
    // C: is then overwritten); its hit mark is cleared after
    public int Start(int kind, Vec3 from, Mat3 facing, Vec3 to, int owner, int target, int spell, short flags, CameraState camera)
    {
        var slot = Array.FindIndex(All, t => !t.InUse);
        if (slot == -1)
        {
            return -1;
        }
        var t = All[slot];
        if (kind == KindOne)
        {
            Init(t, from, facing, to, PlainSpread, PlainPoints, PlainRise, PlainLook, EffectMaking.Speed(kind));
            t.Landing = BurstLanding;
        }
        else
        {
            Init(t, from, facing, to, GlowSpread, GlowPoints, GlowRise, GlowLook, EffectMaking.Speed(kind));
            t.Pictures = kind switch { 39 => Kind39Pictures, 5 => Kind5Pictures, _ => Kind3Pictures };
        }
        NewSet(t);
        Draw(t, camera);
        t.Owner = owner;
        t.Victim = target;
        t.Spell = spell;
        t.Hit = 0;
        t.Flags = (ushort)flags;
        t.Kind = (short)kind;
        return slot;
    }

    /// <summary>A trail's fields at its start: its clock, look, scatter, sets, points, step, heading and the plane through its target point.</summary>
    // orig: InitParticleTrail_ (particle.c); as the original behaves. Vec3_Normalize_, VectorScale_, VectorInverseCopy_ (C#)
    // C: the step is the facing's third row (not made unit) times 256; the plane's distance adds x and y first, then z
    public static void Init(ParticleTrail t, Vec3 from, Mat3 facing, Vec3 to, int spread, int points, int rise, int look, float speed)
    {
        var row = new Vec3(facing.M20, facing.M21, facing.M22);
        t.Newest = 0;
        t.Clock = 0f;
        t.StepCarry = 0f;
        t.Look = look;
        t.StepLength = StepLength;
        t.Spread = spread;
        t.SetCount = Sets;
        t.PointCount = points;
        t.Rise = rise;
        t.StepRate = (float)(speed * StepRateScale);
        t.Direction = VectorMath.NormalizedByInverse(row);
        t.Velocity = VectorMath.Scale(row, StepLength);
        t.Head = from;
        t.InUse = true;
        t.Hit = 0;
        t.Back = from;
        t.PlaneNormal = VectorMath.Negated(row);
        t.PlaneDistance = (float)((double)to.X * t.PlaneNormal.X + (double)to.Y * t.PlaneNormal.Y + (double)to.Z * t.PlaneNormal.Z);
        if (look == GlowLook)
        {
            t.SpriteSize = GlowSize;
            t.PictureFrame = 0;
        }
        t.Landing = 0;
    }

    /// <summary>
    /// The head steps on and a free set takes its place and points scattered round it (x, y, z each the game's random number below the spread, less half of
    /// it); then the step is tested: against the target's plane, or the models (a glow trail meets only its victim, kind 1 any model, which becomes its victim).
    /// </summary>
    // orig: NewParticleTrailSet_ (particle.c); as the original behaves. SM_Model_Collide_ (smcoll.c) seam, no body, flags 0x10 or 0
    // C: the plane is tested one more step ahead, in extended precision: hit when that point's side is at or behind the plane; the model test's end is a copy
    public void NewSet(ParticleTrail t)
    {
        var half = t.Spread >> 1;
        var r = 0;
        while (r < t.SetCount && t.Sets[r].Age != 0)
        {
            r++;
        }
        if (r == t.SetCount)
        {
            return;
        }
        t.Newest = r;
        var set = t.Sets[r];
        set.Age = 1;
        var old = t.Head;
        t.Head = VectorMath.Sum(t.Velocity, t.Head);
        set.Head = t.Head;
        for (var j = 0; j < t.PointCount; j++)
        {
            var x = (float)((double)(random.Next(t.Spread) - half) + t.Head.X);
            var y = (float)((double)(random.Next(t.Spread) - half) + t.Head.Y);
            var z = (float)((double)(random.Next(t.Spread) - half) + t.Head.Z);
            set.Points[j] = new Vec3(x, y, z);
        }
        if ((t.Flags & EffectFlags.EndsAtTargetPlane) != 0)
        {
            var side = ((double)t.Head.X + t.Velocity.X) * t.PlaneNormal.X + ((double)t.Head.Y + t.Velocity.Y) * t.PlaneNormal.Y
                + ((double)t.Head.Z + t.Velocity.Z) * t.PlaneNormal.Z;
            if (side - t.PlaneDistance <= 0.0)
            {
                t.Hit = 1;
            }
            return;
        }
        var to = t.Head;
        if (t.Look == GlowLook)
        {
            var met = seams.ModelHit(null, old, ref to, t.Owner, t.Victim, ModelFlagsGlow, out _);
            t.Hit = (byte)(met != -1 && met == t.Victim ? 1 : 0);
            return;
        }
        var hit = seams.ModelHit(null, old, ref to, t.Owner, t.Victim, 0, out _);
        if (hit == -1)
        {
            t.Hit = 0;
            return;
        }
        t.Victim = hit == -2 ? -1 : hit;
        t.Hit = 1;
    }

    // orig: NewParticleTrailSet_ (particle.c); SM_Model_Collide_'s flags for a glow trail
    private const int ModelFlagsGlow = 0x10;

    /// <summary>Every live set ages a step (one that reaches the set count is freed) and each point of the sets still live rises by the rise plus a random share of it.</summary>
    // orig: AdvanceParticleTrail_ (particle.c); as the original behaves
    // C: the age is a byte; the rise is fild of Random_(rise), plus the rise as a float, plus y, stored
    public void Advance(ParticleTrail t)
    {
        for (var r = 0; r < t.SetCount; r++)
        {
            var set = t.Sets[r];
            if (set.Age == 0)
            {
                continue;
            }
            set.Age++;
            if (set.Age >= t.SetCount)
            {
                set.Age = 0;
            }
            if (set.Age == 0)
            {
                continue;
            }
            for (var j = 0; j < t.PointCount; j++)
            {
                var p = set.Points[j];
                set.Points[j] = p with { Y = (float)((double)random.Next(t.Rise) + (float)t.Rise + p.Y) };
            }
        }
    }

    /// <summary>
    /// The head homes on its victim (aimed at its chest unless the spell is 11 or 15): its step turns to the victim at its own speed when the victim lies within
    /// the cone of its first heading, or always for a glow trail. Nothing for a trail that ends at a plane, has no victim or one out of play.
    /// </summary>
    // orig: Particle_Trail_Track_ (particle.c); as the original behaves. VectorMagnitude_, Vec3_SubVec3Copy_, Vec3_Normalize_, Vec3_DotProduct_,
    // orig: Vec3_MulScalarCopy_ (vector.c, mathlib.c): C# (VectorMath)
    // C: the speed is the step's length stored as a float; the cone is compared with the unrounded dot product
    public void Track(ParticleTrail t)
    {
        if ((t.Flags & EffectFlags.EndsAtTargetPlane) != 0)
        {
            return;
        }
        var speed = (float)VectorMath.Magnitude(t.Velocity);
        if (t.Victim == -1 || creatures[t.Victim].InUse == 0)
        {
            return;
        }
        var spell = t.Spell < CreatureSpells ? (t.Spell == -1 ? NoSpellReads : spells[t.Spell].Id) : t.Spell;
        var v = creatures[t.Victim];
        var target = v.Position;
        if (spell != AimLow1 && spell != AimLow2)
        {
            target = target with { Y = (float)(v.Height * ChestShare + target.Y) };
        }
        var toward = VectorMath.NormalizedByInverse(VectorMath.Delta(t.Head, target));
        if (X87.AboveOrEqual(VectorMath.Dot(t.Direction, toward), HomingCone) || t.Look == GlowLook)
        {
            t.Velocity = VectorMath.Scale(toward, speed);
        }
    }

    /// <summary>
    /// The frame's steps: the clock runs on by the frame's milliseconds; the steps due (the whole part of the clock's time the speed covers, with the part
    /// carried) each make a set while nothing was met and age the sets. The head before them is kept; a glow trail's sprites move on a frame.
    /// </summary>
    /// <param name="t">The trail.</param>
    /// <param name="throttle"><c>time_throttle</c>.</param>
    // orig: ThrottleParticleTrail_ (particle.c); as the original behaves. FXC_GetItemData_ seam (the set's frame count)
    // C: the steps are the clock's unrounded time times the rate over the step length, plus the carry, chopped; the clock keeps its fraction
    public void Throttle(ParticleTrail t, float throttle)
    {
        t.Clock = (float)(throttle * ThrottleUnit + t.Clock);
        var due = (double)t.Clock * t.StepRate / t.StepLength;
        t.Clock = (float)(t.Clock - (double)X87.Chop(t.Clock));
        t.Back = t.Head;
        var steps = (float)(due + t.StepCarry);
        var whole = X87.Chop(steps);
        t.StepCarry = (float)(steps - (double)whole);
        for (var i = 0; i < whole; i++)
        {
            if (t.Hit == 0)
            {
                NewSet(t);
            }
            Advance(t);
        }
        if (t.Look == GlowLook)
        {
            var frames = seams.FrameCount(t.Pictures);
            t.PictureFrame++;
            if (t.PictureFrame > frames)
            {
                t.PictureFrame = 0;
            }
        }
    }

    /// <summary>A trail beyond its reach (14,336) from its caster in play ends: no victim, no spell, and it counts as having met something.</summary>
    // orig: Check_Max_Distance_ (particle.c); as the original behaves; g_MaxDistanceInitArray holds 14,336 for every kind
    public void CheckReach(ParticleTrail t)
    {
        if (t.Owner < 0 || creatures[t.Owner].InUse == 0)
        {
            return;
        }
        if (X87.Above(VectorMath.Magnitude(VectorMath.Delta(creatures[t.Owner].Position, t.Head)), EffectMaking.Reach))
        {
            t.Victim = -1;
            t.Spell = -1;
            t.Hit = 1;
        }
    }

    /// <summary>
    /// Each trail in use, its frame: it homes, steps, and while nothing was met, tests its head inside (the level, unless it passes it) or outside (the ground,
    /// a tree wall, then the level); its reach; and where it met something this frame, it lands its spell at its head and starts its landing's burst.
    /// </summary>
    /// <param name="throttle"><c>time_throttle</c>.</param>
    // orig: HandleParticleEffects_ (particle.c); its trail loop, as the original behaves. CheckFireWalls_ before
    // C: it is not ported: nothing adds a fire wall (gFireWallIDX is only cleared), so it does nothing
    // C: the test of the hit mark against a dword of the code bytes (101) never holds; the light at the head is SpellEff_AddDynamicLight_'s
    // C: sequence inline; the circles' frame (g_curframe) is drawing's; single play: the spell lands (no controller test); the landing's other branch
    // C: (+0x302CC 1 or 2: an explosion, effect 38, and burst 1) is taken by no trail
    public void Run(float throttle)
    {
        foreach (var t in All)
        {
            if (!t.InUse)
            {
                continue;
            }
            Track(t);
            var wasHit = t.Hit;
            Throttle(t, throttle);
            if (t.Hit == 0)
            {
                TestHead(t);
            }
            seams.Light(t.Head);
            CheckReach(t);
            if (wasHit != 0 || t.Hit == 0)
            {
                continue;
            }
            if (t.Spell != -1)
            {
                seams.LandSpell(t.Spell, t.Owner, t.Victim, t.Head);
                t.Spell = -1;
            }
            if (t.Landing is 3 or BurstLanding)
            {
                seams.Burst(LandingBurst, t.Back);
            }
        }
    }

    // orig: HandleParticleEffects_ (particle.c);: the head inside an interior, or on the open terrain
    // orig: Terrain_AdjustBase_ (terrain.c), SM_TreeWall_Collide_ (smcoll.c), CameraHit_ (collide.c) seams
    // C: the ground's test sets the mark and the level's test that may follow overwrites it with its flags' bit 4
    private void TestHead(ParticleTrail t)
    {
        if (seams.Areas.AreaAt(t.Head) == -1 && seams.Areas.AreaBoundsAt(t.Head) == -1)
        {
            if (X87.Above(seams.TerrainBase(t.Head, force: false).Y, t.Head.Y))
            {
                t.Hit = 1;
            }
            if (seams.TreeWall(t.Head))
            {
                t.Hit = 1;
                return;
            }
        }
        if ((t.Flags & EffectFlags.PassesLevel) != 0)
        {
            return;
        }
        var to = t.Head;
        t.Hit = (byte)(seams.LevelHit(t.Back, ref to) & 4);
        t.Head = to;
    }

    /// <summary>Each trail in use is drawn by the view's camera (as the rules see it).</summary>
    // orig: DrawParticleEffects_ (particle.c); its trail loop. The fire ball's and fire bomb's branches (+0x302CC 1 and 2) and the glow's (3) are
    // C: taken by no trail (EFX_Init_ writes only 0 and 4); its explosions and animated explosions are made by nothing; EmitterDraw_ only draws
    public void DrawAll(CameraState camera)
    {
        foreach (var t in All)
        {
            if (t.InUse)
            {
                Draw(t, camera);
            }
        }
    }

    /// <summary>
    /// A trail's drawing as the rules see it: with no live set the trail is free; a glow trail draws the game's random number for each sprite it shows (each of a
    /// live set's first points, fewer the older the set, that lies at least 5 in front of the camera). The sprites themselves are presentation's.
    /// </summary>
    // orig: DrawParticleTrail_ (particle.c); as the original behaves. Camera_TransformVert_ (camera.c): the point less the camera's place, turned
    // C: by its matrix (+0x30); C# (VectorMath.Delta, ModelAttachments.Turned)
    // C: the near test compares the depth's bits as an integer with 5.0's; the points shown are points * ((sets - age) / sets), chopped; the sprites' set is
    // C: asked for (FXC_GetItemData_, seam) before each size is drawn: its frame count picks the sprite's frame, drawing's
    public void Draw(ParticleTrail t, CameraState camera)
    {
        var live = 0;
        for (var r = 0; r < t.SetCount; r++)
        {
            live += t.Sets[r].Age != 0 ? 1 : 0;
        }
        if (live == 0)
        {
            t.InUse = false;
            return;
        }
        for (var r = 0; r < t.SetCount; r++)
        {
            var set = t.Sets[r];
            if (set.Age == 0)
            {
                continue;
            }
            var shown = X87.Chop(t.PointCount * ((double)(t.SetCount - set.Age) / t.SetCount));
            for (var j = 0; j < shown; j++)
            {
                if (t.Look == GlowLook && !X87.BitsBelow(Depth(set.Points[j], camera), NearLimit))
                {
                    _ = seams.FrameCount(t.Pictures);
                    _ = random.Next(SpriteSizes);
                }
            }
        }
    }

    /// <summary>A point's depth in front of the camera.</summary>
    // orig: Camera_TransformVert_ (camera.c); as the original behaves: Vec3_SubVec3_, then Vec3_MulMat3Copy_ by the camera's +0x30
    public static float Depth(Vec3 at, CameraState camera) => ModelAttachments.Turned(VectorMath.Delta(camera.Position, at), camera.View).Z;

    /// <summary>Lightning's start clears the hit mark of the trail whose slot number is the new effect's (a slot past the trails marks objects nothing reads).</summary>
    // orig: EFX_Init_ (particle.c); its lightning branch writes byte +0xC of g_particleTrail[slot]; slots 8 to 31 reach g_particleAnimated and
    // C: g_particleExplosion, which nothing makes
    public void ClearMark(int slot)
    {
        if (slot < Count)
        {
            All[slot].Hit = 0;
        }
    }
}
