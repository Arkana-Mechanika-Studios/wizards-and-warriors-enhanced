using WW.Core.Fight;

namespace WW.Content.Records;

/// <summary>
/// Reads D6ITEM.DAT into the item kinds the fight uses: the original's static <c>Item[]</c> of 1000 slots, slot 0 empty,
/// slots 1..count from the file, the rest empty.
/// </summary>
// orig: LoadItems_ (deep6.c); reads the count, zeroes Item[0], reads record i from offset i*284; MAX_ITEMS slots
public static class ItemKindReader
{
    /// <summary>The slots of the original's item array (MAX_ITEMS); the file's count must stay below it.</summary>
    public const int Slots = 1000;

    private const int RecordSize = 0x11C;
    private const int SpecialCount = 4;

    /// <summary>Reads all kinds; a count of <see cref="Slots"/> or more, or a file too short for its count, raises <see cref="ContentFormatException"/>.</summary>
    // new: the original reads straight into its array; here every read is range checked
    public static IReadOnlyList<ItemKind> Read(ReadOnlyMemory<byte> file)
    {
        var reader = new ByteReader(file, "D6ITEM.DAT");
        var count = reader.ReadInt32();
        if (count < 0 || count >= Slots)
        {
            throw reader.Fail($"item count {count} outside 0..{Slots - 1}");
        }
        var kinds = new ItemKind[Slots];
        kinds[0] = new ItemKind();
        for (var i = 1; i < Slots; i++)
        {
            kinds[i] = i <= count ? ReadKind(file, i) : new ItemKind();
        }
        return kinds;
    }

    // orig: LoadItems_ (deep6.c); record at file offset id*284, field offsets as in _Item (d6glob.c)
    private static ItemKind ReadKind(ReadOnlyMemory<byte> file, int id)
    {
        var offset = id * RecordSize;
        var reader = new ByteReader(file, $"D6ITEM.DAT record {id}");
        if (file.Length < offset + RecordSize)
        {
            throw reader.Fail($"file of {file.Length} bytes ends inside record {id}");
        }
        Dice ReadDice(int at)
        {
            reader.Seek(offset + at);
            return new Dice(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
        }
        short Int16At(int at)
        {
            reader.Seek(offset + at);
            return reader.ReadInt16();
        }
        int Int32At(int at)
        {
            reader.Seek(offset + at);
            return reader.ReadInt32();
        }
        byte ByteAt(int at)
        {
            reader.Seek(offset + at);
            return reader.ReadByte();
        }
        var specials = new WeaponSpecial[SpecialCount];
        for (var e = 0; e < SpecialCount; e++)
        {
            reader.Seek(offset + 0xC0 + 8 * e);
            specials[e] = new WeaponSpecial(reader.ReadByte(), reader.ReadByte(), reader.ReadInt16(), reader.ReadInt32());
        }
        return new ItemKind
        {
            Category = Int16At(0x2C),
            WeaponKind = Int16At(0x2E),
            Provokes = ByteAt(0x3C),
            Durability = ReadDice(0x4C),
            Flags = Int16At(0x98),
            Reach = Int32At(0x9C),
            MinimumReach = Int32At(0xA0),
            StrengthNeeded = Int16At(0xA8),
            AmmunitionKind = Int16At(0xAA),          // the bow's ammunition
            StyleA = ByteAt(0xAC),
            StyleB = ByteAt(0xAD),
            Damage = ReadDice(0xB0),
            Parry = Int16At(0xBC),
            Specials = specials,
            Heft = Int16At(0x104),
            HitBonus = Int16At(0x106),
            ArmorValue = Int16At(0x10A),
            Toughness = Int16At(0x110),
            Skill = Int16At(0x118),
            EnchantKinds = (ushort)Int16At(0x11A),
        };
    }
}
