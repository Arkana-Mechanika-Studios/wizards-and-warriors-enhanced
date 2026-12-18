using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using WW.Core.Characters;
using WW.Core.Screens;

namespace WW.Content.Saves;

/// <summary>
/// The roster file (<c>ROSTER.DAT</c>) as the original's: a header of fifteen places and fifteen values, then each slot's record of 10,232 bytes
/// at 120 + 10,232 n. Kept in memory and handed whole to its writer (if any: the host's file) after every change, as the original writes at once. A record
/// read keeps the bytes it came from, so that one written back changes only what the member models.
/// </summary>
// orig: OpenRoster_, LoadRoster_, LoadPC_, SavePC_, SaveRosterHead_, DeletePCFromRoster_
// (pccreate.c); as the original behaves: a missing file is a zero header
public sealed class RosterFile : IRoster
{
    private readonly Action<byte[]>? _written;
    private readonly byte[][] _records = new byte[RosterRules.Slots][];
    private readonly ConditionalWeakTable<PartyMember, byte[]> _readFrom = [];

    /// <summary>A complete file has a header, whole records and a record for each occupied slot.</summary>
    public static bool IsComplete(ReadOnlySpan<byte> file)
    {
        var dataBytes = file.Length - RosterRules.HeaderBytes;
        if (dataBytes < 0 || dataBytes % RosterRules.RecordBytes != 0 || dataBytes / RosterRules.RecordBytes > RosterRules.Slots)
        {
            return false;
        }
        for (var slot = 0; slot < RosterRules.Slots; slot++)
        {
            var place = BinaryPrimitives.ReadInt32LittleEndian(file[(slot * sizeof(int))..]);
            if (place != 0 && (place != RosterRules.PlaceOf(slot) || place + RosterRules.RecordBytes > file.Length))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>Check an existing file before the in-memory reader can fill missing records with zeros.</summary>
    public static void RequireComplete(ReadOnlySpan<byte> file)
    {
        if (!IsComplete(file))
        {
            throw new InvalidDataException("ROSTER.DAT is incomplete or invalid.");
        }
    }

    /// <summary>A roster from a file's bytes (none: an empty roster), its whole bytes handed to <paramref name="written"/> after each change (none: in memory only).</summary>
    public RosterFile(byte[]? file, Action<byte[]>? written = null)
    {
        _written = written;
        _slotsInFile = file is null ? 0 : Math.Clamp((file.Length - RosterRules.HeaderBytes) / RosterRules.RecordBytes, 0, RosterRules.Slots);
        for (var n = 0; n < RosterRules.Slots; n++)
        {
            _records[n] = new byte[RosterRules.RecordBytes];
            if (file is null || file.Length < RosterRules.HeaderBytes)
            {
                continue;
            }
            Places[n] = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(4 * n));
            Values[n] = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(4 * (RosterRules.Slots + n)));
            var at = RosterRules.PlaceOf(n);
            if (file.Length >= at + RosterRules.RecordBytes)
            {
                file.AsSpan(at, RosterRules.RecordBytes).CopyTo(_records[n]);
            }
        }
    }

    /// <summary>The roster becomes a file's (a save's archive's), handed to the writer as the original's file is overwritten.</summary>
    // orig: RestoreArchive_ (segwrite.c); its ROSTER.DAT block written over the file
    public void Restore(byte[] file)
    {
        var restored = new RosterFile(file);
        restored.Places.CopyTo(Places, 0);
        restored.Values.CopyTo(Values, 0);
        for (var n = 0; n < RosterRules.Slots; n++)
        {
            _records[n] = restored._records[n];
        }
        _slotsInFile = restored._slotsInFile;
        WriteHeader();
    }

    /// <inheritdoc/>
    public int[] Places { get; } = new int[RosterRules.Slots];

    /// <inheritdoc/>
    public int[] Values { get; } = new int[RosterRules.Slots];

    /// <inheritdoc/>
    public PartyMember Read(int slot)
    {
        var bytes = (byte[])_records[slot].Clone();
        var member = MemberRecordBytes.Read(bytes);
        _readFrom.AddOrUpdate(member, bytes);
        return member;
    }

    /// <inheritdoc/>
    public void Write(int slot, PartyMember member, int value)
    {
        Places[slot] = RosterRules.PlaceOf(slot);
        _records[slot] = RecordOf(member);
        _slotsInFile = Math.Max(_slotsInFile, slot + 1);
        Values[slot] = value;
        WriteHeader();
    }

    /// <inheritdoc/>
    public void WriteRecord(int slot, PartyMember member)
    {
        _records[slot] = RecordOf(member);
        _slotsInFile = Math.Max(_slotsInFile, slot + 1);
        WriteHeader();
    }

    /// <summary>A slot's record bytes changed in place by <paramref name="edit"/> (fields no member models), then the file handed to its writer.</summary>
    public void EditRecord(int slot, Action<byte[]> edit)
    {
        edit(_records[slot]);
        WriteHeader();
    }

    /// <summary>
    /// A member from a whole record that is not the roster's (the world's copy of a member): the record kept, so that the member written to a slot
    /// changes only what it models.
    /// </summary>
    /// <exception cref="ArgumentException">The record is not 10,232 bytes.</exception>
    public PartyMember Adopt(byte[] record)
    {
        var bytes = (byte[])record.Clone();
        var member = MemberRecordBytes.Read(bytes);
        _readFrom.AddOrUpdate(member, bytes);
        return member;
    }

    /// <inheritdoc/>
    public void WriteHeader()
    {
        _written?.Invoke(Bytes());
    }

    /// <summary>A member's record: the bytes it was read from, with what it models written over them (zeros for a member never read).</summary>
    public byte[] RecordOf(PartyMember member)
    {
        var bytes = _readFrom.TryGetValue(member, out var from) ? (byte[])from.Clone() : new byte[RosterRules.RecordBytes];
        MemberRecordBytes.Write(member, bytes);
        return bytes;
    }

    // the slots the file holds records for (a slot struck off keeps its bytes: DeletePCFromRoster_ zeroes only the header)
    private int _slotsInFile;

    /// <summary>The whole file: the header, then every slot's record up to the last the file has ever held (in use or struck off).</summary>
    public byte[] Bytes()
    {
        var last = Math.Max(Array.FindLastIndex(Places, p => p != 0), _slotsInFile - 1);
        var file = new byte[RosterRules.PlaceOf(last + 1)];
        for (var n = 0; n < RosterRules.Slots; n++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(4 * n), Places[n]);
            BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(4 * (RosterRules.Slots + n)), Values[n]);
        }
        for (var n = 0; n <= last; n++)
        {
            _records[n].CopyTo(file, RosterRules.PlaceOf(n));
        }
        return file;
    }
}
