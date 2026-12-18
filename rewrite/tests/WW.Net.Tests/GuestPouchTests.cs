using WW.Content.Saves;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.RuleSets;
using WW.Core.Screens;
using WW.Runner.Screens;

namespace WW.Net.Tests;

public sealed class GuestPouchTests
{
    private const short Pouch = 95, Potion = 8;
    private const int Slot = 9;

    public enum Departure { Leave, Kick, Shutdown, Disconnect }

    [Theory]
    [InlineData(Departure.Leave)]
    [InlineData(Departure.Kick)]
    [InlineData(Departure.Shutdown)]
    [InlineData(Departure.Disconnect)]
    public void ATownCheckpointIncludesThePotionOnThePointer(Departure exit)
    {
        var network = new MemoryNetwork();
        using var rig = Rig.Make(network.Listen, rules: GameRules.Fixed);
        if (rig is null)
        {
            return;
        }
        var hello = rig.Hello("Bo", "bo");
        using var guest = new NetGuest(network.Connect(), hello);
        var seat = rig.Welcome(guest)!;
        rig.ChooseAtInn(guest);
        var town = seat.Town!;
        var member = town.Party.Members.Single();
        var shared = rig.Game.Folder.Extras.Pouches;
        var pouch = member.Items[Slot];
        pouch.Id = Pouch;
        shared.Open(pouch).Add(PotionAt(84));
        TownReturn.SaveLocalParty(town.Roster, town.Party);
        town.SteeredSheet();
        var page = rig.Turn(guest, Rig.Idle()).Screen;
        rig.Turn(guest, Rig.FieldClick(page, SheetCommand.PackCell, Slot));
        var opened = rig.Turn(guest, Rig.Idle()).Screen;
        rig.Turn(guest, Rig.FieldClick(opened, SheetCommand.PouchCell, 0));
        Assert.Empty(shared.Of(pouch));
        Assert.Equal(Potion, Assert.IsType<InventoryBook>(town.Sheet!.Sheet.Current).Held.Id);

        byte[]? saved = null, contents = null;
        void Capture(NetGuest player)
        {
            player.FilesReturned = files => contents = files.GetValueOrDefault(TownGame.PouchFile) ?? contents;
            player.RosterReturned = bytes => saved = bytes;
        }
        Capture(guest);
        if (exit == Departure.Disconnect)
        {
            guest.Dispose();
            rig.Host.Poll();
            using var back = new NetGuest(network.Connect(), hello);
            Capture(back);
            Assert.Same(seat, rig.Welcome(back));
            rig.Turn(back, Rig.Idle());
        }
        else
        {
            switch (exit)
            {
                case Departure.Leave:
                    guest.RequestLeave();
                    rig.HostTurn();
                    break;
                case Departure.Kick:
                    rig.Host.Kick(seat.Number, "", false);
                    rig.HostTurn();
                    break;
                case Departure.Shutdown:
                    Assert.True(rig.Host.BeginShutdown());
                    break;
            }
            guest.Poll();
        }
        var returned = new RosterFile(Assert.IsType<byte[]>(saved)).Read(member.RosterSlot);
        var owned = ExtrasRecord.Read(Assert.IsType<byte[]>(contents)).Pouches;
        Assert.Equal(84, Assert.Single(owned.Of(returned.Items[Slot])).Item.Condition);
        Assert.DoesNotContain(returned.Items, i => i.Id == Potion && i.Condition == 84);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheSamePouchNumberInTwoAdventuresNeverSharesItems(bool bringsContents)
    {
        UdpEndpoint? hostEndpoint = null;
        using var rig = Rig.Make(() => hostEndpoint = UdpEndpoint.Listen(0), rules: GameRules.Fixed);
        if (rig is null)
        {
            return;
        }
        var world = rig.Game.World;
        var shared = world.Inventory.Inventory.Pouches!;
        var host = world.Inventory.Members[rig.Game.Seats[0].Front!.Steered]!;
        var original = host.Items[Slot];
        original.Id = Pouch;
        shared.Open(original).Add(PotionAt(21));
        var hello = rig.Hello("Bo", "bo");
        var roster = new RosterFile(hello.Roster);
        var index = Array.FindIndex(roster.Places, p => p > 0);
        var pc = roster.Read(index);
        var extras = new GameExtras();
        pc.Items[Slot].Id = Pouch;
        extras.Pouches.Open(pc.Items[Slot]).Add(PotionAt(56));
        Assert.Equal(original.PouchKey, pc.Items[Slot].PouchKey);
        roster.WriteRecord(index, pc);
        var data = bringsContents ? ExtrasRecord.Write(extras) : null;
        hello = hello with { Roster = roster.Bytes(), TownFiles = TownGame.StartingPlayerFiles(rig.Files, pouches: data) };
        byte[]? saved = null;
        byte[]? contents = null;
        using var guest = new NetGuest(UdpEndpoint.Connect("127.0.0.1", hostEndpoint!.Port), hello)
        {
            FilesReturned = files => contents = files.GetValueOrDefault(TownGame.PouchFile) ?? contents,
            RosterReturned = bytes => saved = bytes,
        };
        var seat = rig.WelcomeInWorld(guest);
        var pack = world.Inventory.Members[seat.Front!.Steered]!;
        var pouch = pack.Items[Slot];
        Assert.Equal(Pouch, pouch.Id);
        Assert.NotEqual(original.PouchKey, pouch.PouchKey);
        if (bringsContents)
        {
            Assert.Equal(56, Assert.Single(shared.Of(pouch)).Item.Condition);
        }
        else
        {
            Assert.Empty(shared.Of(pouch));
        }
        shared.Open(pouch).Add(new PouchItem(4, PotionAt(84).Item));
        if (!bringsContents)
        {
            // Removing the last item releases the key. Leaving with it under the pointer must refill the pouch before the checkpoint.
            var page = Rig.OpenPack(rig, guest, seat);
            Rig.TurnAs(rig, guest, seat, Rig.FieldClick(page, SheetCommand.PackCell, Slot));
            var opened = Rig.TurnAs(rig, guest, seat, Rig.Idle());
            Rig.TurnAs(rig, guest, seat, Rig.FieldClick(opened, SheetCommand.PouchCell, 4));
            Assert.Empty(shared.Of(pouch));
        }
        guest.RequestLeave();
        Rig.Until(() =>
        {
            rig.HostTurn();
            guest.Poll();
            return guest.FinalRosterReceived;
        });
        Assert.True(guest.FinalRosterReceived);

        var returned = new RosterFile(saved!).Read(index).Items[Slot];
        var own = ExtrasRecord.Read(contents!).Pouches;
        Assert.Single(own.ByKey);
        Assert.Equal(bringsContents ? new short[] { 56, 84 } : [84], own.Of(returned).Select(p => p.Item.Condition));
        Assert.Equal(21, Assert.Single(shared.Of(original)).Item.Condition);
    }

    private static PouchItem PotionAt(short condition) => new(0, new InventoryItem { Id = Potion, Charges = 1, Condition = condition });
}
