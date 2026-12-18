using System.Text.Json;
using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Screens;
using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.Runner.Walk;
using WW.TestSupport;
using static WW.Runner.Tests.SeatsTests;

namespace WW.Runner.Tests;

// This proof uses only the disposable town fixtures. No socket, live profile or personal roster is opened for writing.
public sealed partial class TownSeatTests
{
    private static readonly Guid[] Group =
    [
        Guid.Parse("c029702f-ee4f-4aad-b419-c8b51ca86b15"),
        Guid.Parse("96a48ca7-572f-4b13-8474-30f0710f325b"),
    ];

    [Fact]
    public void CampaignTownsKeepPlayerNumbersWhenGuestsReturnInReverseOrder()
    {
        if (HostWithOneMember() is not { } game || GuestTown() is not { } a || GuestTown() is not { } b) return;
        game.StartSessionInTown(1, 0);
        var guest = game.AddSeat(a);
        game.AddSeat(b);
        var third = Guid.NewGuid();
        Guid[] ids = [.. Group, third];
        Assert.Throws<InvalidOperationException>(() => CampaignCheckpoint.Capture(game, Group));
        Assert.Throws<InvalidOperationException>(() => CampaignCheckpoint.Capture(game, [.. Group, Group[1]]));
        guest.Away = true;
        Assert.Throws<InvalidOperationException>(() => CampaignCheckpoint.Capture(game, ids));
        guest.Away = false;
        a.OpenInn();
        Assert.Throws<InvalidOperationException>(() => CampaignCheckpoint.Capture(game, ids));
        a.OpenHub(0);
        b.OpenHub(1);
        a.Party.Members.Single().Experience = 321;
        b.Party.Members.Single().Experience = 789;
        var checkpoint = CampaignCheckpoint.Capture(game, ids);
        var files = game.Home!.Files;
        Assert.Throws<InvalidDataException>(() => checkpoint.Resume(files, [third, .. Group]));
        var restored = checkpoint.Resume(files, [Group[0], third, Group[1]]);
        Assert.Empty(restored.Home!.Party.Members);
        Assert.Equal(game.Folder.World(), restored.Folder.World());
        Assert.Equal(0, restored.Seats[1].Town!.Town);
        Assert.Equal(321, restored.Seats[1].Town!.Party.Members.Single().Experience);
        Assert.Equal(1, restored.Seats[2].Town!.Town);
        Assert.Equal(789, restored.Seats[2].Town!.Party.Members.Single().Experience);
        foreach (var seat in restored.Seats.Skip(1))
        {
            Assert.Equal(seat.Player, seat.Town!.Party.Members.Single().Player);
        }
    }

    [Fact]
    public void ASharedCampaignSurvivesTwoTownCheckpoints()
    {
        if (WalkGameTests.GameFolder() is not { } folder) return;
        var files = new FolderGameFiles(folder);
        // A second test process can read the original proof without rebuilding the world.
        var directory = Environment.GetEnvironmentVariable("WW_CAMPAIGN_PROOF");
        var path = directory is null ? null : Path.Combine(directory, "town-checkpoint.json");
        byte[] bytes;
        if (File.Exists(path)) bytes = File.ReadAllBytes(path);
        else
        {
            if (VisitCryptAndSave() is not { } checkpoint) return;
            bytes = JsonSerializer.SerializeToUtf8Bytes(checkpoint);
            if (path is not null)
            {
                using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
                output.Write(bytes);
            }
        }
        var restored = JsonSerializer.Deserialize<CampaignCheckpoint>(bytes)!;
        Assert.Throws<InvalidDataException>(() => restored.Resume(files, [Group[0], Group[0]]));
        Assert.Throws<InvalidDataException>(() => restored.Resume(files, [Group[0], Guid.NewGuid()]));
        for (var pass = 0; pass < 2; pass++)
        {
            var game = restored.Resume(files, Group);
            CheckCampaign(game, restored);
            ReturnToTown(game, hostFirst: pass == 0);
            var next = CampaignCheckpoint.Capture(game, Group);
            restored = JsonSerializer.Deserialize<CampaignCheckpoint>(JsonSerializer.SerializeToUtf8Bytes(next))!;
        }
    }

