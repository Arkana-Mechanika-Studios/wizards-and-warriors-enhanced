using System.Buffers.Binary;

namespace WW.Content.Sound;

/// <summary>The format of a wave file's sound: its format tag, channels, sample rate, average bytes a second and bits a sample.</summary>
/// <param name="Tag">The format tag: 1 for PCM (every game file); 0 when the file has no "fmt " chunk.</param>
/// <param name="Channels">Channels (1 in every game file).</param>
/// <param name="SampleRate">Samples a second (11,025 in nearly every game file; 22,050 and 44,100 in a few).</param>
/// <param name="AverageBytesPerSecond">The header's bytes a second (the speech's play time is reckoned with it).</param>
/// <param name="BitsPerSample">8 (unsigned) or 16 (signed).</param>
// new: a wave file's "fmt " chunk
public readonly record struct WaveFormat(int Tag, int Channels, int SampleRate, int AverageBytesPerSecond, int BitsPerSample);

/// <summary>A wave file's sound decoded to signed 16-bit samples, interleaved by channel.</summary>
/// <param name="Format">The file's format (its bits a sample as read; the samples are 16-bit whatever they were).</param>
/// <param name="Samples">The samples, 8-bit ones widened (an unsigned byte b becomes (b - 128) x 256).</param>
// new: a decoded wave file
public sealed record WaveSound(WaveFormat Format, short[] Samples)
{
    /// <summary>The number of sample frames (samples a channel).</summary>
    public int FrameCount => Samples.Length / Math.Max(1, Format.Channels);
}

/// <summary>
/// Reads RIFF wave files: the "fmt " chunk's PCM format and the "data" chunk's samples, any other chunk (LIST, fact, cue, smpl, DISP) stepped over. The game's
/// 6,765 wave files are all PCM mono: 11,025 Hz 16-bit but for six 44,100 Hz 16-bit sounds and the 22,050 Hz 8-bit <c>button.wav</c>.
/// </summary>
// new: the original hands the files to DirectSound through its sound cache; the reading is ours
// orig: Audio__WaveInit_ (audioc.c), Audio__WaveFileOpen_ (audioc.c)
public static class WaveFile
{
    private const int RiffHeader = 12, ChunkHeader = 8, FormatSize = 16, Pcm = 1;

    /// <summary>The file's format (all zero without a "fmt " chunk) and the place and length of its sound data (0 and 0 without a "data" chunk).</summary>
    /// <exception cref="ContentFormatException">The file is not a RIFF wave file.</exception>
    public static (WaveFormat Format, int DataOffset, int DataLength) Header(ReadOnlySpan<byte> wave)
    {
        if (wave.Length < RiffHeader || !wave[..4].SequenceEqual("RIFF"u8) || !wave[8..12].SequenceEqual("WAVE"u8))
        {
            throw new ContentFormatException("not a RIFF wave file");
        }
        var format = default(WaveFormat);
        int dataOffset = 0, dataLength = 0;
        for (var at = RiffHeader; at + ChunkHeader <= wave.Length;)
        {
            var id = wave.Slice(at, 4);
            var size = BinaryPrimitives.ReadUInt32LittleEndian(wave[(at + 4)..]);
            var body = at + ChunkHeader;
            if (id.SequenceEqual("fmt "u8) && body + FormatSize <= wave.Length)
            {
                var f = wave[body..];
                format = new WaveFormat(BinaryPrimitives.ReadUInt16LittleEndian(f), BinaryPrimitives.ReadUInt16LittleEndian(f[2..]), (int)BinaryPrimitives.ReadUInt32LittleEndian(f[4..]),
                    (int)BinaryPrimitives.ReadUInt32LittleEndian(f[8..]), BinaryPrimitives.ReadUInt16LittleEndian(f[14..]));
            }
            else if (id.SequenceEqual("data"u8))
            {
                // a data chunk that claims more than the file holds is cut at the file's end
                dataOffset = body;
                dataLength = (int)Math.Min(size, (uint)(wave.Length - body));
            }
            // chunks are padded to an even length
            var next = body + (((long)size + 1) & ~1L);
            if (next > wave.Length)
            {
                break;
            }
            at = (int)next;
        }
        return (format, dataOffset, dataLength);
    }

    /// <summary>The file's sound as signed 16-bit samples.</summary>
    /// <exception cref="ContentFormatException">Not a RIFF PCM wave file, or one of other than 8 or 16 bits a sample.</exception>
    public static WaveSound Read(ReadOnlySpan<byte> wave)
    {
        var (format, offset, length) = Header(wave);
        if (format.Tag != Pcm)
        {
            throw new ContentFormatException(format.Tag == 0 ? "wave file without a \"fmt \" chunk" : $"wave format {format.Tag} is not PCM");
        }
        var data = wave.Slice(offset, length);
        short[] samples;
        switch (format.BitsPerSample)
        {
            case 16:
                samples = new short[data.Length / 2];
                for (var i = 0; i < samples.Length; i++)
                {
                    samples[i] = BinaryPrimitives.ReadInt16LittleEndian(data[(2 * i)..]);
                }
                break;
            case 8:
                samples = new short[data.Length];
                for (var i = 0; i < samples.Length; i++)
                {
                    samples[i] = (short)((data[i] - 128) << 8);
                }
                break;
            default:
                throw new ContentFormatException($"wave files of {format.BitsPerSample} bits a sample are not read");
        }
        return new WaveSound(format, samples);
    }
}
