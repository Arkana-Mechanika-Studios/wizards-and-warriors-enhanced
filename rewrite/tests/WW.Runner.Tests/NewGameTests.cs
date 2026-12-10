using WW.TestSupport;
using WW.Content.ExeTables;
using WW.Content.Text;
using WW.Core.Screens;
using WW.HostApi;
using WW.Content.Saves;
using WW.Runner.Screens;
using WW.Runner.Walk;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// A new game played as a host plays it, through the frames' elements: party creation (a human warrior: race, sex, likeness, role, every point spent,
/// three skills, a name), the inn (the member joins, the exit ball), the village's hub (the view turned to its last frame, the first gate clicked), then the
/// world: the walk entered at level 0's first entry with the new member.
/// </summary>
public sealed class NewGameTests
{
    private const PointerButtons Click = PointerButtons.LeftPressed | PointerButtons.LeftHeld;
    private const uint FrameMs = 45, PinnedSeed = 0x1F2E3D4C;

    private static NewGame? Begin(RosterFile roster)
    {
        if (WalkGameTests.GameFolder() is not { } folder)
        {
            Console.WriteLine("NOT RUN: no game folder");
            return null;
        }
        var files = new FolderGameFiles(folder);
        var exe = files.Read("deep6.exe");
        var town = TownContent.Load(files, ExeImage.Open(exe), TextReaders.ReadStrings(files.Read(TextReaders.StringFile)));
        return new NewGame(files, CreationContent.Load(files), town, roster, PinnedSeed);
    }

    // one turn with the pointer at a place
    private static ScreenFrame Turn(NewGame game, short x, short y, PointerButtons buttons = PointerButtons.None, string typed = "") =>
        game.Turn(x, y, buttons, FrameMs, [.. typed.Select(c => (byte)c)]);

    // a click on the element of the frame with a command (by its name on the frame's screen) and an argument, then a turn without a button
    private static ScreenFrame Press(NewGame game, ScreenFrame frame, string command, int argument = -1)
    {
        var e = frame.ElementSpan.ToArray().First(e => ScreenCommandNames.Of(frame.Kind, e.Command) == command && (argument < 0 || e.Argument == argument));
        var (x, y) = ((short)((e.Left + e.Right) / 2), (short)((e.Top + e.Bottom) / 2));
        Turn(game, x, y, Click);
        return Turn(game, x, y);
    }

    // turns without input until the screen changes from the given kind and section
    private static ScreenFrame Settle(NewGame game, ScreenFrame frame)
    {
        for (var n = 0; n < 40; n++)
        {
            var next = Turn(game, 0, 0);
            if (next.Kind != frame.Kind || next.PictureSet != frame.PictureSet)
            {
                // the new section's request builds its fields at its first turn
                return Turn(game, 0, 0);
            }
            frame = next;
        }
        return frame;
    }

    /// <summary>The sounds of a new game's screens (creation's clicks: race, sex, likeness, role) reach the host turn by turn, each once.</summary>
    [Fact]
    public void ANewGamesSoundsAreTakenTurnByTurn()
    {
        if (Begin(new RosterFile(null)) is not { } game)
        {
            return;
        }
        var heard = 0;
        foreach (var (x, y) in new (short X, short Y)[] { (161, 192), (280, 244), (161, 192), (201, 244) })
        {
            Turn(game, x, y, Click);
            heard += game.TakeSounds().RequestCount;
            Turn(game, x, y);
            heard += game.TakeSounds().RequestCount;
        }
        Assert.True(heard > 0, "creation's clicks made no sound");
        Assert.Equal(0, game.TakeSounds().RequestCount);
    }

