using WW.Core.Creatures;
using WW.Core.Encounters;
using WW.Core.Fight;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>
/// The walk's answers to summoning (<see cref="Summoning"/>): the level's areas, ground, water and sight are the walk's C#; a summoned
/// creature is made by the walk (<see cref="WalkWorld.MakeCreature"/>: <c>MonsterEntry_</c>'s set-up); the room test is <see cref="ObjectSpace"/>.
/// The greeting, the hold trigger and the network are labelled.
/// </summary>
// new: the composition of ISummonSeams over the started world
public sealed class WalkSummonSeams(WalkLevel level, ObjectWorld world, CreatureTable table, WalkCreatureSeams creatures, IGround ground,
    Func<int, int, Vec3, Vec3, int, int, int> makeCreature) : ISummonSeams
{
    // SummonMonsters_ makes its creatures with no target (-1) and the flag 0x10
    private const int SummonFlags = 0x10;

    /// <inheritdoc/>
    /// <remarks>The original answers the interior's BSP (an entry of <c>_bspListBSP</c>, 0 for none); the walk answers its area plus one, 0 outdoors.</remarks>
    // orig: InBSPArea_ (collisio.c); C# (the level's interiors, WalkLevel.AreaAt)
    public int InteriorAt(Vec3 at) => level.AreaAt(at) + 1;

    /// <inheritdoc/>
    public IGround Ground => ground;

    private readonly WalkObjectSpaceSeams _space = new(level, WalkObjectSpaceSeams.InPlay);

    /// <inheritdoc/>
    // orig: ObjectSpaceOK_ (genenc.c); C# (ObjectSpace), the drawn heights in play (WalkObjectSpaceSeams.InPlay)
    public bool SpaceFree(Vec3 at, float radius, int interior) => ObjectSpace.IsFree(at, radius, interior, world.Grid, table, _space);

    /// <inheritdoc/>
    /// <remarks>The walk's water test (<c>WaterStatus_</c>, as the original behaves): 1 in water, 0 not.</remarks>
    // orig: WaterStatus_ (genenc.c); C# (WalkCreatureSeams.IsWater)
    public int WaterAt(Vec3 at) => creatures.IsWater(at, -1) ? 1 : 0;

    /// <inheritdoc/>
    // orig: dh_cansee_ (drawhull.c); C# (InteriorSight.CanSeeOpen, WalkCreatureSeams.CanSeeOpen)
    public bool CanSee(int interior, Vec3 from, Vec3 to) => creatures.CanSeeOpen(interior - 1, from, to);

    /// <inheritdoc/>
    // orig: CreateMonsterObject_ (scenload.c); C# (WalkWorld.MakeCreature, CreatureEntry)
    public int CreateCreature(int kind, Vec3 at, Vec3 angles) => WithoutLoot(makeCreature(-1, kind, at, angles, CreatureTable.NoTarget, SummonFlags));

    /// <inheritdoc/>
    // orig: RECreateMonsterObject_ (scenload.c); C# (WalkWorld.MakeCreature, CreatureEntry)
    public int RecreateCreature(int slot, int kind, Vec3 at, Vec3 angles) => WithoutLoot(makeCreature(slot, kind, at, angles, CreatureTable.NoTarget, SummonFlags));

    /// <summary>The rules in play (<see cref="RuleSets.GameRules.Classic"/> unless the walk sets them).</summary>
    public RuleSets.GameRules GameRules { get; init; } = RuleSets.GameRules.Classic;

    // MonsterEntry_ rolls a summoned creature's loot as any creature's (MakeMonInventory_ before any test of the entry flags), so a summon can be robbed
    // of stat ankhs; with switch X7 its rolled loot is dropped (the rolls stay, so the dice that follow are the same)
    // orig: MonsterEntry_ (monster.c); its call of MakeMonInventory_
    private int WithoutLoot(int mon)
    {
        if (mon >= 0 && GameRules.IsOn(RuleSets.RuleSwitches.SummonedCarryNoLoot))
        {
            Array.Clear(table[mon].Loot);
        }
        return mon;
    }

    /// <inheritdoc/>
    /// <remarks>STAND-IN(NPCGreet_): NPC talk is the script machines'.</remarks>
    public void Greet(int mon)
    {
    }

    /// <inheritdoc/>
    // orig: DelHoldTrigger_ (monster.c); C# (HoldTriggers.Remove) over the level's events; a level without events holds nobody
    public void DropHoldTrigger(int mon) => Holds?.Invoke()?.Remove(mon);

    /// <summary>The level's held creatures (set by the world; they belong to its events).</summary>
    public Func<Events.HoldTriggers?>? Holds { get; set; }

    /// <inheritdoc/>
    /// <remarks>Single play: no other player to tell.</remarks>
    public void CreatureTold(int mon, int caster)
    {
    }
}
