using WW.Core.Collision;
using WW.Core.Creatures;

namespace WW.Core.PartyMovement;

/// <summary>What fitting a rider to its mount reaches outside the creature table: the flight, the models' heights and sequences, the saddle.</summary>
// new: the outside calls of MountRiderAdjust_ (combat.c)
public interface IMountRiderSeams
{
    /// <summary>The rider's party lands, quietly (<c>PCFlyMode_</c> with 1).</summary>
    // orig: PCFlyMode_ (d6spoke.c); C# (PartyFlight.Toggle)
    void Land(int rider);

    /// <summary>Whether the creature's model has a sequence loaded.</summary>
    // orig: ASetLoaded_ (asets.c); with the creature's body
    bool HasAnimation(int creature, int sequence);

    /// <summary>The first frame of a sequence of the creature's model (its sequence table's word, model +0x82 + 6 per sequence).</summary>
    // orig: MountRiderAdjust_ (combat.c); the model's sequence table (+0x82): sequence 181's first frame at +0x4C0
    int FirstFrame(int creature, int sequence);

    /// <summary>The height of the creature's model at a frame.</summary>
    // orig: CalcModelHeight_ (model.c); with the body's model and the frame
    float ModelHeight(int creature, int frame);

    /// <summary>Whether the mount's model has a saddle (the word at +0x120 of its second record).</summary>
    // orig: SetMonsterMount_ (monster.c); the model's +0x694, its +0x120 word
    bool HasSaddle(int mount);

    /// <summary>The place of an attach point of the creature's model (the saddle is 24).</summary>
    // orig: GraphObj_CalcAttachBase_ (graphobj.c)
    Vec3 AttachBase(int creature, int attach);
}

/// <summary>
/// A rider just seated on its mount is fitted to it: a flying rider's party lands first; the rider sits (its rider bit) unless the mount is a mount body (death state 2) or its
/// kind cannot carry one (a ship's two kind bits); a sitting rider's height is half its model's height (a creature with the riding sequence 181 measured at
/// that sequence's first frame; any other at three quarters of its frame 0), and the mount's height becomes the saddle's height above its place plus the
/// rider's.
/// </summary>
// orig: MountRiderAdjust_ (combat.c); as the original behaves; tests: WW.FunctionTests RidingAdapters
public static class MountRider
{
    private const int RidingSequence = 0xB5, SaddleAttach = 24, FirstMonster = 6;
    private const byte NoRiderKind = 0x40, NoRiderKind2 = 0x01;
    private const double MemberHeightShare = 0.75, Sitting = 0.5;

    /// <summary>Fits <paramref name="rider"/> to <paramref name="mount"/>.</summary>
    // orig: MountRiderAdjust_ (combat.c); as the original behaves
    // C: each product is a double rounded to the float field (fmul qword, fstp dword)
    public static void Adjust(CreatureTable table, IMountRiderSeams seams, int rider, int mount)
    {
        var r = table[rider];
        if ((r.Flags & Physics.MoveFlags.Hover) != 0)
        {
            seams.Land(rider);
        }
        var m = table[mount];
        var sits = m.DeathState != DeathStates.Mount && !(m.Type is { } type && ((type.KindFlags & NoRiderKind) != 0 || (type.KindFlags2 & NoRiderKind2) != 0));
        if (!sits)
        {
            r.AiFlags &= ~CreatureFlags.Rider;
            return;
        }
        r.AiFlags |= CreatureFlags.Rider;
        r.Height = rider >= FirstMonster && seams.HasAnimation(rider, RidingSequence)
            ? seams.ModelHeight(rider, seams.FirstFrame(rider, RidingSequence))
            : (float)(seams.ModelHeight(rider, 0) * MemberHeightShare);
        r.Height = (float)(r.Height * Sitting);
        var saddle = seams.AttachBase(mount, seams.HasSaddle(mount) ? SaddleAttach : 0);
        m.Height = (float)((double)VectorMath.Delta(m.Position, saddle).Y + r.Height);
    }
}
