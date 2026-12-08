using System.Buffers.Binary;
using WW.Content.ExeTables;
using WW.Core.Screens;

namespace WW.Content.Screens;

/// <summary>
/// The town's map: the mask movie of each town (townavi/townmskN.avi), an uncompressed movie of 64 frames whose colours say which building or gate a point of
/// the panorama belongs to. The original draws a frame into a 440 x 374 picture of 16-bit values (5 red, 6 green, 5 blue bits, the low bits cut) and reads the
/// value under the cursor.
/// </summary>
// orig: TownAVI_Init_, TownAVI_ViewPoint2MaskVal_ (townavi.c)
// orig: Avi__FrameGet_ (avi.c)
// Avi__FrameGet_ draws the frame unscaled from its top left
public sealed class TownMap : ITownMap
{
    /// <summary>The mask movies' files, by town.</summary>
    // orig: _townMask (townhub.c); the names InitTown_ (townhub.c) opens
    public static IReadOnlyList<string> Files { get; } = ["townavi/townmsk1.avi", "townavi/townmsk2.avi", "townavi/townmsk3.avi"];

    private const int BytesPerPixel = 3;
    private readonly Movie?[] _movies;
    private readonly Func<int, ReadOnlyMemory<byte>> _file;

    /// <summary>A map over the towns' mask movies, each read when a town is first asked for.</summary>
    /// <param name="file">The whole file of a town's mask movie.</param>
    public TownMap(Func<int, ReadOnlyMemory<byte>> file)
    {
        _file = file;
        _movies = new Movie?[Files.Count];
    }

    /// <inheritdoc/>
    /// <exception cref="ContentFormatException">The movie is not an uncompressed 24-bit movie, or has no such frame or point.</exception>
    public ushort ValueAt(int town, int frame, int x, int y)
    {
        var movie = _movies[town] ??= Movie.Read(_file(town), Files[town]);
        if ((uint)frame >= (uint)movie.Frames.Count || (uint)x >= (uint)movie.Width || (uint)y >= (uint)movie.Height)
        {
            throw new ContentFormatException($"{Files[town]}: no frame {frame} or no point ({x}, {y}) in a {movie.Width} x {movie.Height} movie of {movie.Frames.Count} frames");
        }
        // a frame's rows run bottom up, each padded to four bytes; a pixel is blue, green, red
        var row = (movie.Width * BytesPerPixel + 3) & ~3;
        var at = movie.Frames[frame] + (movie.Height - 1 - y) * row + x * BytesPerPixel;
        var pixel = movie.File.Span.Slice(at, BytesPerPixel);
        return (ushort)((pixel[2] >> 3) << 11 | (pixel[1] >> 2) << 5 | pixel[0] >> 3);
    }

    // one movie: its picture size and where each frame's pixels start in the file
    // new: the reader's own index of an AVI file (the original asks Windows' AVIFile for a frame); the walk is AviIndex's (shared with the panorama)
    private sealed record Movie(ReadOnlyMemory<byte> File, int Width, int Height, IReadOnlyList<int> Frames)
    {
        // the stream's format must be 24 bits uncompressed
        public static Movie Read(ReadOnlyMemory<byte> file, string what)
        {
            var index = AviIndex.Read(file.Span, what);
            if (index.Bits != 8 * BytesPerPixel || index.Compression != 0)
            {
                throw new ContentFormatException($"{what}: {index.Bits} bits with compression {index.Compression:X}, not 24 bits uncompressed");
            }
            var size = ((index.Width * BytesPerPixel + 3) & ~3) * index.Height;
            if (index.Frames.Any(f => f.Start + size > file.Length))
            {
                throw new ContentFormatException($"{what}: a frame runs past the file's end");
            }
            return new Movie(file, index.Width, index.Height, [.. index.Frames.Select(f => f.Start)]);
        }
    }
}

/// <summary>Reader of the town's tables compiled into the EXE: each town's mask values for its buildings and gates, and the frame the view starts at.</summary>
// orig: TownAVI_maskShop0, TownAVI_maskShop1, TownAVI_maskShop2, TownAVI_maskGate0
// orig: TownAVI_maskGate1
// orig: TownAVI_maskGate2, TownAVI_CurrFrame (townavi.c)
// orig: TownAVI_mask2shop_, TownAVI_mask2gate_ (townavi.c)
// read by the two mask functions
public static class TownTablesReader
{
    private const uint Shops = 0x5EAA96, Gates = 0x5EAB02, StartFrame = 0x5EAB24;
    private const int ShopWords = 18, GateWords = 3, Towns = 3;
    private const ushort End = 0xFFFF;

    /// <summary>The tables.</summary>
    public static TownMapTables Read(ExeImage exe) => new(
        [.. Enumerable.Range(0, Towns).Select(t => List(exe, Shops + (uint)(t * ShopWords * 2), ShopWords))],
        [.. Enumerable.Range(0, Towns).Select(t => List(exe, Gates + (uint)(t * GateWords * 2), GateWords))],
        exe.ReaderAt(StartFrame, 4).ReadInt32());

    // the words up to the end mark (0xFFFF) or the table's size
    private static IReadOnlyList<ushort> List(ExeImage exe, uint at, int words)
    {
        var r = exe.ReaderAt(at, words * 2);
        var values = new List<ushort>();
        for (var i = 0; i < words; i++)
        {
            var value = r.ReadUInt16();
            if (value == End)
            {
                break;
            }
            values.Add(value);
        }
        return values;
    }
}

/// <summary>A picture file's size: the width and height of a Windows bitmap's header, which is all the screens' layouts need of a button's picture.</summary>
// orig: Bmp16_LoadFromBMP_ (bmp16.c); the loaded picture's first two dwords are the file's width and height
public static class PictureSizeReader
{
    private const int WidthOffset = 18, HeaderEnd = 26;

    /// <summary>The size of the bitmap file <paramref name="file"/>.</summary>
    /// <exception cref="ContentFormatException">Not a bitmap file.</exception>
    public static ScreenSize Read(ReadOnlyMemory<byte> file, string what)
    {
        var d = file.Span;
        if (d.Length < HeaderEnd || d[0] != (byte)'B' || d[1] != (byte)'M')
        {
            throw new ContentFormatException($"{what}: not a bitmap file");
        }
        var height = BinaryPrimitives.ReadInt32LittleEndian(d[(WidthOffset + 4)..]);
        return new ScreenSize(BinaryPrimitives.ReadInt32LittleEndian(d[WidthOffset..]), height < 0 ? -height : height);
    }
}
