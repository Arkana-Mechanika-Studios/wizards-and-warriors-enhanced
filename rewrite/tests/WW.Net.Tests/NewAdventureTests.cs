using WW.Core.Screens;
using WW.HostApi;
using WW.Runner;
using WW.Runner.Menus;
using WW.Runner.Screens;
using WW.Runner.Tests;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Net.Tests;

/// <summary>
/// v18d: a session's new adventure (the user, 2026-12-13): the session's start says which adventure it plays (a save, or a new one with the new games' rules
/// and mods), and a new one is the game's starting world: the host starts in Valeia with nobody in the world, and the first member through a gate enters the
/// level single play's new game makes at the same gate, and walks. Needs the game copy and the creation tour's roster.
/// </summary>
// new: no original counterpart
public sealed class NewAdventureTests
{
    private const PointerButtons Click = PointerButtons.LeftPressed | PointerButtons.LeftHeld;

    [Fact]
    public void TheStartSaysWhichAdventureItIs()
    {
        var fresh = new SessionStart(null, [1, 2], 7, new GameplaySettings { Difficulty = 2 }, new MouseSettings()) { New = new NewGames("classic", ["pouches"]) };
        var read = SessionStart.Read(fresh.Bytes());
        Assert.True(read.IsNewAdventure);
        Assert.Equal("classic", read.New.Rules);
        Assert.Equal(["pouches"], read.New.Mods);
        Assert.Equal([1, 2], read.Roster!);
        Assert.Equal((7u, 2), (read.Seed, read.Gameplay.Difficulty));

        var saved = new SessionStart([9, 8, 7], null, 3, new GameplaySettings(), new MouseSettings());
        read = SessionStart.Read(saved.Bytes());
        Assert.False(read.IsNewAdventure);
        Assert.Equal([9, 8, 7], read.Save!);
        Assert.Null(read.Roster);
        Assert.Throws<InvalidDataException>(() => SessionStart.Read([5]));
    }

    [Trait("Speed", "Slow")]
    [Fact]
    public void ANewAdventureStartsInValeiaAndItsFirstMemberWalksIntoTheStartingWorld()
    {
        var folder = WalkGameTests.GameFolder();
        if (folder is null || Rig.Roster() is not { } roster)
        {
            TestSettings.NotRun("NOT RUN: the new adventure's test needs the game folder and the creation tour's roster");
            return;
        }
        var files = new FolderGameFiles(folder);
        var start = new SessionStart(null, roster, 7, new GameplaySettings(), new MouseSettings());
        var walk = start.Make(files);
        walk.StartSessionInTown(1, RoomOptions.StartTown);
        var host = walk.Seats[0];
        Assert.True(host.InTown);
        Assert.Equal(RoomOptions.StartTown, walk.Home!.Town);
        uint n = 1;
        for (var i = 0; i < 3; i++)
        {
            walk.Frames([SeatsTests.Idle(n++)]);
        }

        // a member through the village's first gate: the world is made as the gate makes it
        Assert.True(walk.Home.HubWithMembers(1));
        walk.Home.SpeechOff = true;
        var (x, y) = TownGateCrossingTests.PointAt(walk.Home, TownSpotKind.Gate, 0, (x, y, b) => walk.Frames([SeatsTests.Idle(n++, x, y, b)])[0].Screen);
        walk.Frames([SeatsTests.Idle(n++, x, y, Click)]);
        walk.Frames([SeatsTests.Idle(n++, x, y)]);
        Assert.False(host.InTown, $"the gate left the host in its town; asked: {string.Join("; ", walk.Home.Asked)}");
        Assert.Single(walk.World.World.Party);

        // the same level as single play's new game makes at that gate: its creatures, its switches
        var single = NewGame.Start(files, roster, _ => { }, 7);
        Assert.True(single.Town.HubWithMembers(1));
        single.Town.SpeechOff = true;
        var (sx, sy) = TownGateCrossingTests.PointAt(single.Town, TownSpotKind.Gate, 0, (x, y, b) => single.Turn(x, y, b, WalkScript.FrameMs, []));
        single.Turn(sx, sy, Click, WalkScript.FrameMs, []);
        Assert.True(single.Entered);
        var alone = single.Walk!;
        Assert.Equal(alone.World.Creatures.Count, walk.World.Creatures.Count);
        Assert.Equal(alone.SwitchesOn, walk.SwitchesOn);
        // v18h: at the same time of day (the game's start, 6:00) and at the same place (the gate's entry)
        Assert.Equal(alone.World.Simulation.Clock.Hhmm, walk.World.Simulation.Clock.Hhmm);
        Assert.Equal(600u, walk.World.Simulation.Clock.Hhmm);
        Assert.Equal(alone.World.Creatures[alone.World.World.Party[0]].Position, walk.World.Creatures[walk.World.World.Party[0]].Position);

        // and the member walks
        var member = walk.World.World.Party[0];
        var before = walk.World.Creatures[member].Position;
        for (var i = 0; i < 60; i++)
        {
            walk.Frames([new FrameInput(n++, WalkScript.FrameMs, (ushort)WalkButtons.Forward, 320, 200, -1)]);
        }
        Assert.NotEqual(before, walk.World.Creatures[member].Position);
    }

