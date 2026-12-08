using WW.Core.Camera;
using WW.Core.Collision;
using WW.Core.Physics;

namespace WW.Core.Atmosphere;

/// <summary>A rain drop as the frame draws it: a line on the original's 640 x 480 screen from its head to its tail, its depth class and its colour's index.</summary>
/// <param name="HeadX">The head's column (where the drop was before this frame's fall).</param>
/// <param name="HeadY">The head's row.</param>
/// <param name="TailX">The tail's column.</param>
/// <param name="TailY">The tail's row.</param>
/// <param name="Depth">0 (near) to 23 (far): far drops are shorter, slower and darker.</param>
/// <param name="Shade">The colour's index on the grey ramp, 0 to <see cref="Rain.Shades"/> - 1.</param>
// orig: RainDraw_ (rain.c); Canvas_LineTranslucent_'s two points and colour
public readonly record struct RainStreak(int HeadX, int HeadY, int TailX, int TailY, int Depth, int Shade);

/// <summary>
/// The rain and the snow of rain.c: 256 drops that fall across the view (a drop that leaves it, or stops, is put back at random from the game's generator) along the
/// wind's slant on the screen, and 2,048 flakes that drift and fall in a cube of 4,096 around the viewer (three draws each a frame from the C run time's generator).
/// The drops' places are the rules' (they decide the draws); what the frame draws (<see cref="Streaks"/>, <see cref="Flakes"/>) is for the renderer.
/// </summary>
// orig: RainInit_, RainDraw_, RainTrig_, SnowInit_, SnowFall_ (rain.c)
// orig: _rainDropDist .. _flakeSize (rain.c); as the original behaves; tests: fq_cs_specs_weather1.py (Weather1Adapters)
public sealed class Rain(TrigTables trig)
{
    /// <summary>How many drops there are (<c>rainDropPos</c>' 256 places).</summary>
    public const int DropCount = 256;

    /// <summary>How many flakes there are (<c>flake</c>).</summary>
    public const int FlakeCount = 2048;

    /// <summary>The grey ramp's colours (<c>rainNumRGB</c>: 1 &lt;&lt; ((5 + 6 + 5 + 2) / 3) for the 16-bit 565 pixel format).</summary>
    public const int Shades = 64;

    /// <summary>A flake's size (<c>flakeSize</c>): <c>FillParticleNoTrans_</c> draws it 1,536 / depth pixels wide.</summary>
    public const float FlakeSize = 1536f;

    private const int SnowBelow = 32;
    private const int LeftmostColumn = 100, ColumnRange = 440, RightmostColumn = 540;   // the view's columns: from 100, 440 wide
    private const int RowRange = 374, LowestRow = 374;
    private const int DepthClasses = 24, DepthUnits = 32;
    private const int SidewaysScale = 250;
    private const float Ahead = 1024f;
    private const int Turn = 1024, TurnMask = Turn - 1;
    private const int SkyFull = 255;
    private const int FlakeCube = 4096, FlakeDrift = 32, FlakeHalfDrift = 16, FlakeFall = 64, FlakeFallRange = 16;

    // orig: RainDraw_ (rain.c); the doubles, the floats
    private const double FallScale = 0.8, ShadeGain = 0.15, ShadeUnit = 0.0078125, LeastShadeDouble = 0.25, MostShade = 0.4;
    private const float LeastShade = 0.25f, MostShadeFloat = 0.4f, ShadePerDepth = 0.03125f;

    // orig: SnowFall_ (rain.c); the floats
    private const float NearEdge = -2048f, FarEdge = 2048f, Wrap = 4096f;

    // the main view's projection as Camera_Init_ and InitFrustum_ set it for the view InitStuff_ gives (440 x 374 from column 100, a 90 degree view, software):
    // scale the larger of 440 / 2 and 374 / 2, the centre at 100 + 440 * 0.5 - 0.5 and 0 + 374 * 0.5 + 0.5
    // orig: Camera_Init_ (camera.c), InitFrustum_ (frustum.c); the camera's +0x144, +0x150, +0x154 with g_CardFlag 0
    private const float CentreX = 319.5f, CentreY = 187.5f;

