using WW.Core;
using WW.Core.Automap;

namespace WW.Content.Maps;

/// <summary>
/// A level's map file (<c>maps/lm0b&lt;level&gt;.lm</c>): a 16-byte header (the signature "MP", 19,533), the count of parts, then each part's 572-byte
/// record (where its blocks and masks lie, its box in the world, its interior, its size in blocks, the bytes of a block and of a mask, its 256 colours in
/// 5-6-5 bits); each part's picture is its blocks of 128 x 128 palette indices one after another, its mask of open ground one 2,048-byte mask a block.
/// </summary>
// orig: jhpMap_Create_ (jhpmap.c); the header and the parts' records; jhpMap_InitBigView_ reads the blocks and the masks
// tests: LevelMapFileTests
public sealed class LevelMapFile
{
    /// <summary>The header's first word.</summary>
    public const int Signature = 19533;

    private const int HeaderBytes = 16, PartBytes = 572, Colours = 256, PaletteAt = 60;

    private readonly byte[] _bytes;
    private readonly PartRecord[] _parts;
    private readonly byte[]?[] _pixels;          // each part's picture, decoded on first use (the map screens ask for it every frame)
    private readonly ushort[]?[] _palettes;

    private LevelMapFile(byte[] bytes, PartRecord[] parts)
    {
        _bytes = bytes;
        _parts = parts;
        _pixels = new byte[]?[parts.Length];
        _palettes = new ushort[]?[parts.Length];
    }

    /// <summary>The map file of level <paramref name="level"/> in the game's folder.</summary>
    public static string FileName(int level) => $"maps/lm0b{level}.lm";

    /// <summary>The count of parts.</summary>
    public int PartCount => _parts.Length;

    /// <summary>Reads a map file.</summary>
    /// <exception cref="ContentFormatException">The signature is not the map's, or the file is shorter than its records say.</exception>
    public static LevelMapFile Parse(byte[] bytes)
    {
        var r = new ByteReader(bytes, "level map");
        if (r.ReadInt32() != Signature)
        {
            throw r.Fail("not a level map (signature)");
        }
        r.Seek(HeaderBytes);
        var parts = new PartRecord[r.ReadInt32()];
        for (var i = 0; i < parts.Length; i++)
        {
            var at = r.Position;
            var dataAt = r.ReadInt32();
            r.Skip(4);
            var maskAt = r.ReadInt32();
            r.Skip(4);
            var min = new Vec3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            var max = new Vec3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            parts[i] = new PartRecord(at, dataAt, maskAt, min, max, r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
            r.Seek(at + PartBytes);
            if (dataAt + (long)parts[i].BlockBytes * parts[i].Blocks > bytes.Length || maskAt + (long)parts[i].MaskBytes * parts[i].Blocks > bytes.Length)
            {
                throw r.Fail($"part {i}'s blocks lie past the file's end");
            }
        }
        return new LevelMapFile(bytes, parts);
    }

    /// <summary>The parts as the game starts them: their boxes in the world (moved by <paramref name="interiorOrigin"/>), their masks of open ground, nothing explored.</summary>
    /// <param name="interiorOrigin">The world place of an interior's origin by its number, null where the level has none.</param>
    // orig: jhpMap_Create_ (jhpmap.c); each part's masks read at its mask offset, jhpMap_AdjustMinMax_
    public IReadOnlyList<AutomapPart> NewParts(Func<int, Vec3?> interiorOrigin) => [.. _parts.Select(p =>
    {
        var ground = Enumerable.Range(0, p.Blocks).Select(k => _bytes.AsSpan(p.MaskAt + k * p.MaskBytes, AutomapPart.MaskBytes).ToArray()).ToArray();
        var part = new AutomapPart(p.Min, p.Max, p.Terrain, p.BlocksWide, p.BlocksHigh, ground);
        part.Placed(interiorOrigin);
        return part;
    })];

    /// <summary>A part's 256 colours (5-6-5 bits); read once.</summary>
    public ReadOnlySpan<ushort> Palette(int part) =>
        _palettes[part] ??= [.. Enumerable.Range(0, Colours).Select(c => BitConverter.ToUInt16(_bytes, _parts[part].At + PaletteAt + 2 * c))];

    /// <summary>A part's picture: a palette index per pixel, row by row (its width the part's blocks times 128); decoded once.</summary>
    public ReadOnlySpan<byte> Pixels(int part) => _pixels[part] ??= Decode(part);

    // orig: jhpMap_InitBigView_ (jhpmap.c); each block's 128 rows of 128 bytes at the data offset plus the block's number times the block's bytes
    private byte[] Decode(int part)
    {
        var p = _parts[part];
        var width = p.BlocksWide * AutomapPart.BlockSide;
        var pixels = new byte[width * p.BlocksHigh * AutomapPart.BlockSide];
        for (var by = 0; by < p.BlocksHigh; by++)
        {
            for (var bx = 0; bx < p.BlocksWide; bx++)
            {
                var from = p.DataAt + p.BlockBytes * (bx + p.BlocksWide * by);
                for (var row = 0; row < AutomapPart.BlockSide; row++)
                {
                    _bytes.AsSpan(from + row * AutomapPart.BlockSide, AutomapPart.BlockSide)
                        .CopyTo(pixels.AsSpan((by * AutomapPart.BlockSide + row) * width + bx * AutomapPart.BlockSide));
                }
            }
        }
        return pixels;
    }

    // a part's record: where it lies in the file, where its blocks and masks lie, its box, interior, size in blocks and the bytes of a block and a mask
    // orig: jhpMap_Create_ (jhpmap.c); the 572 bytes read of each part
    private sealed record PartRecord(int At, int DataAt, int MaskAt, Vec3 Min, Vec3 Max, int Terrain, int BlocksWide, int BlocksHigh, int BlockBytes, int MaskBytes)
    {
        public int Blocks => BlocksWide * BlocksHigh;
    }
}