    /// <summary>
    /// v18h: a player who goes through its town's gate while the guide's opening talk plays in the host's town does not touch that talk: the world built for
    /// the player has message globals of its own, the town's talk keeps its queue and runs to its end (v18g: the world's build emptied the host's town's queue
    /// under its shown line, and the host's game failed in the talk's next turn).
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void APlayerThroughItsGateLeavesTheHostsGuideTalkAlone()
    {
        var folder = WalkGameTests.GameFolder();
        if (folder is null || Rig.Roster() is not { } roster || BuildingTests.Open() is not { } guest)
        {
            TestSettings.NotRun("NOT RUN: the guide's test needs the game folder and the creation tour's roster");
            return;
        }
        var start = new SessionStart(null, roster, 7, new GameplaySettings(), new MouseSettings());
        var walk = start.Make(new FolderGameFiles(folder));
        walk.StartSessionInTown(1, RoomOptions.StartTown);
        var home = walk.Home!;
        Assert.True(home.HubWithMembers(1));
        home.SpeechOff = true;
        Assert.True(guest.HubWithMembers(1));
        var seat = walk.AddSeat(guest);
        uint n = 1;
        FrameOutput[] Step(FrameInput own) => walk.Frames([SeatsTests.Idle(n), own with { FrameNumber = n++ }]);
        var (x, y) = TownGateCrossingTests.PointAt(guest, TownSpotKind.Gate, 0, (x, y, b) => Step(SeatsTests.Idle(0, x, y, b))[1].Screen);

        // the guide's talk under way in the host's town, a line shown, when the player clicks its gate
        home.OpenGuide();
        var guide = home.Guide!;
        for (var i = 0; i < 40 && guide.Talk.Showing is null; i++)
        {
            Step(SeatsTests.Idle(0, x, y));
        }
        Assert.NotNull(guide.Talk.Showing);
        Step(SeatsTests.Idle(0, x, y, Click));
        Assert.False(seat.InTown, $"the gate left the player in its town; asked: {string.Join("; ", guest.Asked)}");
        Assert.True(guide.Talk.Queued, "the world built for the player emptied the host's guide talk");
        Assert.NotSame(home.Messages, walk.World.Npcs.Messages.Tables);

        // the talk runs on to its end (its lines time out with the speech off) while the player stands in the world
        for (var i = 0; i < 20000 && home.Guide is not null; i++)
        {
            Step(SeatsTests.Idle(0));
        }
        Assert.Null(home.Guide);
    }

