using WW.Content.Saves;
using WW.Core.Events;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Screens;
using WW.Runner.Walk;
using WW.TestSupport;
using static WW.Runner.Tests.SeatsTests;

namespace WW.Runner.Tests;

/// <summary>
/// The town per seat of round R3: a seat's player shops in its own town while another walks the
/// world; each player enters the world by its own town's gate and leaves it by its quit (the host's player by an event), the world running on while anyone is
/// in it and built again from its written level by the next to enter; a level change moves the players in the world and leaves the one in its town alone.
/// Needs the game copy, the fixtures and the creation tour's roster.
/// </summary>
// new: no original counterpart; tests of WalkGame.Towns and WalkWorld.Entering
public sealed partial class TownSeatTests
{
    private const PointerButtons Click = PointerButtons.LeftPressed | PointerButtons.LeftHeld;

    // the crypt's way out (trigger 1 of level 1), as SegmentChangeTests asks it
    internal static readonly SegmentRequest CryptExit = new(0, 0, 1, 0, 1);

    private uint _n = 1;

    // the sound requests the second seat's frames carried (round R4: each seat's own sounds)
    private int _guestSounds;

    // one frame of every seat, the frame number given to each input
    private FrameOutput[] Step(WalkGame game, params FrameInput[] inputs)
    {
        var frame = _n++;
        var outputs = game.Frames([.. inputs.Select(i => i with { FrameNumber = frame })]);
        _guestSounds += outputs.Length > 1 ? outputs[1].Sounds.RequestCount : 0;
        return outputs;
    }

    private static FrameInput Held(WalkButtons buttons) => Idle(0) with { PressedButtons = (ushort)buttons };

    private static Core.Vec3 At(WalkGame game, int member) => game.World.Creatures[member].Position;

    // a player's town of its own over the creation tour's roster: its hub, one member in its party (a network game's inn takes one)
    internal static TownGame? GuestTown()
    {
        if (BuildingTests.Open() is not { } town)
        {
            return null;
        }
        Assert.True(town.HubWithMembers(1));
        return town;
    }

    // the fixture on level 0 with the host's town, the party sent home by an event and brought back by the gate with one member: a world with room for
    // other players
    private WalkGame? HostWithOneMember()
    {
        var folder = WalkGameTests.GameFolder();
        var path = folder is null ? null : Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", "save100-game00.sav"));
        if (folder is null || path is null || !File.Exists(path))
        {
            TestSettings.NotRun("NOT RUN: TownSeatTests needs the game folder and fixtures/save100-game00.sav");
            return null;
        }
        var files = new FolderGameFiles(folder);
        var bytes = File.ReadAllBytes(path);
        var walk = new WalkGame(LevelLoader.Load(SaveGameReader.Parse(bytes), files) with { SaveBytes = bytes }) { Home = TownGame.Open(files, null, _ => { }, 1) };
        walk.Frame(Idle(_n++));
        var deed = walk.World.Events!.DeedState;
        (deed.TownNumber, deed.GameState) = (0, EventDeedState.LeaveLevelState);
        walk.Frame(Idle(_n++));
        Assert.True(walk.AtHome);
        walk.Frame(Idle(_n++));
        Assert.True(walk.Home!.HubWithMembers(1));
        walk.Home.SpeechOff = true;
        var (x, y) = TownGateCrossingTests.PointAt(walk.Home, TownSpotKind.Gate, 0, (x, y, b) => walk.Frame(Idle(_n++, x, y, b)).Screen);
        walk.Frame(Idle(_n++, x, y, Click));
        Assert.False(walk.AtHome);
        walk.Frame(Idle(_n++, x, y));
        Assert.Single(walk.World.World.Party);
        return walk;
    }

    // a frame of every seat: each seat in the world draws every member of the party, each with the model the host's scene gives it
    private void BothDrawEveryMember(WalkGame game)
    {
        var outputs = Step(game, [.. game.Seats.Select(_ => Idle(0))]);
        string?[] Models(WalkScene scene, SceneFrame frame) => [.. game.World.World.Party.Select(slot => frame.ObjectSpan.ToArray()
            .Where(o => o.Id.Value == slot && o.Kind == SceneObjectKind.Creature).Select(o => scene.ModelNames[o.ModelId]).FirstOrDefault())];
        var host = Models(game.Scene, outputs[0].Scene);
        Assert.All(host, Assert.NotNull);
        for (var s = 1; s < game.Seats.Count; s++)
        {
            if (game.Seats[s] is { InTown: false, Scene: { } scene })
            {
                Assert.Equal(host, Models(scene, outputs[s].Scene));
            }
        }
    }

