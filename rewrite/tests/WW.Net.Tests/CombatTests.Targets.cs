using WW.Core.Composition;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.PartyMovement;
using WW.Core.World;
using WW.HostApi;
using WW.Runner.Tests;
using WW.Runner.Walk;
using static WW.Net.Tests.Rig;

namespace WW.Net.Tests;

public sealed partial class CombatTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, false, true)]
    public void ADelayedOrderCannotHitTheNextPlayerInTheSameSlot(bool cast, bool attackKey, bool queued = false)
    {
        var network = new MemoryNetwork();
        if (Join(network.Listen, network.Connect, [SpellEffect.Shock], Deathmatch) is not (var rig, var guest, var player))
        {
            return;
        }
        var world = rig.Game.World;
        var member = player.Front!.Steered;
        using var first = new NetGuest(network.Connect(), rig.Hello("Cy", "cy"));
        var slot = JoinAsTarget(rig, first);
        Step(rig, guest);
        var row = cast ? Ready(rig, guest, player, SpellEffect.Shock) : -1;
        if (!cast)
        {
            world.Controls.Modes[member] = WalkClicks.FightReadyMode;
        }
        var order = GuestCreatureClick(rig, guest, slot);
        if (attackKey)
        {
            order = order with { Pointer = PointerButtons.None, Commands = WalkCommands.Attack };
        }

        // The attacking player is still looking at the old frame while the host admits another guest.
        var drawn = guest.Latest!;
        first.Dispose();
        rig.Host.Poll();
        using var next = new NetGuest(network.Connect(), rig.Hello("Di", "di"));
        Assert.Equal(slot, JoinAsTarget(rig, next));
        var hp = world.Creatures[slot].HitPoints;
        var deed = cast ? SpellOrder.DeedSpell : DeedRequests.FightDeed;
        if (queued)
        {
            // A newer picture arrives before the guest reads the click. Another press and a newer acknowledgement
            // reach the host before the order gets its turn.
            guest.Poll();
            Assert.NotSame(drawn, guest.Latest);
            guest.Send(Idle() with { PressedButtons = (ushort)WalkButtons.CenterView }, drawn);
            guest.Send(order, drawn);
            guest.Send(Idle());
            rig.HostTurn();
            Assert.True(rig.Host.InputWaits(player));
            rig.HostTurn();
            guest.Poll();
        }
        else
        {
            rig.Turn(guest, order);
        }
        Assert.NotEqual(deed, world.Motion.ActionQueue[member].Action);
        Assert.NotEqual(slot, world.Creatures[member].Target);
        Assert.Equal(hp, world.Creatures[slot].HitPoints);
        if (cast)
        {
            Assert.Equal(100, world.Inventory.Members[member]!.Mana[rig.Game.Start.Spells[row].School]);
        }

        Step(rig, guest);
        rig.Turn(guest, order);
        Assert.Equal(deed, world.Motion.ActionQueue[member].Action);
        if (cast)
        {
            CheckManaCost(rig, guest, player, row);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ADelayedPortraitSpellCannotFollowAReorderedRow(bool hostCasts)
    {
        var network = new MemoryNetwork();
        if (Join(network.Listen, network.Connect, [SpellEffect.Armorplate]) is not (var rig, var guest, var visitor))
        {
            return;
        }
        using var third = new NetGuest(network.Connect(), rig.Hello("Cy", "cy"));
        var other = JoinAsTarget(rig, third);
        var world = rig.Game.World;
        var host = rig.Game.Seats[0];
        var caster = hostCasts ? host : visitor;
        var target = (hostCasts ? visitor : host).Front!.Steered;
        var member = caster.Front!.Steered;
        var row = Ready(rig, guest, caster, SpellEffect.Armorplate);
        var index = world.World.Party.IndexOf(target);
        var portrait = InterfaceClicks.Portrait(0, WalkScript.FrameMs, index) with { SafeModeOverride = true };
        world.ReorderParty(world.World.Party.IndexOf(other), index);
        Assert.Equal(other, world.World.Party[index]);
        TurnAs(rig, guest, caster, portrait);
        Assert.NotEqual(SpellOrder.DeedSpell, world.Motion.ActionQueue[member].Action);
        Assert.Equal(100, world.Inventory.Members[member]!.Mana[rig.Game.Start.Spells[row].School]);
        Step(rig, guest);
        TurnAs(rig, guest, caster, portrait);
        Assert.Equal(SpellOrder.DeedSpell, world.Motion.ActionQueue[member].Action);
        CheckManaCost(rig, guest, caster, row);
    }

    [Fact]
    public void ClickingAnOldHeadpieceCannotAttackItsNewWearer()
    {
        var network = new MemoryNetwork();
        if (Join(network.Listen, network.Connect, [], Deathmatch) is not (var rig, var guest, var player))
        {
            return;
        }
        var world = rig.Game.World;
        var member = player.Front!.Steered;
        world.Controls.Modes[member] = WalkClicks.FightReadyMode;
        using var first = new NetGuest(network.Connect(), rig.Hello("Cy", "cy"));
        var slot = JoinAsTarget(rig, first);
        const byte showHeadpiece = 2;
        world.Inventory.Members[slot]!.HeadItemFlags |= showHeadpiece;
        var picture = Step(rig, guest).Scene;
        var item = Assert.Single(picture.ObjectSpan.ToArray(), o => o.Parent.Value == slot &&
            o.AttachPoint == CreatureAttachments.HeadPlace);
        Assert.True(item.Visible);
        Assert.Equal(ObjectRef.Creature(slot).Value, rig.Game.Scene.TagOf(item.Id.Value));
        var click = Idle(320, 200, Click) with { PickedObjectId = item.Id.Value };
        first.Dispose();
        rig.Host.Poll();
        using var next = new NetGuest(network.Connect(), rig.Hello("Di", "di"));
        Assert.Equal(slot, JoinAsTarget(rig, next));
        world.Inventory.Members[slot]!.HeadItemFlags |= showHeadpiece;
        rig.Turn(guest, click);
        Assert.NotEqual(DeedRequests.FightDeed, world.Motion.ActionQueue[member].Action);

        var fresh = Step(rig, guest).Scene;
        Assert.Contains(fresh.ObjectSpan.ToArray(), o => o.Id == item.Id && o.Visible && o.Parent.Value == slot);
        rig.Turn(guest, click);
        Assert.Equal(DeedRequests.FightDeed, world.Motion.ActionQueue[member].Action);
    }

    [Fact]
    public void RebirthRequiresANewClickOnTheReplacementPlayersPortrait()
    {
        var network = new MemoryNetwork();
        if (Join(network.Listen, network.Connect, [SpellEffect.Rebirth]) is not (var rig, var guest, var player))
        {
            return;
        }
        using var first = new NetGuest(network.Connect(), rig.Hello("Cy", "cy"));
        var slot = JoinAsTarget(rig, first);
        var world = rig.Game.World;
        var member = player.Front!.Steered;
        world.Fight.Damage.Hurt(slot, 30000, -1, -1, -1);
        Step(rig, guest);
        var row = Ready(rig, guest, player, SpellEffect.Rebirth);
        var place = world.World.Party.IndexOf(slot);
        var portrait = InterfaceClicks.Portrait(0, WalkScript.FrameMs, place) with { SafeModeOverride = true };
        Assert.Equal(DeathStates.Dead, world.Creatures[slot].DeathState);
        first.Dispose();
        rig.Host.Poll();
        using var next = new NetGuest(network.Connect(), rig.Hello("Di", "di"));
        Assert.Equal(slot, JoinAsTarget(rig, next));
        Assert.Equal(place, world.World.Party.IndexOf(slot));
        world.Fight.Damage.Hurt(slot, 30000, -1, -1, -1);
        rig.Turn(guest, portrait);
        Assert.NotEqual(SpellOrder.DeedSpell, world.Motion.ActionQueue[member].Action);
        Assert.Equal(100, world.Inventory.Members[member]!.Mana[rig.Game.Start.Spells[row].School]);
        Assert.Equal(DeathStates.Dead, world.Creatures[slot].DeathState);

        Step(rig, guest);
        rig.Turn(guest, portrait);
        Assert.Equal(SpellOrder.DeedSpell, world.Motion.ActionQueue[member].Action);
        Assert.Equal(slot, world.Motion.ActionQueue[member].Target);
        CheckManaCost(rig, guest, player, row);
        for (var i = 0; i < 250 && world.Creatures[slot].DeathState != DeathStates.Alive; i++)
        {
            Step(rig, guest);
        }
        Assert.Equal(DeathStates.Alive, world.Creatures[slot].DeathState);
    }

    [Fact]
    public void TheFirstTurnOnAnotherLevelDiscardsTheOldClick()
    {
        if (MagicSession(Deathmatch, SpellEffect.Shock) is not (var rig, var guest, var player))
        {
            return;
        }
        var before = rig.Game.World;
        var member = player.Front!.Steered;
        var slot = rig.Game.Seats[0].Front!.Steered;
        before.Controls.Modes[member] = WalkClicks.FightReadyMode;
        var attack = GuestCreatureClick(rig, guest, slot) with { PressedButtons = (ushort)WalkButtons.Use };
        var drawn = guest.Latest;
        rig.Game.AskSegment(1, 1, 21, 1);
        Step(rig, guest);
        guest.Send(attack, drawn);
        rig.HostTurn();
        guest.Poll();
        var world = rig.Game.World;
        Assert.NotSame(before, world);
        Assert.NotEqual(DeedRequests.FightDeed, world.Motion.ActionQueue[member].Action);
        Step(rig, guest);
        world.Controls.Modes[member] = WalkClicks.FightReadyMode;
        rig.Turn(guest, attack);
        Assert.Equal(DeedRequests.FightDeed, world.Motion.ActionQueue[member].Action);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACreatureReplacementInvalidatesOnlyItsOwnClickAndReplaysTheAcceptedOrder(bool replaceTarget)
    {
        using var live = Rig.Make(new MemoryNetwork().Listen);
        using var copy = Rig.Make(new MemoryNetwork().Listen);
        if (live is null || copy is null)
        {
            return;
        }
        var (slot, click) = ReplaceEncounter(live, replaceTarget);
        Assert.Equal(slot, ReplaceEncounter(copy, replaceTarget).Slot);
        var member = live.Game.Seats[0].Front!.Steered;
        var tape = new SessionTape([]);
        live.Host.Tape = tape;
        live.HostInput = click;
        live.HostTurn();
        var action = live.Game.World.Motion.ActionQueue[member].Action;
        Assert.Equal(!replaceTarget, action == DeedRequests.FightDeed);
        var replay = SessionTape.Replay(tape.Bytes(), _ => copy.Game, live.Files);
        Assert.Null(replay.FirstDifference);
        Assert.Equal(1, replay.Frames);
        Assert.Equal(action, copy.Game.World.Motion.ActionQueue[member].Action);

        if (replaceTarget)
        {
            live.HostInput = Idle();
            live.HostTurn();
            live.HostInput = click;
            live.HostTurn();
            Assert.Equal(DeedRequests.FightDeed, live.Game.World.Motion.ActionQueue[member].Action);
        }
    }

    [Fact]
    public void AStrategicStrikeAtAReusedSlotCannotChooseTheEnemyBesideIt()
    {
        using var rig = Rig.Make(new MemoryNetwork().Listen);
        if (rig is null) return;
        var (slot, click) = ReplaceEncounter(rig, true);
        var member = rig.Game.Seats[0].Front!.Steered;
        rig.HostInput = Idle() with { Commands = WalkCommands.Strike, PickSource = PickSource.Tactical, PickedObjectId = click.PickedObjectId };
        rig.HostTurn();
        Assert.Equal(-1, rig.Game.World.Motion.ActionQueue[member].Action);

        // A fresh selection of the replacement still works.
        var scene = rig.Game.Seats[0].LastFrame.Scene;
        var body = scene.ObjectSpan.ToArray().Single(o => o.Kind == SceneObjectKind.Creature &&
            rig.Game.Scene.TagOf(o.Id.Value) == ObjectRef.Creature(slot).Value);
        Assert.Equal(SceneAction.Attack, body.Interaction.Action);
        Assert.True(body.Interaction.Ready);
        rig.HostInput = rig.HostInput with { PickedObjectId = body.Id.Value };
        rig.HostTurn();
        Assert.Equal(slot, rig.Game.World.Motion.ActionQueue[member].Target);
    }

    [Fact]
    public void HostAndGuestCanStrikeTheSameEnemyButNeitherCanQueueABlowAfterItsDeath()
    {
        if (Join() is not (var rig, var guest, var seat)) return;
        var world = rig.Game.World;
        var one = rig.Game.Seats[0].Front!.Steered;
        var two = seat.Front!.Steered;
        var at = world.Creatures[two].Position;
        var slot = world.MakeCreature(-1, world.Creatures[Monster(world)].Kind, at with { X = at.X + 1000 }, default, two, 0);
        var scene = Step(rig, guest).Scene;
        var body = scene.ObjectSpan.ToArray().Single(o => o.Kind == SceneObjectKind.Creature &&
            rig.Game.Scene.TagOf(o.Id.Value) == ObjectRef.Creature(slot).Value);
        Assert.True(body.Interaction.Ready);
        var strike = Idle() with { Commands = WalkCommands.Strike, PickSource = PickSource.Tactical, PickedObjectId = body.Id.Value };
        rig.HostInput = strike;
        rig.Turn(guest, strike);
        Assert.Equal(slot, world.Motion.ActionQueue[one].Target);
        Assert.Equal(slot, world.Motion.ActionQueue[two].Target);
        Step(rig, guest);
        world.Fight.Damage.Hurt(slot, 30000, -1, -1, -1);
        rig.Turn(guest, strike);
        rig.HostInput = Idle();
        Assert.NotEqual(DeathStates.Alive, world.Creatures[slot].DeathState);
        Assert.Equal(-1, world.Motion.ActionQueue[one].Action);
        Assert.Equal(-1, world.Motion.ActionQueue[two].Action);
    }

    [Fact]
    public void ARecordedStrategicStrikeReplaysWithoutRunningTheCamera()
    {
        using var live = Rig.Make(new MemoryNetwork().Listen);
        using var copy = Rig.Make(new MemoryNetwork().Listen);
        if (live is null || copy is null) return;
        var (slot, click) = ReplaceEncounter(live, false);
        Assert.Equal(slot, ReplaceEncounter(copy, false).Slot);
        live.HostTurn();
        copy.HostTurn();
        var tape = new SessionTape([]);
        live.Host.Tape = tape;
        live.HostInput = Idle() with { Commands = WalkCommands.Strike, PickSource = PickSource.Tactical, PickedObjectId = click.PickedObjectId };
        live.HostTurn();
        var member = live.Game.Seats[0].Front!.Steered;
        Assert.Equal(slot, live.Game.World.Motion.ActionQueue[member].Target);
        live.HostInput = Idle();
        live.HostTurn();
        var replay = SessionTape.Replay(tape.Bytes(), _ => copy.Game, live.Files);
        Assert.Null(replay.FirstDifference);
        Assert.Equal(2, replay.Frames);
        Assert.Equal(live.Game.World.Creatures[member].Action, copy.Game.World.Creatures[member].Action);
    }

    // Both worlds start the tape immediately after a slot changes hands. The first click came from the preceding picture.
    private static (int Slot, FrameInput Click) ReplaceEncounter(Rig rig, bool replaceTarget)
    {
        var world = rig.Game.World;
        var member = rig.Game.Seats[0].Front!.Steered;
        var at = world.Creatures[member].Position;
        var kind = world.Creatures[Monster(world)].Kind;
        var slot = world.MakeCreature(-1, kind, at with { X = at.X + 1000 }, default, member, 0);
        var other = world.MakeCreature(-1, kind, at with { Z = at.Z + 1000 }, default, member, 0);
        world.Controls.Modes[member] = WalkClicks.FightReadyMode;
        rig.HostTurn();
        var scene = rig.Game.Seats[0].LastFrame.Scene;
        var body = scene.ObjectSpan.ToArray().Single(o => o.Kind == SceneObjectKind.Creature &&
            rig.Game.Scene.TagOf(o.Id.Value) == ObjectRef.Creature(slot).Value);
        var replace = replaceTarget ? slot : other;
        var position = world.Creatures[replace].Position;
        world.Creatures[replace].InUse = 0;
        Assert.Equal(replace, world.MakeCreature(replace, kind, position, default, member, 0));
        return (slot, Idle(320, 200, Click) with { PickedObjectId = body.Id.Value });
    }

    private static int JoinAsTarget(Rig rig, NetGuest target)
    {
        var seat = rig.WelcomeInWorld(target);
        return seat.Front!.Steered;
    }
}