    /// <summary>
    /// v18h: a new adventure's world starts at the game's start time with the guide's world state set (6:00, state 31), as single play's new game's: there the
    /// guide's greeting at the inn's door always writes them before any gate, and in a session a player may go through a gate before the host's player leaves
    /// its inn: the game folder's world data has them already, so the world is the same. The guide's greeting later in the session keeps the world's time a
    /// player left it at (v18h: it wrote 6:00 again, so the next to enter went back in time).
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void APlayerBeforeTheHostsGuideFindsTheGamesStartTime()
    {
        var folder = WalkGameTests.GameFolder();
        if (folder is null || Rig.Roster() is not { } roster || BuildingTests.Open() is not { } guest)
        {
            TestSettings.NotRun("NOT RUN: the start time's test needs the game folder and the creation tour's roster");
            return;
        }
        var start = new SessionStart(null, roster, 7, new GameplaySettings(), new MouseSettings());
        var walk = start.Make(new FolderGameFiles(folder));
        walk.StartSessionInTown(1, RoomOptions.StartTown);
        Assert.True(guest.HubWithMembers(1));
        var seat = walk.AddSeat(guest);
        uint n = 1;
        FrameOutput[] Step(FrameInput own) => walk.Frames([SeatsTests.Idle(n), own with { FrameNumber = n++ }]);
        var (x, y) = TownGateCrossingTests.PointAt(guest, TownSpotKind.Gate, 0, (x, y, b) => Step(SeatsTests.Idle(0, x, y, b))[1].Screen);
        Step(SeatsTests.Idle(0, x, y, Click));
        Assert.False(seat.InTown);
        Assert.Null(walk.Home!.Guide);                                     // the host's player is still at its inn
        Assert.Equal(600u, walk.World.Simulation.Clock.Hhmm);
        Assert.Equal(1, walk.World.Events!.World.States.All[31]);

        // the player plays on, then leaves (dropped: as its quit; the world written and set aside); the host's guide greets it later: the world's time goes on from where the player
        // left it, not back to 6:00
        for (var i = 0; i < 400; i++)
        {
            Step(SeatsTests.Idle(0));
        }
        walk.Drop(seat, "Bren");
        Assert.True(seat.InTown);
        var left = walk.Home.Folder.WorldClock;
        Assert.True(left > NewGameWorld.StartSeconds());
        Assert.True(walk.Home.HubWithMembers(1));
        walk.Home.OpenGuide();
        Assert.Equal(left, walk.Home.Folder.WorldClock);
        Assert.Equal(1, walk.Home.Folder.WorldStates[31]);
    }
    /// <summary>
    /// v18i: in a new adventure every player's town greets its party with the guide's opening talk the first time it leaves its own inn with its member, as
    /// the host's does (the user's play test: only the host got Gareth's speech). The talk is the player's own: shown in its frame alone, in its town, with
    /// message globals of its own, so the host going through its gate meanwhile (the world built) leaves it alone, and the world's clock goes on.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void AJoiningPlayerIsGreetedByTheGuideAtItsOwnInnsDoor()
    {
        var folder = WalkGameTests.GameFolder();
        if (folder is null || Rig.Roster() is not { } roster || BuildingTests.Open() is not { } guest)
        {
            TestSettings.NotRun("NOT RUN: the guide's test needs the game folder and the creation tour's roster");
            return;
        }
        var start = new SessionStart(null, roster, 7, new GameplaySettings(), new MouseSettings());
        var walk = start.Make(new FolderGameFiles(folder));
        Assert.True(walk.NewAdventure);
        walk.StartSessionInTown(1, RoomOptions.StartTown);
        var home = walk.Home!;
        home.SpeechOff = true;
        var seat = walk.AddSeat(guest);
        guest.AllToInn(RoomOptions.StartTown);                            // as the host seats a player (NetHost.Seat)
        Assert.True(guest.GarethGreeting, "a joining player's town of a new adventure has no guide's greeting");
        uint n = 1;
        FrameOutput[] Step(FrameInput host, FrameInput own) => walk.Frames([host with { FrameNumber = n }, own with { FrameNumber = n++ }]);

        // the player at its inn: its first member taken, then out of the door
        guest.OpenInn();
        var frame = Step(SeatsTests.Idle(0), SeatsTests.Idle(0))[1].Screen;
        Assert.Equal(ScreenKind.Inn, frame.Kind);
        var pick = frame.ElementSpan.ToArray().First(e => e.Command == (int)InnCommand.Roster);
        Step(SeatsTests.Idle(0), SeatsTests.Idle(0, (short)((pick.Left + pick.Right) / 2), (short)((pick.Top + pick.Bottom) / 2), Click));
        frame = Step(SeatsTests.Idle(0), SeatsTests.Idle(0))[1].Screen;
        Assert.Equal(1, guest.Party.Count);
        var exit = frame.ElementSpan.ToArray().First(e => e.Command == (int)InnCommand.Ball && e.Argument == (int)InnBall.Exit);
        Step(SeatsTests.Idle(0), SeatsTests.Idle(0, (short)((exit.Left + exit.Right) / 2), (short)((exit.Top + exit.Bottom) / 2), Click));
        var outputs = Step(SeatsTests.Idle(0), SeatsTests.Idle(0));
        for (var i = 0; i < 40 && guest.Guide is null; i++)
        {
            outputs = Step(SeatsTests.Idle(0), SeatsTests.Idle(0));
        }
        Assert.True(guest.Guide is not null, $"no guide: inn {guest.Inn is not null}, hub {guest.Hub is not null}, greeting {guest.GarethGreeting}, asked {string.Join("; ", guest.Asked)}");
        Assert.False(guest.GarethGreeting);
        Assert.Null(home.Guide);                                           // the host's player is still at its inn: the talk is the player's alone
        Assert.Equal(ScreenKind.TownHub, outputs[1].Screen.Kind);
        var guide = guest.Guide!;
        for (var i = 0; i < 40 && guide.Talk.Showing is null; i++)
        {
            outputs = Step(SeatsTests.Idle(0), SeatsTests.Idle(0));
        }
        Assert.NotNull(guide.Talk.Showing);
        Assert.NotSame(guest.Messages, home.Messages);

        // the host's player goes through its gate while the player's talk shows a line: the world is built, the talk keeps its queue
        Assert.True(home.HubWithMembers(1));
        var (x, y) = TownGateCrossingTests.PointAt(home, TownSpotKind.Gate, 0, (x, y, b) => Step(SeatsTests.Idle(0, x, y, b), SeatsTests.Idle(0))[0].Screen);
        Step(SeatsTests.Idle(0, x, y, Click), SeatsTests.Idle(0));
        Assert.False(walk.Seats[0].InTown, $"the gate left the host in its town; asked: {string.Join("; ", home.Asked)}");
        Assert.True(guide.Talk.Queued, "the world built for the host emptied the player's guide talk");
        var clock = walk.World.Simulation.Clock.Seconds;

        // the talk runs on to its end in the player's town (its lines time out with the speech off) while the world's clock goes on
        for (var i = 0; i < 20000 && guest.Guide is not null; i++)
        {
            Step(SeatsTests.Idle(0), SeatsTests.Idle(0));
        }
        Assert.Null(guest.Guide);
        Assert.True(seat.InTown);
        Assert.True(walk.World.Simulation.Clock.Seconds > clock, "the player's talk held the world's clock");
        Assert.True(walk.World.Simulation.Clock.Seconds >= NewGameWorld.StartSeconds());
    }

