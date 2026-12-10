using WW.Content;
using WW.Content.ExeTables;
using WW.Content.Models;
using WW.Content.Navigation;
using WW.Content.Objects;
using WW.Content.Records;
using WW.Content.Saves;
using WW.Content.Textures;
using WW.Content.Triggers;
using WW.Core;
using WW.Core.Creatures;
using TreasureEntry = WW.Core.Items.TreasureEntry;
using WW.Core.Physics;
using WW.Core.Composition;
using WW.Core.Walking;
using WW.Core.World;
using WW.Runner.Assets;
using ObjectKind = WW.Content.Objects.ObjectKind;

namespace WW.Runner.Walk;

/// <summary>What a level holds besides its collision: creatures, props and items, and the navigation.</summary>
/// <param name="Creatures">The creatures to start.</param>
/// <param name="CreatureModels">The body model of each creature, by slot.</param>
/// <param name="CreatureCount">How many creature slots are in play.</param>
/// <param name="Objects">The props and items to place.</param>
/// <param name="Nav">The level's navigation.</param>
/// <param name="RandomSeed">The world's random seed, after the picks of the load.</param>
// new: the outcome of the object half of the level load for the visible walk
public sealed record LevelContentsData(IReadOnlyList<StartingCreature> Creatures, IReadOnlyDictionary<int, ScenicCreature> CreatureModels, int CreatureCount, IReadOnlyList<ScenicObject> Objects, StartingNav Nav, uint RandomSeed)
{
    /// <summary>The saved props' types by object slot (a click and a switch read them).</summary>
    public Dictionary<int, StartingProp> Props { get; init; } = [];

    /// <summary>Makes a prop of a record at a place, as the load makes the saved ones (a smashed prop's replacement).</summary>
    public Func<int, Vec3, Vec3, NewProp?>? PropMaker { get; init; }

    /// <summary>A fresh creature of a template (by record id) and its model's file, for a summoning; null where the template does not exist.</summary>
    public Func<int, (StartingCreature Creature, string ModelName)?> Summoned { get; init; } = _ => null;

    /// <summary>The foliage list's trees, each with its candidate kinds made.</summary>
    public IReadOnlyList<ScenicFoliage> Foliage { get; init; } = [];

    /// <summary>The foliage list's draw: its records and the kinds they draw among.</summary>
    public FoliageDraw FoliageDraw { get; init; } = new(0, 1);

    /// <summary>The frame counts of the saved props' animated textures, in the load's order.</summary>
    public IReadOnlyList<int> PropTextureFrames { get; init; } = [];

    /// <summary>A level never visited: its object lists' entries in their load's order (the objects' texture draws, the creatures' entries); null otherwise.</summary>
    public IReadOnlyList<StartingEntry>? FreshEntries { get; init; }
}

/// <summary>A tree of the level's foliage list: the record's number in the list, and the prop it is for each kind it may draw (null where the kind has no model).</summary>
/// <param name="Record">The record's number in the foliage list (its draw's).</param>
/// <param name="ByKind">The tree as each kind makes it.</param>
// new: LoadStaticObjects_ (scenload.c) made ahead for each kind: the world draws the kind (WalkWorld.FoliageKinds), the scene places that one
public sealed record ScenicFoliage(int Record, IReadOnlyList<ScenicObject?> ByKind);

/// <summary>A prop or item of the level as the host draws it.</summary>
/// <param name="ModelName">The model file, as a scene names it.</param>
/// <param name="Angles">Pitch, heading and roll.</param>
/// <param name="Frame">The model's frame as loaded; the props' animation table steps it in play (WalkPropAnimations, PropAnimation).</param>
/// <param name="Placed">How the object is placed in the world.</param>
// new: the drawing half of LoadPropObject_ and LoadItemObject_ (scenload.c)
public sealed record ScenicObject(string ModelName, Vec3 Angles, int Frame, StartingObject Placed);

/// <summary>A creature as the host draws it.</summary>
/// <param name="ModelName">The model file, as a scene names it.</param>
/// <param name="Frame">The model's frame as loaded; the creature's animation steps it in play (CreatureAnimation, MonsterAnimate_).</param>
// new: the drawing half of LoadMonsterGFX_ (monster.c)
public readonly record struct ScenicCreature(string ModelName, int Frame);