    /// <summary>
    /// The skills' page as the original's captures of creation_skills.txt show it: one skill may take two picks
    /// (200 points stay level 1, the meter at two thirds); once the last pick is made the skills' lines are gone and the info bar asks for CONTINUE or
    /// GO BACK even with the pointer on a skill (ChooseSkill_ ignores the skills' fields after a pick); a skill with points shows its level and meter.
    /// </summary>
    [Fact]
    public void AfterTheLastSkillPickTheSkillsNoLongerOfferAPoint()
    {
        if (Begin(new RosterFile(null)) is not { } game)
        {
            return;
        }
        var frame = Turn(game, 0, 0);
        foreach (var _ in new[] { CreationStage.Race, CreationStage.Sex, CreationStage.Likeness, CreationStage.Role })
        {
            frame = Settle(game, Press(game, frame, "Picture", 0));
        }
        var abilities = (AbilityPoints)game.Creation!.Request!;
        for (var ability = 0; abilities.Points > 0 && ability < 8; ability++)
        {
            while (abilities.Points > 0 && game.Creation.Member.Abilities[ability] < 18)
            {
                frame = Press(game, frame, "Ability", ability);
            }
        }
        frame = Settle(game, Press(game, frame, "Continue"));
        var skills = frame.ElementSpan.ToArray().Where(e => ScreenCommandNames.Of(frame.Kind, e.Command) == "Skill").Select(e => e.Argument).ToArray();
        var (first, second) = (skills[0], skills[1]);
        var before = game.Creation.Member.SkillPoints[first];
        foreach (var skill in new[] { first, first, second })
        {
            frame = Press(game, frame, "Skill", skill);
        }
        Assert.Equal((before + 200, 100), (game.Creation.Member.SkillPoints[first], game.Creation.Member.SkillPoints[second]));
        var choice = (SkillChoice)game.Creation.Request!;
        Assert.True(choice.Picked);

        // a further click on a skill changes nothing; the page's texts: no skill line or help, the prompt to continue, the level and meter
        frame = Press(game, frame, "Skill", second);
        Assert.Equal(100, game.Creation.Member.SkillPoints[second]);
        var texts = ScreenValues.Creation(game.Creation, game.Town.Strings, game.Town.Rules()).Texts;
        Assert.DoesNotContain(texts.Keys, k => k.StartsWith("Skill@", StringComparison.Ordinal) && (k.EndsWith(".hover", StringComparison.Ordinal) || k.EndsWith(".help", StringComparison.Ordinal)));
        Assert.Equal("Select CONTINUE To Proceed or GO BACK", texts["infobar"]);
        var area = frame.ElementSpan.ToArray().First(e => ScreenCommandNames.Of(frame.Kind, e.Command) == "Skill" && e.Argument == first);
        var key = $"Skill@{area.Left},{area.Top}";
        Assert.Equal(("1", "66"), (texts[key + ".level"], texts[key + ".meter"]));
    }

    [Fact]
    public void ANewGameMakesAMemberTakesItIntoThePartyAndEntersTheWorld()
    {
        var roster = new RosterFile(null);
        if (Begin(roster) is not { } game)
        {
            return;
        }
        var walk = IntoTheWorld(game, roster);
        for (uint f = 2; f <= 60; f++)
        {
            walk.Frame(new FrameInput { FrameNumber = f, ElapsedMilliseconds = FrameMs });
        }
        Assert.Single(walk.World.World.Party);
    }

    /// <summary>
    /// The party goes out and comes back. A level's event leads to the village (ENTERTOWN): the member is written to the roster in the party (value
    /// 2), its home the village, its mana full, and the hub opens with it; the inn shows it in the party; the gate takes it out again (value 1), and the quit
    /// in the world brings the game back to the hub with no party, the roster's value kept (ReturnParty_ with 15).
    /// </summary>
    [Fact]
    public void ANewGameGoesOutComesBackAndItsRosterHoldsTheParty()
    {
        var written = new List<byte[]>();
        var roster = new RosterFile(null, written.Add);
        if (Begin(roster) is not { } game)
        {
            return;
        }
        var walk = IntoTheWorld(game, roster);
        Assert.Equal(Inn.OutOnAdventure, roster.Values[0]);
        for (uint f = 2; f <= 30; f++)
        {
            walk.Frame(new FrameInput { FrameNumber = f, ElapsedMilliseconds = FrameMs });
        }
        var member = walk.World.World.Party[0];
        walk.World.Inventory.Members[member]!.Mana[0] = 0;
        // the level's event asks for the village's hub (a seam of the test: the switch's routine, as WalkEventsTests' click runs it)
        var deed = walk.World.Events!.DeedState;
        deed.TownNumber = 0;
        deed.GameState = Core.Events.EventDeedState.LeaveLevelState;
        // an ending's movie asked for with it (ENDGAME's flag) is the host's to play once the party is back, and only once
        deed.EndingMovie = 2;
        Assert.Equal(0, walk.TakeEndingMovie());
        walk.Frame(new FrameInput { FrameNumber = 31, ElapsedMilliseconds = FrameMs });
        Assert.True(walk.AtHome);
        Assert.Equal((2, 0), (walk.TakeEndingMovie(), walk.TakeEndingMovie()));
        var town = walk.Home!;
        Assert.Equal(Inn.InTheParty, roster.Values[0]);
        Assert.Equal(1, town.Party.Count);
        Assert.Equal("Kim", town.Party.Members[0].NameText);
        Assert.Equal(town.Party.Members[0].MaxMana[0], town.Party.Members[0].Mana[0]);
        Assert.Equal(0, roster.Read(0).HomeTown);
        var frame = walk.Frame(new FrameInput { FrameNumber = 32, ElapsedMilliseconds = FrameMs }).Screen;
        Assert.Equal(ScreenKind.TownHub, frame.Kind);

        // the gate again: out on an adventure, the town's party empty, the walk in the world at the entry
        HubToGate(walk);
        Assert.False(walk.AtHome);
        Assert.Equal(Inn.OutOnAdventure, roster.Values[0]);
        Assert.Equal(0, town.Party.Count);
        Assert.Single(walk.World.World.Party);
        walk.Frame(new FrameInput { FrameNumber = 200, ElapsedMilliseconds = FrameMs });
        Assert.Equal(roster.Read(0).HitPoints, walk.World.Creatures[walk.World.World.Party[0]].HitPoints);
    }

