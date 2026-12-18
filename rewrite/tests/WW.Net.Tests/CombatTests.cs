using WW.Content.Saves;
using WW.Core.Composition;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Frame;
using WW.Core.PartyMovement;
using WW.Core.Screens;
using WW.Core.World;
using WW.HostApi;
using WW.Runner;
using WW.Runner.Tests;
using WW.Runner.Walk;
using static WW.Net.Tests.Rig;
using ScreenElementKind = WW.HostApi.ScreenElementKind;

namespace WW.Net.Tests;

public sealed partial class CombatTests : IDisposable
{
    private readonly JoinedSession _session = new();
    private const PointerButtons Click = PointerButtons.LeftPressed | PointerButtons.LeftHeld;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheGuestCanFightACreaturePickedFromItsReceivedFrame(bool guardedNpc)
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var member = seat.Front!.Steered;
        var at = world.Creatures[member].Position;
        const int RogueLeader = 178;
        var kind = guardedNpc ? RogueLeader : world.Creatures[Monster(world)].Kind;
        // Spawn above ground so the guest can see the target in the first frame.
        var enemy = world.MakeCreature(-1, kind, at with { X = at.X + 1000 }, default, member, flags: 0);
        Assert.True(enemy >= CreatureTable.PartySlots);
        var target = world.Creatures[enemy];
        Step(rig, guest);
        var attack = GuestCreatureClick(rig, guest, enemy);
        if (guardedNpc)
        {
            // The party has yet to turn on this NPC. PC Guard requires Ctrl for the first attack.
            Assert.NotNull(target.Mind);
            rig.Turn(guest, attack);
            Assert.Equal(CreatureTable.NoTarget, world.Creatures[member].Target);
            Step(rig, guest);
            attack = attack with { SafeModeOverride = true };
        }
        rig.Turn(guest, attack);
        Assert.Equal(enemy, world.Creatures[member].Target);
        Assert.Equal(DeedRequests.FightDeed, world.Motion.ActionQueue[member].Action);

