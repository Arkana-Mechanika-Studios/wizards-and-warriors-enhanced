using WW.Content.Maps;
using WW.Content.Saves;
using WW.Runner.Screens;
using WW.Content.Scenes;
using WW.Core.Composition;
using WW.Core.Screens;
using WW.HostApi;

namespace WW.Runner.Walk;

// new: the walk's working files as the level's map and the save use them: the map made from the folder's files when a world starts, put back there when the
// level is left or the game saved
public sealed partial class WalkGame
{
    // the working files of a walk without its town (a replay's walk from a save): the loaded save's, made when first asked
    private WorkingFiles? _ownFolder;

    /// <summary>
    /// The game's working files (the levels the party left as their written segments, the world data, the adventure's archive): the town's,
    /// else the loaded save's.
    /// </summary>
    public WorkingFiles Folder => _home?.Folder ?? (_ownFolder ??= _walkStart.SaveBytes.Length > 0 ? WorkingFiles.FromSave(_walkStart.SaveBytes.ToArray()) : WorkingFiles.Empty);

    /// <summary>
    /// The game's files as this game plays them (its mods' changes, pictures and models laid in): the town's, else the start's; null when a test made the walk
    /// without files. A load that plays other mods changes them; the drawing follows (a host draws the game's pictures and models from these).
    /// </summary>
    public Assets.IGameFiles? Files => _home?.Files ?? _walkStart.Files;

    // a save's game becomes the town's: its mods' files (the loaded game's mods may not be the one's before), the town's party to the roster, then the
    // roster and the levels' segments from the save's archive, less the stock files of the shops a mod joining at this load restocks
    // orig: RestoreCurrentGame_, RestoreArchive_ (segwrite.c); PartyToInn_, and the save's archive restored (ROSTER.DAT, D6SEGnn.GAM ...)
    private static void RestoreHome(TownGame home, byte[] save, WalkStart start)
    {
        home.Play(start.Files ?? home.Files);
        home.Folder = WorkingFiles.FromSave(save);
        home.Restore(GameArchive.OfSave(save));
        home.RestoreGuild();
        foreach (var file in start.Restock)
        {
            home.Folder.Files.Set(file, null);
        }
    }

    private WalkWorld? _mapped;

    /// <summary>The start the world was made from (its level's map file and pictures).</summary>
    internal WalkStart WalkStart => _walkStart;

    // a world started (a load, a level entered, a save loaded) gets its level's map from the folder's files, before its first frame, and its talk the journals
    // orig: LoadSpokeSegment_ (d6spoke.c); jhpMap_Create_(0, gSpokeNumber), which reads maps/lm0b<spoke>.fog and .mrk
    private void AttachMap()
    {
        if (_mapped != _world)
        {
            _mapped = _world;
            _world.Automap ??= _walkStart.Automap(Folder);
            _journalFiles = null;
            _world.Npcs.TalkSeams.Journal = NpcJournal;
        }
    }

    // jentry.c's state, kept for the game's life as the original's globals; its files over the folder, opened when first asked after a world began
    private readonly Content.Journal.JournalState _journalState = new();
    private Content.Journal.JournalFiles? _journalFiles;

    // the journals of the party's members of the local player, open
    // orig: LoadPCJournals_ (jentry.c); Deep6Spoke_ (d6spoke.c) calls it as the world begins; C#: at the first use after it (nothing
    // reads or writes the files between)
    private Content.Journal.JournalFiles Journals()
    {
        if (_journalFiles is null)
        {
            _journalFiles = new Content.Journal.JournalFiles(_journalState, new FolderJournals(() => Folder));
            _journalFiles.OpenAll(LocalMembers().Select(m => (m, RosterSlotOf(m))));
        }
        return _journalFiles;
    }

    // the party's members (gPartyI, in order) of the local player (pc +0 is gLocalPlayer)
    private IEnumerable<int> LocalMembers()
    {
        var w = _world.LexiconWorld;
        return Enumerable.Range(0, w.PartyCount).Select(w.Member).Where(m => w.Record(m).Player == w.LocalPlayer);
    }

    // a member's roster slot (pc +4): the saved record's, else the walk's record's
    private int RosterSlotOf(int member)
    {
        var saved = _walkStart.Save?.Members.FirstOrDefault(m => m.Slot == member)?.Record;
        return saved is { Count: Content.Saves.MemberRecordBytes.Size } r ? Content.Saves.MemberRecordBytes.Read([.. r]).RosterSlot : _world.Inventory.Members[member]?.RosterSlot ?? -1;
    }