/// <summary>Turns a save's segment and the level's files into what the world starts with: creatures with their templates, props, trees and items, and the navigation points.</summary>
// orig: SegRead_ObjectData_, SegRead_MonsterData_ (segwrite.c), LoadStaticObjects_, LoadPropObject_
// orig: LoadItemObject_, LoadTerrainNavPnts_ (scenload.c), LoadNavSystem_ (nav_sys.c), LinkNavPoints_ (pathai.c)
// orig: InitMONSToMonster_, LoadMonsterModel_ (monster.c)
// new: composed as data
public static partial class LevelContents
{
    private const string MonsterFile = "D6MONS.DAT", PropFile = "D6PROP.DAT", ItemFile = "D6ITEM.DAT", MonsterSoundFile = "D6MONSND.DAT";
    private const string ModelRoot = "models/", PcFolder = "pc/", MonsterFolder = "monster/", PropFolder = "prop/", ItemFolder = "item/";
    private const uint StartSeed = 1;                 // the loader's fixed seed; the product replaces it from the clock (LevelLoader.LoadSave)
    // orig: LoadPropObject_ (scenload.c); its sprintf_ format for an animated texture set
    private const string TextureFolder = "EFXGFX/";
    private const byte DefaultObjectFlags = 2, LitAtOnce = 0x80, CollidesObjectBit = 2, ReachesDownObjectBit = 4, ItemNotCarriedBit = 1;
    private const byte FullLightObjectBit = 2;
    private const float HalfHeight = 0.5f, DefaultRadius = 528f, LargeModelRadius = 1024f, LargestModelRadius = 2048f;
    private const int LargeModelKind = 70, LargestModelKind = 120;      // 0x46 and 0x78: LoadMonsterModel_'s last two branches
    private const int AirSpeedScale = 32;                               // InitMONSToMonster_: +0x74 is 16 * 2 times the walking speed
    private const int SkillIndex = 13;                                  // the template's skill that is +0x1F6
    private const int SpotAbility = 1, SneakAbility = 4, LevelAbility = 7;
    private const int HeadWaterMask = 0xF9;
    private static ReadOnlySpan<int> OrdinaryTrees => [1, 2, 3, 4, 231];
    private static ReadOnlySpan<int> SwampTrees => [228, 229, 230];
    private const int SwampSpoke = 11;

    /// <summary>
    /// Everything of the level that a save does not keep as the party's own: from the save's segment, or for a level never visited (<paramref name="fresh"/>,
    /// the save's segment then being the one its lists leave) from its object lists.
    /// </summary>
    /// <exception cref="ContentFormatException">The save has no segment for its level.</exception>
    public static LevelContentsData Load(SaveGame save, IGameFiles files, ExeImage exe, GameExeTables tables, IReadOnlyList<BspArea> areas, InteriorMap interiors,
        LevelObjects? fresh = null)
    {
        var segment = save.Segment ?? throw new ContentFormatException($"the save has no segment for level {save.Spoke}");
        var spoke = $"SPOKE{save.Spoke:00}";
        var models = new ModelCache(files, new TurningModels(files, tables.ClipHulls));
        var props = PropDatabase.Parse(files.Read(PropFile));
        var radii = new Dictionary<int, float>();
        var objects = new List<ScenicObject>();
        var (foliage, draw) = Trees(spoke, files, save.Spoke, props, tables, models, radii);
        var kinds = new Dictionary<int, StartingProp>();
        var textures = fresh is null ? Saved(segment, files, props, tables, models, radii, objects, kinds) : [];
        var monsters = MonsterDatabase.Parse(files.Read(MonsterFile));
        var treasure = LevelTreasure.Records(files);
        var sounds = MonsterSoundDatabase.Parse(files.Read(MonsterSoundFile));
        var (creatures, drawn) = Creatures(segment, monsters, sounds, tables, models, treasure, save.GameRules);
        // a level never visited starts with the party's slots only (InitWorldObjects_: gCreaturesN 6); its lists' creatures enter as the world is built
        var entries = fresh is null ? null : FreshEntries(fresh, files, props, monsters, tables, models, radii, objects, kinds, drawn);
        var count = fresh is null ? segment.CreatureCount : LevelObjectLoad.FirstCreatureSlot;
        return new LevelContentsData(creatures, drawn, count, objects, Navigation(spoke, save.Spoke, files, exe, areas, interiors), StartSeed)
        {
            FreshEntries = entries,
            Props = kinds,
            PropMaker = (record, at, angles) => MakeProp(record, at, angles, props, tables, models, radii),
            Foliage = foliage,
            FoliageDraw = draw,
            PropTextureFrames = textures,
            Summoned = kind => Template(kind, monsters, sounds, tables, models, treasure),
        };
    }

