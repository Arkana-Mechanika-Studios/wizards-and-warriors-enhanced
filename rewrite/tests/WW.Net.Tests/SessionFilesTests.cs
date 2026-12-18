using WW.Content.Saves;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner;
using WW.Runner.Assets;
using WW.Runner.Flow;
using WW.Runner.Menus;
using WW.Runner.Screens;
using WW.Runner.Tests;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Net.Tests;

// The session shares game content. Each player owns the files that change while playing.
public sealed class SessionFilesTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheFirstGateUsesTheRecordedWorldEvenOnAnotherInstallation(bool hostHasSegment)
    {
        if (WalkGameTests.GameFolder() is not { } folder || Rig.Roster() is not { } roster)
        {
            TestSettings.NotRun("This check needs the game copy and the creation tour's roster.");
            return;
        }
        var files = new FolderGameFiles(folder);
        var segment = GameArchive.SegmentFile(0);
        var host = new GameFolder(files, new(StringComparer.OrdinalIgnoreCase)
        {
            [segment] = hostHasSegment ? files.Read(segment) : null,
            [TownFiles.GuildFile] = GuildFile.Write(new() { Unique = 23 }),
        });
        var start = new SessionStart(null, roster, 7, new GameplaySettings(), new MouseSettings());
        var live = start.Make(host);
        var header = start.Bytes(live.Folder);
        var recorded = SessionStart.Read(header);
        Assert.Equal(header, recorded.Bytes());
        var other = new GameFolder(files, new(StringComparer.OrdinalIgnoreCase)
        {
            [segment] = hostHasSegment ? null : files.Read(segment),
            [GameArchive.WorldFile] = null,
            [WorkingFiles.AdventureFile] = null,
            [TownFiles.GuildFile] = null,
        });
        var replay = recorded.Make(other);
        Assert.Equal(live.Folder.Pack(null), replay.Folder.Pack(null));
        Assert.Equal(live.Folder.Adventure, replay.Folder.Adventure);
        Assert.Equal(23u, replay.Home!.Party.Guild.Unique);
        Assert.Equal(ThroughGate(live), ThroughGate(replay));
        Assert.Equal(live.ReplayCheckpoint(), replay.ReplayCheckpoint());

        // A hidden change in gold must be visible to the replay diagnostic.
        var member = replay.World.Inventory.Members[replay.World.World.Party.Single()]!;
        member.Gold++;
        Assert.NotEqual(live.ReplayCheckpoint().PartySha256, replay.ReplayCheckpoint().PartySha256);
    }

    private static ulong ThroughGate(WalkGame game, int player = 0)
    {
        if (!game.World.InSession)
        {
            game.StartSessionInTown(1, RoomOptions.StartTown);
        }
        var seat = game.Seats[player];
        Assert.Null(game.ReplayCheckpoint().PartySha256);
        var home = seat.Town!;
        Assert.True(home.HubWithMembers(1));
        home.SpeechOff = true;
        uint frame = 1;
        FrameOutput Turn(short x, short y, PointerButtons buttons)
        {
            var inputs = Enumerable.Repeat(SeatsTests.Idle(frame), game.Seats.Count).ToArray();
            inputs[player] = SeatsTests.Idle(frame++, x, y, buttons);
            return game.Frames(inputs)[player];
        }
        var (x, y) = TownGateCrossingTests.PointAt(home, TownSpotKind.Gate, 0, (x, y, buttons) => Turn(x, y, buttons).Screen);
        Turn(x, y, PointerButtons.LeftPressed | PointerButtons.LeftHeld);
        Assert.False(seat.InTown);
        var output = Turn(x, y, PointerButtons.None);
        Assert.True(output.Scene.ObjectCount > 0);
        Assert.NotNull(game.ReplayCheckpoint().PartySha256);
        return FrameHasher.SessionHash(output);
    }

    [Fact]
    public void AGuestTownNeverImportsTheHostsInnArchive()
    {
        if (WalkGameTests.GameFolder() is not { } folder || Rig.Roster() is not { } roster)
        {
            TestSettings.NotRun("This check needs the game copy and the creation tour's roster.");
            return;
        }
        var host = WorkingFiles.Empty;
        host.AdventureBegins(roster);
        var shop = GameArchive.ShopFiles[0];
        var files = new GameFolder(new FolderGameFiles(folder), new(StringComparer.OrdinalIgnoreCase)
        {
            [WorkingFiles.AdventureFile] = host.Adventure!,
            [shop] = [1, 2],
            [TownFiles.GuildFile] = GuildFile.Write(new() { Unique = 7 }),
        });
        var guest = TownGame.OfPlayer(files, null, new Dictionary<string, byte[]>(), _ => { }, 1);
        var before = guest.RosterBytes();
        guest.Revert();
        Assert.False(guest.AdventureArchived);
        Assert.Equal(before, guest.RosterBytes());
        Assert.Null(guest.Folder.Files.File(shop));
        Assert.Equal(0u, guest.Party.Guild.Unique);
    }

    [Fact]
    public void AHostKeepsOnlyTheirOwnPouchAcrossSessionsAndSinglePlay()
    {
        if (WalkGameTests.GameFolder() is not { } folder || Rig.Roster() is not { } roster)
        {
            TestSettings.NotRun("This check needs the game copy and the creation tour's roster.");
            return;
        }
        var files = new FolderGameFiles(folder);
        var player = new MemorySaveFolder(new Dictionary<int, byte[]>(), default);
        player.WriteFile(ProgramFlow.RosterName, roster);
        var flow = new ProgramFlow(files, player, () => 7, null);
        var local = SessionRoster.For(player);
        SessionStart Start() => new(null, local.Read(), 7, new GameplaySettings(), new MouseSettings())
        {
            New = new NewGames("fixed", []),
            HostPouches = local.Pouches ?? [],
        };
        var start = Start();
        flow.PlaySession(start.Make, local.OpenTown);
        var live = flow.Walk!;
        ThroughGate(live);
        var shared = live.Folder.Extras.Pouches;
        var owner = live.World.Inventory.Members[live.Seats[0].Front!.Steered]!;
        const int slot = 9;
        const short pouch = 95, potion = 8;
        PouchItem Potion(short condition) => new(0, new InventoryItem { Id = potion, Charges = 1, Condition = condition });
        shared.Open(new InventoryItem { Id = pouch }).Add(Potion(21));
        owner.Items[slot].Id = pouch;
        shared.Open(owner.Items[slot]).Add(Potion(84));
        live.RecordSessionRosters(includeHost: true);

        var next = Start();
        Assert.Single(ExtrasRecord.Read(next.HostPouches!).Pouches.ByKey);
        void Check(TownGame town)
        {
            var returned = town.Roster.Read(owner.RosterSlot).Items[slot];
            var table = town.Folder.Extras.Pouches;
            Assert.Single(table.ByKey);
            Assert.Equal(84, Assert.Single(table.Of(returned)).Item.Condition);
        }
        flow.PlaySession(next.Make, local.OpenTown);
        Check(flow.Walk!.Home!);
        var replay = SessionStart.Read(next.Bytes(flow.Walk.Folder)).Make(files);
        Check(replay.Home!);

        // The same local files can join another host. Its first key already belongs to that host.
        var incoming = TownGame.OfPlayer(files, local.Read(), local.Files(files), _ => { }, 7);
        replay.AddSeat(incoming);
        var guestPouch = incoming.Roster.Read(owner.RosterSlot).Items[slot];
        var hostPouch = replay.Home!.Roster.Read(owner.RosterSlot).Items[slot];
        Assert.NotEqual(hostPouch.PouchKey, guestPouch.PouchKey);
        Assert.Equal(84, Assert.Single(replay.Folder.Extras.Pouches.Of(guestPouch)).Item.Condition);

        flow.BeginNewGame(atHub: true, returnToTown: RoomOptions.StartTown);
        Check(flow.NewGame!.Town);

        foreach (var atHub in new[] { true, false })
        {
            var single = new ProgramFlow(files, player, () => 7, null);
            single.BeginNewGame(atHub);
            Check(single.Town!);
            single.End();
        }
        var after = Start();
        Check(after.Make(files).Home!);
    }

    [Fact]
    public void AnIncompleteRosterCannotBeReplacedByEnteringTown()
    {
        if (WalkGameTests.GameFolder() is not { } folder || Rig.Roster() is not { } roster)
        {
            TestSettings.NotRun("This check needs the game copy and the creation tour's roster.");
            return;
        }
        var files = new FolderGameFiles(folder);
        foreach (var torn in new byte[][] { [], roster[..50], roster[..RosterRules.HeaderBytes], roster[..^1] })
        {
            var player = new MemorySaveFolder(new Dictionary<int, byte[]>(), default);
            player.WriteFile(ProgramFlow.RosterName, torn);
            var flow = new ProgramFlow(files, player, () => 7, null);
            Assert.Throws<InvalidDataException>(() => flow.BeginNewGame(atHub: true));
            Assert.Equal(torn, player.ReadFile(ProgramFlow.RosterName));
            Assert.Throws<InvalidDataException>(() => SessionRoster.For(player).Read());
        }
    }

    [Fact]
    public void TheGreetingCarriesOnlyTheGuestsStockAndSavedGuild()
    {
        if (WalkGameTests.GameFolder() is not { } folder)
        {
            TestSettings.NotRun("This check needs the game copy.");
            return;
        }
        var shop = GameArchive.ShopFiles[0];
        var files = new GameFolder(new FolderGameFiles(folder), new(StringComparer.OrdinalIgnoreCase)
        {
            [shop] = [1, 2],
            [TownFiles.GuildFile] = GuildFile.Write(new() { Unique = 7 }),
        });
        var saved = GuildFile.Write(new() { Unique = 23 });
        var greeting = TownGame.StartingPlayerFiles(files, saved);
        Assert.Equal(saved, greeting[TownFiles.GuildFile]);
        Assert.Equal([1, 2], greeting[shop]);
        Assert.All(greeting.Keys, key => Assert.True(key == TownFiles.GuildFile || GameArchive.ShopFiles.Contains(key)));
        var guest = TownGame.OfPlayer(files, null, greeting, _ => { }, 1);
        Assert.Equal(23u, guest.Party.Guild.Unique);
        Assert.Equal(23, guest.Folder.Files.UniqueBits);
        Assert.Equal([1, 2], guest.Folder.Files.File(shop)!);
    }

    [Fact]
    public void TheFirstGuestCanOpenALevelOnlyTheChosenAdventureProvides()
    {
        if (WalkGameTests.GameFolder() is not { } folder || Rig.Roster() is not { } roster)
        {
            TestSettings.NotRun("This check needs the game copy and the creation tour's roster.");
            return;
        }
        // The menu opens before the host chooses an adventure and its rule mods.
        var played = new FolderGameFiles(folder);
        var menu = new GameFolder(played, new(StringComparer.OrdinalIgnoreCase) { ["SPOKE00.TMR"] = null });
        var start = new SessionStart(null, roster, 7, new GameplaySettings(), new MouseSettings());
        var live = start.Make(played);
        var network = new MemoryNetwork();
        var rules = new SessionRules(SessionRules.ThisBuild, live.RulesLine, []);
        using var host = new NetHost(menu, network.Listen(), rules, new RoomSetup("Gwen", "Test", ""));
        host.Tape = new SessionTape(start.Bytes(live.Folder));
        host.Start(live);
        var hello = new Hello(Messages.Protocol, rules, "Bo", "bo", roster, TownGame.StartingPlayerFiles(played));
        using var guest = new NetGuest(network.Connect(), hello);
        guest.Poll();
        host.Tick(SeatsTests.Idle(0));
        var result = SessionTape.Replay(host.Tape.Bytes(), bytes => SessionStart.Read(bytes).Make(played), menu);
        Assert.Null(result.FirstDifference);
        Assert.Equal(ThroughGate(live, 1), ThroughGate(result.Game!, 1));
        Assert.True(live.Seats[0].InTown);
    }

    private sealed class GameFolder(IGameFiles source, Dictionary<string, byte[]?> overrides) : IGameFiles
    {
        public bool Exists(string path) => overrides.TryGetValue(path, out var bytes) ? bytes is not null : source.Exists(path);
        public byte[] Read(string path) => overrides.TryGetValue(path, out var bytes) ? bytes ?? throw new FileNotFoundException(path) : source.Read(path);
    }
}
