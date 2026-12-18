using WW.Content.Saves;
using WW.Core.Events;
using WW.Core.RuleSets;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Screens;
using WW.Runner.Tests;

namespace WW.Net.Tests;

public sealed partial class MenusFlowTests
{
    private const int PatientXp = 7381, InitialGold = 20000, ShopRow = 4;

    [Fact]
    public void CampaignPersistentGraveTempleBillAndShopSurviveTwoRestarts() =>
        AcrossRestarts("temple", RulePreset.Fixed, VisitTemple);

    private static void VisitTemple(CampaignGroup group, Rig rig, NetGuest guest, int pass)
    {
        var host = rig.Game.Seats[0].Town!;
        var town = rig.Game.Seats[1].Town!;
        town.SpeechOff = true;
        if (pass == 0)
        {
            BuryGuest(rig, guest);
            Assert.Equal(2, rig.Host.Offer!.Generation);
            return;
        }

        Assert.True(rig.Game.WorldSetAside);
        Assert.Equal(0x11u, host.Party.Guild.Unique);
        Assert.Equal(0x42u, town.Party.Guild.Unique);
        var slots = RosterRules.Listed(town.Roster);
        var slot = Assert.Single(slots, s => town.Roster.Read(s).Experience == PatientXp);
        var patient = town.Roster.Read(slot);
        // Keep a separate receipt for the next process. No expected values come
        // from the checkpoint whose balance and purchases we are verifying.
        var receipt = group.Folder("receipt.test");
        if (pass == 1)
        {
            Assert.Empty(town.Party.Members);
            Assert.Equal(TempleRites.Dead, patient.Petrified);
            Assert.Equal(0, patient.HitPoints);
            var other = slots.First(s => s != slot && town.Roster.Read(s).Petrified == 0);
            rig.SelectAtInn(guest, other);
            // The first inn exit plays Gareth's greeting over the hub. Finish
            // that conversation before entering the temple or asking to save.
            Assert.NotNull(town.Guide);
            Assert.False(rig.Game.Seats[1].ReadyForCampaignSave);
            rig.Turn(guest, Rig.Idle() with { Typed = TypedKeys.Of("\u001b") });
            Assert.Null(town.Guide);
            PayAndShop(rig, guest, town, slot);
            Assert.True(rig.Game.Seats[1].ReadyForCampaignSave);
            var payer = Assert.Single(town.Party.Members);
            File.WriteAllBytes(receipt, town.Roster.RecordOf(payer));
            Assert.Equal(3, group.Save(rig.Host).Generation);
            return;
        }

        Assert.Equal(0, patient.Petrified);
        Assert.True(patient.HitPoints > 0);
        var expected = MemberRecordBytes.Read(File.ReadAllBytes(receipt));
        var active = Assert.Single(town.Party.Members);
        Assert.Equal(expected.RosterSlot, active.RosterSlot);
        Assert.Equal(expected.Gold, active.Gold);
        Assert.Equal(expected.Gold, town.Roster.Read(expected.RosterSlot).Gold);
        Assert.Equal(expected.Items.Select(i => (i.Id, i.Charges)), active.Items.Select(i => (i.Id, i.Charges)));
        town.OpenBuilding(GameStage.PawnShop);
        var reopened = Assert.IsType<GuildShop>(town.Building!.Rules);
        Assert.Equal(8, reopened.Stock.Ids[ShopRow]);
        Assert.Equal(6, reopened.Stock.Counts[ShopRow]);
        town.Building.Leave();
        rig.Turn(guest, Rig.Idle());
        rig.SelectAtInn(guest, slot);
        rig.ThroughGate(guest);
        var raised = Traveller(rig.Game, rig.Game.Seats[1]);
        Assert.Equal(PatientXp, raised.Experience);
        // The live body owns HP outside town.
        var body = rig.Game.World.Creatures[rig.Game.Seats[1].Front!.Steered];
        Assert.Equal(patient.HitPoints, body.HitPoints);
        Assert.Equal(0, body.DeathState);
    }

    private static void BuryGuest(Rig rig, NetGuest guest)
    {
        var game = rig.Game;
        var seat = game.Seats[1];
        var town = seat.Town!;
        Traveller(game, seat).Experience = PatientXp;
        var ok = CombatTests.DieAndWaitForWarning(rig, guest, seat);
        rig.Turn(guest, ok);
        for (var n = 0; n < 30 && !seat.InTown; n++) rig.Turn(guest, Rig.Idle());
        Assert.Equal(ScreenKind.Graveyard, rig.Turn(guest, Rig.Idle()).Screen.Kind);
        rig.Turn(guest, Rig.Idle(Graveyard.ExitX + 5, Graveyard.ExitY + 5, PointerButtons.LeftPressed | PointerButtons.LeftHeld));
        for (var n = 0; n < 30 && town.Graves is not null; n++) rig.Turn(guest, Rig.Idle());
        Assert.Equal(ScreenKind.TownHub, rig.Turn(guest, Rig.Idle()).Screen.Kind);
        game.Seats[0].Town!.Party.Guild.Unique = 0x11;
        town.Party.Guild.Unique = 0x42;
        var deed = game.World.Events!.DeedState;
        (deed.TownNumber, deed.GameState) = (0, EventDeedState.LeaveLevelState);
        rig.Turn(guest, Rig.Idle());
        rig.Turn(guest, Rig.Idle());
        Assert.True(game.WorldSetAside);
    }

    private static void PayAndShop(Rig rig, NetGuest guest, TownGame town, int slot)
    {
        var payer = Assert.Single(town.Party.Members);
        BuildingTests.SetGold(payer, InitialGold);
        town.OpenBuilding(GameStage.Temple);
        var frame = rig.Press(guest, rig.Quiet(guest), "Ball", 0);
        var cost = Assert.IsType<RitesScreen>(town.Building!.Rules).Prices[slot];
        Assert.InRange(cost, 1, InitialGold);
        frame = rig.Press(guest, frame, "Patient", slot);
        Assert.Equal(InitialGold - cost, payer.Gold);
        Assert.True(town.Roster.Read(slot).HitPoints > 0);
        rig.Press(guest, frame, "Ball", 7);
        town.Building!.Leave();
        rig.Turn(guest, Rig.Idle());

        town.OpenBuilding(GameStage.PawnShop);
        var shop = Assert.IsType<GuildShop>(town.Building!.Rules);
        // Stock a potion that the second character can use regardless of class.
        shop.Stock.Ids[ShopRow] = 8;
        shop.Stock.Counts[ShopRow] = 7;
        var list = rig.Press(guest, rig.Quiet(guest), "Ball", 0);
        var kind = shop.Stock.Ids[ShopRow];
        var before = payer.Items.Count(i => i.Id == kind);
        var bought = rig.Press(guest, list, "Item", ShopRow);
        Assert.Equal(6, shop.Stock.Counts[ShopRow]);
        Assert.Equal(before + 1, payer.Items.Count(i => i.Id == kind));
        Assert.True(payer.Gold < InitialGold - cost);
        rig.Press(guest, bought, "Ball", 5);
        town.Building!.Leave();
        Assert.Equal(ScreenKind.TownHub, rig.Turn(guest, Rig.Idle()).Screen.Kind);
    }
}
