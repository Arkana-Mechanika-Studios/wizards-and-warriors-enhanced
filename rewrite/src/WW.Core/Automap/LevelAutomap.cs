namespace WW.Core.Automap;

/// <summary>
/// A level's map: its parts, the part the viewer stands in, the viewer's pixel in it and its heading as a ray. Each frame the viewer's place and heading
/// uncover the explored mask along a quarter turn of rays from the viewer up to the first wall (<see cref="FogRays"/>), over the nine blocks around it.
/// </summary>
// orig: jhpMap_Create_, jhpMap_UpdateMapPos_, jhpMap_SetBlocks_, jhp_UpdateFogMask_ (jhpmap.c)
// C: the original keeps the nine blocks around the viewer decompressed (s_BlockList); here a block is read from its part, which answers the same
// tests: LevelAutomapTests, AutomapReplayTests
public sealed class LevelAutomap
{
    // the five boxes where parts of the first levels overlap in the world: map, level, the part that holds the box, then x above, y below, z below,
    // x below, y above, z above
    // orig: s_LevelDataTerrBounds (jhpmap.c)
    private static ReadOnlySpan<float> OverlapBoxes =>
    [
        0, 0, 1, 242688, -1024, 272384, 286720, -14336, 231424,
        0, 0, 0, 40960, 256, 123904, 54272, -14336, 113664,
        0, 3, 2, 163840, 8192, 65536, 177152, -8192, 36864,
        0, 3, 1, 163840, 13000, 65536, 177152, 8192, 36864,
        0, 3, 0, 163840, 18000, 65536, 177152, 13000, 36864,
    ];

    private const int BoxFloats = 9;

    // the nine blocks around the viewer: 3 x 3 blocks of 128 pixels, the viewer in the middle one
    private const int Around = 3, LocalCentre = AutomapPart.BlockSide;
    private readonly int[] _blocks = new int[Around * Around];
    private readonly FogRays _rays;

    /// <summary>The map of level <paramref name="level"/> with its parts; nothing is explored until the files say so.</summary>
    /// <param name="level">The level (the map file's second number: lm0b&lt;level&gt;).</param>
    /// <param name="parts">The parts, their boxes already in the world.</param>
    /// <param name="rays">The rays (<see cref="FogRays.Game"/>).</param>
    public LevelAutomap(int level, IReadOnlyList<AutomapPart> parts, FogRays rays)
    {
        Level = level;
        Parts = parts;
        _rays = rays;
        Array.Fill(_blocks, -1);
    }

    /// <summary>The level (the second number of the map's files).</summary>
    public int Level { get; }

    /// <summary>The parts.</summary>
    public IReadOnlyList<AutomapPart> Parts { get; }

    /// <summary>The part the viewer stands in, -1 none.</summary>
    public int Current { get; private set; } = -1;

    /// <summary>The part the viewer stands in, null none.</summary>
    public AutomapPart? CurrentPart => Current >= 0 ? Parts[Current] : null;

    /// <summary>The viewer's column in the current part's picture.</summary>
    public int ViewX { get; private set; }

    /// <summary>The viewer's row.</summary>
    public int ViewY { get; private set; }

    /// <summary>The map book's zoom (map pixels per screen pixel), kept between its openings.</summary>
    // orig: g_fLevelmapScale (levelmap.c); a global the view takes and gives back (DeleteMapView_); here kept with the level's map
    public float ViewScale { get; set; } = 1f;

    /// <summary>The viewer's heading as the first of its rays (0 to four times the rays of a quarter).</summary>
    public int Heading { get; private set; }

    /// <summary>The viewer's place on the ground at the last frame's update: the small map's radar looks around it.</summary>
    public Vec3 Viewer { get; private set; }