    // a seat's player leaves its town by gate 0: its own frames turn its hub's view and click the gate (the other seats idle)
    private void ThroughGate(WalkGame game, WalkSeat seat)
    {
        var place = game.Seats.ToList().IndexOf(seat);
        FrameInput[] Inputs(FrameInput own) => [.. game.Seats.Select((_, s) => s == place ? own : Idle(0))];
        var (x, y) = TownGateCrossingTests.PointAt(seat.Town!, TownSpotKind.Gate, 0, (x, y, b) => Step(game, Inputs(Idle(0, x, y, b)))[place].Screen);
        Step(game, Inputs(Idle(0, x, y, Click)));
        Assert.False(seat.InTown, $"the gate left seat {place} in its town; asked: {string.Join("; ", seat.Town!.Asked)}");
        Step(game, Inputs(Idle(0, x, y)));
    }

    // a seat's press on an element of its town's screen (its own frames; the leader's input given), then the turns until the building's lines are said
    private ScreenFrame Press(WalkGame game, FrameInput leader, ScreenFrame frame, string command, int argument = -1)
    {
        var e = frame.ElementSpan.ToArray().First(e => ScreenCommandNames.Of(frame.Kind, e.Command) == command && (argument < 0 || e.Argument == argument));
        var (x, y) = ((short)((e.Left + e.Right) / 2), (short)((e.Top + e.Bottom) / 2));
        Step(game, leader, Idle(0, x, y, Click));
        for (var n = 0; n < 14; n++)
        {
            frame = Step(game, leader, Idle(0, x, y))[1].Screen;
        }
        return Quiet(game, leader, frame);
    }

    private ScreenFrame Quiet(WalkGame game, FrameInput leader, ScreenFrame frame)
    {
        var town = game.Seats[1].Town!;
        for (var n = 0; n < 1000 && town.Building is { } b && (b.Talk.Queued || b.Talk.Blocked > 0); n++)
        {
            frame = Step(game, leader, Idle(0))[1].Screen;
        }
        return Step(game, leader, Idle(0))[1].Screen;
    }

    /// <summary>
    /// A session's start from the game room puts every member of a player's roster at its inn (D4), its party and the members out on an adventure (its
    /// single play's saved party) too, so that the player can choose its one member there (v17b: a joining player's inn showed every member out).
    /// </summary>
    [Fact]
    public void ASessionStartsWithEveryMemberAtTheInn()
    {
        if (BuildingTests.Open() is not { } town)
        {
            return;
        }
        // one member in the party, the others out on an adventure (a player's single play)
        town.PartyToInn();
        Assert.True(town.HubWithMembers(1));
        var listed = RosterRules.Listed(town.Roster).ToList();
        foreach (var slot in listed.Skip(1))
        {
            town.Roster.Values[slot] = Inn.OutOnAdventure;
        }
        Assert.Contains(listed, slot => !RosterStatus.Of(town.Roster, 0).Selectable[slot]);
        town.AllToInn(0);
        Assert.Equal(0, town.Party.Count);
        Assert.All(listed, slot => Assert.True(RosterStatus.Of(town.Roster, 0).Selectable[slot], $"slot {slot} cannot be chosen at the inn"));
        Assert.Equal(ScreenKind.TownHub, town.Turn(0, 0, PointerButtons.None, 30, []).Kind);
    }

