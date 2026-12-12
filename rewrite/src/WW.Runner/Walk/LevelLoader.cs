using WW.Content;
using WW.Content.Bsp;
using WW.Content.ExeTables;
using WW.Content.Models;
using WW.Content.Objects;
using WW.Content.Records;
using WW.Content.Saves;
using WW.Content.Scripts;
using WW.Content.Sound;
using WW.Content.Terrain;
using WW.Content.Text;
using WW.Core;
using WW.Core.Characters;
using WW.Core.Collision;
using WW.Core.Events;
using WW.Core.Fight;
using WW.Core.Physics;
using WW.Core.Scripts;
using WW.Core.Composition;
using WW.Content.Maps;
using WW.Core.Automap;
using WW.Core.Screens;
using WW.Core.Text;
using WW.Runner.Assets;
using WW.Runner.Mods;
using WW.HostApi;
using MoveFlags = WW.Core.Physics.MoveFlags;
using ObjectKind = WW.Content.Objects.ObjectKind;

namespace WW.Runner.Walk;

/// <summary>Everything a started walk needs from the game folder and the save.</summary>
/// <param name="Game">Where the party stands.</param>
/// <param name="Level">The level's collision.</param>
/// <param name="MemberModels">Each member's body model file.</param>
/// <param name="Objects">The level's props, trees and items.</param>
/// <param name="CreatureModels">The body model of each creature, by slot.</param>
// new: the outcome of the load half of InitSpoke_ (d6spoke.c) and RestoreCurrentGame_ (segwrite.c) for the visible walk
public sealed record WalkStart(StartingGame Game, WalkLevelData Level, IReadOnlyList<string> MemberModels, IReadOnlyList<ScenicObject> Objects, IReadOnlyDictionary<int, ScenicCreature> CreatureModels)
{
    /// <summary>The level's trees, each made for every kind it may draw: the scene places the kind the world drew.</summary>
    public IReadOnlyList<ScenicFoliage> Foliage { get; init; } = [];

    /// <summary>The item models' files by model number (an item kind's <c>Model</c>; empty where none), which the scene draws a made item with.</summary>
    public IReadOnlyList<string> ItemModels { get; init; } = [];

    /// <summary>A member's look from its sheet (its model dressed, the groups hidden, the items hung: <see cref="Screens.MemberDress"/>), null where none.</summary>
    public Func<PartyMember, IReadOnlyList<WW.Core.Fight.ItemKind>, Screens.MemberLook?> MemberLook { get; init; } = (_, _) => null;

    /// <summary>How a helmet sits on a creature's head (D6HELM.DAT's record for the model and the helmet), <see cref="SceneFit.None"/> where the file has none.</summary>
    public Func<int, int, SceneFit> HelmFitOf { get; init; } = (_, _) => SceneFit.None;

    /// <summary>A template's body model file by record id (a summoned creature is drawn with it); empty where none.</summary>
    public Func<int, string> CreatureModelOf { get; init; } = _ => "";

    /// <summary>The town's hub content, null where the game folder lacks the town's files: an event's ENTERTOWN then does nothing more.</summary>
    public Screens.TownContent? Town { get; init; }

    /// <summary>The save this start was loaded from (the level's state is written over it when the party leaves for the town); null where none.</summary>
    public SaveGame? Save { get; init; }

    /// <summary>The bytes of the save this start was loaded from (a save of the game is written over them); empty where the start was not read from bytes.</summary>
    public ReadOnlyMemory<byte> SaveBytes { get; init; }

    /// <summary>The level's map file, null where the game has none for the level.</summary>
    public LevelMapFile? MapFile { get; init; }

    /// <summary>Creation's content (the character tables, the dialogs' places), read when first asked (the level-up's); null where the game lacks it.</summary>
    public Func<Screens.CreationContent>? Creation { get; init; }

    /// <summary>
    /// The start with what the sheet's books read of the game's files: the level's map (LoadSpokeSegment_'s jhpMap_Create_, its parts' boxes moved by the
    /// interiors' origins), its flags and arrow, the note's and the journal's fonts, the journal's names, creation's content for the level-up.
    /// </summary>
    internal WalkStart WithBooks(int spoke, IGameFiles files, ExeImage image, IReadOnlyList<Vec3> interiorOrigins)
    {
        FontMetrics? Font(string file) => files.Exists(file) ? TextReaders.ReadFont(files.Read(file), file) : null;
        var (text, heading) = (Font(TextReaders.PanelFontFile), Font(TextReaders.HeadingFontFile));
        const string NpcFile = "D6NPC.DAT";
        return this with
        {
            MapFile = files.Exists(LevelMapFile.FileName(spoke)) ? LevelMapFile.Parse(files.Read(LevelMapFile.FileName(spoke))) : null,
            InteriorOrigins = interiorOrigins,
            MapPictures = Screens.AutomapPictures.Read(files),
            NoteFont = Font(TextReaders.NoteFontFile),
            JournalFonts = text is not null && heading is not null ? new JournalFonts(text, heading) : null,
            JournalNames = Screens.JournalSource.Names(files.Exists(NpcFile) ? NpcDatabase.Parse(files.Read(NpcFile)) : null, image),
            Creation = files.Exists(Screens.TownContent.FirstFile) ? () => Screens.CreationContent.Load(files) : null,
        };
    }

