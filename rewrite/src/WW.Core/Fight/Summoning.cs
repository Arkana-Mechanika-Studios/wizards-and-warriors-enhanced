using WW.Core.Creatures;
using WW.Core.World;

namespace WW.Core.Fight;

/// <summary>What summoning calls and does not own: the level's interiors, ground, space, water and sight; making the creature's object; the creature's greeting and hold trigger; the network.</summary>
// new: the boundary of SummonMonsters_ and its helpers (genenc.c)
public interface ISummonSeams
{
    /// <summary>The interior a place lies in, as its BSP (<c>bspListBSP[InBSPArea_]</c>), 0 none.</summary>
    // orig: InBSPArea_ (collisio.c), _bspListBSP seam: the level
    int InteriorAt(Vec3 at);

    /// <summary>The level's ground (<c>D6_AdjustBase_</c>).</summary>
    // new: the one service in place of the per-caller D6_AdjustBase_ seam
    Physics.IGround Ground { get; }

    /// <summary>A body of the radius has room at the place, in the interior (0 outdoors).</summary>
    // orig: ObjectSpaceOK_ (genenc.c) seam: the world's placement
    bool SpaceFree(Vec3 at, float radius, int interior);

    /// <summary>Whether a place is in water (0 not).</summary>
    // orig: WaterStatus_ (genenc.c) seam: the level's water
    int WaterAt(Vec3 at);

    /// <summary>Whether one place sees the other inside an interior.</summary>
    // orig: dh_cansee_ (dhsight.c) seam: sight (C# in the walk's InteriorSight, the AI's)
    bool CanSee(int interior, Vec3 from, Vec3 to);

    /// <summary>A creature of the kind is made at the place, turned by the angles, in a new slot (its object, its entry, its first target): the slot.</summary>
    // orig: CreateMonsterObject_ (scenload.c) seam: the object and the model (ecx -1, the stack word 0x10)
    int CreateCreature(int kind, Vec3 at, Vec3 angles);

    /// <summary>A creature of the kind is made again in a slot that held one (its object, its entry, its first target): the slot.</summary>
    // orig: RECreateMonsterObject_ (scenload.c) seam: the object and the model (the stack words -1 and 0x10)
    int RecreateCreature(int slot, int kind, Vec3 at, Vec3 angles);

    /// <summary>The summoned creature greets the member who summoned it.</summary>
    // orig: NPCGreet_ (npc.c) seam: conversation
    void Greet(int mon);

    /// <summary>The creature's hold trigger goes.</summary>
    // orig: DelHoldTrigger_ (monster.c) seam; C#: HoldTriggers (the walk's events)
    void DropHoldTrigger(int mon);

    /// <summary>The network is told of the new creature.</summary>
    // orig: NetMsg_NEWMONS_ (network.c) seam
    void CreatureTold(int mon, int caster);
}

/// <summary>
/// The summoned creatures' slots and the 5 × 5 grid of places a summoning fills. The slots are the fight's (<see cref="FightFlags.Conjured"/>): one state,
/// given at construction (composing summoning found the two lists kept apart).
/// </summary>
// orig: _gConjureSlot, _gConjureTurn, _gConjureTime, _slotPos, _slotIdx (genenc.c)
public sealed class ConjureState(short[] creature)
{
    /// <summary>How many summoned creatures are kept track of.</summary>
    public const int Slots = 10;
    /// <summary>How many places the grid has.</summary>
    public const int Places = 25;

    /// <summary>The creature slot each summoned creature took, -1 none yet (words): the fight's <see cref="FightFlags.Conjured"/>.</summary>
    public short[] Creature { get; } = creature.Length == Slots ? creature : throw new ArgumentException($"{Slots} slots", nameof(creature));
    /// <summary>Milliseconds between its turns (60,000).</summary>
    public int[] Turn { get; } = new int[Slots];
    /// <summary>Milliseconds it stays (120,000), -1 for good.</summary>
    public int[] Time { get; } = new int[Slots];
    /// <summary>The creature placed at each place of the grid in the last summoning, 0 none.</summary>
    public int[] Placed { get; } = new int[Places];
    /// <summary>How far through <see cref="Summoning.Order"/> the last summoning went.</summary>
    public int PlaceIndex;
}