    /// <summary>The main view's scale (<c>camera->scale</c>, +0x144): the pixels a unit at depth 1 spans on the original's screen.</summary>
    public const float ViewScale = 220f;

    private readonly int[] _x = new int[DropCount], _y = new int[DropCount];
    private readonly short[] _depth = new short[DropCount];
    private readonly Vec3[] _flakes = new Vec3[FlakeCount];
    private readonly List<RainStreak> _streaks = [];

    /// <summary>The drops' sideways and downward fall on the screen, in pixels (<c>rainVec</c>).</summary>
    public (int X, int Y) Slant { get; private set; }

    /// <summary>The drops' fall speed (<c>rainVelocity</c>, 250 times the weather's).</summary>
    public int Velocity { get; private set; } = 0x2EE0;

    /// <summary>The drops' pixels a frame (<c>rainVEL</c>, 0.8 times the weather's speed).</summary>
    public int FallStep { get; private set; } = 0x26;

    /// <summary>The drops' length (<c>rainDropLen</c>).</summary>
    public int DropLength { get; private set; } = 64;

    /// <summary>The last call snowed (<c>rainSnow</c>).</summary>
    public bool Snowing { get; private set; }

    /// <summary>The drops this frame draws (none when it snows or the weather is clear).</summary>
    public IReadOnlyList<RainStreak> Streaks => _streaks;

    /// <summary>The flakes this frame draws (none unless it snows): world places, each drawn <see cref="FlakeSize"/> / depth pixels wide.</summary>
    public IReadOnlyList<Vec3> Flakes => Snowing && Drawn ? _flakes : [];

    /// <summary>The weather drew this frame.</summary>
    public bool Drawn { get; private set; }

    /// <summary>A drop's place on the screen (0, 0 is an empty slot) and its depth class.</summary>
    public (int X, int Y, int Depth) Drop(int slot) => (_x[slot], _y[slot], _depth[slot]);

    /// <summary>Sets a drop's place and depth class (a test's, or a state read back).</summary>
    public void SetDrop(int slot, int x, int y, int depth) => (_x[slot], _y[slot], _depth[slot]) = (x, y, (short)depth);

    /// <summary>A flake's place.</summary>
    public ref Vec3 Flake(int i) => ref _flakes[i];

    /// <summary>The drops cleared, the flakes strewn in a cube of 4,096 (three draws each from the C run time's generator).</summary>
    // orig: RainInit_, SnowInit_ (rain.c); the colour ramp it builds is the renderer's
    public void Init(Func<int> crt)
    {
        (Velocity, FallStep, DropLength) = (0x2EE0, 0x26, 64);
        Array.Clear(_x);
        Array.Clear(_y);
        for (var i = 0; i < FlakeCount; i++)
        {
            float x = crt() % FlakeCube, y = crt() % FlakeCube, z = crt() % FlakeCube;
            _flakes[i] = new Vec3(x, y, z);
        }
    }

    /// <summary>Takes every field of <paramref name="other"/>.</summary>
    public void CopyFrom(Rain other)
    {
        other._x.CopyTo(_x, 0);
        other._y.CopyTo(_y, 0);
        other._depth.CopyTo(_depth, 0);
        other._flakes.CopyTo(_flakes, 0);
        (Slant, Velocity, FallStep, DropLength, Snowing) = (other.Slant, other.Velocity, other.FallStep, other.DropLength, other.Snowing);
        _streaks.Clear();
        Drawn = false;
    }