    // an NPC's message in the journals of the local members it reaches
    // orig: MakeNPCJournalEntry_ (npc.c); SetNPCLinkArray_ (npc.c) is MemberLexicon.Linked
    private void NpcJournal(int npc, int member, int line, byte[]? text)
    {
        var c = _world.Creatures[npc];
        new Content.Journal.JournalEntries(_journalState, Journals()).NpcEntry(c.Mind is not null, c.Species, member, line, text, () =>
        {
            var linked = _world.Lexicon.Linked(npc, member);
            return LocalMembers().Where(m => linked[m]);
        });
    }

    // the level's map and the journals put away in the folder: for a save, or as the party leaves for the town (the journals closed too)
    private void PutAway(bool leaving)
    {
        PutMapAway();
        PutJournalsAway(close: leaving);
    }

    // the journals written to the folder (a save packs them), or written and closed (the party goes back to the town)
    // orig: FlushPCJournals_ (SaveCurrentGame_ calls it), ClosePCJournals_ (ReturnToTown_) (jentry.c)
    private void PutJournalsAway(bool close)
    {
        if (close)
        {
            Journals().CloseAll(LocalMembers());
            _journalFiles = null;
            return;
        }
        Journals().FlushAll(LocalMembers());
    }

    // the journal's set-up: a member's journal, the fonts, the index's top names (jindexDEFSTR: D6STRING 7500 to 7503), the experience page's pages by the
    // member's whole record (Fixed 8.9: every class)
    private JournalSetup JournalSetupOf() =>
        new(JournalOf, _walkStart.JournalFonts, [.. Enumerable.Range(7500, 4).Select(n => _start.Texts?.Strings.Text(n) ?? "")])
        {
            ExperiencePages = member => Screens.ScreenValues.Saved(this, member) is { } saved ? Core.Screens.JournalClasses.Pages(saved, Rules) : 1,
            Words = JournalWords,
        };

    /// <summary>A language pack's words the journal's entries are laid out in (the host's, with a pack); null: the English, as the original.</summary>
    public Func<string, bool, int, IReadOnlyList<string>>? JournalWords { get; set; }

    // a member's journal: the file of its roster slot in the working files, its journal opened and written there first
    // orig: PCJournal_ (journal.c); GetPCJournal_ with the record's +4, then FlushPCJournal_, before the page reads the file
    private Core.Screens.IJournalSource? JournalOf(int member)
    {
        var slot = RosterSlotOf(member);
        if (slot >= 0)
        {
            Journals().Get(member, slot);
            Journals().Flush(member);
        }
        var bytes = slot >= 0 ? Folder.Files.File(Content.Saves.JournalFile.FileName(slot)) : null;
        return new Screens.JournalSource(bytes is { Length: >= Content.Saves.JournalFile.HeaderBytes } ? Content.Saves.JournalFile.Parse(bytes) : null,
            _start.NpcScripts, _start.GuildScripts, _walkStart.JournalNames);
    }

    // the level-up's tables and places from creation's files, read once
    // orig: PCLevelUp_ (pccreate.c); the tables InitPCCreate_ reads, ChooseSkill_'s and ButtABReq_'s places
    private Core.Screens.LevelUpRules? LevelUpRulesOf()
    {
        if (_levelUpRules is null && _walkStart.Creation?.Invoke() is { } c && c.SheetLayout is ClassicSheetLayout sheet)
        {
            var layout = new ClassicCreationLayout(sheet, name => c.PanelFont?.StrWidth(name) ?? 0);
            _levelUpRules = new Core.Screens.LevelUpRules(c.Characters, new Core.Screens.LevelUpSetup(layout, c.Creation, c.Index, c.Spells, c.SpellName, c.Strings, _world.SoundCues),
                WholeRecord, () => Folder.Extras);
        }
        return _levelUpRules;
    }

    private Core.Screens.LevelUpRules? _levelUpRules;

    // a member's whole record as a save writes it (the saved bytes with the walk's fields laid over), its items and spells read back
    private Core.Characters.PartyMember? WholeRecord(int member)
    {
        var place = _world.World.Party.ToList().IndexOf(member);
        if (_walkStart.Save is not { } save || place < 0 || PartyRecords()[place] is not { Length: Content.Saves.MemberRecordBytes.Size } bytes)
        {
            return null;
        }
        var whole = Content.Saves.MemberRecordBytes.Read(bytes);
        Content.Saves.MemberRecordBytes.ReadSpells(bytes, whole);
        if (Content.Saves.MemberItemBytes.Holds(bytes.Length))
        {
            Content.Saves.MemberItemBytes.Read(bytes, whole);
        }
        return whole;
    }

