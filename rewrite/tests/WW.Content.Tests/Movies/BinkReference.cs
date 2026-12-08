using System.Buffers.Binary;
using WW.Content.Movies;

namespace WW.Content.Tests.Movies;

/// <summary>
/// The reference of the Bink decoder's tests: what the game's own player (<c>binkw32.dll</c>) decodes from a movie, dumped by
/// <c>a study tool</c> into the oracle folder <c>bink/&lt;movie&gt;</c> (scratch only): per frame a hash of the planes and of the 32-bit
/// picture, some whole pictures, and each sound track's samples.
/// </summary>
// new: replaces nothing in the original; test support
internal sealed class BinkReference
{
    private const int HashesPerFrame = 3;
    private readonly string _folder;
    private readonly byte[] _hashes;

    private BinkReference(string folder)
    {
        _folder = folder;
        _hashes = File.ReadAllBytes(Path.Combine(folder, "hashes.bin"));
    }

    /// <summary>The game's movie <paramref name="movie"/> (<c>intro</c>, <c>book</c>) and its reference; null (reported NOT RUN) without the game or the dump.</summary>
    public static (BinkFile File, BinkReference Reference)? Open(string movie, string test)
    {
        if (GameFiles.Directory is null)
        {
            GameFiles.ReportNotRun(test, $"movie/{movie}.bik");
            return null;
        }
        var folder = OracleDumps.Folder(Path.Combine("bink", movie), "a study tool", test);
        if (folder is null)
        {
            return null;
        }
        var path = Path.Combine(GameFiles.Directory, "movie", movie + ".bik");
        return (BinkFile.Open(File.OpenRead(path), movie + ".bik"), new BinkReference(folder));
    }

    /// <summary>The format's tables, read from the game folder's player (call after <see cref="Open"/> found the game).</summary>
    public static BinkTables PlayerTables() => BinkTables.FromPlayer(File.ReadAllBytes(Path.Combine(GameFiles.Directory!, BinkTables.PlayerFile)));

    /// <summary>How many frames the player decoded.</summary>
    public int FrameCount => _hashes.Length / (8 * HashesPerFrame);

    /// <summary>The player's hash of frame <paramref name="frame"/>'s planes (brightness, then the red, then the blue difference, rows without padding).</summary>
    public ulong PlanesHash(int frame) => BinaryPrimitives.ReadUInt64LittleEndian(_hashes.AsSpan(frame * 8 * HashesPerFrame));

    /// <summary>The player's hash of frame <paramref name="frame"/>'s 32-bit picture (blue, green, red and a spare byte per pixel).</summary>
    public ulong PictureHash(int frame) => BinaryPrimitives.ReadUInt64LittleEndian(_hashes.AsSpan((frame * 8 * HashesPerFrame) + 8));

    /// <summary>The player's hash of frame <paramref name="frame"/>'s 16-bit picture (5 bits of red, 6 of green, 5 of blue: the game's own screens).</summary>
    public ulong HighColourHash(int frame) => BinaryPrimitives.ReadUInt64LittleEndian(_hashes.AsSpan((frame * 8 * HashesPerFrame) + 16));

    /// <summary>The frames whose whole pictures were dumped.</summary>
    public IReadOnlyList<int> DumpedFrames() =>
        [.. Directory.EnumerateFiles(_folder, "f*.yv12").Select(f => int.Parse(Path.GetFileNameWithoutExtension(f)[1..])).Order()];

    /// <summary>The player's planes of a dumped frame.</summary>
    public byte[] Planes(int frame) => File.ReadAllBytes(Path.Combine(_folder, $"f{frame:D5}.yv12"));

    /// <summary>The player's 32-bit picture of a dumped frame.</summary>
    public byte[] Picture(int frame) => File.ReadAllBytes(Path.Combine(_folder, $"f{frame:D5}.bgrx"));

    /// <summary>
    /// The player's samples of sound track <paramref name="track"/>, all frames, as 16-bit numbers: the player gives a track not marked
    /// <paramref name="sixteenBit"/> as unsigned bytes, which are the high 8 bits (128 is silence).
    /// </summary>
    public short[] Sound(int track, bool sixteenBit)
    {
        var bytes = File.ReadAllBytes(Path.Combine(_folder, $"track{track}.pcm"));
        if (!sixteenBit)
        {
            return [.. bytes.Select(b => (short)((b - 128) << 8))];
        }
        var samples = new short[bytes.Length / 2];
        Buffer.BlockCopy(bytes, 0, samples, 0, samples.Length * 2);
        return samples;
    }

    /// <summary>How many bytes of sound track <paramref name="track"/> the player gave with each frame.</summary>
    public int[] SoundBytesPerFrame(int track)
    {
        var bytes = File.ReadAllBytes(Path.Combine(_folder, $"track{track}.len"));
        var counts = new int[bytes.Length / 4];
        Buffer.BlockCopy(bytes, 0, counts, 0, bytes.Length);
        return counts;
    }

    /// <summary>The planes of a decoded picture laid out as the player's dump: brightness, the red, then the blue difference, rows without padding.</summary>
    public static byte[] Layout(BinkVideo video)
    {
        var size = video.Planes.Sum(p => p.Width * p.Height);
        var bytes = new byte[size];
        var at = 0;
        foreach (var plane in new[] { video.Planes[0], video.Planes[2], video.Planes[1] })
        {
            for (var y = 0; y < plane.Height; y++)
            {
                plane.Samples.AsSpan(y * plane.Stride, plane.Width).CopyTo(bytes.AsSpan(at));
                at += plane.Width;
            }
        }
        return bytes;
    }

    /// <summary>Our picture (red, green, blue, 255) in the layout of the player's 32-bit one (blue, green, red, 0).</summary>
    public static byte[] AsThePlayers(ReadOnlySpan<byte> rgba)
    {
        var bytes = new byte[rgba.Length];
        for (var i = 0; i < rgba.Length; i += 4)
        {
            (bytes[i], bytes[i + 1], bytes[i + 2]) = (rgba[i + 2], rgba[i + 1], rgba[i]);
        }
        return bytes;
    }

    /// <summary>Our picture (red, green, blue, 255) cut to a 16-bit screen's pixels: red's high 5 bits, green's 6, blue's 5, low byte first.</summary>
    public static byte[] AsHighColour(ReadOnlySpan<byte> rgba)
    {
        var bytes = new byte[rgba.Length / 2];
        for (var i = 0; i < rgba.Length; i += 4)
        {
            var pixel = ((rgba[i] >> 3) << 11) | ((rgba[i + 1] >> 2) << 5) | (rgba[i + 2] >> 3);
            (bytes[i / 2], bytes[(i / 2) + 1]) = ((byte)pixel, (byte)(pixel >> 8));
        }
        return bytes;
    }

    /// <summary>The FNV-1a 64-bit hash the dump tool uses.</summary>
    public static ulong Hash(ReadOnlySpan<byte> bytes)
    {
        var hash = 0xCBF29CE484222325UL;
        foreach (var b in bytes)
        {
            hash = (hash ^ b) * 0x100000001B3UL;
        }
        return hash;
    }
}
