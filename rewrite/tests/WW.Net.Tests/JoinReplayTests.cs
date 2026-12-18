using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using WW.Core.Fight;
using WW.HostApi;
using WW.Runner;

namespace WW.Net.Tests;

// new: a guest can arrive after the host has entered the world and already sees dialog messages.
public sealed class JoinReplayTests
{
    [Fact]
    public void ReplayShowsTheSameAnnouncementsForALateJoinAndReturn()
    {
        var network = new MemoryNetwork();
        using var live = Rig.Make(network.Listen);
        using var replay = Rig.Make(new MemoryNetwork().Listen);
        if (live is null || replay is null)
        {
            return;
        }
        var tape = new SessionTape([]);
        live.Host.Tape = tape;
        live.HostTurn();
        var hello = live.Hello("Bo", "bo");
        using var guest = new NetGuest(network.Connect(), hello);
        var seat = live.Welcome(guest)!;
        live.Turn(guest, Rig.Idle());
        live.Host.Kick(seat.Number, "", ban: false);
        live.HostTurn();
        using var back = new NetGuest(network.Connect(), hello);
        Assert.Same(seat, live.Welcome(back));
        live.Turn(back, Rig.Idle());

        var result = SessionTape.Replay(tape.Bytes(), _ => replay.Game, live.Files);
        Assert.Null(result.FirstDifference);
        Assert.Equal(tape.Frames, result.Frames);
        Assert.Equal(live.Game.LastOverlay.Lines, replay.Game.LastOverlay.Lines);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReplayingAReusedLootSlotHonoursTheRecordingsPickIds(bool legacy)
    {
        using var live = Rig.Make(new MemoryNetwork().Listen);
        using var replay = Rig.Make(new MemoryNetwork().Listen);
        if (live is null || replay is null)
        {
            return;
        }
        if (legacy)
        {
            live.Game.ReplaySessionVersion(6);
        }
        var (old, current) = ReplacePotion(live);
        Assert.Equal(legacy, old == current);
        ReplacePotion(replay);
        var tape = new SessionTape([]);
        live.Host.Tape = tape;
        live.HostTurn();
        live.HostInput = Rig.Idle(320, 200, PointerButtons.LeftPressed | PointerButtons.LeftHeld) with { PickedObjectId = current };
        live.HostTurn();
        live.HostInput = Rig.Idle();
        for (var n = 0; n < 60; n++)
        {
            live.HostTurn();
        }
        var result = SessionTape.Replay(legacy ? WithVersion(tape.Bytes(), 6) : tape.Bytes(), _ => replay.Game, live.Files);
        Assert.Null(result.FirstDifference);
        Assert.Equal(tape.Frames, result.Frames);
        Assert.Contains(replay.Game.World.Inventory.Members[replay.Game.Seats[0].Front!.Steered]!.Items,
            item => item.Id == 8 && item.Condition == 123);
    }

    private static (int Old, int Current) ReplacePotion(Rig rig)
    {
        var world = rig.Game.World;
        var at = world.Creatures[rig.Game.Seats[0].Front!.Steered].Position;
        int Drop() => world.Items.World.Drop(8, at, 4, new InventoryItem { Id = 8, Charges = 1, Condition = 123 });
        var slot = Drop();
        var old = rig.Game.Scene.MadeItemPick(slot);
        world.ItemObjects.Remove(slot);
        Assert.Equal(slot, Drop());
        return (old, rig.Game.Scene.MadeItemPick(slot));
    }

    [Theory]
    [InlineData(7)]
    [InlineData(8)]
    public void ReplayUsesTheRecordedInnRulesForBothPlayers(int version)
    {
        var network = new MemoryNetwork();
        using var live = Rig.Make(network.Listen);
        using var replay = Rig.Make(new MemoryNetwork().Listen);
        if (live is null || replay is null)
        {
            return;
        }
        var tape = new SessionTape([]);
        live.Host.Tape = tape;
        using var guest = new NetGuest(network.Connect(), live.Hello("Bo", "bo"));
        live.Welcome(guest);
        live.Turn(guest, Rig.Idle());
        var bytes = version == 7 ? WithVersion(tape.Bytes(), version) : tape.Bytes();
        var result = SessionTape.Replay(bytes, _ => replay.Game, live.Files);
        Assert.Null(result.FirstDifference);
        Assert.Equal(2, replay.Game.Seats.Count);
        foreach (var seat in replay.Game.Seats)
        {
            var town = seat.Town!;
            town.Folder.AdventureBegins(town.RosterBytes());
            town.OpenInn();
            Assert.Equal(version == 7, town.Inn!.RevertOffered);
        }
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(true, false)]
    public void VersionFiveUsesTheSelectedBuildsMemberAnimation(bool recordedV19b, bool replayV19b)
    {
        using var live = Rig.Make(new MemoryNetwork().Listen);
        using var replay = Rig.Make(new MemoryNetwork().Listen);
        if (live is null || replay is null)
        {
            return;
        }
        live.Game.ReplaySessionVersion(5, recordedV19b);
        var tape = new SessionTape([]);
        var input = Rig.Idle() with { FrameNumber = 1, ElapsedMilliseconds = 100 };
        var output = live.Game.Frames([input])[0];
        var member = output.Scene.ObjectSpan[0];
        Assert.Equal(live.Game.World.World.Party.Single(), member.Id.Value);
        Assert.Equal(recordedV19b, member.Frame == 0);
        // A world turn with no screen or town panel has the same hash layout as WWMP 5.
        var expected = FrameHasher.Hash(output);
        var view = FrameHasher.Hash(output with { StateHash = 0 });
        Assert.Equal(expected, FrameHasher.SessionHash(output));
        tape.Frame([input], [output]);
        var party = live.Game.PartyRecords().SelectMany(record => record).ToArray();
        var seed = live.Game.World.RandomSeed;
        var next = input with { FrameNumber = 2 };
        tape.Frame([next], live.Game.Frames([next]));

        var result = SessionTape.Replay(WithVersion(tape.Bytes(), 5), _ => replay.Game, live.Files, replayV19b);
        Assert.Equal(2, result.Lines);
        if (recordedV19b == replayV19b)
        {
            Assert.Equal(0, result.Differences);
            Assert.Null(result.FirstDifference);
            Assert.Null(result.Mismatch);
            return;
        }
        Assert.Equal(2, result.Differences);
        Assert.Equal((0, 0), result.FirstDifference);
        var mismatch = Assert.IsType<ReplayMismatch>(result.Mismatch);
        Assert.Equal(5, mismatch.Version);
        Assert.Equal(expected, mismatch.Expected);
        Assert.NotEqual(expected, mismatch.Actual);
        Assert.Equal(output.StateHash, mismatch.State);
        Assert.NotEqual(view, mismatch.View);
        Assert.Equal(seed, mismatch.WorldSeed);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(party)), mismatch.PartySha256);
    }

    [Fact]
    public void ModernRecordingsRejectTheV19bSceneOptionBeforeLoadingTheGame()
    {
        var tape = new SessionTape([]);
        Assert.Throws<InvalidDataException>(() =>
            SessionTape.Replay(tape.Bytes(), _ => throw new InvalidOperationException(), null!, v19bScenes: true));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnlyV19bRebuildsTheModelListWhenASecondPlayerEnters(bool v19b)
    {
        var network = new MemoryNetwork();
        using var rig = Rig.Make(network.Listen);
        if (rig is null)
        {
            return;
        }
        rig.Game.ReplaySessionVersion(5, v19b);
        var before = rig.Game.ModelNames;
        using var guest = new NetGuest(network.Connect(), rig.Hello("Bo", "bo"));
        var town = rig.Welcome(guest)!.Town!;
        Assert.True(town.HubWithMembers(1));
        town.SpeechOff = true;
        rig.Turn(guest, Rig.Idle());
        rig.ThroughGate(guest);
        Assert.Equal(2, rig.Game.World.World.Party.Count);
        Assert.Equal(!v19b, ReferenceEquals(before, rig.Game.ModelNames));
    }

    // These versions share the same frame layout. Only the header changes in these synthetic recordings.
    private static byte[] WithVersion(byte[] tape, int version)
    {
        using var input = new BrotliStream(new MemoryStream(tape), CompressionMode.Decompress);
        using var body = new MemoryStream();
        input.CopyTo(body);
        var bytes = body.ToArray();
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan("WWMP".Length), version);
        using var output = new MemoryStream();
        using (var stream = new BrotliStream(output, CompressionLevel.Fastest, leaveOpen: true))
        {
            stream.Write(bytes);
        }
        return output.ToArray();
    }
}
