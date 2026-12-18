using WW.Core.Screens;
using WW.HostApi;
using WW.Runner;
using WW.Runner.Menus;
using WW.Runner.Tests;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Net.Tests;

/// <summary>
/// A session from the menus, headless and in memory: the host's wizard opens a game room with a password,
/// two players find it on the LAN, join it (a third with the wrong password is refused and told why), mark Ready and chat; the host starts: every player, the
/// host's too, starts in its own town (Valeia: the room has no choice of town since v18d), the players' frames are the host's for their seats. A player cut off is dropped and comes
/// back to its seat; a silent player is dropped after the time-out; the host gone sends every player back (6058). The session's recording plays again to
/// the same hashes. Needs the game copy, the fixtures and the creation tour's roster.
/// </summary>
// new: no original counterpart; tests of SessionFlow over NetHost and NetGuest
public sealed partial class MenusFlowTests
{
    private const byte Return = 13;
    private const int TimeOut = 2000;

    [Trait("Speed", "Slow")]
    [Fact]
    public void TheMenusHostFindJoinReadyAndStart()
    {
        if (Side.Make(new MemorySessionNetwork(), "Gwen") is not { } host)
        {
            return;
        }
        var network = (MemorySessionNetwork)host.Network;
        using var gwen = host.Flow();
        gwen.HostGame("Gwen", "door");
        Assert.Equal(FlowStage.Room, gwen.Stage);
        Assert.True(gwen.Host!.Locked);

        // two players find it on the LAN and join with the password; a third with a wrong one is refused and told why
        using var bo = new Side(host.Files, network, host.Save, "Bo").Flow();
        using var cy = new Side(host.Files, network, host.Save, "Cy").Flow();
        var mallorys = new Side(host.Files, network, host.Save, "Mallory");
        using var mallory = mallorys.Flow();
        foreach (var (player, password) in new[] { (bo, "door"), (cy, "door"), (mallory, "nope") })
        {
            player.Join(player == bo ? "Bo" : player == cy ? "Cy" : "Mallory", password, () => gwen.Turn());
        }
        Settle(gwen, bo, cy, mallory);
        Assert.Equal(FlowStage.Room, bo.Stage);
        Assert.Equal(FlowStage.Room, cy.Stage);
        Assert.Equal(FlowStage.Wizard, mallory.Stage);
        Assert.Equal(WizardPage.Sessions, mallory.Wizard.Page);
        Assert.Contains(mallory.Wizard.Layout.Elements, e => e.Text == MultiplayerWords.English["mp.refused.password"]);
        Assert.Equal(2, mallorys.Logged.Count);                                                                     // v19c: the join, then the reason once
        Assert.StartsWith("session: joining Gwen's Game at ", mallorys.Logged[0]);
        Assert.Equal("session: refused: " + MultiplayerWords.English["mp.refused.password"], mallorys.Logged[1]);      // v18h: the reason in the log too
        Assert.Equal(["Gwen", "Bo", "Cy"], gwen.Room!.State.Players.Select(p => p.Name));

        // the room: a player cannot set the options, the host can; Ready; a chat line reaches everyone; Start only once both are ready
        bo.Click(MenuCommand.Safeguard, 3);
        Assert.NotNull(bo.Room!.Notice);
        bo.Turn(typed: [Return]);
        gwen.Click(MenuCommand.Safeguard, 3);
        bo.Click(MenuCommand.TalkOption, RoomOptions.Ours);
        Assert.NotNull(bo.Room!.Notice);
        bo.Turn(typed: [Return]);
        gwen.Click(MenuCommand.TalkOption, RoomOptions.Ours);              // v19a: the host's options of ours travel as the original's do
        gwen.Click(MenuCommand.TimePhaseOption, RoomOptions.Ours);
        Settle(gwen, bo, cy);
        Assert.Equal(3, bo.Room!.State.Options.Safeguard);
        Assert.Equal((RoomOptions.Ours, RoomOptions.Ours), (cy.Room!.State.Options.Talks, cy.Room.State.Options.TimePhase));
        Assert.Contains(bo.Room.Layout.Elements, e => e.Command == (int)MenuCommand.TalkOption && e.Argument == RoomOptions.Ours && e.Pressed);
        Assert.DoesNotContain(bo.Room.Layout.Fields, f => f.Command == (int)MenuCommand.StartTown);     // shown, not chosen (v18d)
        bo.Click(MenuCommand.Ready);
        bo.Turn(typed: [.. "hi all"u8, Return]);
        Settle(gwen, bo, cy);
        Assert.Contains("Bo> hi all", cy.Room!.State.Chat);
        gwen.Click(MenuCommand.StartGame);
        Assert.Equal(FlowStage.Room, gwen.Stage);                   // 6057: Cy is not ready
        Assert.NotNull(gwen.Room!.Notice);
        gwen.Turn(typed: [Return]);
        cy.Click(MenuCommand.Ready);
        Settle(gwen, bo, cy);
        gwen.Click(MenuCommand.StartGame);
        Assert.Equal(FlowStage.Hosting, gwen.Stage);
        Assert.Equal(host.Saves[0], gwen.Flow.Adventure);                    // the newest save, chosen at once (v18d)
        Assert.False(SessionStart.Read(SessionTape.StartOf(gwen.Host!.Tape!.Bytes())).IsNewAdventure);

        // every player in its own town (Valeia), the players' frames the host's for their seats
        var session = gwen.Host!;
        var game = session.Game!;
        Assert.True(game.Seats[0].InTown);
        Assert.Equal((true, true, "Gwen"), (game.ProtectsTalkers, game.SharedTimePhase, game.Seats[0].PlayerName));
        for (var n = 0; n < 5; n++)
        {
            session.Tick(SeatsTests.Idle((uint)n + 1));
            Settle(bo, cy);
            // Playing guests acknowledge the frames even while their characters stand still.
            foreach (var player in new[] { bo, cy })
            {
                Assert.True(player.PlayTurn(33));
                player.Guest!.Send(Rig.Idle());
            }
        }
        foreach (var player in new[] { bo, cy })
        {
            Assert.Equal(FlowStage.Playing, player.Stage);
            var seat = game.Seats[player.Guest!.Seat!.Value];
            Assert.True(seat.InTown);
            Assert.Equal(RoomOptions.StartTown, seat.Town!.Town);
            Assert.Equal(player == bo ? "Bo" : "Cy", seat.PlayerName);
            Assert.True(player.PlayTurn(33));
            Rig.Until(() =>
            {
                player.Guest!.Poll();
                return player.Guest.Latest?.Number == session.Sequence;
            });
            Assert.Equal(FrameHasher.Hash(seat.LastFrame), FrameHasher.Hash(player.Guest!.Latest!.Output()));
        }

        // the recording: every seat's frames played again to the same hashes
        var replay = SessionTape.Replay(session.Tape!.Bytes(), start => SessionStart.Read(start).Make(host.Files), host.Files);
        Assert.Null(replay.FirstDifference);
        Assert.Equal((5, 3, 15), (replay.Frames, replay.Seats, replay.Lines));
        Assert.Equal((true, true), (replay.Game!.ProtectsTalkers, replay.Game.SharedTimePhase));       // v19a: the recording keeps the options and names
        Assert.Equal(["Gwen", "Bo", "Cy"], replay.Game.Seats.Select(s => s.PlayerName));
    }

