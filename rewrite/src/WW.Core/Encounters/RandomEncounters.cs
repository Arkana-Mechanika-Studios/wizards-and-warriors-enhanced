using WW.Core.Characters;
using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Encounters;

/// <summary>The random encounters' timers and memory: when the next roll comes, the creatures they made (the slots a purge watches) and the names the party may track.</summary>
// orig: _gGenEncOff, _gGenEncTime, _gGenEncInterval, _gGenEncDistance, _gGenEncNextRoll
// orig: _gGenEncSlot, _gTrackMonster, _gTrackMonName (genenc.c), _gMonsterSpawnFreq (d6glob.c)
public sealed class EncounterState
{
    /// <summary>How many creatures the encounters keep track of.</summary>
    public const int Slots = 20;

    /// <summary>Milliseconds to the next roll (<c>gGenEncTime</c>): 0 at the start, so the first frame rolls.</summary>
    public int Time;

    /// <summary>Milliseconds between rolls (<c>gGenEncInterval</c>), as the image starts it.</summary>
    public int Interval = 10000;

    /// <summary>The steered member's walk between forced rolls (<c>gGenEncDistance</c>), as the image starts it.</summary>
    public int Distance = 6144;

    /// <summary>The calm after an encounter (<c>gGenEncNextRoll</c>), as the image starts it.</summary>
    public int NextRoll = 240000;

    /// <summary>Encounters are switched off (<c>gGenEncOff</c>), not 0.</summary>
    public int Off;

    /// <summary>How often encounters come, the game option (<c>gMonsterSpawnFreq</c>, 0 to 2).</summary>
    public int SpawnFrequency = 1;

    /// <summary>Where the purge's window of slots starts (<c>gGenEncIdx</c>): it moves on by the window each frame.</summary>
    // orig: _gGenEncIdx (genenc.c)
    public int PurgeIndex;

    /// <summary>The creature slot each encounter slot made, -1 none yet (words).</summary>
    public short[] Creature { get; } = [.. Enumerable.Repeat((short)-1, Slots)];

    /// <summary>The names of the types the last encounter made, one per group (<c>gTrackMonName</c>, <c>gTrackMonster</c>).</summary>
    public List<string> Tracked { get; } = [];
}

/// <summary>What a roll reads of the frame and the game.</summary>
/// <param name="FrameMs">The frame's milliseconds (<c>g_frameMS</c>).</param>
/// <param name="Spoke">The level (<c>gSpokeNumber</c>).</param>
/// <param name="RulesHere">Single play, or this machine controls the network game (<c>gMultiPlayer</c>, <c>gController</c>).</param>
/// <param name="MultiPlayer">A network game (<c>gMultiPlayer</c>): a member that is not up may still be the target.</param>
/// <param name="NpcStopTime">An NPC holds the world (<c>gNpcStopTime</c>), not 0.</param>
/// <param name="SpokeSixOpen">Level 6's encounters are on: the events' world state byte +0x601.</param>
// orig: RollForRandomEncounter_, GenerateEncounter_ (genenc.c); the globals they read
public readonly record struct EncounterFrame(int FrameMs, int Spoke, bool RulesHere, bool MultiPlayer, int NpcStopTime, bool SpokeSixOpen);