    /// <summary>
    /// One frame's rain or snow, or nothing (<paramref name="call"/> null): below freezing the flakes drift and fall; else each drop is put at random where its slot is
    /// empty, falls by the wind's slant (far ones slower), is put at random again when it did not move, and is emptied when it leaves the view.
    /// </summary>
    /// <param name="call">What the weather asks for this frame.</param>
    /// <param name="camera">The main view (<c>gCamera</c>).</param>
    /// <param name="frameSeconds"><c>g_sysframetime</c>.</param>
    /// <param name="skyPercent">How dark the sky is, 128 to 255 (<c>gSkyColorPerc</c>): the darker, the darker the drops.</param>
    /// <param name="random">The game's generator.</param>
    /// <param name="crt">The C run time's generator's next number (<c>rand_</c>: the snow's).</param>
    // orig: RainDraw_ (rain.c); as the original behaves; tests: Weather1Adapters
    // C: the drop's line is drawn from its place before the fall; the depth class is a 16-bit word kept until the slot is emptied
    public void Draw(RainCall? call, CameraState camera, float frameSeconds, int skyPercent, GameRandom random, Func<int> crt)
    {
        _streaks.Clear();
        Drawn = call is not null;
        if (call is not { } c)
        {
            return;
        }
        var drops = Math.Min(c.Drops, DropCount);
        Snowing = c.Temperature < SnowBelow;
        if (Snowing)
        {
            SnowFall(camera.Position, crt);
            return;
        }
        Velocity = unchecked(SidewaysScale * c.DropSpeed);
        DropLength = c.DropLength;
        FallStep = X87.Chop(c.DropSpeed * FallScale);
        Slant = SlantOf(camera, c.Direction, c.Speed);
        var (shadeBase, shadeStep) = Shading(skyPercent);
        for (var i = 0; i < drops; i++)
        {
            var streak = Fall(i, frameSeconds, random);
            var shade = X87.Chop(shadeBase - _depth[i] * (double)shadeStep);
            _streaks.Add(streak with { Shade = Math.Clamp(shade, 0, Shades - 1) });
        }
    }

    // one drop: spawned where empty, its fall, put back when it did not move, emptied outside the view; the line it draws is from the place it had
    // orig: RainDraw_ (rain.c)
    // C: the tail's share of the slant is a signed divide by 32 (toward zero); the fall is x - (rainVEL - depth) * slant * g_sysframetime, cut with __CHP
    private RainStreak Fall(int i, float frameSeconds, GameRandom random)
    {
        if (_x[i] == 0 && _y[i] == 0)
        {
            _x[i] = random.Next(ColumnRange) + LeftmostColumn;
            _y[i] = random.Next(RowRange);
            _depth[i] = (short)random.Next(DepthClasses);
        }
        int x = _x[i], y = _y[i], depth = _depth[i];
        var (sx, sy) = Slant;
        var streak = new RainStreak(x, y, unchecked(x - sx + sx * depth / DepthUnits), unchecked(y - sy + sy * depth / DepthUnits), depth, 0);
        var share = unchecked(FallStep - depth);
        _x[i] = X87.Chop(x - unchecked(share * sx) * (double)frameSeconds);
        _y[i] = X87.Chop(y - unchecked(share * sy) * (double)frameSeconds);
        if (_x[i] == x && _y[i] == y)
        {
            _x[i] = random.Next(ColumnRange) + LeftmostColumn;
            _y[i] = random.Next(RowRange);
        }
        int nx = _x[i], ny = _y[i], tx = unchecked(nx - sx), ty = unchecked(ny - sy);
        if (nx < LeftmostColumn || tx < LeftmostColumn || nx > RightmostColumn || tx > RightmostColumn || ny < 0 || ty < 0 || ny > LowestRow || ty > LowestRow)
        {
            (_x[i], _y[i]) = (0, 0);
        }
        return streak;
    }

    // the drops' colour at depth 0 and the colour lost a depth class: the darker the sky, the lower on the ramp (0.25 to 0.4 of it)
    // orig: RainDraw_ (rain.c)
    // C: the floor compares the unrounded sum with 0.25f, the ceiling the stored float with the double 0.4
    private static (int Base, float Step) Shading(int skyPercent)
    {
        var raw = (SkyFull - skyPercent) * ShadeGain * ShadeUnit + LeastShadeDouble;
        var shade = (float)raw;
        if (X87.Below(raw, LeastShade))
        {
            shade = LeastShade;
        }
        else if (X87.Above(shade, MostShade))
        {
            shade = MostShadeFloat;
        }
        return (X87.Chop((double)Shades * shade), (float)((double)Shades * ShadePerDepth * LeastShadeDouble));
    }