    // the members' talk files there are (TALKPAK.000 upward, by the record's word at +0x1A), each read as TEXTPAK is
    // orig: LoadPCTalkMessages_ (pctalk.c)
    internal static Dictionary<int, WW.Core.Text.TextPak> TalkPaks(IGameFiles files)
    {
        const int MostFiles = 100;
        var paks = new Dictionary<int, WW.Core.Text.TextPak>();
        for (var n = 0; n < MostFiles; n++)
        {
            var file = $"pctalk/TALKPAK.{n:D3}";
            if (files.Exists(file))
            {
                paks[n] = TextReaders.ReadMessages(files.Read(file));
            }
        }
        return paks;
    }

    /// <summary>The map's note font (<c>gFont[3]</c>, D6FNT40.FNT): the selected marker's text is broken at 123 pixels of it; null when not read.</summary>
    public FontMetrics? NoteFont { get; init; }

    /// <summary>The journal's fonts 8 and 10 (D6FNT47, D6FNT48), null when not read.</summary>
    public JournalFonts? JournalFonts { get; init; }

    /// <summary>The journal's names of its keys (NPCs and guild masters), by key.</summary>
    public IReadOnlyList<string> JournalNames { get; init; } = [];

    /// <summary>The map book's flags and arrow, null where the game lacks them.</summary>
    public Screens.AutomapPictures? MapPictures { get; init; }

    /// <summary>The world place of each interior's origin, by its number in the level's list.</summary>
    public IReadOnlyList<Vec3> InteriorOrigins { get; init; } = [];

    /// <summary>
    /// The level's map as the level's load makes it: its parts, the explored masks and the markers the working files hold for the level (none where the
    /// folder has no files: nothing explored); null where the game has no map file for the level.
    /// </summary>
    // orig: jhpMap_Create_ (jhpmap.c); LoadSpokeSegment_ (d6spoke.c) calls it with 0 and the spoke
    public LevelAutomap? Automap(WorkingFiles folder)
    {
        if (MapFile is not { } file)
        {
            return null;
        }
        var map = new LevelAutomap(Game.Spoke, file.NewParts(b => b >= 0 && b < InteriorOrigins.Count ? InteriorOrigins[b] : null), FogRays.Game);
        AutomapFiles.ReadFog(map, folder.MapFile(AutomapFiles.FogName(Game.Spoke)));
        AutomapFiles.ReadMarkers(map, folder.MapFile(AutomapFiles.MarkerName(Game.Spoke)));
        return map;
    }

    /// <summary>A level's first segment in the game's folder (<c>D6SEGnn.GAM</c>, which <c>LoadSpokeSegment_</c> reads where the archive has none), null where the folder has none.</summary>
    public Func<int, LevelSegment?> FirstSegment { get; init; } = _ => null;

    /// <summary>Loads a start from another save over the same game files (the level read back after a town); null where none.</summary>
    public Func<SaveGame, WalkStart>? Reload { get; init; }

    /// <summary>The game's files the start was made over, as its mods change them; null where a test made the start without files.</summary>
    public IGameFiles? Files { get; init; }

    /// <summary>The shops' stock files the load drops from the save's: the shops of a mod that joins the game at this load start from its lists.</summary>
    public IReadOnlyList<string> Restock { get; init; } = [];
}

/// <summary>Builds a <see cref="WalkStart"/> from a save and the player's files: an outdoor level or a dungeon. The runner does no I/O of its own: the host hands it the files.</summary>
// orig: RestoreCurrentGame_ (segwrite.c), InitSpoke_ (d6spoke.c), LoadSpokeSegment_ (d6spoke.c)
// new: the level load, from the readers
public static partial class LevelLoader
{
    private const string ExeName = "deep6.exe", ItemFile = "D6ITEM.DAT", MonsterFile = "D6MONS.DAT", NpcFile = "D6NPC.DAT", PathsFile = "SSPATH.DAT", HelmFile = "D6HELM.DAT";
    private const string ModelRoot = "models/", PcFolder = "pc/", MonsterFolder = "monster/", ItemFolder = "item/";
    private const float HalfHeight = 0.5f;
    // readable/model.c: the loaders keep 528 until a monster or prop overwrites it
    private const float DefaultRadius = 528f;

