using WW.Core.Frame;
using WW.Core.Items;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Tests;
using static WW.Net.Tests.Rig;

namespace WW.Net.Tests;

// A trade must survive either player's trip to the graveyard while the other plays on.
public sealed partial class CombatTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FallingWhileHoldingGoldCancelsTheGiftAndStartsTheRescueClock(bool hostDies)
    {
        if (Join() is not (var rig, var guest, var visitor))
        {
            return;
        }
        var host = rig.Game.Seats[0];
        var fallen = hostDies ? host : visitor;
        var survivor = hostDies ? visitor : host;
        var world = rig.Game.World;
        var member = fallen.Front!.Steered;
        var giver = world.Inventory.Members[member]!;
        var receiver = world.Inventory.Members[survivor.Front!.Steered]!;
        BuildingTests.SetGold(giver, 731);
        BuildingTests.SetGold(receiver, 93);
        var page = OpenPack(rig, guest, fallen);
        page = TurnAs(rig, guest, fallen, FieldClick(page, SheetCommand.PackCell, 0));
        Assert.Equal(0, Inventory.GoldIn(giver));
        var click = FieldClick(page, SheetCommand.Member, world.World.Party.IndexOf(survivor.Front.Steered));
        world.Fight.Damage.Hurt(member, 30000, -1, -1, -1);
        Assert.Equal(ScreenKind.None, TurnAs(rig, guest, fallen, click).Kind);
        Assert.Equal(PartyWipe.StartMs - (int)click.ElapsedMilliseconds, fallen.Front.Wipe.GraveTime);
        Assert.Equal(731, Inventory.GoldIn(giver));
        Assert.Equal(93, Inventory.GoldIn(receiver));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void TheGraveyardKeepsBothSidesOfATrade(bool hostDies, bool giverDies)
    {
        if (Join() is not (var rig, var guest, var visitor))
        {
            return;
        }
        var host = rig.Game.Seats[0];
        var fallen = hostDies ? host : visitor;
        var survivor = hostDies ? visitor : host;
        var giver = giverDies ? fallen : survivor;
        var receiver = giverDies ? survivor : fallen;
        var world = rig.Game.World;
        var town = fallen.Town!;
        var owner = world.Inventory.Members[fallen.Front!.Steered]!;
        var other = world.Inventory.Members[survivor.Front!.Steered]!;
        BuildingTests.SetGold(owner, 731);
        BuildingTests.SetGold(other, 93);

        // A pre-session archive still contains the original balance.
        town.RecordOutOnAdventure([town.Roster.RecordOf(owner)]);
        town.Folder.AdventureBegins(town.RosterBytes());
        var files = rig.Game.Folder.Files;
        var inventory = OpenPack(rig, guest, giver);
        var held = TurnAs(rig, guest, giver, FieldClick(inventory, SheetCommand.PackCell, 0));
        var row = world.World.Party.IndexOf(receiver.Front!.Steered);
        var empty = TurnAs(rig, guest, giver, FieldClick(held, SheetCommand.Member, row));
        TurnAs(rig, guest, giver, FieldClick(empty, SheetCommand.Exit, 1));
        for (var i = 0; i < 20 && giver.LastFrame.Screen.Kind == ScreenKind.MemberSheet; i++)
        {
            Step(rig, guest);
        }
        Assert.Equal(giverDies ? 0 : 824, Inventory.GoldIn(owner));

        var ok = DieAndWaitForWarning(rig, guest, fallen);
        TurnAs(rig, guest, fallen, ok);
        for (var i = 0; i < 30 && !fallen.InTown; i++)
        {
            Step(rig, guest);
        }
        Assert.NotNull(town.Graves);
        var dead = town.Roster.Read(owner.RosterSlot);
        Assert.Equal(TempleRites.Dead, dead.Petrified);
        Assert.Equal(giverDies ? 0 : 824, Inventory.GoldIn(dead));
        Assert.Equal(824, Inventory.GoldIn(other) + Inventory.GoldIn(dead));
        Assert.Same(files, rig.Game.Folder.Files);
        Assert.Equal(survivor.Front.Steered, Assert.Single(world.World.Party));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnExistingArchiveCannotRewindASession(bool asHost)
    {
        if (Join() is not (var rig, _, var guest))
        {
            return;
        }
        var town = (asHost ? rig.Game.Seats[0] : guest).Town!;
        town.Folder.AdventureBegins(town.RosterBytes());
        var files = town.Folder.Files;
        town.OpenInn();
        Assert.False(town.Inn!.RevertOffered);
        town.Revert();
        Assert.Same(files, town.Folder.Files);
    }
}
