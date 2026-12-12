using System.Globalization;
using System.Security.Cryptography;

namespace WW.Content.ExeTables;

/// <summary>
/// The player's own <c>deep6.exe</c>, opened for table reading. The GOG build is supported (recognised by its SHA-256), and so is a
/// copy of it whose data segment (DGROUP: its text, names and tables) was edited, as translations do; any other file is refused with a
/// message saying which part differs, because every address in this folder is that build's. The PE section table turns the original's
/// virtual addresses into file offsets, so no table reader hard-codes a file offset.
/// </summary>
// new: replaces nothing in the original; the original reads these tables as ordinary memory of its own image
public sealed class ExeImage
{
    /// <summary>SHA-256 of the supported executable (GOG release; its layout equals the v1.0 patch's).</summary>
    public const string SupportedSha256 = "bff2964ab38c21f333486fdb6dc0319573d0a0f7756777c15df424ba124ecf6c";

    /// <summary>The GOG build's length in bytes; an edited copy that keeps the layout keeps it.</summary>
    public const int SupportedLength = 2_304_147;

    // new: the GOG file's parts outside DGROUP (file offsets from its section table, end exclusive) with their SHA-256. A copy whose bytes differ
    // only in DGROUP keeps every address of the code and of the tables, so it is read as the original would read it: the player's edited text and
    // tables come out as the original shows them. The debug information (Watcom's) follows the sections and is never read. The parts are
    // contiguous and, with DGROUP (0x1A5400..0x1D8A00), cover the whole file.
    private static readonly IReadOnlyList<(string Part, int Start, int End, string Sha256)> FixedParts =
    [
        ("headers", 0x000000, 0x000400, "acc1715c772b92dbc2c83033d22e0b33798934f43b2992dcb15fb64386a53a6b"),
        ("code", 0x000400, 0x1A5400, "41d7de6e2ba2d5235c98469dc5cc9e9a1534b4f0ab525e86e75685344f4d16e0"),
        ("imports", 0x1D8A00, 0x1D9E00, "9bbbe2cc7b7e3c006936dcbb7d7c712861eb8a188e4a677280e2e82420cb5b4c"),
        ("relocations", 0x1D9E00, 0x1FC400, "9276628524f93259efd33168c011df6fdeda754bd723f73775f36d59aa70838e"),
        ("resources", 0x1FC400, 0x1FC600, "c4f85bbf151238681f7936b7598afa029987e93f8bfbb6b0ae59b7e5c9052e80"),
        ("debug", 0x1FC600, SupportedLength, "af833d862ad73dcf6e629350bd4be05f7db313c83c3786fe27a09a4632424bf6"),
    ];

    private const string Kind = "deep6.exe";
    private const uint ExpectedImageBase = 0x400000;
    private const int PeHeaderPointerAt = 0x3C;
    private const int SectionHeaderSize = 40;

    private readonly ReadOnlyMemory<byte> _bytes;
    private readonly IReadOnlyList<Section> _sections;

    private ExeImage(ReadOnlyMemory<byte> bytes, IReadOnlyList<Section> sections)
    {
        _bytes = bytes;
        _sections = sections;
    }

    /// <summary>
    /// Why the file is refused, or null when it is the GOG build (<see cref="SupportedSha256"/>) or a copy of it that differs only in DGROUP
    /// (<see cref="FixedParts"/>). The message names the first part that differs, says what is supported and ends with the file's SHA-256; for Ludmeister's
    /// mod's program it says how the mod is played now (<see cref="Mods.LudmeisterConversion"/>).
    /// </summary>
    // new: lets an edited copy of the GOG build in (a translation's names and text), keeping every address the readers use
    public static TextReason? Refusal(ReadOnlySpan<byte> exeFile)
    {
        var actual = Convert.ToHexStringLower(SHA256.HashData(exeFile));
        if (actual == SupportedSha256)
        {
            return null;
        }
        var differs = exeFile.Length != SupportedLength
            ? new TextReason("notice.exe.size", exeFile.Length.ToString(CultureInfo.InvariantCulture), SupportedLength.ToString(CultureInfo.InvariantCulture))
            : FirstFixedPartChanged(exeFile);
        return differs is null ? null
            : new(Mods.LudmeisterConversion.IsProgram(actual) ? "notice.exe.refusedLudmeister" : "notice.exe.refused", Kind, differs, actual, SupportedSha256);
    }