    /// <summary>
    /// The walk of a save's bytes over the game's files. <paramref name="seed"/> is the generator's start: null keeps the loader's fixed seed (the replays and
    /// the picture tests need it); the product passes the clock's.
    /// </summary>
    public static WalkStart LoadSave(ReadOnlyMemory<byte> save, IGameFiles files, uint? seed = null)
    {
        var start = Load(SaveGameReader.Parse(save), files) with { SaveBytes = save };
        return seed is { } fixedSeed ? start with { Game = start.Game with { RandomSeed = fixedSeed } } : start;
    }

    /// <summary>The start with the game options' difficulty, which the level's creatures are made with (the world is built before the options are set on it).</summary>
    public static WalkStart WithDifficulty(WalkStart start, int difficulty) => start with { Game = start.Game with { Difficulty = difficulty } };

    /// <summary>The walk of a save over the game's files, as the mods the save plays change them (<see cref="ModsAtLoad"/>).</summary>
    /// <exception cref="ContentFormatException">A file is malformed, the save's level has neither a map nor a dungeon placement, or the save's mods clash.</exception>
    public static WalkStart Load(SaveGame save, IGameFiles folder)
    {
        (save, var files, var restock) = ModsAtLoad.Settle(save, folder);
        var exe = files.Read(ExeName);
        var image = ExeImage.Open(exe);
        var tables = GameExeTables.Read(exe);
        var (map, interiors) = Terrain(save.Spoke, files, tables);
        // a dungeon's placeholder entry (Terrain_BSPNull_) has no BSP: an empty one, which no box or tile rectangle reaches
        var bsps = interiors.Interiors.Select(p => p.Name == PlacedInterior.NullName ? null : BspLevel.Parse(files.Read(p.Name + ".bsp"))).ToArray();
        var areas = interiors.Interiors.Select((p, i) => Area(p, bsps[i], tables.ClipHulls)).ToArray();
        // SetRuntimeEntities_: each BSP's entities over the same model arrays its collision holds, so a door's move is the collision's
        var doors = Enumerable.Range(0, areas.Length).ToDictionary(i => i, i => BspEntitySetup.Build(bsps[i] is { } bsp ? BspEntityKeysReader.Read(bsp) : [],
            areas[i].Mover.Models, areas[i].Offset));
        var level = new WalkLevelData(TerrainCollisionBuilder.Tiles(map), TerrainCollisionBuilder.Water(map, WaterTableReader.Read(image), TrigTables.Game), interiors, areas);
        var fresh = Fresh(ref save, files, interiors, tables.MineGroups);
        var contents = LevelContents.Load(save, files, image, tables, areas, interiors, fresh);
        var itemKinds = WithPouchModel(files.Exists(ItemFile) ? ItemRulesReader.Read(files.Read(ItemFile)) : [], save.GameRules);
        var members = Members(save, files, tables, itemKinds, out var modelFiles);
        var game = new StartingGame(save.Spoke, save.PartySlots, save.BannerLeaders, save.Steered, save.CameraMan, save.CameraRotation, save.OwnCamera, save.WorldClockSeconds, members)
        {
            Creatures = contents.Creatures,
            CreatureCount = contents.CreatureCount,
            Nav = contents.Nav,
            RandomSeed = contents.RandomSeed, GameRules = save.GameRules,
            Ready = (save.ReadyModes, save.ReadyData), ReadyTargets = save.ReadyTargets,
            Torches = save.Torches, SpellLights = save.SpellLights, SpiritEye = save.SpiritEye,
            Held = (save.CombatIds, save.LatchedProps, save.InspectLevels, save.InspectTraps),
            NpcMindBits = save.NpcMindBits, NpcStatus = save.NpcStatus ?? [], NpcStopTime = save.NpcStopTime ?? 0, Portals = save.Portals,
            Props = contents.Props, PropMaker = contents.PropMaker, CrateEffects = CrateEffectTableReader.Read(image),
            // the load's draws the world makes (the trees' kinds, the props' animated textures)
            Foliage = contents.FoliageDraw,
            PropTextureFrames = contents.PropTextureFrames,
            FirstTerrainSlot = save.Segment?.FirstObject ?? 0,
            // the item rules' reader (the fight's fields and the rest: names, icon, weight, ...), the icon sizes and the spells' places
            ItemKinds = itemKinds, ItemIcons = ItemExeTables.IconSizes(image), EntityNames = BspEntityNameTable.Read(image),
            SpellPlaces = ItemExeTables.SpellPlaces(tables.Spells), Characters = Content.ExeTables.CharacterExeTables.Read(image),
            // orig: _gSpellData (spells.c); the fields SpellFacts holds, from WW.Content's rows
            Spells = [.. tables.Spells.Select(s => new SpellFacts(s.Id, s.Level, s.Flags) { School = (sbyte)s.School, CastTimeMs = s.CastTimeMs, ManaCost = s.ManaCost, Targeting = (byte)s.Targeting, NeedsTarget = s.NeedsTarget, CastAnimation = s.CastAnimation })],
            Texts = Texts(files, save),
            Events = save.Segment is { } segment ? LevelEvents.Load(save, segment, files, [.. areas.Select(a => a.Offset)], doors, fromSegment: fresh is null) with { Hulls = tables.ClipHulls } : null,
            // the boxes' locks and traps, and the treasure they hold
            Traps = LevelTreasure.Traps(save.Spoke, save.Segment?.Events, files),
            TreasureRecords = LevelTreasure.Records(files),
            TreasureLists = LevelTreasure.Lists(files),
            // the spells' effects' set lengths and model frames
            EffectSetFrames = EffectModels.SetFrames(EffectCacheTables.FileNames(image), files), EffectSetPictures = EffectModels.SetPictures(EffectCacheTables.FileNames(image), files), TwistedMasterSize = EffectModels.MasterSize(files),
            // the bursts' types (particle.c's emitters)
            BurstTypes = files.Exists(EmitterFile.Name) ? EmitterFile.Read(files.Read(EmitterFile.Name)) : [],
            EffectModelFrames = EffectModels.Frames(files),
            // a summoned creature from its template; a member's body of another form, read for its slot
            Summoned = kind => contents.Summoned(kind)?.Creature, MemberModelOf = MemberModels(files, tables),
            // the dialogue files through the script readers: every NPC's and guildmaster's script, loaded at the start
            NpcScripts = Scripts(files, DialoguePak.NpcFile, DialoguePak.NpcSlots, DialoguePak.Npcs, DialoguePak.Npc),
            GuildScripts = Scripts(files, DialoguePak.GuildFile, DialoguePak.GuildSlots, DialoguePak.Guildmasters, DialoguePak.Guildmaster),
            // the lexicon (the NPC talk's reader) and the pools' and fires' tables from the EXE (HazardTablesReader)
            Lexicon = ReadLexicon(files),
            NpcRecords = NpcRecords(files),
            NpcStates = NpcStates(save), MessageIds = fresh is null ? MessageIds(save) : null,
            Pools = HazardTablesReader.ReadPools(image),
            Fires = HazardTablesReader.ReadFires(image),
            EncounterTables = EncounterTablesReader.Read(image),
            // the fight's sound tables (its hits', armour's and spells' sounds)
            FightSounds = SoundExeTables.Fight(image),
            // how long each sound of the sound list plays (the placed and ambient sounds sound for their length)
            SoundLengthMs = new SoundAssets(files).LengthMs,
            // the speech files (the speech queue's driver answers from them)
            Speech = new SpeechFileFacts(files.Exists(PathsFile) ? SpeechFiles.Folders(files.Read(PathsFile)) : WW.Core.Speech.SpeechFolders.Default, files.Exists,
                path => SpeechFiles.PlayMs(files.Read(path))),
        };
        var itemModels = tables.Models.Items.Select(m => m.FileName.Length == 0 ? "" : ModelRoot + ItemFolder + m.FileName).ToArray();
        game = WithSavedLists(WithItemModels(game, itemModels, tables, files) with { FreshEntries = contents.FreshEntries }, save, image);
        return new WalkStart(game, level, modelFiles, contents.Objects, contents.CreatureModels)
        {
            Foliage = contents.Foliage,
            ItemModels = itemModels, MemberLook = new Screens.MemberDress(files).Of, HelmFitOf = HelmFitOf(files),
            CreatureModelOf = kind => contents.Summoned(kind)?.ModelName ?? "",
            // the town's hub, where the game has its files (a cut-down test folder may not)
            Town = game.Texts is { } texts && files.Exists(Screens.TownContent.FirstFile) ? Screens.TownContent.Load(files, image, texts.Strings) : null,
            Save = save, Files = files, Restock = restock,
            Reload = again => Load(again, files), FirstSegment = spoke => files.Exists(NewGameWorld.SegmentFile(spoke)) ? SegmentReader.Parse(files.Read(NewGameWorld.SegmentFile(spoke))) : null,
        }.WithBooks(save.Spoke, files, image, [.. areas.Select(a => a.Offset)]);
    }

