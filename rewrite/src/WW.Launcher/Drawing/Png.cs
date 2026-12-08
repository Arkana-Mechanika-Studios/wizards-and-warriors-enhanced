using System.Buffers.Binary;
using System.IO.Compression;

namespace WW.Launcher;

// new: Png, after Darklands Restoration's launcher drawing code (the user's own code, GPL-3): rewrite/PROVENANCE.md
/// <summary>
/// Reads the launcher's art: 8-bit RGB, RGBA or palette (256 colours) PNG files, not interlaced, as a study tool writes
/// them (the launcher references no picture library). Anything else is refused (<see cref="InvalidDataException"/>).
/// </summary>
internal static class Png
{
    private static ReadOnlySpan<byte> Signature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static Image Read(ReadOnlySpan<byte> file)
    {
        if (file.Length < 8 || !file[..8].SequenceEqual(Signature))
        {
            throw new InvalidDataException("not a PNG file");
        }
        int width = 0, height = 0, channels = 0;
        uint[]? palette = null; // colour type 3: one byte a pixel, an index into PLTE
        using var compressed = new MemoryStream();
        for (var at = 8; ;)
        {
            if (at + 12 > file.Length)
            {
                throw new InvalidDataException("PNG ends before IEND");
            }
            var length = BinaryPrimitives.ReadInt32BigEndian(file[at..]);
            if (length < 0 || at + 12 + length > file.Length)
            {
                throw new InvalidDataException("PNG chunk runs past the end");
            }
            var type = file.Slice(at + 4, 4);
            var data = file.Slice(at + 8, length);
            at += 12 + length;
            if (type.SequenceEqual("IHDR"u8))
            {
                width = BinaryPrimitives.ReadInt32BigEndian(data);
                height = BinaryPrimitives.ReadInt32BigEndian(data[4..]);
                channels = data[9] switch { 2 => 3, 6 => 4, 3 => 1, _ => 0 };
                palette = data[9] == 3 ? [] : null;
                if (data[8] != 8 || channels == 0 || data[12] != 0 || width <= 0 || height <= 0 || (long)width * height > 1 << 24)
                {
                    throw new InvalidDataException("only 8-bit RGB, RGBA or palette PNG files, not interlaced (convert with Convert-LauncherArt.ps1)");
                }
            }
            else if (type.SequenceEqual("PLTE"u8) && palette is not null)
            {
                palette = new uint[data.Length / 3];
                for (var c = 0; c < palette.Length; c++)
                {
                    palette[c] = 0xFF000000 | (uint)data[3 * c] << 16 | (uint)data[(3 * c) + 1] << 8 | data[(3 * c) + 2];
                }
            }
            else if (type.SequenceEqual("IDAT"u8))
            {
                compressed.Write(data);
            }
            else if (type.SequenceEqual("IEND"u8))
            {
                break;
            }
        }
        var stride = width * channels;
        var raw = new byte[(stride + 1) * height];
        compressed.Position = 0;
        using (var z = new ZLibStream(compressed, CompressionMode.Decompress))
        {
            z.ReadExactly(raw);
        }
        var previous = new byte[stride];
        var current = new byte[stride];
        var argb = new uint[width * height];
        for (var y = 0; y < height; y++)
        {
            var line = raw.AsSpan(y * (stride + 1), stride + 1);
            Unfilter(line[0], line[1..], previous, current, channels);
            for (var x = 0; x < width; x++)
            {
                var i = x * channels;
                if (palette is not null)
                {
                    argb[y * width + x] = current[i] < palette.Length ? palette[current[i]] : throw new InvalidDataException("PNG palette index out of range");
                    continue;
                }
                var a = channels == 4 ? (uint)current[i + 3] : 0xFF;
                argb[y * width + x] = a << 24 | (uint)current[i] << 16 | (uint)current[i + 1] << 8 | current[i + 2];
            }
            (previous, current) = (current, previous);
        }
        return new Image(width, height, argb);
    }

    private static void Unfilter(byte filter, ReadOnlySpan<byte> line, byte[] previous, byte[] current, int bpp)
    {
        for (var i = 0; i < line.Length; i++)
        {
            int left = i >= bpp ? current[i - bpp] : 0;
            int up = previous[i];
            int upLeft = i >= bpp ? previous[i - bpp] : 0;
            var predicted = filter switch
            {
                0 => 0,
                1 => left,
                2 => up,
                3 => (left + up) / 2,
                4 => Paeth(left, up, upLeft),
                _ => throw new InvalidDataException($"PNG row filter {filter} unknown"),
            };
            current[i] = (byte)(line[i] + predicted);
        }
    }

    private static int Paeth(int a, int b, int c)
    {
        var p = a + b - c;
        var (pa, pb, pc) = (Math.Abs(p - a), Math.Abs(p - b), Math.Abs(p - c));
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }
}