    /// <summary>
    /// A player's talk reads the menu key as a typed Escape (<see cref="WalkSeat.TakesEscape"/>, the frame's flag a session's window reads before it leaves
    /// the session): Enter opens the talk, its Escape ends it, and the seat then takes Escape no more; the host's seat, not talking, never does (v17b: a
    /// player's Escape in its talk left the session).
    /// </summary>
    [Fact]
    public void APlayersTalkTakesTheMenuKey()
    {
        if (HostWithOneMember() is not { } game || GuestTown() is not { } town)
        {
            return;
        }
        var seat = game.AddSeat(town);
        ThroughGate(game, seat);
        Step(game, Idle(0), Idle(0));
        Assert.False(seat.TakesEscape);
        Step(game, Idle(0), Idle(0) with { HotKey = WalkHotKey.Talk, Typed = TypedKeys.Of("\r") });
        Step(game, Idle(0), Idle(0));
        Assert.True(seat.TakesEscape);
        Assert.False(game.Seats[0].TakesEscape);
        Step(game, Idle(0), Idle(0) with { Typed = TypedKeys.Of("\u001b") });
        Step(game, Idle(0), Idle(0));
        Assert.False(seat.TakesEscape);
    }

    /// <summary>
    /// v18h: a player's long line said with nobody to hear it, typed over several frames (a frame carries 16 keys), reaches the host's dialog window whole as
    /// "NAME: Words...", broken over the window's lines as single play's long lines are (v18g: the world's chat lines stopped at 16 characters). Its words
    /// hold no keyword: a line with one is said as that keyword, as the original's talk line says it.
    /// </summary>
    [Fact]
    public void APlayersLongChatLineReachesTheHostWhole()
    {
        if (HostWithOneMember() is not { } game || GuestTown() is not { } town)
        {
            return;
        }
        var seat = game.AddSeat(town);
        var name = town.Party.Records[town.Party.Order[0]]!.NameText;
        ThroughGate(game, seat);
        Step(game, Idle(0), Idle(0) with { HotKey = WalkHotKey.Talk, Typed = TypedKeys.Of("\r") });
        Step(game, Idle(0), Idle(0));
        const string Said = "xyzzy qwfp 12345 zxcv bnmq wxyz jkjk 67890";
        foreach (var part in Said.Chunk(TypedKeys.Most))
        {
            Step(game, Idle(0), Idle(0) with { Typed = TypedKeys.Of(new string(part)) });
        }
        Step(game, Idle(0), Idle(0) with { Typed = TypedKeys.Of("\r") });
        for (var n = 0; n < 60 && !string.Join(' ', game.Seats[0].LastOverlay.Lines).Contains("67890", StringComparison.Ordinal); n++)
        {
            Step(game, Idle(0), Idle(0));
        }
        var lines = game.Seats[0].LastOverlay.Lines;
        Assert.Contains("Xyzzy Qwfp 12345 Zxcv Bnmq Wxyz Jkjk 67890...", string.Join(' ', lines) + " / the player's: " + string.Join(' ', seat.LastOverlay.Lines));
        Assert.True(lines.Count(l => l.Length > 0) > 1, $"one line: {string.Join(" | ", lines)}");
        Assert.Contains(lines, l => l.Contains(name, StringComparison.Ordinal));
    }

    /// <summary>
    /// A player's pass key in the world passes the steering only among its own members: with one member it keeps steering it, and the host's member and
    /// the host's interface are untouched (v17b: the player's pass key steered the host's member, its keys then the host's).
    /// </summary>
    [Fact]
    public void APlayersPassKeySteersOnlyItsOwnMembers()
    {
        if (HostWithOneMember() is not { } game || GuestTown() is not { } town)
        {
            return;
        }
        var seat = game.AddSeat(town);
        ThroughGate(game, seat);
        var guest = game.World.World.Party[1];
        Step(game, Idle(0), Held(WalkButtons.Pass));
        Step(game, Idle(0), Idle(0));
        Assert.Equal(guest, seat.Steered);
        Assert.Equal(guest, seat.Interface!.Screen.Steered);
        Assert.Equal(0, game.Seats[0].Interface!.Screen.Steered);

        // the host's pass key keeps its own member too
        Step(game, Held(WalkButtons.Pass), Idle(0));
        Step(game, Idle(0), Idle(0));
        Assert.Equal(0, game.Seats[0].Interface!.Screen.Steered);
        Assert.Equal(guest, seat.Steered);
    }