    /// <summary>
    /// v18i (the two-copy run): the host's player and the joining one leave their inns in one frame: each gets its own guide's talk in its own town.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TwoPlayersLeavingTheirInnsTogetherAreEachGreeted()
    {
        var folder = WalkGameTests.GameFolder();
        if (folder is null || Rig.Roster() is not { } roster || BuildingTests.Open() is not { } guest)
        {
            TestSettings.NotRun("NOT RUN: the guide's test needs the game folder and the creation tour's roster");
            return;
        }
        var walk = new SessionStart(null, roster, 7, new GameplaySettings(), new MouseSettings()).Make(new FolderGameFiles(folder));
        walk.StartSessionInTown(1, RoomOptions.StartTown);
        var home = walk.Home!;
        (home.SpeechOff, guest.SpeechOff) = (true, true);
        walk.AddSeat(guest);
        guest.AllToInn(RoomOptions.StartTown);
        uint n = 1;
        FrameOutput[] Step(FrameInput host, FrameInput own) => walk.Frames([host with { FrameNumber = n }, own with { FrameNumber = n++ }]);
        static FrameInput At(in ScreenFrame frame, Func<HostApi.ScreenElement, bool> which, PointerButtons buttons)
        {
            var e = frame.ElementSpan.ToArray().First(which);
            return SeatsTests.Idle(0, (short)((e.Left + e.Right) / 2), (short)((e.Top + e.Bottom) / 2), buttons);
        }

        home.OpenInn();
        guest.OpenInn();
        var outputs = Step(SeatsTests.Idle(0), SeatsTests.Idle(0));
        Assert.Equal(ScreenKind.Inn, outputs[0].Screen.Kind);
        Assert.Equal(ScreenKind.Inn, outputs[1].Screen.Kind);
        Step(At(outputs[0].Screen, e => e.Command == (int)InnCommand.Roster, Click), At(outputs[1].Screen, e => e.Command == (int)InnCommand.Roster, Click));
        outputs = Step(SeatsTests.Idle(0), SeatsTests.Idle(0));
        Assert.Equal((1, 1), (home.Party.Count, guest.Party.Count));
        bool Exit(HostApi.ScreenElement e) => e.Command == (int)InnCommand.Ball && e.Argument == (int)InnBall.Exit;
        Step(At(outputs[0].Screen, Exit, Click), At(outputs[1].Screen, Exit, Click));
        for (var i = 0; i < 40 && (home.Guide is null || guest.Guide is null); i++)
        {
            Step(SeatsTests.Idle(0), SeatsTests.Idle(0));
        }
        Assert.True(home.Guide is not null, $"the host's player has no guide: inn {home.Inn is not null}, greeting {home.GarethGreeting}, asked {string.Join("; ", home.Asked)}");
        Assert.True(guest.Guide is not null, $"the player has no guide: greeting {guest.GarethGreeting}, asked {string.Join("; ", guest.Asked)}");
        Assert.NotSame(home.Guide, guest.Guide);
    }

    /// <summary>v18i: a session on a continued save greets nobody at the inn's door (the guide's talk is a new adventure's), the joining player's town neither.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void AContinuedSaveGreetsNoJoiningPlayer()
    {
        if (SeatsTests.Walk() is not { } walk || BuildingTests.Open() is not { } guest)
        {
            TestSettings.NotRun("NOT RUN: the guide's test needs the game folder and the fixture save");
            return;
        }
        Assert.False(walk.NewAdventure);
        walk.AddSeat(guest);
        Assert.False(guest.GarethGreeting);
    }
}
