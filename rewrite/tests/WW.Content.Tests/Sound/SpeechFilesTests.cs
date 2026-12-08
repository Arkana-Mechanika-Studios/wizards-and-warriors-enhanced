using System.Buffers.Binary;
using System.Text;
using WW.Content.Sound;

namespace WW.Content.Tests.Sound;

/// <summary>The speech files' reader: a wave file's play time from its header, the speech folders from the paths file. Made-up files only.</summary>
public sealed class SpeechFilesTests
{
    /// <summary>22,050 Hz, 16-bit mono (44,100 bytes a second): 66,150 bytes of sound play for 1,500 ms; a chunk before "fmt " and an odd-sized one are stepped over.</summary>
    [Fact]
    public void PlayTimeIsTheDataOverTheBytesPerSecond()
    {
        var wave = Wave(44100, 66150, extra: true);
        Assert.Equal(1500, SpeechFiles.PlayMs(wave));
    }

    /// <summary>The time is rounded down.</summary>
    [Fact]
    public void PlayTimeIsRoundedDown() => Assert.Equal(999, SpeechFiles.PlayMs(Wave(1000, 999)));

    /// <summary>Another file is refused.</summary>
    [Fact]
    public void ANonWaveFileIsRefused() => Assert.Throws<ContentFormatException>(() => SpeechFiles.PlayMs("RIFX....WAVE"u8));

    /// <summary>The narrator's and the speech folders as the game's paths file has them, '\' as '/' and ending in '/'; a folder it does not name is "SPEECH/".</summary>
    [Fact]
    public void FoldersComeFromThePathsFile()
    {
        const string Paths = "INSTALL .\\\r\nNARRATOR .\\NARR\r\nSPEECH .\\SPEECH\\\r\n";
        var folders = SpeechFiles.Folders(Encoding.Latin1.GetBytes(Paths));
        Assert.Equal("./NARR/", folders.Narrator);
        Assert.Equal("./SPEECH/", folders.Speech);
        Assert.Equal("SPEECH/", SpeechFiles.Folders(Encoding.Latin1.GetBytes("NARRATOR .\\SPEECH\n")).Speech);
    }

    // a RIFF wave header with a "fmt " chunk of the given byte rate and a "data" chunk of the given size (its bytes zero)
    private static byte[] Wave(int bytesPerSecond, int dataSize, bool extra = false)
    {
        var chunks = new List<byte>();
        if (extra)
        {
            chunks.AddRange(Chunk("LIST", new byte[3]));
        }
        var fmt = new byte[16];
        BinaryPrimitives.WriteUInt16LittleEndian(fmt, 1);
        BinaryPrimitives.WriteUInt16LittleEndian(fmt.AsSpan(2), 1);
        BinaryPrimitives.WriteInt32LittleEndian(fmt.AsSpan(4), bytesPerSecond / 2);
        BinaryPrimitives.WriteInt32LittleEndian(fmt.AsSpan(8), bytesPerSecond);
        BinaryPrimitives.WriteUInt16LittleEndian(fmt.AsSpan(12), 2);
        BinaryPrimitives.WriteUInt16LittleEndian(fmt.AsSpan(14), 16);
        chunks.AddRange(Chunk("fmt ", fmt));
        chunks.AddRange(Chunk("data", new byte[dataSize]));
        var riff = new List<byte>("RIFF"u8.ToArray());
        riff.AddRange(BitConverter.GetBytes(4 + chunks.Count));
        riff.AddRange("WAVE"u8.ToArray());
        riff.AddRange(chunks);
        return [.. riff];
    }

    private static IEnumerable<byte> Chunk(string id, byte[] body)
    {
        var padded = body.Length % 2 == 0 ? body : [.. body, 0];
        return Encoding.ASCII.GetBytes(id).Concat(BitConverter.GetBytes(body.Length)).Concat(padded);
    }
}
