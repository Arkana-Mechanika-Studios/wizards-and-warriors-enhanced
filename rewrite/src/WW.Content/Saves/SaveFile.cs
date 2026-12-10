using System.Buffers.Binary;

namespace WW.Content.Saves;

/// <summary>
/// A saved game (<c>save/gameNN.sav</c>, format 320) as the blocks <c>SaveCurrentGame_</c> writes, in its order: the header of 21 words, the
/// summary (the description, the date, the party's names and states, the picture of the view), the archive of the adventure's start (<c>D6ARCHIV.DAT</c>),
/// the game's archive (<c>SaveArchive_</c> of the working files), the state block (the party's globals, the clock, the world data, the fountains) and each
/// present member's block. Each block is kept whole as bytes, so a file parsed and written again is the same file; <see cref="SaveGameWriter"/> lays the
/// game's fields over the blocks.
/// </summary>
// orig: SaveCurrentGame_ (segwrite.c)
// its fwrite order as the original behaves: SavegameHeader (84 bytes, written again at the end), the description (0x50) and
// date (0x40) at word 3, gPartyN and 16 + 16 bytes of name and state for each member, SegWrite_WriteWorldViewPicture_'s 136 x 111 pixels of two bytes; at
// word 5 (length word 6) the copy of D6ARCHIV.DAT; at word 7 (length 8) the copy of SaveArchive_'s SAVEARCH.$$$; at word 4 the state block; at words 15..20
// the members present (words 9..14)
// orig: RestoreCurrentGame_, SegWrite_ReadSaveGameIHDI_ (segwrite.c): the same layout read back
// tests: SaveFileTests
public sealed class SaveFile
{
    /// <summary>The format's first word, the header's words and the member slots.</summary>
    public const int Format = 320, HeaderWords = 21, Members = 6;

    /// <summary>The fixed fields of the summary, and the picture's bytes (136 x 111 pixels of two bytes).</summary>
    public const int DescriptionBytes = 0x50, DateBytes = 0x40, MemberTextBytes = 16, PictureBytes = 136 * 111 * 2;

    private const int SummaryWord = 3, StateWord = 4, AdventureWord = 5, AdventureLengthWord = 6, ArchiveWord = 7, ArchiveLengthWord = 8;
    private const int PresentWord = 9, OffsetWord = 15;

    /// <summary>The party owns the warship (<c>gPartyWarshipFlag</c>, header word 1).</summary>
    public int Warship { get; set; }

    /// <summary>The guildmasters' unique bits (<c>gGMUniqueBits</c>, header word 2).</summary>
    public int UniqueBits { get; set; }

    /// <summary>The description's field as written (0x50 bytes: the text, its zero, then what the buffer held).</summary>
    public byte[] Description { get; set; } = new byte[DescriptionBytes];

    /// <summary>The date's field as written (0x40 bytes).</summary>
    public byte[] Date { get; set; } = new byte[DateBytes];

    /// <summary>Each member's name and state texts in the party's order, 16 bytes each (copied out of <c>zStr</c>: the bytes after the text are the buffer's).</summary>
    public List<(byte[] Name, byte[] State)> MemberTexts { get; set; } = [];

    /// <summary>The picture of the view (136 x 111 pixels, 16-bit).</summary>
    public byte[] Picture { get; set; } = new byte[PictureBytes];

    /// <summary>
    /// The bytes between the picture and the archive of the adventure's start, which neither of the original's readers reads (they seek to each block by the
    /// header's offsets, and the slot list reads exactly the picture's bytes): the program's rules record (<see cref="RulesRecord"/>), empty in the original's
    /// saves and in a Classic game's.
    /// </summary>
    // new: not in the original, whose writer puts the adventure's copy right after the picture
    public byte[] Gap { get; set; } = [];

    /// <summary>The picture's size in pixels.</summary>
    public const int PictureWidth = 136, PictureHeight = 111;