    // orig: LoadStaticObjects_ (scenload.c)
    // as the original behaves: the first free terrain slots, a random one of a few props per record; one draw for every record,
    // which the world makes (LevelLoadDraws.Foliage): here each foliage record's tree is made for each kind it may draw
    // C: a model's custom radius is its first loader's (gPropModel); the tree kinds' models are their own and every saved prop of one has its scale (D6PROP.DAT), so
    // C: making the kinds' trees in a fixed order changes no radius
    private static (List<ScenicFoliage> Trees, FoliageDraw Draw) Trees(string spoke, IGameFiles files, int spokeNumber, RecordTable<PropRecord> props, GameExeTables tables,
        ModelCache models, Dictionary<int, float> radii)
    {
        var trees = new List<ScenicFoliage>();
        if (!files.Exists(spoke + ".FOL"))
        {
            return (trees, new FoliageDraw(0, 1));
        }
        var kinds = (spokeNumber == SwampSpoke ? SwampTrees : OrdinaryTrees).ToArray();
        var records = ObjectListReader.Parse(files.Read(spoke + ".FOL")).Records;
        var slot = 0;
        for (var i = 0; i < records.Count; i++)
        {
            var r = records[i];
            if (r.Kind != ObjectKind.Foliage)
            {
                continue;
            }
            var at = slot++;
            trees.Add(new ScenicFoliage(i, [.. kinds.Select(id => Prop(at, id, props[id], r.Position, r.Rotation, 0,
                new GroundRule(true, props[id].Flags.HasFlag(PropFlags.SnapsToBsp), props[id].Flags.HasFlag(PropFlags.FollowsTerrain)), DefaultVisible, tables, models, radii))]));
        }
        return (trees, new FoliageDraw(records.Count, kinds.Length));
    }

    private const byte DefaultVisible = 1;

    // the type bytes a click and a switch read (D6PROP.DAT: flags +0x20, +0x21, mass +0x28, sound +0x30)
    private static StartingProp Kind(int record, PropRecord r) => new(record, r.Name, (byte)r.Flags, r.Flags2, r.MassBits, r.Sound, r.Flags3, r.BrokenProp, r.SmashEffect, r.DragIcon,
        r.SoundRadius);

    // orig: SegRead_ObjectData_ (segwrite.c)
    // in file order: an item keeps its place, a prop too (its stack flag is 0 on a restore); with the frame counts
    // of the props' animated textures, which the world draws
    private static List<int> Saved(LevelSegment segment, IGameFiles files, RecordTable<PropRecord> props, GameExeTables tables, ModelCache models, Dictionary<int, float> radii,
        List<ScenicObject> objects, Dictionary<int, StartingProp> kinds)
    {
        RecordTable<ItemRecord>? items = null;
        var textures = new List<int>();
        foreach (var o in segment.Objects)
        {
            if (o.IsProp)
            {
                var record = props[o.RecordId];
                var frames = AnimatedTextureFrames(record, files, tables);
                if (Prop(o.Index, o.RecordId, record, o.Position, o.Angles, o.Frame, default, o.Visible, tables, models, radii, frames) is { } prop)
                {
                    objects.Add(prop);
                    textures.AddRange(frames);
                }
                kinds[o.Index] = Kind(o.RecordId, record);
                continue;
            }
            items ??= ItemDatabase.Parse(files.Read(ItemFile));
            AddItem(o, items[o.RecordId], tables, models, objects);
        }
        return textures;
    }

    // the frame count of each animated texture a prop's object draws from: when its type has bit 0x40 (+0x20), its model's extensions of kind 1 in their chain's
    // order (the model's first extension at _PropMDLData +0x50, each entry's kind at _MDLExtend +0x50 and its next at +0x51; each of kind 1 is added to the first part)
    // orig: LoadPropObject_ (scenload.c); as the original behaves
    // orig: Model_AddAnimTex_ (model.c); one entry in the part's list
    // orig: SetPropAnt_ (events.c); when the type's bit is set
    // orig: Anim_Load_ (animtex.c); the set's frame count (C# AnimatedTextureHeader)
    // C: a missing or unreadable set stops the original (D6Err_); here it throws
    private static List<int> AnimatedTextureFrames(PropRecord record, IGameFiles files, GameExeTables tables) =>
        record.Flags.HasFlag(PropFlags.AnimatedTexture) ? AnimatedTextureFrames(tables.Models.Props[record.Model], files, tables) : [];

    // orig: LoadPropObject_, LoadAttachItemObject_ (scenload.c); a model's extensions of kind 1, in their order (the first at +0x50)
    internal static List<int> AnimatedTextureFrames(ModelNameEntry model, IGameFiles files, GameExeTables tables)
    {
        var frames = new List<int>();
        var extensions = tables.Models.Extensions;
        for (int e = model.FirstExtension; e != 0; e = extensions[e].Next)
        {
            if (extensions[e].Kind == ModelExtensionKind.AnimatedTexture)
            {
                var file = TextureFolder + extensions[e].FileName;
                frames.Add(AnimatedTextureHeader.FrameCount(files.Read(file)) ?? throw new ContentFormatException($"{file} is not an animated texture set"));
            }
        }
        return frames;
    }

