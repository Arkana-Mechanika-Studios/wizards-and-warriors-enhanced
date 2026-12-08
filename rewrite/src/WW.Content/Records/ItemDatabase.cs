namespace WW.Content.Records;

/// <summary>Reader for D6ITEM.DAT (record size 0x11C = 284 bytes, 857 records in the shipped game).</summary>
// orig: LoadItems_ (deep6.c)
public static class ItemDatabase
{
    private const int RecordSize = 0x11C;
    private const int NameSize = 22;
    private const int SpecialAttackCount = 4;
    private const int ResistTypeCount = 16;

    /// <summary>Parses the whole file; a size that does not match the declared count raises <see cref="ContentFormatException"/>.</summary>
    public static RecordTable<ItemRecord> Parse(ReadOnlyMemory<byte> file) =>
        FixedRecordFile.Parse(file, RecordSize, "D6ITEM.DAT", Decode);

    private static ItemRecord Decode(int id, ReadOnlyMemory<byte> bytes)
    {
        var r = new ByteReader(bytes, $"D6ITEM.DAT record {id}");
        var name = r.ReadFixedString(NameSize);
        var unidentified = r.ReadFixedString(NameSize);
        var type = (ItemType)r.ReadInt16();
        var subtype = r.ReadInt16();
        var icon = r.ReadInt16();
        var weight = r.ReadInt16();
        var invokeKind = r.ReadByte();
        var invokeParameter = r.ReadByte();
        var invokeConsumes = r.ReadInt16();
        r.Seek(0x3C);
        var useMode = r.ReadByte();
        r.Seek(0x4C);
        var durability = FixedRecordFile.ReadDice(r);
        var price = r.ReadInt32();
        var spell = r.ReadInt16();
        r.Seek(0x60);
        var charges = FixedRecordFile.ReadDice(r);
        var readText = r.ReadInt32();
        var restrictions = (ItemRestrictions)r.ReadUInt32();
        var cursed = r.ReadByte();
        var curseEffect = r.ReadByte();
        var curseTicks = r.ReadInt16();
        r.Seek(0x96);
        var reserved96 = r.ReadUInt16();
        var flags = (ItemFlags)r.ReadUInt16();
        r.Seek(0x9C);
        var range = r.ReadInt32();
        var minimumRange = r.ReadInt32();
        var reservedA4 = r.ReadInt32();
        var minimumStrength = r.ReadInt16();
        var ammoType = r.ReadInt16();
        var attackFlags = r.ReadByte();
        var attackFlags2 = r.ReadByte();
        r.Seek(0xB0);
        var damage = FixedRecordFile.ReadDice(r);
        var damageExtra = FixedRecordFile.ReadInt16s(r, 2);
        var specials = new SpecialAttack[SpecialAttackCount];
        for (var i = 0; i < specials.Length; i++)
        {
            specials[i] = new SpecialAttack(r.ReadByte(), r.ReadByte(), r.ReadInt16(), r.ReadInt32());
        }
        r.Seek(0xF0);
        var resist = r.ReadBytes(ResistTypeCount);
        r.Seek(0x104);
        var enchantment = r.ReadInt16();
        var hitBonus = r.ReadInt16();
        var penalty = r.ReadInt16();
        var armorClass = r.ReadInt16();
        var regeneration = r.ReadInt16();
        var reserved10E = r.ReadInt16();
        var toughness = r.ReadInt16();
        var costume = r.ReadInt16();
        var model = r.ReadInt16();
        r.Seek(0x118);
        var skill = r.ReadInt16();
        var allowed = (EnchantmentMask)r.ReadUInt16();
        return new ItemRecord
        {
            Id = id,
            RecordBytes = bytes,
            Name = name,
            UnidentifiedName = unidentified,
            Type = type,
            Subtype = subtype,
            Icon = icon,
            Weight = weight,
            InvokeKind = invokeKind,
            InvokeParameter = invokeParameter,
            InvokeConsumes = invokeConsumes,
            UseMode = useMode,
            Durability = durability,
            Price = price,
            Spell = spell,
            Charges = charges,
            ReadTextId = readText,
            Restrictions = restrictions,
            Cursed = cursed,
            CurseEffect = curseEffect,
            CurseTicks = curseTicks,
            Reserved96 = reserved96,
            Flags = flags,
            Range = range,
            MinimumRange = minimumRange,
            ReservedA4 = reservedA4,
            MinimumStrength = minimumStrength,
            AmmoType = ammoType,
            AttackFlags = attackFlags,
            AttackFlags2 = attackFlags2,
            Damage = damage,
            DamageExtra = damageExtra,
            SpecialAttacks = specials,
            Resistances = resist,
            Enchantment = enchantment,
            HitBonus = hitBonus,
            Penalty = penalty,
            ArmorClass = armorClass,
            Regeneration = regeneration,
            Reserved10E = reserved10E,
            Toughness = toughness,
            Costume = costume,
            Model = model,
            Skill = skill,
            AllowedEnchantments = allowed,
        };
    }
}
