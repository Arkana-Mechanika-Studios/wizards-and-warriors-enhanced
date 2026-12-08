using WW.Content.ExeTables;
using WW.Core;

namespace WW.Content.Objects;

/// <summary>
/// One record of a level's object lists that a level never visited makes something of: a prop, an item or a creature, with its object number, its slot and
/// its world place (the list's place plus its building's origin).
/// </summary>
/// <param name="Number">Its object number (an index of <c>gOBJTag</c>): the list's first number plus the record's index in the file.</param>
/// <param name="Kind">Prop, item or monster.</param>
/// <param name="TypeId">Its row in the prop, item or monster table (the record's three digits).</param>
/// <param name="Position">Its world place.</param>
/// <param name="Rotation">The record's angles.</param>
/// <param name="Parameter">The record's byte 32, sign-extended: a creature's entry flags; a prop's mine group on level 5 (the ore piles).</param>
/// <param name="StartsOff">The record's byte 35 is not 0: a prop starts switched off (its object's +0x7D is 0).</param>
/// <param name="Slot">Its slot: the terrain object's (<c>gTerrObjN</c>) for a prop or an item, the creature's (<c>gCreaturesN</c>) for a monster.</param>
// orig: LoadTerrainObjects_, LoadBspObjects_ (scenload.c); one pass of their loop, as the original behaves
public readonly record struct LevelObjectEntry(int Number, ObjectKind Kind, int TypeId, Vec3 Position, Vec3 Rotation, int Parameter, bool StartsOff, int Slot);

/// <summary>
/// A mine group of a building's list (level 5): its props (the records whose byte 32 names the group), head first as <c>AddPropToMineGrup_</c> chains them,
/// and the items the group's table places on them, in their slots: each item goes on a prop drawn among those left (<c>Random_</c> of their count) and that
/// prop is taken out. The draws come after the list's last record, in group order (<see cref="LevelObjects.MineGroups"/>).
/// </summary>
/// <param name="Group">The group's number (1 to 15).</param>
/// <param name="PropSlots">The group's props' terrain slots, the last added first.</param>
/// <param name="Items">The items placed, in order: each one's terrain slot (<c>gTerrObjN</c> as it is made) and kind.</param>
/// <param name="AfterEntry">How many entries of <see cref="LevelObjects.Entries"/> the load made before the group's draws.</param>
// orig: AddPropToMineGrup_, MakeMineGrup_, CreateMineGrups_ (minegrup.c)
public sealed record MineGroup(int Group, IReadOnlyList<int> PropSlots, IReadOnlyList<(int Slot, int Kind)> Items, int AfterEntry);

/// <summary>What the object lists of a level never visited leave: the entries in their load's order, the object numbers' tags and the lists' first numbers.</summary>
/// <param name="Entries">The props, items and creatures in the order the lists load them.</param>
/// <param name="ObjectTags">Each object number's tag (<c>gOBJTag</c>, 5,360 words): 0 for a record that makes nothing.</param>
/// <param name="BspObjectFirst">Each BSP slot's first object number (<c>gBspObjFirst</c>, 16 words).</param>
/// <param name="BspObjectNext">The next free object number after the lists (<c>gBspObjNext</c>).</param>
/// <param name="ObjectCount">The terrain object table's size after the lists (<c>gTerrObjN</c>).</param>
/// <param name="CreatureCount">The creature slots in play after the lists (<c>gCreaturesN</c>).</param>
// new: the globals LoadTerrainObjects_ and LoadBspObjects_ (scenload.c) write, as plain data
public sealed record LevelObjects(IReadOnlyList<LevelObjectEntry> Entries, int[] ObjectTags, int[] BspObjectFirst, int BspObjectNext, int ObjectCount, int CreatureCount)
{
    /// <summary>The mine groups the lists made (level 5's ore piles), in their draws' order; empty on any other level.</summary>
    public IReadOnlyList<MineGroup> MineGroups { get; init; } = [];
}