    // orig: LoadPropObject_ (scenload.c)
    // as the original behaves: its object's fields; the custom radius is taken only when the model is first loaded; null for a type with no model
    private static ScenicObject? Prop(int slot, int recordId, PropRecord record, Vec3 position, Vec3 angles, int frame, GroundRule ground, byte visible, GameExeTables tables,
        ModelCache models, Dictionary<int, float> radii, IReadOnlyList<int>? textures = null)
    {
        var file = tables.Models.Props[record.Model].FileName;
        if (file.Length == 0)
        {
            return null;
        }
        var name = ModelRoot + PropFolder + file;
        if (!radii.TryGetValue(record.Model, out var radius))
        {
            radius = record.Flags.HasFlag(PropFlags.CustomScale) ? record.Scale : DefaultRadius;
            radii[record.Model] = radius;
        }
        var flags = (byte)(DefaultObjectFlags | LitAtOnce);
        flags = (byte)(record.Flags.HasFlag(PropFlags.Collides) ? flags : flags & ~CollidesObjectBit);
        flags = (byte)((record.Flags2 & 1) != 0 ? flags | ReachesDownObjectBit : flags);
        var light = (byte)((record.Flags2 & 2) != 0 ? FullLightObjectBit : 0);
        var placed = new StartingObject(ObjectRef.Prop(slot).Value, position, angles, flags, light, (byte)record.ObjectType, record.Mass, (record.Flags3 & 1) != 0, models.Lift(name), radius, visible, ground,
            recordId, models.Height(name)) { Frame = frame, Groups = models.Groups(name), Animations = models.PropAnimations(name), TextureFrames = textures ?? [] };
        return new ScenicObject(name, angles, frame, placed);
    }

    // orig: LoadPropObject_ (scenload.c); a prop made while the walk runs (a smashed prop's replacement): at the place and turn of the one it
    // replaces, on no ground rule (the place is the old one's), the first frame; slot 0 is set by the caller's file (the object takes the slot it is given)
    private static NewProp? MakeProp(int record, Vec3 at, Vec3 angles, RecordTable<PropRecord> props, GameExeTables tables, ModelCache models, Dictionary<int, float> radii)
    {
        if (record <= 0 || record > props.Records.Count || Prop(0, record, props[record], at, angles, 0, default, DefaultVisible, tables, models, radii) is not { } made)
        {
            return null;
        }
        return new NewProp(made.ModelName, made.Placed, Kind(record, props[record]));
    }

    // orig: LoadItemObject_ (scenload.c); flags 0: the place is not adjusted. The object test passes through items, so an item blocks nothing
    private static void AddItem(SegmentObject o, ItemRecord record, GameExeTables tables, ModelCache models, List<ScenicObject> objects)
    {
        var file = tables.Models.Items[record.Model].FileName;
        if (file.Length == 0)
        {
            return;
        }
        var name = ModelRoot + ItemFolder + file;
        var placed = new StartingObject(ObjectRef.Item(o.Index).Value, o.Position, o.Angles, (byte)(DefaultObjectFlags | ItemNotCarriedBit | LitAtOnce), 0, 3, 0f, false, models.Lift(name), DefaultRadius, o.Visible, default,
            o.RecordId, models.Height(name)) { Frame = o.Frame, Groups = models.Groups(name), Instance = o.Instance };
        objects.Add(new ScenicObject(name, o.Angles, o.Frame, placed));
    }

