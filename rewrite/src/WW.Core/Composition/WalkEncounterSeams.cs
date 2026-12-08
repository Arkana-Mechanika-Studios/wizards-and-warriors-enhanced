using WW.Core.Walking;
using WW.Core.Creatures;
using WW.Core.Encounters;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>
/// The walk's answers to the random encounters (<see cref="RandomEncounters"/>): the level's areas, interiors, ground, water and sight are the
/// walk's C#, the target choice the events' <c>FindATarget_</c>; a creature is made by the walk (<see cref="WalkWorld.MakeCreature"/>: <c>MonsterEntry_</c>'s set-up);
/// the room test is <see cref="ObjectSpace"/>. The interiors' navigation, the members' lines and the network are labelled.
/// </summary>
// new: the composition of IEncounterSeams over the started world
public sealed class WalkEncounterSeams(WalkLevel level, InteriorMap interiors, ObjectWorld world, CreatureTable table, WalkCreatureSeams creatures, IGround ground,
    Func<int, int, Vec3, Vec3, int, int, int> makeCreature, Func<int, int> findTarget, PathFinder paths) : IEncounterSeams
{
    // the BSP list has 16 places
    private const int ListPlaces = 16;

    /// <inheritdoc/>
    public ILevelAreas Areas => level;

    /// <inheritdoc/>
    /// <remarks>The original answers the interior's BSP; the walk answers its area plus one, 0 for none, as the summoning's seams do.</remarks>
    public int Interior(int area) => area >= 0 ? area + 1 : 0;

    /// <inheritdoc/>
    // orig: FindEncTable_ (genenc.c); C# (the placed interior's origin, InteriorMap)
    public Vec3? InteriorOrigin(int area) => area is >= 0 and < ListPlaces && area < interiors.Interiors.Count ? interiors.Interiors[area].Origin : null;

    /// <inheritdoc/>
    public IGround Ground => ground;

    private readonly WalkObjectSpaceSeams _space = new(level, WalkObjectSpaceSeams.InPlay);

    /// <inheritdoc/>
    // orig: ObjectSpaceOK_ (genenc.c); C# (ObjectSpace), the drawn heights in play (WalkObjectSpaceSeams.InPlay)
    public bool SpaceFree(Vec3 at, float margin, int interior) => ObjectSpace.IsFree(at, margin, interior, world.Grid, table, _space);

    /// <inheritdoc/>
    // orig: WaterStatus_ (genenc.c); C# (WalkCreatureSeams.IsWater)
    public int WaterAt(Vec3 at) => creatures.IsWater(at, -1) ? 1 : 0;

    /// <inheritdoc/>
    // orig: dh_cansee_ (drawhull.c); C# (WalkCreatureSeams.CanSeeOpen)
    public bool CanSee(int interior, Vec3 from, Vec3 to) => creatures.CanSeeOpen(interior - 1, from, to);

    /// <inheritdoc/>
    // orig: FindNavOOSight_ (pathai.c); C# (PathFinder.OutOfSight), BaseOOSight_ the test of a point
    public Vec3? NavigationOutOfSight(Vec3 from, int interior) => paths.OutOfSight(interior - 1, from, at =>
        EncounterSight.Hidden(at, interior, table, world, SpaceFree, (area, from, to) => CanSee(area, from, creatures.ClipToBounds(area - 1, from, to))));

    /// <inheritdoc/>
    // orig: CreateMonsterObject_ (scenload.c); C# (WalkWorld.MakeCreature, CreatureEntry)
    public int CreateCreature(int kind, Vec3 at, Vec3 angles, int target, int flags) => makeCreature(-1, kind, at, angles, target, flags);

    /// <inheritdoc/>
    // orig: RECreateMonsterObject_ (scenload.c); C# (WalkWorld.MakeCreature, CreatureEntry)
    public int RecreateCreature(int slot, int kind, Vec3 at, Vec3 angles, int target, int flags) => makeCreature(slot, kind, at, angles, target, flags);

    /// <inheritdoc/>
    /// <remarks>Single play: no other player to tell.</remarks>
    public void CreatureTold(int mon, int target)
    {
    }

    /// <inheritdoc/>
    // orig: FindATarget_ (genenc.c); C# (PartyTargets, through the events)
    public int FindTarget(int fallback) => findTarget(fallback);

    /// <summary>A member's own numbered line, with a text for its '$' (empty none), to the dialog window (<see cref="WalkWorld.MemberTalk"/>), set by the walk.</summary>
    public Action<int, int, string>? MemberTalk { get; set; }

    /// <inheritdoc/>
    // orig: NetMsg_PCTALK_ (network.c); C# (WalkWorld.MemberTalk)
    public void Say(int member, int line, string name) => MemberTalk?.Invoke(member, line, name);
}