    /// <summary>
    /// A new party's way back to Valeia. Level 0's gate switch (switch 5, BSP 6's entity 1) runs trigger 34, whose routine goes on only past
    /// world state 34; bound area 49, a box of the terrain by the gate (x 206,848 to 215,040, z 77,824 to 87,040), has no trigger and sets state 34 while a
    /// member stands in it (CheckBounds_). The party enters at x 217,600, just outside: the state is 0; a step into the box sets it, and the switch then takes the
    /// party back to the village's hub.
    /// </summary>
    [Fact]
    public void ANewPartyAtTheGateWalksBackToTheVillage()
    {
        const int GateState = 34, Bsp = 6, Entity = 1;
        var roster = new RosterFile(null);
        if (Begin(roster) is not { } game)
        {
            return;
        }
        var walk = IntoTheWorld(game, roster);
        var states = walk.World.Events!.World.States;
        walk.Frame(new FrameInput { FrameNumber = 2, ElapsedMilliseconds = FrameMs });
        Assert.Equal(0, states[GateState]);

        var member = walk.World.World.Party[0];
        var inside = walk.World.Creatures[member].Position with { X = 212000f };
        walk.World.Creatures[member].Position = inside;
        walk.World.World.CreatureObjects[member].Position = inside;
        walk.Frame(new FrameInput { FrameNumber = 3, ElapsedMilliseconds = FrameMs });
        Assert.Equal(1, states[GateState]);

        var doors = walk.World.Events.Doors[Bsp];
        var pick = ScenePick.BspModel(Bsp, doors.Entities[doors.Lookup[Entity]].Model);
        walk.Frame(new FrameInput(4, FrameMs, (ushort)WalkButtons.Use, 0, 0, pick));
        walk.Frame(new FrameInput { FrameNumber = 5, ElapsedMilliseconds = FrameMs });
        Assert.True(walk.AtHome);
        Assert.Equal(0, walk.Home!.Town);
    }

