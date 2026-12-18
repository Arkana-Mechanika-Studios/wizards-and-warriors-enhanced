using WW.Core.Fight;
using WW.Core.Frame;
using WW.HostApi;
using WW.Runner;
using WW.Runner.Assets;
using WW.Runner.Tests;
using WW.Runner.Walk;
using static WW.Net.Tests.Rig;

namespace WW.Net.Tests;

// new: drive a joined character through a spellbook cast, a fall and a return to play.
public sealed partial class CombatTests
{
    [Fact]
    public void TheHostSeesTheGuestCastFallAndStandAgain()
    {
        var network = new MemoryNetwork();
        if (_session.Join(Rig.Make(network.Listen), network.Connect, (rig, hello) =>
            CasterRoster(rig, hello with { Roster = PartyMotionTests.HumanFemale(rig, hello) }, [SpellEffect.Heal]))
            is not (var rig, var guest, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var host = rig.Game.Seats[0];
        var target = host.Front!.Steered;
        var actor = seat.Front!.Steered;
        var assets = SceneAssets.ForMultiplayer(rig.Files);
        var row = OpenSpellPage(rig, guest, seat, SpellEffect.Heal, out var page, fromInventory: true);
        ChooseSpell(rig, guest, seat, page, row, hover: true);
        world.Fight.Damage.Hurt(target, world.Creatures[target].HitPoints / 2, -1, -1, -1);
        var portrait = InterfaceClicks.Portrait(0, WalkScript.FrameMs, world.World.Party.IndexOf(target));
        TurnAs(rig, guest, seat, portrait with { SafeModeOverride = true });

        int NextFrame()
        {
            var output = Step(rig, guest);
            var scene = host.LastFrame.Scene;
            var member = scene.ObjectSpan.ToArray().Single(o => o.Kind == SceneObjectKind.Creature && o.Id.Value == actor);
            var name = rig.Game.ModelNames[member.ModelId];
            Assert.StartsWith("models/pc/hf.mdl", name, StringComparison.OrdinalIgnoreCase);
            if (member.Frame is >= 556 and <= 636 or >= 187 and <= 216)
            {
                Assert.NotNull(assets.MemberMotion(member, scene.PartyCount, rig.Game.ModelNames));
                Assert.Equal(member.Frame, assets.GeometryFrame(name, member.Frame, member: true));
            }
            Assert.Equal(FrameHasher.Hash(seat.LastFrame), FrameHasher.Hash(output));
            return member.Frame;
        }

        var cast = Enumerable.Range(0, 80).Select(_ => NextFrame()).Distinct().ToArray();
        Assert.True(cast.Count(f => f is >= 556 and <= 636) > 2, $"Cast frames: {string.Join(", ", cast)}");
        world.Fight.Damage.Hurt(actor, 30000, -1, -1, -1);
        var death = Enumerable.Range(0, 100).Select(_ => NextFrame()).Distinct().ToArray();
        Assert.True(death.Count(f => f is >= 187 and <= 215) > 2, $"Death frames: {string.Join(", ", death)}");
        Assert.Contains(216, death);
        world.Deeds.Lines!.Resurrect(actor, 5);
        var alive = Enumerable.Range(0, 30).Select(_ => NextFrame()).Last();
        Assert.True(world.Creatures[actor].HitPoints > 0);
        Assert.False(alive is >= 187 and <= 216);
    }
}