    // orig: SegRead_MonsterData_ (segwrite.c), InitMONSToMonster_, LoadMonsterModel_ (monster.c)
    // the fields a turn reads; difficulty and the rest of the record stay as the template says
    private static (List<StartingCreature> Creatures, Dictionary<int, ScenicCreature> Drawn) Creatures(LevelSegment segment, RecordTable<MonsterRecord> monsters, RecordTable<MonsterSoundRecord> sounds, GameExeTables tables,
        ModelCache models, IReadOnlyList<IReadOnlyList<TreasureEntry>?> treasure, WW.Core.RuleSets.GameRules rules)
    {
        var npcs = segment.Npcs.ToDictionary(n => n.Creature);
        var modelRadii = new Dictionary<int, float>();
        var types = new Dictionary<int, CreatureType>();
        var creatures = new List<StartingCreature>();
        var drawn = new Dictionary<int, ScenicCreature>();
        var modelHeights = rules.IsOn(WW.Core.RuleSets.RuleSwitches.SegmentModelHeights);
        foreach (var c in segment.Creatures)       // a body sinking at the save too: its clocks are in its record, it vanishes on its own time (1.4.1)
        {
            var record = monsters[c.RecordId];
            var name = ModelName(record, tables);
            if (!types.TryGetValue(c.RecordId, out var type))
            {
                type = TypeOf(record);
                types[c.RecordId] = type;
            }
            var (height, lift) = BodyHeights(record, models.Height(name));
            if (!modelRadii.TryGetValue(record.Model, out var radius))
            {
                radius = Radius(record);
                modelRadii[record.Model] = radius;
            }
            var body = new StartingBody(c.Position, (PhysicsState)c.PhysicsState, c.FallTime, c.Visible, lift, radius, (c.AiFlags & CreatureFlags.Gone) == 0, c.Shadow == -1);
            var npc = npcs.GetValueOrDefault(c.Slot);
            var fighter = FightData.Creature(c, record);
            var model = models.Body(name, c.Slot, record);
            creatures.Add(new StartingCreature(c.Slot, c.RecordId, slot => Restore(slot, c, record, type, npc, fighter, modelHeights ? height : null), body, models.Turning.For(type, c.Turning)) { Animations = model.Animations, Frame = c.Man.ObjectFrame, Attachments = model.Attachments, FrameMotion = model.FrameMotion, Sounds = Voice(record, sounds), EyeParts = models.EyeParts(name),
                TextureFrames = models.MonsterTextures(name, record.Model, tables), Template = TemplateFacts(record, models.Height(name), treasure), AttachedItems = c.AttachedItems });
            drawn[c.Slot] = new ScenicCreature(name, c.Man.ObjectFrame);
        }
        return (creatures, drawn);
    }

    // the type's voice record's sounds by kind: the D6MONSND record the template names, none (the original's zeroed block) for 0 or a number past the file
    // orig: MonRec_Load_ (monster.c); the sound set read at id * 184 to +0x150 when the template's word +0x14E is above 0
    private static IReadOnlyList<VoiceSounds> Voice(MonsterRecord record, RecordTable<MonsterSoundRecord> sounds) =>
        record.SoundRecord > 0 && record.SoundRecord <= sounds.Records.Count ? [.. sounds[record.SoundRecord].Slots.Select(k => new VoiceSounds(k.Count, k.Sounds))] : [];

    // orig: LoadMonsterModel_ (monster.c); the body model's file by the template's model kind
    private static string ModelName(MonsterRecord record, GameExeTables tables) =>
        ModelRoot + (record.Model < ModelNameTables.FirstMonsterModel ? PcFolder : MonsterFolder) + tables.Models.Monsters[record.Model].Model.FileName;

    // orig: LoadMonsterModel_ (monster.c); the model's radius: its last two branches, else the template's height word, else the loaders' default
    private static float Radius(MonsterRecord record) => record.Model switch
    {
        LargeModelKind => LargeModelRadius,
        LargestModelKind => LargestModelRadius,
        _ => record.ModelHeight < 0 ? 0f : record.ModelHeight > 0 ? record.ModelHeight : DefaultRadius,
    };

    // a fresh creature of a template, for a summoning, an encounter or the fauna; its place is the maker's. Its restore puts the template's facts in
    // the cleared record (in use, its type, the sequence LoadMonsterGFX_ plays); the rules of its set-up are CreatureEntry's, from the template given
    // orig: CreateMonsterObject_ (scenload.c), MonRec_Load_, LoadMonsterGFX_, LoadMonsterModel_ (monster.c)
    private static (StartingCreature Creature, string ModelName)? Template(int kind, RecordTable<MonsterRecord> monsters, RecordTable<MonsterSoundRecord> sounds, GameExeTables tables,
        ModelCache models, IReadOnlyList<IReadOnlyList<TreasureEntry>?> treasure)
    {
        if (kind < 1 || kind > monsters.Records.Count)
        {
            return null;
        }
        var record = monsters[kind];
        var name = ModelName(record, tables);
        var type = TypeOf(record);
        var modelHeight = models.Height(name);
        var (_, lift) = BodyHeights(record, modelHeight);
        // a made object's state is 0: the first move's physics says whether it stands (a flier that never lands keeps 0)
        var body = new StartingBody(default, PhysicsState.None, 0f, 1, lift, Radius(record), true);
        var model = models.Body(name, MonsterModelLoad.Members, record);      // a made creature's slot is 6 or above
        var creature = new StartingCreature(-1, kind, c => Loaded(c, record, type), body, models.Turning.For(type, null))
        {
            Animations = model.Animations,
            Attachments = model.Attachments,
            FrameMotion = model.FrameMotion,
            Sounds = Voice(record, sounds),
            EyeParts = models.EyeParts(name),
            TextureFrames = models.MonsterTextures(name, record.Model, tables),
            Template = TemplateFacts(record, modelHeight, treasure),
        };
        return (creature, name);
    }

