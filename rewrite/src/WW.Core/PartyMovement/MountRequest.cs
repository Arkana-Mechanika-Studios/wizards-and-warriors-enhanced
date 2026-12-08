using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.PartyMovement;

/// <summary>What getting on or off a mount calls out of the riding rules.</summary>
// new: the seams of OpMount_ (combat.c)
public interface IMountRequestSeams
{
    /// <summary>The rider gets off its mount; its walk ends.</summary>
    // orig: DismountRider_ (combat.c) seam; with the rider, the mount, 1 and 0 (C# KillBookkeeping.Dismount)
    void Dismount(int rider, int mount);

    /// <summary>The rider takes a seat on the mount: the seat, -1 when there is none.</summary>
    // orig: AddPCToMount_ (pcmounts.c) seam
    int AddToMount(int rider, int mount);

    /// <summary>The rider is fitted to its mount.</summary>
    // orig: MountRiderAdjust_ (combat.c) seam
    void AdjustRider(int rider, int mount);

    /// <summary>The rider's walk ends.</summary>
    // orig: EndWalk_ (monster.c) seam
    void EndWalk(int creature);

    /// <summary>A sound at the mount (type 1).</summary>
    // orig: NetMsg_SFX_Ex_ (network.c) seam; with the sound, 1, the mount and no offset
    void Sound(int sound, int mount);

    /// <summary>The rider says one of its lines, with a text for its <c>%s</c>.</summary>
    // orig: NetMsg_PCTALK_ (network.c) seam
    void Talk(int member, int line, string text);

    /// <summary>A creature's name.</summary>
    // orig: MyName_ (combat.c) seam
    string Name(int creature);
}

/// <summary>
/// A member's request to ride the creature it reached (a horse, a ship, a raft): it gets on, or off when it rides that one already, and says so; a full mount
/// or another one already ridden gets its refusal.
/// </summary>
// orig: OpMount_ (combat.c); as the original behaves
// orig: NetMsg_MOUNT_, ProcMsgMOUNT_ (network.c); single play: the request's lock and panel words around OpMount_
// C: NetMsg_DOMOUNT_ is the network's only (it returns at once in single play); OpMount_'s NetMsg_COMBMSG_ at its end is never reached (its flag byte stays 0)
public static class MountRequest
{
    // the riders' lines (spokestr): got off a horse, a saddled mount, a vessel; got on; a full mount; riding another one already
    private const int OffLine = 10, OffSaddledLine = 15, OffVesselLine = 17, OnLine = 9, OnSaddledLine = 14, OnVesselLine = 16, FullLine = 23, RidingLine = 31;
    // the sounds: a saddled mount's, a vessel's, a horse's
    private const int SaddledSound = 0x24E, VesselSound = 0x2B8, HorseSound = 0x2A4;
    private const byte AnimalMount = 0x02, Ship = 0x40, Raft = 0x01;
    private const short NotRiding = -1, NoSeat = -1;

    /// <summary>Member <paramref name="rider"/> gets on creature <paramref name="mount"/>, or off it when it rides it already.</summary>
    // orig: OpMount_ (combat.c); as the original behaves
    public static void Request(CreatureTable table, IMountRequestSeams seams, int rider, int mount)
    {
        var m = table[mount];
        if (m.InUse == 0 || m.Type is not { } type || ((type.KindFlags & (AnimalMount | Ship)) == 0 && (type.KindFlags2 & Raft) == 0))
        {
            return;
        }
        var riding = table[rider].Riding;
        if (riding == mount)
        {
            seams.Dismount(rider, mount);
            if (table[rider].Riding != NotRiding)
            {
                return;
            }
            var off = m.DeathState == DeathStates.Mount ? OffSaddledLine : OffLine;
            seams.Talk(rider, Vessel(type) ? OffVesselLine : off, string.Empty);
            return;
        }
        if (riding != NotRiding)
        {
            seams.Talk(rider, RidingLine, seams.Name(mount));
            return;
        }
        if (seams.AddToMount(rider, mount) == NoSeat)
        {
            seams.Talk(rider, FullLine, seams.Name(mount));
            return;
        }
        seams.AdjustRider(rider, mount);
        seams.EndWalk(rider);
        var line = OnLine;
        if (m.DeathState == DeathStates.Mount)
        {
            seams.Sound(SaddledSound, mount);
            line = OnSaddledLine;
        }
        if ((type.KindFlags & Ship) != 0)
        {
            seams.Sound(VesselSound, mount);
            line = OnVesselLine;
        }
        if ((type.KindFlags2 & Raft) != 0)
        {
            seams.Sound(VesselSound, mount);
            line = OnVesselLine;
        }
        if (line == OnLine)
        {
            seams.Sound(HorseSound, mount);
        }
        seams.Talk(rider, line, string.Empty);
    }

    // a ship or a raft (+0x131 bit 0x40, +0x132 bit 1)
    private static bool Vessel(CreatureType type) => (type.KindFlags & Ship) != 0 || (type.KindFlags2 & Raft) != 0;
}
