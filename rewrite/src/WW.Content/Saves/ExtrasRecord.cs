using System.Buffers.Binary;
using System.Globalization;
using WW.Core.RuleSets;

namespace WW.Content.Saves;

/// <summary>What an extras record says (<see cref="ExtrasRecord.Parse"/>).</summary>
/// <param name="Extras">What it keeps: nothing for no record, or for one that cannot be read.</param>
/// <param name="Mods">The mods it names (none before format 3, or for a record that cannot be read).</param>
/// <param name="Problem">Why a record was there and could not be read (a damaged byte, a format this version does not know), else null: the game plays Classic
/// without mods and the player is told (<see cref="SavedMods"/>).</param>
// new: not in the original; the extras record read
public sealed record ExtrasRead(GameExtras Extras, IReadOnlyList<ModMark> Mods, TextReason? Problem);

/// <summary>
/// The program's own game record in a save's gap, after the rules record (<see cref="SaveGap"/>): what <see cref="GameExtras"/> keeps and the mods the game plays.
/// Little-endian. Format 4: <c>WWEXTRA\0</c> (8), u16 format (2), u32 length of what follows (the check
/// included), the sections (<see cref="ExtrasSections"/>: u16 tag, u32 length, the bytes; in tag order, each at most once; a tag this version does not know is
/// skipped), then a CRC-32 of all the bytes before it. Formats 1 to 3 (<see cref="ExtrasRecordFormats"/>) are still read. Nothing to keep writes no record. A
/// record that cannot be read keeps nothing and names no mod, with the problem.
/// </summary>
// new: not in the original; the original never reads the gap (RulesRecord)
public static class ExtrasRecord
{
    /// <summary>The record's format: the sections' layout (format 2 added the training rounds, format 3 the mods, format 4 the sections and the pouches).</summary>
    public const ushort Format = 4;

    private const int FormatAt = 8, LengthAt = 10, SectionsAt = 14, CheckBytes = 4, SectionHead = 6;

    /// <summary>The marker that starts a record.</summary>
    public static ReadOnlySpan<byte> Marker => "WWEXTRA\0"u8;

    /// <summary>The record of <paramref name="extras"/> and the mods the game plays (<paramref name="mods"/>); empty when there is nothing to keep.</summary>
    public static byte[] Write(GameExtras? extras, IReadOnlyList<ModMark>? mods = null)
    {
        var content = new ExtrasContent(extras ?? new GameExtras(), [.. mods ?? []]);
        var sections = ExtrasSections.All.Select(s => (s.Tag, Bytes: s.Write(content))).Where(s => s.Bytes is not null).ToList();
        if (sections.Count == 0)
        {
            return [];
        }
        var length = SectionsAt + sections.Sum(s => SectionHead + s.Bytes!.Length) + CheckBytes;
        var bytes = new byte[length];
        Marker.CopyTo(bytes);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(FormatAt), Format);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(LengthAt), (uint)(length - SectionsAt));
        var at = SectionsAt;
        foreach (var (tag, section) in sections)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(at), tag);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(at + 2), (uint)section!.Length);
            section.CopyTo(bytes, at + SectionHead);
            at += SectionHead + section.Length;
        }
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(length - CheckBytes), RulesRecord.Crc32(bytes.AsSpan(0, length - CheckBytes)));
        return bytes;
    }

    /// <summary>What a record keeps; nothing for none, or for a record that cannot be read.</summary>
    public static GameExtras Read(ReadOnlySpan<byte> record) => Parse(record).Extras;

    /// <summary>The mods a record names (none before format 3, or for a record that cannot be read), each by its mark.</summary>
    public static IReadOnlyList<ModMark> Mods(ReadOnlySpan<byte> record) => Parse(record).Mods;

    /// <summary>The record's extras and mods, or nothing with the problem when it cannot be read (none: nothing and no problem).</summary>
    public static ExtrasRead Parse(ReadOnlySpan<byte> record)
    {
        if (record.IsEmpty)
        {
            return new ExtrasRead(new GameExtras(), [], null);
        }
        if (record.Length < SectionsAt + CheckBytes || !record[..Marker.Length].SequenceEqual(Marker))
        {
            return Unreadable(new("notice.record.noMarker"));
        }
        var format = BinaryPrimitives.ReadUInt16LittleEndian(record[FormatAt..]);
        if (format < Format)
        {
            return ExtrasRecordFormats.Parse(record, format) is { } old ? old : Unreadable(new("notice.record.bytes"));
        }
        if (format != Format)
        {
            return Unreadable(new("notice.record.formats", format.ToString(CultureInfo.InvariantCulture), Format.ToString(CultureInfo.InvariantCulture)));
        }
        var length = SectionsAt + (long)BinaryPrimitives.ReadUInt32LittleEndian(record[LengthAt..]);
        if (length > record.Length || length < SectionsAt + CheckBytes)
        {
            return Unreadable(new("notice.record.length"));
        }
        var whole = record[..(int)length];
        if (RulesRecord.Crc32(whole[..^CheckBytes]) != BinaryPrimitives.ReadUInt32LittleEndian(whole[^CheckBytes..]))
        {
            return Unreadable(new("notice.record.check"));
        }
        var content = new ExtrasContent(new GameExtras(), []);
        return Sections(whole[SectionsAt..^CheckBytes], content) ? new ExtrasRead(content.Extras, content.Mods, null)
            : Unreadable(new("notice.record.sections"));
    }

    // the sections in tag order, each once, filling the bytes exactly; a tag this version does not know is skipped
    private static bool Sections(ReadOnlySpan<byte> bytes, ExtrasContent content)
    {
        var at = 0;
        var last = -1;
        while (at < bytes.Length)
        {
            if (at + SectionHead > bytes.Length)
            {
                return false;
            }
            var tag = BinaryPrimitives.ReadUInt16LittleEndian(bytes[at..]);
            var length = BinaryPrimitives.ReadUInt32LittleEndian(bytes[(at + 2)..]);
            if (tag <= last || length > (uint)(bytes.Length - at - SectionHead))
            {
                return false;
            }
            var section = bytes.Slice(at + SectionHead, (int)length);
            if (ExtrasSections.All.FirstOrDefault(s => s.Tag == tag) is { } known && !known.Read(section, content))
            {
                return false;
            }
            last = tag;
            at += SectionHead + (int)length;
        }
        return true;
    }

    private static ExtrasRead Unreadable(TextReason problem) => new(new GameExtras(), [], problem);

    /// <summary>What a save file's gap keeps (<see cref="SaveFile.GapOf"/>).</summary>
    public static GameExtras OfSave(ReadOnlySpan<byte> file)
    {
        var (at, length) = SaveFile.GapOf(file);
        return Read(SaveGap.Extras(file.Slice(at, length)));
    }
}

