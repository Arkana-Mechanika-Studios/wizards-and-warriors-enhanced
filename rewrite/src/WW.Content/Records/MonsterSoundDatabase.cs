namespace WW.Content.Records;

/// <summary>One sound slot of a monster (alert, idle growl, wound, death, attack, attack-animation sounds).</summary>
/// <param name="Count">How many of <see cref="Sounds"/> are in use (0..3); one is picked at random.</param>
/// <param name="Reserved">Second byte of the slot (25 or 100 on some records; never read; UNCERTAIN).</param>
/// <param name="RuntimeTimer">Timer the game writes at run time; stale value in the file.</param>
/// <param name="Sounds">Three MONSOUND.DAT ids.</param>
// orig: MonRec_Load_ (monster.c), GetMonSound_ (combat.c)
public sealed record MonsterSoundSlot(byte Count, byte Reserved, short RuntimeTimer, IReadOnlyList<short> Sounds);

/// <summary>One monster sound record from D6MONSND.DAT (184 bytes).</summary>
// orig: MonRec_Load_ (monster.c), GetMonSound_ (combat.c)
public sealed record MonsterSoundRecord
{
    /// <summary>Record number (1-based), referenced by a monster's sound record field; normally equals its model.</summary>
    public required int Id { get; init; }

    /// <summary>All 184 bytes of the record as read.</summary>
    public required ReadOnlyMemory<byte> RecordBytes { get; init; }

    /// <summary>Model number (editor label, equals the record number).</summary>
    public required uint ModelNumber { get; init; }

    /// <summary>Model file name (editor label, such as SKELETON.MDL).</summary>
    public required string Label { get; init; }

    /// <summary>The sixteen sound slots.</summary>
    public required IReadOnlyList<MonsterSoundSlot> Slots { get; init; }
}

/// <summary>Reader for D6MONSND.DAT.</summary>
// orig: MonRec_Load_ (monster.c)
public static class MonsterSoundDatabase
{
    private const int RecordSize = 0xB8;
    private const int LabelSize = 20;
    private const int SlotCount = 16;
    private const int SoundsPerSlot = 3;

    /// <summary>Parses the whole file; a size that does not match the declared count raises <see cref="ContentFormatException"/>.</summary>
    public static RecordTable<MonsterSoundRecord> Parse(ReadOnlyMemory<byte> file) =>
        FixedRecordFile.Parse(file, RecordSize, "D6MONSND.DAT", Decode);

    private static MonsterSoundRecord Decode(int id, ReadOnlyMemory<byte> bytes)
    {
        var r = new ByteReader(bytes, $"D6MONSND.DAT record {id}");
        var model = r.ReadUInt32();
        var label = r.ReadFixedString(LabelSize);
        var slots = new MonsterSoundSlot[SlotCount];
        for (var i = 0; i < slots.Length; i++)
        {
            slots[i] = new MonsterSoundSlot(r.ReadByte(), r.ReadByte(), r.ReadInt16(), FixedRecordFile.ReadInt16s(r, SoundsPerSlot));
        }
        return new MonsterSoundRecord { Id = id, RecordBytes = bytes, ModelNumber = model, Label = label, Slots = slots };
    }
}
