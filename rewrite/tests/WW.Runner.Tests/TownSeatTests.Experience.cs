using WW.Content.Saves;
using WW.Core.Composition;
using WW.Core.Creatures;
using WW.Runner.Walk;
using static WW.Runner.Tests.SeatsTests;

namespace WW.Runner.Tests;

public sealed partial class TownSeatTests
{
    internal static int LivingMonster(WalkWorld world) =>
        Enumerable.Range(CreatureTable.PartySlots, world.Creatures.Count - CreatureTable.PartySlots)
            .First(s => world.Creatures[s] is { InUse: not 0, DeathState: 0, Mind: null, Species: 0, Type: not null, HitPoints: > 2 });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyPlayersStillInThePartyKeepTheirAssistOnAnotherLevel(bool replace)
    {
        if (GuestOutsideFirst() is not { } game)
        {
            return;
        }
        var guest = game.Seats[1];
        ThroughGate(game, game.Seats[0]);
        var helper = guest.Front!.Steered;
        var killer = game.Seats[0].Front!.Steered;
        var before = game.World;
        var enemy = LivingMonster(before);
        before.Fight.Damage.Hurt(enemy, 1, helper, -1, -1);
        Assert.NotEqual(0, before.Creatures[enemy].Damagers & (1 << helper));
        game.ShowsLoading = true;
        game.AskSegment(1, 1, 21, 1);
        Step(game, Idle(0), Idle(0));
        before.Events!.SetTarget(enemy, helper, 1);
        before.Creatures[enemy].LockedTarget = helper;
        Step(game, Idle(0), Idle(0));
        Assert.Equal(1, game.World.Events!.World.States.Spoke);
        if (replace)
        {
            game.Drop(guest, "Bo");
            Assert.Equal(1, game.World.InteriorOf(killer));
            var newcomer = game.AddSeat(GuestTown()!);
            ThroughGate(game, newcomer);
            Assert.Equal(helper, newcomer.Front!.Steered);
        }
        game.World.Events.DeedState.Segment = CryptExit;
        Step(game, [.. game.Seats.Select(_ => Idle(0))]);
        Step(game, [.. game.Seats.Select(_ => Idle(0))]);
        var back = game.World;
        Assert.Equal(0, back.Events!.World.States.Spoke);
        var pc = back.Inventory.Members[helper]!;
        var assists = pc.Assists;
        Array.Clear(pc.TraitWords);
        Array.Clear(back.Inventory.Members[killer]!.TraitWords);
        back.Creatures[enemy].ExperienceValue = 401;
        back.Fight.Damage.Hurt(enemy, 30000, killer, -1, -1);
        Assert.Equal(replace ? 0 : 200, back.Fight.Book.ExperienceOwed[helper]);
        Assert.Equal(replace ? 401 : 200, back.Fight.Book.ExperienceOwed[killer]);
        Assert.Equal(assists + (replace ? 0 : 1), pc.Assists);
        var saved = SegmentReader.Parse(game.Folder.Segment(0)!).Creatures.Single(c => c.Slot == enemy);
        Assert.Equal(CreatureTable.NoTarget, saved.Target);
        Assert.Equal(CreatureTable.NoTarget, saved.LockedTarget);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheCryptLeverTakesTheSurvivorAndFallenPlayerThroughTheExit(bool hostDies)
    {
        if (GuestOutsideFirst() is not { } game)
        {
            return;
        }
        ThroughGate(game, game.Seats[0]);
        var living = game.Seats[hostDies ? 1 : 0].Front!.Steered;
        var fallen = game.Seats[hostDies ? 0 : 1].Front!.Steered;
        var doorway = SegmentChangeTests.ExitRoom;
        game.ShowsLoading = true;
        game.AskSegment(1, 1, 21, 1);
        Step(game, Idle(0), Idle(0));
        // One player is at the door, the other is still outdoors when the host loads the crypt.
        PlaceMember(game, living, doorway);
        Assert.Equal(0, game.World.InteriorOf(living));
        Assert.NotEqual(0, game.World.InteriorOf(fallen));
        Step(game, Idle(0), Idle(0));
        var crypt = game.World;
        Assert.Equal(1, crypt.Events!.World.States.Spoke);
        Assert.Equal(doorway, At(game, living));
        Assert.Equal(1, crypt.InteriorOf(fallen));
        Assert.NotEqual(doorway, At(game, fallen));
        // Put both inside the real exit bound. The script requires the entire party there.
        PlaceMember(game, fallen, doorway with { X = doorway.X + 1800 });
        const int lever = 93;
        crypt.Events.World.States[lever] = 1;
        for (var i = 0; i < 100; i++)
            Step(game, Idle(0), Idle(0));
        Assert.Same(crypt, game.World);
        crypt.Fight.Damage.Hurt(fallen, 30000, -1, -1, -1);
        crypt.Events.World.States[lever] = 0;
        for (var i = 0; i < 150 && game.World == crypt; i++)
            Step(game, Idle(0), Idle(0));
        var back = game.World;
        Assert.Equal(0, back.Events!.World.States.Spoke);
        Assert.Equal(0, back.InteriorOf(living));
        Assert.Equal(0, back.InteriorOf(fallen));
        Assert.Equal(DeathStates.Dead, back.Creatures[fallen].DeathState);
        Assert.Equal(DeathStates.Alive, back.Creatures[living].DeathState);
        back.Deeds.Lines!.Resurrect(fallen, 5);
        Step(game, Idle(0), Idle(0));
        Assert.Equal(DeathStates.Alive, back.Creatures[fallen].DeathState);
        Assert.Equal(2, back.World.Party.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALastMomentKillPaysLivingContributorsOnceAtTheLevelCheckpoint(bool helperDies)
    {
        if (GuestOutsideFirst() is not { } game)
        {
            return;
        }
        var guest = game.Seats[1];
        ThroughGate(game, game.Seats[0]);
        var bystander = game.AddSeat(GuestTown()!);
        ThroughGate(game, bystander);
        var world = game.World;
        var helper = guest.Front!.Steered;
        var host = game.Seats[0].Front!.Steered;
        var other = bystander.Front!.Steered;
        var enemy = LivingMonster(world);
        game.ShowsLoading = true;
        game.AskSegment(1, 1, 21, 1);
        Step(game, Idle(0), Idle(0), Idle(0));
        var initial = world.World.Party.ToDictionary(m => m, m => world.Inventory.Members[m]!.Experience);
        foreach (var m in world.World.Party)
            Array.Clear(world.Inventory.Members[m]!.TraitWords);
        world.Creatures[enemy].ExperienceValue = 401;
        world.Fight.Damage.Hurt(enemy, 1, helper, -1, -1);
        if (helperDies)
            world.Fight.Damage.Hurt(helper, 30000, -1, -1, -1);
        world.Fight.Damage.Hurt(enemy, 30000, host, -1, -1);
        Assert.Equal(helperDies ? 0 : 200, world.Fight.Book.ExperienceOwed[helper]);
        Step(game, Idle(0), Idle(0), Idle(0));
        var after = game.World;
        Assert.NotSame(world, after);
        var saved = after.Inventory.Members[helper]!;
        var earned = initial[helper] + (helperDies ? 0 : 200);
        Assert.Equal(earned, guest.Town!.Roster.Read(saved.RosterSlot).Experience);
        Assert.All(after.Fight.Book.ExperienceOwed, amount => Assert.Equal(0, amount));
        Step(game, Idle(0), Idle(0), Idle(0));
        Assert.Equal(earned, saved.Experience);
        Assert.Equal(initial[host] + (helperDies ? 401 : 200), after.Inventory.Members[host]!.Experience);
        Assert.Equal(initial[other], after.Inventory.Members[other]!.Experience);
    }
}
