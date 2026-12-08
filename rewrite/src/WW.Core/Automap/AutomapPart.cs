namespace WW.Core.Automap;

/// <summary>A marker the player set on a part of the map: its place in the part's pixels, its colour (0 red, 1 green, 2 blue) and its text.</summary>
/// <param name="X">The column in the part's picture.</param>
/// <param name="Y">The row.</param>
/// <param name="Colour">0 red, 1 green, 2 blue.</param>
/// <param name="Text">The text, at most 255 characters.</param>
// orig: AutomapEntry_Create_ (automap.c); the 16-byte AMENTRY (x, y, name, colour)
public sealed record AutomapMarker(int X, int Y, int Colour, string Text)
{
    /// <summary>The 256-byte text field of the markers' file this marker was read from (the bytes after the text are the original's buffer's), or null.</summary>
    public byte[]? TextField { get; init; }
}

/// <summary>
/// One part of a level's map: a picture of <see cref="BlocksWide"/> x <see cref="BlocksHigh"/> blocks of 128 x 128 pixels covering a box of the world, the
/// mask of its open ground (from the map's file) and the mask of what the party has seen (a bit per pixel, the high bit first, 16 bytes a row of a block).
/// </summary>
// orig: jhpMap_Create_ (jhpmap.c); the 1092-byte part: its box at +16, terrain at +40, size in blocks at +44, wall masks at +572, fog masks at
// +576, markers at +580
public sealed class AutomapPart
{
    /// <summary>A block's side in pixels.</summary>
    public const int BlockSide = 128;

    /// <summary>The bytes of a block's mask (a bit per pixel).</summary>
    public const int MaskBytes = BlockSide * BlockSide / 8;

    /// <summary>The most markers a part holds.</summary>
    public const int Markers = 128;

    /// <summary>A part of the map file, its box moved to the world by its terrain (<see cref="Placed"/>).</summary>
    /// <param name="min">The box's lowest corner as the file has it.</param>
    /// <param name="max">Its highest corner.</param>
    /// <param name="terrain">The interior it lies in (-1 none; -5 and -7 two fixed places), whose origin moves the box.</param>
    /// <param name="blocksWide">The picture's width in blocks.</param>
    /// <param name="blocksHigh">Its height in blocks.</param>
    /// <param name="ground">Each block's mask of open ground (bit set: not a wall), <see cref="MaskBytes"/> each, row by row of blocks.</param>
    public AutomapPart(Vec3 min, Vec3 max, int terrain, int blocksWide, int blocksHigh, IReadOnlyList<byte[]> ground)
    {
        Min = min;
        Max = max;
        Terrain = terrain;
        BlocksWide = blocksWide;
        BlocksHigh = blocksHigh;
        Ground = ground;
        Explored = [.. Enumerable.Range(0, blocksWide * blocksHigh).Select(_ => new byte[MaskBytes])];
    }

    /// <summary>The box's lowest corner in the world.</summary>
    public Vec3 Min { get; private set; }

    /// <summary>The box's highest corner in the world.</summary>
    public Vec3 Max { get; private set; }

    /// <summary>The interior the part lies in (-1 none).</summary>
    public int Terrain { get; }

    /// <summary>The picture's width in blocks.</summary>
    public int BlocksWide { get; }

    /// <summary>The picture's height in blocks.</summary>
    public int BlocksHigh { get; }

    /// <summary>The picture's width in pixels.</summary>
    public int Width => BlocksWide * BlockSide;

    /// <summary>The picture's height in pixels.</summary>
    public int Height => BlocksHigh * BlockSide;

    /// <summary>Each block's mask of open ground (bit set: not a wall).</summary>
    public IReadOnlyList<byte[]> Ground { get; }

    /// <summary>Each block's mask of what the party has seen.</summary>
    // orig: jhpMap_FreeBlocks_ (jhpmap.c); our loader's own managed bitmaps belong to this map part
    public IReadOnlyList<byte[]> Explored { get; }

    /// <summary>The markers' slots (null: empty).</summary>
    // orig: AutomapEntry_Free_ (automap.c); our loader's own marker records own the text and leave with the map or slot
    public AutomapMarker?[] MarkerSlots { get; } = new AutomapMarker?[Markers];