        // The Rogue Leader can block a novice's blows. Check the reply on the guest's health bar.
        // Against the ordinary monster, check the guest's damage credit instead.
        var victim = guardedNpc ? world.Creatures[member] : target;
        var initial = victim.HitPoints;
        for (var i = 1; i < 300 && victim.HitPoints == initial; i++)
        {
            rig.Turn(guest, i % 30 == 0 ? attack : Rig.Idle());
            guest.TakeArrived();
        }
        Assert.True(victim.HitPoints < initial);
        if (guardedNpc)
        {
            var portrait = guest.Latest!.Overlay.Members.Single(m => m.Steered);
            Assert.Equal(victim.HitPoints, portrait.HitPoints);
            Assert.True(portrait.DeadPortrait < 0);
        }
        else
        {
            Assert.NotEqual(0, target.Damagers & (1 << member));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GuardChecksTheGuestsOwnOverride(bool overrideHeld)
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var attacker = seat.Front!.Steered;
        var target = rig.Game.Seats[0].Front!.Steered;
        world.Controls.Modes[attacker] = WalkClicks.FightReadyMode;
        world.Creatures[attacker].Target = CreatureTable.NoTarget;
        rig.HostInput = Rig.Idle() with { SafeModeOverride = !overrideHeld };
        rig.Turn(guest, Rig.Idle(320, 200, Click) with { PickedObjectId = target, SafeModeOverride = overrideHeld });
        Assert.Equal(overrideHeld, world.Creatures[attacker].Target == target);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void RevivalWhileTheWarningIsOpenCancelsEvenADelayedOk(bool hostDies, bool clickedFirst)
    {
        if (Join() is not (var rig, var guest, var visitor))
        {
            return;
        }
        var seat = hostDies ? rig.Game.Seats[0] : visitor;
        var member = seat.Front!.Steered;
        var world = rig.Game.World;
        var ok = DieAndWaitForWarning(rig, guest, seat);
        if (!clickedFirst)
            world.Deeds.Lines!.Resurrect(member, 5);
        if (hostDies)
            rig.HostInput = ok;
        rig.Turn(guest, hostDies ? Rig.Idle() : ok);
        rig.HostInput = Rig.Idle();
        if (clickedFirst)
        {
            Assert.Equal(ScreenKind.Request, seat.LastFrame.Screen.Kind);
            world.Deeds.Lines!.Resurrect(member, 5);
        }
        Assert.True(world.Creatures[member].HitPoints > 0);
        for (var i = 0; i < 24; i++)
            Step(rig, guest);
        Assert.False(seat.InTown);
        Assert.False(seat.Front.LeftTheWorld);
        Assert.Equal(ScreenKind.None, seat.LastFrame.Screen.Kind);
        Assert.False(seat.Front.Wipe.Over);
        Assert.Equal(PartyWipe.StartMs, seat.Front.Wipe.GraveTime);
        Assert.Equal(2, world.World.Party.Count);
        if (!hostDies)
        {
            Assert.Contains(_session.Log, l => l.Contains(" died ", StringComparison.Ordinal));
            Assert.Contains(_session.Log, l => l.Contains(" lives again ", StringComparison.Ordinal));
            Assert.True(guest.Latest!.Overlay.Members.Single(m => m.Steered).DeadPortrait < 0);
            var (slot, xp) = rig.GainExperience(seat, 73);
            byte[]? roster = null;
            guest.RosterReturned = bytes => roster = bytes;
            guest.RequestLeave();
            rig.HostTurn();
            guest.Poll();
            var saved = new RosterFile(roster!).Read(slot);
            Assert.Equal(xp, saved.Experience);
            Assert.True(saved.HitPoints > 0);
            Assert.Equal(0, saved.Petrified);
        }
    }

    [Theory]
    [InlineData(true, SpellEffect.Rebirth, false)]
    [InlineData(false, SpellEffect.Rebirth, false)]
    [InlineData(true, SpellEffect.Resurrect, false)]
    [InlineData(false, SpellEffect.Resurrect, false)]
    [InlineData(true, SpellEffect.Rebirth, true)]
    [InlineData(false, SpellEffect.Resurrect, true)]
    public void TheSurvivorCanRaiseTheFallenPlayerFromTheSpellbook(bool hostDies, SpellEffect effect, bool travel)
    {
        if (JoinOverUdp(effect) is not (var rig, var guest, var seat))
        {
            return;
        }
        var host = rig.Game.Seats[0];
        var fallen = hostDies ? host : seat;
        var target = fallen.Front!.Steered;
        var survivor = hostDies ? seat : host;
        var caster = survivor.Front!.Steered;
        DieAndWaitForWarning(rig, guest, fallen);
        if (travel)
        {
            rig.Game.ShowsLoading = true;
            rig.Game.AskSegment(1, 1, 21, 1);
            Step(rig, guest);
            Step(rig, guest);
            Assert.Equal(1, rig.Game.World.Events!.World.States.Spoke);
            // Wait for a view of the destination. Input from the loading frame is intentionally rejected.
            Step(rig, guest);
            Assert.Equal(1, survivor.LastFrame.Scene.Spoke);
        }

        var world = rig.Game.World;
        var row = OpenSpellPage(rig, guest, survivor, effect, out var page);
        ChooseSpell(rig, guest, survivor, page, row, hover: true);
        // Click the body in the world or Ctrl-click its portrait.
        var place = world.World.Party.IndexOf(target);
        TurnAs(rig, guest, survivor, hostDies && effect == SpellEffect.Resurrect
            ? GuestCreatureClick(rig, guest, target)
            : InterfaceClicks.Portrait(0, WalkScript.FrameMs, place) with { SafeModeOverride = true });
        var deed = world.Motion.ActionQueue[caster];
        Assert.Equal(SpellOrder.DeedSpell, deed.Action);
        Assert.Equal(target, deed.Target);
        Assert.Equal(row, deed.Argument);
        CheckManaCost(rig, guest, survivor, row);
        for (var i = 0; i < 250 && fallen.Front.Wipe.Over; i++)
            Step(rig, guest);
        Assert.Equal(0, world.Creatures[target].DeathState);
        Assert.False(fallen.Front.Wipe.Over);
        Assert.False(fallen.InTown);
        Assert.Equal(ScreenKind.None, fallen.LastFrame.Screen.Kind);
        Assert.True(guest.Latest!.Overlay.Members.Single(m => m.Slot == target).DeadPortrait < 0);
    }

    [Fact]
    public void ASecondDeathGetsTheWholeRescuePeriod()
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var member = seat.Front!.Steered;
        var world = rig.Game.World;
        world.Fight.Damage.Hurt(member, 30000, -1, -1, -1);
        for (var i = 0; i < 30; i++)
            Step(rig, guest);
        Assert.InRange(seat.Front.Wipe.GraveTime, 1, PartyWipe.StartMs - 1);
        world.Deeds.Lines!.Resurrect(member, 5);
        Step(rig, guest);
        Assert.Equal(PartyWipe.StartMs, seat.Front.Wipe.GraveTime);
        DieAndWaitForWarning(rig, guest, seat);
    }