    /// <summary>
    /// The picture field of a 136 x 111 picture given as RGBA rows, top row first: 111 rows of 136 pixels, each a little-endian 5-6-5 word, as the
    /// original copies its 16-bit canvas's rectangle (the display's format: 5-6-5, the one <c>SR_Draw_GameBigPic_</c> and the product's slot reader show).
    /// </summary>
    /// <exception cref="ArgumentException">The picture is not 136 x 111 RGBA.</exception>
    // orig: SegWrite_WriteWorldViewPicture_ (segwrite.c)
    // the canvas's rectangle (392, 8) 136 x 111 written row by row from the top, 272 bytes a row, unconverted
    public static byte[] PictureOf(ReadOnlySpan<byte> rgba)
    {
        if (rgba.Length != PictureWidth * PictureHeight * 4)
        {
            throw new ArgumentException($"a save's picture is {PictureWidth} x {PictureHeight} RGBA, not {rgba.Length} bytes", nameof(rgba));
        }
        var picture = new byte[PictureBytes];
        for (var i = 0; i < PictureWidth * PictureHeight; i++)
        {
            var (r, g, b) = (rgba[4 * i], rgba[(4 * i) + 1], rgba[(4 * i) + 2]);
            var word = (ushort)(((r >> 3) << 11) | ((g >> 2) << 5) | (b >> 3));
            (picture[2 * i], picture[(2 * i) + 1]) = ((byte)word, (byte)(word >> 8));
        }
        return picture;
    }

    /// <summary>The archive of the adventure's start (<c>D6ARCHIV.DAT</c>), or null where the folder had none (its length word 0).</summary>
    public byte[]? AdventureArchive { get; set; }

    /// <summary>The game's archive (<c>SaveArchive_</c>'s file, <see cref="GameArchive"/>), or null where it could not be made.</summary>
    public byte[]? Archive { get; set; }

    /// <summary>The state block: the spoke, the party's arrays, the camera, the lights, the clock, the world data, the fountains' timers.</summary>
    public byte[] State { get; set; } = [];

    /// <summary>Each creature slot's member block (its record, attachments and creature fields), null where the slot has no member.</summary>
    public byte[]?[] MemberBlocks { get; } = new byte[]?[Members];

    /// <summary>A save file's blocks.</summary>
    /// <exception cref="ContentFormatException">Not of format 320, or a block outside the file.</exception>
    public static SaveFile Parse(ReadOnlySpan<byte> file)
    {
        if (file.Length < HeaderWords * sizeof(int) || Int(file, 0) != Format)
        {
            throw new ContentFormatException($"a save of format {Format} starts with a header of {HeaderWords} words whose first is {Format}");
        }
        var h = new int[HeaderWords];
        for (var i = 0; i < HeaderWords; i++)
        {
            h[i] = Int(file, i * sizeof(int));
        }
        var save = new SaveFile { Warship = h[1], UniqueBits = h[2] };
        var p = h[SummaryWord];
        save.Description = Slice(file, p, DescriptionBytes);
        save.Date = Slice(file, p + DescriptionBytes, DateBytes);
        p += DescriptionBytes + DateBytes;
        var count = Int(file, p);
        p += sizeof(int);
        for (var m = 0; m < count; m++, p += 2 * MemberTextBytes)
        {
            save.MemberTexts.Add((Slice(file, p, MemberTextBytes), Slice(file, p + MemberTextBytes, MemberTextBytes)));
        }
        // a picture shorter than the original's (none was seen) is taken whole, with no gap after it
        var picture = Math.Min(PictureBytes, h[AdventureWord] - p);
        save.Picture = Slice(file, p, picture);
        save.Gap = Slice(file, p + picture, h[AdventureWord] - p - picture);
        save.AdventureArchive = h[AdventureLengthWord] > 0 ? Slice(file, h[AdventureWord], h[AdventureLengthWord]) : null;
        save.Archive = h[ArchiveLengthWord] > 0 ? Slice(file, h[ArchiveWord], h[ArchiveLengthWord]) : null;
        // the blocks after the state block follow one another in slot order; each ends where the next begins
        var starts = Enumerable.Range(0, Members).Where(m => h[PresentWord + m] != 0).Select(m => (Slot: m, At: h[OffsetWord + m])).ToList();
        save.State = Slice(file, h[StateWord], (starts.Count > 0 ? starts[0].At : file.Length) - h[StateWord]);
        for (var i = 0; i < starts.Count; i++)
        {
            var end = i + 1 < starts.Count ? starts[i + 1].At : file.Length;
            save.MemberBlocks[starts[i].Slot] = Slice(file, starts[i].At, end - starts[i].At);
        }
        return save;
    }

