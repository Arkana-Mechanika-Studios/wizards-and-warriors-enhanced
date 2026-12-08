using System.Text;
using WW.HostApi;
using WW.Runner;

namespace WW.Recording;

/// <summary>What one tape entry is.</summary>
// new: not in the original; the tape's entry kinds
public enum TapeKind : byte
{
    /// <summary>A value the host's clock gave (the seeds of a walk's start).</summary>
    Clock = 1,

    /// <summary>The time of day the player's folder gave (the date a save carries), in ticks.</summary>
    Now = 2,

    /// <summary>A walk begins: where from, with which settings.</summary>
    WalkStart = 3,

    /// <summary>One frame's input.</summary>
    Frame = 4,

    /// <summary>A host action between two frames (settings applied, the options book closed, the save screen opened, the walk ended).</summary>
    Note = 5,

    /// <summary>The frames played so far in the walk and the hash of all their outputs: a replay compares here.</summary>
    Checkpoint = 6,
}

/// <summary>One entry of the tape, read back.</summary>
// new: not in the original; a tape entry
public abstract record TapeEntry;

/// <summary>A clock value.</summary>
/// <param name="Value">What the host's clock gave.</param>
// new: not in the original; a tape entry
public sealed record ClockEntry(uint Value) : TapeEntry;

/// <summary>The player's folder's time of day.</summary>
/// <param name="Ticks">The date and time in ticks.</param>
// new: not in the original; a tape entry
public sealed record NowEntry(long Ticks) : TapeEntry;

/// <summary>A walk begins.</summary>
/// <param name="Save">The recording's file holding the save it began from, or empty when it began elsewhere (new-game screens: not replayable).</param>
/// <param name="Settings">The recording's file holding the settings the walk was made with.</param>
/// <param name="ShowsLoading">The game shows its loading screens (the window's walk does).</param>
// new: not in the original; a tape entry
public sealed record WalkStartEntry(string Save, string Settings, bool ShowsLoading) : TapeEntry;

/// <summary>A frame's input.</summary>
/// <param name="Input">What the host gave the game.</param>
// new: not in the original; a tape entry
public sealed record FrameEntry(FrameInput Input) : TapeEntry;

/// <summary>A host action between two frames.</summary>
/// <param name="Text">Its kind, then its argument (see <see cref="SessionRecorder"/>).</param>
// new: not in the original; a tape entry
public sealed record NoteEntry(string Text) : TapeEntry;

/// <summary>A point the replay compares at.</summary>
/// <param name="Frames">The walk's frames played.</param>
/// <param name="Hash">The combined hash of their outputs (<see cref="FrameHasher"/>).</param>
// new: not in the original; a tape entry
public sealed record CheckpointEntry(long Frames, ulong Hash) : TapeEntry;

/// <summary>
/// Writes entries to a <see cref="TapeWriter"/>: a frame as what changed since the one before (a held key or a still mouse costs a few bytes). Not safe
/// for two threads at once; <see cref="SessionRecorder"/> holds the lock.
/// </summary>
// new: not in the original; the tape's writer
internal sealed class TapeEntryWriter
{
    private readonly TapeWriter _tape;
    private readonly MemoryStream _buffer = new();
    private readonly BinaryWriter _out;
    private FrameInput _previous = TapeFrames.Start;
    private byte[] _previousTyped = [];

    public TapeEntryWriter(TapeWriter tape)
    {
        _tape = tape;
        _out = new BinaryWriter(_buffer, Encoding.UTF8, leaveOpen: true);
    }

    public void Clock(uint value) => Entry(TapeKind.Clock, w => w.Write(value));

    public void Now(long ticks) => Entry(TapeKind.Now, w => w.Write(ticks));

    public void WalkStart(WalkStartEntry start)
    {
        (_previous, _previousTyped) = (TapeFrames.Start, []);
        Entry(TapeKind.WalkStart, w =>
        {
            w.Write(start.Save);
            w.Write(start.Settings);
            w.Write(start.ShowsLoading);
        });
    }

    public void Note(string text) => Entry(TapeKind.Note, w => w.Write(text));

    public void Checkpoint(long frames, ulong hash) => Entry(TapeKind.Checkpoint, w =>
    {
        w.Write(frames);
        w.Write(hash);
    });

