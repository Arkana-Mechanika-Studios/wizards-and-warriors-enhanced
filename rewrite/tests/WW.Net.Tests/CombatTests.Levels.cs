using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Frame;
using WW.HostApi;
using static WW.Net.Tests.Rig;

namespace WW.Net.Tests;

public sealed partial class CombatTests
{
    [Fact]
    public void AMonsterLetsGoOfAFallenPlayerAndCanFightTheSurvivor()
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var fallen = seat.Front!.Steered;
        var living = rig.Game.Seats[0].Front!.Steered;
        var enemy = SpawnEnemy(rig, guest, living, fallen);
        var monster = world.Creatures[enemy];
        world.Events!.SetTarget(enemy, fallen, 1);
        monster.LockedTarget = fallen;
        Assert.Equal(fallen, monster.Target);
        world.Fight.Damage.Hurt(fallen, 30000, -1, -1, -1);
        Step(rig, guest);
        Assert.NotEqual(fallen, monster.Target);
        Assert.NotEqual(fallen, monster.LockedTarget);
        world.Events.SetTarget(enemy, fallen, 1);
        Assert.Equal(CreatureTable.NoTarget, monster.Target);
        Assert.Equal(living, world.Events.FindATarget(fallen));
        world.Fight.Damage.Hurt(enemy, 1, living, -1, -1);
        Assert.Equal(living, monster.Target);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ChangingLevelsKeepsTheRemainingRescueTime(bool hostDies)
    {
        if (Join() is not (var rig, var guest, var visitor))
        {
            return;
        }
        var seat = hostDies ? rig.Game.Seats[0] : visitor;
        var world = rig.Game.World;
        var member = seat.Front!.Steered;
        world.Fight.Damage.Hurt(member, 30000, -1, -1, -1);
        for (var i = 0; i < 20; i++)
            Step(rig, guest);
        var time = seat.Front.Wipe.GraveTime;
        Assert.InRange(time, 1, PartyWipe.StartMs - 1);
        rig.Game.AskSegment(1, 1, 21, 1);
        Step(rig, guest);
        Step(rig, guest);
        Assert.NotSame(world, rig.Game.World);
        Assert.InRange(seat.Front.Wipe.GraveTime, 1, time);
        Assert.Equal(DeathStates.Dead, rig.Game.World.Creatures[member].DeathState);
        for (var i = 0; i < 300 && seat.LastFrame.Screen.Kind != ScreenKind.Request; i++)
            Step(rig, guest);
        Assert.Equal(ScreenKind.Request, seat.LastFrame.Screen.Kind);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASpellCannotFollowItsTargetToAnotherLevel(bool charged)
    {
        if (MagicSession(Deathmatch, SpellEffect.Shock) is not (var rig, var guest, var visitor))
        {
            return;
        }
        var host = rig.Game.Seats[0];
        var seat = charged ? visitor : host;
        var caster = seat.Front!.Steered;
        var target = (charged ? host : visitor).Front!.Steered;
        var before = rig.Game.World;
        var row = Ready(rig, guest, seat, SpellEffect.Shock);
        var spell = rig.Game.Start.Spells[row];
        var hp = before.Creatures[target].HitPoints;
        rig.Game.ShowsLoading = false;
        if (!charged)
            rig.Game.AskSegment(1, 1, 21, 1);
        TurnAs(rig, guest, seat, Rig.Idle(320, 200, Click) with { PickedObjectId = target });
        if (charged)
        {
            CheckManaCost(rig, guest, seat, row);
            var queue = before.Fight.Queue;
            Assert.Contains(queue.Effects.Take(queue.EffectCount), e => e.Creature == caster && e.Target == target);
            rig.Game.AskSegment(1, 1, 21, 1);
            Step(rig, guest);
        }
        var world = rig.Game.World;
        Assert.NotSame(before, world);
        Assert.Equal(-1, world.Motion.ActionQueue[caster].Action);
        Assert.Equal(0, world.Motion.ActionLock[caster]);
        Assert.Equal(CreatureTable.NoTarget, world.Creatures[caster].LockedTarget);
        Assert.Equal(row, world.Controls.KeptSpell[caster]);
        Assert.Equal(100 - (charged ? spell.ManaCost : 0), world.Inventory.Members[caster]!.Mana[spell.School]);
        for (var i = 0; i < 100; i++)
            Step(rig, guest);
        Assert.Equal(hp, world.Creatures[target].HitPoints);
        Assert.Same(world, rig.Game.World);
        var c = world.Creatures[caster];
        Assert.True(c.Action is CreatureAction.Ready or CreatureAction.Walking,
            $"action {c.Action}, timer {c.PhaseClock}, animation {c.AnimSeq}, mode {world.Controls.Modes[caster]}, position {c.Position}");
        Assert.Equal(row, Ready(rig, guest, seat, SpellEffect.Shock));
        TurnAs(rig, guest, seat, Rig.Idle(320, 200, Click) with { PickedObjectId = target });
        Assert.Equal(row, world.Motion.ActionQueue[caster].Argument);
        CheckManaCost(rig, guest, seat, row);
    }
}