    /// <summary>The drops' slant on the screen: a drop 1,024 ahead of the view, falling and blown by the wind, its length projected.</summary>
    // orig: RainTrig_ (rain.c); as the original behaves
    // orig: Camera_UnTransformVert_, Camera_TransformVert_, Camera_ProjectVert_ (camera.c)
    // C: RainDraw_ calls it only when it rains, so the snow's length of 8 is never taken
    private (int X, int Y) SlantOf(CameraState camera, int direction, int speed)
    {
        var a = direction & TurnMask;
        var sideways = unchecked(SidewaysScale * speed);
        var ahead = VectorMath.Sum(ModelAttachments.Turned(new Vec3(0f, 0f, Ahead), camera.Orientation), camera.Position);
        var fall = new Vec3((float)((double)sideways * trig.Cosine(a)), Velocity, (float)((double)sideways * trig.Sine(a)));
        fall = VectorMath.NormalizedByInverse(fall);
        fall = new Vec3((float)(fall.X * (double)DropLength), (float)(fall.Y * (double)DropLength), (float)(fall.Z * (double)DropLength));
        var end = VectorMath.Sum(ahead, fall);
        var (x0, y0) = Project(ToView(camera, ahead));
        var (x1, y1) = Project(ToView(camera, end));
        return (X87.Chop((double)x1 - x0), X87.Chop((double)y1 - y0));
    }

    /// <summary>A world place in the view's space.</summary>
    // orig: Camera_TransformVert_ (camera.c); Vec3_SubVec3_, then Vec3_MulMat3Copy_ by the camera's +0x30
    public static Vec3 ToView(CameraState camera, Vec3 at) => ModelAttachments.Turned(VectorMath.Delta(camera.Position, at), camera.View);

    /// <summary>A place in the view's space on the original's screen (its main view's projection).</summary>
    // orig: Camera_ProjectVert_ (camera.c); 1 / z kept unrounded
    public static (float X, float Y) Project(Vec3 v)
    {
        var inverse = 1.0 / v.Z;
        return ((float)(v.X * inverse * ViewScale + CentreX), (float)(CentreY - v.Y * inverse * ViewScale));
    }

    /// <summary>A point of the original's screen at a depth, in the view's space (the projection undone).</summary>
    // new: the renderer's half: our renderer places a drop's line in the world
    public static Vec3 Unproject(float x, float y, float depth) => new((x - CentreX) * depth / ViewScale, (CentreY - y) * depth / ViewScale, depth);

    // the flakes drift (-16 to 15 each way) and fall (64 to 79), kept within 2,048 of the viewer on each axis
    // orig: SnowFall_ (rain.c); as the original behaves: three rand_ a flake, x, y, z
    // C: a flake at NaN would loop for ever in the original's second test; here it stops
    private void SnowFall(Vec3 centre, Func<int> crt)
    {
        for (var i = 0; i < FlakeCount; i++)
        {
            var dx = crt() % FlakeDrift - FlakeHalfDrift;
            var dy = -FlakeFall - crt() % FlakeFallRange;
            var dz = crt() % FlakeDrift - FlakeHalfDrift;
            ref var f = ref _flakes[i];
            f = new Vec3((float)((double)dx + f.X), (float)((double)dy + f.Y), (float)((double)dz + f.Z));
            f = new Vec3(Within(centre.X, f.X), Within(centre.Y, f.Y), Within(centre.Z, f.Z));
        }
    }

    // a flake's coordinate taken by 4,096 into 2,048 either side of the viewer's
    private static float Within(float centre, float at)
    {
        while (X87.Above(centre + (double)NearEdge, at))
        {
            at = (float)(at + (double)Wrap);
        }
        while (X87.Above(at, centre + (double)FarEdge))
        {
            at = (float)(at - (double)Wrap);
        }
        return at;
    }
}
