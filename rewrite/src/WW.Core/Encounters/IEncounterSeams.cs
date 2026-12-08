using WW.Core.Physics;

namespace WW.Core.Encounters;

/// <summary>What the random encounters call and do not own: the level's interiors, ground, room, water, sight and navigation; making the creatures; the party's target choice; the members' lines; the network.</summary>
// new: the boundary of RollForRandomEncounter_, GenerateEncounter_, FindGenEncLocation_, FindEncTable_ and TrackTheMonsters_ (genenc.c)
public interface IEncounterSeams
{
    /// <summary>The level's areas: which interior holds a point, and whose map rectangle.</summary>
    // new: the one service in place of the per-caller InBSPArea_ and InBSPBounds_ seams
    ILevelAreas Areas { get; }

    /// <summary>The interior of a place in the BSP list (<c>bspListBSP[area]</c>), 0 none: what the room, sight and navigation tests take.</summary>
    // orig: _bspListBSP (collisio.c) seam: the level's interiors
    int Interior(int area);

    /// <summary>The world place of an interior's origin (its BSP's +0x118EC), or null where the BSP list has no interior at that place (past 16, past its count, or empty).</summary>
    // orig: FindEncTable_ (genenc.c); its reads of _bspListN and the BSP's origin, a seam: the level's interiors
    Vec3? InteriorOrigin(int area);

    /// <summary>The level's ground (<c>D6_AdjustBase_</c>).</summary>
    // new: the one service in place of the per-caller D6_AdjustBase_ seam
    IGround Ground { get; }

    /// <summary>A body of the margin has room at the place, in the interior (0 outdoors).</summary>
    // orig: ObjectSpaceOK_ (genenc.c) seam
    bool SpaceFree(Vec3 at, float margin, int interior);

    /// <summary>Whether a place is in water (0 not).</summary>
    // orig: WaterStatus_ (genenc.c) seam
    int WaterAt(Vec3 at);

    /// <summary>Whether one place sees the other inside an interior.</summary>
    // orig: dh_cansee_ (drawhull.c) seam
    bool CanSee(int interior, Vec3 from, Vec3 to);

    /// <summary>A navigation point of the interior that cannot see the place, or null.</summary>
    // orig: FindNavOOSight_ (pathai.c) seam (eax the place, edx the answer, ebx the interior)
    Vec3? NavigationOutOfSight(Vec3 from, int interior);

    /// <summary>A creature of the type is made at the place, turned by the angles, after the target, with the flags: its slot.</summary>
    // orig: CreateMonsterObject_ (scenload.c) seam (eax the type, edx the place, ebx the angles, ecx the target, the stack word the flags)
    int CreateCreature(int kind, Vec3 at, Vec3 angles, int target, int flags);

    /// <summary>A creature of the type is made again in a slot that held one: its slot.</summary>
    // orig: RECreateMonsterObject_ (scenload.c) seam
    // (eax the slot, edx the type, ebx the place, ecx the angles, the stack words the target and the flags)
    int RecreateCreature(int slot, int kind, Vec3 at, Vec3 angles, int target, int flags);

    /// <summary>The network is told of the new creature.</summary>
    // orig: NetMsg_NEWMONS_ (network.c) seam
    void CreatureTold(int mon, int target);

    /// <summary>A member of the party for a creature to go for, or the fallback.</summary>
    // orig: FindATarget_ (genenc.c) seam; C#: PartyTargets
    int FindTarget(int fallback);

    /// <summary>A member's line about a creature it tracks: 33 by its trait, 34 by its skill.</summary>
    // orig: NetMsg_PCTALK_ (network.c) seam (eax the member, edx the line, ebx the name)
    void Say(int member, int line, string name);
}