    // what LoadMonsterGFX_ and MonRec_Load_ put in a cleared record: in use, the template, sequence 0 playing with none after it
    // orig: LoadMonsterGFX_ (monster.c); as the original behaves: +8 1, +0x11C 0, +0x11E to +0x124 -1 (the template pointer, +0, is MonRec_Load_'s)
    private static void Loaded(Creature c, MonsterRecord record, CreatureType type)
    {
        c.InUse = 1;
        c.HasTemplate = true;
        c.Type = type;
        c.TemplateMass = record.Weight;
        c.AnimSeq = 0;
        c.AnimSeqBack = -1;
        Array.Fill(c.LaterSequences, (short)-1);
    }

    // the template's fields the set-up reads (CreatureEntry), with the creature's own copies of its two treasure records
    // orig: MonRec_Load_ (monster.c); the record read, its treasure records (+0xA2, +0xA4) read anew into +0xA8 and +0xAC
    private static CreatureTemplate TemplateFacts(MonsterRecord r, float modelHeight, IReadOnlyList<IReadOnlyList<TreasureEntry>?> treasure) =>
        new(r.Model, r.CreatureClass, r.NpcId, r.Speed, r.Abilities, r.Resistances, new WW.Core.Fight.Dice(r.HitPoints.Count, r.HitPoints.Sides, r.HitPoints.Bonus),
            r.Hit, r.Parry, r.Armor, r.Experience, r.AttackDelay, (byte)r.MovementFlags, (byte)r.SpecialFlags, r.Mana,
            [.. r.Equipment.Select(e => new TemplateRoll(e.Kind, e.ChancePercent, e.ItemId))], TreasureCopy(treasure, r.DropTreasure), TreasureCopy(treasure, r.CarriedTreasure),
            modelHeight, modelHeight * HalfHeight)
        { Look = new CreatureLook((byte)r.BodyFlags, (byte)r.MovementFlags, r.Clan, r.Overlays.Count > 2 ? r.Overlays[2] : (short)0) };

    // a treasure record read anew: entries the rule may write into, apart from the level's
    private static List<TreasureEntry>? TreasureCopy(IReadOnlyList<IReadOnlyList<TreasureEntry>?> treasure, int record)
    {
        if (record <= 0 || record >= treasure.Count || treasure[record] is not { } entries)
        {
            return null;
        }
        return [.. entries.Select(e =>
        {
            var copy = new TreasureEntry { Kind = e.Kind, Chance = e.Chance, ChanceFirst = e.ChanceFirst, ChanceSecond = e.ChanceSecond };
            e.Values.CopyTo(copy.Values, 0);
            return copy;
        })];
    }

    // the two heights the model and a few types give (the model's middle is half its height)
    // orig: InitMONSToMonster_ (monster.c); C# (CreatureEntry.Heights)
    private static (float Height, float Lift) BodyHeights(MonsterRecord record, float modelHeight) => CreatureEntry.Heights(record.Model, modelHeight, modelHeight * HalfHeight);

    private static CreatureType TypeOf(MonsterRecord r) => new((byte)r.MovementFlags, (byte)r.SpecialFlags, r.CreatureClass, r.Reach, r.Weight)
    {
        Shadow = r.Shadow,
        Level = MonsterFightFields.Level(r),
        Size = MonsterFightFields.Size(r),
        Blood = MonsterFightFields.Blood(r),
        Treasure = MonsterFightFields.Treasure(r),
        Skill = MonsterFightFields.Skill(r),
        BowDelay = MonsterFightFields.BowDelay(r),
        FlyChance = r.FlyPercent,
        TypeId = r.Model,
        GaitFlags = (byte)r.BodyFlags,
        Item1 = r.SpecialPowerA,
        Item2 = r.SpecialPowerB,
        RangeOverride = r.SpecialRange,
        CanMelee = r.MeleePercent,
        CastChance = r.SpellPercent,
        Item1SpellChance = r.SpecialAPercent,
        Item2SpellChance = r.SpecialBPercent,
        StealChance = r.StealPercent,
        // how many come when it is summoned (+0x13C, the template's group size)
        Appearing = new WW.Core.Fight.Dice(r.GroupSize.Count, r.GroupSize.Sides, r.GroupSize.Bonus),
        // what a random encounter reads of the template (its name, the companion group)
        Name = NameFixes.Monster(r.Id, r.Name),
        Companions = new WW.Core.Encounters.EncounterCompanions(r.CompanionPercent, r.CompanionA, r.CompanionB),
    };