    private CampaignCheckpoint? VisitCryptAndSave()
    {
        if (GuestOutsideFirst() is not { } game) return null;
        Assert.Throws<InvalidOperationException>(() => CampaignCheckpoint.Capture(game, Group));
        OpenCryptDoors(game);
        game.World.Events!.World.BoundAreas[19].Armed = 61;
        game.AskSegment(1, 1, 21, 1);
        Step(game, Idle(0), Idle(0));
        Step(game, Idle(0), Idle(0));
        Assert.Equal(1, game.World.Events!.World.States.Spoke);
        game.World.Events.DeedState.Segment = CryptExit;
        Step(game, Idle(0), Idle(0));
        Step(game, Idle(0), Idle(0));
        Assert.Equal(0, game.World.Events!.World.States.Spoke);

        // Pouches stay with their owner. Trade a marked sword and keep the potion in the guest's pouch.
        var inventory = game.World.Inventory;
        var guest = Assert.Single(game.Seats[1].Members!);
        var host = Assert.Single(game.Seats[0].Members!);
        Assert.NotEqual(host, guest);
        var sender = inventory.Members[guest]!;
        var receiver = inventory.Members[host]!;
        var slot = inventory.Inventory.GiveNew(sender, 95);
        Assert.True(slot >= 0);
        var pouch = sender.Items[slot];
        pouch.Condition = 417;
        game.Folder.Extras.Pouches.Open(pouch).Add(new PouchItem(0, new() { Id = 8, Charges = 1, Condition = 84 }));
        var sword = inventory.Inventory.FreeSlot(sender, 24);
        Assert.True(sword >= 0);
        inventory.Maker.Make(sender.Items[sword], 24, MakeMode.Whole);
        sender.Items[sword].Condition = 413;
        var giver = game.World.Creatures[guest];
        giver.CurrentItem = sword;
        giver.Action = CreatureAction.Ready;
        game.World.Items.Deeds.GiveItem(guest, host, sword);
        Assert.DoesNotContain(sender.Items, IsGift);
        Assert.Single(receiver.Items, IsGift);
        ReturnToTown(game);

        var home = game.Home!;
        Assert.Single(home.Party.Members.Single().Items, IsGift);
        Assert.DoesNotContain(game.Seats[1].Town!.Party.Members.Single().Items, IsGift);
        home.Party.Guild.Unique = 0x1042;
        game.Seats[1].Town!.Party.Guild.Unique = 0x2071;
        game.Seats[1].Town!.Party.Members.Single().Experience = 123456;
        game.ProtectsTalkers = true;
        game.SharedTimePhase = true;
        var before = game.Seats.Select(s => s.Town!.RosterBytes()).ToArray();
        var checkpoint = CampaignCheckpoint.Capture(game, Group);
        Assert.Equal(before, game.Seats.Select(s => s.Town!.RosterBytes()).ToArray());
        VerifyBinaryCheckpoint(game, checkpoint);
        return checkpoint;
    }

