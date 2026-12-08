using WW.Content.Records;

namespace WW.Content.Triggers;

/// <summary>One locked or trapped container of a spoke (D6TRAPnn.DAT).</summary>
// orig: InitSpokeTraps_ (traps.c), SetChestTreasure_ (traps.c), FixTheTrap_ (traps.c)
public sealed record TrapRecord
{
    /// <summary>Trap number (1-based).</summary>
    public required int Id { get; init; }

    /// <summary>All 36 bytes of the record as read; the run-time bytes at +0x16..+0x1B and the last four bytes live only here.</summary>
    public required ReadOnlyMemory<byte> RecordBytes { get; init; }

    /// <summary>Chest or crate object id.</summary>
    public required int ObjectId { get; init; }

    /// <summary>Bit n set allows trap type n (1..13); 0 = untrapped.</summary>
    public required uint AllowedTrapTypes { get; init; }

    /// <summary>The armed trap type, picked from the mask.</summary>
    public required int ArmedTrapType { get; init; }

    /// <summary>0 opened, 1 closed and active, 2 re-armed.</summary>
    public required short LockState { get; init; }

    /// <summary>D6TREAS record spawned when opened.</summary>
    public required short Treasure { get; init; }

    /// <summary>Lock and trap difficulty for skill checks (medium confidence).</summary>
    public required short Difficulty { get; init; }

    /// <summary>Attempt counter (run-time; medium confidence).</summary>
    public required short AttemptsRuntime { get; init; }

    /// <summary>Trap effect level.</summary>
    public required byte Power { get; init; }

    /// <summary>Non-zero: no random success when picking (medium confidence).</summary>
    public required byte NoRandomSuccess { get; init; }

    /// <summary>Chance in percent that the trap is removed at reset.</summary>
    public required byte ResetPercent { get; init; }

    /// <summary>Chance in percent of a chest monster.</summary>
    public required byte MonsterPercent { get; init; }

    /// <summary>D6MONS record of the chest monster.</summary>
    public required short MonsterRecord { get; init; }
}

/// <summary>Reader for D6TRAPnn.DAT (record size 0x24 = 36 bytes, at most 255 traps).</summary>
// orig: InitSpokeTraps_ (traps.c)
public static class TrapTable
{
    private const int RecordSize = 0x24;

    /// <summary>Parses one spoke's trap file.</summary>
    public static RecordTable<TrapRecord> Parse(ReadOnlyMemory<byte> file) =>
        FixedRecordFile.Parse(file, RecordSize, "D6TRAP.DAT", Decode);

    private static TrapRecord Decode(int id, ReadOnlyMemory<byte> bytes)
    {
        var r = new ByteReader(bytes, $"D6TRAP.DAT record {id}");
        var objectId = r.ReadInt32();
        var allowed = r.ReadUInt32();
        var armed = r.ReadInt32();
        var lockState = r.ReadInt16();
        var treasure = r.ReadInt16();
        var difficulty = r.ReadInt16();
        var attempts = r.ReadInt16();
        var power = r.ReadByte();
        var noSuccess = r.ReadByte();
        r.Seek(0x1C); // +0x16..+0x1B: run-time bytes, zeroed on reset
        return new TrapRecord
        {
            Id = id,
            RecordBytes = bytes,
            ObjectId = objectId,
            AllowedTrapTypes = allowed,
            ArmedTrapType = armed,
            LockState = lockState,
            Treasure = treasure,
            Difficulty = difficulty,
            AttemptsRuntime = attempts,
            Power = power,
            NoRandomSuccess = noSuccess,
            ResetPercent = r.ReadByte(),
            MonsterPercent = r.ReadByte(),
            MonsterRecord = r.ReadInt16(),
        };
    }
}
