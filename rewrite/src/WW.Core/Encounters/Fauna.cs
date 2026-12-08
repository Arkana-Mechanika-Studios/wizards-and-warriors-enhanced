using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.PartyMovement;
using WW.Core.World;

namespace WW.Core.Encounters;

/// <summary>The level's fauna: the creature slot each of its ten places made (-1 none), where the purge looks next, and the time to the next spawn.</summary>
// orig: _gFaunaSlot, _gFaunaIdx, _gFaunaTime (genenc.c)
public sealed class FaunaState
{
    /// <summary>The fauna's places.</summary>
    public const int Slots = 10;

    /// <summary>Milliseconds between spawns, and the time a load starts with.</summary>
    public const int SpawnMs = 10000;

    /// <summary>The creature slot of each place, -1 none.</summary>
    public short[] Creature { get; } = [.. Enumerable.Repeat((short)-1, Slots)];

    /// <summary>Where the purge's window starts (<c>gFaunaIdx</c>).</summary>
    public int Index;

    /// <summary>Milliseconds to the next spawn (<c>gFaunaTime</c>).</summary>
    public int Time = SpawnMs;
}

/// <summary>What the fauna's step reads of the frame and the game.</summary>
/// <param name="FrameMs">The frame's milliseconds (<c>g_frameMS</c>).</param>
/// <param name="Spoke">The level (<c>gSpokeNumber</c>).</param>
/// <param name="Clock">The time of day as hours and minutes (<c>gWorldClock</c>, 1,830 for 18:30).</param>
/// <param name="RulesHere">Single play, or this machine controls the network game (<c>gMultiPlayer</c>, <c>gController</c>).</param>
// orig: CheckFauna_ (genenc.c); the globals it reads
public readonly record struct FaunaFrame(int FrameMs, int Spoke, int Clock, bool RulesHere);

/// <summary>What the fauna's frame calls and does not own: taking a creature out of play.</summary>
// new: the boundary of CheckFauna_ (genenc.c); the spawn's seams are the encounters' (IEncounterSeams)
public interface IFaunaSeams
{
    /// <summary>The creature is taken out of play.</summary>
    // orig: MonsterClear_ (monster.c) seam
    void Clear(int mon);
}

