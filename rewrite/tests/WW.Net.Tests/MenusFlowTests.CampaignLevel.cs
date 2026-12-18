using System.Buffers.Binary;
using System.Security.Cryptography;
using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.PartyMovement;
using WW.Runner.Menus;
using WW.Runner.Tests;

namespace WW.Net.Tests;

public sealed partial class MenusFlowTests
{
    private static uint EnterCrypt(NetHost session, uint frame)
    {
        var game = session.Game!;
        var generation = session.Offer!.Generation;
        game.AskSegment(1, 1, 21, 1);
        session.Tick(SeatsTests.Idle(frame++));
        Assert.False(game.ChangedLevel);
        Assert.Equal(generation, session.Offer.Generation);
        session.Tick(SeatsTests.Idle(frame++));
        Assert.True(game.ChangedLevel);
        Assert.Equal(1, game.Start.Spoke);
        return frame;
    }

    private static CampaignInfo LevelCheckpoint(CampaignGroup group, NetHost session, int level)
    {
        var saved = Assert.Single(group.Store.List(group.Log.Add));
        Assert.True(saved.Level == level, $"{session.AutomaticSaveNotice} {string.Join(" ", group.Log)}");
        Assert.True(saved.Automatic);
        Assert.False(session.SaveCampaign().Saved);
        return saved;
    }

    [Fact]
    public void CampaignLevelRestoresTheCryptWithTheGuestInTheFirstSlot()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        var proof = Environment.GetEnvironmentVariable("WW_CAMPAIGN_LEVEL_PROOF");
        using var group = new CampaignGroup(fixture, proof);
        if (!Directory.Exists(group.Folder("host")))
        {
            using var host = group.Host();
            using var bo = group.Ready(host, "Bo");
            var session = group.Start(host, bo);
            var game = session.Game!;
            var frame = EnterThroughGate(session, 2, bo);
            frame = EnterThroughGate(session, frame);
            var origin = game.World.Events!.Doors[0].Origin;
            TownSeatTests.PlaceMember(game, game.Seats[1].Front!.Steered, new(origin.X - 48640, origin.Y + 2048, origin.Z - 47616));
            for (var n = 0; n < 10; n++) session.Tick(SeatsTests.Idle(frame++));
            Assert.Equal(1, game.World.Events.World.States[4]);
            game.World.Inventory.Members[0]!.Experience = 987;
            game.World.Inventory.Members[1]!.Experience = 654;
            var potion = Assert.Single(game.Folder.Extras.Pouches.Of(game.World.Inventory.Members[0]!.Items[9])).Item;
            potion.Condition = 83;
            game.World.Events.World.BoundAreas[19].Armed = 61;
            var monster = TownSeatTests.LivingMonster(game.World);
            game.World.Creatures[monster].Damagers |= 1;
            game.World.Creatures[monster].HitPoints = 13;
            frame = EnterCrypt(session, frame);
            var save = LevelCheckpoint(group, session, 1);
            Assert.Equal(2, save.Generation);
            var arrival = group.Store.Load(save);
            var copy = arrival.Resume(fixture.Files, arrival.Owners());
            Assert.Equal(game.World.RandomSeed, copy.World.RandomSeed);
            foreach (var slot in game.World.World.Party)
            {
                var before = game.World.Creatures[slot];
                var after = copy.World.Creatures[slot];
                Assert.Equal(before.Position, after.Position);
                Assert.Equal(before.Angles, after.Angles);
                Assert.Equal(before.Player, after.Player);
            }
            bo.Guest!.Poll();
            Assert.Equal(save.Generation, bo.Guest.CampaignGeneration);
            session.Tick(SeatsTests.Idle(frame));
            Assert.Equal(save.Generation, session.Offer!.Generation);
            Assert.True(host.Flow.Leave());
            if (proof is not null) return;
        }

