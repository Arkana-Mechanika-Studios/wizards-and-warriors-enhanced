using System.Buffers.Binary;
using WW.Core;
using WW.Core.Fight;

namespace WW.Content.Saves;

/// <summary>
/// The world data (<c>D6WORLD.DAT</c>, 5,416 bytes): the clock, the NPCs' stop time, status (160 words) and mind bits (160 dwords), the world
/// states (4,096 bytes) and the portals. The state block of a save repeats them in the same order after the party's globals.
/// </summary>
// orig: SaveWorldGameData_, LoadWorldGameData_ (segwrite.c); their fwrite and fread order
// tests: SaveFileTests, WorkingFilesTests
public static class WorldData
{
    /// <summary>The file's size, and the parts' places in it.</summary>
    public const int Bytes = 4 + 4 + NpcStatusBytes + MindWords * 4 + StateBytes + PortalBytes;

    /// <summary>The NPC status words' and the mind bits' places, the world states' place and size, the portals' size.</summary>
    public const int NpcStatusAt = 8, NpcStatusBytes = 320, MindBitsAt = NpcStatusAt + NpcStatusBytes, MindWords = 160, StatesAt = MindBitsAt + MindWords * 4,
        StateBytes = 4096, PortalsAt = StatesAt + StateBytes, PortalBytes = 64 + 192 + 24 + 72;

    private const int NewWorldNpc = 2;

    /// <summary>A new world's data: the clock 0, every array 0 but the status of NPC 2, which is 2.</summary>
    // orig: LoadWorldGameData_ (segwrite.c); without the file SetWorldTime_(0), memset of each array, gNpcStatus[2] = 2, and the file written
    public static byte[] New()
    {
        var world = new byte[Bytes];
        BinaryPrimitives.WriteInt16LittleEndian(world.AsSpan(NpcStatusAt + NewWorldNpc * sizeof(short)), NewWorldNpc);
        return world;
    }

    /// <summary>The clock in seconds (<c>gWorldClockTime</c>).</summary>
    public static uint Clock(ReadOnlySpan<byte> world) => BinaryPrimitives.ReadUInt32LittleEndian(world);

    // the portals' parts in the file, in the order SaveWorldGameData_ writes them: the flags, the bases, the home returns, the homes
    private const int PortalLevels = 16, PortalMembers = 6, PlaceBytes = 12;
    private const int FlagsAt = 0, BasesAt = FlagsAt + PortalLevels * sizeof(int), HomeReturnsAt = BasesAt + PortalLevels * PlaceBytes, HomesAt = HomeReturnsAt + PortalMembers * sizeof(int);

    /// <summary>The portals (<c>gPortalFlag</c>, <c>gPortalBase</c>, <c>gPortalHRet</c>, <c>gPortalHome</c>) of a world data starting at <paramref name="at"/>.</summary>
    // orig: LoadWorldGameData_ (segwrite.c); the fread order
    public static PortalState Portals(ReadOnlySpan<byte> bytes, int at = 0) => PortalsIn(bytes[(at + PortalsAt)..]);