/// <summary>
/// The fauna's step of the world frame: every frame one place is looked at and its creature taken out of play when it is gone or no member is within 32,768
/// units of it; every ten seconds, while a place is free, small creatures may come near the member the frame rolls for: a type from the level's fauna table
/// (by day, by night or in water), set in groups in the 5 × 5 grid around a spot out of the member's sight, a group of the same type following half the time.
/// </summary>
// orig: CheckFauna_, PurgeFaunaSlots_, FindFaunaSlot_ (genenc.c)
// the purge and the timer as the original behaves (checked by the session
// replay, creature 109 at frame 580), the spawn as the original behaves; tests: fq_cs_specs_replay4 (CheckFauna_)
public sealed class Fauna(FaunaState state, CreatureTable creatures, ObjectWorld world, EncounterTables tables, ConjureState grid, RandomEncounters encounters,
    EncounterState encounterState, Damage dice, GameRandom random, IEncounterSeams place, IFaunaSeams seams)
{
    private const float NearReach = 32768f;            // 0x47000000, compared as the float's bits (signed): a member nearer keeps the creature
    // the spawn: no fauna in level 12's interior 2; none on dry ground inside an interior of levels 0, 3 and 11
    private const int ClosedSpoke = 12, ClosedArea = 2;
    // the columns: in water 6 to 8, at night 4 and 5, by day 0 to 3; night is before 6:15 and after 19:00
    private const int WaterColumns = 3, WaterColumn = 6, NightColumns = 2, NightColumn = 4, DayColumns = 4, Dawn = 615, Dusk = 1900;
    // type 250 comes half the time, and never in levels 2 and 12
    private const int HalfTimeKind = 250, NoHalfTimeSpokeA = 2, NoHalfTimeSpokeB = 12;
    private const int HalfTurn = 0x200, StepMask = 0x3FF;
    private const float Room = 544f;                   // 0x44080000
    private const int OrderLength = 26, PastTheOrder = -1;   // _genSlot's words; a cell past the one word read beyond them

    /// <summary>The step for the member the frame rolls for: off the network's controller nothing; the purge of one place, then the spawn's timer and the spawn.</summary>
    // orig: CheckFauna_ (genenc.c); as the original behaves (eax the member)
    public void Check(int member, in FaunaFrame frame)
    {
        if (!frame.RulesHere)
        {
            return;
        }
        Purge(1);
        if (state.Time > frame.FrameMs)
        {
            state.Time -= frame.FrameMs;
            return;
        }
        state.Time = FaunaState.SpawnMs;
        if (FreePlace() != -1)
        {
            Spawn(member, frame);
        }
    }

    /// <summary>
    /// The window of <paramref name="count"/> places moves on; every place's creature that is in play is taken out when it is gone, and within the window when
    /// it is not kept (AI flag 0x1000000) and no member is near.
    /// </summary>
    // orig: PurgeFaunaSlots_ (genenc.c)
    public void Purge(int count)
    {
        state.Index = (count + state.Index) % FaunaState.Slots;
        for (var p = 0; p < FaunaState.Slots; p++)
        {
            var mon = state.Creature[p];
            if (mon == -1 || creatures[mon].InUse == 0)
            {
                continue;
            }
            var c = creatures[mon];
            if ((c.AiFlags & CreatureFlags.Gone) != 0)
            {
                seams.Clear(mon);
                continue;
            }
            if ((c.AiFlags & CreatureFlags.VanishStarted) == 0 && p >= state.Index && state.Index + count > p && !world.Party.Any(m => Near(creatures[m].Position, c.Position)))
            {
                seams.Clear(mon);
            }
        }
    }

    // DeltaVec_ from the member to the creature, its length's bits against 32,768's
    private static bool Near(Vec3 member, Vec3 creature)
    {
        var d = VectorMath.Delta(member, creature);
        var length = (float)X87.Sqrt(VectorMath.Dot(d, d));
        return float.IsNaN(length) ? float.IsNegative(length) : length < NearReach;
    }

    /// <summary>The first place with no creature in play, -1 none.</summary>
    // orig: FindFaunaSlot_ (genenc.c)
    public int FreePlace()
    {
        for (var p = 0; p < FaunaState.Slots; p++)
        {
            var mon = state.Creature[p];
            if (mon == -1 || creatures[mon].InUse == 0)
            {
                return p;
            }
        }
        return -1;
    }

    // the spawn for the member: a spot (inside, a navigation point out of its sight; outdoors, the encounters' ring spot) and the heading back to it, the spot's
    // water, the column and the type; then groups of the type in the grid's cells, each group's first in the first cell with room and the spot's water, the
    // others in the next free cells that also (inside) see the spot, each after a member FindATarget_ picks; another group of the type half the time
    // orig: CheckFauna_ (genenc.c); as the original behaves
    private void Spawn(int mon, in FaunaFrame frame)
    {
        var body = world.CreatureObjects[mon].CollisionBase;
        var area = place.Areas.AreaAt(body);
        var interior = 0;
        var spot = default(Vec3);
        int yaw;
        if (area != -1)
        {
            if (frame.Spoke == ClosedSpoke && area == ClosedArea)
            {
                return;
            }
            interior = place.Interior(area);
            if (place.NavigationOutOfSight(body, interior) is not { } point)
            {
                return;
            }
            spot = point;
            var c = creatures[mon];
            yaw = CreatureMotion.Heading(X87.Chop(c.Position.X), X87.Chop(c.Position.Z), X87.Chop(spot.X), X87.Chop(spot.Z));
        }
        else if (!encounters.FindLocation(mon, ref spot, out yaw))
        {
            return;
        }
        var water = place.WaterAt(spot);
        if (water == 0 && area != -1 && frame.Spoke is 0 or 3 or 11)
        {
            return;
        }
        var kind = KindOf(water, frame);
        if (kind <= 0)
        {
            return;
        }
        Array.Clear(grid.Placed);
        var cell = Cell(0);
        var angles = new Vec3(0f, (yaw + HalfTurn) & StepMask, 0f);
        grid.PlaceIndex = 0;
        do
        {
            if (cell == PastTheOrder)
            {
                return;
            }
            if (!FirstCell(spot, interior, water, ref cell, out var at))
            {
                return;
            }
            var slot = FreePlace();
            if (slot == -1)
            {
                return;
            }
            var made = Make(slot, kind, at, angles, mon, cell);
            var size = dice.Roll(creatures[made].Type!.Appearing);
            var created = 1;
            cell = Cell(++grid.PlaceIndex);
            while (size > created && ConjureState.Places > grid.PlaceIndex)
            {
                if (grid.Placed[cell] == 0)
                {
                    at = place.Ground.AdjustBase(Summoning.GridPlace(spot, cell), 0f);
                    var fits = (interior == 0 || place.CanSee(interior, spot, at)) && place.SpaceFree(at, Room, interior) && place.WaterAt(at) == water;
                    if (fits)
                    {
                        slot = FreePlace();
                        if (slot == -1)
                        {
                            return;
                        }
                        mon = place.FindTarget(mon);
                        Make(slot, kind, at, angles, mon, cell);
                        created++;
                    }
                }
                cell = Cell(++grid.PlaceIndex);
            }
            if (random.Next(2) != 0)
            {
                kind = 0;
            }
        }
        while (kind > 0);
    }

    // the grid's cell at a place of the order; past the order's 26 words the original reads on into the encounters' globals: the word after them is gGenEncOff,
    // taken as a cell (a second group starts at place 25 and may go one further)
    // orig: _genSlot (genenc.c), _gGenEncOff (genenc.c)
    // DIVERGENCE: undefined-memory: the next places (gGenEncTime and on, as cells, the grid's marks written past its end) are not read: the spawn ends there; it
    // takes a group whose first creature stands in the cell after the order and a second draw for another group
    private int Cell(int index) => index < OrderLength ? Summoning.Order[index] : index == OrderLength ? encounterState.Off : PastTheOrder;

    // the type: a column drawn (in water, at night or by day) of the level's row; type 250 only half the time and never in levels 2 and 12; 0 none
    // orig: CheckFauna_ (genenc.c); as the original behaves
    // C: the clock is compared unsigned
    private int KindOf(int water, in FaunaFrame frame)
    {
        var night = (uint)frame.Clock < Dawn || (uint)frame.Clock > Dusk;
        var column = water != 0 ? random.Next(WaterColumns) + WaterColumn : night ? random.Next(NightColumns) + NightColumn : random.Next(DayColumns);
        var kind = tables.Fauna[frame.Spoke, column];
        if (kind <= 0)
        {
            return 0;
        }
        if (kind == HalfTimeKind && (random.Next(2) != 0 || frame.Spoke is NoHalfTimeSpokeA or NoHalfTimeSpokeB))
        {
            return 0;
        }
        return kind;
    }

    // the group's first creature: the first cell, from where the last group stopped, that has room and the spot's water
    // orig: CheckFauna_ (genenc.c); as the original behaves
    private bool FirstCell(Vec3 spot, int interior, int water, ref int cell, out Vec3 at)
    {
        while (true)
        {
            at = place.Ground.AdjustBase(Summoning.GridPlace(spot, cell), 0f);
            if (place.SpaceFree(at, Room, interior) && place.WaterAt(at) == water)
            {
                return true;
            }
            cell = Cell(++grid.PlaceIndex);
            if (ConjureState.Places <= grid.PlaceIndex)
            {
                return false;
            }
        }
    }

    // a creature in a free fauna place (a new creature slot the first time, the same one again after), with no flags, after the target; filed in the grid's
    // cell, the network told
    // orig: CheckFauna_ (genenc.c); as the original behaves
    private int Make(int slot, int kind, Vec3 at, Vec3 angles, int target, int cell)
    {
        int made;
        if (state.Creature[slot] == -1)
        {
            made = place.CreateCreature(kind, at, angles, target, 0);
            state.Creature[slot] = (short)made;
        }
        else
        {
            made = place.RecreateCreature(state.Creature[slot], kind, at, angles, target, 0);
        }
        grid.Placed[cell] = made;
        place.CreatureTold(made, target);
        return made;
    }
}