    /// <summary>The part's box moved into the world: by the interior's origin, or by the two fixed places of terrains -5 and -7.</summary>
    /// <param name="interiorOrigin">The world place of an interior's origin by its number, null where there is none.</param>
    // orig: jhpMap_AdjustMinMax_ (jhpmap.c); the origin is the BSP's +0x118EC (bspListBSP[b] + 71916)
    public void Placed(Func<int, Vec3?> interiorOrigin)
    {
        var shift = Terrain switch
        {
            -1 => (Vec3?)null,
            -5 => new Vec3(414720f, -55296f, 154624f),
            -7 => new Vec3(322560f, -6144f, 105472f),
            _ => interiorOrigin(Terrain),
        };
        if (shift is { } s)
        {
            Min = new Vec3(s.X + Min.X, s.Y + Min.Y, s.Z + Min.Z);
            Max = new Vec3(s.X + Max.X, s.Y + Max.Y, s.Z + Max.Z);
        }
    }

    /// <summary>The place lies in the part's box (each coordinate above the lowest corner, at most the highest).</summary>
    // orig: jhpMap_ValidPos_ (jhpmap.c)
    public bool Holds(Vec3 at) =>
        at.X > Min.X && at.X <= Max.X && at.Y > Min.Y && at.Y <= Max.Y && at.Z > Min.Z && at.Z <= Max.Z;

    /// <summary>The pixel (x, y) of the picture is open ground the party has seen.</summary>
    // orig: jhpMap_InitBigView_ (jhpmap.c); the big view's seen mask, the file's mask and the fog mask joined; jhpMap_IsVisible_
    public bool Seen(int x, int y)
    {
        var (block, at, bit) = Bit(x, y);
        return (Ground[block][at] & Explored[block][at] & bit) != 0;
    }

    /// <summary>The pixel (x, y) of the picture has been seen (whatever lies there); false outside the picture.</summary>
    // orig: jhpMap_IsFog_ (jhpmap.c); the opposite of its answer
    public bool Explores(int x, int y)
    {
        if (!ValidPoint(x, y, Width, Height))
        {
            return false;
        }
        var (block, at, bit) = Bit(x, y);
        return (Explored[block][at] & bit) != 0;
    }

    /// <summary>Whether the map picture contains the pixel.</summary>
    // orig: Automap_ValidPoint_ (automap.c)
    public static bool ValidPoint(int x, int y, int width, int height) => x >= 0 && x < width && y >= 0 && y < height;

    /// <summary>A marker is set at a place of the picture: its slot, -1 when the part holds <see cref="Markers"/> already, -2 when the place lies outside.</summary>
    // orig: Automap_AddEntry_ (automap.c), jhpMap_AddEntry_ (jhpmap.c)
    public int AddMarker(int x, int y, int colour, string text, byte[]? textField = null)
    {
        if (!ValidPoint(x, y, Width, Height))
        {
            return -2;
        }
        var slot = Array.IndexOf(MarkerSlots, null);
        if (slot < 0)
        {
            return -1;
        }
        MarkerSlots[slot] = new AutomapMarker(x, y, colour, text) { TextField = textField };
        return slot;
    }

    /// <summary>A marker's new text (it loses the field it was read with).</summary>
    // orig: Automap_EditMarker_ (automap.c)
    public void EditMarker(int slot, string text)
    {
        if (slot is >= 0 and < Markers && MarkerSlots[slot] is { } m)
        {
            MarkerSlots[slot] = m with { Text = text, TextField = null };
        }
    }

    /// <summary>A marker moved to a place of the picture (nothing outside it).</summary>
    // orig: Automap_MoveMarker_ (automap.c)
    public void MoveMarker(int slot, int x, int y)
    {
        if (slot is >= 0 and < Markers && MarkerSlots[slot] is { } m && ValidPoint(x, y, Width, Height))
        {
            MarkerSlots[slot] = m with { X = x, Y = y };
        }
    }

    /// <summary>A marker taken away.</summary>
    // orig: Automap_DeleteMarker_ (automap.c)
    public void DeleteMarker(int slot)
    {
        if (slot is >= 0 and < Markers)
        {
            MarkerSlots[slot] = null;
        }
    }

    /// <summary>The first marker within 7 pixels of a place each way, -1 none.</summary>
    // orig: Automap_MarkerClick_ (automap.c)
    public int MarkerAt(int x, int y) =>
        Array.FindIndex(MarkerSlots, m => m is not null && m.X - 8 < x && m.X + 8 > x && m.Y - 8 < y && m.Y + 8 > y);

    // the block of a pixel, the byte of its row in the block's mask, and its bit (the high bit the leftmost pixel)
    private (int Block, int At, byte Bit) Bit(int x, int y) =>
        ((x / BlockSide) + (y / BlockSide) * BlocksWide, (y % BlockSide) * (BlockSide / 8) + (x % BlockSide) / 8, (byte)(0x80 >> (x % 8)));
}