    // a level never visited (no segment in the save's archive nor the game's folder) is built from its object lists: their load, and the segment they leave
    // becomes the save's (the level is written over it as the party leaves); null for a save with the level's segment
    // orig: LoadSpokeSegment_ (d6spoke.c); SegRead_Segment_ answers -1, then its jump table
    private static LevelObjects? Fresh(ref SaveGame save, IGameFiles files, InteriorMap interiors, MineGroupTable mines)
    {
        if (save.Segment is not null)
        {
            return null;
        }
        var (lists, segment) = LevelContents.Fresh(save.Spoke, files, interiors, mines);
        save = save with { Segment = segment };
        return lists;
    }

    /// <summary>
    /// A level's terrain and its BSPs: an outdoor level's map and the BSPs its object list places, or a dungeon's empty terrain with the null BSP first and
    /// then the EXE's placements of that level in the order it loads them.
    /// </summary>
    // orig: LoadSpokeSegment_ (d6spoke.c): Terrain_Load_ and LoadTerrainBsps_ where the level has a map; else
    // orig: Terrain_Null_, Terrain_BSPNull_, Terrain_BSPLoad_ (terrain.c): a dungeon's terrain and its BSPs
    // C: Terrain_Null_ leaves no tiles and no BSPs; Terrain_BSPLoad_ comes once per placement
    // C: the dungeon levels are the jump table's other cases; each calls Terrain_BSPNull_ before its first Terrain_BSPLoad_
    private static List<StartingMember> Members(SaveGame save, IGameFiles files, GameExeTables tables, IReadOnlyList<WW.Core.Fight.ItemKind> kinds, out string[] modelFiles)
    {
        modelFiles = new string[Party.Size];
        var members = new List<StartingMember>();
        foreach (var m in save.Members)
        {
            // the body of the member's form (RestoreCurrentGame_'s MyPCModel_): its own model, or a polymorph's; a character body in robes its robe variant
            var kind = (short)MemberForms.Model((short)m.Character.PolymorphForm, m.Character.Gender, m.Character.ModelKind);
            var name = ModelName(tables.Models, kind, InRobes(m.Record, kinds));
            modelFiles[m.Slot] = name;
            var model = files.Exists(name) ? ModelReader.Parse(files.Read(name)) : null;
            var body = BodyModel.Load(model, m.Slot, kind, null);       // a member's own model slot (128 + slot), no template
            members.Add(Member(m, model) with { Fight = FightData.Member(m), Animations = body.Animations, Attachments = body.Attachments, FrameMotion = body.FrameMotion, EyeParts = ModelEyes.Parts(model), EyesShutAtLoad = m.Character.PolymorphForm == 0,
                ModelSets = model is null ? [] : Screens.MemberAnimation.Sets(model), SpellMemory = m.SpellMemory, VampireBoon = m.VampireBoon, SpecialOperation = m.SpecialOperation,
                RestoreMan = m.Man is { } man ? c => LevelContents.ManFields(c, man) : null, Frame = m.Man?.ObjectFrame ?? 0 });
        }
        return members;
    }

