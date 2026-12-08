using System.Security.Cryptography;

namespace WW.Content.ExeTables;

/// <summary>
/// The player's own <c>deep6.exe</c>, opened for table reading. Only the GOG build is supported (recognised by its SHA-256);
/// any other file is refused with a message saying so, because every address in this folder is that build's. The PE section
/// table turns the original's virtual addresses into file offsets, so no table reader hard-codes a file offset.
/// </summary>
// new: replaces nothing in the original; the original reads these tables as ordinary memory of its own image
public sealed class ExeImage
{
    /// <summary>SHA-256 of the supported executable (GOG release; its layout equals the v1.0 patch's).</summary>
    public const string SupportedSha256 = "bff2964ab38c21f333486fdb6dc0319573d0a0f7756777c15df424ba124ecf6c";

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
    /// Checks the file against <see cref="SupportedSha256"/> and reads its section table. Throws
    /// <see cref="ContentFormatException"/> with the actual hash for any other file.
    /// </summary>
    public static ExeImage Open(ReadOnlyMemory<byte> exeFile)
    {
        var actual = Convert.ToHexStringLower(SHA256.HashData(exeFile.Span));
        if (actual != SupportedSha256)
        {
            throw new ContentFormatException(
                $"{Kind}: unsupported executable (SHA-256 {actual}); only the GOG build {SupportedSha256} is supported");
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

    private int FileOffset(uint va, int length)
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
