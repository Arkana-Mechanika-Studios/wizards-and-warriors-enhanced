using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.PartyMovement;

/// <summary>What seating a mount's riders calls outside the rule: the mount table (<c>gPCMount</c>), the model's attach points and the turning.</summary>
// new: the boundary of MountSeating
public interface IMountSeams
{
    /// <summary>The mount's object is made ready for its riders.</summary>
    // orig: SetMonsterGraphObject_ (monster.c) seam: the model's pictures
    void Prepare(int monster);

    /// <summary>How many seats a mount record has (<c>gPCMount[slot]</c> byte +2).</summary>
    // orig: _gPCMount (pcmounts.c)
    int Seats(int slot);

    /// <summary>The rider of a seat (the word at +6 of the record, 2 bytes a seat), -1 none.</summary>
    // orig: _gPCMount (pcmounts.c)
    int Rider(int slot, int seat);

    /// <summary>Whether the riders turn the mount's way (the byte at +4 of the record).</summary>
    // orig: _gPCMount (pcmounts.c)
    bool RidersFollowTurns(int slot);

    /// <summary>Whether the mount's model has a saddle (the word at +0x120 of its second record).</summary>
    // orig: SetMonsterMount_ (monster.c); the model's +0x68, +0x694, +0x120 words
    bool HasSaddle(int monster);

    /// <summary>The place of an attach point of a creature's model (the saddle is 24).</summary>
    // orig: GraphObj_CalcAttachBase_ (graphobj.c) seam
    Vec3 AttachBase(int monster, int attach);

    /// <summary>A rider's object leaves the object grid cell of its old place.</summary>
    // orig: RemOList_ (olist.c); C# (ObjectGrid.Remove)
    void Unlist(WorldObject body, Vec3 at);

    /// <summary>A rider's object goes into the object grid cell of its new place.</summary>
    // orig: AddOList_ (olist.c); C# (ObjectGrid.Add)
    void List(WorldObject body, Vec3 at);

    /// <summary>A creature turns towards a heading (the rider that has to follow its mount).</summary>
    // orig: MonsterRotate_ (monster.c); C# (CreatureTurning.Rotate)
    void Turn(int monster, int heading);
}

/// <summary>A mount's riders are put at its seats (the saddle, or a ship's deck) and turned with it.</summary>
// new: holds SetMonsterMount_ of monster.c; riding is not in the walk, so the walk's mount table has no seats
public sealed class MountSeating(CreatureTable table, ObjectWorld world, IMountSeams seams)
{
    private const int NoRider = -1, SaddleAttach = 24, TurnTolerance = 32;
    private const byte ShipKind = 0x40, ShipKind2 = 1;
    // orig: SetMonsterMount_ (monster.c); the doubles (2096.0) and (64.0), read from the image
    private const double ShipDeck = 2096.0, SaddleLift = 64.0;

    /// <summary>Puts the riders of mount record <paramref name="slot"/> at the seats of creature <paramref name="mon"/>; returns the slot (-1: no mount record, nothing done).</summary>
    // orig: SetMonsterMount_ (monster.c); as the original behaves
    // C: a ship-like host seats everyone at its deck (2096 above its place, the saddle's attach point lifted 64); another host seats seat k at attach point k, or its
    // C: one rider at the saddle; a rider leaves its grid cell, takes the place, and either turns after a mount that is a body (death state Mount) when it is off by over 32
    // C: or copies the host's angles; it takes the host's orientation, and goes back into the grid
    public int Seat(int mon, int slot)
    {
        if (slot == NoRider)
        {
            return slot;
        }
        seams.Prepare(mon);
        var host = table[mon];
        for (var k = 0; k < seams.Seats(slot); k++)
        {
            var rider = seams.Rider(slot, k);
            if (rider == NoRider)
            {
                continue;
            }
            var r = table[rider];
            Vec3 p;
            if (host.Type is { } type && ((type.KindFlags & ShipKind) != 0 || (type.KindFlags2 & ShipKind2) != 0))
            {
                p = host.Position with { Y = (float)((double)host.Position.Y + ShipDeck) };
                if (seams.HasSaddle(mon))
                {
                    p = seams.AttachBase(mon, SaddleAttach);
                    p = p with { Y = (float)((double)p.Y + SaddleLift) };
                }
            }
            else if (seams.HasSaddle(mon))
            {
                if (k != 0)
                {
                    continue;
                }
                p = seams.AttachBase(mon, SaddleAttach);
            }
            else
            {
                p = seams.AttachBase(mon, k);
            }
            var body = world.CreatureObjects[rider];
            seams.Unlist(body, r.Position);
            r.Position = p;
            if (host.DeathState == DeathStates.Mount)
            {
                var off = CreatureMotion.AngleDifference(X87.Chop(host.Angles.Y), X87.Chop(r.Angles.Y));
                if (seams.RidersFollowTurns(slot) && (off > TurnTolerance || off < -TurnTolerance))
                {
                    seams.Turn(rider, X87.Chop(host.Angles.Y));
                }
            }
            else
            {
                r.Angles = host.Angles;
            }
            r.Orientation = host.Orientation;
            seams.List(body, r.Position);
            body.SetCollisionBase(r.Position);
        }
        return slot;
    }
}