    /// <summary>
    /// A second player shops in its own town (the pawn shop's side dagger bought with its member's gold, the shop's stock one less) while the host's player
    /// walks the world: each seat's frames are its own (the town's building, the world), and the world runs on.
    /// </summary>
    [Fact]
    public void OnePlayerShopsInItsTownWhileTheOtherWalks()
    {
        if (SeatsTests.Walk() is not { } game || GuestTown() is not { } town)
        {
            return;
        }
        var seat = game.AddSeat(town);
        Assert.True(game.World.InSession);
        Assert.True(seat.InTown);
        Assert.Equal(2, seat.Player);
        Assert.Equal(2, town.LocalPlayer);
        Assert.True(town.MultiPlayer);
        var leader = game.World.Steered;
        var from = At(game, leader);
        var walking = Held(WalkButtons.Forward);
        var member = town.Party.Records[town.Party.Steered]!;
        BuildingTests.SetGold(member, 2000);
        town.OpenBuilding(GameStage.PawnShop);
        var frame = Quiet(game, walking, Step(game, walking, Idle(0))[1].Screen);
        Assert.Equal(ScreenKind.Building, frame.Kind);
        var shop = (GuildShop)town.Building!.Rules;
        const int Entry = 4;
        const short SideDagger = 18;
        frame = Press(game, walking, frame, "Ball", 0);
        Assert.Equal(SideDagger, shop.Stock.Ids[Entry]);
        var count = shop.Stock.Counts[Entry];
        frame = Press(game, walking, frame, "Item", Entry);
        Assert.Equal(count - 1, shop.Stock.Counts[Entry]);
        Assert.NotEqual(-1, WW.Core.Items.Inventory.Find(member, SideDagger));
        Assert.True(member.Gold < 2000);
        var outputs = Step(game, walking, Idle(0));
        Assert.Equal(ScreenKind.None, outputs[0].Screen.Kind);              // the host walks the world
        Assert.Equal(ScreenKind.Building, outputs[1].Screen.Kind);          // the guest is in its shop
        Assert.NotEqual(from, At(game, leader));
        Assert.Single(game.World.Fronts);                                   // the guest's player is not in the world
        Assert.True(_guestSounds > 0, "the guest's shop made no sound in its frames");   // its own sounds are its frames' (R4)
    }

