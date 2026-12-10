using System.Buffers.Binary;
using WW.Core.RuleSets;

namespace WW.Content.Saves;

/// <summary>
/// The program's own game record in a save's gap, after the rules record (<see cref="SaveGap"/>): what <see cref="GameExtras"/> keeps. Little-endian:
/// <c>WWEXTRA\0</c> (8), u16 format (2), u16 length of what follows (the check included), the 15 roster slots' waiting picks (a byte each), then per roster
/// slot u8 the number of spare training rounds and each round's u32 word (format 2 on), u8 the number of socket marks, each u16 key kind and u8 flags, then
/// (format 3 on) u8 the number of mods the game plays and each mod's mark (u8 length and ASCII id, u8 length and ASCII version: <see cref="ModMark"/>), then a
/// CRC-32 of all the bytes before it. Formats 1 (no rounds) and 2 (no mods) are still read. Nothing to keep writes no record. A record that cannot be read keeps
/// nothing (the waiting picks and rounds are a bonus; the game is whole without them) and names no mod.
/// </summary>
// new: not in the original; the original never reads the gap (RulesRecord)
public static class ExtrasRecord
{
    /// <summary>The record's format: this layout (format 2 added the training rounds, format 3 the mods).</summary>
    public const ushort Format = 3;

    private const ushort FirstFormat = 1, RoundsFormat = 2;
    private const int FormatAt = 8, LengthAt = 10, PicksAt = 12, CheckBytes = 4, MarkBytes = 3, RoundBytes = 4;

    /// <summary>The marker that starts a record.</summary>
    public static ReadOnlySpan<byte> Marker => "WWEXTRA\0"u8;

