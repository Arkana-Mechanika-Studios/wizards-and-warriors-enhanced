using System.Buffers.Binary;

namespace WW.Content.Saves;

/// <summary>
/// The game's working files packed into one, as <c>SaveArchive_</c> writes them into a saved game and into <c>D6ARCHIV.DAT</c> (the start of the last
/// adventure, which the inn's revert restores), and as <c>RestoreArchive_</c> unpacks them: a header of 692 bytes, then the world
/// data (<c>D6WORLD.DAT</c>), the levels' segments (<c>D6SEG00.GAM</c> .. <c>D6SEG15.GAM</c>), the journals (<c>JOURNAL.000</c> .. <c>.014</c>), the
/// automap's fog masks and markers, the roster (<c>ROSTER.DAT</c>) and the 24 shops' files. The product holds the original's folder of working files as one
/// of these: a file by name, null where the folder has none; packed again it gives the same bytes.
/// </summary>
// orig: SaveArchive_, RestoreArchive_ (segwrite.c); the header as the original's ARCHIVEHEADER
// tests: GameArchiveTests, TownReturnTests (the session's save's roster)
public sealed class GameArchive
{
    /// <summary>The header's size and its first word.</summary>
    public const int HeaderBytes = 692, Magic = 320;

    /// <summary>The roster's file name, the world data's.</summary>
    public const string RosterFile = "ROSTER.DAT", WorldFile = "D6WORLD.DAT";

    /// <summary>The levels' segments, the journals and the shops' files an archive has room for.</summary>
    public const int Segments = 16, Journals = 15, Shops = 24;

    private const int MagicAt = 0, WarshipAt = 4, UniqueBitsAt = 8, AutomapAt = 0x0C, RosterOffsetAt = 0x10, RosterLengthAt = 0x14, WorldOffsetAt = 0x18,
        WorldLengthAt = 0x1C, SegmentPresentAt = 0x20, SegmentOffsetAt = 0x60, SegmentLengthAt = 0xA0, JournalPresentAt = 0xE0, JournalOffsetAt = 0x11C,
        JournalLengthAt = 0x158, ShopPresentAt = 0x194, ShopOffsetAt = 0x1F4, ShopLengthAt = 0x254;

    /// <summary>The shops' file names in the archive's order (<c>townshopDataFileName</c>).</summary>
    // orig: _townshopDataFileName (segwrite.c); the 24 names it points to
    public static readonly IReadOnlyList<string> ShopFiles =
    [
        "D6SMIT00.DAT", "D6SMIT01.DAT", "D6SMIT02.DAT", "D6MAGE00.DAT", "D6MAGE01.DAT", "D6MAGE02.DAT", "D6PAWN00.DAT", "D6PAWN01.DAT", "D6PAWN02.DAT",
        "D6DOJO00.DAT", "D6DOJO01.DAT", "D6DOJO02.DAT", "D6YARD00.DAT", "D6YARD01.DAT", "D6YARD02.DAT", "D6TMPL00.DAT", "D6TMPL01.DAT", "D6TMPL02.DAT",
        "D6HALL00.DAT", "D6HALL01.DAT", "D6HALL02.DAT", "D6TVRN00.DAT", "D6TVRN01.DAT", "D6TVRN02.DAT",
    ];

    /// <summary>The automap's part of an archive with no fog masks and no markers: two counts of 0 (<c>jhpMap_WriteAllFogMasks_</c>, <c>jhpMap_WriteAllMarkers_</c>).</summary>
    public static byte[] NoAutomap => new byte[2 * sizeof(int)];

    private const int AutomapNameBytes = 32;

    /// <summary>
    /// The automap's part of an archive from its files: for the fog masks, then the markers, the count, each file's size, then each file's
    /// 32-byte name and its bytes.
    /// </summary>
    // orig: jhpMap_WriteAllFogMasks_, jhpMap_WriteAllMarkers_ (jhpmap.c); the name field is the 32 bytes of its iNames_jhpmap entry
    // (a file read from an archive keeps its field; a new one's bytes past the name are 0: UNCERTAIN, the original's are what the entry held before)
    public static byte[] AutomapOf(IReadOnlyList<AutomapFile> fogMasks, IReadOnlyList<AutomapFile> markers)
    {
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        foreach (var files in new[] { fogMasks, markers })
        {
            w.Write(files.Count);
            foreach (var file in files)
            {
                w.Write(file.Bytes.Length);
            }
            foreach (var file in files)
            {
                w.Write(file.NameField);
                w.Write(file.Bytes);
            }
        }
        w.Flush();
        return stream.ToArray();
    }