    // a turn of the level-up over the sheet: the world behind it, the level-up's turn, its page with its dialog's fields
    // orig: PCLevelUp_ (pccreate.c); PCLevelUpDelay_ and the dialogs run the world's status frame (ShowWorldView_) each turn
    private FrameOutput RisingFrame(WalkSheet sheet, Core.Screens.LevelUpScreen rise, FrameInput input)
    {
        if (_seat.Leads)
        {
            _clockMs += input.ElapsedMilliseconds;
        }
        if (_seat.Leads && !Rules.IsOn(Core.RuleSets.RuleSwitches.WorldPausesForLevelUp))
        {
            // PCLevelUpDelay_ shows the world view (ShowWorldView_), which runs the world; Fixed (8.11b): the world waits while the level-up is open
            _world.StatusTurn((int)input.ElapsedMilliseconds, rise.Member);
        }
        rise.Turn(PointerOf(input, (WalkButtons)input.PressedButtons), (int)input.ElapsedMilliseconds);
        // the party's column drawn again from the record raised (PCPartyBox_ each status frame: the member's level mark goes as the level-up starts)
        LastOverlay = LastOverlay with { Members = Overlay().Members };
        if (rise.Done)
        {
            sheet.Rising = null;
            if (_world.Inventory.Members[rise.Member] is { } kept && !ReferenceEquals(kept, rise.Record))
            {
                MemberCopy.Into(rise.Record, kept);
            }
        }
        var h = new Fnv1a64();
        h.Add(input.FrameNumber);
        h.Add((uint)rise.Page);
        return new FrameOutput(input.FrameNumber, h.Value, 1, SeatScene())
        {
            Screen = _seat.SheetFrame.Frame(ScreenKind.MemberSheet, (int)rise.Page, rise.Member, [.. sheet.Panel(rise.Member, rise.Page), .. Screens.LevelUpValues.Elements(rise)]),
        };
    }

    // the map book reads the arrow keys (the walk's forward, back and turning keys) and the keys typed
    // orig: Levelmap_MapViewHandleKeys_ (levelmap.c); IO_KeyDown of the arrows; Levelmap_MapViewHandleBufferedKeys_, MyKBGet_
    private static void GiveMapKeys(WalkSheet sheet, FrameInput input)
    {
        if (sheet.Sheet.Current is MapBook map)
        {
            var b = (WalkButtons)input.PressedButtons;
            map.Keys = new MapKeys(b.HasFlag(WalkButtons.Forward), b.HasFlag(WalkButtons.Back), b.HasFlag(WalkButtons.TurnLeft), b.HasFlag(WalkButtons.TurnRight), Typed(input));
        }
    }

    // the level's map writes its explored masks and markers to the folder's files
    // orig: jhpMap_Destroy_ (jhpmap.c); UnloadSpokeSegment_ (d6spoke.c) and SaveCurrentGame_ (segwrite.c) call it
    private void PutMapAway()
    {
        if (_world.Automap is { } map)
        {
            Folder.WriteMapFile(AutomapFiles.FogName(map.Level), AutomapFiles.Fog(map));
            Folder.WriteMapFile(AutomapFiles.MarkerName(map.Level), AutomapFiles.Markers(map));
        }
    }

    /// <summary>
    /// The game as it stands as a save file, as <c>SaveCurrentGame_</c> writes it: over the loaded save's blocks, or a new game's made from
    /// nothing; the working files packed as its archive with the level's segment written anew, the town's roster, the adventure's archive.
    /// </summary>
    // orig: SaveCurrentGame_ (segwrite.c)
    // orig: jhpMap_Destroy_, jhpMap_Create_ (jhpmap.c); SaveCurrentGame_ puts the level's map away first and makes it again after
    public byte[] SaveFileNow(string description, string date)
    {
        PutAway(leaving: false);
        _world.Automap?.Reset();
        return WalkSave.Write(WalkSave.Of(_world, Interface.Screen.Steered, _walkStart.Save!, _levelSegment, description, date) with { Roster = _home?.Roster.Bytes(), Extras = Folder.Extras },
            _walkStart.SaveBytes.ToArray(), Folder, StatusText);
    }

    /// <summary>
    /// The game can be saved now: the party is in the world (the original's save option is the world's: ExecSystemOption_; the town's hub
    /// offers only the load) and a save folder is given.
    /// </summary>
    // C: a network game has no save or load (the options' save and load are taken away in multiplayer): none in a session (D9 of the design note)
    public bool CanSave => SaveFolder is not null && InWorld && !_world.InSession;

    // a life state's text, as the save's summary copies it (statusstr: string 2100 + n of D6STRING)
    // orig: _statusstr (pccreate.c): the string table's 2100 + n
    private string StatusText(int state) => _start.Texts is { } t ? t.Strings.Text(StatusStrings + state) : "";

    private const int StatusStrings = 2100;
}
