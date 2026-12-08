using WW.TestSupport;

namespace WW.Host.Tests;

/// <summary>
/// Play test 8: standing at the new game's gate and only turning or looking up and down, trees came and went from one
/// picture to the next. The walk from the new game's save is drawn at the gate with the view turned, and tipped, in small steps (<c>--sweep</c>, <c>--tilt</c>);
/// a view turning about the eye changes nothing in the world, so each picture must be the one before it seen turned (<see cref="ViewPops"/>): nothing may
/// appear or vanish. On the GPU; NOT RUN without the game, the fixture save or a GPU.
/// </summary>
// new: no original counterpart; the renderer's promise while the view turns
public sealed class TurningPopTests
{
    // the view turned from the save's heading (256, east) by these 1,024ths of a turn, two at a time: the part of the turn at the gate where far crowns stood
    // against the dawn band and came and went (play test 8's marks look along 101); and tipped up and down by 2 at a time where one of them came and went
    private const string Turns = "-50,72,2", Tilts = "-60,61,2,-37";

    [Trait("Speed", "Slow")]
    [Fact]
    public void NothingPopsWhileTheViewTurnsOrTipsAtTheGate()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        var save = string.IsNullOrEmpty(game) ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "product-newgame-game00.sav"));
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game) || save is null || !File.Exists(save))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: NothingPopsWhileTheViewTurnsOrTipsAtTheGate needs WW_GAME_DIR and the new game's fixture save");
            Console.WriteLine("NOT RUN: NothingPopsWhileTheViewTurnsOrTipsAtTheGate needs WW_GAME_DIR and the new game's fixture save");
            return;
        }
        var folder = Directory.CreateTempSubdirectory("ww-turning").FullName;
        try
        {
            var output = HostProcess.Output("WW.Host.Sdl.dll", true, "--walk", "--save", save, "--game", game, "--idle", "--size", $"{ViewPops.Width}x{ViewPops.Height}",
                "--png", "5", Path.Combine(folder, "gate.png"), "--sweep", Turns, "--tilt", Tilts);
            if (!output.Contains("drawing with the GPU", StringComparison.Ordinal))
            {
                Console.WriteLine($"NOT RUN: NothingPopsWhileTheViewTurnsOrTipsAtTheGate needs the GPU renderer: {output.Split('\n')[0]}");
                return;
            }
            var turned = Directory.GetFiles(folder, "gate-??.png").Order(StringComparer.Ordinal).ToArray();
            var tipped = Directory.GetFiles(folder, "gate-tilt-??.png").Order(StringComparer.Ordinal).ToArray();
            Assert.Equal(72, turned.Length);
            Assert.Equal(61, tipped.Length);
            var (turnPops, turnWorst) = ViewPops.Count(turned, 2f, tilt: false);
            var (tiltPops, tiltWorst) = ViewPops.Count(tipped, 2f, tilt: true);
            Console.WriteLine($"turning: {turnPops} popped blocks (worst step {turnWorst}); tipping: {tiltPops} (worst step {tiltWorst})");
            Assert.True(turnPops == 0, $"{turnPops} blocks of the view popped while it turned (worst at {turnWorst})");
            Assert.True(tiltPops == 0, $"{tiltPops} blocks of the view popped while it tipped (worst at {tiltWorst})");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void TheMeasureFindsAPopAndNotATurn()
    {
        // a dark square on a bright view: turned one step it moves as the turn moves it (no pop); a second square appearing is one
        var before = ViewPops.Silhouette(Picture(640, 300));
        var turned = ViewPops.Silhouette(Picture(640 - Shift(2f), 300));
        var popped = ViewPops.Silhouette(Picture(640 - Shift(2f), 300, also: (400, 200)));
        Assert.Equal(0, ViewPops.Between(before, turned, 2f, tilt: false));
        Assert.True(ViewPops.Between(before, popped, 2f, tilt: false) > 0);
    }

    // the pixels a point at the view's middle moves by when the view turns by this many 1,024ths
    private static int Shift(float turn) => (int)MathF.Round(ViewPops.Focal * MathF.Tan(turn * MathF.Tau / 1024f));

    // a bright 1280 x 720 picture with a dark 64 x 64 square around (x, y), and another if asked
    private static byte[] Picture(int x, int y, (int X, int Y)? also = null)
    {
        var rgb = new byte[ViewPops.Width * ViewPops.Height * 3];
        Array.Fill(rgb, (byte)200);
        foreach (var (cx, cy) in also is { } a ? [(x, y), a] : new[] { (x, y) })
        {
            for (var py = cy - 32; py < cy + 32; py++)
            {
                for (var px = cx - 32; px < cx + 32; px++)
                {
                    Array.Fill(rgb, (byte)0, ((py * ViewPops.Width) + px) * 3, 3);
                }
            }
        }
        return rgb;
    }
}

/// <summary>
/// What popped between pictures of one eye turned or tipped step by step. A view turning about the eye maps each picture onto the next by one projective map,
/// whatever lies how far: the previous picture's silhouette (the world dark against the bright sky) carried by it is what the next must show. A pixel that
/// differs is explained when the backdrop (the band, its mountains, the horizon trees) explains it, which glides at its own pace (one horizontal shift of the
/// whole previous picture); what is left, after one pixel's rim is worn off, is counted in 16 x 16 blocks: a block half full of it has popped.
/// </summary>
// new: no original counterpart; the measure of the project's study files study tool
internal static class ViewPops
{
    /// <summary>The pictures' size: the walk's window at 1280 x 720.</summary>
    public const int Width = 1280, Height = 720;

