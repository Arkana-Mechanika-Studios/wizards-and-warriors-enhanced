namespace WW.Core.SpellAnimation;

/// <summary>One set of 32 bubbles of <c>g_BubbleSets[32]</c> (1,028 bytes).</summary>
// orig: _g_BubbleSets (spelleff.c); the record, read from BubbleSet_Create_ and Bubbles_Animate_
public sealed class BubbleSet
{
    /// <summary>The number of sets.</summary>
    public const int Count = 32;

    /// <summary>The bubbles in a set.</summary>
    public const int Bubbles = 32;

    /// <summary>In use (+0).</summary>
    public int InUse;

    /// <summary>Each bubble's place (+4, 12 bytes each).</summary>
    public Vec3[] Places { get; } = new Vec3[Bubbles];

    /// <summary>Whether each bubble still rises (+0x184).</summary>
    public int[] Alive { get; } = new int[Bubbles];

    /// <summary>Each bubble's way left to the surface, in world units (+0x204); below 0 it is gone.</summary>
    public int[] Life { get; } = new int[Bubbles];

    /// <summary>Each bubble's word at +0x284 (16 to 31): set when it is made, read by the drawing only.</summary>
    public int[] Size { get; } = new int[Bubbles];

    /// <summary>Each bubble's sideways drift along x (+0x304), in units a second over 1,024 ms.</summary>
    public float[] DriftX { get; } = new float[Bubbles];

    /// <summary>Each bubble's sideways drift along z (+0x384).</summary>
    public float[] DriftZ { get; } = new float[Bubbles];
}

/// <summary>
/// The bubbles (effect kind 43): a set of 32 bubbles is made around a place under water, each as deep as the water above its random spot; every frame they rise
/// by the effect's speed and drift sideways, swapping their drift at random; when none is left the effect ends (and its spell lands).
/// </summary>
// orig: BubbleSet_Create_, Bubbles_Animate_ (spelleff.c); as the original behaves; tests: WW.FunctionTests VmAdaptersE
public sealed class BubbleEffects(EffectTable effects, IEffectPoolSeams seams)
{
    // orig: BubbleSet_Create_ (spelleff.c); the air test's reach above a bubble and the two ways of spreading the bubbles
    private const float AirReach = 4096f;
    private const int Spread = 0x100, HalfSpread = 0x80, Depth = 0x200;

    // orig: VectorCompare_ (mathlib.c); its limit, the double
    private const double SameLimit = 0.001;

    /// <summary>
    /// A free set takes 32 bubbles around a place: half at random within 128 units across and 512 up, half within a narrowing column below it; each
    /// bubble lives as long as the water above it is deep (more than 1 unit, or it is not made). Its number, or -1 when all 32 sets are in use.
    /// </summary>
    // orig: BubbleSet_Create_ (spelleff.c); as the original behaves
    // C: the area is found before the free set; in an area the depth is the cut of a line 4,096 up through the air, outdoors the water tile's surface
    // C: the depth is tested on its bits (a signed compare); a bubble not made keeps its old place
    public int Create(Vec3 at)
    {
        var area = seams.Areas.AreaAt(at);
        if (area == -1)
        {
            area = seams.Areas.AreaBoundsAt(at);
        }
        var slot = Array.FindIndex(effects.Bubbles, s => s.InUse == 0);
        if (slot < 0)
        {
            return -1;
        }
        var set = effects.Bubbles[slot];
        set.InUse = 1;
        for (var b = 0; b < BubbleSet.Bubbles; b++)
        {
            var p = Spot(at);
            var depth = DepthAt(p, area);
            if (!X87.BitsAbove(depth, 1f))
            {
                set.Alive[b] = 0;
                continue;
            }
            set.Places[b] = p;
            set.Alive[b] = 1;
            set.Life[b] = X87.Chop(depth);
            set.Size[b] = (seams.CrtRandom() % 100 * 16 - 800) / 100 + 24;
            set.DriftX[b] = 8f;
            set.DriftZ[b] = 8f;
        }
        return slot;
    }