    /// <summary>
    /// The radar is on (<c>g_bMapRadar</c>): set each frame the small map of the map mode is drawn, read when the map book opens. C: the original's is one
    /// global for the game; here it is kept with the level's map, so a new level's starts off until its small map is drawn.
    /// </summary>
    // orig: _g_bMapRadar (jhpmap.c); D6ProcessAutomap_ writes it, jhpMap_ShowWizObjects_ and jhpMap_InitBigView_ read it
    public bool Radar { get; set; }

    /// <summary>A frame's update: the viewer's heading (steps of 1/1024 of a turn), then its place on the ground.</summary>
    // orig: D6ProcessAutomap_ (d6spoke.c); jhpMap_SetViewerOrientation_ then jhpMap_UpdateMapPos_
    public void Update(int heading, Vec3 at)
    {
        Viewer = at;
        Turn(heading);
        Move(at);
    }

    /// <summary>The viewer turns: a heading in steps of 1/1024 of a turn, as the first ray of the quarter it sees.</summary>
    // orig: jhpMap_SetViewerOrientation_ (jhpmap.c); as the original behaves: (int)(n * 4.0f * (((angle - 128) &amp; 0x3FF) * (1 / 1024.0f))), chopped
    public void Turn(int heading) => Heading = X87.Chop(_rays.Count * 4.0 * (((heading - 128) & 0x3FF) * 0.0009765625));

    /// <summary>The viewer moved to a world place: the part that holds it is found (or kept), its pixel set and what it sees uncovered.</summary>
    // orig: jhpMap_UpdateMapPos_ (jhpmap.c)
    public void Move(Vec3 at)
    {
        if (Current >= 0 && (!Parts[Current].Holds(at) || !OverlapAllows(Current, at)))
        {
            Current = -1;
        }
        if (Current < 0)
        {
            Current = Find(at);
        }
        if (Current >= 0)
        {
            Place(at);
            Uncover();
        }
    }

    // the first part whose box holds the place and that the overlap boxes allow
    // orig: jhpMap_FindAutomap_ (jhpmap.c)
    private int Find(Vec3 at)
    {
        for (var i = 0; i < Parts.Count; i++)
        {
            if (Parts[i].Holds(at) && OverlapAllows(i, at))
            {
                return i;
            }
        }
        return -1;
    }

    // where parts of a level overlap, the box that holds the place names the one part; a part named by any box of the level is else not chosen
    // orig: jhpMap_CheckSpecialCases_ (jhpmap.c)
    private bool OverlapAllows(int part, Vec3 at)
    {
        var boxes = OverlapBoxes;
        for (var i = 0; i < boxes.Length; i += BoxFloats)
        {
            var b = boxes.Slice(i, BoxFloats);
            if (b[0] == 0 && b[1] == Level && at.X > b[3] && at.Y < b[4] && at.Z < b[5] && at.X < b[6] && at.Y > b[7] && at.Z > b[8])
            {
                return part == b[2];
            }
        }
        for (var i = 0; i < boxes.Length; i += BoxFloats)
        {
            if (boxes[i] == 0 && boxes[i + 1] == Level && part == boxes[i + 2])
            {
                return false;
            }
        }
        return true;
    }

    // the viewer's pixel in the part (x from the box's west side, y from its north side, rounded and kept inside) and the nine blocks around it
    // orig: jhpMap_SetBlocks_ (jhpmap.c); as the original behaves: the difference stored as a float, the scale and the division in the FPU, + 0.5f, floor
    // orig: Automap_SetViewerPosition_ (automap.c); our renderer's own map viewer position
    private void Place(Vec3 at)
    {
        var part = Parts[Current];
        var dx = at.X - part.Min.X;
        var dz = at.Z - part.Max.Z;
        ViewX = Clamp(X87.Chop(X87.Floor(X87.Abs(dx) / (((double)part.Max.X - part.Min.X) / part.Width) + 0.5)), part.Width);
        ViewY = Clamp(X87.Chop(X87.Floor(X87.Abs(dz) / (((double)part.Max.Z - part.Min.Z) / part.Height) + 0.5)), part.Height);
        var bx = ViewX / AutomapPart.BlockSide;
        var by = ViewY / AutomapPart.BlockSide;
        var n = 0;
        for (var y = by - 1; y <= by + 1; y++)
        {
            for (var x = bx - 1; x <= bx + 1; x++)
            {
                _blocks[n++] = y >= 0 && x >= 0 && y < part.BlocksHigh && x < part.BlocksWide ? x + y * part.BlocksWide : -1;
            }
        }
    }