    // orig: SegRead_MonsterData_ (segwrite.c); the saved fields it reads over the record InitMONSToMonster_ (monster.c) set up (the
    // set-up is the level load's, CreatureEntry.Init, before this); the type, in use and the template's mass are MonRec_Load_'s and LoadMonsterGFX_'s; the height
    // is the saved one (SegRead_MonsterData_ freads +0x5C over the model's)
    // BUG: switch 1.5.11 (Fixed): the model's height; the game's own starting segments hold other models' heights, kept until a later write (register 1.5.11)
    private static void Restore(Creature c, SegmentCreature saved, MonsterRecord record, CreatureType type, SegmentNpc? npc, StartingFighter? fighter, float? modelHeight)
    {
        var man = saved.Man;
        c.InUse = 1;
        c.HasTemplate = true;
        c.Type = type;
        c.Kind = (short)saved.RecordId;
        c.Species = record.NpcId;
        c.TemplateMass = record.Weight;
        c.Height = modelHeight ?? saved.Height;

        c.Position = saved.Position;
        c.Angles = saved.Angles;
        c.AiFlags = saved.AiFlags;
        c.WalkGoal = saved.WalkGoal;
        c.LastStep = saved.LastStep;
        c.WalkDistance = saved.WalkDistance;
        c.LockedTarget = saved.LockedTarget;
        c.TargetFlag = saved.TargetFlag;
        c.Target = saved.Target;
        c.CurrentSpell = saved.CurrentSpell;
        c.CurrentItem = saved.CurrentItem;
        c.Riding = saved.Riding;
        c.Mount = saved.Mount;
        c.Flags = (MoveFlags)(byte)saved.MoveFlags;
        c.Flags2 = (MoveFlags2)(byte)(saved.MoveFlags >> 8);
        c.ImpulseDirection = saved.ImpulseDirection;
        c.ImpulseSpeed = saved.ImpulseSpeed;
        c.ShadowOffset = saved.Offset.Y;

        c.HitPoints = man.HitPoints;
        c.MaxHitPoints = man.MaxHitPoints;
        c.DeathState = man.DeathState;
        ManFields(c, man);
        fighter?.Restore(c);
        NpcFacts(c, npc);
    }

    /// <summary>The saved man record's fields beyond the hit points: the afflictions, the action, the animation, the rise and sink, the enchantments' times, the fade, the lungs and the air.</summary>
    // orig: LoadNetManToMan_ (network.c); the fields it copies that the walk keeps (the creatures' and the members'); the 14 affliction words
    // (man +0x14 to +0x214) for a member too
    public static void ManFields(Creature c, SavedManRecord man)
    {
        for (var i = 0; i < man.Afflictions.Count; i++)
        {
            c.Afflictions[i] = man.Afflictions[i];
        }
        c.Action = man.Action;
        c.ActionArg = man.ActionArg;
        c.Gait = man.Gait;
        c.PhaseClock = man.PhaseClock;
        c.AnimSeq = man.AnimSeq;
        c.AnimSeqBack = man.AnimSeqBack;
        c.RiseLimit = man.RiseLimit;
        c.SinkClock = man.SinkClock;
        c.FallStart = man.FallStart;
        c.MoveBudget = man.MoveBudget;
        c.EnchantCount = man.EnchantCount;
        for (var i = 0; i < c.EnchantTime.Length && i < man.EnchantTime.Count; i++)
        {
            c.EnchantTime[i] = man.EnchantTime[i];
        }
        c.FadeMode = man.FadeMode;
        c.FadeLevel = man.FadeLevel;
        c.FadeDirection = man.FadeDirection;
        c.FadeTarget = man.FadeTarget;
        c.FadePeriod = man.FadePeriod;
        c.FadeClock = man.FadeClock;
        (c.Breath, c.BreathMax, c.Air, c.AirMax, c.AirClock) = (man.Breath, man.BreathMax, man.Air, man.AirMax, man.AirClock);
    }

    // the saved NPC's facts
    private static void NpcFacts(Creature c, SegmentNpc? npc)
    {
        if (npc is not null)
        {
            c.Npc = new NpcFacts(npc.TalkingTo, npc.BusyTime);
            c.NpcGreetRange = npc.GreetRange;
            for (var i = 0; i < c.NpcBusyFor.Length; i++)
            {
                c.NpcBusyFor[i] = npc.BusyFor[i];
                c.NpcGreeted[i] = npc.Greeted[i];
                c.NpcWait[i] = npc.Wait[i];
            }
        }
    }