    public void Frame(in FrameInput input)
    {
        var (now, typed) = (input, input.Typed.ToArray());
        var mask = TapeFrames.Differences(_previous, _previousTyped, now, typed);
        Entry(TapeKind.Frame, w => TapeFrames.Write(w, mask, now, typed));
        (_previous, _previousTyped) = (now, typed);
    }

    private void Entry(TapeKind kind, Action<BinaryWriter> payload)
    {
        _buffer.SetLength(0);
        _out.Write((byte)kind);
        payload(_out);
        _out.Flush();
        _tape.Write(_buffer.GetBuffer().AsSpan(0, (int)_buffer.Length));
    }
}

/// <summary>Reads a tape's raw bytes (<see cref="TapeWriter.Unpack"/>) back into entries, in order.</summary>
// new: not in the original; the tape's reader
public static class TapeReader
{
    /// <summary>The entries of a raw tape (a tape cut short in its last entry ends there).</summary>
    public static IEnumerable<TapeEntry> Read(byte[] raw)
    {
        using var reader = new BinaryReader(new MemoryStream(raw), Encoding.UTF8);
        var (previous, previousTyped) = (TapeFrames.Start, (byte[])[]);
        while (reader.BaseStream.Position < reader.BaseStream.Length)
        {
            TapeEntry entry;
            try
            {
                entry = (TapeKind)reader.ReadByte() switch
                {
                    TapeKind.Clock => new ClockEntry(reader.ReadUInt32()),
                    TapeKind.Now => new NowEntry(reader.ReadInt64()),
                    TapeKind.WalkStart => new WalkStartEntry(reader.ReadString(), reader.ReadString(), reader.ReadBoolean()),
                    TapeKind.Note => new NoteEntry(reader.ReadString()),
                    TapeKind.Checkpoint => new CheckpointEntry(reader.ReadInt64(), reader.ReadUInt64()),
                    TapeKind.Frame => new FrameEntry(TapeFrames.Read(reader, previous, previousTyped, out previousTyped)),
                    var other => throw new InvalidDataException($"tape entry kind {(byte)other}"),
                };
            }
            catch (EndOfStreamException)
            {
                yield break;
            }
            if (entry is WalkStartEntry)
            {
                (previous, previousTyped) = (TapeFrames.Start, []);
            }
            else if (entry is FrameEntry frame)
            {
                previous = frame.Input;
            }
            yield return entry;
        }
    }
}

/// <summary>A frame's input as the fields that changed since the frame before.</summary>
// new: not in the original; the frame entry's coding
internal static class TapeFrames
{
    /// <summary>The frame before a walk's first: its number is one before 0, so the first frame's number 0 is "the next".</summary>
    public static readonly FrameInput Start = new(uint.MaxValue, 0, 0, 0, 0, 0);

    [Flags]
    // new: not in the original; the frame entry's changed fields
    private enum Field : ushort
    {
        Frame = 1, Elapsed = 2, Buttons = 4, MouseX = 8, MouseY = 16, Picked = 32, Pointer = 64, Typed = 128, MoveX = 256, MoveY = 512,
        HotKey = 1024, Override = 2048, Source = 4096, Commands = 8192,
    }

    public static ushort Differences(in FrameInput before, byte[] typedBefore, in FrameInput now, byte[] typedNow) => (ushort)(
        Bit(now.FrameNumber != unchecked(before.FrameNumber + 1), Field.Frame) | Bit(now.ElapsedMilliseconds != before.ElapsedMilliseconds, Field.Elapsed)
        | Bit(now.PressedButtons != before.PressedButtons, Field.Buttons) | Bit(now.MouseX != before.MouseX, Field.MouseX)
        | Bit(now.MouseY != before.MouseY, Field.MouseY) | Bit(now.PickedObjectId != before.PickedObjectId, Field.Picked)
        | Bit(now.Pointer != before.Pointer, Field.Pointer) | Bit(!typedNow.AsSpan().SequenceEqual(typedBefore), Field.Typed)
        | Bit(now.MouseMoveX != before.MouseMoveX, Field.MoveX) | Bit(now.MouseMoveY != before.MouseMoveY, Field.MoveY)
        | Bit(now.HotKey != before.HotKey, Field.HotKey) | Bit(now.SafeModeOverride != before.SafeModeOverride, Field.Override)
        | Bit(now.PickSource != before.PickSource, Field.Source) | Bit(now.Commands != before.Commands, Field.Commands));