    /// <summary>
    /// Each player enters and leaves on its own: the guest's member comes in by its town's gate (a free party slot, its player's front, around the host's
    /// entry), walks, quits back to its town's hub with its record; the host's player goes to its town by an event while the guest plays on (the world runs
    /// without it) and comes back by its gate; both out, the world is written and set aside, and the guest's entry builds it again from the written level.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void EachPlayerEntersAndLeavesTheWorldOnItsOwn()
    {
        if (HostWithOneMember() is not { } game || GuestTown() is not { } town)
        {
            return;
        }
        var host = game.World.World.Party[0];
        var seat = game.AddSeat(town);
        var name = town.Party.Records[town.Party.Order[0]]!.NameText;

        // the guest enters: its member in the first free slot, its player's, near the host's member
        ThroughGate(game, seat);
        Assert.Equal(2, game.World.World.Party.Count);
        var guest = game.World.World.Party[1];
        Assert.Equal(1, guest);
        Assert.Equal(2, game.World.Creatures[guest].Player);
        Assert.Equal([guest], seat.Members);
        Assert.Equal(2, seat.Front!.Player);
        Assert.Equal(0, town.Party.Count);
        Assert.Equal(name, game.Overlay().Members[1].Name);       // its own name on its portrait (v17b: it was "member 1")
        Assert.True(Flat(At(game, guest), At(game, host)) < 4096f, $"the guest came in at {At(game, guest)}, the host stands at {At(game, host)}");
        var from = At(game, guest);
        for (var i = 0; i < 60; i++)
        {
            Step(game, Idle(0), Held(WalkButtons.Forward));
        }
        Assert.NotEqual(from, At(game, guest));

        BothDrawEveryMember(game);

        // the guest quits: back in its town's hub with its member, the slot free again (D21), the host plays on
        seat.Interface!.Option(guest, SystemOptions.Quit);
        Assert.True(seat.InTown);
        Assert.Single(game.World.World.Party);
        Assert.Null(game.World.Inventory.Members[guest]);
        Assert.Equal(1, town.Party.Count);
        Assert.Equal(name, town.Party.Records[town.Party.Order[0]]!.NameText);
        Assert.Equal(ScreenKind.TownHub, Step(game, Idle(0), Idle(0))[1].Screen.Kind);

        // the guest again; then the host's player leaves by an event: the guest walks on in the world the host's frame steps
        ThroughGate(game, seat);
        var deed = game.World.Events!.DeedState;
        (deed.TownNumber, deed.GameState) = (0, EventDeedState.LeaveLevelState);
        Step(game, Idle(0), Idle(0));
        Assert.True(game.Seats[0].InTown);
        Assert.Single(game.World.World.Party);
        Assert.Equal(1, game.Home!.Party.Count);
        guest = game.World.World.Party[0];
        from = At(game, guest);
        FrameOutput[] outputs = [];
        for (var i = 0; i < 60; i++)
        {
            outputs = Step(game, Idle(0), Held(WalkButtons.Forward));
        }
        Assert.Equal(ScreenKind.TownHub, outputs[0].Screen.Kind);
        Assert.Equal(ScreenKind.None, outputs[1].Screen.Kind);
        Assert.NotEqual(from, At(game, guest));

        // the host's player comes back by its own gate: each player's camera draws both members with their models (v17b: a seat's scene made before a
        // member joined kept the party's models of then)
        ThroughGate(game, game.Seats[0]);
        Assert.Equal(2, game.World.World.Party.Count);
        Assert.Equal(2, game.World.Fronts.Count(f => !f.LeftTheWorld));
        BothDrawEveryMember(game);

        // both leave: the world is written; the guest's entry builds it again, its member the party
        deed = game.World.Events!.DeedState;
        (deed.TownNumber, deed.GameState) = (0, EventDeedState.LeaveLevelState);
        Step(game, Idle(0), Idle(0));
        Assert.True(game.Seats[0].InTown);
        seat.Interface!.Option(seat.Steered, SystemOptions.Quit);
        Assert.True(seat.InTown);
        Assert.NotNull(game.Folder.Segment(0));
        var before = game.World;
        Step(game, Idle(0), Idle(0));
        ThroughGate(game, seat);
        Assert.NotSame(before, game.World);
        Assert.True(game.World.InSession);
        Assert.Single(game.World.World.Party);
        Assert.Equal(2, game.World.Creatures[game.World.World.Party[0]].Player);
        Assert.Same(seat.Front, game.World.Fronts.Single(f => f.Player == 2));
        Assert.True(game.Seats[0].InTown);
    }

    /// <summary>
    /// A level change (the crypt's way out) with one player in its town and one in the world beside the host: the new level holds the host's and the guest's
    /// members with their players' fronts, the session goes on, and the player in its town stays in its hub, untouched.
    /// </summary>
    [Fact]
    public void ALevelChangeMovesThePlayersInTheWorldAndLeavesTheOneInTown()
    {
        if (WalkGameTests.GameFolder() is not { } folder || GuestTown() is not { } town)
        {
            return;
        }
        var path = Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", "crypt-game00.sav"));
        if (!File.Exists(path))
        {
            TestSettings.NotRun("NOT RUN: the level change needs crypt-game00.sav");
            return;
        }
        // the party in the crypt's exit room, where the level's event asks the way out (IFALLINBOUND 1; SegmentChangeTests)
        var start = LevelLoader.LoadSave(File.ReadAllBytes(path), new FolderGameFiles(folder));
        start = start with { Game = start.Game with { Members = [.. start.Game.Members.Select(m => m with { Position = SegmentChangeTests.ExitRoom })] } };
        var game = new WalkGame(start);
        if (game.World.World.Party.Count < 2)
        {
            return;
        }
        var leader = game.World.Steered;
        var guest = game.World.World.Party.First(m => m != leader);
        var walker = game.AddSeat([guest]);
        var shopper = game.AddSeat(town);
        Step(game, Idle(0), Idle(0), Idle(0));
        var before = game.World;
        before.Events!.DeedState.Segment = CryptExit;
        var outputs = Step(game, Idle(0), Idle(0), Idle(0));
        var after = game.World;
        Assert.NotSame(before, after);
        Assert.Equal(0, after.Events!.World.States.Spoke);
        Assert.True(after.InSession);
        Assert.Equal(2, after.Fronts.Count);
        Assert.Same(walker.Front, after.Fronts.Single(f => f.Player == walker.Player));
        Assert.Equal(guest, walker.Front!.Steered);
        Assert.Equal(walker.Player, after.Creatures[guest].Player);
        Assert.Equal(1, after.Creatures[leader].Player);
        Assert.True(shopper.InTown);
        Assert.Null(shopper.Front);
        Assert.Equal(1, town.Party.Count);
        Assert.Equal(ScreenKind.TownHub, outputs[2].Screen.Kind);
        var from = At(game, guest);
        for (var i = 0; i < 40; i++)
        {
            outputs = Step(game, Idle(0), Held(WalkButtons.Forward), Idle(0));
        }
        Assert.NotEqual(from, At(game, guest));                    // the guest walks in the new level
        BothDrawEveryMember(game);                                  // each camera draws both members in the new level
        Assert.Equal(ScreenKind.TownHub, outputs[2].Screen.Kind);
    }