        using var resumed = group.Host(1);
        using var back = group.Ready(resumed, "Bo", import: false);
        var running = group.Start(resumed, back);
        var restored = running.Game!;
        Assert.Equal(1, restored.Start.Spoke);
        Assert.Equal(1, restored.Seats[0].Front!.Steered);
        Assert.Equal(0, restored.Seats[1].Front!.Steered);
        Assert.Equal(987, restored.World.Inventory.Members[0]!.Experience);
        Assert.Equal(654, restored.World.Inventory.Members[1]!.Experience);
        Assert.Equal(2, running.Offer!.Generation);
        var changed = Assert.Single(restored.Folder.Extras.Pouches.Of(restored.World.Inventory.Members[0]!.Items[9])).Item;
        Assert.Equal(83, changed.Condition);
        Assert.Equal(21, Assert.Single(restored.Folder.Extras.Pouches.Of(restored.World.Inventory.Members[1]!.Items[9])).Item.Condition);
        restored.World.Events!.DeedState.Segment = TownSeatTests.CryptExit;
        running.Tick(SeatsTests.Idle(2));
        running.Tick(SeatsTests.Idle(3));
        Assert.Equal(0, restored.Start.Spoke);
        Assert.Equal(1, restored.World.Events!.World.States[4]);
        Assert.Equal(61, restored.World.Events.World.BoundAreas[19].Armed);
        var doors = restored.World.Events.Doors[0];
        Assert.NotEqual(default, doors.Models[doors.Entities[doors.Lookup[10]].Model].Origin);
        var enemy = TownSeatTests.LivingMonster(restored.World);
        Assert.Equal(13, restored.World.Creatures[enemy].HitPoints);
        Assert.Equal(1, restored.World.Creatures[enemy].Damagers & 1);
        Assert.Equal(3, LevelCheckpoint(group, running, 0).Generation);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CampaignLevelKeepsAnIdlePlayerInTown(bool hostTravels)
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        using (var host = group.Host())
        using (var bo = group.Ready(host, "Bo"))
        {
            var session = group.Start(host, bo);
            var frame = EnterThroughGate(session, 2, hostTravels ? null : bo);
            EnterCrypt(session, frame);
            LevelCheckpoint(group, session, 1);
        }
        using var resumed = group.Host(1);
        using var back = group.Ready(resumed, "Bo", import: false);
        var running = group.Start(resumed, back);
        var game = running.Game!;
        Assert.Equal(1, game.Start.Spoke);
        Assert.Equal(!hostTravels, game.Seats[0].InTown);
        Assert.Equal(hostTravels, game.Seats[1].InTown);
        Assert.Equal(hostTravels ? 1 : 2, game.World.Creatures[Assert.Single(game.World.World.Party)].Player);
        EnterThroughGate(running, 2, hostTravels ? back : null);
        Assert.Equal(2, game.World.World.Party.Count);
        Assert.All(game.Seats, seat => Assert.False(seat.InTown));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CampaignLevelSkipsAnUnfinishedActionOnEitherLoadingFrame(bool townBusy)
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        using var host = group.Host();
        using var bo = group.Ready(host, "Bo");
        var session = group.Start(host, bo);
        var game = session.Game!;
        var frame = EnterThroughGate(session, 2);
        var world = game.World;
        var slot = Assert.Single(world.World.Party);
        var actor = world.Creatures[slot];
        var action = actor.Action;
        Assert.True(world.CanCheckpointLevel());
        actor.Action = CreatureAction.Casting;
        Assert.False(world.CanCheckpointLevel());
        actor.Action = CreatureAction.Attacking;
        Assert.False(world.CanCheckpointLevel());
        actor.Action = action;
        world.Inventory.Members[slot]!.Petrified = 3;
        Assert.False(world.CanCheckpointLevel());
        world.Inventory.Members[slot]!.Petrified = 0;
        world.Fight.Queue.MissileCount = 1;
        Assert.False(world.CanCheckpointLevel());
        world.Fight.Queue.MissileCount = 0;
        Assert.True(world.CanCheckpointLevel());

        var visitor = game.Seats[1].Town!;
        if (townBusy) visitor.OpenInn();
        game.AskSegment(1, 1, 21, 1);
        session.Tick(SeatsTests.Idle(frame++));
        if (townBusy) visitor.OpenHub(0);
        else world.Motion.OrderType[slot] = (short)OrderType.Give;
        session.Tick(SeatsTests.Idle(frame++));
        Assert.Equal(1, game.Start.Spoke);
        Assert.True(game.ChangedLevel);
        Assert.False(game.CanCheckpointArrival);
        Assert.Equal(MultiplayerWords.English["mp.campaign.skipped"], session.AutomaticSaveNotice);
        session.Tick(SeatsTests.Idle(frame++));
        Assert.False(game.ChangedLevel);
        Assert.Equal(1, session.Offer!.Generation);