    /// <summary>
    /// v18d: a host with no save (a fresh install) is offered a new adventure only and hosts it: the session starts in Valeia, its recording says it is a
    /// new adventure, and played again it gives every seat's frames the same hashes.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void AHostWithNoSaveHostsANewAdventure()
    {
        if (Side.Make(new MemorySessionNetwork(), "Gwen") is not { } made)
        {
            return;
        }
        var host = new Side(made.Files, made.Network, made.Save, "Gwen") { Saves = [] };
        using var gwen = host.Flow();
        gwen.HostGame("Gwen", "", newAdventure: true);
        Assert.Equal(FlowStage.Room, gwen.Stage);
        using var bo = new Side(host.Files, host.Network, host.Save, "Bo").Flow();
        bo.Join("Bo", "", () => gwen.Turn());
        Settle(gwen, bo);
        bo.Click(MenuCommand.Ready);
        Settle(gwen, bo);
        gwen.Click(MenuCommand.StartGame);
        Assert.Equal(FlowStage.Hosting, gwen.Stage);
        Assert.Null(gwen.Flow.Adventure);
        var session = gwen.Host!;
        Assert.True(SessionStart.Read(SessionTape.StartOf(session.Tape!.Bytes())).IsNewAdventure);
        var game = session.Game!;
        Assert.Equal((true, RoomOptions.StartTown), (game.Seats[0].InTown, game.Home!.Town));
        for (var n = 0; n < 5; n++)
        {
            session.Tick(SeatsTests.Idle((uint)n + 1));
            Settle(bo);
        }
        Assert.Equal(FlowStage.Playing, bo.Stage);
        Assert.Equal(RoomOptions.StartTown, game.Seats[bo.Guest!.Seat!.Value].Town!.Town);
        var replay = SessionTape.Replay(session.Tape!.Bytes(), start => SessionStart.Read(start).Make(host.Files), host.Files);
        Assert.Null(replay.FirstDifference);
        Assert.Equal(2, replay.Seats);
        Assert.Equal((false, false), (replay.Game!.ProtectsTalkers, replay.Game.SharedTimePhase));     // v19a: Original, the default
    }

