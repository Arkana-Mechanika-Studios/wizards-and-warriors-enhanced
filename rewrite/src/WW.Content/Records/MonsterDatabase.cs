namespace WW.Content.Records;

/// <summary>Reader for D6MONS.DAT (record size 0x154 = 340 bytes, 372 records in the shipped game).</summary>
// orig: MonRec_Load_ (monster.c)
public static class MonsterDatabase
{
    private const int RecordSize = 0x154;
    private const int NameSize = 22;
    private const int AbilityCount = 8;
    private const int ResistTypeCount = 16;
    private const int OverlayCount = 5;
    private const int EquipmentCount = 16;
    private const int RealmCount = 6;
    private const int SpellBookSize = 16;

    /// <summary>Parses the whole file; a size that does not match the declared count raises <see cref="ContentFormatException"/>.</summary>
    public static RecordTable<MonsterRecord> Parse(ReadOnlyMemory<byte> file) =>
        FixedRecordFile.Parse(file, RecordSize, "D6MONS.DAT", Decode);

    private static MonsterRecord Decode(int id, ReadOnlyMemory<byte> bytes)
    {
        var r = new ByteReader(bytes, $"D6MONS.DAT record {id}");
        var name = r.ReadFixedString(NameSize);
        var creatureClass = r.ReadInt16();
        var npcId = r.ReadInt16();
        var gender = r.ReadInt16();
        var clan = r.ReadInt16();
        var role = r.ReadInt16();
        var alignment = r.ReadInt16();
        var reserved22 = r.ReadInt16();
        var weight = r.ReadInt16();
        var reserved26 = r.ReadInt16();
        var speed = r.ReadInt32();
        var abilities = FixedRecordFile.ReadInt16s(r, AbilityCount);
        r.Seek(0x4C);
        var resist = FixedRecordFile.ReadInt16s(r, ResistTypeCount);
        var hitPoints = FixedRecordFile.ReadDice(r);
        var reserved78 = r.ReadInt16();
        var hit = r.ReadInt16();
        var parry = r.ReadInt16();
        var armor = r.ReadInt16();
        var kungFu = r.ReadInt16();
        var bloodType = r.ReadInt16();
        var npcAnimationA = r.ReadInt16();
        var npcAnimationB = r.ReadInt16();
        var shadow = r.ReadInt16();
        var reach = r.ReadInt16();
        var reserved8C = r.ReadInt16();
        var hitSoundVariant = r.ReadInt16();
        var specialPowerA = r.ReadInt16();
        var specialPowerB = r.ReadInt16();
        var specialRange = r.ReadInt32();
        var modelHeight = r.ReadInt32();
        var experience = r.ReadInt32();
        r.Seek(0xA2);
        var dropTreasure = r.ReadInt16();
        var carriedTreasure = r.ReadInt16();
        r.Seek(0xB0);
        var model = r.ReadInt16();
        var overlays = FixedRecordFile.ReadInt16s(r, OverlayCount);
        var equipment = new MonsterEquipment[EquipmentCount];
        for (var i = 0; i < equipment.Length; i++)
        {
            equipment[i] = new MonsterEquipment(r.ReadByte(), r.ReadByte(), r.ReadInt16());
        }
        var mana = FixedRecordFile.ReadInt16s(r, RealmCount);
        var spells = r.ReadBytes(SpellBookSize);
        var meleePercent = r.ReadByte();
        var spellPercent = r.ReadByte();
        var reserved11A = r.ReadByte();
        var specialAPercent = r.ReadByte();
        var specialBPercent = r.ReadByte();
        var stealPercent = r.ReadByte();
        r.Seek(0x120);
        var reserved120 = r.ReadByte();
        var flyPercent = r.ReadByte();
        r.Seek(0x128);
        var attackDelay = r.ReadInt32();
        var reserved12C = r.ReadInt32();
        var bodyFlags = (MonsterBodyFlags)r.ReadByte();
        var movementFlags = (MonsterMovementFlags)r.ReadByte();
        var specialFlags = (MonsterSpecialFlags)r.ReadByte();
        r.Seek(0x13C);
        var groupSize = FixedRecordFile.ReadDice(r);
        var companionPercent = r.ReadInt16();
        var companionA = r.ReadInt16();
        var companionB = r.ReadInt16();
        var soundRecord = r.ReadInt16();
        return new MonsterRecord
        {
            Id = id,
            RecordBytes = bytes,
            Name = name,
            CreatureClass = creatureClass,
            NpcId = npcId,
            Gender = gender,
            Clan = clan,
            Role = role,
            Alignment = alignment,
            Reserved22 = reserved22,
            Weight = weight,
            Reserved26 = reserved26,
            Speed = speed,
            Abilities = abilities,
            Resistances = resist,
            HitPoints = hitPoints,
            Reserved78 = reserved78,
            Hit = hit,
            Parry = parry,
            Armor = armor,
            KungFu = kungFu,
            BloodType = bloodType,
            NpcAnimationA = npcAnimationA,
            NpcAnimationB = npcAnimationB,
            Shadow = shadow,
            Reach = reach,
            Reserved8C = reserved8C,
            HitSoundVariant = hitSoundVariant,
            SpecialPowerA = specialPowerA,
            SpecialPowerB = specialPowerB,
            SpecialRange = specialRange,
            ModelHeight = modelHeight,
            Experience = experience,
            DropTreasure = dropTreasure,
            CarriedTreasure = carriedTreasure,
            Model = model,
            Overlays = overlays,
            Equipment = equipment,
            Mana = mana,
            Spells = spells,
            MeleePercent = meleePercent,
            SpellPercent = spellPercent,
            Reserved11A = reserved11A,
            SpecialAPercent = specialAPercent,
            SpecialBPercent = specialBPercent,
            StealPercent = stealPercent,
            Reserved120 = reserved120,
            FlyPercent = flyPercent,
            AttackDelay = attackDelay,
            Reserved12C = reserved12C,
            BodyFlags = bodyFlags,
            MovementFlags = movementFlags,
            SpecialFlags = specialFlags,
            GroupSize = groupSize,
            CompanionPercent = companionPercent,
            CompanionA = companionA,
            CompanionB = companionB,
            SoundRecord = soundRecord,
        };
    }
}
