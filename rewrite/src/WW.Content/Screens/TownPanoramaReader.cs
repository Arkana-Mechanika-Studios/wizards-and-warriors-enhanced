using System.Buffers.Binary;

namespace WW.Content.Screens;

/// <summary>
/// A town's panorama (<c>townavi/townhubN.avi</c>): 64 frames of the turning view, MS Video 1 ('CRAM') at 16 bits, drawn unscaled from the frame's top left
/// into the hub's 440 x 374 view at (100, 0). The frames are decoded in turn on first use (a frame keeps the blocks the next does not send) and kept.
/// </summary>
// orig: InitTown_ (townhub.c), TownAVI_Draw_, TownAVI_FrameCopy16_ (townavi.c), Avi__FrameGet_ (avi.c); the first
// C: opens townAvi[n % 3]; TownAVI_Draw_ gets frame TownAVI_CurrFrame (Windows' AVIFile and the system's MS Video 1 codec decode it) and TownAVI_FrameCopy16_
// C: copies TOWNAVI_W x TOWNAVI_H (440 x 374) of it to the screen at TOWNAVI_X = 100. The codec's format is the published MS Video 1 one (4 x 4 blocks from
// C: the bottom row of blocks up; a skip, one, two or eight colours)
public sealed class TownPanorama
{
    /// <summary>The panorama movies' files, by town.</summary>
    // orig: _townAvi (townhub.c); the names InitTown_ opens
    public static IReadOnlyList<string> Files { get; } = ["townavi/townhub1.avi", "townavi/townhub2.avi", "townavi/townhub3.avi"];

    /// <summary>The view's width the hub shows (TOWNAVI_W).</summary>
    public const int ViewWidth = 440;

    /// <summary>The view's height (TOWNAVI_H).</summary>
    public const int ViewHeight = 374;

    private const uint Cram = 0x4D415243;     // 'CRAM'
    private const int Block = 4;
    private readonly ReadOnlyMemory<byte> _file;
    private readonly AviIndex _index;
    private readonly List<ushort[]> _decoded = [];

    /// <summary>Indexes a panorama movie.</summary>
    /// <exception cref="ContentFormatException">Not a 16-bit MS Video 1 movie.</exception>
    public TownPanorama(ReadOnlyMemory<byte> file, string what)
    {
        _file = file;
        _index = AviIndex.Read(file.Span, what);
        if (_index.Compression != Cram || _index.Bits != 16 || _index.Width % Block != 0 || _index.Height % Block != 0)
        {
            throw new ContentFormatException($"{what}: {_index.Bits} bits with compression {_index.Compression:X}, not 16-bit MS Video 1 in whole blocks");
        }
        What = what;
    }

    /// <summary>The file's name, for messages.</summary>
    public string What { get; }

    /// <summary>How many frames.</summary>
    public int FrameCount => _index.Frames.Count;

    /// <summary>
    /// The view of frame <paramref name="frame"/> as the hub shows it: <see cref="ViewWidth"/> x <see cref="ViewHeight"/> RGBA bytes from the frame's top left
    /// (the frame's 5-bit channels widened to 8).
    /// </summary>
    /// <exception cref="ContentFormatException">A frame's data runs short.</exception>
    public byte[] View(int frame)
    {
        frame = Math.Clamp(frame, 0, FrameCount - 1);
        while (_decoded.Count <= frame)
        {
            var next = _decoded.Count == 0 ? new ushort[_index.Width * _index.Height] : (ushort[])_decoded[^1].Clone();
            var (start, length) = _index.Frames[_decoded.Count];
            Decode(_file.Span.Slice(start, length), next);
            _decoded.Add(next);
        }
        var pixels = _decoded[frame];
        var rgba = new byte[ViewWidth * ViewHeight * 4];
        for (var y = 0; y < Math.Min(ViewHeight, _index.Height); y++)
        {
            for (var x = 0; x < Math.Min(ViewWidth, _index.Width); x++)
            {
                var c = pixels[(y * _index.Width) + x];
                var at = ((y * ViewWidth) + x) * 4;
                int r = (c >> 10) & 31, g = (c >> 5) & 31, b = c & 31;
                (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]) = ((byte)((r << 3) | (r >> 2)), (byte)((g << 3) | (g >> 2)), (byte)((b << 3) | (b >> 2)), 255);
            }
        }
        return rgba;
    }

    // one frame over the last one's pixels (rows top first): the blocks from the bottom row of blocks up, left to right; in a block the rows from its bottom up
    private void Decode(ReadOnlySpan<byte> d, ushort[] pixels)
    {
        var (width, wide, high) = (_index.Width, _index.Width / Block, _index.Height / Block);
        var at = 0;
        var skip = 0;
        Span<ushort> colours = stackalloc ushort[8];
        for (var by = high - 1; by >= 0; by--)
        {
            for (var bx = 0; bx < wide; bx++)
            {
                if (skip > 0)
                {
                    skip--;
                    continue;
                }
                if (at + 2 > d.Length)
                {
                    return;                       // the frame's data ends: the rest of the blocks are kept
                }
                var (a, b) = (d[at], d[at + 1]);
                at += 2;
                var (left, bottom) = (bx * Block, (by * Block) + Block - 1);
                if ((b & 0xFC) == 0x84)
                {
                    skip = ((b - 0x84) << 8) + a - 1;
                }
                else if (b < 0x80)
                {
                    var flags = (b << 8) | a;
                    colours[0] = Word(d, ref at);
                    colours[1] = Word(d, ref at);
                    var eight = (colours[0] & 0x8000) != 0;
                    for (var i = 2; eight && i < 8; i++)
                    {
                        colours[i] = Word(d, ref at);
                    }
                    for (var py = 0; py < Block; py++)
                    {
                        for (var px = 0; px < Block; px++, flags >>= 1)
                        {
                            var pick = (flags & 1) ^ 1;
                            pixels[((bottom - py) * width) + left + px] = (ushort)(colours[eight ? ((py & 2) << 1) + (px & 2) + pick : pick] & 0x7FFF);
                        }
                    }
                }
                else
                {
                    var one = (ushort)(((b << 8) | a) & 0x7FFF);
                    for (var py = 0; py < Block; py++)
                    {
                        pixels.AsSpan(((bottom - py) * width) + left, Block).Fill(one);
                    }
                }
            }
        }
    }

    private static ushort Word(ReadOnlySpan<byte> d, ref int at)
    {
        if (at + 2 > d.Length)
        {
            throw new ContentFormatException("a panorama frame's block runs past its data");
        }
        var w = BinaryPrimitives.ReadUInt16LittleEndian(d[at..]);
        at += 2;
        return w;
    }
}