    [Trait("Speed", "Slow")]
    [Fact]
    public void APlayerDropsComesBackAndTheHostLostSendsItHome()
    {
        if (Side.Make(new MemorySessionNetwork(), "Gwen") is not { } host)
        {
            return;
        }
        var network = (MemorySessionNetwork)host.Network;
        using var gwen = host.Flow();
        gwen.HostGame("Gwen", "");
        var boSide = new Side(host.Files, network, host.Save, "Bo");
        var bo = boSide.Flow();
        using var cy = new Side(host.Files, network, host.Save, "Cy").Flow();
        bo.Join("Bo", "", () => gwen.Turn());
        cy.Join("Cy", "", () => gwen.Turn());
        Settle(gwen, bo, cy);
        bo.Click(MenuCommand.Ready);
        cy.Click(MenuCommand.Ready);
        Settle(gwen, bo, cy);
        gwen.Click(MenuCommand.StartGame);
        var session = gwen.Host!;
        var game = session.Game!;
        uint frame = 1;
        void Tick(params Driver[] players)
        {
            session.Tick(SeatsTests.Idle(frame++));
            Settle(players);
            foreach (var p in players.Where(p => p.Stage == FlowStage.Playing))
            {
                p.Guest!.Send(SeatsTests.Idle(frame));
                p.PlayTurn(33);
            }
        }
        Tick(bo, cy);
        Tick(bo, cy);
        var boSeat = game.Seats[bo.Guest!.Seat!.Value];

        // Bo's connection cut: dropped as its quit does; Bo back with the same token: its seat again
        MemoryNetwork.Cut(network.Ends[0]);                         // Bo connected first
        Tick(cy);
        Assert.True(boSeat.Away);
        Assert.True(boSeat.InTown);                                 // in its town: nobody in the world to tell (5061)
        bo.Dispose();
        using var back = boSide.Flow();
        back.Join("Bo", "", () => gwen.Turn());
        for (var n = 0; n < 4; n++)
        {
            Tick(back, cy);
        }
        Assert.Equal(FlowStage.Playing, back.Stage);
        Assert.Same(boSeat, game.Seats[back.Guest!.Seat!.Value]);
        Assert.False(boSeat.Away);

        // Bo again before its connection was found lost (a restart of its program): the old connection ends, the same seat
        using var restarted = boSide.Flow();
        restarted.Join("Bo", "", () => gwen.Turn());
        for (var n = 0; n < 4; n++)
        {
            Tick(restarted, cy, back);
        }
        Assert.Equal(FlowStage.Playing, restarted.Stage);
        Assert.Same(boSeat, game.Seats[restarted.Guest!.Seat!.Value]);
        Assert.True(back.Guest is null || back.Guest.Lost);
        Assert.Equal(3, game.Seats.Count);

        // Cy silent (nothing sent) for the time-out: dropped
        var cySeat = game.Seats[cy.Guest!.Seat!.Value];
        for (var n = 0; n * WalkScript.FrameMs <= TimeOut + WalkScript.FrameMs; n++)
        {
            session.Tick(SeatsTests.Idle(frame++));
            restarted.Guest!.Send(SeatsTests.Idle(frame));
            restarted.PlayTurn(33);
        }
        Assert.True(cySeat.Away);

        // the host gone: Bo's session ends with 6058 (the program takes it back to its own town)
        gwen.Dispose();
        Assert.False(restarted.PlayTurn(33));
        Assert.Equal(FlowStage.Over, restarted.Stage);
        Assert.Equal(MultiplayerWords.English.Lines(6058), restarted.Ended);

        // a host gone silent is lost too: after the time-out
        var silent = Side.Make(new MemorySessionNetwork(), "Dee")!;
        using var dee = silent.Flow();
        dee.HostGame("Dee", "");
        using var eve = new Side(silent.Files, (MemorySessionNetwork)silent.Network, silent.Save, "Eve").Flow();
        eve.Join("Eve", "", () => dee.Turn());
        Settle(dee, eve);
        eve.Click(MenuCommand.Ready);
        Settle(dee, eve);
        dee.Click(MenuCommand.StartGame);
        dee.Host!.Tick(SeatsTests.Idle(1));
        Settle(eve);
        Assert.Equal(FlowStage.Playing, eve.Stage);
        var turns = 0;
        while (eve.PlayTurn(500))
        {
            turns++;
        }
        Assert.Equal(TimeOut / 500, turns + 1);
        Assert.Equal(MultiplayerWords.English.Lines(6058), eve.Ended);
    }