/// <summary>
/// A mod as a save names it: its stable id and version (<see cref="GameMod.Id"/>, <see cref="GameMod.Version"/>), never a file's hash, so a later version can map
/// the mark onto the mod however that version finds it.
/// </summary>
/// <param name="Id">The mod's id ("ludmeister").</param>
/// <param name="Version">The mod's version ("1.1").</param>
// new: not in the original; the extras record's mods (format 3)
public sealed record ModMark(string Id, string Version)
{
    private const int MostLength = byte.MaxValue;

    /// <summary>The mark of a mod.</summary>
    public static ModMark Of(GameMod mod) => new(mod.Id, mod.Version);

    /// <summary>
    /// The game names the mod but did not play it when saved (it was not installed): kept so the game plays it again where it is installed. The mod then
    /// joins the game at that load, and its shops restock.
    /// </summary>
    public bool Waiting { get; init; }

    /// <summary>The mark in a line: its id and version ("ludmeister 1.1").</summary>
    public override string ToString() => $"{Id} {Version}";

    /// <summary>The mark's bytes: u8 length and ASCII id, u8 length and ASCII version.</summary>
    public byte[] Bytes() => [.. Text(Id), .. Text(Version)];

    private static byte[] Text(string text)
    {
        var ascii = System.Text.Encoding.ASCII.GetBytes(text.Length > MostLength ? text[..MostLength] : text);
        return [(byte)ascii.Length, .. ascii];
    }

    /// <summary>Reads the count byte and that many marks, which must fill <paramref name="bytes"/> exactly; false when they do not.</summary>
    public static bool ReadAll(ReadOnlySpan<byte> bytes, List<ModMark> marks)
    {
        if (bytes.IsEmpty)
        {
            return false;
        }
        var at = 1;
        for (var i = 0; i < bytes[0]; i++)
        {
            if (Field(bytes, ref at) is not { } id || Field(bytes, ref at) is not { } version)
            {
                return false;
            }
            marks.Add(new ModMark(id, version));
        }
        return at == bytes.Length;
    }

    // a length byte and that many ASCII bytes at at (moved past them), or null when they run past the end
    private static string? Field(ReadOnlySpan<byte> bytes, ref int at)
    {
        if (at >= bytes.Length || at + 1 + bytes[at] > bytes.Length)
        {
            return null;
        }
        var text = System.Text.Encoding.ASCII.GetString(bytes.Slice(at + 1, bytes[at]));
        at += 1 + bytes[at];
        return text;
    }
}

/// <summary>A save's gap: the rules record (none for Classic), then the program's own game record (none when it keeps nothing).</summary>
// new: not in the original; the gap between the summary's picture and the adventure's archive, which the original never reads
public static class SaveGap
{
    /// <summary>The gap of a rules record and an extras record.</summary>
    public static byte[] Join(byte[] rules, byte[] extras) => [.. rules, .. extras];

    /// <summary>
    /// The rules record's part: none where the gap begins with the extras record, else a rules record's length when more follows it (the extras record, read
    /// even when damaged), else all of it (a gap that is no record of ours is read as a damaged rules record).
    /// </summary>
    public static ReadOnlySpan<byte> Rules(ReadOnlySpan<byte> gap)
    {
        if (gap.StartsWith(ExtrasRecord.Marker))
        {
            return [];
        }
        return gap.StartsWith(RulesRecord.Marker) && gap.Length > RulesRecord.Length ? gap[..RulesRecord.Length] : gap;
    }

    /// <summary>The extras record's part, or none.</summary>
    public static ReadOnlySpan<byte> Extras(ReadOnlySpan<byte> gap) => gap.StartsWith(ExtrasRecord.Marker) ? gap : gap[Rules(gap).Length..];
}