/// <summary>
/// Random encounters: every interval a 1 in 24 roll for the target member brings a group of a type from the level's tables (by the place, the tier rolled and
/// the water), placed in a 5 × 5 grid of cells around a spot 18,432 units out on a free heading (outdoors) or at a navigation point out of the target's sight
/// (inside), more groups following as the type's companions say; then the party may notice what came.
/// </summary>
// orig: RollForRandomEncounter_, GenerateEncounter_, FindGenEncLocation_, FindGenEncSlot_, FindEncTable_
// orig: TrackTheMonsters_ (genenc.c)
// as the original behaves; tests: WW.FunctionTests Replay2Adapters
public sealed class RandomEncounters(CreatureTable table, ObjectWorld world, Func<TerrainTiles?> terrain, Party party, CharacterSheet sheet, EncounterTables tables,
    EncounterState state, ConjureState grid, TrigTables trig, Damage damage, GameRandom random, IEncounterSeams seams)
{
    /// <summary>The rules in play (<see cref="RuleSets.GameRules.Classic"/> unless the walk sets them): a mod's spawn rates (LM-3).</summary>
    public RuleSets.GameRules GameRules { get; init; } = RuleSets.GameRules.Classic;

    // RollForRandomEncounter_: a 7 on Random_(24) makes an encounter, of any type, with the creature flag, over the whole grid
    private const int Die = 24, EncounterFace = 7, AnyKind = -1, CreatureFlag = 0x10, WholeGrid = 25;
    // GenerateEncounter_'s flag bits: 0x20 is always cleared, 0x40 when the spot is searched
    private const int ClearedFlag = 0x20, SearchedFlag = 0x40;
    private const int SpokeSix = 6, LandTables = 28, LandRows = 6, WaterRows = 4, WaterColumns = 3;
    private const int CommonTier = 60, RareTier = 90, PresetHardTier = 70;
    private const int HalfTurn = 0x200, StepMask = 0x3FF, CompanionChanceStep = 10;
    private const float Room = 544f;
    private const double Ring = 18432.0;
    private const float Apart = 17408f;
    private const double TileSize = 1024.0;
    // TrackTheMonsters_: trait 48 says line 33 a quarter of the time; else skill 20 gives ten percent a level, at most 90, for line 34
    private const int TrackerChance = 25, TraitLine = 33, SkillLine = 34, PerLevel = 10, MostSkillChance = 90;

    /// <summary>The headings tried for an outdoor spot, from the target's: ahead, then to each side, farther each time, behind last.</summary>
    // orig: _RadialDir (genenc.c)
    private static ReadOnlySpan<int> Headings => [0, 128, -128, -256, 256, 384, -384, 512];

    /// <summary>
    /// The roll for the member (the target of <c>FindATarget_</c>): nothing off the network's controller, with encounters off, for a member gone or (single play) not up,
    /// while an NPC holds the world; an unforced roll waits for its timer. The timers are set from the option, and a 7 in 24 makes an encounter, the long calm and the
    /// party's tracking.
    /// </summary>
    // orig: RollForRandomEncounter_ (genenc.c); as the original behaves (eax the member, edx forced)
    // C: the timers SetSpawnFreq_ sets are written out inline; the encounter's spot is a local the search writes
    public void Roll(int mon, bool force, in EncounterFrame frame)
    {
        if (!frame.RulesHere || state.Off != 0)
        {
            return;
        }
        var c = table[mon];
        if (c.InUse == 0 || (!frame.MultiPlayer && c.DeathState != 0))
        {
            return;
        }
        if (!force)
        {
            if (frame.NpcStopTime != 0)
            {
                return;
            }
            if (frame.FrameMs < state.Time)
            {
                state.Time -= frame.FrameMs;
                return;
            }
        }
        SetTimers();
        state.Time = state.Interval;
        if (random.Next(Die) != EncounterFace)
        {
            return;
        }
        var spot = default(Vec3);
        Generate(mon, ref spot, preset: false, AnyKind, CreatureFlag, WholeGrid, frame);
        state.Time = state.NextRoll;
        Track();
    }

    // orig: RollForRandomEncounter_ (genenc.c); the timers set as the option says (Timers)
    private void SetTimers() => (state.Distance, state.NextRoll, state.Interval) = Timers(state.SpawnFrequency, GameRules);

    /// <summary>
    /// The option's three timers (the walk between forced rolls, the calm after an encounter, the milliseconds between rolls): few (0), normal (1 and any
    /// other), many (2); Ludmeister's mod (switch LM-3) one step more often.
    /// </summary>
    // orig: RollForRandomEncounter_ (genenc.c); the inline copy of SetSpawnFreq_ (genenc.c)
    // Ludmeister's mod v1.1: its RollForRandomEncounter_'s three constant sets, read from its deep6.exe: few the original's normal, normal its many, many a step past
    public static (int Distance, int NextRoll, int Interval) Timers(int spawnFrequency, RuleSets.GameRules rules) =>
        (rules.IsOn(RuleSets.RuleSwitches.ModSpawnRatesStepUp), spawnFrequency) switch
        {
            (false, 0) => (12288, 360000, 20000),
            (false, 2) => (4096, 180000, 6000),
            (false, _) => (6144, 240000, 10000),
            (true, 0) => (6144, 240000, 10000),
            (true, 2) => (2048, 144000, 4000),
            (true, _) => (4096, 180000, 6000),
        };

    /// <summary>
    /// An encounter for the member: at <paramref name="where"/> when <paramref name="preset"/>, else at a spot searched (written to <paramref name="where"/>); of
    /// <paramref name="kind"/>, or (-1) of a type from the tables; each creature made with <paramref name="flags"/> (0x20 cleared, 0x10 added); over the first
    /// <paramref name="maxCells"/> cells of the grid (1 to 25, else 25).
    /// </summary>
    // orig: GenerateEncounter_ (genenc.c)
    // as the original behaves (eax the member, edx the spot, ebx preset, ecx the type, the stack words the flags and the cells)
    // DIVERGENCE: undefined-memory: the companion chance adds the previous group's (the stack word +0x50), which the original never sets before the first group whose
    // type has a companion percent; here it starts at 0
    public void Generate(int mon, ref Vec3 where, bool preset, int kind, int flags, int maxCells, in EncounterFrame frame)
    {
        state.Tracked.Clear();
        var singleOnly = false;
        if (!frame.RulesHere || FreeSlot() == -1)
        {
            return;
        }
        if (maxCells <= 0 || maxCells > ConjureState.Places)
        {
            maxCells = ConjureState.Places;
        }
        flags &= ~ClearedFlag;
        var (found, area, interior, yaw) = Spot(mon, ref where, preset, frame, ref singleOnly, ref flags);
        if (!found)
        {
            return;
        }
        var water = seams.WaterAt(where);
        var center = where;
        var chance = random.Next(100);
        var tier = chance < CommonTier ? 0 : chance >= RareTier ? 2 : 1;
        if (kind == AnyKind)
        {
            kind = KindOf(where, area, water, tier, frame.Spoke);
            if (kind <= 0)
            {
                return;
            }
        }
        if (preset)
        {
            tier = random.Next(100) >= PresetHardTier ? 2 : 1;
        }
        Array.Clear(grid.Placed);
        var cell = Summoning.Order[0];
        grid.PlaceIndex = 0;
        var angles = new Vec3(0f, (yaw + HalfTurn) & StepMask, 0f);
        var waves = 0;
        var createFlags = flags | CreatureFlag;
        var bonus = CompanionChanceStep * (tier + 1);
        var previousChance = 0;
        if (kind <= 0)
        {
            return;
        }
        do
        {
            bonus -= CompanionChanceStep;
            waves++;
            if (!FirstOfGroup(where, interior, water, maxCells, ref cell, out var place))
            {
                return;
            }
            var made = Make(kind, place, angles, mon, createFlags, cell);
            if (made == -1)
            {
                return;
            }
            var type = table[made].Type ?? throw new InvalidOperationException($"creature {made} was made without a type");
            state.Tracked.Add(type.Name);
            if (singleOnly)
            {
                return;
            }
            var size = damage.Roll(type.Appearing);
            if (size > 1)
            {
                size += random.Next(tier);
            }
            if (!Followers(kind, center, where, interior, water, angles, createFlags, maxCells, size, ref mon, ref cell))
            {
                return;
            }
            kind = 0;
            if (grid.PlaceIndex < maxCells && waves < tier + 1)
            {
                var companionChance = type.Companions.Percent != 0 ? previousChance + type.Companions.Percent + bonus : 0;
                previousChance = companionChance;
                if (random.Next(100) < companionChance)
                {
                    mon = seams.FindTarget(mon);
                    kind = type.Companions.Kind;
                    if (type.Companions.OtherKind != 0 && random.Next(2) != 0)
                    {
                        kind = type.Companions.OtherKind;
                    }
                }
            }
        }
        while (kind > 0);
    }

    // the spot and the heading the group faces back along: preset, or level 6's rule, then an outdoor ring spot or an interior navigation point out of sight
    // orig: GenerateEncounter_ (genenc.c); as the original behaves
    private (bool Found, int Area, int Interior, int Yaw) Spot(int mon, ref Vec3 where, bool preset, in EncounterFrame frame, ref bool singleOnly, ref int flags)
    {
        int area, interior = 0, yaw;
        if (preset)
        {
            area = seams.Areas.AreaAt(where);
            if (area != -1)
            {
                interior = seams.Interior(area);
            }
            return (true, area, interior, X87.Chop(table[mon].Angle));
        }
        if (frame.Spoke == SpokeSix)
        {
            singleOnly = true;
            if (!frame.SpokeSixOpen || random.Next(2) != 0)
            {
                return (false, -1, 0, 0);
            }
        }
        flags &= ~SearchedFlag;
        var body = world.CreatureObjects[mon].CollisionBase;
        area = seams.Areas.AreaAt(body);
        if (area == -1)
        {
            return FindLocation(mon, ref where, out yaw) ? (true, area, 0, yaw) : (false, area, 0, 0);
        }
        interior = seams.Interior(area);
        if (seams.NavigationOutOfSight(body, interior) is not { } point)
        {
            return (false, area, interior, 0);
        }
        where = point;
        var c = table[mon];
        yaw = CreatureMotion.Heading(X87.Chop(c.Position.X), X87.Chop(c.Position.Z), X87.Chop(where.X), X87.Chop(where.Z));
        return (true, area, interior, yaw);
    }

    // a type from the tables: in water by the level's row and column (column drawn first), on land by the place's table, a row and the tier; 0 none
    // orig: GenerateEncounter_ (genenc.c); as the original behaves
    private int KindOf(Vec3 where, int area, int water, int tier, int spoke)
    {
        if (water != 0)
        {
            var column = random.Next(WaterColumns);
            var row = random.Next(WaterRows);
            return tables.Water[spoke, row, column];
        }
        var t = FindTable(where, area, spoke);
        if (t <= 0 || t >= LandTables)
        {
            return 0;
        }
        return tables.Land[t, random.Next(LandRows), tier];
    }

    // the group's first creature: the first cell, from where the last group stopped, that has room and the spot's water
    // orig: GenerateEncounter_ (genenc.c); as the original behaves
    private bool FirstOfGroup(Vec3 where, int interior, int water, int maxCells, ref int cell, out Vec3 place)
    {
        while (true)
        {
            place = seams.Ground.AdjustBase(Summoning.GridPlace(where, cell), 0f);
            if (seams.SpaceFree(place, Room, interior) && seams.WaterAt(place) == water)
            {
                return true;
            }
            cell = Summoning.Order[++grid.PlaceIndex];
            if (maxCells <= grid.PlaceIndex)
            {
                return false;
            }
        }
    }

    // the group's other creatures, each in the next free cell with room, the spot's water and (inside) in sight of the spot, each after a member FindATarget_ picks;
    // false when no encounter slot is free
    // orig: GenerateEncounter_ (genenc.c); as the original behaves
    private bool Followers(int kind, Vec3 center, Vec3 where, int interior, int water, Vec3 angles, int flags, int maxCells, int size, ref int mon, ref int cell)
    {
        var created = 1;
        cell = Summoning.Order[++grid.PlaceIndex];
        while (created < size && maxCells > grid.PlaceIndex)
        {
            if (grid.Placed[cell] == 0)
            {
                var place = seams.Ground.AdjustBase(Summoning.GridPlace(where, cell), 0f);
                var fits = (interior == 0 || seams.CanSee(interior, center, place)) && seams.SpaceFree(place, Room, interior) && seams.WaterAt(place) == water;
                if (fits)
                {
                    if (FreeSlot() == -1)
                    {
                        return false;
                    }
                    mon = seams.FindTarget(mon);
                    Make(kind, place, angles, mon, flags, cell);
                    created++;
                }
            }
            cell = Summoning.Order[++grid.PlaceIndex];
        }
        return true;
    }

    // a creature in a free encounter slot (a new creature slot the first time, the same one again after), placed in the grid, the network told; -1 when no slot is free
    // orig: GenerateEncounter_ (genenc.c); as the original behaves
    // C: the followers' search for a slot comes before FindATarget_ (Followers); the first's after the place
    private int Make(int kind, Vec3 place, Vec3 angles, int target, int flags, int cell)
    {
        var slot = FreeSlot();
        if (slot == -1)
        {
            return -1;
        }
        int made;
        if (state.Creature[slot] == -1)
        {
            made = seams.CreateCreature(kind, place, angles, target, flags);
            state.Creature[slot] = (short)made;
        }
        else
        {
            made = seams.RecreateCreature(state.Creature[slot], kind, place, angles, target, flags);
        }
        grid.Placed[cell] = made;
        seams.CreatureTold(made, target);
        return made;
    }

    /// <summary>
    /// An event's creature: one of a type at a place, turned, after a target, in a free encounter slot, if a body of <paramref name="margin"/> has room
    /// there; the flags lose bit 0x20 and gain 0x10.
    /// </summary>
    // orig: SpawnMonster_ (genenc.c); as the original behaves (eax target, edx place, ebx angles, ecx type, the stack words the margin and the flags)
    // C: the flags' low byte is cleared of 0x20 in the caller's stack word before the slot search; the network's test (gMultiPlayer) is not single play's
    public void Spawn(int target, Vec3 at, Vec3 angles, int kind, float margin, int flags)
    {
        flags = (flags & ~SpawnClearedFlag) | ChestFlags;
        var slot = FreeSlot();
        if (slot == -1)
        {
            return;
        }
        var area = seams.Areas.AreaAt(at);
        if (!seams.SpaceFree(at, margin, area == -1 ? 0 : seams.Interior(area)))
        {
            return;
        }
        seams.CreatureTold(Made(slot, kind, at, angles, target, flags), target);
    }

    /// <summary>A trapped box's creature: one of a type at a place, after the member who opened it; made even when no encounter slot is free (and then kept in none). Its slot.</summary>
    // orig: ChestMonster_ (genenc.c); as the original behaves (eax target, edx place, ebx angles, ecx type)
    public int ChestCreature(int target, Vec3 at, Vec3 angles, int kind)
    {
        var slot = FreeSlot();
        var made = slot == -1 ? seams.CreateCreature(kind, at, angles, target, ChestFlags) : Made(slot, kind, at, angles, target, ChestFlags);
        seams.CreatureTold(made, target);
        return made;
    }

    // a creature in an encounter slot: a new one the first time (the slot keeps it), the slot's own again after
    private int Made(int slot, int kind, Vec3 at, Vec3 angles, int target, int flags)
    {
        if (state.Creature[slot] != -1)
        {
            return seams.RecreateCreature(state.Creature[slot], kind, at, angles, target, flags);
        }
        var made = seams.CreateCreature(kind, at, angles, target, flags);
        state.Creature[slot] = (short)made;
        return made;
    }

    private const int SpawnClearedFlag = 0x20, ChestFlags = 0x10;
    // orig: FindBanishDest_ (genenc.c); the doubles
    private const double BanishLift = 512.0, BanishMargin = 32.0;

    /// <summary>
    /// Where a banished creature goes: inside an interior a navigation point out of its sight, outdoors an encounter's ring spot; set on the ground from 512
    /// above, with room for its body and 32 more, and in water as it is or on land as it is. False when none is found (the place may be written all the same).
    /// </summary>
    // orig: FindBanishDest_ (genenc.c); as the original behaves (eax the creature, edx the place, written)
    // C: the creature's area is its collision base's (gMonster.gobj +0x50); the margin is its model's radius (+0x69C) plus 32, stored as a float
    public bool BanishPlace(int mon, ref Vec3 place)
    {
        var body = world.CreatureObjects[mon];
        var area = seams.Areas.AreaAt(body.CollisionBase);
        var interior = 0;
        bool found;
        if (area != -1)
        {
            interior = seams.Interior(area);
            var point = seams.NavigationOutOfSight(body.CollisionBase, interior);
            found = point is not null;
            place = point ?? place;
        }
        else
        {
            found = FindLocation(mon, ref place, out _);
        }
        if (!found)
        {
            return false;
        }
        var water = seams.WaterAt(table[mon].Position);
        place = seams.Ground.AdjustBase(place with { Y = (float)(place.Y + BanishLift) }, 0f);
        return seams.SpaceFree(place, (float)(body.ModelRadius + BanishMargin), interior) && seams.WaterAt(place) == water;
    }

    /// <summary>The first encounter slot that is free (never used, or its creature no longer in use), or -1.</summary>
    // orig: FindGenEncSlot_ (genenc.c); as the original behaves
    public int FreeSlot()
    {
        for (var i = 0; i < EncounterState.Slots; i++)
        {
            if (state.Creature[i] == -1 || table[state.Creature[i]].InUse == 0)
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>
    /// An outdoor spot for an encounter: 18,432 units from the member along its heading turned by each of eight offsets in turn, on the map, on the ground, with
    /// room, and 17,408 units or more from every member across. The spot is written at each try, the heading too.
    /// </summary>
    // orig: FindGenEncLocation_ (genenc.c); as the original behaves (eax the member, edx the spot, ebx the heading)
    // C: the spot is 0 high before the ground is found; the distance is a float compared as an int (>= 17408.0f keeps it; a NaN keeps it too)
    public bool FindLocation(int mon, ref Vec3 at, out int heading)
    {
        var c = table[mon];
        var facing = X87.Chop(c.Angle);
        heading = 0;
        foreach (var offset in Headings)
        {
            var dir = (facing + offset) & StepMask;
            heading = dir;
            at = new Vec3((float)(trig.Sine(dir) * Ring + c.Position.X), 0f, (float)(Ring * trig.Cosine(dir) + c.Position.Z));
            var ok = Summoning.OnMap(terrain(), at);
            if (ok)
            {
                at = seams.Ground.AdjustBase(at, 0f);
                ok = seams.SpaceFree(at, Room, 0);
            }
            for (var i = 0; ok && i < world.Party.Count; i++)
            {
                var member = table[world.Party[i]].Position;
                var d = VectorMath.Delta(at, new Vec3(member.X, at.Y, member.Z));
                var length = (float)X87.Sqrt(VectorMath.Dot(d, d));
                ok = !X87.BitsBelow(length, Apart);
            }
            if (ok)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// The land table for a place: a box of the level's areas that holds it (in its interior, the box from the interior's origin) wins; else the last whole-area entry
    /// for its interior or for any; 0 none.
    /// </summary>
    // orig: FindEncTable_ (genenc.c); as the original behaves (eax the place, edx its place in the BSP list)
    // C: the box is scaled by 1024 to floats, the interior's origin added in floats; a place in it is at or above the low corner and below the high one (a NaN is out)
    public int FindTable(Vec3 at, int area, int spoke)
    {
        var fallback = 0;
        foreach (var e in tables.Areas)
        {
            if (e.Spoke != spoke)
            {
                continue;
            }
            if (!e.HasBox)
            {
                if (area == e.Area || e.Area == -1)
                {
                    fallback = e.Table;
                }
                continue;
            }
            if (area != e.Area)
            {
                continue;
            }
            var lo = Scaled(e.Min);
            var hi = Scaled(e.Max);
            if (area >= 0)
            {
                if (seams.InteriorOrigin(area) is not { } origin)
                {
                    continue;
                }
                lo = new Vec3(origin.X + lo.X, origin.Y + lo.Y, origin.Z + lo.Z);
                hi = new Vec3(origin.X + hi.X, origin.Y + hi.Y, origin.Z + hi.Z);
            }
            if (at.X >= lo.X && at.Y >= lo.Y && at.Z >= lo.Z && !(at.X >= hi.X) && !(at.Y >= hi.Y) && !(at.Z >= hi.Z))
            {
                return e.Table;
            }
        }
        return fallback;
    }

    // a box corner in tiles to world units, each rounded to a float
    private static Vec3 Scaled(Vec3 tiles) => new((float)(tiles.X * TileSize), (float)(tiles.Y * TileSize), (float)(tiles.Z * TileSize));

    /// <summary>For each type the last encounter made, the party in order: a member with the tracker's trait says so a quarter of the time; else a member's tracking skill gives ten percent a level (at most 90). The first who speaks ends that type.</summary>
    // orig: TrackTheMonsters_ (genenc.c); as the original behaves
    public void Track()
    {
        foreach (var name in state.Tracked)
        {
            foreach (var member in world.Party)
            {
                if (sheet.HasTrait(member, (int)Trait.Bloodscent) && random.Next(100) < TrackerChance)
                {
                    seams.Say(member, TraitLine, name);
                    break;
                }
                var chance = PerLevel * party[member]!.SkillLevel(Skill.Scout);
                chance = chance > MostSkillChance ? MostSkillChance : chance;
                if (random.Next(100) < chance)
                {
                    seams.Say(member, SkillLine, name);
                    break;
                }
            }
        }
    }
}