    // Exercise the product format with a visited world, selected characters and a transferred item.
    private void VerifyBinaryCheckpoint(WalkGame game, CampaignCheckpoint expected)
    {
        var info = new CampaignInfo(Guid.NewGuid(), Guid.NewGuid(), 7, "Crypt", DateTime.UtcNow, ["Host", "Guest"]);
        var save = CampaignSave.Capture(info, game, Group, 2);
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        save.Write(writer);
        writer.Flush();
        using var reader = new BinaryReader(buffer);
        buffer.Position = 0;
        var restored = CampaignSave.Read(reader);
        Assert.Equal(info.Revision, restored.Info.Revision);
        Assert.Equal(info.Players, restored.Info.Players);
        Assert.Equal(2, restored.Options.Encounters);
        CheckCampaign(restored.Resume(game.Home!.Files, Group), expected);

        // Skip the two IDs, generation and timestamp. The name precedes five settings and two flags.
        var nameAt = 2 * Guid.Empty.ToByteArray().Length + sizeof(int) + sizeof(long);
        buffer.Position = nameAt;
        var length = reader.ReadInt32();
        var countAt = buffer.Position + length + 5 * sizeof(int) + 2 * sizeof(bool);
        foreach (var offset in new[] { nameAt, countAt })
        {
            buffer.Position = offset;
            var original = reader.ReadInt32();
            buffer.Position = offset;
            writer.Write(int.MaxValue);
            buffer.Position = 0;
            Assert.Throws<InvalidDataException>(() => CampaignSave.Read(reader));
            buffer.Position = offset;
            writer.Write(original);
        }
        buffer.Position = buffer.Length;
        buffer.WriteByte(1);
        buffer.Position = 0;
        Assert.Throws<InvalidDataException>(() => CampaignSave.Read(reader));
        buffer.SetLength(buffer.Length - 2);
        buffer.Position = 0;
        Assert.Throws<InvalidDataException>(() => CampaignSave.Read(reader));
    }

    private void ReturnToTown(WalkGame game, bool hostFirst = false)
    {
        // Use the ordinary host town event and guest return command. Only the last exit writes the level.
        var guest = game.Seats[1];
        Step(game, Idle(0), Idle(0));
        if (!hostFirst) guest.Interface!.Option(guest.Steered, SystemOptions.Quit);
        var deed = game.World.Events!.DeedState;
        (deed.TownNumber, deed.GameState) = (0, EventDeedState.LeaveLevelState);
        Step(game, Idle(0), Idle(0));
        if (hostFirst) guest.Interface!.Option(guest.Steered, SystemOptions.Quit);
        Assert.All(game.Seats, s => Assert.True(s.InTown));
        Assert.NotNull(game.Folder.Segment(0));
    }

    private static bool IsGift(InventoryItem item) => item.Id == 24 && item.Condition == 413;

    private void CheckCampaign(WalkGame game, CampaignCheckpoint checkpoint)
    {
        Assert.True(game.ProtectsTalkers && game.SharedTimePhase);
        Assert.Equal(checkpoint.WorldSeed, game.World.RandomSeed);
        Assert.Equal(checkpoint.Rules, game.World.GameRules.Preset);
        Assert.Equal(checkpoint.SafeMode, game.World.SafeMode);
        Assert.Equal(0x1042u, game.Home!.Party.Guild.Unique);
        Assert.Equal(0x2071u, game.Seats[1].Town!.Party.Guild.Unique);
        foreach (var seat in game.Seats)
        {
            var town = seat.Town!;
            town.SpeechOff = true;
            var saved = checkpoint.Players[seat.Number];
            Assert.Equal(saved.Town, town.Town);
            Assert.Equal(saved.Seed, town.Random.Seed);
            Assert.Equal(saved.Roster, town.RosterBytes());
            Assert.Equal(saved.Member, Assert.Single(town.Party.Members).RosterSlot);
        }
        Assert.Single(game.Home.Party.Members.Single().Items, IsGift);
        Assert.DoesNotContain(game.Seats[1].Town!.Party.Members.Single().Items, IsGift);
        ThroughGate(game, game.Seats[1]);
        ThroughGate(game, game.Seats[0]);
        Assert.Equal(61, game.World.Events!.World.BoundAreas[19].Armed);
        var door = game.World.Events.Doors[0];
        Assert.NotEqual(default, door.Models[door.Entities[door.Lookup[10]].Model].Origin);
        var host = game.World.Inventory.Members[Assert.Single(game.Seats[0].Members!)]!;
        var guest = game.World.Inventory.Members[Assert.Single(game.Seats[1].Members!)]!;
        Assert.NotSame(host, guest);
        Assert.Equal(123456, guest.Experience);
        Assert.Single(host.Items, IsGift);
        var pouch = Assert.Single(guest.Items, item => item.Id == 95 && item.Condition == 417);
        Assert.DoesNotContain(guest.Items, IsGift);
        Assert.Equal(84, Assert.Single(game.Folder.Extras.Pouches.Of(pouch)).Item.Condition);
    }
}
