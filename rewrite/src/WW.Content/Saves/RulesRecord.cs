using System.Buffers.Binary;
using System.Globalization;
using WW.Core.RuleSets;

namespace WW.Content.Saves;

/// <summary>What a save's rules record says (<see cref="RulesRecord.Read"/>).</summary>
/// <param name="Rules">The rules the game plays with: the record's preset, or Classic where there is none or it cannot be read.</param>
/// <param name="Problem">
/// Why the rules record was there and could not be read (a damaged byte, a format or preset this program does not know: a <c>notice.record.</c> reason), else
/// null: the game plays Classic and the player is told.
/// </param>
// new: not in the original; the save's rules record
public sealed record SavedRules(GameRules Rules, TextReason? Problem)
{
    /// <summary>No record: the original's save, 0.9.0's, a Classic game's, or a slot the original saved over. Classic, quietly.</summary>
    public static SavedRules None { get; } = new(GameRules.Classic, null);

    /// <summary>Why the save's game record (<see cref="ExtrasRecord"/>) could not be read, else null: the game plays Classic without mods, and what it kept is lost.</summary>
    public TextReason? GameRecordProblem { get; init; }

    /// <summary>What the player is told when the game is loaded (which record could not be read, and why), or null when there is nothing to tell.</summary>
    public TextReason? Notice => (Problem, GameRecordProblem) switch
    {
        (null, null) => null,
        ({ } rules, null) => new("notice.rulesUnread", rules),
        (null, { } game) => new("notice.gameRecordUnread", game),
        ({ } rules, { } game) => new("notice.bothRecordsUnread", rules, game),
    };
}

/// <summary>
/// A save's rules record: the preset the game plays with, in the gap between the summary's picture and the archive of the adventure's start
/// (<see cref="SaveFile.Gap"/>), which the original never reads. A Classic game writes no record, so its file has the original's layout; the original's own
/// save over the slot drops the record, and the game is Classic again, as the original played it. The player chooses a preset only, never single switches:
/// the switches are the program's own (<see cref="RuleSwitches"/>), and a preset's switches are those of the version that loads the save.
/// </summary>
/// <remarks>
/// The layout (little-endian):
/// <list type="table">
/// <item><term>+0</term><description>the marker <c>WWRULES</c> and a zero (8 bytes)</description></item>
/// <item><term>+8</term><description>the format, 2 (a word)</description></item>
/// <item><term>+10</term><description>the length of the rest, the check included (a word: 5)</description></item>
/// <item><term>+12</term><description>the preset: 0 Classic, 1 Fixed (a byte)</description></item>
/// <item><term>+13</term><description>the check: CRC-32 (the zip's) of every byte before it, from the marker (four bytes)</description></item>
/// </list>
/// Format 1 (which also listed the switches set otherwise than the preset) was never released: it is refused like any other unknown format.
/// </remarks>
// new: not in the original; the placement is the project's study files's recommendation (A)
public static class RulesRecord
{
    /// <summary>The record's format: this layout. Another number is refused (the game plays Classic and the player is told).</summary>
    public const ushort Format = 2;

    /// <summary>A record's length in bytes.</summary>
    public const int Length = PresetAt + 1 + CheckBytes;

    private const int FormatAt = 8, LengthAt = 10, PresetAt = 12, CheckBytes = 4;

    /// <summary>The marker that starts a record.</summary>
    public static ReadOnlySpan<byte> Marker => "WWRULES\0"u8;

    /// <summary>The record of <paramref name="preset"/>; empty for Classic (no record means Classic).</summary>
    public static byte[] Write(RulePreset preset)
    {
        if (preset == RulePreset.Classic)
        {
            return [];
        }
        var bytes = new byte[Length];
        Marker.CopyTo(bytes);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(FormatAt), Format);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(LengthAt), (ushort)(Length - PresetAt));
        bytes[PresetAt] = (byte)preset;
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(Length - CheckBytes), Crc32(bytes.AsSpan(0, Length - CheckBytes)));
        return bytes;
    }

    /// <summary>
    /// The rules a save's gap records: none (an empty gap) is Classic quietly; a record that cannot be read (a wrong marker, format, length, check or preset) is
    /// Classic with the problem.
    /// </summary>
    public static SavedRules Read(ReadOnlySpan<byte> gap)
    {
        if (gap.IsEmpty)
        {
            return SavedRules.None;
        }
        if (gap.Length < Length || !gap[..Marker.Length].SequenceEqual(Marker))
        {
            return Unreadable(new("notice.record.noMarker"));
        }
        if (BinaryPrimitives.ReadUInt16LittleEndian(gap[FormatAt..]) != Format)
        {
            return Unreadable(new("notice.record.format", BinaryPrimitives.ReadUInt16LittleEndian(gap[FormatAt..]).ToString(CultureInfo.InvariantCulture), Format.ToString(CultureInfo.InvariantCulture)));
        }
        if (PresetAt + BinaryPrimitives.ReadUInt16LittleEndian(gap[LengthAt..]) != Length)
        {
            return Unreadable(new("notice.record.length"));
        }
        if (Crc32(gap[..(Length - CheckBytes)]) != BinaryPrimitives.ReadUInt32LittleEndian(gap[(Length - CheckBytes)..]))
        {
            return Unreadable(new("notice.record.check"));
        }
        if (gap[PresetAt] > (byte)RulePreset.Fixed)
        {
            return Unreadable(new("notice.record.preset", gap[PresetAt].ToString(CultureInfo.InvariantCulture)));
        }
        return new SavedRules(GameRules.Of((RulePreset)gap[PresetAt]), null);
    }

    /// <summary>The rules a save file's gap records (<see cref="SaveFile.GapOf"/>).</summary>
    public static SavedRules OfSave(ReadOnlySpan<byte> file)
    {
        var (at, length) = SaveFile.GapOf(file);
        return Read(SaveGap.Rules(file.Slice(at, length)));
    }

    private static SavedRules Unreadable(TextReason problem) => new(GameRules.Classic, problem);

    /// <summary>The CRC-32 of the program's records (the reflected polynomial 0xEDB88320, as zip and PNG), bit by bit: a record is a few dozen bytes.</summary>
    public static uint Crc32(ReadOnlySpan<byte> data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in data)
        {
            crc ^= b;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }
        return ~crc;
    }
}
