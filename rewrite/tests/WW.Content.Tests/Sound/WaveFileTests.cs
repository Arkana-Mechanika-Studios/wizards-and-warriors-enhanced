using System.Buffers.Binary;
using System.Text;
using WW.Content.Sound;

namespace WW.Content.Tests.Sound;

/// <summary>The wave file reader: made-up files for the formats the game uses, and every wave file of the game's folder.</summary>
public sealed class WaveFileTests
{
    /// <summary>16-bit samples are read as they are; a chunk before "fmt " and one after "data" are stepped over.</summary>
    [Fact]
    public void SixteenBitSamplesAreReadAsTheyAre()
    {
        var data = new byte[8];
        short[] samples = [0, 1000, -1000, short.MinValue];
        for (var i = 0; i < samples.Length; i++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(2 * i), samples[i]);
        }
        var sound = WaveFile.Read(Wave(1, 11025, 16, data, before: "LIST", after: "smpl"));
        Assert.Equal(new WaveFormat(1, 1, 11025, 22050, 16), sound.Format);
        Assert.Equal(samples, sound.Samples);
        Assert.Equal(4, sound.FrameCount);
    }

    /// <summary>8-bit samples are unsigned: 128 is silence, widened to 16 bits by (b - 128) x 256.</summary>
    [Fact]
    public void EightBitSamplesAreWidened()
    {
        var sound = WaveFile.Read(Wave(1, 22050, 8, [128, 255, 0, 129, 7]));
        Assert.Equal(new short[] { 0, 32512, -32768, 256, -30976 }, sound.Samples);
        Assert.Equal(22050, sound.Format.SampleRate);
    }

    /// <summary>A file that is not PCM, has no "fmt " chunk, or 24-bit samples is refused; another kind of file too.</summary>
    [Fact]
    public void OtherFilesAreRefused()
    {
        Assert.Throws<ContentFormatException>(() => WaveFile.Read(Wave(1, 11025, 16, new byte[4], tag: 2)));
        Assert.Throws<ContentFormatException>(() => WaveFile.Read(Wave(1, 11025, 24, new byte[6])));
        Assert.Throws<ContentFormatException>(() => WaveFile.Read([.. "RIFF"u8, 4, 0, 0, 0, .. "WAVE"u8]));
        Assert.Throws<ContentFormatException>(() => WaveFile.Read("RIFX....WAVE"u8));
    }

    /// <summary>A data chunk that claims more than the file holds is cut at the file's end.</summary>
    [Fact]
    public void AShortDataChunkIsCut()
    {
        var file = Wave(1, 11025, 16, new byte[6]);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(file.Length - 6 - 4), 100);
        Assert.Equal(3, WaveFile.Read(file).Samples.Length);
    }

    /// <summary>
    /// Every wave file of the game reads: all PCM mono, 11,025 Hz 16-bit but for six 44,100 Hz 16-bit sounds and the 22,050 Hz 8-bit <c>button.wav</c>
    ///, each with at least one sample.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void EveryGameWaveFileReads()
    {
        var files = GameFiles.Find("*.wav", recursive: true);
        if (files.Count == 0)
        {
            return;
        }
        var formats = new Dictionary<(int Rate, int Bits), int>();
        foreach (var path in files)
        {
            var sound = WaveFile.Read(File.ReadAllBytes(path));
            Assert.Equal(1, sound.Format.Channels);
            Assert.True(sound.Samples.Length > 0, path);
            var key = (sound.Format.SampleRate, sound.Format.BitsPerSample);
            formats[key] = formats.GetValueOrDefault(key) + 1;
        }
        Assert.Equal(3, formats.Count);
        Assert.Equal(6, formats[(44100, 16)]);
        Assert.Equal(1, formats[(22050, 8)]);
        Assert.Equal(files.Count - 7, formats[(11025, 16)]);
    }

    // a RIFF wave file of one "fmt " chunk and one "data" chunk, optionally with other chunks before and after
    internal static byte[] Wave(int channels, int rate, int bits, byte[] data, int tag = 1, string? before = null, string? after = null)
    {
        var chunks = new List<byte>();
        if (before is not null)
        {
            chunks.AddRange(Chunk(before, new byte[3]));
        }
        var fmt = new byte[16];
        BinaryPrimitives.WriteUInt16LittleEndian(fmt, (ushort)tag);
        BinaryPrimitives.WriteUInt16LittleEndian(fmt.AsSpan(2), (ushort)channels);
        BinaryPrimitives.WriteInt32LittleEndian(fmt.AsSpan(4), rate);
        BinaryPrimitives.WriteInt32LittleEndian(fmt.AsSpan(8), rate * channels * bits / 8);
        BinaryPrimitives.WriteUInt16LittleEndian(fmt.AsSpan(12), (ushort)(channels * bits / 8));
        BinaryPrimitives.WriteUInt16LittleEndian(fmt.AsSpan(14), (ushort)bits);
        chunks.AddRange(Chunk("fmt ", fmt));
        chunks.AddRange(Chunk("data", data));
        if (after is not null)
        {
            chunks.AddRange(Chunk(after, new byte[5]));
        }
        return [.. "RIFF"u8, .. BitConverter.GetBytes(4 + chunks.Count), .. "WAVE"u8, .. chunks];
    }

    private static IEnumerable<byte> Chunk(string id, byte[] body)
    {
        var padded = body.Length % 2 == 0 ? body : [.. body, 0];
        return Encoding.ASCII.GetBytes(id).Concat(BitConverter.GetBytes(body.Length)).Concat(padded);
    }
}