    /// <summary>The portals from their own <see cref="PortalBytes"/> bytes.</summary>
    public static PortalState PortalsIn(ReadOnlySpan<byte> portals)
    {
        var data = portals.ToArray();
        return new PortalState(
            [.. Enumerable.Range(0, PortalLevels).Select(i => BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(FlagsAt + i * sizeof(int))))],
            [.. Enumerable.Range(0, PortalLevels).Select(i => Place(data.AsSpan(BasesAt + i * PlaceBytes)))],
            [.. Enumerable.Range(0, PortalMembers).Select(i => BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(HomeReturnsAt + i * sizeof(int))))],
            [.. Enumerable.Range(0, PortalMembers).Select(i => Place(data.AsSpan(HomesAt + i * PlaceBytes)))]);
    }

    private static Vec3 Place(ReadOnlySpan<byte> bytes) => new(BinaryPrimitives.ReadSingleLittleEndian(bytes), BinaryPrimitives.ReadSingleLittleEndian(bytes[4..]), BinaryPrimitives.ReadSingleLittleEndian(bytes[8..]));

    private static void PutPlace(Span<byte> bytes, Vec3 place)
    {
        BinaryPrimitives.WriteSingleLittleEndian(bytes, place.X);
        BinaryPrimitives.WriteSingleLittleEndian(bytes[4..], place.Y);
        BinaryPrimitives.WriteSingleLittleEndian(bytes[8..], place.Z);
    }

    /// <summary>The world states (<c>WState</c>).</summary>
    public static byte[] States(ReadOnlySpan<byte> world) => world.Slice(StatesAt, StateBytes).ToArray();

    /// <summary>The NPCs' status words (<c>gNpcStatus</c>, 160): an NPC's death state once it died (the scripts' NPCTIMER and NPCSTATE read them).</summary>
    // orig: LoadWorldGameData_ (segwrite.c); fread(gNpcStatus, 320) after gNpcStopTime
    public static short[] NpcStatus(ReadOnlySpan<byte> world, int at = 0)
    {
        var status = new short[NpcStatusBytes / sizeof(short)];
        for (var i = 0; i < status.Length; i++)
        {
            status[i] = BinaryPrimitives.ReadInt16LittleEndian(world[(at + NpcStatusAt + i * sizeof(short))..]);
        }
        return status;
    }

    /// <summary>The NPCs' mind bits (<c>gNpcMBits</c>).</summary>
    public static uint[] MindBits(ReadOnlySpan<byte> world)
    {
        var bits = new uint[MindWords];
        for (var i = 0; i < MindWords; i++)
        {
            bits[i] = BinaryPrimitives.ReadUInt32LittleEndian(world[(MindBitsAt + i * sizeof(uint))..]);
        }
        return bits;
    }

    /// <summary>
    /// The world as the walk holds it written over a world data's bytes at <paramref name="at"/> (the file, or a save's state block where it repeats it): the
    /// clock, the mind bits where given, the world states where given whole, the portals, the stop time and the NPCs' status where given; the rest kept.
    /// </summary>
    // orig: SaveWorldGameData_ (segwrite.c); the walk holds gWorldClockTime, gNpcMBits, WState, the portals and, where given, gNpcStopTime and
    // gNpcStatus (fwrite(gNpcStatus, 320) after the stop time)
    public static void Write(byte[] bytes, int at, uint clock, IReadOnlyList<uint>? mindBits, IReadOnlyList<byte>? states, PortalState? portals = null, int? stopTime = null,
        IReadOnlyList<short>? npcStatus = null)
    {
        for (var i = 0; npcStatus is not null && i < npcStatus.Count && i < NpcStatusBytes / sizeof(short); i++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(at + NpcStatusAt + i * sizeof(short)), npcStatus[i]);
        }
        if (stopTime is { } stop)
        {
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at + sizeof(uint)), stop);
        }
        if (portals is not null)
        {
            var target = bytes.AsSpan(at + PortalsAt);
            for (var i = 0; i < PortalLevels; i++)
            {
                BinaryPrimitives.WriteInt32LittleEndian(target[(FlagsAt + i * sizeof(int))..], portals.Flag[i]);
                PutPlace(target[(BasesAt + i * PlaceBytes)..], portals.Base[i]);
            }
            for (var i = 0; i < PortalMembers; i++)
            {
                BinaryPrimitives.WriteInt32LittleEndian(target[(HomeReturnsAt + i * sizeof(int))..], portals.HomeReturn[i]);
                PutPlace(target[(HomesAt + i * PlaceBytes)..], portals.Home[i]);
            }
        }
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(at), clock);
        for (var i = 0; mindBits is not null && i < mindBits.Count && i < MindWords; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(at + MindBitsAt + i * sizeof(uint)), mindBits[i]);
        }
        if (states is { Count: StateBytes })
        {
            states.ToArray().CopyTo(bytes, at + StatesAt);
        }
    }
}