    [Fact]
    public void TheWarningShowsTheOtherPlayersCurrentHealth()
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var host = rig.Game.Seats[0].Front!.Steered;
        DieAndWaitForWarning(rig, guest, seat);
        var before = guest.Latest!.Overlay.Members.Single(m => m.Slot == host).HitPoints;
        world.Fight.Damage.Hurt(host, 1, -1, -1, -1);
        Assert.Equal(ScreenKind.Request, Step(rig, guest).Screen.Kind);
        var health = world.Creatures[host].HitPoints;
        Assert.True(health < before);
        Assert.Equal(health, guest.Latest!.Overlay.Members.Single(m => m.Slot == host).HitPoints);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EitherPlayerCanStillBeRescuedAfterThePartyChangesLevel(bool hostDies)
    {
        if (Join() is not (var rig, var guest, var visitor))
        {
            return;
        }
        var seat = hostDies ? rig.Game.Seats[0] : visitor;
        var ok = DieAndWaitForWarning(rig, guest, seat);
        var before = rig.Game.World;
        rig.Game.ShowsLoading = true;
        rig.Game.AskSegment(1, 1, 21, 1);
        Step(rig, guest);
        Step(rig, guest);
        var world = rig.Game.World;
        Assert.NotSame(before, world);
        Assert.Equal(ScreenKind.Request, seat.LastFrame.Screen.Kind);
        var member = seat.Front!.Steered;
        Assert.Equal(DeathStates.Dead, world.Creatures[member].DeathState);
        world.Deeds.Lines!.Resurrect(member, 5);
        Assert.Equal(DeathStates.Alive, world.Creatures[member].DeathState);
        TurnAs(rig, guest, seat, ok);
        Step(rig, guest);
        Assert.Equal(ScreenKind.None, seat.LastFrame.Screen.Kind);
        Assert.False(seat.Front.Wipe.Over);
        Assert.False(seat.InTown);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AFinalKillIsCreditedEvenWhenThereIsNoNextWorldTick(bool hostEnds)
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var member = seat.Front!.Steered;
        var host = rig.Game.Seats[0].Front!.Steered;
        var player = world.Inventory.Members[member]!;
        var initial = player.Experience;
        var enemy = Monster(world);
        world.Creatures[enemy].ExperienceValue = 400;
        world.Fight.Damage.Hurt(enemy, 1, host, -1, -1);
        world.Fight.Damage.Hurt(enemy, 30000, member, -1, -1);
        var earned = world.Fight.Book.ExperienceOwed[member];
        Assert.True(earned >= 200);
        Assert.True(world.Fight.Book.ExperienceOwed[host] >= 200);
        if (hostEnds)
            Assert.True(rig.Host.BeginShutdown());
        else
        {
            guest.Dispose();
            rig.Host.Poll();
            Assert.True(seat.Away);
        }
        Assert.Equal(initial + earned, seat.Town!.Roster.Read(player.RosterSlot).Experience);
        Assert.Equal(0, world.Fight.Book.ExperienceOwed[member]);
    }

