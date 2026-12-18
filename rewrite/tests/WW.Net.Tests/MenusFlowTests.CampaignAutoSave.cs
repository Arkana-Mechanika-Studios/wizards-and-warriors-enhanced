using System.Buffers.Binary;
using System.Security.Cryptography;
using WW.Core.Events;
using WW.Runner.Menus;
using WW.Runner.Tests;
using WW.Runner.Walk;

namespace WW.Net.Tests;

public sealed partial class MenusFlowTests
{
    [Fact]
    public void CampaignSavesOncePerExpeditionAndWaitsForTheLastBusyPlayer()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        using var host = group.Host();
        using var guest = group.Ready(host, "Bo");
        var session = group.Start(host, guest);
        var game = session.Game!;
        var first = Assert.Single(group.Store.List(group.Log.Add));
        Assert.True(first.Automatic);
        Assert.Equal(1, first.Generation);
        var visitor = game.Seats[1].Town!;
        visitor.OpenInn();
        session.Tick(SeatsTests.Idle(2));
        visitor.OpenHub(0);
        session.Tick(SeatsTests.Idle(3));
        Assert.Equal(first.Revision, Assert.Single(group.Store.List(group.Log.Add)).Revision);

        // Drive the host through the real town gate and request the ordinary return event.
        var frame = EnterThroughGate(session, 4);
        Assert.False(session.SaveCampaign().Saved);
        visitor.OpenInn();
        var deed = game.World.Events!.DeedState;
        (deed.TownNumber, deed.GameState) = (0, EventDeedState.LeaveLevelState);
        session.Tick(SeatsTests.Idle(frame++));
        session.Tick(SeatsTests.Idle(frame++));
        Assert.True(game.WorldSetAside);
        Assert.Equal(1, session.Offer!.Generation);
        visitor.OpenHub(0);
        session.Tick(SeatsTests.Idle(frame++));
        Assert.Equal(2, session.Offer.Generation);
        guest.Guest!.Poll();
        Assert.Equal(2, guest.Guest.CampaignGeneration);
        for (var i = 0; i < 10; i++) session.Tick(SeatsTests.Idle(frame++));
        Assert.Equal(2, session.Offer.Generation);
        Assert.All(group.Store.List(group.Log.Add, includeBackups: true), save => Assert.True(save.Automatic));
    }

    [Fact]
    public void CampaignFailedFirstAutomaticWriteWaitsForManualRetry()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        var writes = 0;
        group.OpenTemporary = path =>
        {
            if (Path.GetFileName(path) == "writing.tmp" && ++writes == 1) return new FaultyFile(path);
            return File.Open(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        };
        using var host = group.Host();
        using var guest = group.Ready(host, "Bo");
        var session = group.Start(host, guest);
        for (uint frame = 2; frame <= 10; frame++) session.Tick(SeatsTests.Idle(frame));
        Assert.Equal(1, writes);
        Assert.Empty(group.Store.List(group.Log.Add));
        Assert.Equal(MultiplayerWords.English["mp.campaign.autoFailed"], session.AutomaticSaveNotice);
        guest.Guest!.Poll();
        Assert.Equal(0, guest.Guest.CampaignGeneration);
        Assert.Equal(1, group.Save(session).Generation);
        Assert.Equal(2, writes);
        Assert.Null(session.AutomaticSaveNotice);
        guest.Guest.Poll();
        Assert.Equal(1, guest.Guest.CampaignGeneration);
    }

    [Fact]
    public void CampaignRotationPreservesTheManualSaveAndRecoveryRejectsAStaleHead()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        var store = group.Store;
        CampaignInfo manual;
        CampaignInfo backup;
        using (var host = group.Host())
        using (var guest = group.Ready(host, "Bo"))
        {
            var session = group.Start(host, guest);
            manual = group.Save(session);
            var game = session.Game!;
            var ids = store.Load(manual).Owners();

            // Feed the store six complete returns without repeating the gate input test above.
            var latest = manual;
            for (var n = 3; n <= 8; n++)
            {
                game.Seats[1].Town!.Party.Guild.Unique = (uint)n;
                var header = manual with { Automatic = true, Generation = n, Revision = Guid.NewGuid(), SavedUtc = DateTime.UtcNow };
                latest = store.Commit(latest, CampaignSave.Capture(header, game, ids, 0));
            }
            var entries = store.List(group.Log.Add, includeBackups: true);
            Assert.Equal(new[] { 8, 7, 6, 5, 2 }, entries.Select(info => info.Generation));
            Assert.Equal(manual.Revision, Assert.Single(entries, info => !info.Automatic).Revision);
            Assert.All(entries.Skip(1), info => Assert.True(info.Recovery));
            backup = entries[1];
            Assert.Equal(7, store.Load(backup).Info.Generation);
            Assert.Throws<InvalidDataException>(() => store.Load(manual));
            Assert.False(session.SaveCampaign().Saved);
        }

        // Load #7 deliberately while #8 is healthy. Do not autosave the recovery on entry.
        using var restored = group.Host(2);
        using var returning = group.Ready(restored, "Bo", import: false);
        var resumed = group.Start(restored, returning);
        Assert.Equal(7, resumed.Offer!.Generation);
        Assert.Equal(7u, resumed.Game!.Seats[1].Town!.Party.Guild.Unique);
        Assert.Equal(8, Assert.Single(store.List(group.Log.Add)).Generation);
        Assert.Equal(9, group.Save(resumed).Generation);
        Assert.Throws<InvalidDataException>(() => store.Load(backup));
        Assert.Equal(manual.Revision, store.List(group.Log.Add, includeBackups: true).Single(s => s.Generation == 2).Revision);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void CampaignOlderVersionsRequireEveryoneAndArePreservedOnUpgrade(int format)
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        CampaignInfo saved;
        using (var host = group.Host())
        using (var guest = group.Ready(host, "Bo"))
        {
            saved = group.Save(group.Start(host, guest));
        }
        var folder = Path.Combine(group.Folder("host"), saved.Id.ToString("N"));
        var path = Path.Combine(folder, "world.d7w");
        var bytes = File.ReadAllBytes(path);
        var version = "Deep7-world"u8.Length;
        var digest = version + sizeof(int);
        var payload = digest + SHA256.HashSizeInBytes;
        // Both predate the final inn mask. Version 1 also lacks the automatic flag.
        var old = bytes[..^1];
        if (format == 1)
        {
            old = old[..^1];
            bytes.AsSpan(payload + 1, old.Length - payload).CopyTo(old.AsSpan(payload));
        }
        BinaryPrimitives.WriteInt32LittleEndian(old.AsSpan(version), format);
        SHA256.HashData(old.AsSpan(payload), old.AsSpan(digest, SHA256.HashSizeInBytes));
        File.WriteAllBytes(path, old);
        using var resumed = group.Host(1);
        using var back = group.Ready(resumed, "Bo", import: false);
        var game = group.Start(resumed, back);
        Assert.Equal(saved.Generation, game.Offer!.Generation);
        var upgraded = group.Store.Load(saved);
        Assert.False(upgraded.Info.Automatic);
        Assert.False(upgraded.CanResume([upgraded.Owners()[0]]));
        group.Save(game);
        Assert.Equal(old, File.ReadAllBytes(Path.Combine(folder, "previous.d7w")));
    }
}