        var deed = game.World.Events!.DeedState;
        (deed.TownNumber, deed.GameState) = (0, EventDeedState.LeaveLevelState);
        session.Tick(SeatsTests.Idle(frame++));
        session.Tick(SeatsTests.Idle(frame));
        Assert.True(game.WorldSetAside);
        Assert.Equal(2, session.Offer.Generation);
    }

    [Fact]
    public void CampaignLevelFailedWriteKeepsTheOldSaveAndTriesOnlyAtTheNextCrossing()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        var writes = 0;
        group.OpenTemporary = path => Path.GetFileName(path) == "writing.tmp" && ++writes == 2
            ? new FaultyFile(path) : File.Open(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        using var host = group.Host();
        using var bo = group.Ready(host, "Bo");
        var session = group.Start(host, bo);
        var original = Assert.Single(group.Store.List(group.Log.Add));
        var frame = EnterCrypt(session, EnterThroughGate(session, 2));
        Assert.Equal(MultiplayerWords.English["mp.campaign.levelFailed"], session.AutomaticSaveNotice);
        for (var n = 0; n < 5; n++) session.Tick(SeatsTests.Idle(frame++));
        Assert.Equal(2, writes);
        Assert.Equal(original.Revision, group.Store.Load(original).Info.Revision);
        session.Game!.World.Events!.DeedState.Segment = TownSeatTests.CryptExit;
        session.Tick(SeatsTests.Idle(frame++));
        session.Tick(SeatsTests.Idle(frame));
        Assert.Equal(2, LevelCheckpoint(group, session, 0).Generation);
        Assert.Equal(3, writes);
    }

    [Fact]
    public void CampaignLevelAnInnGuestCanRejoinInTheCryptAndTheBackupStillLoads()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        using (var host = group.Host())
        using (var bo = group.Ready(host, "Bo"))
        {
            var session = group.Start(host, bo);
            session.Game!.Seats[1].Town!.Party.Guild.Unique = 71;
            Stay(session, bo, 2);
            EnterCrypt(session, EnterThroughGate(session, 3));
            Assert.True(LevelCheckpoint(group, session, 1).AtInn(1));
        }
        using (var resumed = group.Host(1))
        {
            var session = group.Start(resumed);
            var game = session.Game!;
            Assert.True(game.Seats[1].StayingAtInn);
            using var back = ReturnToCampaign(group, session, "Bo", 2);
            Assert.Equal(1, back.Guest!.Seat);
            Assert.Equal(71u, game.Seats[1].Town!.Party.Guild.Unique);
            Assert.Single(game.World.World.Party);
            Assert.True(LevelCheckpoint(group, session, 1).AtInn(1));
            var deed = game.World.Events!.DeedState;
            (deed.TownNumber, deed.GameState) = (0, EventDeedState.LeaveLevelState);
            session.Tick(SeatsTests.Idle(3));
            session.Tick(SeatsTests.Idle(4));
            var town = Assert.Single(group.Store.List(group.Log.Add));
            Assert.Null(town.Level);
            Assert.False(town.AtInn(1));
        }
        using var recovery = group.Host(2);
        var restored = group.Start(recovery).Game!;
        Assert.Equal(1, restored.Start.Spoke);
        Assert.True(restored.Seats[1].StayingAtInn);
    }

    [Fact]
    public void CampaignLevelRemembersALiftOnAnEarlierFloor()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        float moved;
        using (var host = group.Host())
        using (var bo = group.Ready(host, "Bo"))
        {
            var session = group.Start(host, bo);
            var frame = EnterThroughGate(session, 2);
            var game = session.Game!;
            game.AskSegment(2, -1, -1, 0);
            session.Tick(SeatsTests.Idle(frame++));
            session.Tick(SeatsTests.Idle(frame++));
            LevelCheckpoint(group, session, 2);
            var events = game.World.Events!;
            var before = events.MoveEntity(2, 17, 0f, 1, 2).Position;
            events.World.States[87] ^= 1;
            for (var i = 0; i < 40; i++)
            {
                session.Tick(SeatsTests.Idle(frame++) with { ElapsedMilliseconds = EventWorld.DesignFrameMs });
            }
            moved = events.MoveEntity(2, 17, 0f, 1, 2).Position;
            Assert.NotEqual(before, moved);
            EnterCrypt(session, frame);
            LevelCheckpoint(group, session, 1);
        }
        using var resumed = group.Host(1);
        using var back = group.Ready(resumed, "Bo", import: false);
        var running = group.Start(resumed, back);
        running.Game!.AskSegment(2, -1, -1, 0);
        running.Tick(SeatsTests.Idle(2));
        running.Tick(SeatsTests.Idle(3));
        Assert.Equal(moved, running.Game.World.Events!.MoveEntity(2, 17, 0f, 1, 2).Position, 0.01f);
        LevelCheckpoint(group, running, 2);
    }

    [Fact]
    public void CampaignLevelDamagedArrivalStillOffersTheTownBackup()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        using var host = group.Host();
        using var bo = group.Ready(host, "Bo");
        var session = group.Start(host, bo);
        EnterCrypt(session, EnterThroughGate(session, 2));
        var level = LevelCheckpoint(group, session, 1);
        var path = Path.Combine(group.Folder("host"), level.Id.ToString("N"), "world.d7w");
        var bytes = File.ReadAllBytes(path)[..^1];
        var version = "Deep7-world"u8.Length;
        Assert.Equal(4, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(version)));
        // A valid checksum must not make an incomplete level load as a normal town.
        var digest = version + sizeof(int);
        SHA256.HashData(bytes.AsSpan(digest + SHA256.HashSizeInBytes), bytes.AsSpan(digest, SHA256.HashSizeInBytes));
        File.WriteAllBytes(path, bytes);
        Assert.Throws<InvalidDataException>(() => group.Store.Load(level));
        var backup = Assert.Single(group.Store.List(group.Log.Add, includeBackups: true));
        Assert.Null(backup.Level);
        Assert.Equal(1, group.Store.Load(backup).Info.Generation);
    }

    [Fact]
    public void CampaignLevelKeepsTheGapWhenTheHostGoesHomeAndGuestsRejoinInReverseOrder()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        using (var host = group.Host())
        using (var bo = group.Ready(host, "Bo"))
        using (var cy = group.Ready(host, "Cy"))
        {
            var session = group.Start(host, bo, cy);
            var game = session.Game!;
            var frame = EnterThroughGate(session, 2);
            frame = EnterThroughGate(session, frame, bo);
            frame = EnterThroughGate(session, frame, cy);
            var deed = game.World.Events!.DeedState;
            (deed.TownNumber, deed.GameState) = (0, EventDeedState.LeaveLevelState);
            session.Tick(SeatsTests.Idle(frame++));
            session.Tick(SeatsTests.Idle(frame++));
            Assert.True(game.Seats[0].InTown);
            Assert.Equal(new[] { 1, 2 }, game.World.World.Party);
            game.World.Inventory.Members[1]!.Experience = 56;
            game.World.Inventory.Members[2]!.Experience = 78;
            EnterCrypt(session, frame);
            LevelCheckpoint(group, session, 1);
        }
        using var resumed = group.Host(1);
        using var second = group.Ready(resumed, "Cy", import: false);
        using var first = group.Ready(resumed, "Bo", import: false);
        var running = group.Start(resumed, second, first);
        var restored = running.Game!;
        Assert.Equal(1, first.Guest!.Seat);
        Assert.Equal(2, second.Guest!.Seat);
        Assert.True(restored.Seats[0].InTown);
        Assert.Single(restored.Seats[0].Town!.Party.Members);
        Assert.Equal(1, restored.Seats[1].Front!.Steered);
        Assert.Equal(2, restored.Seats[2].Front!.Steered);
        Assert.Equal(56, restored.World.Inventory.Members[1]!.Experience);
        Assert.Equal(78, restored.World.Inventory.Members[2]!.Experience);
    }

    [Fact]
    public void CampaignLevelDisconnectDuringLoadingDoesNotSaveOrParkTheGuest()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        using var host = group.Host();
        using var bo = group.Ready(host, "Bo");
        var session = group.Start(host, bo);
        var game = session.Game!;
        var frame = EnterThroughGate(session, 2);
        frame = EnterThroughGate(session, frame, bo);
        game.World.Inventory.Members[1]!.Experience = 96;
        game.AskSegment(1, 1, 21, 1);
        session.Tick(SeatsTests.Idle(frame++));
        MemoryNetwork.Cut(group.Network.Ends[0]);
        session.Tick(SeatsTests.Idle(frame++));
        Assert.True(game.ChangedLevel);
        Assert.True(game.Seats[1].Away);
        Assert.False(game.Seats[1].StayingAtInn);
        Assert.Equal(MultiplayerWords.English["mp.campaign.skipped"], session.AutomaticSaveNotice);
        using var back = ReturnToCampaign(group, session, "Bo", frame++);
        Assert.Equal(1, session.Offer!.Generation);
        Assert.Equal(1, game.Start.Spoke);
        Assert.Single(game.World.World.Party);
        Assert.True(game.Seats[1].InTown);
        Assert.Equal(96, Assert.Single(game.Seats[1].Town!.Party.Members).Experience);
        game.World.Events!.DeedState.Segment = TownSeatTests.CryptExit;
        session.Tick(SeatsTests.Idle(frame++));
        session.Tick(SeatsTests.Idle(frame));
        var level = LevelCheckpoint(group, session, 0);
        Assert.Equal(2, level.Generation);
        Assert.False(level.AtInn(1));
    }
}
