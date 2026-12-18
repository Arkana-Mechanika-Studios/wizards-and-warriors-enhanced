using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;
using static WW.Runner.Tests.SeatsTests;

namespace WW.Runner.Tests;

// new: no original counterpart; round R6's tests of the town per seat: a give to a member whose player left, D24's roster at a level change, where a seat is
public sealed partial class TownSeatTests
{
    private const uint MemberTag = 0x20000000;
    private const int GiveMode = 31;

    /// <summary>
    /// A give from the host's member to the guest's, whose player leaves the world before it lands (its quit to its town, or its drop): the guest's member is
    /// out of the world, the give finds no receiver and the host's member keeps its item; nothing reaches the guest's town.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AGiveToAMemberWhosePlayerLeftGivesNothing(bool dropped)
    {
        if (HostWithOneMember() is not { } game || GuestTown() is not { } town)
        {
            return;
        }
        var seat = game.AddSeat(town);
        ThroughGate(game, seat);
        var (world, host, guest) = (game.World, game.World.World.Party[0], game.World.World.Party[1]);
        var pc = world.Inventory.Members[host]!;
        var slot = Enumerable.Range(1, pc.Items.Length - 1).FirstOrDefault(s => pc.Items[s].Id is > 0 and not Core.Items.Inventory.GoldKind, -1);
        Assert.True(slot > 0, "the host's member carries no item");
        var kind = pc.Items[slot].Id;
        var record = town.Roster.Read(world.Inventory.Members[guest]!.RosterSlot);
        var had = record.Items.Count(i => i.Id == kind);
        world.AtFront(game.Seats[0].Front!, () =>
        {
            world.Controls.Modes[host] = GiveMode;
            world.Controls.Data[host] = slot;
            world.Clicks!.Click(host, MemberTag | (uint)guest, 0);
        });
        if (dropped)
        {
            game.Drop(seat, "Bo");
        }
        else
        {
            seat.Interface!.Option(guest, SystemOptions.Quit);
        }
        Assert.True(seat.InTown);
        for (var i = 0; i < 90; i++)
        {
            Step(game, Idle(0), Idle(0));
        }
        Assert.Equal(kind, pc.Items[slot].Id);
        Assert.DoesNotContain(guest, game.World.World.Party);
        Assert.Equal(had, town.Roster.Read(record.RosterSlot).Items.Count(i => i.Id == kind));
    }

    /// <summary>
    /// D24 (R6): a level change writes each player's member in the world to its own town's roster as it stands (out on adventure), so the roster the host
    /// sends back holds what it gained in the level just left; the host's own member is single play's (not written); a player in its town is untouched.
    /// </summary>
    [Fact]
    public void ALevelChangeWritesEachPlayersMemberToItsRoster()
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
        // the crypt's party at its exit (as ALevelChangeMovesThePlayersInTheWorldAndLeavesTheOneInTown), one member fewer: room for the guest's
        var start = LevelLoader.LoadSave(File.ReadAllBytes(path), new FolderGameFiles(folder));
        var kept = start.Game.PartySlots.Where(s => s == start.Game.Steered).Concat(start.Game.PartySlots.Where(s => s != start.Game.Steered).SkipLast(1)).ToArray();
        start = start with { Game = start.Game with { PartySlots = kept, Members = [.. start.Game.Members.Select(m => m with { Position = SegmentChangeTests.ExitRoom })] } };
        var game = new WalkGame(start);
        var seat = game.AddSeat(town);
        Step(game, Idle(0), Idle(0));
        ThroughGate(game, seat);
        var guest = seat.Members!.Single();
        var member = game.World.Inventory.Members[guest]!;
        member.Experience += 777;
        var expected = member.Experience;
        Assert.NotEqual(expected, town.Roster.Read(member.RosterSlot).Experience);
        var before = game.World;
        before.Events!.DeedState.Segment = CryptExit;
        Step(game, Idle(0), Idle(0));
        Assert.NotSame(before, game.World);
        Assert.Equal(expected, town.Roster.Read(member.RosterSlot).Experience);
        Assert.Equal(Core.Screens.Inn.OutOnAdventure, town.Roster.Values[member.RosterSlot]);
        Assert.Equal(SeatPlace.World, game.Whereabouts(seat).Place);
    }

    /// <summary>Where each player is, as the host's player list shows it: the world, its town (with its chosen character), away once dropped.</summary>
    [Fact]
    public void ASeatsWhereaboutsFollowItsPlayer()
    {
        if (HostWithOneMember() is not { } game || GuestTown() is not { } town)
        {
            return;
        }
        var seat = game.AddSeat(town);
        var name = town.Party.Records[town.Party.Order[0]]!.NameText;
        Assert.Equal((SeatPlace.Town, name), game.Whereabouts(seat));
        Assert.Equal(SeatPlace.World, game.Whereabouts(game.Seats[0]).Place);
        ThroughGate(game, seat);
        Assert.Equal((SeatPlace.World, name), game.Whereabouts(seat));
        game.Drop(seat, "Bo");
        Assert.Equal(SeatPlace.Away, game.Whereabouts(seat).Place);
        game.Rejoin(seat);
        Assert.Equal((SeatPlace.Town, name), game.Whereabouts(seat));
    }
}
