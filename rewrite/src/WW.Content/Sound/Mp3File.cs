namespace WW.Content.Sound;

/// <summary>
/// The play time of an MPEG audio file (the game's music: <c>MUSIC/*.mp3</c>, MPEG-1 layer III, 128 kbit/s, 44,100 Hz, joint stereo), from its frame headers alone:
/// an ID3v2 tag at the start is stepped over, then each frame's header gives its length and its samples; the frames' samples over the first frame's rate are the
/// time. Nothing is decoded (the host's decoder plays the file). A byte that starts no valid header is stepped over, as a decoder resynchronises.
/// </summary>
// new: the original hands the file to the Miles Sound System (AIL_open_stream_) and asks it whether the stream is done; the rule's clock needs the length
// orig: MP3Play_NewStream_ (MP3Play.c), MP3Play_Status_ (MP3Play.c); after ISO/IEC 11172-3's frame header
public static class Mp3File
{
    private const int HeaderSize = 4, Id3HeaderSize = 10, MsPerSecond = 1000;

    private const int BitrateRow = 15;

    // kbit/s by bitrate index, rows of 15: MPEG-1 layer I, II, III; MPEG-2 and 2.5 layer I, then II and III (index 0 "free" and 15 "bad" are not frames here)
    private static ReadOnlySpan<short> Bitrates =>
    [
        0, 32, 64, 96, 128, 160, 192, 224, 256, 288, 320, 352, 384, 416, 448,
        0, 32, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 384,
        0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320,
        0, 32, 48, 56, 64, 80, 96, 112, 128, 144, 160, 176, 192, 224, 256,
        0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160,
    ];

    private static ReadOnlySpan<int> Mpeg1Rates => [44100, 48000, 32000];

    /// <summary>The file's play time in milliseconds, rounded down; 0 for a file with no MPEG audio frame.</summary>
    public static int PlayMs(ReadOnlySpan<byte> file)
    {
        var at = Id3Length(file);
        long samples = 0;
        var rate = 0;
        while (at + HeaderSize <= file.Length)
        {
            if (Frame(file.Slice(at, HeaderSize)) is not { } frame || (rate != 0 && frame.Rate != rate))
            {
                at++;
                continue;
            }
            rate = frame.Rate;
            samples += frame.Samples;
            at += frame.Length;
        }
        return rate == 0 ? 0 : (int)(samples * MsPerSecond / rate);
    }

    // an ID3v2 tag's length (its header, its synchsafe size, a footer when flagged), 0 without one
    private static int Id3Length(ReadOnlySpan<byte> file)
    {
        if (file.Length < Id3HeaderSize || !file[..3].SequenceEqual("ID3"u8))
        {
            return 0;
        }
        var size = (file[6] << 21) | (file[7] << 14) | (file[8] << 7) | file[9];
        var footer = (file[5] & 0x10) != 0 ? Id3HeaderSize : 0;
        return Id3HeaderSize + size + footer;
    }

    // a frame header's length in bytes, its samples and its rate; null for no valid header
    private static (int Length, int Samples, int Rate)? Frame(ReadOnlySpan<byte> h)
    {
        if (h[0] != 0xFF || (h[1] & 0xE0) != 0xE0)
        {
            return null;
        }
        var version = (h[1] >> 3) & 3;                  // 0 MPEG-2.5, 1 reserved, 2 MPEG-2, 3 MPEG-1
        var layer = 4 - ((h[1] >> 1) & 3);              // 1, 2, 3 (4: reserved)
        var bitrateIndex = h[2] >> 4;
        var rateIndex = (h[2] >> 2) & 3;
        if (version == 1 || layer == 4 || bitrateIndex is 0 or 15 || rateIndex == 3)
        {
            return null;
        }
        var mpeg1 = version == 3;
        var rate = Mpeg1Rates[rateIndex] >> (mpeg1 ? 0 : version == 2 ? 1 : 2);
        var table = mpeg1 ? layer - 1 : layer == 1 ? 3 : 4;
        var bitrate = Bitrates[(table * BitrateRow) + bitrateIndex] * 1000;
        var padding = (h[2] >> 1) & 1;
        if (layer == 1)
        {
            return ((((12 * bitrate) / rate) + padding) * 4, 384, rate);
        }
        var samples = layer == 3 && !mpeg1 ? 576 : 1152;
        return (((samples / 8) * bitrate / rate) + padding, samples, rate);
    }
}