    // orig: BubbleSet_Create_ (spelleff.c); a bubble's random spot: half above-and-around (x, then y, then z drawn), the rest in a column
    // below (its depth drawn first, then x and z within a width that narrows with the depth)
    private Vec3 Spot(Vec3 at)
    {
        float x, y;
        int dz;
        if (seams.CrtRandom() % 10 > 4)
        {
            x = (float)(seams.CrtRandom() % Spread - HalfSpread + (double)at.X);
            y = (float)(seams.CrtRandom() % Depth + (double)at.Y);
            dz = seams.CrtRandom() % Spread - HalfSpread;
        }
        else
        {
            var down = seams.CrtRandom() % Depth;
            var width = Depth - down;
            var quarter = width / 4;
            var dx = seams.CrtRandom() % width / 2 - quarter;
            y = (float)((double)at.Y - down);
            x = (float)(dx + (double)at.X);
            dz = seams.CrtRandom() % width / 2 - quarter;
        }
        return new Vec3(x, y, (float)(dz + (double)at.Z));
    }

    // orig: BubbleSet_Create_ (spelleff.c)
    // the water above a spot: in an area the air test's cut (none when the line was not cut), outdoors the water tile
    private float DepthAt(Vec3 p, int area)
    {
        if (area != -1)
        {
            var top = p with { Y = (float)((double)p.Y + AirReach) };
            seams.AirHit(p, ref top);
            return Same(p, top) ? 0f : (float)((double)top.Y - p.Y);
        }
        return seams.WaterTile(p, out var surface) ? (float)((double)surface - p.Y) : 0f;
    }

    // orig: VectorCompare_ (mathlib.c); as the original behaves: every component's difference, unrounded, at most 0.001 (a NaN counts as the same)
    private static bool Same(Vec3 a, Vec3 b) =>
        X87.BelowOrEqual(X87.Abs((double)a.X - b.X), SameLimit) && X87.BelowOrEqual(X87.Abs((double)a.Y - b.Y), SameLimit)
        && X87.BelowOrEqual(X87.Abs((double)a.Z - b.Z), SameLimit);

    /// <summary>
    /// The bubbles' animate half: each live bubble rises by the frame's share of the effect's speed (in 1/1,024ths, floored) and spends as much of its life,
    /// drifts sideways (divided toward zero), and turns either drift with a chance of two in ten; one whose life falls below 0 is gone. With none left the set is
    /// freed and the effect ends; otherwise its state is set back to alive.
    /// </summary>
    // orig: Bubbles_Animate_ (spelleff.c); as the original behaves
    // C: the rise is shifted (floored), the drifts divided (toward zero); a live effect's state is written 0 every frame
    public void Animate(Effect e)
    {
        var set = effects.Bubbles[e.Extra];
        var none = true;
        for (var b = 0; b < BubbleSet.Bubbles; b++)
        {
            if (set.Alive[b] == 0)
            {
                continue;
            }
            double ms = effects.FrameMs;
            var p = set.Places[b];
            var y = (float)((X87.Chop(ms * e.Speed) >> 10) + (double)p.Y);
            set.Life[b] -= X87.Chop(ms * e.Speed) >> 10;
            var x = (float)(X87.Chop(set.DriftX[b] * ms) / 1024 + (double)p.X);
            var z = (float)(X87.Chop(ms * set.DriftZ[b]) / 1024 + (double)p.Z);
            set.Places[b] = new Vec3(x, y, z);
            none = false;
            if (seams.CrtRandom() % 10 > 7)
            {
                set.DriftX[b] = -set.DriftX[b];
            }
            if (seams.CrtRandom() % 10 > 7)
            {
                set.DriftZ[b] = -set.DriftZ[b];
            }
            if (set.Life[b] < 0)
            {
                set.Alive[b] = 0;
            }
        }
        if (none)
        {
            set.InUse = 0;
            e.State = EffectState.Destroy;
            return;
        }
        e.State = EffectState.Alive;
    }
}
