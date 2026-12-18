using System.Diagnostics;
using WW.Content.Saves;
using WW.Core.Events;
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
/// A session's host over the fixture's world with room for players (its party sent home by an event and brought back with one member, as
/// <c>TownSeatTests</c> does), its endpoint, and the turns of a player: an input sent, the host's frame played once it arrived, the player's frame waited for.
/// </summary>
// new: no original counterpart; the network tests' rig
internal sealed class Rig : IDisposable
{
    private const PointerButtons Click = PointerButtons.LeftPressed | PointerButtons.LeftHeld;
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);
    private uint _frame = 1;

    private Rig(WalkGame game, FolderGameFiles files, INetEndpoint endpoint, string rules)
    {
        (Game, Files, Rules) = (game, files, new SessionRules(SessionRules.ThisBuild, rules, []));
        Host = new NetHost(game, files, endpoint, Rules);
    }

    // A campaign already has a host. Borrow it for the same clicks and frame checks
    // as an ordinary session, leaving the connection lifetime to the menu driver.
    private readonly bool _borrowed;

    internal Rig(NetHost host, FolderGameFiles files, uint nextFrame)
    {
        Host = host;
        Game = host.Game!;
        Files = files;
        Rules = new SessionRules(SessionRules.ThisBuild, Game.RulesLine, []);
        _frame = nextFrame;
        _borrowed = true;
    }

    public uint NextFrame => _frame;

    public WalkGame Game { get; }

    public FolderGameFiles Files { get; }

    public NetHost Host { get; }

    public SessionRules Rules { get; }

    // A group test keeps the other players and the UDP links moving while one player uses the UI.
    public Action<NetGuest>? PumpNetwork { get; set; }

    /// <summary>The host's input each frame (it stands unless a test makes it walk).</summary>
    public FrameInput HostInput { get; set; } = SeatsTests.Idle(0);

    /// <summary>A rig over the fixture with the host's town, on <paramref name="endpoint"/>; null (not run) without the game copy and fixtures.</summary>
    public static Rig? Make(Func<INetEndpoint> endpoint, Action<byte[]>? writeHostRoster = null, int? safeguard = null, Core.RuleSets.GameRules? rules = null)
    {
        var folder = WalkGameTests.GameFolder();
        var path = folder is null ? null : Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", "save100-game00.sav"));
        if (folder is null || path is null || !File.Exists(path) || Roster() is null)
        {
            TestSettings.NotRun("NOT RUN: the session tests need the game folder, fixtures/save100-game00.sav and the creation tour's roster");
            return null;
        }
        var files = new FolderGameFiles(folder);
        var bytes = File.ReadAllBytes(path);
        var save = SaveGameReader.Parse(bytes);
        var walk = new WalkGame(LevelLoader.Load(save with { GameRules = rules ?? save.GameRules }, files) with { SaveBytes = bytes })
        {
            Home = TownGame.Open(files, null, writeHostRoster ?? (_ => { }), 1),
        };
        uint n = 1;
        walk.Frame(SeatsTests.Idle(n++));
        var deed = walk.World.Events!.DeedState;
        (deed.TownNumber, deed.GameState) = (0, EventDeedState.LeaveLevelState);
        walk.Frame(SeatsTests.Idle(n++));
        walk.Frame(SeatsTests.Idle(n++));
        Assert.True(walk.Home!.HubWithMembers(1));
        walk.Home.SpeechOff = true;
        var (x, y) = TownGateCrossingTests.PointAt(walk.Home, TownSpotKind.Gate, 0, (x, y, b) => walk.Frame(SeatsTests.Idle(n++, x, y, b)).Screen);
        walk.Frame(SeatsTests.Idle(n++, x, y, Click));
        walk.Frame(SeatsTests.Idle(n++, x, y));
        Assert.Single(walk.World.World.Party);
        if (safeguard is int level)
            walk.StartSession(level);
        return new Rig(walk, files, endpoint(), walk.RulesLine);
    }

    /// <summary>The creation tour's roster (four characters), or null.</summary>
    public static byte[]? Roster()
    {
        var game = WalkGameTests.GameFolder();
        var path = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "recordings", "creation-tour-20261115", GameArchive.RosterFile));
        return path is not null && File.Exists(path) ? File.ReadAllBytes(path) : null;
    }

    /// <summary>A player's greeting with the creation tour's roster and its town's files (the game folder's shops), with these rules.</summary>
    public Hello Hello(string name, string token, SessionRules? rules = null)
    {
        var roster = Roster()!;
        return new Hello(Messages.Protocol, rules ?? Rules, name, token, roster, TownGame.Open(Files, roster, _ => { }, 1).PlayerFiles());
    }

    private void WaitFor(NetGuest guest, Func<bool> done) => Until(() =>
    {
        PumpNetwork?.Invoke(guest);
        return done();
    });

    /// <summary>Plays the host's frames until <paramref name="guest"/> is welcomed or refused; its seat (null when refused).</summary>
    public WalkSeat? Welcome(NetGuest guest)
    {
        Until(() =>
        {
            Host.Poll();
            guest.Poll();
            return guest.Seat is not null || guest.Refused is not null;
        });
        return guest.Seat is { } seat ? Game.Seats[seat] : null;
    }

    /// <summary>
    /// One turn of a player: its input sent, the host's frame played once the input is there, the player's frame waited for; the frame as the player's host
    /// draws it.
    /// </summary>
    public FrameOutput Turn(NetGuest guest, FrameInput input)
    {
        var seat = Game.Seats[guest.Seat!.Value];
        guest.Send(input with { FrameNumber = _frame });
        WaitFor(guest, () =>
        {
            Host.Poll();
            return Host.InputWaits(seat);
        });
        Host.Tick(HostInput with { FrameNumber = _frame++ });
        WaitFor(guest, () =>
        {
            guest.Poll();
            return guest.Latest?.Number == Game.Seats[0].LastFrame.FrameNumber && guest.Counts.Received > 0 && Received(guest);
        });
        return guest.Latest!.Output();
    }

    public static ScreenFrame TurnAs(Rig rig, NetGuest guest, WalkSeat player, FrameInput input)
    {
        rig.HostInput = player.Leads ? input : Rig.Idle();
        var visitor = rig.Turn(guest, player.Leads ? Rig.Idle() : input);
        rig.HostInput = Rig.Idle();
        guest.TakeArrived();
        return (player.Leads ? player.LastFrame : visitor).Screen;
    }

    public static FrameInput FieldClick(ScreenFrame page, SheetCommand command, int argument)
    {
        var field = page.ElementSpan.ToArray().Single(e => e.Command == (int)command && e.Argument == argument);
        return Rig.Idle((short)((field.Left + field.Right) / 2), (short)((field.Top + field.Bottom) / 2), Click);
    }

    public static ScreenFrame OpenPack(Rig rig, NetGuest guest, WalkSeat seat)
    {
        TurnAs(rig, guest, seat, InterfaceClicks.Ball(0, WalkScript.FrameMs, InterfaceClicks.Fight));
        var inventory = TurnAs(rig, guest, seat, Idle());
        Assert.Equal((int)SheetBook.Inventory, inventory.PictureSet);
        return inventory;
    }

    /// <summary>One frame of the host's alone (no player's input awaited).</summary>
    public void HostTurn() => Host.Tick(HostInput with { FrameNumber = _frame++ });

    // the player has the host's last frame
    private bool Received(NetGuest guest) => Host.SentTo(Game.Seats[guest.Seat!.Value]) is { } sent && guest.Latest is { } latest && sent.Number == latest.Number
        && sent.SameAs(latest);

    /// <summary>A player's host's frame at a point, no key held.</summary>
    public static FrameInput Idle(short x = 320, short y = 200, PointerButtons buttons = PointerButtons.None) => SeatsTests.Idle(0, x, y, buttons);

    // Use the inn and gate so the guest owns a real party slot and has received its first world frame.
    public WalkSeat WelcomeInWorld(NetGuest guest)
    {
        var seat = Welcome(guest);
        Assert.NotNull(seat);
        ChooseAtInn(guest);
        ThroughGate(guest);
        return seat;
    }

    // Let the inn assign the guest's player number. The picture helper keeps the owner in the original file.
    public void ChooseAtInn(NetGuest guest)
    {
        var town = Game.Seats[guest.Seat!.Value].Town!;
        town.SpeechOff = true;
        town.AllToInn(RoomOptions.StartTown);
        SelectAtInn(guest);
    }

    public void SelectAtInn(NetGuest guest, int? slot = null)
    {
        var town = Game.Seats[guest.Seat!.Value].Town!;
        town.OpenInn();
        void ClickField(InnCommand command, int? argument = null)
        {
            var screen = Turn(guest, Idle()).Screen;
            var field = screen.ElementSpan.ToArray().First(e => e.Command == (int)command && (argument is null || e.Argument == argument));
            Turn(guest, Idle((short)((field.Left + field.Right) / 2), (short)((field.Top + field.Bottom) / 2), Click));
        }
        if (town.Party.Members.Any())
        {
            ClickField(InnCommand.Ball, (int)InnBall.Remove);
            for (var n = 0; n < 30 && town.Party.Members.Any(); n++)
                Turn(guest, Idle());
            Assert.Empty(town.Party.Members);
        }
        ClickField(InnCommand.Roster, slot);
        Assert.Equal(town.LocalPlayer, town.Party.Members.Single().Player);
        ClickField(InnCommand.Ball, (int)InnBall.Exit);
        for (var n = 0; n < 40 && town.Inn is not null; n++)
        {
            Turn(guest, Idle());
        }
        Assert.NotNull(town.Hub);
    }

    // Send a building click and let its animation and dialog finish.
    public ScreenFrame Press(NetGuest guest, ScreenFrame frame, string command, int argument)
    {
        var e = frame.ElementSpan.ToArray().First(e => ScreenCommandNames.Of(frame.Kind, e.Command) == command && (argument < 0 || e.Argument == argument));
        var (x, y) = ((short)((e.Left + e.Right) / 2), (short)((e.Top + e.Bottom) / 2));
        Turn(guest, Idle(x, y, Click));
        for (var n = 0; n < 14; n++)
        {
            Turn(guest, Idle(x, y));
        }
        return Quiet(guest);
    }

    public ScreenFrame Quiet(NetGuest guest)
    {
        var town = Game.Seats[guest.Seat!.Value].Town!;
        Turn(guest, Idle());
        for (var n = 0; n < 1000 && town.Building is { } b && (b.Talk.Queued || b.Talk.Blocked > 0); n++)
        {
            Turn(guest, Idle());
        }
        return Turn(guest, Idle()).Screen;
    }

    // Every player is out of town with one distinct character under their own control.
    public void CheckParty(int players)
    {
        Assert.Equal(players, Game.Seats.Count);
        Assert.Equal(players, Game.World.World.Party.Count);
        Assert.Equal(players, Game.World.World.Party.Distinct().Count());
        if (players == NetHost.MostPlayers)
        {
            Assert.Equal(-1, Game.World.FreeSlot);
        }
        Assert.All(Host.Listed, player => Assert.Equal(SeatPlace.World, player.Place));
        foreach (var seat in Game.Seats)
        {
            Assert.Equal(seat.Player, Game.World.Creatures[seat.Front!.Steered].Player);
        }
    }

    // Give the player progress that a stale checkpoint cannot satisfy.
    public (int Slot, int Experience) GainExperience(WalkSeat seat, int points)
    {
        var member = Game.World.Inventory.Members[seat.Front!.Steered]!;
        member.Experience += points;
        Assert.NotEqual(member.Experience, seat.Town!.Roster.Read(member.RosterSlot).Experience);
        return (member.RosterSlot, member.Experience);
    }

    /// <summary>The player leaves its town by gate 0 (its frames over the network turn the hub's view and click the gate).</summary>
    public void ThroughGate(NetGuest guest)
    {
        var seat = Game.Seats[guest.Seat!.Value];
        var (x, y) = TownGateCrossingTests.PointAt(seat.Town!, TownSpotKind.Gate, 0, (x, y, b) => Turn(guest, Idle(x, y, b)).Screen);
        Turn(guest, Idle(x, y, Click));
        Assert.False(seat.InTown, $"the gate left the player in its town; asked: {string.Join("; ", seat.Town!.Asked)}");
        Turn(guest, Idle(x, y));
    }

    /// <summary>Waits (polling) until <paramref name="done"/>, failing after a few seconds.</summary>
    public static void Until(Func<bool> done, TimeSpan? timeout = null, Func<string>? status = null)
    {
        var clock = Stopwatch.StartNew();
        while (!done())
        {
            if (clock.Elapsed >= (timeout ?? Wait))
            {
                Assert.Fail($"No delivery after {clock.Elapsed.TotalSeconds:F1}s. {status?.Invoke()}");
            }
            Thread.Sleep(0);
        }
    }

    /// <summary>The LAN's list found on another thread while the host takes what arrives (its answer is made in its poll).</summary>
    public static IReadOnlyList<LanSession> Find(Func<IReadOnlyList<LanSession>> find, Action poll)
    {
        var finding = Task.Run(find);
        while (!finding.IsCompleted)
        {
            poll();
            Thread.Sleep(1);
        }
        return finding.Result;
    }

    public void Dispose()
    {
        if (!_borrowed) Host.Dispose();
    }
}