    private static NetHost StartBeforeFirstPicture(Driver gwen, Driver bo)
    {
        gwen.HostGame("Gwen", "");
        bo.Join("Bo", "", () => gwen.Turn());
        Settle(gwen, bo);
        bo.Click(MenuCommand.Ready);
        Settle(gwen, bo);
        gwen.Click(MenuCommand.StartGame);
        return gwen.Host!;
    }

    private static NetHost StartPair(Driver gwen, Driver bo)
    {
        var session = StartBeforeFirstPicture(gwen, bo);
        session.Tick(SeatsTests.Idle(1));
        Settle(bo);
        Assert.Equal(FlowStage.Playing, bo.Stage);
        return session;
    }

    [Theory]
    [InlineData(FlowStage.Connecting)]
    [InlineData(FlowStage.Room)]
    [InlineData(FlowStage.Waiting)]
    public void AKickBeforeTheFirstPictureStillReportsTheReasonAndFailedSave(FlowStage stage)
    {
        if (Side.Make(new MemorySessionNetwork(), "Gwen") is not { } host)
        {
            return;
        }
        using var gwen = host.Flow();
        using var bo = new Side(host.Files, host.Network, host.Save, "Bo").Flow();
        using var cy = new Side(host.Files, host.Network, host.Save, "Cy").Flow();
        var session = StartBeforeFirstPicture(gwen, bo);
        var player = bo;
        if (stage == FlowStage.Connecting)
        {
            cy.Join("Cy", "", session.Poll);
            cy.Turn();
            session.Poll();
            player = cy;
        }
        else if (stage == FlowStage.Waiting)
        {
            bo.Turn();
        }
        Assert.Equal(stage, player.Stage);
        var guest = player.Guest!;
        guest.RosterReturned = _ => throw new IOException("Disk full");
        session.Kick(player == bo ? 1 : 2, "away", false);
        session.Tick(SeatsTests.Idle(1));
        player.Turn();
        Assert.Null(guest.Latest);
        Assert.Equal(FlowStage.Over, player.Stage);
        Assert.True(player.Flow.FinalRosterMissing);
        var words = MultiplayerWords.English;
        Assert.Equal([words["mp.notice.kicked"], words.Of("mp.notice.reason", "away"), words["mp.notice.unconfirmed"]], player.Ended);
    }

