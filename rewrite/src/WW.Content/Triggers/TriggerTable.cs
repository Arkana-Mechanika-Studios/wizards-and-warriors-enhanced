using WW.Content.Records;

namespace WW.Content.Triggers;

/// <summary>When a state-watching trigger fires.</summary>
// orig: CheckStates_ (events.c)
public enum TriggerMode : byte
{
    /// <summary>Fires on any change of the watched world state (for bound areas: fires every time).</summary>
    OnAnyChange = 0,
    /// <summary>Fires when the state becomes non-zero (for bound areas: once per party member).</summary>
    OnSet = 1,
    /// <summary>Fires when the state becomes zero.</summary>
    OnClear = 2,
}

/// <summary>One trigger of a spoke (D6TRIGnn.DAT): a named event routine with its parameter values.</summary>
// orig: LoadTriggerData_ (events.c), CheckStates_ (events.c)
public sealed record TriggerRecord
{
    /// <summary>Trigger number (1-based), as used by bound areas, specials and switches.</summary>
    public required int Id { get; init; }

    /// <summary>All 184 bytes of the record as read; includes the runtime fields the game overwrites at load.</summary>
    public required ReadOnlyMemory<byte> RecordBytes { get; init; }

    /// <summary>Name of the event routine in EVENTS.DCL, such as "@TEXTMSG" (compared case-insensitively).</summary>
    public required string EventName { get; init; }

    /// <summary>World-state index this trigger watches.</summary>
    public required short State { get; init; }

    /// <summary>0/1; 0x3F is the per-party-member bit mask mode.</summary>
    public required byte Enabled { get; init; }

    /// <summary>Last state value seen.</summary>
    public required byte LastState { get; init; }

    /// <summary>1 = clear <see cref="Enabled"/> after firing, 2 = once per party member.</summary>
    public required byte OneShot { get; init; }

    /// <summary>When a state trigger fires.</summary>
    public required TriggerMode Mode { get; init; }

    /// <summary>The 30 event parameters; bytecode operand n reads parameter n.</summary>
    public required IReadOnlyList<int> Parameters { get; init; }
}

/// <summary>Reader for D6TRIGnn.DAT (record size 0xB8 = 184 bytes, at most 511 triggers).</summary>
// orig: LoadTriggerData_ (events.c)
public static class TriggerTable
{
    private const int RecordSize = 0xB8;
    private const int EventNameSize = 40;
    private const int ParameterCount = 30;

    /// <summary>Parses one spoke's trigger file.</summary>
    public static RecordTable<TriggerRecord> Parse(ReadOnlyMemory<byte> file) =>
        FixedRecordFile.Parse(file, RecordSize, "D6TRIG.DAT", Decode);

    private static TriggerRecord Decode(int id, ReadOnlyMemory<byte> bytes)
    {
        var r = new ByteReader(bytes, $"D6TRIG.DAT record {id}");
        var name = r.ReadFixedString(EventNameSize);
        r.Seek(0x2E); // +0x28 code pointer, +0x2C event index: overwritten at load
        var state = r.ReadInt16();
        var enabled = r.ReadByte();
        var lastState = r.ReadByte();
        var oneShot = r.ReadByte();
        r.Skip(1); // +0x33 parameter count: overwritten from the declaration at load
        var mode = (TriggerMode)r.ReadByte();
        r.Seek(0x38);
        return new TriggerRecord
        {
            Id = id,
            RecordBytes = bytes,
            EventName = name,
            State = state,
            Enabled = enabled,
            LastState = lastState,
            OneShot = oneShot,
            Mode = mode,
            Parameters = FixedRecordFile.ReadInt32s(r, ParameterCount),
        };
    }
}
