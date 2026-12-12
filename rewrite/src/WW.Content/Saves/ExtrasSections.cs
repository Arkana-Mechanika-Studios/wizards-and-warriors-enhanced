using System.Buffers.Binary;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.RuleSets;

namespace WW.Content.Saves;

/// <summary>What an extras record keeps: the game's extras and the mods it names.</summary>
/// <param name="Extras">The game's extras.</param>
/// <param name="Mods">The mods the game plays (and those it names that this version does not know).</param>
// new: not in the original; the content of the extras record's sections (ExtrasSections)
public sealed record ExtrasContent(GameExtras Extras, List<ModMark> Mods);

/// <summary>Reads one section's bytes into the content; false when the bytes are not the section's layout (they must be filled exactly).</summary>
// new: not in the original; a section's reader (ExtrasSection)
public delegate bool ReadExtrasSection(ReadOnlySpan<byte> bytes, ExtrasContent into);

/// <summary>One section of the extras record from format 4 on: its tag, its writer (its bytes, or null when it has nothing to keep) and its reader.</summary>
/// <param name="Tag">Its tag: a number of its own, never reused.</param>
/// <param name="Write">Its bytes for the content, or null when there is nothing to keep.</param>
/// <param name="Read">Reads its bytes back.</param>
// new: not in the original
public sealed record ExtrasSection(ushort Tag, Func<ExtrasContent, byte[]?> Write, ReadExtrasSection Read);

/// <summary>
/// The sections of the extras record (format 4), in tag order. A field is added as a new section with the next free tag: its property on <see cref="GameExtras"/>,
/// and one entry here; the format stays 4 and an older build skips the section.
/// </summary>
// new: not in the original; the program's own game record (ExtrasRecord)
public static class ExtrasSections
{
    private const int RoundBytes = 4, MarkBytes = 3, KeyBytes = 4;

    /// <summary>Every section this version reads and writes, in tag order.</summary>
    public static IReadOnlyList<ExtrasSection> All { get; } =
    [
        new(1, WritePicks, ReadPicks),
        new(2, WriteRounds, ReadRounds),
        new(3, WriteMarks, ReadMarks),
        new(4, WriteMods, ReadMods),
        new(5, WritePouches, ReadPouches),
        new(6, c => HomeReturnSection.Write(c.Extras), (b, c) => HomeReturnSection.Read(b, c.Extras)),
        new(7, WriteWaiting, ReadWaiting),
    ];

    // a u32 little-endian
    private static byte[] Word(uint value)
    {
        var bytes = new byte[sizeof(uint)];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        return bytes;
    }

    // tag 1: the roster slots' waiting picks (G23), a byte each
    private static byte[]? WritePicks(ExtrasContent c) => c.Extras.WaitingPicks.Any(p => p != 0) ? [.. c.Extras.WaitingPicks] : null;

    private static bool ReadPicks(ReadOnlySpan<byte> bytes, ExtrasContent into)
    {
        if (bytes.Length != GameExtras.RosterSlots)
        {
            return false;
        }
        bytes.CopyTo(into.Extras.WaitingPicks);
        return true;
    }

    // tag 2: per roster slot the spare training rounds (8.10): u8 count, each round's u32 word
    private static byte[]? WriteRounds(ExtrasContent c)
    {
        if (c.Extras.TrainingRounds.All(r => r.Count == 0))
        {
            return null;
        }
        var bytes = new List<byte>();
        foreach (var slot in c.Extras.TrainingRounds)
        {
            var rounds = slot.Take(GameExtras.MostRounds).ToList();
            bytes.Add((byte)rounds.Count);
            foreach (var round in rounds)
            {
                bytes.AddRange(Word(round));
            }
        }
        return [.. bytes];
    }

    /// <summary>The roster slots' spare training rounds from <paramref name="at"/> on (moved past them); false when they run past the bytes.</summary>
    internal static bool ReadRounds(ReadOnlySpan<byte> bytes, ref int at, GameExtras into)
    {
        var rounds = new List<uint>[GameExtras.RosterSlots];
        for (var slot = 0; slot < GameExtras.RosterSlots; slot++)
        {
            if (at >= bytes.Length || at + 1 + (bytes[at] * RoundBytes) > bytes.Length)
            {
                return false;
            }
            rounds[slot] = new List<uint>(bytes[at]);
            for (var i = 0; i < bytes[at]; i++)
            {
                rounds[slot].Add(BinaryPrimitives.ReadUInt32LittleEndian(bytes[(at + 1 + (i * RoundBytes))..]));
            }
            at += 1 + (bytes[at] * RoundBytes);
        }
        for (var slot = 0; slot < GameExtras.RosterSlots; slot++)
        {
            into.TrainingRounds[slot].AddRange(rounds[slot]);
        }
        return true;
    }

    private static bool ReadRounds(ReadOnlySpan<byte> bytes, ExtrasContent into)
    {
        var at = 0;
        return ReadRounds(bytes, ref at, into.Extras) && at == bytes.Length;
    }

