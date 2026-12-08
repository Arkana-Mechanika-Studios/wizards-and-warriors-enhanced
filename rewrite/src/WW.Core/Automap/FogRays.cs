namespace WW.Core.Automap;

/// <summary>
/// The rays the explored mask grows along: a quarter turn of rays at even angles, each the list of its steps out from the viewer up to the radius. A step
/// is 0 (across: x), 1 (along: y) or 2 (both), in the order the ray crosses the grid's lines; the other three quarters turn the same steps.
/// </summary>
// orig: jhpMap_CalcRayTable_ (jhpmap.c); as the original behaves: n = ceil(radius * 2pi * 0.25) rays, the angle step (pi / 2) / n; tests: FogRaysTests
// C: the original computes on the x87 in extended precision and keeps the crossings as doubles; FogRaysTests checks that no comparison is near enough
// a tie for the precision to decide it
public sealed class FogRays
{
    /// <summary>The radius the map's blocks set the table up with.</summary>
    // orig: jhpMap_InitBlocks_ (jhpmap.c); jhpMap_CalcRayTable_(32.0)
    public const double Radius = 32.0;

    private readonly byte[][] _rays;

    private FogRays(byte[][] rays) => _rays = rays;

    /// <summary>The rays of a quarter turn.</summary>
    public int Count => _rays.Length;

    /// <summary>The steps of ray <paramref name="ray"/> (0 to <see cref="Count"/> - 1).</summary>
    public IReadOnlyList<byte> this[int ray] => _rays[ray];

    /// <summary>The table of <see cref="Radius"/>, the game's.</summary>
    // orig: jhpMap_FreeRayTable_ (jhpmap.c); our loader's own ray table has process lifetime and owns the arrays of steps
    public static FogRays Game { get; } = Build(Radius);

    /// <summary>The table for a radius.</summary>
    // orig: jhpMap_CalcRayTable_ (jhpmap.c)
    public static FogRays Build(double radius)
    {
        var count = (int)X87.Ceiling(radius * 6.2831853071796 * 0.25);
        var step = 1.5707963267949 / count;
        var rays = new byte[count][];
        var angle = 0.0;
        for (var i = 0; i < count; i++, angle += step)
        {
            var (across, along) = Crossings(angle, radius);
            rays[i] = Merged(across, along);
        }
        return new FogRays(rays);
    }

    /// <summary>The distances at which a ray crosses the grid's lines up to the radius: <c>across</c> the lines x = k, <c>along</c> the lines y = k.</summary>
    /// <remarks>A ray of angle 0 crosses only the y lines (its steps are all 1); the angles stay below a quarter turn, so the cosine is never 0.</remarks>
    // orig: jhpMap_CalcRayTable_ (jhpmap.c); its two lists (the frame's doubles at +0x8 and +0x408)
    public static (List<double> Across, List<double> Along) Crossings(double angle, double radius)
    {
        var across = new List<double>();
        var along = new List<double>();
        var sin = X87.Sin(angle);
        var cos = X87.Cos(angle);
        if (sin == 0)
        {
            for (var k = 1.0; k < radius; k += 1.0)
            {
                along.Add(k);
            }
            return (across, along);
        }
        var cotangent = cos / sin;
        for (var k = 1.0; ; k += 1.0)
        {
            var d = X87.Sqrt(k * cotangent * (k * cotangent) + k * k);
            if (d >= radius)
            {
                break;
            }
            across.Add(d);
        }
        var tangent = sin / cos;
        for (var k = 1.0; ; k += 1.0)
        {
            var d = X87.Sqrt(k * k + tangent * k * (tangent * k));
            if (d >= radius)
            {
                break;
            }
            along.Add(d);
        }
        return (across, along);
    }

    // the two lists merged by distance: 1 where the y line comes first, 0 where the x line does, 2 where both lie at the same distance
    private static byte[] Merged(List<double> across, List<double> along)
    {
        var steps = new List<byte>();
        int a = 0, b = 0;
        while (a < across.Count && b < along.Count)
        {
            if (along[b] < across[a])
            {
                steps.Add(1);
                b++;
            }
            else if (across[a] < along[b])
            {
                steps.Add(0);
                a++;
            }
            else
            {
                steps.Add(2);
                a++;
                b++;
            }
        }
        for (; a < across.Count; a++)
        {
            steps.Add(0);
        }
        for (; b < along.Count; b++)
        {
            steps.Add(1);
        }
        return [.. steps];
    }
}