    private static Field Bit(bool changed, Field field) => changed ? field : 0;

    public static void Write(BinaryWriter w, ushort mask, in FrameInput input, byte[] typed)
    {
        var fields = (Field)mask;
        w.Write(mask);
        if (fields.HasFlag(Field.Frame))
        {
            w.Write(input.FrameNumber);
        }
        if (fields.HasFlag(Field.Elapsed))
        {
            w.Write(input.ElapsedMilliseconds);
        }
        if (fields.HasFlag(Field.Buttons))
        {
            w.Write(input.PressedButtons);
        }
        if (fields.HasFlag(Field.MouseX))
        {
            w.Write(input.MouseX);
        }
        if (fields.HasFlag(Field.MouseY))
        {
            w.Write(input.MouseY);
        }
        if (fields.HasFlag(Field.Picked))
        {
            w.Write(input.PickedObjectId);
        }
        if (fields.HasFlag(Field.Pointer))
        {
            w.Write((byte)input.Pointer);
        }
        if (fields.HasFlag(Field.Typed))
        {
            w.Write((byte)typed.Length);
            w.Write(typed);
        }
        if (fields.HasFlag(Field.MoveX))
        {
            w.Write(input.MouseMoveX);
        }
        if (fields.HasFlag(Field.MoveY))
        {
            w.Write(input.MouseMoveY);
        }
        if (fields.HasFlag(Field.HotKey))
        {
            w.Write((byte)input.HotKey);
        }
        if (fields.HasFlag(Field.Override))
        {
            w.Write(input.SafeModeOverride);
        }
        if (fields.HasFlag(Field.Source))
        {
            w.Write((byte)input.PickSource);
        }
        if (fields.HasFlag(Field.Commands))
        {
            w.Write((byte)input.Commands);
        }
    }

    public static FrameInput Read(BinaryReader r, in FrameInput before, byte[] typedBefore, out byte[] typed)
    {
        var fields = (Field)r.ReadUInt16();
        typed = typedBefore;
        // the fields are read in the order Write wrote them
        var frame = fields.HasFlag(Field.Frame) ? r.ReadUInt32() : unchecked(before.FrameNumber + 1);
        var elapsed = fields.HasFlag(Field.Elapsed) ? r.ReadUInt32() : before.ElapsedMilliseconds;
        var buttons = fields.HasFlag(Field.Buttons) ? r.ReadUInt16() : before.PressedButtons;
        var x = fields.HasFlag(Field.MouseX) ? r.ReadInt16() : before.MouseX;
        var y = fields.HasFlag(Field.MouseY) ? r.ReadInt16() : before.MouseY;
        var picked = fields.HasFlag(Field.Picked) ? r.ReadInt32() : before.PickedObjectId;
        var pointer = fields.HasFlag(Field.Pointer) ? (PointerButtons)r.ReadByte() : before.Pointer;
        if (fields.HasFlag(Field.Typed))
        {
            typed = r.ReadBytes(r.ReadByte());
        }
        var moveX = fields.HasFlag(Field.MoveX) ? r.ReadInt16() : before.MouseMoveX;
        var moveY = fields.HasFlag(Field.MoveY) ? r.ReadInt16() : before.MouseMoveY;
        var hot = fields.HasFlag(Field.HotKey) ? (WalkHotKey)r.ReadByte() : before.HotKey;
        var safe = fields.HasFlag(Field.Override) ? r.ReadBoolean() : before.SafeModeOverride;
        var source = fields.HasFlag(Field.Source) ? (PickSource)r.ReadByte() : before.PickSource;
        var commands = fields.HasFlag(Field.Commands) ? (WalkCommands)r.ReadByte() : before.Commands;   // a tape written before the field has none
        return new FrameInput(frame, elapsed, buttons, x, y, picked)
        {
            Pointer = pointer, Typed = TypedKeys.Of(new string([.. typed.Select(b => (char)b)])), MouseMoveX = moveX, MouseMoveY = moveY, HotKey = hot,
            SafeModeOverride = safe, PickSource = source, Commands = commands,
        };
    }
}
