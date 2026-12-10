using System.Buffers.Binary;
using WW.Core.Characters;
using WW.Core.Fight;

namespace WW.Content.Saves;

/// <summary>
/// A member's items, gold and load as the original's record holds them: the 78 items of 86 bytes at pc +0x298, the gold at +0x108, the load at
/// +0xFC. The walk reads them from the save; the replay lays them over the saved records for the <c>pc</c> column.
/// </summary>
// orig: _pc (d6glob.c); the record's items, gold and load
public static class MemberItemBytes
{
    private const int ItemsAt = 0x298, GoldAt = 0x108, LoadAt = 0xFC;

    /// <summary>The bytes of one item record.</summary>
    public const int ItemBytes = 86;

    /// <summary>The record is long enough to hold the items.</summary>
    public static bool Holds(int recordLength) => recordLength >= ItemsAt + ItemBytes * PartyMember.ItemCount;

    /// <summary>Reads the items whole, the gold and the load into the member.</summary>
    public static void Read(ReadOnlySpan<byte> record, PartyMember member)
    {
        for (var s = 0; s < member.Items.Length; s++)
        {
            ReadItem(record.Slice(ItemsAt + ItemBytes * s, ItemBytes), member.Items[s]);
        }
        member.Gold = BinaryPrimitives.ReadInt32LittleEndian(record[GoldAt..]);
        member.Carried = BinaryPrimitives.ReadInt16LittleEndian(record[LoadAt..]);
    }

    /// <summary>Writes the member's items, gold and load over a record.</summary>
    public static void Write(PartyMember member, Span<byte> record)
    {
        for (var s = 0; s < member.Items.Length; s++)
        {
            WriteItem(member.Items[s], record.Slice(ItemsAt + ItemBytes * s, ItemBytes));
        }
        BinaryPrimitives.WriteInt32LittleEndian(record[GoldAt..], member.Gold);
        BinaryPrimitives.WriteInt16LittleEndian(record[LoadAt..], member.Carried);
    }

    /// <summary>One item record's 86 bytes read into an item (the offsets of <see cref="InventoryItem"/>'s fields).</summary>
    public static void ReadItem(ReadOnlySpan<byte> from, InventoryItem to)
    {
        to.Id = BinaryPrimitives.ReadInt16LittleEndian(from);
        to.Condition = BinaryPrimitives.ReadInt16LittleEndian(from[2..]);
        to.Flags = from[4];
        to.FlagsHigh = from[5];
        to.Charges = BinaryPrimitives.ReadInt32LittleEndian(from[6..]);
        from.Slice(0xA, InventoryItem.NameSize).CopyTo(to.Name);
        to.Spell = BinaryPrimitives.ReadInt16LittleEndian(from[0x20..]);
        to.Damage = new Dice(BinaryPrimitives.ReadInt32LittleEndian(from[0x22..]), BinaryPrimitives.ReadInt32LittleEndian(from[0x26..]), BinaryPrimitives.ReadInt32LittleEndian(from[0x2A..]));
        to.Parry = BinaryPrimitives.ReadInt16LittleEndian(from[0x2E..]);
        to.Guard = BinaryPrimitives.ReadInt16LittleEndian(from[0x30..]);
        from.Slice(0x32, InventoryItem.ResistanceCount).CopyTo(to.Resistances);
        to.Heft = BinaryPrimitives.ReadInt16LittleEndian(from[0x42..]);
        to.HitBonus = BinaryPrimitives.ReadInt16LittleEndian(from[0x44..]);
        to.Penalty = BinaryPrimitives.ReadInt16LittleEndian(from[0x46..]);
        to.ArmorClass = BinaryPrimitives.ReadInt16LittleEndian(from[0x48..]);
        to.Regeneration = BinaryPrimitives.ReadInt16LittleEndian(from[0x4A..]);
        to.Toughness = BinaryPrimitives.ReadInt16LittleEndian(from[0x4C..]);
        from.Slice(0x4E, InventoryItem.TailSize).CopyTo(to.Tail);
    }

    /// <summary>An item written as its record's 86 bytes.</summary>
    public static void WriteItem(InventoryItem from, Span<byte> to)
    {
        BinaryPrimitives.WriteInt16LittleEndian(to, from.Id);
        BinaryPrimitives.WriteInt16LittleEndian(to[2..], from.Condition);
        to[4] = from.Flags;
        to[5] = from.FlagsHigh;
        BinaryPrimitives.WriteInt32LittleEndian(to[6..], from.Charges);
        from.Name.CopyTo(to[0xA..]);
        BinaryPrimitives.WriteInt16LittleEndian(to[0x20..], from.Spell);
        BinaryPrimitives.WriteInt32LittleEndian(to[0x22..], from.Damage.Count);
        BinaryPrimitives.WriteInt32LittleEndian(to[0x26..], from.Damage.Sides);
        BinaryPrimitives.WriteInt32LittleEndian(to[0x2A..], from.Damage.Bonus);
        BinaryPrimitives.WriteInt16LittleEndian(to[0x2E..], from.Parry);
        BinaryPrimitives.WriteInt16LittleEndian(to[0x30..], from.Guard);
        from.Resistances.CopyTo(to[0x32..]);
        BinaryPrimitives.WriteInt16LittleEndian(to[0x42..], from.Heft);
        BinaryPrimitives.WriteInt16LittleEndian(to[0x44..], from.HitBonus);
        BinaryPrimitives.WriteInt16LittleEndian(to[0x46..], from.Penalty);
        BinaryPrimitives.WriteInt16LittleEndian(to[0x48..], from.ArmorClass);
        BinaryPrimitives.WriteInt16LittleEndian(to[0x4A..], from.Regeneration);
        BinaryPrimitives.WriteInt16LittleEndian(to[0x4C..], from.Toughness);
        from.Tail.CopyTo(to[0x4E..]);
    }
}
