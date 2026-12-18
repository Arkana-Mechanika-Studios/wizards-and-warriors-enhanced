using System.Buffers.Binary;

namespace WW.Content.Movies;

/// <summary>One sound track of a Bink movie, as the file's head describes it.</summary>
/// <param name="SampleRate">Samples a second, per channel.</param>
/// <param name="Stereo">Two channels (their samples in turn) rather than one.</param>
/// <param name="SixteenBit">The player gives the track's samples at 16 bits; otherwise cut to 8.</param>
/// <param name="Id">The track's number as the player selects it.</param>
/// <param name="LargestPacketBytes">The most decoded bytes one frame's packet gives.</param>
// new: the format's track tables (the public Bink container description); the game's player reads them inside BinkOpen
public readonly record struct BinkTrack(int SampleRate, bool Stereo, bool SixteenBit, uint Id, int LargestPacketBytes)
{
    /// <summary>How many channels.</summary>
    public int Channels => Stereo ? 2 : 1;
}

/// <summary>
/// A Bink 1 movie file (<c>movie/intro.bik</c>, <c>movie/book.bik</c>): the head, the sound tracks and the frame index, read at once; a frame's bytes are
/// read from the stream when asked for, so a movie is never held whole. Revision <c>i</c> without an alpha plane, the sound in the RDFT variant: what
/// the game's two movies are.
/// </summary>
// orig: BinkVid_Play_ (BinkVid.c); the C: opens the movie through RAD's player (BinkOpen), which reads this head; the layout is the public
// C: Bink container description's: a 44-byte head, three tables of one entry per sound track, frames + 1 offsets (bit 0: a key frame)
public sealed class BinkFile : IDisposable
{
    private const int HeadBytes = 44;
    private const uint Signature = 0x694B4942;      // "BIKi"
    private const int MaxTracks = 256;
    private const int MostFrames = 1 << 22;          // the most frames a head may give (a day and a half at 30 a second)
    private const int MostSide = 4096;               // the widest or highest picture a head may give (the game's are 320 x 240)
    private const ushort DctSound = 0x1000;
    private const ushort StereoSound = 0x2000;
    private const ushort SixteenBitSound = 0x4000;
    private readonly Stream _stream;
    private readonly uint[] _offsets;
    private readonly byte[] _frame;

    private BinkFile(Stream stream, string what, ReadOnlySpan<byte> head, BinkTrack[] tracks, uint[] offsets)
    {
        _stream = stream;
        What = what;
        FrameCount = BinaryPrimitives.ReadInt32LittleEndian(head[8..]);
        Width = BinaryPrimitives.ReadInt32LittleEndian(head[20..]);
        Height = BinaryPrimitives.ReadInt32LittleEndian(head[24..]);
        RateDividend = BinaryPrimitives.ReadInt32LittleEndian(head[28..]);
        RateDivider = BinaryPrimitives.ReadInt32LittleEndian(head[32..]);
        Tracks = tracks;
        _offsets = offsets;
        var largest = 0u;
        for (var i = 0; i < FrameCount; i++)
        {
            largest = Math.Max(largest, Start(i + 1) - Start(i));
        }
        _frame = new byte[largest];
    }

    /// <summary>The file's name, for messages.</summary>
    public string What { get; }

    /// <summary>The picture's width in pixels.</summary>
    public int Width { get; }

    /// <summary>The picture's height in pixels.</summary>
    public int Height { get; }

    /// <summary>How many frames.</summary>
    public int FrameCount { get; }

    /// <summary>The frame rate is this over <see cref="RateDivider"/> frames a second.</summary>
    public int RateDividend { get; }

    /// <summary>The frame rate's divider.</summary>
    public int RateDivider { get; }

    /// <summary>The sound tracks.</summary>
    public IReadOnlyList<BinkTrack> Tracks { get; }

    /// <summary>
    /// Reads the head, the tracks and the frame index. The stream must seek; the file owns it from here (a stream that is no such movie is closed).
    /// </summary>
    /// <exception cref="ContentFormatException">Not a Bink 1 revision i movie of the kind the game has, or cut short.</exception>
    public static BinkFile Open(Stream stream, string what)
    {
        try
        {
            return ReadHead(stream, what);
        }
        catch (ContentFormatException)
        {
            stream.Dispose();
            throw;
        }
    }