    // tag 3: the sockets' key marks (X6): u8 count, each i16 key kind and u8 flags
    private static byte[]? WriteMarks(ExtrasContent c)
    {
        if (c.Extras.SocketMarks.Count == 0)
        {
            return null;
        }
        var marks = c.Extras.SocketMarks.OrderBy(m => m.Key).Take(byte.MaxValue).ToList();
        var bytes = new byte[1 + (marks.Count * MarkBytes)];
        bytes[0] = (byte)marks.Count;
        for (var i = 0; i < marks.Count; i++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(1 + (i * MarkBytes)), marks[i].Key);
            bytes[1 + (i * MarkBytes) + 2] = marks[i].Value;
        }
        return bytes;
    }

    /// <summary>The count byte and that many socket marks, which must fill <paramref name="bytes"/> exactly; false when they do not.</summary>
    internal static bool ReadMarks(ReadOnlySpan<byte> bytes, GameExtras into)
    {
        if (bytes.IsEmpty || bytes.Length != 1 + (bytes[0] * MarkBytes))
        {
            return false;
        }
        for (var i = 0; i < bytes[0]; i++)
        {
            var mark = 1 + (i * MarkBytes);
            into.SocketMarks[BinaryPrimitives.ReadInt16LittleEndian(bytes[mark..])] = bytes[mark + 2];
        }
        return true;
    }

    private static bool ReadMarks(ReadOnlySpan<byte> bytes, ExtrasContent into) => ReadMarks(bytes, into.Extras);

    // tag 4: the mods the game plays, by mark (ModMark: u8 count, each id and version)
    private static byte[]? WriteMods(ExtrasContent c) =>
        c.Mods.Count == 0 ? null : [(byte)Math.Min(c.Mods.Count, byte.MaxValue), .. c.Mods.Take(byte.MaxValue).SelectMany(m => m.Bytes())];

    private static bool ReadMods(ReadOnlySpan<byte> bytes, ExtrasContent into) => ModMark.ReadAll(bytes, into.Mods);

    // tag 7: the mods of tag 4 the game named but did not play (not installed when saved; ModMark.Waiting): u8 count, each u8 length and the ASCII id
    private static byte[]? WriteWaiting(ExtrasContent c)
    {
        var waiting = c.Mods.Take(byte.MaxValue).Where(m => m.Waiting).Select(m => System.Text.Encoding.ASCII.GetBytes(m.Id)).ToList();
        return waiting.Count == 0 ? null : [(byte)waiting.Count, .. waiting.SelectMany(id => id.Prepend((byte)id.Length))];
    }

    private static bool ReadWaiting(ReadOnlySpan<byte> bytes, ExtrasContent into)
    {
        if (bytes.IsEmpty)
        {
            return false;
        }
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var at = 1;
        for (var i = 0; i < bytes[0]; i++)
        {
            if (at >= bytes.Length || at + 1 + bytes[at] > bytes.Length)
            {
                return false;
            }
            ids.Add(System.Text.Encoding.ASCII.GetString(bytes.Slice(at + 1, bytes[at])));
            at += 1 + bytes[at];
        }
        for (var m = 0; m < into.Mods.Count; m++)
        {
            into.Mods[m] = into.Mods[m] with { Waiting = ids.Contains(into.Mods[m].Id) };
        }
        return at == bytes.Length;
    }

    // tag 5: the pouches' contents: u32 the next key, u16 the count of pouches, each u32 key, u8 count of items, each u8 cell and the item's 86 bytes
    private static byte[]? WritePouches(ExtrasContent c)
    {
        var pouches = c.Extras.Pouches;
        if (pouches.IsEmpty)
        {
            return null;
        }
        var kept = pouches.ByKey.Where(p => p.Value.Count > 0).Take(ushort.MaxValue).ToList();
        var bytes = new List<byte>(KeyBytes + 2);
        bytes.AddRange(Word(pouches.NextKey));
        bytes.AddRange([(byte)kept.Count, (byte)(kept.Count >> 8)]);
        var item = new byte[MemberItemBytes.ItemBytes];
        foreach (var (key, items) in kept)
        {
            bytes.AddRange(Word(key));
            var inside = items.Take(byte.MaxValue).ToList();
            bytes.Add((byte)inside.Count);
            foreach (var held in inside)
            {
                bytes.Add(held.Cell);
                MemberItemBytes.WriteItem(held.Item, item);
                bytes.AddRange(item);
            }
        }
        return [.. bytes];
    }

    // a pouch's key is one given (1 below the next key) and given once; a cell is in the pouch's grid
    private static bool ReadPouches(ReadOnlySpan<byte> bytes, ExtrasContent into)
    {
        if (bytes.Length < KeyBytes + 2)
        {
            return false;
        }
        var pouches = new PouchContents { NextKey = BinaryPrimitives.ReadUInt32LittleEndian(bytes) };
        var count = BinaryPrimitives.ReadUInt16LittleEndian(bytes[KeyBytes..]);
        var at = KeyBytes + 2;
        for (var p = 0; p < count; p++)
        {
            if (at + KeyBytes + 1 > bytes.Length)
            {
                return false;
            }
            var key = BinaryPrimitives.ReadUInt32LittleEndian(bytes[at..]);
            var items = bytes[at + KeyBytes];
            at += KeyBytes + 1;
            if (key == PouchContents.None || key >= pouches.NextKey || pouches.ByKey.ContainsKey(key) || at + (items * (1 + MemberItemBytes.ItemBytes)) > bytes.Length)
            {
                return false;
            }
            var list = new List<PouchItem>(items);
            for (var i = 0; i < items; i++, at += 1 + MemberItemBytes.ItemBytes)
            {
                if (bytes[at] >= PouchContents.Cells)
                {
                    return false;
                }
                var item = new InventoryItem();
                MemberItemBytes.ReadItem(bytes.Slice(at + 1, MemberItemBytes.ItemBytes), item);
                list.Add(new PouchItem(bytes[at], item));
            }
            pouches.ByKey[key] = list;
        }
        if (at != bytes.Length)
        {
            return false;
        }
        into.Extras.Pouches.NextKey = pouches.NextKey;
        foreach (var (key, list) in pouches.ByKey)
        {
            into.Extras.Pouches.ByKey[key] = list;
        }
        return true;
    }
}