    // the mount records the save's members and the segment's creatures hold, in the readers' order
    // orig: RestoreCurrentGame_, SegRead_MonsterData_ (segwrite.c)
    private static List<(int, Core.PartyMovement.MountRecord)> MountRecords(SaveGame save) =>
        [.. save.Members.Where(m => m.MountRecord is not null).Select(m => ((int)m.Mount, MountRecordReader.Parse(m.MountRecord))),
            .. (save.Segment?.Creatures ?? []).Where(c => c.SavedMountRecord() is not null).Select(c => ((int)c.Mount, MountRecordReader.Parse(c.SavedMountRecord())))];

    private static (TerrainMap Map, InteriorMap Interiors) Terrain(int spokeNumber, IGameFiles files, GameExeTables tables)
    {
        var spoke = $"SPOKE{spokeNumber:00}";
        if (files.Exists(spoke + ".TMR"))
        {
            var map = TerrainMapReader.Parse(files.Read(spoke + ".TMR"));
            return (map, LevelInteriorsReader.ForOutdoorSpoke(ObjectListReader.Parse(files.Read(spoke + ".TOL")), map));
        }
        var placed = tables.DungeonPlacements.Where(p => p.Spoke == spokeNumber).ToArray();
        if (placed.Length == 0)
        {
            throw new ContentFormatException($"the save is on level {spokeNumber}, which has neither an outdoor map {spoke}.TMR nor a dungeon placement");
        }
        return (new TerrainMap(0, 0, ReadOnlyMemory<byte>.Empty, [], []), LevelInteriorsReader.ForDungeon([null, .. placed]));
    }

    // the NPCs' records by number (record n at 36 * n, the first a header: NpcDatabase's split), the words LoadNPC_ copies; empty where the file is missing
    // orig: LoadNPC_ (npc.c); the file's +0x18 gold, +0x1C, +0x1E, +0x20, +0x22 words (as the original behaves)
    private static IReadOnlyList<StartingNpcRecord> NpcRecords(IGameFiles files)
    {
        if (!files.Exists(NpcFile))
        {
            return [];
        }
        var table = NpcDatabase.Parse(files.Read(NpcFile));
        var records = new StartingNpcRecord[table.Records.Count + 1];
        foreach (var r in table.Records)
        {
            // NpcDatabase's names: InventoryTreasureA +0x1C, PricePercent +0x1E (the NPC's selling percent), Trader +0x20 (its buying percent), InventoryTreasureB +0x22
            records[r.Id] = new StartingNpcRecord(unchecked((int)r.Gold), unchecked((short)r.InventoryTreasureA), unchecked((short)r.PricePercent),
                unchecked((short)r.Trader), unchecked((short)r.InventoryTreasureB));
        }
        return records;
    }