    private static BinkFile ReadHead(Stream stream, string what)
    {
        Span<byte> head = stackalloc byte[HeadBytes];
        // the signature first: a file of another kind is named as such, however short it is
        Fill(stream, head[..4], what);
        if (Refusal(head) is { } why)
        {
            throw new ContentFormatException($"{what}: {why}");
        }
        Fill(stream, head[4..], what);
        var (frames, flags, trackCount) = (BinaryPrimitives.ReadInt32LittleEndian(head[8..]), BinaryPrimitives.ReadUInt32LittleEndian(head[36..]),
            BinaryPrimitives.ReadInt32LittleEndian(head[40..]));
        if (flags != 0 || frames is <= 0 or > MostFrames || trackCount is < 0 or > MaxTracks || Bad(head[20..], MostSide) || Bad(head[24..], MostSide)
            || Bad(head[28..], int.MaxValue) || Bad(head[32..], int.MaxValue))
        {
            throw new ContentFormatException($"{what}: not a Bink 1 revision i movie without alpha or scaling (flags {flags:X}, {frames} frames)");
        }
        var tables = new byte[(trackCount * 12) + ((frames + 1) * 4)];
        Fill(stream, tables, what);
        var tracks = new BinkTrack[trackCount];
        for (var t = 0; t < trackCount; t++)
        {
            var kind = BinaryPrimitives.ReadUInt16LittleEndian(tables.AsSpan((trackCount * 4) + (t * 4) + 2));
            if ((kind & DctSound) != 0)
            {
                throw new ContentFormatException($"{what}: sound track {t} is of the DCT kind, which the game's movies do not use");
            }
            var rate = BinaryPrimitives.ReadUInt16LittleEndian(tables.AsSpan((trackCount * 4) + (t * 4)));
            tracks[t] = new BinkTrack(rate, (kind & StereoSound) != 0, (kind & SixteenBitSound) != 0,
                BinaryPrimitives.ReadUInt32LittleEndian(tables.AsSpan((trackCount * 8) + (t * 4))), BinaryPrimitives.ReadUInt16LittleEndian(tables.AsSpan(t * 4)));
        }
        var offsets = new uint[frames + 1];
        for (var i = 0; i <= frames; i++)
        {
            offsets[i] = BinaryPrimitives.ReadUInt32LittleEndian(tables.AsSpan((trackCount * 12) + (i * 4)));
            if (i > 0 && (offsets[i] & ~1u) < (offsets[i - 1] & ~1u))
            {
                throw new ContentFormatException($"{what}: frame {i} starts before frame {i - 1}");
            }
        }
        // a file cut short (a copy that stopped): refused at once, so a run plays another movie rather than one that breaks off
        if (stream.CanSeek && stream.Length < (offsets[frames] & ~1u))
        {
            throw new ContentFormatException($"{what}: the file is cut short ({stream.Length} of its {offsets[frames] & ~1u} bytes)");
        }
        return new BinkFile(stream, what, head, tracks, offsets);
    }

    /// <summary>
    /// Why the head <paramref name="head"/> (the file's first bytes) is no movie this reader plays, or null: Bink 2, another revision of Bink 1 (b to h, k:
    /// codings the game's player and this reader do not decode), or no Bink file at all.
    /// </summary>
    // new: the public Bink container description's signatures ("BIK" and a revision letter; "KB2" and one for Bink 2)
    public static string? Refusal(ReadOnlySpan<byte> head)
    {
        if (head.Length < 4)
        {
            return "the file is too short for a Bink movie's head";
        }
        if (BinaryPrimitives.ReadUInt32LittleEndian(head) == Signature)
        {
            return null;
        }
        var revision = char.IsAsciiLetterOrDigit((char)head[3]) ? ((char)head[3]).ToString() : "?";
        return head[0] == 'B' && head[1] == 'I' && head[2] == 'K'
            ? $"a Bink 1 movie of revision {revision}: only revision i (the kind of the game's own movies) is read; save it again as revision i"
            : head[0] == 'K' && head[1] == 'B' && head[2] == '2'
            ? "a Bink 2 movie: only Bink 1 revision i (the kind of the game's own movies) is read"
            : "not a Bink movie (it does not start with BIK)";
    }

    // a size or a rate of the head that cannot be: zero, negative, or past the most
    private static bool Bad(ReadOnlySpan<byte> value, int most) => BinaryPrimitives.ReadInt32LittleEndian(value) is var n && (n <= 0 || n > most);

    /// <summary>True if the frame needs no earlier frame's picture.</summary>
    public bool IsKeyFrame(int frame) => (_offsets[frame] & 1) != 0;

    /// <summary>
    /// Reads frame <paramref name="frame"/> (from 0) from the stream: each track's sound packet (empty when the frame has none for it) and the picture's
    /// packet. The frame's memory is the file's own and holds until the next call.
    /// </summary>
    /// <exception cref="ContentFormatException">The frame's data runs short.</exception>
    public BinkFrame ReadFrame(int frame)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frame);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(frame, FrameCount);
        var length = (int)(Start(frame + 1) - Start(frame));
        _stream.Seek(Start(frame), SeekOrigin.Begin);
        Fill(_stream, _frame.AsSpan(0, length), What);
        var sound = new ReadOnlyMemory<byte>[Tracks.Count];
        var at = 0;
        for (var t = 0; t < sound.Length; t++)
        {
            var packet = at + 4 <= length ? BinaryPrimitives.ReadInt32LittleEndian(_frame.AsSpan(at)) : -1;
            if (packet < 0 || at + 4 + packet > length)
            {
                throw new ContentFormatException($"{What}: frame {frame}'s sound packet {t} runs past the frame");
            }
            sound[t] = _frame.AsMemory(at + 4, packet);
            at += 4 + packet;
        }
        return new BinkFrame(sound, _frame.AsMemory(at, length - at));
    }

    /// <inheritdoc />
    public void Dispose() => _stream.Dispose();

    private uint Start(int frame) => _offsets[frame] & ~1u;

    private static void Fill(Stream stream, Span<byte> into, string what)
    {
        try
        {
            stream.ReadExactly(into);
        }
        catch (EndOfStreamException)
        {
            throw new ContentFormatException($"{what}: the file ends inside its head or a frame");
        }
    }
}

/// <summary>One frame's packets, as <see cref="BinkFile.ReadFrame"/> hands them out.</summary>
/// <param name="Sound">Per track the sound packet: four bytes of the decoded sound's size, then the bits; empty when the frame carries none.</param>
/// <param name="Picture">The picture's packet.</param>
// new: the format's frame layout (the public Bink container description): per track a length and a packet, then the picture
public readonly record struct BinkFrame(IReadOnlyList<ReadOnlyMemory<byte>> Sound, ReadOnlyMemory<byte> Picture);
