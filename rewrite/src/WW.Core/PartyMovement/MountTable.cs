using WW.Core.Creatures;

namespace WW.Core.PartyMovement;

/// <summary>One mount's record (<c>gPCMount</c>, 18 bytes): the mount, its seats and who sits in each.</summary>
// orig: _gPCMount (pcmounts.c); PCMOUNT: the mount +0, its seats +2, three bytes +3 to +5, six riders +6
public sealed class MountRecord
{
    /// <summary>The mount's creature slot (+0), -1 a free record.</summary>
    public short Monster = -1;

    /// <summary>Its seats (+2): 1, or 6 for a mount body (death state 2).</summary>
    public byte Seats;

    /// <summary>The byte at +3 (meaning UNCERTAIN; set to 0 with a new mount).</summary>
    public byte Byte3;

    /// <summary>The riders turn the mount's way (+4; set to 0 with a new mount).</summary>
    public byte FollowTurns;

    /// <summary>The byte at +5 (meaning UNCERTAIN; never written by pcmounts.c).</summary>
    public byte Byte5;

    /// <summary>The rider in each seat (+6), -1 none.</summary>
    public short[] Riders { get; } = [-1, -1, -1, -1, -1, -1];

    /// <summary>Takes every field of <paramref name="other"/> (a record a save or a segment holds).</summary>
    public void Take(MountRecord other)
    {
        (Monster, Seats, Byte3, FollowTurns, Byte5) = (other.Monster, other.Seats, other.Byte3, other.FollowTurns, other.Byte5);
        other.Riders.CopyTo(Riders, 0);
    }
}

/// <summary>
/// The mounts the party rides: 16 records, each a mount and the members in its seats; a member's creature names the mount it rides (+0x274) and a mount's
/// creature names its record (+0x276).
/// </summary>
// orig: InitPCMounts_, FindMountIndex_, AddPCToMount_, RemovePCFromMount_ (pcmounts.c)
// tests: WW.FunctionTests RidingAdapters
public sealed class MountTable
{
    /// <summary>How many mounts can be ridden at once.</summary>
    public const int Count = 16;

    private const int Seats = 6, NoRecord = -1;

    /// <summary>The records by index.</summary>
    public MountRecord[] Records { get; } = [.. Enumerable.Range(0, Count).Select(_ => new MountRecord())];

    /// <summary>Every record free.</summary>
    // orig: InitPCMounts_ (pcmounts.c)
    public void Init()
    {
        foreach (var r in Records)
        {
            r.Monster = -1;
        }
    }

    // orig: FindMountIndex_ (pcmounts.c)
    private int Free() => Array.FindIndex(Records, r => r.Monster == -1);

    /// <summary>Seats <paramref name="rider"/> on <paramref name="mount"/>; the mount's record, -1 where there is no room.</summary>
    // orig: AddPCToMount_ (pcmounts.c)
    // C: the record word is read unsigned (m), so only -1 stands for none
    public int Add(CreatureTable table, int rider, int mount)
    {
        var m = (int)table[mount].Mount;
        if (m == NoRecord)
        {
            m = Free();
            if (m == NoRecord)
            {
                table[rider].Riding = -1;
                return -1;
            }
            table[rider].Riding = (short)mount;
            table[mount].Mount = (short)m;
            var r = Records[m];
            (r.Byte3, r.FollowTurns, r.Monster) = (0, 0, (short)mount);
            r.Seats = (byte)(table[mount].DeathState == DeathStates.Mount ? Seats : 1);
            Array.Fill(r.Riders, (short)-1);
            r.Riders[0] = (short)rider;
            return m;
        }
        var record = Records[m];
        for (var k = 0; k < record.Seats; k++)
        {
            if (record.Riders[k] == -1)
            {
                table[rider].Riding = (short)mount;
                record.Riders[k] = (short)rider;
                return m;
            }
        }
        table[rider].Riding = -1;
        return -1;
    }

    /// <summary>Takes <paramref name="rider"/> off <paramref name="mount"/>; the record is freed once nobody sits on it. False where the mount has no record (the original's debug line).</summary>
    // orig: RemovePCFromMount_ (pcmounts.c)
    public bool Remove(CreatureTable table, int rider, int mount)
    {
        table[rider].Riding = -1;
        var m = table[mount].Mount;
        if (m == NoRecord)
        {
            return false;
        }
        var record = Records[m];
        var empty = true;
        for (var k = 0; k < record.Seats; k++)
        {
            if (record.Riders[k] == rider)
            {
                record.Riders[k] = -1;
            }
            else if (record.Riders[k] != -1)
            {
                empty = false;
            }
        }
        if (empty)
        {
            record.Monster = -1;
            table[mount].Mount = -1;
        }
        return true;
    }
}