/// <summary>
/// The object lists of a level never visited, as <c>LoadSpokeSegment_</c> loads them when the level has no segment: an outdoor level's terrain list
/// (<c>SPOKEnn.TOL</c>), then each of its buildings' lists; a dungeon's buildings' lists, from slot 1. The game's files are read by the caller.
/// </summary>
// orig: LoadSpokeSegment_ (d6spoke.c); its jump table after SegRead_Segment_ answers -1: levels 0, 3 and 11 call LoadTerrainObjects_
// and LoadAllBspObjects_, the others LoadBspObjects_ for each of their BSPs from slot 1, gBspObjFirst[0] set to 0 first
// orig: LoadAllBspObjects_ (scenload.c); LoadBspObjects_ for each of the gTerrBspsN BSPs, from slot 0
public static class LevelObjectLoad
{
    /// <summary>The first creature slot after the party's (<c>InitWorldObjects_</c> sets <c>gCreaturesN</c> to 6).</summary>
    public const int FirstCreatureSlot = 6;

    /// <summary>The level whose buildings' props are grouped by their byte 32 (<c>LoadBspObjects_</c>'s test of <c>gSpokeNumber</c>).</summary>
    public const int MineLevel = 5;

    /// <summary>The words of <c>gOBJTag</c> and of <c>gBspObjFirst</c>.</summary>
    public const int ObjectTagWords = 5360, BspSlots = 16;

    // the tags' kinds (ObjectRef's high bits): an item, a prop, a creature
    private const int ItemTag = 0x40000000, PropTag = 0x08000000, CreatureTag = 0x20000000;

    /// <summary>The name of a building's object list (<c>LoadBspObjects_</c>'s sprintf of <c>"%s.BOL"</c>).</summary>
    // orig: LoadBspObjects_ (scenload.c); its format
    public static string ListFile(string bsp) => bsp + ".BOL";

    /// <summary>
    /// The lists loaded in order: <paramref name="terrain"/> first where the level is outdoors (null for a dungeon), then each building's list with its
    /// slot and origin. The terrain objects' slots start at <paramref name="firstObject"/> (after the foliage list's trees, <c>gTerrObjN</c>). On
    /// <see cref="MineLevel"/> the buildings' props are put in mine groups, and each building's groups take their items' slots after its list.
    /// </summary>
    public static LevelObjects Load(ObjectList? terrain, IReadOnlyList<(int Slot, ObjectList? List, Vec3 Origin)> buildings, int firstObject, int spoke,
        MineGroupTable mines)
    {
        var state = new State(firstObject, spoke, mines);
        if (terrain is not null)
        {
            Terrain(state, terrain);
        }
        foreach (var (slot, list, origin) in buildings)
        {
            Building(state, slot, list, origin);
        }
        return new LevelObjects(state.Entries, state.Tags, state.First, state.Next, state.Objects, state.Creatures) { MineGroups = state.Mines };
    }

    // the globals the lists write; InitWorldObjects_ zeroed them (gCreaturesN 6)
    // orig: InitWorldObjects_ (scenload.c)
    private sealed class State(int firstObject, int spoke, MineGroupTable mines)
    {
        public int Spoke { get; } = spoke;
        public MineGroupTable Table { get; } = mines;
        public List<MineGroup> Mines { get; } = [];
        public List<LevelObjectEntry> Entries { get; } = [];
        public int[] Tags { get; } = new int[ObjectTagWords];
        public int[] First { get; } = new int[BspSlots];
        public int Next { get; set; }
        public int Objects { get; set; } = firstObject;
        public int Creatures { get; set; } = FirstCreatureSlot;
    }

    // the terrain list: gBspObjNext becomes its count (the header record's word, itself counted); record n has object number n
    // orig: LoadTerrainObjects_ (scenload.c); as the original behaves: no origin is added, no mine group is kept
    private static void Terrain(State s, ObjectList list)
    {
        s.Next = list.Records.Count + 1;
        foreach (var r in list.Records)
        {
            Record(s, r, r.Tag, r.Position);
        }
    }