    // the save's active NPCs with their records' script half (SegmentReader), as Core's plain data
    // orig: SegRead_NPCData_ (segwrite.c)
    private static IReadOnlyList<StartingNpcState> NpcStates(SaveGame save) =>
        save.Segment is not { } segment ? [] :
        [.. segment.Npcs.Select(n => new StartingNpcState(n.ActiveSlot, n.Creature, n.Number, n.Purse, n.Stock, n.Prices, n.SellList, n.RunState, n.Trade, n.Flags,
            n.ByeRange, n.IdleSeconds, n.Handlers, n.YieldMark,
            [.. n.Acts.Select(a => new NpcAction(a.By, a.Act, a.Argument) { Resume = a.Resume, Extra = a.Extra, Talk = a.Text })],
            [.. n.Waits.Select(w => (w.Member, w.Kind, w.Resume, w.MsLeft))], SegmentNpcWaits.Of(n.WaitEntries)))];

    // the NPCs' message ids and queue a level read from its segment takes (a level never visited reads none)
    // orig: SegRead_NPCMSGQueue_ (segwrite.c)
    private static StartingMessageIds? MessageIds(SaveGame save) =>
        save.Segment?.MessageIds is { } ids ? new StartingMessageIds(ids.Last, ids.Ids, ids.Npcs) { Queued = ids.Queued, Places = ids.Places } : null;

    // the lexicon, NPCDATA.PAK's first slot; empty where the file is missing
    // orig: LoadLexiKeys_ (npc.c); C# (LexiconReader)
    private static WW.Core.Scripts.Lexicon ReadLexicon(IGameFiles files) =>
        files.Exists(DialoguePak.NpcFile) ? LexiconReader.Read(DialoguePak.Slots(files.Read(DialoguePak.NpcFile), DialoguePak.NpcSlots, DialoguePak.NpcFile)[0], DialoguePak.NpcFile)
            : WW.Core.Scripts.Lexicon.Empty;

    // one dialogue file's scripts by number, none where the file is missing
    // orig: LoadNpcPakHead_, NPCLoadCode_ (npc.c); LoadGmPakHead_, GMLoadCode_ (guild.c); C# (DialoguePak)
    /// <summary>The quest items of the game's files: the kinds' quest mark and the kinds the NPCs' and guildmasters' scripts take or wait for.</summary>
    // new: the town's shops ask it (switch S3), as the walk's thefts do (WalkWorld's QuestKinds)
    public static WW.Core.Scripts.QuestKinds QuestItems(IGameFiles files, IReadOnlyList<WW.Core.Fight.ItemKind> kinds) =>
        new(kinds, Scripts(files, DialoguePak.NpcFile, DialoguePak.NpcSlots, DialoguePak.Npcs, DialoguePak.Npc),
            Scripts(files, DialoguePak.GuildFile, DialoguePak.GuildSlots, DialoguePak.Guildmasters, DialoguePak.Guildmaster));

    private static IReadOnlyList<DialogueScript> Scripts(IGameFiles files, string file, int slots, int count, Func<IReadOnlyList<byte[]>, int, DialogueScript> script)
    {
        if (!files.Exists(file))
        {
            return [];
        }
        var all = DialoguePak.Slots(files.Read(file), slots, file);
        return [.. Enumerable.Range(0, count).Select(n => script(all, n))];
    }

    // the texts and names the messages use; null where a text file is missing (the walk then shows no messages)
    // orig: LoadStrings_ (d6string.c), InitTextMessages_ (textmsg.c), LoadFonts_ (deep6.c)
    // gFont[12]; the names: pc +8, the templates of D6MONS.DAT, Item[] of D6ITEM.DAT
    private static StartingTexts? Texts(IGameFiles files, SaveGame save)
    {
        string[] needed = [TextReaders.StringFile, TextReaders.MessageFile, TextReaders.DialogFontFile, MonsterFile, ItemFile];
        if (!needed.All(files.Exists))
        {
            return null;
        }
        var members = new string[Party.Size];
        foreach (var m in save.Members)
        {
            members[m.Slot] = m.Character.Name;
        }
        var templates = MonsterDatabase.Parse(files.Read(MonsterFile)).Records.ToDictionary(r => r.Id, r => NameFixes.Monster(r.Id, r.Name));
        var kinds = new string[ItemKindReader.Slots];
        var unknown = new string[ItemKindReader.Slots];
        Array.Fill(kinds, string.Empty);
        Array.Fill(unknown, string.Empty);
        var items = ItemDatabase.Parse(files.Read(ItemFile)).Records;
        for (var i = 0; i < items.Count && i + 1 < kinds.Length; i++)
        {
            kinds[i + 1] = NameFixes.Item(items[i].Id, n => n >= 1 && n <= items.Count ? items[n - 1].Name : string.Empty);
            unknown[i + 1] = items[i].UnidentifiedName;
        }
        return new StartingTexts(TextReaders.ReadStrings(files.Read(TextReaders.StringFile)), TextReaders.ReadMessages(files.Read(TextReaders.MessageFile)),
            TextReaders.ReadFont(files.Read(TextReaders.DialogFontFile), TextReaders.DialogFontFile), members, templates, kinds, unknown)
        {
            PanelFont = TextReaders.ReadFont(files.Read(TextReaders.PanelFontFile), TextReaders.PanelFontFile),
            NewWordFont = TextReaders.ReadFont(files.Read(TextReaders.NewWordFontFile), TextReaders.NewWordFontFile),
            TalkPaks = WalkStart.TalkPaks(files),
            SpellMask = WW.Content.Screens.IndexedPictureReader.Read(files.Read(WW.Content.Screens.IndexedPictureReader.SpellMaskFile), WW.Content.Screens.IndexedPictureReader.SpellMaskFile),
        };
    }