    // not Math.Clamp: a size of 0 gives -1 here, where Math.Clamp would throw
    private static int Clamp(int value, int size) => value < 0 ? 0 : value >= size ? size - 1 : value;

    // the viewer's pixel is seen, then each ray of its quarter until it meets a wall; local places are of the nine blocks (the viewer at 128 + its pixel's
    // place in its block)
    // orig: jhp_UpdateFogMask_, jhpMap_GetRayData_ (jhpmap.c)
    private void Uncover()
    {
        var cx = LocalCentre + ViewX % AutomapPart.BlockSide;
        var cy = LocalCentre + ViewY % AutomapPart.BlockSide;
        Explore(cx, cy);
        var ray = Heading;
        for (var i = 0; i < _rays.Count; i++, ray++)
        {
            var turn = ray % (4 * _rays.Count);
            var quarter = turn / _rays.Count;
            var steps = _rays[turn % _rays.Count];
            int x = cx, y = cy;
            foreach (var step in steps)
            {
                Step(quarter, ref x, ref y, step);
                if (IsWall(x, y))
                {
                    break;
                }
                Explore(x, y);
            }
        }
    }

    // one step of a ray in its quarter: the first goes right and up, the second right and down (across and along swapped), the third left and down, the
    // fourth left and up (swapped)
    // orig: jhpMap_SetRayStep_ (jhpmap.c)
    private static void Step(int quarter, ref int x, ref int y, byte step)
    {
        int dx, dy;
        switch (quarter)
        {
            case 0:
                (dx, dy) = (1, -1);
                break;
            case 1:
                step = step < 2 ? (byte)(step ^ 1) : step;
                (dx, dy) = (1, 1);
                break;
            case 2:
                (dx, dy) = (-1, 1);
                break;
            default:
                step = step < 2 ? (byte)(step ^ 1) : step;
                (dx, dy) = (-1, -1);
                break;
        }
        if (step != 1)
        {
            x += dx;
        }
        if (step != 0)
        {
            y += dy;
        }
    }

    // a local place is a wall where its block lies outside the part or its ground bit is clear
    // orig: jhpMap_IsWall_ (jhpmap.c)
    private bool IsWall(int x, int y)
    {
        var block = _blocks[(y >> 7) * Around + (x >> 7)];
        return block < 0 || (CurrentPart!.Ground[block][(y & 0x7F) * 16 + ((x & 0x7F) >> 3)] & (1 << (7 - (x & 7)))) == 0;
    }

    // a local place is marked seen (nothing where its block lies outside the part)
    // orig: jhpMap_SetFogBit_ (jhpmap.c)
    private void Explore(int x, int y)
    {
        var block = _blocks[(y >> 7) * Around + (x >> 7)];
        if (block >= 0)
        {
            CurrentPart!.Explored[block][(y & 0x7F) * 16 + ((x & 0x7F) >> 3)] |= (byte)(1 << (7 - (x & 7)));
        }
    }

    /// <summary>The map's state as a fresh load leaves it: no part chosen, no blocks (the original's jhpMap_Create_ after a save).</summary>
    // orig: jhpMap_ResetBlocks_ (jhpmap.c); SaveCurrentGame_ destroys the map and creates it again around the save
    public void Reset()
    {
        Current = -1;
        Array.Fill(_blocks, -1);
    }
}