    /// <summary>The automap's files of an archive's part (<see cref="Automap"/>): the fog masks and the markers, in the archive's order.</summary>
    /// <exception cref="ContentFormatException">The part is shorter than its counts and sizes say.</exception>
    // orig: jhpMap_ReadAllFogMasks_, jhpMap_ReadAllMarkers_ (jhpmap.c)
    public static (List<AutomapFile> FogMasks, List<AutomapFile> Markers) AutomapFiles(byte[] automap)
    {
        var r = new ByteReader(automap, "automap");
        return (Kind(r), Kind(r));

        static List<AutomapFile> Kind(ByteReader r)
        {
            var sizes = Enumerable.Range(0, r.ReadInt32()).Select(_ => r.ReadInt32()).ToArray();
            return [.. sizes.Select(size =>
            {
                var field = r.ReadBytes(AutomapNameBytes);
                var length = Array.IndexOf(field, (byte)0);
                return new AutomapFile(System.Text.Encoding.ASCII.GetString(field, 0, length < 0 ? field.Length : length), r.ReadBytes(size)) { NameField = field };
            })];
        }
    }

    /// <summary>One file of the automap's part of an archive (a level's fog masks <c>lm0b&lt;level&gt;.fog</c> or markers <c>.mrk</c>).</summary>
    /// <param name="Name">The file's name in the maps folder.</param>
    /// <param name="Bytes">Its bytes.</param>
    // orig: jhpMap_WriteAllFogMasks_ (jhpmap.c); a file's entry
    public sealed record AutomapFile(string Name, byte[] Bytes)
    {
        /// <summary>The 32-byte name field the archive writes: the name, then 0s, or the field as an archive read held it.</summary>
        public byte[] NameField { get; init; } = Field(Name);

        private static byte[] Field(string name)
        {
            var field = new byte[AutomapNameBytes];
            System.Text.Encoding.ASCII.GetBytes(name).AsSpan(0, Math.Min(name.Length, AutomapNameBytes - 1)).CopyTo(field);
            return field;
        }
    }

    /// <summary>The bytes are an archive: long enough for the header, which starts with the magic (<c>RestoreArchive_</c>'s test).</summary>
    public static bool IsArchive(ReadOnlySpan<byte> bytes) => bytes.Length >= HeaderBytes && Int(bytes, MagicAt) == Magic;

    private readonly Dictionary<string, byte[]> _files = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The party owns the warship (<c>gPartyWarshipFlag</c>).</summary>
    public int Warship { get; set; }

    /// <summary>The guildmasters' unique bits (<c>gGMUniqueBits</c>).</summary>
    public int UniqueBits { get; set; }

    /// <summary>
    /// The automap's fog masks and markers as the archive holds them (each: a count, the files' sizes, then each file's 32-byte name and its bytes); a new
    /// game's has none.
    /// </summary>
    public byte[] Automap { get; set; } = NoAutomap;

    /// <summary>A file of the archive by name, or null.</summary>
    public byte[]? File(string name) => _files.GetValueOrDefault(name);

    /// <summary>A file written into the folder (the original's <c>fwrite</c> of a working file); null removes it.</summary>
    public void Set(string name, byte[]? bytes)
    {
        if (bytes is null)
        {
            _files.Remove(name);
        }
        else
        {
            _files[name] = bytes;
        }
    }

    /// <summary>The roster's file, or null.</summary>
    public byte[]? Roster => File(RosterFile);

    /// <summary>A level's segment file's name (<c>D6SEGnn.GAM</c>).</summary>
    // orig: SpokeFile_ (d6spoke.c); our loader's own numbered segment filenames
    public static string SegmentFile(int spoke) => $"D6SEG{spoke:00}.GAM";

    /// <summary>A member's journal's name (<c>JOURNAL.nnn</c>).</summary>
    public static string JournalFile(int n) => $"JOURNAL.{n:000}";

    /// <summary>A copy of the files (the folder at one moment).</summary>
    public GameArchive Copy()
    {
        var copy = new GameArchive { Warship = Warship, UniqueBits = UniqueBits, Automap = Automap };
        foreach (var (name, bytes) in _files)
        {
            copy._files[name] = bytes;
        }
        return copy;
    }