    /// <summary>
    /// A new game is saved from the game's own save screen (the in-game menu's Save opens it) into slot 0 as "ng", then loaded: by a fresh game
    /// as the main menu's Load and Continue start one, and by the game's own load screen (the in-game menu's Load); both play on with the member as saved.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void ANewGameIsSavedFromItsSaveScreenAndLoadsAgain()
    {
        var roster = new RosterFile(null);
        if (Begin(roster) is not { } game || WalkGameTests.GameFolder() is not { } folder)
        {
            return;
        }
        var walk = IntoTheWorld(game, roster);
        var saves = new MemorySaveFolder(new Dictionary<int, byte[]>(), new DateTime(2026, 11, 15, 18, 0, 0));
        walk.SaveFolder = saves;
        uint f = 2;
        ScreenFrame Turn(PointerButtons b = PointerButtons.None, short x = 0, short y = 0, string typed = "") =>
            walk.Frame(new FrameInput { FrameNumber = f++, ElapsedMilliseconds = FrameMs, MouseX = x, MouseY = y, Pointer = b, Typed = TypedKeys.Of(typed) }).Screen;
        ScreenFrame Choose(ScreenFrame frame, string command)
        {
            var e = frame.ElementSpan.ToArray().First(e => ScreenCommandNames.Of(frame.Kind, e.Command) == command);
            var (x, y) = ((short)((e.Left + e.Right) / 2), (short)((e.Top + e.Bottom) / 2));
            Turn(Click, x, y);
            return Turn(PointerButtons.None, x, y);
        }
        var hitPoints = walk.World.Creatures[walk.World.World.Party[0]].HitPoints;

        Assert.True(walk.OpenSaveLoadScreen(restore: false));
        var frame = Turn();
        Assert.Equal(ScreenKind.SaveLoad, frame.Kind);
        frame = Choose(frame, "Slot");
        frame = Choose(frame, "Save");
        Assert.Equal(ScreenKind.Request, frame.Kind);
        Turn(typed: "ng\r");
        frame = Turn();
        Assert.True(saves.Written.TryGetValue(0, out var bytes));
        var slot = SaveSlotReader.Read(bytes)!;
        Assert.Equal(("ng", "Kim"), (slot.Description, slot.Members[0].Name));
        Choose(frame, "Exit");
        Assert.Null(walk.SaveLoad);

        // the main menu's Load (and Continue): a game started from the save, with its town
        var files = new FolderGameFiles(folder);
        var loaded = new WalkGame(LevelLoader.LoadSave(bytes, files)) { Home = TownGame.Open(files, null, _ => { }, 1) };
        for (uint n = 1; n <= 30; n++)
        {
            loaded.Frame(new FrameInput { FrameNumber = n, ElapsedMilliseconds = FrameMs });
        }
        Assert.Equal(hitPoints, loaded.World.Creatures[loaded.World.World.Party.Single()].HitPoints);
        Assert.Equal(Inn.OutOnAdventure, loaded.Home!.Roster.Values[0]);

        // the in-game menu's Load: the game's own load screen, slot 0 resumed
        Assert.True(walk.OpenSaveLoadScreen(restore: true));
        frame = Choose(Turn(), "Slot");
        Choose(frame, "Resume");
        Turn();
        Assert.Null(walk.SaveLoad);
        Assert.Equal(hitPoints, walk.World.Creatures[walk.World.World.Party.Single()].HitPoints);
    }

    /// <summary>
    /// The adventure's archive and the inn's revert. The gate writes the working files with the roster (its member out on the adventure) as the
    /// adventure's archive; the party comes back by an event with its level written and its member changed (hit points lost); the inn then offers the revert,
    /// and the revert restores the archive: the level's segment, the world data and the member's record are the adventure's start's again, every roster value
    /// at the inn.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheInnRevertsTheGameToTheAdventuresStart()
    {
        var roster = new RosterFile(null);
        if (Begin(roster) is not { } game)
        {
            return;
        }
        var walk = IntoTheWorld(game, roster);
        var town = walk.Home!;
        var adventure = GameArchive.Parse(town.Folder.Adventure!);
        Assert.Equal(roster.Bytes(), adventure.Roster);
        Assert.Equal(Inn.OutOnAdventure, roster.Values[0]);
        var startSegment = adventure.File(GameArchive.SegmentFile(0))!;
        var startRecord = roster.RecordOf(roster.Read(0));

        for (uint f = 2; f <= 30; f++)
        {
            walk.Frame(new FrameInput { FrameNumber = f, ElapsedMilliseconds = FrameMs });
        }
        // a wound: the creature's hit points and the sheet's copy the record takes them from
        var hurt = walk.World.Creatures[walk.World.World.Party[0]];
        hurt.HitPoints -= 3;
        hurt.MemberHitPoints -= 3;
        var deed = walk.World.Events!.DeedState;
        deed.TownNumber = 0;
        deed.GameState = Core.Events.EventDeedState.LeaveLevelState;
        walk.Frame(new FrameInput { FrameNumber = 31, ElapsedMilliseconds = FrameMs });
        Assert.True(walk.AtHome);
        Assert.NotEqual(startSegment, town.Folder.Segment(0));
        Assert.NotEqual(startRecord, roster.RecordOf(roster.Read(0)));

        town.OpenInn();
        Assert.True(town.Inn!.RevertOffered);
        town.Revert();
        Assert.Equal(startSegment, town.Folder.Segment(0));
        Assert.Equal(adventure.File(GameArchive.WorldFile), town.Folder.Files.File(GameArchive.WorldFile));
        Assert.Equal(startRecord, roster.RecordOf(roster.Read(0)));
    }