    /// <summary>
    /// A level change with the loading message on (a session's host shows it): the frame that asks shows it to the host and to the player in the world beside
    /// it (5031), not to the player in its town; the next frame moves the world.
    /// </summary>
    [Fact]
    public void EveryPlayerInTheWorldSeesTheLoadingMessage()
    {
        if (WalkGameTests.GameFolder() is not { } folder || GuestTown() is not { } town)
        {
            return;
        }
        var path = Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", "crypt-game00.sav"));
        if (!File.Exists(path))
        {
            TestSettings.NotRun("NOT RUN: the loading message needs crypt-game00.sav");
            return;
        }
        var game = new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(path), new FolderGameFiles(folder))) { ShowsLoading = true };
        if (game.World.World.Party.Count < 2)
        {
            return;
        }
        var walker = game.AddSeat([game.World.World.Party.First(m => m != game.World.Steered)]);
        game.AddSeat(town);
        Step(game, Idle(0), Idle(0), Idle(0));
        var before = game.World;
        before.Events!.DeedState.Segment = CryptExit;
        var outputs = Step(game, Idle(0), Idle(0), Idle(0));
        Assert.Same(before, game.World);
        Assert.Equal(ScreenKind.Request, outputs[0].Screen.Kind);
        Assert.Equal(ScreenKind.Request, outputs[1].Screen.Kind);
        var text = outputs[1].Screen.TextOf(outputs[1].Screen.ElementSpan[0]).ToString();
        Assert.Contains("Loading", text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(ScreenKind.TownHub, outputs[2].Screen.Kind);
        outputs = Step(game, Idle(0), Idle(0), Idle(0));
        Assert.NotSame(before, game.World);
        Assert.Same(walker.Front, game.World.Fronts.Single(f => f.Player == walker.Player));
    }

    /// <summary>
    /// A player dropped from the session (D15): in the world, it leaves as its quit does (its member out of the party, its record back in its town's party,
    /// kept on the host), and the others' dialog windows say "Dropping NAME from the session!" (5061); its return finds the seat in its town.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void ADroppedPlayerLeavesTheWorldAsItsQuitDoes()
    {
        if (HostWithOneMember() is not { } game || GuestTown() is not { } town)
        {
            return;
        }
        var seat = game.AddSeat(town);
        var name = town.Party.Records[town.Party.Order[0]]!.NameText;
        ThroughGate(game, seat);
        Assert.Equal(2, game.World.World.Party.Count);
        game.Drop(seat, "Gwen");
        Assert.True(seat.Away);
        Assert.True(seat.InTown);
        Assert.Single(game.World.World.Party);
        Assert.Equal(1, town.Party.Count);
        Assert.Equal(name, town.Party.Records[town.Party.Order[0]]!.NameText);
        Assert.Contains(game.World.Messages!.Sent, l => l.Contains("Gwen", StringComparison.Ordinal) && l.Contains("Dropping", StringComparison.OrdinalIgnoreCase));
        Step(game, Idle(0), Idle(0));                                       // the host plays on, the away seat with no input
        game.Rejoin(seat);
        Assert.False(seat.Away);
        Assert.Equal(ScreenKind.TownHub, Step(game, Idle(0), Idle(0))[1].Screen.Kind);
    }

    private static float Flat(Core.Vec3 a, Core.Vec3 b) => MathF.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Z - b.Z) * (a.Z - b.Z)));
}
