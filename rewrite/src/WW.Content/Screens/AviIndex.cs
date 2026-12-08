using System.Buffers.Binary;

namespace WW.Content.Screens;

/// <summary>A movie file's index: its picture size, its video stream's format, and where each frame's data is in the file.</summary>
/// <param name="Width">Pixels across (the main header's).</param>
/// <param name="Height">Pixel rows.</param>
/// <param name="Bits">Bits a pixel of the stream's format.</param>
/// <param name="Compression">The stream's compression code (0 uncompressed; 'CRAM' MS Video 1).</param>
/// <param name="Frames">Each frame's data: its start in the file and its length, in order.</param>
// new: the readers' own index of an AVI file (the original asks Windows' AVIFile for a frame)
// orig: Avi__FrameGet_ (avi.c); the original's frame access this index replaces
internal sealed record AviIndex(int Width, int Height, int Bits, uint Compression, IReadOnlyList<(int Start, int Length)> Frames)
{
    private const int ChunkHeader = 8, ListHeader = 12, MainHeaderFields = 40, BitCountOffset = 14, CompressionOffset = 16;

    /// <summary>Reads the index: the RIFF's main header gives the size, the stream's format its bits and compression, the frames are the movie list's video chunks.</summary>
    /// <exception cref="ContentFormatException">Not an AVI file, or a chunk runs past its end.</exception>
    public static AviIndex Read(ReadOnlySpan<byte> d, string what)
    {
        if (d.Length < ListHeader || !Tag(d, 0, "RIFF") || !Tag(d, 8, "AVI "))
        {
            throw new ContentFormatException($"{what}: not an AVI file");
        }
        var index = new Builder();
        Walk(d, ListHeader, d.Length, what, index);
        if (index.Width <= 0 || index.Height <= 0 || index.Frames.Count == 0)
        {
            throw new ContentFormatException($"{what}: no picture size or no frames");
        }
        return new AviIndex(index.Width, index.Height, index.Bits, index.Compression, index.Frames);
    }

    private static void Walk(ReadOnlySpan<byte> d, int from, int to, string what, Builder index)
    {
        for (var p = from; p + ChunkHeader <= to;)
        {
            var size = BinaryPrimitives.ReadInt32LittleEndian(d[(p + 4)..]);
            if (size < 0 || p + ChunkHeader + size > d.Length)
            {
                throw new ContentFormatException($"{what}: a chunk at {p} runs past the file's end");
            }
            if (Tag(d, p, "LIST"))
            {
                Walk(d, p + ListHeader, p + ChunkHeader + size, what, index);
            }
            else if (Tag(d, p, "avih") && size >= MainHeaderFields)
            {
                index.Width = BinaryPrimitives.ReadInt32LittleEndian(d[(p + ChunkHeader + 32)..]);
                index.Height = BinaryPrimitives.ReadInt32LittleEndian(d[(p + ChunkHeader + 36)..]);
            }
            else if (Tag(d, p, "strf") && size > CompressionOffset + 4)
            {
                index.Bits = BinaryPrimitives.ReadUInt16LittleEndian(d[(p + ChunkHeader + BitCountOffset)..]);
                index.Compression = BinaryPrimitives.ReadUInt32LittleEndian(d[(p + ChunkHeader + CompressionOffset)..]);
            }
            else if (d[p + 2] == (byte)'d' && d[p + 3] is (byte)'b' or (byte)'c')
            {
                // a video frame: '00db' uncompressed, '00dc' compressed
                index.Frames.Add((p + ChunkHeader, size));
            }
            p += ChunkHeader + size + (size & 1);
        }
    }

    private static bool Tag(ReadOnlySpan<byte> d, int at, string tag) =>
        d[at] == tag[0] && d[at + 1] == tag[1] && d[at + 2] == tag[2] && d[at + 3] == tag[3];

    // new: the index's fields while the walk fills them
    private sealed class Builder
    {
        public int Width, Height, Bits;
        public uint Compression;
        public List<(int, int)> Frames { get; } = [];
    }
}