    // the hub: the right arrow held to the last view, the first gate clicked (TownScreenTests' places), as frames of the walk
    private static void HubToGate(WalkGame walk)
    {
        uint f = 100;
        FrameInput At(short x, short y, PointerButtons b) => new() { FrameNumber = f++, ElapsedMilliseconds = FrameMs, MouseX = x, MouseY = y, Pointer = b };
        walk.Frame(At(510, 351, Click));
        for (var held = 0; held < 60; held++)
        {
            walk.Frame(At(510, 351, PointerButtons.LeftHeld));
        }
        walk.Frame(At(510, 351, PointerButtons.None));
        walk.Frame(At(504, 276, PointerButtons.None));
        walk.Frame(At(504, 276, PointerButtons.None));
        walk.Frame(At(504, 276, Click));
    }

    // a new game to the world: a human warrior named Kim made, taken into the party at the inn, the village's first gate; the walk after its first frame
    private static WalkGame IntoTheWorld(NewGame game, RosterFile roster)
    {
        var frame = Turn(game, 0, 0);
        Assert.Equal((ScreenKind.Creation, (int)CreationStage.Race), (frame.Kind, frame.PictureSet));
        foreach (var stage in new[] { CreationStage.Race, CreationStage.Sex, CreationStage.Likeness, CreationStage.Role })
        {
            Assert.Equal((int)stage, frame.PictureSet);
            frame = Settle(game, Press(game, frame, "Picture", 0));
        }
        Assert.Equal((int)CreationStage.Abilities, frame.PictureSet);
        var abilities = (AbilityPoints)game.Creation!.Request!;
        for (var ability = 0; abilities.Points > 0 && ability < 8; ability++)
        {
            while (abilities.Points > 0 && game.Creation.Member.Abilities[ability] < 18)
            {
                frame = Press(game, frame, "Ability", ability);
            }
        }
        frame = Settle(game, Press(game, frame, "Continue"));
        Assert.Equal((int)CreationStage.Skills, frame.PictureSet);
        for (var pick = 0; pick < 3; pick++)
        {
            var skill = frame.ElementSpan.ToArray().Where(e => ScreenCommandNames.Of(frame.Kind, e.Command) == "Skill").ElementAt(pick).Argument;
            frame = Press(game, frame, "Skill", skill);
        }
        frame = Settle(game, Press(game, frame, "Continue"));
        Assert.Equal(ScreenKind.Request, frame.Kind);
        Assert.Equal(CreationStage.Name, game.Creation!.Stage);
        Turn(game, 0, 0, PointerButtons.None, "kim\r");
        frame = Turn(game, 0, 0);
        Assert.Null(game.Creation);
        Assert.Equal(ScreenKind.Inn, frame.Kind);
        Assert.Equal([0], RosterRules.Listed(roster));
        Assert.Equal("Kim", roster.Read(0).NameText);

        frame = Press(game, frame, "Roster", 0);
        Assert.Equal(1, game.Party.Count);
        frame = Press(game, frame, "Ball", (int)InnBall.Exit);
        for (var n = 0; n < 10 && game.Hub is null; n++)
        {
            frame = Turn(game, 0, 0);
        }
        Assert.NotNull(game.Hub);
        Assert.Equal(ScreenKind.TownHub, frame.Kind);
        // the guide's scene over the hub (a new party's first exit), ended by Escape (GuideSceneTests)
        Assert.NotNull(game.Town.Guide);
        Turn(game, 0, 0, PointerButtons.None, "");
        Assert.Null(game.Town.Guide);

        // the hub: the right arrow held to the last view, the first gate under the cursor (TownScreenTests' place)
        Turn(game, 510, 351, Click);
        for (var held = 0; held < 60; held++)
        {
            Turn(game, 510, 351, PointerButtons.LeftHeld);
        }
        Turn(game, 510, 351);
        Turn(game, 504, 276);
        Turn(game, 504, 276);
        Turn(game, 504, 276, Click);
        Assert.NotNull(game.World);
        var walk = game.Walk!;
        Assert.Empty(walk.TownAsked);
        walk.Frame(new FrameInput { FrameNumber = 1, ElapsedMilliseconds = FrameMs });
        // level 0's entry 0 (GetEntryPosition_): the member stands at its place
        var leader = walk.World.World.CreatureObjects[walk.World.World.Party[0]].Position;
        Assert.Equal((217600f, 83456f), (MathF.Round(leader.X / 64f) * 64f, MathF.Round(leader.Z / 64f) * 64f));
        return walk;
    }
}