    // orig: LoadTerrainNavPnts_ (scenload.c); ReadNavFile_, ReadLeaf2NavFile_ (nav_sys.c); LinkNavPoints_ (pathai.c)
    // the original: position +4, radius +0x20, links +0x24, flags +0x30 with the two water bits cleared; as the original behaves: 1-based, in world coordinates
    private static StartingNav Navigation(string spoke, int spokeNumber, IGameFiles files, ExeImage exe, IReadOnlyList<BspArea> areas, InteriorMap interiors)
    {
        var terrain = new StartingNavPoint[0];
        if (files.Exists(spoke + ".NAV"))
        {
            var records = ObjectListReader.Parse(files.Read(spoke + ".NAV")).Records;
            terrain = new StartingNavPoint[records.Count + 1];
            terrain[0] = new StartingNavPoint(default, 0f, new ushort[NavNode.LinkCount], NavFlags.None);
            for (var i = 0; i < records.Count; i++)
            {
                var r = records[i];
                terrain[i + 1] = r.Kind == ObjectKind.NavPoint
                    ? new StartingNavPoint(r.Position, r.NavRadius(), r.NavLinks, (NavFlags)(r.NavFlagsByte() & HeadWaterMask))
                    : terrain[0];
            }
        }
        var rooms = new Dictionary<int, StartingInteriorNav>();
        var ids = new Dictionary<int, Dictionary<int, int>>();
        for (var i = 0; i < areas.Count; i++)
        {
            var name = interiors.Interiors[i].Name;
            if (!files.Exists(name + ".nvs") || !files.Exists(name + ".l2n"))
            {
                continue;
            }
            var graph = NavReaders.ParseGraph(files.Read(name + ".nvs"));
            var points = new StartingNavPoint[graph.Points.Count + 1];
            points[0] = terrain.Length > 0 ? terrain[0] : new StartingNavPoint(default, 0f, new ushort[NavNode.LinkCount], NavFlags.None);
            var lookup = new Dictionary<int, int>();
            for (var k = 0; k < graph.Points.Count; k++)
            {
                var p = graph.Points[k];
                points[k + 1] = new StartingNavPoint(areas[i].ToWorld(p.Position), p.Unknown, [.. p.Links.Select(l => (ushort)(l + 1))], (NavFlags)(byte)p.Flags);
                lookup[p.Id] = k + 1;
            }
            var leaves = NavReaders.ParseLeafTable(files.Read(name + ".l2n")).PointOfLeaf.Select(p => (short)(p + 1)).ToArray();
            rooms[i] = new StartingInteriorNav(points, leaves) { Ids = lookup };
            ids[i] = lookup;
        }
        return new StartingNav(terrain, rooms, Links(spokeNumber, files, exe, ids));
    }

    // orig: LinkNavPoints_ (pathai.c)
    // the terrain's ids are its indices (terrnavid2idx is the identity for a 'N' record); a link naming a missing point is dropped, where
    // the original stops the game
    private static NavLinks Links(int spokeNumber, IGameFiles files, ExeImage exe, Dictionary<int, Dictionary<int, int>> ids)
    {
        var name = $"D6Link{spokeNumber:00}.dat";
        var toOpen = new List<OpenLink>();
        var between = new List<RoomLink>();
        if (files.Exists(name))
        {
            foreach (var l in NavLinkTable.Parse(files.Read(name)).Records)
            {
                if (l.BspA == -1 && l.BspB == -1)
                {
                    continue;
                }
                if (l.BspA == -1)
                {
                    if (ids.TryGetValue(l.BspB, out var room) && room.TryGetValue(l.NavPointB, out var index))
                    {
                        toOpen.Add(new OpenLink((short)index, l.NavPointA, l.BspB));
                    }
                }
                else if (l.BspB == -1)
                {
                    if (ids.TryGetValue(l.BspA, out var room) && room.TryGetValue(l.NavPointA, out var index))
                    {
                        toOpen.Add(new OpenLink((short)index, l.NavPointB, l.BspA));
                    }
                }
                else if (ids.TryGetValue(l.BspA, out var a) && ids.TryGetValue(l.BspB, out var b) && a.TryGetValue(l.NavPointA, out var ia) && b.TryGetValue(l.NavPointB, out var ib))
                {
                    between.Add(new RoomLink((short)ia, (short)ib, l.BspA, l.BspB));
                }
            }
        }
        return new NavLinks { Next = BspLinkTableReader.Read(exe, spokeNumber), ToOpen = toOpen, BetweenRooms = between };
    }
}