    /// <summary>Pixels a unit tangent: the 3D view's 720 rows hold a 4:3 view's height (0.75 a side) at zoom 2.</summary>
    public const float Focal = 480f;

    // the 3D view: its columns, less the dialog box at the bottom middle
    private const int Left = 150, Right = 1130, BoxLeft = 310, BoxRight = 970, BoxTop = 560, Block = 16, Popped = 128, Glide = 12;

    /// <summary>The popped blocks over a sweep of pictures <paramref name="step"/> 1,024ths apart (turned about the vertical, or tipped), and the worst step's picture.</summary>
    public static (int Pops, string Worst) Count(IReadOnlyList<string> pictures, float step, bool tilt)
    {
        var (total, worst, most) = (0, "", 0);
        var previous = Silhouette(HostPng.Read(pictures[0]).Rgb);
        foreach (var path in pictures.Skip(1))
        {
            var current = Silhouette(HostPng.Read(path).Rgb);
            var pops = Between(previous, current, step, tilt);
            total += pops;
            (worst, most) = pops > most ? (Path.GetFileName(path), pops) : (worst, most);
            previous = current;
        }
        return (total, worst);
    }

    /// <summary>Which pixels are the world's dark against the sky: luminance below 45 of 255.</summary>
    public static bool[] Silhouette(byte[] rgb)
    {
        var dark = new bool[Width * Height];
        for (var i = 0; i < dark.Length; i++)
        {
            dark[i] = (0.299f * rgb[3 * i]) + (0.587f * rgb[(3 * i) + 1]) + (0.114f * rgb[(3 * i) + 2]) < 45f;
        }
        return dark;
    }

    /// <summary>The popped blocks between two silhouettes, the view turned (or tipped) by <paramref name="step"/> 1,024ths between them, either way.</summary>
    public static int Between(bool[] previous, bool[] current, float step, bool tilt)
    {
        var (one, other) = (Flips(previous, current, step, tilt, 1f), Flips(previous, current, step, tilt, -1f));
        var flips = Count(one) <= Count(other) ? one : other;
        if (!tilt)
        {
            // the backdrop's own glide: the one shift of the previous picture that explains most of what is left
            var best = Enumerable.Range(-Glide, (2 * Glide) + 1).MinBy(dx => Count(Unexplained(flips, previous, current, dx)));
            flips = Unexplained(flips, previous, current, best);
        }
        var worn = Worn(flips);
        var blocks = new int[(Width / Block) * (Height / Block)];
        for (var i = 0; i < worn.Length; i++)
        {
            blocks[((i / Width / Block) * (Width / Block)) + (i % Width / Block)] += worn[i] ? 1 : 0;
        }
        return blocks.Count(b => b >= Popped);
    }

    // the pixels of the view whose silhouette differs from the previous one carried through the turn (sign: which way)
    private static bool[] Flips(bool[] previous, bool[] current, float step, bool tilt, float sign)
    {
        var (sin, cos) = MathF.SinCos(sign * step * MathF.Tau / 1024f);
        var flips = new bool[Width * Height];
        for (var y = 0; y < Height; y++)
        {
            for (var x = Left; x < Right; x++)
            {
                if (!InView(x, y))
                {
                    continue;
                }
                // the pixel's ray, x right, y up, z ahead, turned back to where it was seen before
                var (u, v) = ((x - (Width / 2f)) / Focal, -(y - (Height / 2f)) / Focal);
                var (rx, ry, rz) = tilt ? (u, (v * cos) - sin, (v * sin) + cos) : ((u * cos) - sin, v, (u * sin) + cos);
                if (rz <= 0)
                {
                    continue;
                }
                var (px, py) = ((int)MathF.Round((Width / 2f) + (Focal * rx / rz)), (int)MathF.Round((Height / 2f) - (Focal * ry / rz)));
                if (px < Left + 2 || px >= Right - 2 || py < 2 || py >= Height - 2 || !InView(px, py) || !InView(px - 2, py + 2) || !InView(px + 2, py + 2))
                {
                    continue;
                }
                flips[(y * Width) + x] = previous[(py * Width) + px] != current[(y * Width) + x];
            }
        }
        return flips;
    }

    private static bool InView(int x, int y) => x >= Left && x < Right && !(x >= BoxLeft && x < BoxRight && y >= BoxTop);

    // the flips the previous picture shifted by dx does not explain either
    private static bool[] Unexplained(bool[] flips, bool[] previous, bool[] current, int dx)
    {
        var left = new bool[flips.Length];
        for (var i = 0; i < flips.Length; i++)
        {
            var x = (i % Width) - dx;
            left[i] = flips[i] && (x < 0 || x >= Width || previous[i - dx] != current[i]);
        }
        return left;
    }

    // a pixel stays when its 3 x 3 neighbourhood is all set: the carried picture's one-pixel seams go, a popped area stays
    private static bool[] Worn(bool[] set)
    {
        var worn = new bool[set.Length];
        for (var y = 1; y < Height - 1; y++)
        {
            for (var x = 1; x < Width - 1; x++)
            {
                var all = true;
                for (var dy = -1; dy <= 1 && all; dy++)
                {
                    for (var dx = -1; dx <= 1 && all; dx++)
                    {
                        all = set[((y + dy) * Width) + x + dx];
                    }
                }
                worn[(y * Width) + x] = all;
            }
        }
        return worn;
    }

    private static int Count(bool[] set) => set.Count(b => b);
}