    // the first of FixedParts whose bytes differ from the GOG build's, or null (the file has the GOG build's length)
    private static TextReason? FirstFixedPartChanged(ReadOnlySpan<byte> exeFile)
    {
        foreach (var (part, start, end, sha256) in FixedParts)
        {
            if (Convert.ToHexStringLower(SHA256.HashData(exeFile[start..end])) != sha256)
            {
                return new("notice.exe.part." + part);
            }
        }
        return null;
    }

    /// <summary>
    /// Checks the file (<see cref="Refusal"/>) and reads its section table. Throws <see cref="ContentFormatException"/> with the refusal for any
    /// file other than the GOG build or a copy of it edited only in DGROUP.
    /// </summary>
    public static ExeImage Open(ReadOnlyMemory<byte> exeFile)
    {
        if (Refusal(exeFile.Span) is { } refusal)
        {
            throw new ContentFormatException(refusal);
        }
        var r = new ByteReader(exeFile, Kind);
        r.Seek(PeHeaderPointerAt);
        r.Seek(r.ReadInt32());
        if (r.ReadUInt32() != 0x00004550) // "PE\0\0"
        {
            throw r.Fail("no PE signature");
        }
        r.Skip(2);
        var sectionCount = r.ReadUInt16();
        r.Skip(12);
        var optionalHeaderSize = r.ReadUInt16();
        r.Skip(2);
        var optionalHeaderAt = r.Position;
        r.Skip(28);
        if (r.ReadUInt32() != ExpectedImageBase)
        {
            throw r.Fail("image base is not 0x400000");
        }
        r.Seek(optionalHeaderAt + optionalHeaderSize);
        var sections = new List<Section>();
        for (var i = 0; i < sectionCount; i++)
        {
            var header = r.Position;
            r.Skip(8);
            var virtualSize = r.ReadUInt32();
            var virtualAddress = r.ReadUInt32();
            var rawSize = r.ReadUInt32();
            var rawOffset = r.ReadUInt32();
            r.Seek(header + SectionHeaderSize);
            sections.Add(new Section(ExpectedImageBase + virtualAddress, Math.Min(virtualSize == 0 ? rawSize : virtualSize, rawSize), (int)rawOffset));
        }
        return new ExeImage(exeFile, sections);
    }

    /// <summary>A reader positioned at the given virtual address (as the original's code and symbols name it).</summary>
    public ByteReader ReaderAt(uint virtualAddress, int length)
    {
        var offset = FileOffset(virtualAddress, length);
        var reader = new ByteReader(_bytes[..(offset + length)], Kind);
        reader.Seek(offset);
        return reader;
    }

    /// <summary>The <paramref name="length"/> bytes at a virtual address.</summary>
    public ReadOnlySpan<byte> Bytes(uint virtualAddress, int length) =>
        _bytes.Span.Slice(FileOffset(virtualAddress, length), length);

    /// <summary>The file offset of the <paramref name="length"/> bytes at a virtual address (a mod's change to a table of the program is written there).</summary>
    /// <exception cref="ContentFormatException">The bytes lie in no section's file data.</exception>
    public int FileOffset(uint va, int length)
    {
        foreach (var s in _sections)
        {
            if (va >= s.Start && (ulong)va + (ulong)length <= (ulong)s.Start + s.Size)
            {
                return s.FileOffset + (int)(va - s.Start);
            }
        }
        throw new ContentFormatException($"{Kind}: virtual address 0x{va:X} (+{length}) lies in no section's file data");
    }

    // new: one row of the PE section table
    private sealed record Section(uint Start, uint Size, int FileOffset);
}