    /// <summary>The record of <paramref name="extras"/> and the mod the game plays (<paramref name="mod"/>); empty when there is nothing to keep.</summary>
    public static byte[] Write(GameExtras? extras, GameMod? mod = null)
    {
        if ((extras is null || extras.IsEmpty) && mod is null)
        {
            return [];
        }
        extras ??= new GameExtras();
        var marks = extras.SocketMarks.OrderBy(m => m.Key).Take(byte.MaxValue).ToList();
        var rounds = extras.TrainingRounds.Select(r => r.Take(GameExtras.MostRounds).ToList()).ToList();
        byte[] mods = mod is null ? [] : ModMark.Of(mod).Bytes();
        var length = PicksAt + GameExtras.RosterSlots + rounds.Sum(r => 1 + (r.Count * RoundBytes)) + 1 + (marks.Count * MarkBytes) + 1 + mods.Length + CheckBytes;
        var bytes = new byte[length];
        Marker.CopyTo(bytes);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(FormatAt), Format);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(LengthAt), (ushort)(length - PicksAt));
        extras.WaitingPicks.CopyTo(bytes, PicksAt);
        var at = PicksAt + GameExtras.RosterSlots;
        foreach (var slot in rounds)
        {
            bytes[at++] = (byte)slot.Count;
            foreach (var round in slot)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(at), round);
                at += RoundBytes;
            }
        }
        bytes[at++] = (byte)marks.Count;
        foreach (var mark in marks)
        {
            BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(at), mark.Key);
            bytes[at + 2] = mark.Value;
            at += MarkBytes;
        }
        bytes[at++] = (byte)(mod is null ? 0 : 1);
        mods.CopyTo(bytes, at);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(length - CheckBytes), RulesRecord.Crc32(bytes.AsSpan(0, length - CheckBytes)));
        return bytes;
    }

    /// <summary>What a record keeps; nothing for none, or for a record that cannot be read (a wrong marker, format, length or check).</summary>
    public static GameExtras Read(ReadOnlySpan<byte> record) => Parse(record).Extras;

    /// <summary>The mods a record names (none before format 3, or for a record that cannot be read), each by its mark.</summary>
    public static IReadOnlyList<ModMark> Mods(ReadOnlySpan<byte> record) => Parse(record).Mods;

    // the record's extras and mods; nothing for a record that cannot be read
    private static (GameExtras Extras, IReadOnlyList<ModMark> Mods) Parse(ReadOnlySpan<byte> record)
    {
        var extras = new GameExtras();
        (GameExtras, IReadOnlyList<ModMark>) nothing = (extras, []);
        if (record.Length < LengthAt + 2 || !record[..Marker.Length].SequenceEqual(Marker))
        {
            return nothing;
        }
        var format = BinaryPrimitives.ReadUInt16LittleEndian(record[FormatAt..]);
        var length = PicksAt + BinaryPrimitives.ReadUInt16LittleEndian(record[LengthAt..]);
        if (format is not (FirstFormat or RoundsFormat or Format) || length > record.Length || length < PicksAt + GameExtras.RosterSlots + 1 + CheckBytes
            || RulesRecord.Crc32(record[..(length - CheckBytes)]) != BinaryPrimitives.ReadUInt32LittleEndian(record[(length - CheckBytes)..]))
        {
            return nothing;
        }
        var body = record[..(length - CheckBytes)];
        var at = PicksAt + GameExtras.RosterSlots;
        var rounds = new List<uint>[GameExtras.RosterSlots];
        for (var slot = 0; slot < GameExtras.RosterSlots && format >= RoundsFormat; slot++)
        {
            if (at >= body.Length || at + 1 + (body[at] * RoundBytes) > body.Length)
            {
                return nothing;
            }
            rounds[slot] = new List<uint>(body[at]);
            for (var i = 0; i < body[at]; i++)
            {
                rounds[slot].Add(BinaryPrimitives.ReadUInt32LittleEndian(body[(at + 1 + (i * RoundBytes))..]));
            }
            at += 1 + (body[at] * RoundBytes);
        }
        var marksEnd = at < body.Length ? at + 1 + (body[at] * MarkBytes) : int.MaxValue;
        var mods = new List<ModMark>();
        if (marksEnd > body.Length || (format < Format ? marksEnd != body.Length : !ModMark.ReadAll(body[marksEnd..], mods)))
        {
            return nothing;
        }
        record.Slice(PicksAt, GameExtras.RosterSlots).CopyTo(extras.WaitingPicks);
        for (var slot = 0; slot < GameExtras.RosterSlots && format >= RoundsFormat; slot++)
        {
            extras.TrainingRounds[slot].AddRange(rounds[slot]);
        }
        for (var i = 0; i < body[at]; i++)
        {
            var mark = at + 1 + (i * MarkBytes);
            extras.SocketMarks[BinaryPrimitives.ReadInt16LittleEndian(body[mark..])] = body[mark + 2];
        }
        return (extras, mods);
    }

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

    /// <summary>The mod this version knows by the mark, or null.</summary>
    public GameMod? Known => GameMods.Find(Id, Version);

    /// <summary>The mark in the player's words: the known mod's name, else its id and version.</summary>
    public override string ToString() => Known?.Name ?? $"{Id} {Version}";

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

    /// <summary>The rules record's part: none where the gap begins with the extras record, else the record's length (all of it when it is not a record's).</summary>
    public static ReadOnlySpan<byte> Rules(ReadOnlySpan<byte> gap)
    {
        if (gap.StartsWith(ExtrasRecord.Marker))
        {
            return [];
        }
        return gap.StartsWith(RulesRecord.Marker) && gap.Length > RulesRecord.Length && gap[RulesRecord.Length..].StartsWith(ExtrasRecord.Marker)
            ? gap[..RulesRecord.Length] : gap;
    }

    /// <summary>The extras record's part, or none.</summary>
    public static ReadOnlySpan<byte> Extras(ReadOnlySpan<byte> gap) => gap.StartsWith(ExtrasRecord.Marker) ? gap : gap[Rules(gap).Length..];
}