    /// <summary>The archive's bytes: the header, then each file the folder has in <c>SaveArchive_</c>'s order, the header's offsets and lengths filled.</summary>
    // orig: SaveArchive_ (segwrite.c); memset of ArchiveHeader, magic 320, the two globals, each block's ftell and length, the header written again
    public byte[] Bytes()
    {
        var header = new byte[HeaderBytes];
        using var stream = new MemoryStream();
        stream.Write(header);
        Put(header, MagicAt, Magic);
        Put(header, WarshipAt, Warship);
        Put(header, UniqueBitsAt, UniqueBits);
        // the world data: its offset even where it is missing (length 0)
        Put(header, WorldOffsetAt, (int)stream.Position);
        Put(header, WorldLengthAt, Pack(stream, File(WorldFile)));
        for (var s = 0; s < Segments; s++)
        {
            Present(stream, header, SegmentFile(s), SegmentPresentAt, SegmentOffsetAt, SegmentLengthAt, s);
        }
        for (var j = 0; j < Journals; j++)
        {
            Present(stream, header, JournalFile(j), JournalPresentAt, JournalOffsetAt, JournalLengthAt, j);
        }
        Put(header, AutomapAt, (int)stream.Position);
        stream.Write(Automap);
        Put(header, RosterOffsetAt, (int)stream.Position);
        Put(header, RosterLengthAt, Pack(stream, File(RosterFile)));
        for (var s = 0; s < Shops; s++)
        {
            Present(stream, header, ShopFiles[s], ShopPresentAt, ShopOffsetAt, ShopLengthAt, s);
        }
        var bytes = stream.ToArray();
        header.CopyTo(bytes, 0);
        return bytes;
    }

    // a file of a numbered list: its present flag, offset and length where the folder has it (a missing one leaves the three 0)
    private void Present(MemoryStream stream, byte[] header, string name, int presentAt, int offsetAt, int lengthAt, int n)
    {
        if (File(name) is { } bytes)
        {
            Put(header, presentAt + n * sizeof(int), 1);
            Put(header, offsetAt + n * sizeof(int), (int)stream.Position);
            Put(header, lengthAt + n * sizeof(int), Pack(stream, bytes));
        }
    }

    private static int Pack(MemoryStream stream, byte[]? bytes)
    {
        stream.Write(bytes ?? []);
        return bytes?.Length ?? 0;
    }

    /// <summary>An archive from its bytes.</summary>
    /// <exception cref="ContentFormatException">The header is short or not the archive's.</exception>
    // orig: RestoreArchive_ (segwrite.c); its reads by the header's offsets and lengths (the roster's and the world's lengths given, a numbered file's
    // present flag before its offset), the automap's block from its offset (jhpMap_ReadAllFogMasks_, jhpMap_ReadAllMarkers_) to the roster's
    public static GameArchive Parse(ReadOnlySpan<byte> bytes)
    {
        if (!IsArchive(bytes))
        {
            throw new ContentFormatException($"a game archive starts with a {HeaderBytes}-byte header whose first word is {Magic}");
        }
        var archive = new GameArchive { Warship = Int(bytes, WarshipAt), UniqueBits = Int(bytes, UniqueBitsAt) };
        archive.Take(bytes, WorldFile, Int(bytes, WorldOffsetAt), Int(bytes, WorldLengthAt), present: Int(bytes, WorldLengthAt) > 0);
        archive.Take(bytes, RosterFile, Int(bytes, RosterOffsetAt), Int(bytes, RosterLengthAt), present: Int(bytes, RosterLengthAt) > 0);
        for (var s = 0; s < Segments; s++)
        {
            archive.Numbered(bytes, SegmentFile(s), SegmentPresentAt, SegmentOffsetAt, SegmentLengthAt, s);
        }
        for (var j = 0; j < Journals; j++)
        {
            archive.Numbered(bytes, JournalFile(j), JournalPresentAt, JournalOffsetAt, JournalLengthAt, j);
        }
        for (var s = 0; s < Shops; s++)
        {
            archive.Numbered(bytes, ShopFiles[s], ShopPresentAt, ShopOffsetAt, ShopLengthAt, s);
        }
        var automap = Int(bytes, AutomapAt);
        var roster = Int(bytes, RosterOffsetAt);
        if (automap >= HeaderBytes && roster >= automap && roster <= bytes.Length)
        {
            archive.Automap = bytes[automap..roster].ToArray();
        }
        return archive;
    }

    /// <summary>The archive inside a saved game (its header's word 7 and 8: the archive's place and length).</summary>
    // orig: RestoreCurrentGame_ (segwrite.c); the save's header, as SaveGameReader reads it
    public static GameArchive OfSave(ReadOnlySpan<byte> save) =>
        SaveFile.Parse(save).Archive is { } archive ? Parse(archive) : throw new ContentFormatException("the save's header gives no archive inside the file");

    private void Numbered(ReadOnlySpan<byte> bytes, string name, int presentAt, int offsetAt, int lengthAt, int n) =>
        Take(bytes, name, Int(bytes, offsetAt + n * sizeof(int)), Int(bytes, lengthAt + n * sizeof(int)), Int(bytes, presentAt + n * sizeof(int)) != 0);

    private void Take(ReadOnlySpan<byte> bytes, string name, int offset, int length, bool present)
    {
        if (present && length >= 0 && offset >= HeaderBytes && offset + length <= bytes.Length)
        {
            _files[name] = bytes.Slice(offset, length).ToArray();
        }
    }

    private static int Int(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b[at..]);

    private static void Put(byte[] b, int at, int value) => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(at), value);
}
