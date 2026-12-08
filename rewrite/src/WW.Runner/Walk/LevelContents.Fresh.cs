using WW.Content;
using WW.Content.ExeTables;
using WW.Content.Objects;
using WW.Content.Records;
using WW.Content.Saves;
using WW.Content.Triggers;
using WW.Core;
using WW.Core.Composition;
using WW.Core.Physics;
using WW.Core.World;
using WW.Runner.Assets;
using ObjectKind = WW.Content.Objects.ObjectKind;

namespace WW.Runner.Walk;

// new: LevelContents for a level never visited: its object lists read and loaded (LevelObjectLoad), the segment they leave, and their props, items and
// creatures as the world makes them
public static partial class LevelContents
{
    private const int ExemptItem = 0xC4;            // LoadItemObject_: kind 196 is placed with flags 0 whatever its caller asks
    private const float ItemOutdoorLift = 128f;     // LoadItemObject_: D6_AdjustBase_ with 128.0 (0x43000000) for an item on the open ground at height 0

    /// <summary>
    /// The object lists of level <paramref name="spoke"/> loaded as <c>LoadSpokeSegment_</c> loads them when the level has no segment, and the segment they
    /// leave (the walk writes the level over it): an outdoor level's terrain list and then each building's list, a dungeon's buildings' from slot 1.
    /// </summary>
    // orig: LoadSpokeSegment_ (d6spoke.c); its jump table: levels 0, 3 and 11 LoadTerrainObjects_ of SPOKEnn.TOL and LoadAllBspObjects_
    // orig: LoadStaticObjects_ (scenload.c): the trees take the terrain objects' first slots (gFirstTerrObject is their count)
    public static (LevelObjects Lists, LevelSegment Segment) Fresh(int spoke, IGameFiles files, InteriorMap interiors, MineGroupTable mines)
    {
        var name = $"SPOKE{spoke:00}";
        var outdoor = spoke is 0 or 3 or 11;
        var terrain = outdoor && files.Exists(name + ".TOL") ? ObjectListReader.Parse(files.Read(name + ".TOL")) : null;
        var buildings = new List<(int, ObjectList?, Vec3)>();
        for (var slot = outdoor ? 0 : 1; slot < interiors.Interiors.Count; slot++)
        {
            var placed = interiors.Interiors[slot];
            var file = LevelObjectLoad.ListFile(placed.Name);
            buildings.Add((slot, files.Exists(file) ? ObjectListReader.Parse(files.Read(file)) : null, placed.Origin));
        }
        var trees = files.Exists(name + ".FOL") ? ObjectListReader.Parse(files.Read(name + ".FOL")).Records.Count(r => r.Kind == ObjectKind.Foliage) : 0;
        var lists = LevelObjectLoad.Load(terrain, buildings, trees, spoke, mines);
        return (lists, FreshSegment.Of(spoke, lists, trees, TrapRecords(spoke, files)));
    }

    // the trap file's records as a segment keeps them (InitSpokeTraps_ read them; nothing ran over them yet)
    // orig: InitSpokeTraps_ (traps.c); SegWrite_EventData_ (segwrite.c) writes their run-time fields
    private static List<SavedTrap> TrapRecords(int spoke, IGameFiles files)
    {
        var file = $"D6TRAP{spoke:00}.DAT";
        return !files.Exists(file) ? [] :
            [.. TrapReader.Read(files.Read(file)).Select((t, i) => new SavedTrap(i, t.Kinds, t.Kind, t.State, t.Inspected, t.SetOffs, [.. t.Ratings]))];
    }

    // the lists' entries in order: a prop (LoadPropObject_ with 1) or an item (LoadItemObject_ with 3) placed and its animated textures' draws, a creature's
    // entry (MonsterEntry_ with the record's byte 32) and its model for the scene
    // orig: LoadBspObjects_, LoadTerrainObjects_ (scenload.c)
    private static List<StartingEntry> FreshEntries(LevelObjects lists, IGameFiles files, RecordTable<PropRecord> props, RecordTable<MonsterRecord> monsters, GameExeTables tables,
        ModelCache models, Dictionary<int, float> radii, List<ScenicObject> objects, Dictionary<int, StartingProp> kinds, Dictionary<int, ScenicCreature> drawn)
    {
        RecordTable<ItemRecord>? items = null;
        var entries = new List<StartingEntry>();
        foreach (var e in lists.Entries)
        {
            switch (e.Kind)
            {
                case ObjectKind.Prop:
                    entries.Add(new StartingEntry(FreshProp(e, files, props[e.TypeId], tables, models, radii, objects), null));
                    kinds[e.Slot] = Kind(e.TypeId, props[e.TypeId]);
                    break;
                case ObjectKind.Item:
                    items ??= ItemDatabase.Parse(files.Read(ItemFile));
                    entries.Add(new StartingEntry(FreshItem(e, items[e.TypeId], files, tables, models, objects), null));
                    break;
                default:
                    entries.Add(new StartingEntry([], new StartingCreatureEntry(e.Slot, e.TypeId, e.Position, e.Rotation, e.Parameter)));
                    drawn[e.Slot] = new ScenicCreature(ModelName(monsters[e.TypeId], tables), 0);
                    break;
            }
        }
        foreach (var g in lists.MineGroups.GroupBy(g => g.AfterEntry))
        {
            items ??= ItemDatabase.Parse(files.Read(ItemFile));
            var last = g.Key - 1;
            entries[last] = entries[last] with { Mines = [.. g.Select(m => MineGroupOf(m, lists, items, files, tables))] };
        }
        return entries;
    }