    // a building's list: its first object number is gBspObjNext, which grows by the list's count; each record's place is moved by the building's origin
    // (Vec3_AddVec3_: three float sums); a slot whose list is missing keeps its first number and loads nothing
    // orig: LoadBspObjects_ (scenload.c); as the original behaves
    // on level 5 a prop whose byte 32 is above 0 joins that mine group (InitMineGrups_ empties the groups at the list's start); after the list the groups
    // place their items when any prop was added (a byte 32 of 16 or more counts, though it joins no group)
    // orig: LoadBspObjects_ (scenload.c)
    private static void Building(State s, int slot, ObjectList? list, Vec3 origin)
    {
        s.First[slot] = s.Next;
        if (list is null)
        {
            return;
        }
        var first = s.Next;
        s.Next += list.Records.Count + 1;
        var groups = new List<int>?[MineGroupTable.Count];
        var grouped = false;
        foreach (var r in list.Records)
        {
            var objectSlot = s.Objects;
            Record(s, r, first + r.Tag, new Vec3(r.Position.X + origin.X, r.Position.Y + origin.Y, r.Position.Z + origin.Z));
            if (r.Kind == ObjectKind.Prop && (sbyte)r.Parameter > 0 && s.Spoke == MineLevel)
            {
                AddToGroup(groups, objectSlot, (sbyte)r.Parameter);
                grouped = true;
            }
        }
        if (grouped)
        {
            MakeGroups(s, groups);
        }
    }

    // a prop put at the head of group g's chain (1 to 15; another number joins none)
    // orig: AddPropToMineGrup_ (minegrup.c)
    private static void AddToGroup(List<int>?[] groups, int propSlot, int g)
    {
        if (g >= 1 && g < MineGroupTable.Count)
        {
            (groups[g] ??= []).Insert(0, propSlot);
        }
    }

    // each group with props places its table's items, one item a prop, until the table ends (an item or count of 0) or its props run out; each item takes the
    // next terrain slot; which prop it goes on is the walk's draw
    // orig: CreateMineGrups_, MakeMineGrup_ (minegrup.c)
    private static void MakeGroups(State s, List<int>?[] groups)
    {
        for (var g = 0; g < MineGroupTable.Count; g++)
        {
            if (groups[g] is not { Count: > 0 } props)
            {
                continue;
            }
            var items = new List<(int, int)>();
            foreach (var (kind, count) in s.Table.Items[g])
            {
                if (kind == 0 || count == 0)
                {
                    break;
                }
                for (var j = 0; j < count && items.Count < props.Count; j++)
                {
                    items.Add((s.Objects++, kind));
                }
            }
            s.Mines.Add(new MineGroup(g, props, items, s.Entries.Count));
        }
    }

    // one record: its tag cleared, then an item, a prop or a monster made in the next slot and its tag set; any other letter makes nothing
    // orig: LoadBspObjects_ (scenload.c)
    private static void Record(State s, ObjectRecord r, int number, Vec3 at)
    {
        var parameter = (sbyte)r.Parameter;
        switch (r.Kind)
        {
            case ObjectKind.Item:
                s.Entries.Add(new LevelObjectEntry(number, r.Kind, r.TypeId, at, r.Rotation, parameter, false, s.Objects));
                s.Tags[number] = ItemTag + s.Objects++;
                break;
            case ObjectKind.Prop:
                s.Entries.Add(new LevelObjectEntry(number, r.Kind, r.TypeId, at, r.Rotation, parameter, r.Extra35 != 0, s.Objects));
                s.Tags[number] = PropTag + s.Objects++;
                break;
            case ObjectKind.Monster:
                s.Entries.Add(new LevelObjectEntry(number, r.Kind, r.TypeId, at, r.Rotation, parameter, false, s.Creatures));
                s.Tags[number] = CreatureTag + s.Creatures++;
                break;
            default:
                s.Tags[number] = 0;
                break;
        }
    }
}