    /// <summary>The file, its blocks in <c>SaveCurrentGame_</c>'s order with the header's offsets and lengths.</summary>
    // orig: SaveCurrentGame_ (segwrite.c); ftell before each block into SavegameHeader, the header written again at the end
    public byte[] Bytes()
    {
        var h = new int[HeaderWords];
        h[0] = Format;
        h[1] = Warship;
        h[2] = UniqueBits;
        using var stream = new MemoryStream();
        stream.Write(new byte[HeaderWords * sizeof(int)]);
        h[SummaryWord] = (int)stream.Position;
        stream.Write(Description);
        stream.Write(Date);
        stream.Write(BitConverter.GetBytes(MemberTexts.Count));
        foreach (var (name, state) in MemberTexts)
        {
            stream.Write(name);
            stream.Write(state);
        }
        stream.Write(Picture);
        stream.Write(Gap);
        // the copy of D6ARCHIV.DAT: its offset even where the folder has none (length 0)
        h[AdventureWord] = (int)stream.Position;
        h[AdventureLengthWord] = AdventureArchive?.Length ?? 0;
        stream.Write(AdventureArchive ?? []);
        h[ArchiveWord] = (int)stream.Position;
        h[ArchiveLengthWord] = Archive?.Length ?? 0;
        stream.Write(Archive ?? []);
        h[StateWord] = (int)stream.Position;
        stream.Write(State);
        for (var m = 0; m < Members; m++)
        {
            if (MemberBlocks[m] is { } block)
            {
                h[PresentWord + m] = 1;
                h[OffsetWord + m] = (int)stream.Position;
                stream.Write(block);
            }
        }
        var bytes = stream.ToArray();
        for (var i = 0; i < HeaderWords; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(i * sizeof(int)), h[i]);
        }
        return bytes;
    }

    /// <summary>
    /// Where a save file's <see cref="Gap"/> is (its offset and length), found as <see cref="Parse"/> finds it without copying the blocks; (0, 0) where the file
    /// is too short to say.
    /// </summary>
    public static (int At, int Length) GapOf(ReadOnlySpan<byte> file)
    {
        if (file.Length < HeaderWords * sizeof(int) || Int(file, 0) != Format)
        {
            return (0, 0);
        }
        var summary = Int(file, SummaryWord * sizeof(int));
        var countAt = summary + DescriptionBytes + DateBytes;
        if (countAt < 0 || countAt + sizeof(int) > file.Length)
        {
            return (0, 0);
        }
        var at = countAt + sizeof(int) + (Int(file, countAt) * 2 * MemberTextBytes) + PictureBytes;
        var end = Int(file, AdventureWord * sizeof(int));
        return at >= 0 && end > at && end <= file.Length ? (at, end - at) : (0, 0);
    }

    private static int Int(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b[at..]);

    private static byte[] Slice(ReadOnlySpan<byte> file, int at, int length)
    {
        if (at < 0 || length < 0 || at + length > file.Length)
        {
            throw new ContentFormatException($"a save's block at {at} of {length} bytes lies outside the file of {file.Length}");
        }
        return file.Slice(at, length).ToArray();
    }
}
