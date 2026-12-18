using WW.Core.Screens;
using WW.HostApi;

namespace WW.Net.Tests;

/// <summary>
/// v19c (the play test of 2026-12-15): the guest was attacked on the road by creatures it never saw. An encounter's creature of a kind the level had not drawn
/// named its model while the world ran (the scene's list grows in place); the host kept sending the list it first sent, and the guest's own scene named its
/// models in a list of its own, so the guest's frames held model ids its list did not have and its drawing skipped them. Each of the guest's frames now names
/// every model its objects draw, by the ids the host's list gives them. Needs the game copy, the fixtures and the creation tour's roster.
/// </summary>
// new: no original counterpart; a test of NetHost's level lists and WalkScene's names
public sealed class RoadCreatureTests
{
    private const int EncounterFlags = 0x10;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheLevelKeepsItsWaterAndIsSerializedOnceWhenANewModelAppears(bool shopping)
    {
        var network = new MemoryNetwork();
        using var rig = Rig.Make(network.Listen);
        if (rig is null)
        {
            return;
        }
        using var first = new NetGuest(network.Connect(), rig.Hello("Bo", "bo"));
        var other = rig.Welcome(first)!;
        rig.ChooseAtInn(first);
        if (shopping)
        {
            other.Town!.OpenBuilding(GameStage.PawnShop);
        }
        else
        {
            rig.ThroughGate(first);
        }
        using var walker = new NetGuest(network.Connect(), rig.Hello("Gwen", "gwen"));
        var seat = rig.WelcomeInWorld(walker);
        void Turn()
        {
            first.Poll();
            first.TakeArrived();
            first.Send(Rig.Idle());
            rig.Turn(walker, Rig.Idle());
        }
        Turn();
        var before = walker.Latest!.Output().Scene.Water;
        Assert.False(before.TileSpan.IsEmpty);
        var named = rig.Game.ModelNames.Count;
        var world = rig.Game.World;
        var at = world.Creatures[seat.Front!.Steered].Position;
        for (var kind = 1; kind < 120 && rig.Game.ModelNames.Count == named; kind++)
        {
            world.MakeCreature(-1, kind, at with { X = at.X + 300 }, default, -1, EncounterFlags);
            Turn();
        }
        Assert.True(rig.Game.ModelNames.Count > named);
        Assert.Equal(rig.Game.ModelNames, walker.Latest!.ModelNames);
        var after = walker.Latest.Output().Scene.Water;
        Assert.Equal((before.Width, before.Height, before.WaveCount), (after.Width, after.Height, after.WaveCount));
        var frame = rig.Host.SentTo(seat)!;
        Assert.True(frame[NetFrame.Section.Level].Overlaps(rig.Host.SentTo(other)![NetFrame.Section.Level]));
        Turn();
        Assert.True(frame[NetFrame.Section.Level].Overlaps(rig.Host.SentTo(seat)![NetFrame.Section.Level]));
    }

    [Trait("Speed", "Slow")]
    [Fact]
    public void ACreatureMadeOnTheRoadIsNamedInThePlayersFrames()
    {
        var network = new MemoryNetwork();
        using var rig = Rig.Make(network.Listen);
        if (rig is null)
        {
            return;
        }
        var log = new List<string>();
        using var guest = new NetGuest(network.Connect(), rig.Hello("Gwen", "gwen")) { Log = log.Add };
        var seat = rig.Welcome(guest)!;
        Assert.True(seat.Town!.HubWithMembers(1));
        seat.Town.SpeechOff = true;
        rig.Turn(guest, Rig.Idle());
        rig.ThroughGate(guest);
        rig.Turn(guest, Rig.Idle());

        // creatures of kinds the level never drew, made beside the player's member (an encounter on the road)
        var world = rig.Game.World;
        var at = world.Creatures[seat.Front!.Steered].Position;
        var named = rig.Game.ModelNames.Count;
        var made = new List<int>();
        for (var kind = 1; kind < 120 && rig.Game.ModelNames.Count < named + 2; kind++)
        {
            var before = rig.Game.ModelNames.Count;
            if (world.MakeCreature(-1, kind, at with { X = at.X + 300 + (made.Count * 200) }, default, -1, EncounterFlags) is var slot && slot >= 0)
            {
                made.Add(slot);
            }
            rig.Turn(guest, Rig.Idle());
            Assert.True(rig.Game.ModelNames.Count >= before);
        }
        Assert.True(rig.Game.ModelNames.Count > named, "no creature kind named a model the level had not");
        for (var i = 0; i < 3; i++)
        {
            rig.Turn(guest, Rig.Idle());
        }

        var frame = guest.Latest!;
        var names = frame.ModelNames;
        var objects = frame.Output().Scene.ObjectSpan.ToArray();
        Assert.All(objects, o => Assert.True(o.ModelId < names.Count, $"object {o.Id.Value} draws model {o.ModelId}, the frame names {names.Count}"));
        Assert.Equal(rig.Game.ModelNames, names);
        var drawn = objects.Where(o => o.Kind == SceneObjectKind.Creature && o.ModelId >= named).ToArray();
        Assert.NotEmpty(drawn);                                                     // the new creatures drawn by the models they named
        // the same creature drawn by the same model in the host's own view, where it shows there
        var hosts = rig.Game.Seats[0].LastFrame.Scene;
        var hostObjects = hosts.ObjectSpan.ToArray().Concat(hosts.FarObjectSpan.ToArray()).ToArray();
        foreach (var o in drawn)
        {
            if (hostObjects.FirstOrDefault(h => h.Kind == SceneObjectKind.Creature && h.Id == o.Id) is { Kind: SceneObjectKind.Creature } h && h.Id == o.Id)
            {
                Assert.Equal(rig.Game.ModelNames[h.ModelId], names[o.ModelId]);
            }
        }

        // the player's log (v19c: the play test's held nothing of the session): its joining, the world, the creatures it was sent, its member's death
        Assert.Contains(log, l => l.StartsWith("session: joined as Gwen: seat 1", StringComparison.Ordinal));
        Assert.Contains(log, l => l.StartsWith("session: in the world", StringComparison.Ordinal));
        Assert.Contains(log, l => l.Contains("creatures in view", StringComparison.Ordinal));
        Assert.True(log.Count(l => l.Contains("creatures in view", StringComparison.Ordinal)) <= made.Count + 2, string.Join("\n", log));
        rig.Game.World.Fight.Damage.Hurt(seat.Front.Steered, 30000, -1, -1, -1);
        for (var i = 0; i < 200 && !log.Any(l => l.Contains("died", StringComparison.Ordinal)); i++)
        {
            rig.Turn(guest, Rig.Idle());
        }
        Assert.Contains(log, l => l.StartsWith("session: own member ", StringComparison.Ordinal) && l.Contains("died", StringComparison.Ordinal));
    }
}