    [Fact]
    public void ADeadGuestCannotQueueAnAttackForAfterResurrection()
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var member = seat.Front!.Steered;
        var host = rig.Game.Seats[0].Front!.Steered;
        world.Fight.Damage.Hurt(member, 30000, -1, -1, -1);
        Step(rig, guest);
        Assert.True(guest.Latest!.Overlay.Members.Single(m => m.Steered).DeadPortrait >= 0);
        rig.Turn(guest, Rig.Idle(320, 200, Click) with { PickedObjectId = host, SafeModeOverride = true });
        Assert.Equal(-1, world.Motion.ActionQueue[member].Action);
        Assert.NotEqual(host, world.Creatures[member].Target);
    }

    [Fact]
    public void LeavingCombatCancelsQueuedActionsByAndAgainstTheDepartingCharacter()
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var member = seat.Front!.Steered;
        var host = rig.Game.Seats[0].Front!.Steered;
        // Both players click after the shared world step. The connection closes before the next step.
        var attack = Rig.Idle(320, 200, Click) with { SafeModeOverride = true };
        rig.HostInput = attack with { PickedObjectId = member };
        rig.Turn(guest, attack with { PickedObjectId = host });
        Assert.Equal(member, world.Motion.ActionQueue[host].Target);
        Assert.Equal(host, world.Motion.ActionQueue[member].Target);
        var enemy = world.Creatures[CreatureTable.PartySlots];
        enemy.Damagers = (byte)((1 << member) | (1 << host));
        enemy.LockedTarget = member;
        guest.Dispose();
        rig.Host.Poll();
        Assert.True(seat.Away);
        Assert.Equal(-1, world.Motion.ActionQueue[host].Action);
        Assert.Equal(-1, world.Motion.ActionQueue[member].Action);
        Assert.Equal(CreatureTable.NoTarget, world.Creatures[host].Target);
        Assert.Equal(CreatureTable.NoTarget, enemy.LockedTarget);
        Assert.Equal(1 << host, enemy.Damagers);
    }

    [Fact]
    public void TheGuestCanPayForResurrectionAndReturnThroughTheGate()
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var town = seat.Town!;
        var world = rig.Game.World;
        var leader = rig.Game.Seats[0].Front!.Steered;
        var fallen = world.Inventory.Members[seat.Front!.Steered]!;
        world.Controls.KeptSpell[seat.Front.Steered] = 1;
        var slot = fallen.RosterSlot;
        var earned = rig.GainExperience(seat, 73).Experience;
        var ok = DieAndWaitForWarning(rig, guest, seat);
        byte[]? roster = null;
        guest.RosterReturned = bytes => roster = bytes;
        rig.Turn(guest, ok);
        for (var i = 0; i < 30 && !seat.InTown; i++)
            Step(rig, guest);
        Assert.Equal(ScreenKind.Graveyard, Step(rig, guest).Screen.Kind);
        Assert.Equal(leader, Assert.Single(world.World.Party));
        Assert.Empty(town.Party.Members);
        Assert.Equal(Inn.AtTheInn, town.Roster.Values[slot]);
        Assert.Equal(earned, town.Roster.Read(slot).Experience);
        Assert.Equal(TempleRites.Dead, town.Roster.Read(slot).Petrified);
        Assert.Equal(0, town.Roster.Read(slot).HitPoints);
        Assert.Equal(town.RosterBytes(), roster);

        rig.Turn(guest, Rig.Idle(Graveyard.ExitX + 5, Graveyard.ExitY + 5, Click));
        for (var i = 0; i < 30 && town.Graves is not null; i++)
            Step(rig, guest);
        Assert.Equal(ScreenKind.TownHub, Step(rig, guest).Screen.Kind);
        var other = RosterRules.Listed(town.Roster).First(s => s != slot && town.Roster.Read(s).Petrified == 0);
        rig.SelectAtInn(guest, other);
        var payer = town.Party.Members.Single();
        BuildingTests.SetGold(payer, 20000);
        town.OpenBuilding(GameStage.Temple);
        var frame = rig.Press(guest, rig.Quiet(guest), "Ball", 0);
        var cost = Assert.IsType<RitesScreen>(town.Building!.Rules).Prices[slot];
        Assert.InRange(cost, 1, payer.Gold);
        frame = rig.Press(guest, frame, "Patient", slot);
        Assert.Equal(20000 - cost, payer.Gold);
        Assert.Equal(0, town.Roster.Read(slot).Petrified);
        Assert.True(town.Roster.Read(slot).HitPoints > 0, "The temple left the patient at zero HP.");
        rig.Press(guest, frame, "Ball", 7);
        town.Building!.Leave();
        Assert.Equal(ScreenKind.TownHub, Step(rig, guest).Screen.Kind);
        Assert.Equal(town.RosterBytes(), roster);
        Assert.Equal(20000 - cost, new RosterFile(roster!).Read(other).Gold);

        rig.SelectAtInn(guest, slot);
        var living = town.Party.Members.Single();
        Assert.True(living.HitPoints > 0, "The inn lost the restored HP.");
        rig.ThroughGate(guest);
        Step(rig, guest);
        Assert.Same(world, rig.Game.World);
        Assert.Contains(leader, world.World.Party);
        var raised = world.Inventory.Members[seat.Front.Steered]!;
        Assert.Equal(fallen.NameText, raised.NameText);
        Assert.Equal(earned, raised.Experience);
        Assert.Equal(slot, raised.RosterSlot);
        Assert.Equal(seat.Player, raised.Player);
        var body = world.Creatures[seat.Front.Steered];
        Assert.Equal(PartyControls.NoData, world.Controls.KeptSpell[seat.Front.Steered]);
        Assert.Same(raised.StatusWords.Afflictions, body.MemberAfflictions);
        Assert.Equal(living.HitPoints, body.MemberHitPoints);
        Assert.Equal(living.HitPoints, body.HitPoints);
        Assert.Equal(0, body.DeathState);
        Assert.False(seat.Front.Wipe.Over);
        var portrait = guest.Latest!.Overlay.Members.Single(m => m.Steered);
        Assert.True(portrait.DeadPortrait < 0);
        Assert.Equal(living.HitPoints, portrait.HitPoints);
        Assert.Equal(CreatureAction.Ready, body.Action);
        var start = body.Position;
        for (var i = 0; i < 20; i++)
            rig.Turn(guest, Rig.Idle() with { PressedButtons = (ushort)WalkButtons.Forward });
        Assert.NotEqual(start, body.Position);
    }

    private static FrameInput GuestCreatureClick(Rig rig, NetGuest guest, int slot)
    {
        var scene = guest.Latest!.Output().Scene;
        var body = scene.ObjectSpan.ToArray().Single(o => o.Kind == SceneObjectKind.Creature &&
            rig.Game.Scene.TagOf(o.Id.Value) == ObjectRef.Creature(slot).Value);
        Assert.True(body.Visible);
        return Rig.Idle(320, 200, Click) with { PickedObjectId = body.Id.Value };
    }

    private static int Monster(WalkWorld world) =>
        Enumerable.Range(CreatureTable.PartySlots, world.Creatures.Count - CreatureTable.PartySlots)
            .First(s => world.Creatures[s] is { InUse: not 0, DeathState: 0, Mind: null, Species: 0, Type: not null, HitPoints: > 1 });

    private (Rig, NetGuest, WalkSeat)? Join(params SpellEffect[] guestSpells)
    {
        var network = new MemoryNetwork();
        return Join(network.Listen, network.Connect, guestSpells);
    }

    private (Rig, NetGuest, WalkSeat)? JoinOverUdp(SpellEffect spell)
    {
        UdpEndpoint? host = null;
        return Join(() => host = UdpEndpoint.Listen(0), () => UdpEndpoint.Connect("127.0.0.1", host!.Port), [spell]);
    }

    private (Rig, NetGuest, WalkSeat)? Join(Func<INetEndpoint> listen, Func<INetEndpoint> connect, SpellEffect[] guestSpells, int? safeguard = null)
    {
        return _session.Join(Rig.Make(listen, safeguard: safeguard), connect,
            guestSpells.Length == 0 ? null : (rig, hello) => CasterRoster(rig, hello, guestSpells));
    }

    public void Dispose() => _session.Dispose();

    private static FrameOutput Step(Rig rig, NetGuest guest)
    {
        var output = rig.Turn(guest, Rig.Idle());
        guest.TakeArrived();
        return output;
    }

    internal static FrameInput DieAndWaitForWarning(Rig rig, NetGuest guest, WalkSeat seat)
    {
        rig.Game.World.Fight.Damage.Hurt(seat.Front!.Steered, 30000, -1, -1, -1);
        for (var i = 0; i < 300; i++)
        {
            var visitor = Step(rig, guest).Screen;
            var host = rig.Game.Seats[0].LastFrame.Screen;
            Assert.Equal(ScreenKind.None, (seat.Leads ? visitor : host).Kind);
            var warning = seat.Leads ? host : visitor;
            if (warning.Kind == ScreenKind.Request)
            {
                var button = warning.ElementSpan.ToArray().First(e => e.Kind == ScreenElementKind.Button);
                return Rig.Idle((short)((button.Left + button.Right) / 2), (short)((button.Top + button.Bottom) / 2), Click);
            }
        }
        throw new TimeoutException("The fallen player's warning never appeared.");
    }
}