    // a mine group's draws as the world makes them after its building's last record: its props (and their listed places), its items' slots, kinds and the
    // animated textures' frame counts of their models (LoadItemObject_'s SetPropAnt_)
    // orig: MakeMineGrup_ (minegrup.c)
    private static StartingMineGroup MineGroupOf(MineGroup m, LevelObjects lists, RecordTable<ItemRecord> items, IGameFiles files, GameExeTables tables)
    {
        var places = lists.Entries.Where(e => e.Kind == ObjectKind.Prop).ToDictionary(e => e.Slot, e => e.Position);
        return new StartingMineGroup(m.PropSlots, [.. m.PropSlots.Select(slot => places[slot])],
            [.. m.Items.Select(i => (i.Slot, i.Kind, ItemTextureFrames(items[i.Kind], files, tables)))]);
    }

    // an item model's animated textures' frame counts, none for a kind without a model file
    private static IReadOnlyList<int> ItemTextureFrames(ItemRecord record, IGameFiles files, GameExeTables tables) =>
        tables.Models.Items[record.Model] is { FileName.Length: > 0 } model ? AnimatedTextureFrames(model, files, tables) : [];

    // a list's prop: set on the ground unless it has a mass (gStaticFlag is 0 after the trees), inside a building only if its type says so; switched off by the
    // record's byte 35; its animated textures' frame counts
    // orig: LoadPropObject_ (scenload.c);: the stack flag cleared for a type of mass above 0 while gStaticFlag is 0
    // orig: LoadBspObjects_ (scenload.c);: byte 35 sets the object's +0x7D to 0 (a Mystic Fire's effect then starts off: WalkPropEmitters)
    private static List<int> FreshProp(LevelObjectEntry e, IGameFiles files, PropRecord record, GameExeTables tables, ModelCache models, Dictionary<int, float> radii,
        List<ScenicObject> objects)
    {
        var ground = new GroundRule(0f >= record.Mass, record.Flags.HasFlag(PropFlags.SnapsToBsp), record.Flags.HasFlag(PropFlags.FollowsTerrain));
        var frames = AnimatedTextureFrames(record, files, tables);
        if (Prop(e.Slot, e.TypeId, record, e.Position, e.Rotation, 0, ground, (byte)(e.StartsOff ? 0 : DefaultVisible), tables, models, radii, frames) is not { } prop)
        {
            return [];
        }
        objects.Add(prop);
        return frames;
    }

    // a list's item, with flags 3: inside a building it stays where the list puts it (flag 2 keeps it from going down); on the open ground at height 0 it is set
    // on the ground with a lift of 128; flag 2 leaves its object's bit 1 clear; its model's animated textures' frame counts (SetPropAnt_)
    // orig: LoadItemObject_ (scenload.c); as the original behaves; kind 196 takes flags 0
    // LoadItemObject_ does not call bsp_floatlava_: an item in a building is set where the list puts it
    private static List<int> FreshItem(LevelObjectEntry e, ItemRecord record, IGameFiles files, GameExeTables tables, ModelCache models, List<ScenicObject> objects)
    {
        var model = tables.Models.Items[record.Model];
        if (model.FileName.Length == 0)
        {
            return [];
        }
        var name = ModelRoot + ItemFolder + model.FileName;
        var frames = AnimatedTextureFrames(model, files, tables);
        var exempt = e.TypeId == ExemptItem;
        var flags = (byte)(DefaultObjectFlags | LitAtOnce | (exempt ? ItemNotCarriedBit : 0));
        var ground = exempt ? default : new GroundRule(true, false, false) { OutdoorLift = ItemOutdoorLift };
        var placed = new StartingObject(ObjectRef.Item(e.Slot).Value, e.Position, e.Rotation, flags, 0, 3, 0f, false, models.Lift(name), DefaultRadius, DefaultVisible, ground,
            e.TypeId, models.Height(name)) { Groups = models.Groups(name), TextureFrames = frames };
        objects.Add(new ScenicObject(name, e.Rotation, 0, placed));
        return frames;
    }
}