/// <summary>
/// Summoning: the caster's kind of creature comes beside it, as many as its type's dice give, at most the spell's count, each in a free place of a 5 × 5 grid of
/// 1,152-unit cells around the place found, taken from the middle outward, in sight of that place inside an interior, out of water as the place is.
/// </summary>
// orig: SummonMonsters_, FindConjureSlot_, FindConjureLocation_, SetSummonFlags_ (genenc.c); as the original behaves;
// tests: WW.FunctionTests SummonAdapters
public sealed class Summoning(CreatureTable table, ObjectWorld world, Func<Physics.TerrainTiles?> terrain, ConjureState state, TrigTables trig, Damage damage, bool rulesHere,
    ISummonSeams seams)
{
    /// <summary>The order the grid's places are tried in: the middle, then outward in a spiral.</summary>
    // orig: _genSlot (genenc.c); 25 ints, and the 0 after them that the last step reads
    public static ReadOnlySpan<int> Order => [12, 13, 18, 17, 16, 11, 6, 7, 8, 9, 14, 19, 24, 23, 22, 21, 20, 15, 10, 5, 0, 1, 2, 3, 4, 0];

    /// <summary>The headings tried for the place, from the caster's: ahead, then to each side, farther each time.</summary>
    // orig: _ConjureDir (genenc.c)
    private static ReadOnlySpan<int> Headings => [64, -64, -128, 128, 0, 192, -192, -256, 256];

    private const int Serving = 2, ForGood = 1, Forever = -1;
    private const int CellSize = 0x480, Columns = 5;
    private const float GridCorner = -2304f;
    private const double Lift = 512.0, Reach = 4096.0;
    private const float Room = 544f;
    private const int TurnTime = 60000, StayTime = 120000;
    private const int QuarterStep = 0x80, StepMask = 0x3FF;

    /// <summary>
    /// Creatures of a kind come for the caster (or, with no caster, at <paramref name="at"/> facing <paramref name="heading"/>): how many came. Nothing comes off
    /// the network's controller, without a free summon slot, without a place, or in water.
    /// </summary>
    // orig: SummonMonsters_ (genenc.c); as the original behaves (eax caster, edx kind, ebx count, ecx the place, the stack words heading and how)
    // C: the first creature is placed before the dice are rolled, so at least one comes; the place found is written back to the caller's
    public int Summon(int caster, int kind, int count, ref Vec3 at, int heading, int how)
    {
        if (!rulesHere || FreeSlot() == -1)
        {
            return 0;
        }
        var near = caster < 0 ? at : world.CreatureObjects[caster].CollisionBase;
        if (caster >= 0)
        {
            heading = X87.Chop(table[caster].Angle);
        }
        if (!FindPlace(caster, ref at, ref heading) || seams.WaterAt(at) != 0)
        {
            return 0;
        }
        var interior = seams.InteriorAt(near);
        var angles = new Vec3(0f, heading, 0f);
        Array.Clear(state.Placed);
        state.PlaceIndex = 0;
        var cell = Order[0];
        var place = default(Vec3);
        var found = false;
        while (!found)
        {
            place = Cell(at, cell);
            found = seams.SpaceFree(place, Room, interior) && seams.WaterAt(place) == 0;
            if (!found)
            {
                cell = Order[++state.PlaceIndex];
                if (state.PlaceIndex >= ConjureState.Places)
                {
                    return 0;
                }
            }
        }
        var made = 0;
        var first = Make(caster, kind, place, angles, cell, how);
        if (first == -1)
        {
            return 0;
        }
        made++;
        var most = damage.Roll(table[first].Type!.Appearing);
        if (most > count)
        {
            most = count;
        }
        cell = Order[++state.PlaceIndex];
        while (made < most && state.PlaceIndex < ConjureState.Places)
        {
            if (state.Placed[cell] == 0)
            {
                place = Cell(at, cell);
                if ((interior == 0 || seams.CanSee(interior, at, place)) && seams.SpaceFree(place, Room, interior) && seams.WaterAt(place) == 0)
                {
                    if (Make(caster, kind, place, angles, cell, how) == -1)
                    {
                        return made;
                    }
                    made++;
                }
            }
            cell = Order[++state.PlaceIndex];
        }
        return made;
    }

    // a grid cell's place, set on the ground: the corner is 2,304 units before the place on x and z, the cell 512 units above it before it is set down
    // orig: SummonMonsters_ (genenc.c); as the original behaves
    // C: the cell's offset and the place add unrounded, then the corner, rounded once
    private Vec3 Cell(Vec3 at, int cell) => seams.Ground.AdjustBase(GridPlace(at, cell), 0f);

    /// <summary>A cell of the 5 × 5 grid of 1,152-unit cells around a place, 512 units above it, before it is set on the ground: the grid summoning and random encounters fill.</summary>
    // orig: SummonMonsters_ (genenc.c); and GenerateEncounter_ (genenc.c); the same code
    // C: the cell's offset and the place add unrounded, then the corner, rounded once (shared with the encounters)
    public static Vec3 GridPlace(Vec3 at, int cell)
    {
        var x = (float)((double)(cell % Columns * CellSize) + at.X + GridCorner);
        var z = (float)((double)(cell / Columns * CellSize) + at.Z + GridCorner);
        return new Vec3(x, (float)(at.Y + Lift), z);
    }

    // a summoned creature is made in a free summon slot (a new creature slot the first time, the same one again after): its slot, -1 when no summon slot is free
    // orig: SummonMonsters_ (genenc.c); as the original behaves
    private int Make(int caster, int kind, Vec3 place, Vec3 angles, int cell, int how)
    {
        var slot = FreeSlot();
        if (slot == -1)
        {
            return -1;
        }
        int mon;
        if (state.Creature[slot] == -1)
        {
            mon = seams.CreateCreature(kind, place, angles);
            state.Creature[slot] = (short)mon;
        }
        else
        {
            mon = seams.RecreateCreature(state.Creature[slot], kind, place, angles);
        }
        state.Placed[cell] = mon;
        Mark(mon, caster, slot, how);
        seams.CreatureTold(mon, caster);
        return mon;
    }

    /// <summary>The first summon slot that is free (never used, or its creature's slot no longer in use), or -1.</summary>
    // orig: FindConjureSlot_ (genenc.c); as the original behaves
    public int FreeSlot()
    {
        for (var i = 0; i < ConjureState.Slots; i++)
        {
            if (state.Creature[i] == -1 || table[state.Creature[i]].InUse == 0)
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>
    /// Where a summoning happens: 4,096 units from the caster (or the place) along its heading turned by each of nine offsets in turn, on the ground, with room
    /// and, outdoors, on the map. The heading may be turned a quarter step for the first few angles of the circle.
    /// </summary>
    // orig: FindConjureLocation_ (genenc.c)
    // as the original behaves (eax caster, edx the place, ebx the heading; the place is written at each try, the heading on success only)
    // C: the switch on the angle (not the offset's index) turns the heading for angles 1 and 4 back, 2 and 3 on, by 128; the map test is ja then jbe: a NaN place is off it
    public bool FindPlace(int caster, ref Vec3 at, ref int heading)
    {
        var from = at;
        var facing = heading;
        if (caster >= 0)
        {
            from = table[caster].Position;
            facing = X87.Chop(table[caster].Angle);
        }
        var interior = seams.InteriorAt(from);
        foreach (var offset in Headings)
        {
            var angle = (facing + offset) & StepMask;
            var place = new Vec3((float)(trig.Sine(angle) * Reach + from.X), from.Y, (float)(Reach * trig.Cosine(angle) + from.Z));
            at = place;
            if (interior == 0 && !OnMap(place))
            {
                continue;
            }
            at = seams.Ground.AdjustBase(place, 0f);
            if (!seams.SpaceFree(at, Room, interior))
            {
                continue;
            }
            heading = angle switch
            {
                1 or 4 => (facing - QuarterStep) & StepMask,
                2 or 3 => (facing + QuarterStep) & StepMask,
                _ => facing,
            };
            return true;
        }
        return false;
    }

    // orig: FindConjureLocation_ (genenc.c); as the original behaves: below the map's far edges (ja) and not below 0 (jbe)
    // C: with no map loaded the original reads through a null terrain; here the place counts as on it
    private bool OnMap(Vec3 place) => OnMap(terrain(), place);

    /// <summary>Whether a place lies on the outdoor map: below its far edges and not below 0 (a NaN place is off it); with no map loaded, on it.</summary>
    // orig: FindConjureLocation_ (genenc.c)
    // orig: FindGenEncLocation_ (genenc.c)
    // the same tests in both ranges
    public static bool OnMap(Physics.TerrainTiles? map, Vec3 place) => map is null ||
        (X87.Above(map.Width << 10, place.X) && X87.Above(map.Height << 10, place.Z) && X87.BelowOrEqual(0.0, place.X) && X87.BelowOrEqual(0.0, place.Z));

    /// <summary>
    /// A summoned creature's marks: its allegiance (the member who summoned it, plus 1; none when it serves or there is no caster), the summoned bit, no target; one made to serve a member
    /// in play takes the member as its target and greets it; a held creature lets go; its summon slot's turn and stay.
    /// </summary>
    // orig: SetSummonFlags_ (genenc.c); as the original behaves (eax the creature, edx the caster, ebx the summon slot, ecx how)
    public void Mark(int mon, int caster, int slot, int how)
    {
        var c = table[mon];
        c.Afflictions[Affliction.Charmed] = caster < 0 || how == Serving ? 0 : caster + 1;   // +0x248, the affliction word 13
        c.Target = -1;
        c.AiFlags |= CreatureFlags.NoReward;
        c.SummonWord258 = 0;
        c.TargetFlag = 0;
        if (how == Serving && caster is >= 0 and < CreatureTable.PartySlots && table[caster].InUse != 0 && table[caster].DeathState == 0)
        {
            c.Target = caster;
            c.TargetFlag = 1;
            seams.Greet(mon);
        }
        if (c.Action == CreatureAction.Held)
        {
            c.Action = (ushort)c.ActionArg;
            seams.DropHoldTrigger(mon);
        }
        state.Turn[slot] = TurnTime;
        state.Time[slot] = how is ForGood or Serving ? Forever : StayTime;
    }
}