    /// <summary>The start with the party set down elsewhere (x, y, z, heading): a viewing aid for a host, not game logic.</summary>
    // new: no original counterpart; the --place option of the SDL host
    public static WalkStart Placed(WalkStart start, IReadOnlyList<float> place)
    {
        var at = new Vec3(place[0], place[1], place[2]);
        var turned = new Vec3(0f, place[3], 0f);
        return start with
        {
            Game = start.Game with
            {
                Members = [.. start.Game.Members.Select(m => m with { Position = at, Angles = turned, WalkGoal = at })],
                CameraRotation = [.. start.Game.CameraRotation.Select(_ => turned)],
            },
        };
    }

    /// <summary>
    /// The wall flags of the outdoor tile at x, z of the start's level (<see cref="Assets.HorizonGround.WallsAt"/>), 0 without the map: a host's <c>--place</c>
    /// warns when its spot is inside a forest's walls.
    /// </summary>
    // new: no original counterpart; a viewing aid for the SDL host
    public static int WallsAt(WalkStart start, IGameFiles files, float x, float z) => Assets.HorizonGround.Load(files, start.Game.Spoke)?.WallsAt(x, z) ?? 0;

    /// <summary>As <see cref="Placed(WalkStart, IReadOnlyList{float})"/>, first telling <paramref name="walls"/> the spot's tile's wall flags (<see cref="WallsAt"/>).</summary>
    // new: no original counterpart; the SDL host's --place
    public static WalkStart Placed(WalkStart start, IReadOnlyList<float> place, IGameFiles files, Action<int> walls)
    {
        walls(WallsAt(start, files, place[0], place[2]));
        return Placed(start, place);
    }

    /// <summary>
    /// The walk with another member steered, leading its row and followed by the view: a host option that sets the start's <c>gPCaop</c>, camera man and row
    /// leader as a click on the member's portrait does in the game (<c>WalkInterface</c>'s <c>SetPCAOP_</c>). A slot with no member leaves the start as it is.
    /// </summary>
    // new: a host option over the save's gPCaop, gCamMan and gBannerLeader (SaveGame.Steered, CameraMan, BannerLeaders)
    public static WalkStart Steered(WalkStart start, int member)
    {
        if (start.Game.Members.FirstOrDefault(m => m.Slot == member) is not { } steered)
        {
            return start;
        }
        var leaders = start.Game.BannerLeaders.ToArray();
        leaders[steered.Group] = member;
        return start with { Game = start.Game with { Steered = member, CameraMan = member, BannerLeaders = leaders } };
    }

    private static BspArea Area(PlacedInterior placed, BspLevel? bsp, ClipHullSizes sizes) => bsp is null
        ? new BspArea(new BspMover(new CollisionHull([], [], [], [], []), [], sizes), placed.Origin)
        : new BspArea(new BspMover(bsp.ToCollisionHull(), bsp.ToPlacedModels(), sizes), placed.Origin) { LeafLights = [.. bsp.Leaves.Select(l => l.AmbientLight)] };

    // a model kind's file: the monster model table's first 17 entries are the character bodies, from their own folder, a body in robes as its robe variant
    // orig: LoadMonsterModel_ (monster.c); as the original behaves: below kind 17 PCInRobes_ of the member's record picks the robe's
    // name (two letters and ROBE.MDL) or the entry's, sprintf_'d into the character folder; the rest from the monsters' folder
    private static string ModelName(ModelNameTables models, short kind, bool robed)
    {
        var entry = models.Monsters[kind].Model.FileName;
        return kind < ModelNameTables.FirstMonsterModel ? ModelRoot + PcFolder + (robed ? ModelNameTables.RobeFile(entry) : entry) : ModelRoot + MonsterFolder + entry;
    }


    // an item model's attach points (its drawing origin, where it sticks), its group table's length and its animated textures' frame counts (its extensions of
    // kind 1), read when first asked
    // new: the start's three questions about an item model, answered from the model's file and the EXE's model tables
    // the game's unused leather pack (models/item/backpack.mdl, item model 51): no kind of the game's data uses it, and it is a small item's size
    // (about 300 across, a long sword 540); the unused leatherbag.mdl (188) is the pouch's look but about 1000 across
    private const short PouchModel = 51;