    [Fact]
    public void ShutdownBeforeTheFirstPictureReportsAnUnconfirmedRoster()
    {
        if (Side.Make(new MemorySessionNetwork(), "Gwen") is not { } host)
        {
            return;
        }
        using var gwen = host.Flow();
        using var bo = new Side(host.Files, host.Network, host.Save, "Bo").Flow();
        StartBeforeFirstPicture(gwen, bo);
        bo.Turn();
        Assert.Equal(FlowStage.Waiting, bo.Stage);
        bo.Guest!.RosterReturned = _ => throw new IOException("Disk full");
        Assert.True(gwen.Flow.Leave());
        bo.Turn();
        gwen.Dispose();
        bo.Turn();
        Assert.Equal(FlowStage.Over, bo.Stage);
        Assert.True(bo.Flow.FinalRosterMissing);
        Assert.Equal([MultiplayerWords.English["mp.notice.unconfirmed"]], bo.Ended);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void TheHostWaitsForTheGuestsWriteOrWarnsAtTheDeadline(bool canWrite, bool leaving)
    {
        if (Side.Make(new MemorySessionNetwork(), "Gwen") is not { } host)
        {
            return;
        }
        using var gwen = host.Flow();
        using var bo = new Side(host.Files, host.Network, host.Save, "Bo").Flow();
        var session = StartPair(gwen, bo);
        var files = new List<byte[]>();
        bo.Guest!.RosterReturned = canWrite ? files.Add : _ => throw new IOException("Disk full");
        if (leaving)
        {
            bo.Flow.Leave();
        }
        gwen.Flow.Leave();
        gwen.Turn(ms: 4999);
        Assert.Equal(FlowStage.Leaving, gwen.Stage);
        if (leaving)
        {
            bo.Turn();
            Assert.Equal(FlowStage.Leaving, bo.Stage);
        }
        else
        {
            Assert.True(bo.PlayTurn(1));
        }
        gwen.Turn(ms: 0);
        Assert.Equal(canWrite ? FlowStage.Over : FlowStage.Leaving, gwen.Stage);
        gwen.Turn(ms: 1);
        Assert.Equal(FlowStage.Over, gwen.Stage);
        Assert.Same(session, gwen.Host);
        var replay = SessionTape.Replay(session.Tape!.Bytes(), start => SessionStart.Read(start).Make(host.Files), host.Files);
        Assert.Null(replay.FirstDifference);
        gwen.Dispose();
        if (leaving)
        {
            bo.Turn();
            Assert.Equal([MultiplayerWords.English["mp.notice.left"]], bo.Ended);
        }
        else
        {
            Assert.False(bo.PlayTurn(1));
            Assert.Equal(!canWrite, bo.Flow.FinalRosterMissing);
        }
        if (canWrite)
        {
            Assert.Null(gwen.Ended);
            Assert.Equal(session.Game!.Seats[1].Town!.RosterBytes(), Assert.Single(files));
        }
        else
        {
            Assert.Empty(files);
            Assert.Contains(MultiplayerWords.English["mp.notice.pending"], gwen.Ended!);
            Assert.Contains(MultiplayerWords.English["mp.notice.unconfirmed"], bo.Ended!);
        }
    }

    public enum LeaveResult { Saved, TimedOut, Disconnected, WriteFailed }

    [Theory]
    [InlineData(LeaveResult.Saved)]
    [InlineData(LeaveResult.TimedOut)]
    [InlineData(LeaveResult.Disconnected)]
    [InlineData(LeaveResult.WriteFailed)]
    public void LeaveWaitsForTheFinalRosterButNeverBlocksTheMenu(LeaveResult result)
    {
        var network = new MemorySessionNetwork();
        if (Side.Make(network, "Gwen") is not { } host)
        {
            return;
        }
        using var gwen = host.Flow();
        using var bo = new Side(host.Files, host.Network, host.Save, "Bo").Flow();
        var session = StartPair(gwen, bo);
        var received = new List<byte[]>();
        bo.Guest!.RosterReturned = result == LeaveResult.WriteFailed ? _ => throw new UnauthorizedAccessException() : received.Add;
        bo.Flow.Leave();
        bo.Turn(ms: 4999);
        Assert.Equal(FlowStage.Leaving, bo.Stage);
        Assert.Empty(received);
        if (result == LeaveResult.Disconnected)
        {
            MemoryNetwork.Cut(Assert.Single(network.Ends));
        }
        else if (result != LeaveResult.TimedOut)
        {
            session.Tick(SeatsTests.Idle(2));
        }
        // A dropped link or a failed write with a closed peer should finish before the deadline.
        bo.Turn(ms: result == LeaveResult.TimedOut ? 1 : 0);
        Assert.Equal(FlowStage.Over, bo.Stage);
        if (result == LeaveResult.Saved)
        {
            Assert.Equal(session.Game!.Seats[1].Town!.RosterBytes(), Assert.Single(received));
            Assert.Equal([MultiplayerWords.English["mp.notice.left"]], bo.Ended);
        }
        else
        {
            Assert.Empty(received);
            Assert.Equal([MultiplayerWords.English["mp.notice.unconfirmed"]], bo.Ended);
        }
        session.Tick(SeatsTests.Idle(3));
        var replay = SessionTape.Replay(session.Tape!.Bytes(), start => SessionStart.Read(start).Make(host.Files), host.Files);
        Assert.Null(replay.FirstDifference);
        Assert.True(replay.Game!.Seats[1].Away);
    }

    // the menus' turns until nothing more arrives
    private static void Settle(params Driver[] players)
    {
        for (var n = 0; n < 6; n++)
        {
            foreach (var player in players)
            {
                player.Turn();
            }
        }
    }

    /// <summary>One machine's side: its game files, its network, its save (the host's only one, its newest), its player's roster.</summary>
    internal sealed class Side(FolderGameFiles files, ISessionNetwork network, byte[] save, string name)
    {
        private readonly string _token = name.ToLowerInvariant();

        public FolderGameFiles Files { get; } = files;

        public ISessionNetwork Network { get; } = network;

        public byte[] Save { get; } = save;

        /// <summary>The host's saves the wizard lists (the fixture's, in slot 0); none: a host on a fresh install.</summary>
        public IReadOnlyList<HostSave> Saves { get; init; } = [new HostSave(0, "fixture", "Sat Dec 13 12:00:00 2026", ["Gwen"])];

        /// <summary>The rules this side plays (null: its save's).</summary>
        public string? Rules { get; init; }

        /// <summary>What the menus wrote to the program's log (v18h: a refusal's whole reason).</summary>
        public List<string> Logged { get; } = [];

        /// <summary>How long the other side may be silent (the menus' turns count 33 ms each, however fast a test turns them).</summary>
        public int TimeOutMs { get; init; } = TimeOut;

        /// <summary>The session's UDP port.</summary>
        public int Port { get; init; } = UdpEndpoint.DefaultPort;

        /// <summary>A side over the fixture (null: not run without the game copy, the fixture save and the roster).</summary>
        public static Side? Make(ISessionNetwork network, string name)
        {
            var folder = WalkGameTests.GameFolder();
            var path = folder is null ? null : Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", "save100-game00.sav"));
            if (folder is null || path is null || !File.Exists(path) || Rig.Roster() is null)
            {
                TestSettings.NotRun("NOT RUN: the menus' session tests need the game folder, fixtures/save100-game00.sav and the creation tour's roster");
                return null;
            }
            return new Side(new FolderGameFiles(folder), network, File.ReadAllBytes(path), name);
        }

        /// <summary>The menus at the wizard's first page.</summary>
        public Driver Flow(Func<byte[]?>? readRoster = null)
        {
            var roster = Rig.Roster();
            var rules = new SessionRules(SessionRules.ThisBuild, Rules ?? WalkGame.RulesOfSave(Save).Split(' ')[0], []);
            var side = new SessionSide(Files, rules, _token, readRoster ?? (() => roster), () => Runner.Screens.TownGame.Open(Files, roster, _ => { }, 1).PlayerFiles(), Port)
            {
                Saves = () => Saves,
                MakeGame = (options, chosen) =>
                {
                    var start = new SessionStart(chosen is null ? null : Save, roster, 7, new GameplaySettings { Difficulty = options.Difficulty, Encounters = options.Encounters },
                        new MouseSettings());
                    return (start.Make(Files), start);
                },
                TimeOutMs = TimeOutMs,
                LocalAddress = () => "10.0.0.1",
                Log = Logged.Add,
            };
            var folder = new Dictionary<string, byte[]>();
            return new Driver(new SessionFlow(Network, MultiplayerWords.English, side, n => folder.GetValueOrDefault(n), (n, b) => folder[n] = b));
        }
    }

    /// <summary>A player's menus driven by clicks and keys.</summary>
    internal sealed class Driver(SessionFlow flow) : IDisposable
    {
        public SessionFlow Flow { get; } = flow;

        public FlowStage Stage => Flow.Stage;

        public SessionWizard Wizard => Flow.Wizard;

        public GameRoom? Room => Flow.Room;

        public NetHost? Host => Flow.Host;

        public NetGuest? Guest => Flow.Guest;

        public IReadOnlyList<string>? Ended => Flow.Ended;

        public void Turn(ScreenPointer pointer = default, IReadOnlyList<byte>? typed = null, int ms = 33) =>
            Flow.Turn(((short)pointer.X, (short)pointer.Y, (PointerButtons)(byte)pointer.Buttons), ms, typed ?? []);

        public bool PlayTurn(int ms) => Flow.PlayTurn(ms);

        /// <summary>A click on the element of a command in the screen shown.</summary>
        public void Click(MenuCommand command, int argument = 0)
        {
            var layout = Flow.Stage == FlowStage.Room ? Flow.Room!.Layout : Flow.Wizard.Layout;
            var field = layout.Fields.First(f => f.Command == (int)command && f.Argument == argument);
            Turn(new ScreenPointer(field.Area.Left + 2, field.Area.Top + 2, ScreenButtons.LeftPressed | ScreenButtons.LeftHeld));
        }

        private void Type(string text) => Turn(typed: [.. text.Select(c => (byte)c), Return]);

        /// <summary>
        /// The wizard to the host's room: the name, TCP/IP, Host, the session's name as offered, the adventure (the newest save as chosen, or a new one), the
        /// password.
        /// </summary>
        public void HostGame(string name, string password, bool newAdventure = false)
        {
            Type(name);
            Turn(typed: [Return]);
            Click(MenuCommand.Pick, 0);
            Turn(typed: [Return]);
            Turn(typed: [Return]);
            if (newAdventure)
            {
                Click(MenuCommand.Pick, 0);
            }
            while (Wizard.Page is WizardPage.Adventure or WizardPage.Saves)
            {
                Turn(typed: [Return]);
            }
            Type(password);
        }

        /// <summary>
        /// The wizard to a session: the name, TCP/IP, Join, the host's address (empty: the LAN), the first session found, its password when it asks one.
        /// </summary>
        public void Join(string name, string password, Action hostTurn, string address = "", string? code = null)
        {
            Type(name);
            Turn(typed: [Return]);
            Click(MenuCommand.Pick, 1);
            Turn(typed: [Return]);
            Type(address);
            Rig.Until(() =>
            {
                hostTurn();
                Turn();
                return Wizard.Page == WizardPage.Sessions;
            });
            if (code is null) Turn(typed: [Return]);
            else Click(MenuCommand.LostKey);
            if (Wizard.Page == WizardPage.JoinPassword) Type(password);
            if (code is not null)
            {
                Assert.Equal(WizardPage.RecoveryCode, Wizard.Page);
                Type(code);
            }
        }

        public void Dispose() => Flow.Dispose();
    }

}
