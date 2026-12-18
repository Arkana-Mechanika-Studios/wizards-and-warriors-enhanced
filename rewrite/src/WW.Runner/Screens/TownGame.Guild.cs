using WW.Content.Sound;
using WW.Core.Composition;
using WW.Core.Items;
using WW.Core.Screens;

namespace WW.Runner.Screens;

// orig: GMData_Read_, GMData_Write_ (deep6.c)
public sealed partial class TownGame
{
    /// <summary>The town's writable files, initially kept in memory. A host may supply its own folder before play.</summary>
    public TownFiles ShopFiles
    {
        get => _shopFiles;
        set
        {
            _shopFiles = value;
            LoadGuild();
        }
    }

    private TownFiles _shopFiles = null!;

    private void OpenShopFiles(bool fromArchive)
    {
        _shopFiles = TownFiles.InMemory(Files, () => Folder.Files);
        if (fromArchive)
        {
            RestoreGuild();
        }
        else
        {
            LoadGuild();
        }
    }

    private void LoadGuild()
    {
        ShopFiles.ReadGuild(Party.Guild);
        CopyGuildToArchive();
    }

    /// <summary>
    /// The message globals the guildmasters' talk uses (the ids and the queue): the program's, which the walks share (the walk the party came back from sets
    /// them); each visit starts them afresh in part (<see cref="Core.Scripts.MessageTables.ClearForGuildmaster"/>).
    /// </summary>
    // orig: _gMsgMDRID, _gMsgID, _gMsgIDNPC, _npcMsgIDX and the queue's tables (npc.c): globals of the program
    public Core.Scripts.MessageTables Messages { get; set; } = new();

    /// <summary>Restores the flags from the working archive and updates the loose file.</summary>
    public void RestoreGuild()
    {
        Party.Guild.Warship = Folder.Files.Warship;
        Party.Guild.Unique = unchecked((uint)Folder.Files.UniqueBits);
        WriteCheckpoint(() => ShopFiles.WriteGuild(Party.Guild));
    }

    /// <summary>Persists the current flags both for a later program start and for the next packed save.</summary>
    public void SaveGuild()
    {
        CopyGuildToArchive();
        WriteCheckpoint(() => ShopFiles.WriteGuild(Party.Guild));
    }

    private void CopyGuildToArchive()
    {
        Folder.Files.Warship = Party.Guild.Warship;
        Folder.Files.UniqueBits = unchecked((int)Party.Guild.Unique);
    }

    // a building of the town opens over its rules: its guildmaster greets the member steered
    // orig: PlayDeep6_ (deep6.c); its cases 5, 6, 12: Deep6Hall_, Deep6Yard_, Deep6Tavern_, then SaveLocalParty_
    private bool Open(int gm, IBuildingRules rules)
    {
        var content = Buildings;
        if (Party.Count == 0 || gm >= content.Scripts.Count)
        {
            Asked.Add(rules.Screen.ToString());
            OpenHub(Town);
            return false;
        }
        _hub = null;
        var (equipment, inventory) = GameItems();
        _building = new TownBuilding(Party, inventory, GuildmasterTalk(gm, equipment, inventory), rules, new ClassicBuildingLayout(_content.PanelFont ?? WW.Core.Text.FontMetrics.None), this, Sounds);
        return true;
    }

    // a guildmaster's talk over the town's party, the local members' journals opened for it (LoadLPCJournals_); the NPCs' status (NPCSTATE) is the working
    // files' world data's, which the walk wrote as it left a level (gNpcStatus is one global: ReturnToTown_'s SaveWorldGameData_, LoadWorldGameData_)
    // orig: GMInitSpoke_, GMInitGM_ (guild.c); LoadLPCJournals_ before them (InitGareth_, the buildings' Init)
    private Func<IBuildingSeams, BuildingTalk> GuildmasterTalk(int gm, Equipment equipment, Inventory inventory)
    {
        var content = Buildings;
        var journal = Journals.Open(Party);
        return seams =>
        {
            var (driver, queue) = MakeVoice();
            return new BuildingTalk(gm, content.Names[gm], content.Scripts[gm], Party, States, Folder.NpcStatus, inventory, _content.Levels(Random),
                _content.Spells, Restricted(inventory, equipment, content), Random, seams, journal, content.Keywords, Messages, Rules()) { Speech = queue, Voice = driver, Stock = Stock };
        };
    }

    // the speech queue a guildmaster's lines go to: the files of the game's speech folders, played in the frame's time; with SpeechOff none starts
    // orig: PlayPCTalk_, CheckSFXQueue_ (soundefx.c); LoadPaths_ reads the folders from SSPATH.DAT
    private (WalkSpeechDriver Driver, Core.Speech.SpeechQueue Queue) MakeVoice()
    {
        var driver = new WalkSpeechDriver(Files.Exists, path => SpeechFiles.PlayMs(Files.Read(path)), Sounds) { SoundOff = SpeechOff };
        var folders = Files.Exists(PathsFile) ? SpeechFiles.Folders(Files.Read(PathsFile)) : Core.Speech.SpeechFolders.Default;
        // the queue's species are the creatures': a guildmaster's lines ('K') do not read them
        return (driver, new Core.Speech.SpeechQueue(driver, _ => 0, folders));
    }

    // the local members' journals while in a building (LoadLPCJournals_, CloseLPCJournals_)
    private TownJournals Journals => _journals ??= new TownJournals(() => Folder);
    private TownJournals? _journals;
}
