using WW.Core.Fight;
using WW.Core.Items;
using WW.HostApi;
using WW.Runner.Screens;

namespace WW.Net.Tests;

/// <summary>
/// v18j (play test 6, 1.2.0): a player's left box in the world showed its member's live body, framed to what hangs on it, so an off hand's blade ran out of
/// the arch, across the panel's border to the view's edge. The original's box shows the member's snapshot (PCBox_ draws PCMSnapshot_'s picture, its idle
/// frame from the snapshot's camera) on every machine, as the host's own window already did. A player's frame in the world now carries that snapshot,
/// dressed, for the world and for its screens. Needs the game copy, the fixtures and the creation tour's roster.
/// </summary>
// new: no original counterpart; a test of NetHost's world frames
public sealed class PlayerFigureTests
{
    private const short LongSword = 24, Wakizashi = 455;
    private const int HeldPlace = 13;

    [Trait("Speed", "Slow")]
    [Fact]
    public void APlayersWorldFrameShowsItsMembersSnapshotWithItsOffHandsBlade()
    {
        var network = new MemoryNetwork();
        using var rig = Rig.Make(network.Listen);
        if (rig is null)
        {
            return;
        }
        using var guest = new NetGuest(network.Connect(), rig.Hello("Gwen", "gwen"));
        var seat = rig.Welcome(guest)!;
        Assert.True(seat.Town!.HubWithMembers(1));
        seat.Town.SpeechOff = true;
        rig.Turn(guest, Rig.Idle());
        rig.ThroughGate(guest);

        // the player's member holds a long sword and, in its other hand, a wakizashi (a side weapon: it hangs at the held place, 13)
        var world = rig.Game.World;
        var member = world.Inventory.Members[seat.Front!.Steered]!;
        (member.Items[Equipment.WornWeapon].Id, member.Items[Equipment.WornWeapon].Flags) = (LongSword, InventoryItem.Equipped);
        (member.Items[Equipment.WornOther].Id, member.Items[Equipment.WornOther].Flags) = (Wakizashi, InventoryItem.Equipped);
        member.Ready[Equipment.ReadyHand] = Equipment.WornWeapon;
        rig.Turn(guest, Rig.Idle());

        var expected = new ScreenModels(rig.Files).Snapshot(member, world.Inventory.Kinds, rig.Game.Rules);
        Assert.NotNull(expected);
        foreach (var models in new[] { guest.Latest!.Overlay.Values.Models, guest.Latest.Values.Models })
        {
            Assert.True(models.TryGetValue(ScreenModels.Body, out var body), "the player's left box has no snapshot: its live body is drawn");
            Assert.Equal(expected.Model, body.Model);
            Assert.Equal(expected.Frame, body.Frame);
            Assert.Equal(expected.Eye, body.Eye);
            Assert.Equal(expected.Hung, body.Hung);
            Assert.Contains(body.Hung, h => h.Place == HeldPlace && h.Model.EndsWith("katana2-med.MDL", StringComparison.OrdinalIgnoreCase));
        }
    }
}