    // BUG: with switch 2.2.4 on (Fixed) a pouch without a model lies on the ground as the leather pack, so it is picked up again with what it holds: the
    // game's Pouch (kind 95) has model 0, and PutItemInTheWorld_ makes no object for it, so the original's dropped pouch is lost (DroppedInstanceTests)
    private static T WithPouchModel<T>(T kinds, Core.RuleSets.GameRules rules) where T : IReadOnlyList<ItemKind>
    {
        foreach (var k in kinds)
        {
            if (rules.IsOn(Core.RuleSets.RuleSwitches.PouchesHoldItems) && Core.Items.PouchRules.IsPouch(k) && k.Model <= 0)
            {
                k.Model = PouchModel;
            }
        }
        return kinds;
    }

    private static StartingGame WithItemModels(StartingGame game, string[] itemModels, GameExeTables tables, IGameFiles files)
    {
        var itemPoints = new Dictionary<int, WW.Core.Physics.ModelAttachments?>();
        var itemFrames = new Dictionary<int, IReadOnlyList<int>>();
        var itemGroups = new Dictionary<int, int>();
        return game with
        {
            ItemPolygonGroups = number =>
            {
                if (!itemGroups.TryGetValue(number, out var groups))
                {
                    var file = number >= 0 && number < itemModels.Length ? itemModels[number] : "";
                    itemGroups[number] = groups = file.Length > 0 && files.Exists(file) ? ModelEyes.Parts(ModelReader.Parse(files.Read(file))) : 0;
                }
                return groups;
            },
            ItemAttachments = number =>
            {
                if (!itemPoints.TryGetValue(number, out var points))
                {
                    var file = number >= 0 && number < itemModels.Length ? itemModels[number] : "";
                    points = file.Length > 0 && files.Exists(file) ? BodyAttachments.Of(ModelReader.Parse(files.Read(file)), kept: null) : null;
                    itemPoints[number] = points;
                }
                return points;
            },
            ItemTextureFrames = number =>
            {
                if (!itemFrames.TryGetValue(number, out var frames))
                {
                    itemFrames[number] = frames = number >= 0 && number < tables.Models.Items.Count ? LevelContents.AnimatedTextureFrames(tables.Models.Items[number], files, tables) : [];
                }
                return frames;
            },
            HelmHair = HelmHairOf(files),
        };
    }

    // the hair style a helmet's record names for a model (D6HELM.DAT), null where the file has no record for it
    // orig: GetHelmData_ (scenload.c); C# (HelmTable.Find)
    private static Func<int, int, short?> HelmHairOf(IGameFiles files)
    {
        var helms = files.Exists(HelmFile) ? HelmDatabase.Parse(files.Read(HelmFile)) : null;
        return (model, helm) => helms?.Find(model, helm)?.HairStyle;
    }

    // the fit of a helmet's record for a model (D6HELM.DAT), none where the file has no record for it
    // orig: GetHelmData_ (scenload.c); C# (HelmTable.Find, HelmFit.Of)
    private static Func<int, int, SceneFit> HelmFitOf(IGameFiles files)
    {
        var helms = files.Exists(HelmFile) ? HelmDatabase.Parse(files.Read(HelmFile)) : null;
        return (model, helm) => helms?.Find(model, helm) is { } found ? Screens.HelmFit.Of(found) : SceneFit.None;
    }

    // the segment's slots of what the level made and its dropped items' list, and the EXE's fountains with the save's timers (ReadFountainTimers_), the obelisks' places and the events' sounds
    private static StartingGame WithSavedLists(StartingGame game, SaveGame save, ExeImage image) => game with
    {
        // a level never visited keeps InitGenEnc_'s and InitWorldItemList_'s empty slots (the world's own)
        MadeSlots = game.FreshEntries is null && save.Segment?.Events is { Slots: var slots } events && events.WorldItemList() is var (index, items)
            ? new LevelMadeSlots(slots.EncounterIndex, slots.Encounters, slots.FaunaIndex, slots.Fauna, slots.Conjured, slots.ConjureTime, slots.ConjureTurn, index, items) : null,
        Fountains = WithTimers(FountainTableReader.Read(image), save.FountainTimers),
        Obelisks = ObeliskTablesReader.Read(image),
        MountRecords = MountRecords(save),
        EventSounds = EventSoundTableReader.Read(image),
    };

    // the save's timers over the table's, six a fountain in the table's order, where the save has as many
    private static WW.Core.Events.Fountain[] WithTimers(WW.Core.Events.Fountain[] fountains, IReadOnlyList<int> timers)
    {
        var six = WW.Core.Characters.Party.Size;
        if (timers.Count == fountains.Length * six)
        {
            for (var i = 0; i < timers.Count; i++)
            {
                fountains[i / six].Timer[i % six] = timers[i];
            }
        }
        return fountains;
    }
}
