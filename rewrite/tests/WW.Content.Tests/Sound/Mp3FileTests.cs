using System.Text;
using WW.Content.Sound;

namespace WW.Content.Tests.Sound;

/// <summary>The music's play time from its MPEG frame headers (made-up frames), and the music folder of the paths file; the game's eight tracks when a game folder is set.</summary>
public sealed class Mp3FileTests
{
    // MPEG-1 layer III, 128 kbit/s, 44,100 Hz, joint stereo (the game's tracks' header): 417 bytes a frame without padding, 1,152 samples
    private static readonly byte[] Header = [0xFF, 0xFB, 0x90, 0x44];

    // frames of the header and a zero body; every third padded (one byte more)
    internal static byte[] Frames(int count)
    {
        var file = new List<byte>();
        for (var i = 0; i < count; i++)
        {
            var padded = i % 3 == 2;
            file.AddRange([Header[0], Header[1], (byte)(Header[2] | (padded ? 2 : 0)), Header[3]]);
            file.AddRange(new byte[417 - 4 + (padded ? 1 : 0)]);
        }
        return [.. file];
    }

    /// <summary>100 frames of 1,152 samples at 44,100 Hz play for 2,612 ms (rounded down); the padding byte is counted in the frame's length.</summary>
    [Fact]
    public void PlayTimeIsTheFramesSamplesOverTheRate() => Assert.Equal(115200 * 1000 / 44100, Mp3File.PlayMs(Frames(100)));

    /// <summary>An ID3v2 tag before the frames is stepped over, and so is a stray byte between two frames.</summary>
    [Fact]
    public void ATagAndAStrayByteAreSteppedOver()
    {
        byte[] tag = [.. "ID3"u8, 3, 0, 0, 0, 0, 0, 20, .. new byte[20]];
        var frames = Frames(10);
        byte[] file = [.. tag, .. frames[..417], 0x55, .. frames[417..]];
        Assert.Equal(11520 * 1000 / 44100, Mp3File.PlayMs(file));
    }

    /// <summary>Bytes with no frame play for 0 ms.</summary>
    [Fact]
    public void NoFrameIsNoTime() => Assert.Equal(0, Mp3File.PlayMs(Encoding.ASCII.GetBytes("no music here")));

    /// <summary>The music folder is the paths file's MUSIC, '\' as '/' and ending in '/'; "MUSIC/" without one.</summary>
    [Fact]
    public void TheMusicFolderComesFromThePathsFile()
    {
        Assert.Equal("./TUNES/", SpeechFiles.MusicFolder(Encoding.ASCII.GetBytes("SPEECH .\\SPEECH\r\nMUSIC .\\TUNES\r\n")));
        Assert.Equal("MUSIC/", SpeechFiles.MusicFolder(Encoding.ASCII.GetBytes("SPEECH .\\SPEECH\r\n")));
    }

    /// <summary>Each of the game's tracks plays for its frames' time: their frames are 417 bytes, none padded, 1,152 samples at 44,100 Hz each.</summary>
    [Fact]
    public void TheGamesTracksPlayForTheirLength()
    {
        foreach (var path in GameFiles.Find("*.mp3", recursive: true))
        {
            var bytes = File.ReadAllBytes(path);
            Assert.Equal(bytes.Length / 417 * 1152 * 1000L / 44100, Mp3File.PlayMs(bytes));
        }
    }
}
