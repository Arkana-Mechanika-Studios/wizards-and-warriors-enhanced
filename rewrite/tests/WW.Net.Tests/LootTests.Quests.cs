using WW.Core.Composition;
using WW.Core.Events;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.RuleSets;
using WW.Core.Screens;
using WW.Core.Scripts;
using WW.Core.World;
using WW.Runner.Walk;
using static WW.Net.Tests.Rig;

namespace WW.Net.Tests;

public sealed partial class LootTests
{
    // The first level's item quest checks kind 246 before setting state 25.
    private const short QuestItem = 0xF6;

    internal static void CreditWerewolf(WalkWorld world)
    {
        // Deliver the Werewolf's death to the real quest handler without needing to travel to level 3.
        var victim = world.Npcs.Active.First();
        var creature = world.Creatures[victim];
        var original = creature.Kind;
        creature.Kind = 134;
        world.Deeds.Bookkeeping.QuestKill(victim);
        creature.Kind = original;
    }

    [Theory]
    [InlineData(false, RulePreset.Classic)]
    [InlineData(true, RulePreset.Classic)]
    [InlineData(false, RulePreset.Fixed)]
    [InlineData(true, RulePreset.Fixed)]
    public void OneQuestItemHasOneOwnerButBothQuestHoldersGetKillCredit(bool guestFirst, RulePreset preset)
    {
        if (Join(GameRules.Of(preset)) is not (var rig, var guest, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var host = rig.Game.Seats[0];
        var first = guestFirst ? seat : host;
        var second = guestFirst ? host : seat;
        var item = new InventoryItem { Id = QuestItem, Condition = 123, Charges = 1 };
        var at = world.Creatures[first.Front!.Steered].Position;
        var slot = world.Items.World.Drop(QuestItem, at, 4, item);
        Assert.True(slot > 0);

        // Two requests in the same world tick. Swap their order without changing the host's network priority.
        foreach (var actor in new[] { first, second })
        {
            Member(rig, actor).QuestFlags[35] = 1;
            var front = actor.Front!;
            world.AtFront(front, () => world.Requests.RequestItem(front.Steered, ObjectRef.Item(slot).Word, 0));
        }
        Assert.False(world.ItemObjects.Exists(slot));
        Assert.Single(world.Items.Lines, l => l.What == nameof(Receipt.PickedUp) && l.Kind == QuestItem);

        CreditWerewolf(world);
        var states = world.Events!.World.States;
        Assert.Equal(1, states.All[3 * 256 + 200]);
        states.All[3 * 256 + 41] = 1; // Doshi-Gin died while the guest was away.
        var visitor = Member(rig, seat);
        visitor.QuestFlags[40] = 1;
        KillQuests.CatchUp(visitor, states, world.GameRules);

        void Check()
        {
            AssertItem(Member(rig, first), item);
            Assert.DoesNotContain(Member(rig, second).Items, i => i.Id == QuestItem);
            Assert.Equal(2, Member(rig, host).QuestFlags[35]);
            Assert.Equal(2, Member(rig, seat).QuestFlags[35]);
            Assert.Equal(preset == RulePreset.Fixed ? 2 : 1, Member(rig, seat).QuestFlags[40]);
            Assert.Equal(0, Member(rig, host).QuestFlags[40]);
        }

        Check();
        guest.Dispose();
        rig.Host.Poll();
        using var back = Rejoin(rig, seat);
        Check();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OneKeyOpensAOneShotLockAndTheOtherPlayerKeepsTheirs(bool guestFirst)
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var events = world.Events!.World;
        var first = guestFirst ? seat : rig.Game.Seats[0];
        var second = guestFirst ? rig.Game.Seats[0] : seat;
        const int entity = 123, target = 249;
        const short copperKey = 66;
        const byte usesKey = 2;
        var gate = new EventSwitch
        {
            IsEntity = 1, ObjectId = entity, KeyItem = copperKey, Flags = usesKey, OneShot = 1, Enabled = 1, Target = target,
        };
        events.Switches = [new(), gate];
        var tag = unchecked((int)SwitchHits.EntityKey) | entity;
        world.Requests.HitSwitch(second.Front!.Steered, tag);
        Assert.Equal(0, gate.On);
        Assert.Equal(1, gate.Enabled);
        foreach (var actor in new[] { first, second })
        {
            var front = actor.Front!;
            var pc = Member(rig, actor);
            var key = world.Inventory.Inventory.FreeSlot(pc, copperKey);
            world.Inventory.Maker.Make(pc.Items[key], copperKey, MakeMode.Whole);
            world.Controls.SetReadyMode(front.Steered, PartyControls.UseItemMode, key, 1);
            world.AtFront(front, () => world.Requests.HitSwitch(front.Steered, tag));
        }
        Assert.Equal(1, events.States[target]);
        Assert.Equal(0, gate.Enabled);
        Assert.Equal(PartyControls.FightMode, world.Controls.Modes[first.Front!.Steered]);
        Assert.Equal(PartyControls.UseItemMode, world.Controls.Modes[second.Front!.Steered]);
        guest.Dispose();
        rig.Host.Poll();
        using var back = Rejoin(rig, seat);
        Assert.DoesNotContain(Member(rig, first).Items, i => i.Id == copperKey);
        Assert.Single(Member(rig, second).Items, i => i.Id == copperKey);
        Assert.Equal(1, events.States[target]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OneChestOpensOnceAndBothPlayersLeaveTheTrapScreen(bool guestFirst)
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var host = rig.Game.Seats[0];
        var first = guestFirst ? seat : host;
        var second = guestFirst ? host : seat;
        const int chest = 2765;
        var tag = ObjectRef.Prop(chest).Word;
        var trap = world.Items.TrapOn(tag, world.Events!.World.Ids)!;
        trap.AbsentChance = 0;
        foreach (var actor in new[] { first, second })
        {
            var front = actor.Front!;
            world.AtFront(front, () => world.Requests.Inspect(front.Steered, tag));
        }
        rig.Turn(guest, Idle());
        Assert.Equal(1, world.Controls.DisarmLock[first.Front!.Steered]);
        Assert.Equal(1, world.Controls.DisarmLock[second.Front!.Steered]);
        int[] Treasure() => [.. world.Items.Extensions.Where(e => e.Box == chest && e.Kind == 0).Select(e => e.Other)];
        world.Requests.Disarm(first.Front!.Steered, tag, trap.Kind, 0);
        Assert.Equal(Trap.Open, trap.State);
        var treasure = Treasure();
        Assert.NotEmpty(treasure);
        rig.Turn(guest, Idle());
        Assert.Equal(0, world.Controls.DisarmLock[first.Front.Steered]);
        Assert.Equal(0, world.Controls.DisarmLock[second.Front.Steered]);
        Assert.NotEqual(PartyControls.InspectMode, world.Controls.Modes[second.Front.Steered]);
        world.Requests.Disarm(second.Front!.Steered, tag, trap.Kind, 0);
        Assert.Equal(treasure, Treasure());
        Assert.Equal(0, trap.SetOffs);
    }

    [Theory]
    [InlineData(RulePreset.Classic)]
    [InlineData(RulePreset.Fixed)]
    public void PartyEventsFollowTheGuestCarryingTheQuestItem(RulePreset preset)
    {
        if (Join(GameRules.Of(preset)) is not (var rig, var guest, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var events = world.Events!.World;
        var member = seat.Front!.Steered;
        var holder = Member(rig, seat);
        var slot = world.Inventory.Inventory.FreeSlot(holder, QuestItem);
        world.Inventory.Maker.Make(holder.Items[slot], QuestItem, MakeMode.Whole);
        holder.QuestFlags[1] = 1;
        events.States[25] = 0;
        world.QuestStates();
        Assert.Equal(0, events.States[25]);

        // A repeatable special reports whether anyone currently in the world has the item.
        const int carrying = 250;
        var check = new EventSpecial { Armed = 1, Kind = SpecialKind.PartyHasItem, State = carrying };
        check.Arguments[0] = QuestItem;
        events.Specials = [.. events.Specials, check];
        rig.Turn(guest, Idle());
        Assert.Equal(1, events.States[carrying]);
        var remaining = EventChecks.DisableForPlayer(events, member, 2, 3);
        Assert.Equal(0, EventChecks.ActiveForPlayer(events, member, remaining, 2));
        Assert.Equal(1, EventChecks.ActiveForPlayer(events, world.Steered, remaining, 2));

        guest.Dispose();
        rig.Host.Poll();
        rig.HostTurn();
        Assert.Equal(0, events.States[carrying]);
        Assert.Equal(-1, world.Events.PlayerOf(member));
        using var back = Rejoin(rig, seat);
        Assert.Equal(1, events.States[carrying]);
        Assert.Equal(0, EventChecks.ActiveForPlayer(events, seat.Front!.Steered, remaining, 2));
        Assert.Equal(1, Member(rig, seat).QuestFlags[1]);
        Assert.Single(Member(rig, seat).Items, i => i.Id == QuestItem);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TwoPendingNpcQuestionsCanBeAnsweredIndependently(bool guestFirst)
    {
        if (Join() is not (var rig, _, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var talk = world.Npcs;
        var host = rig.Game.Seats[0].Front!;
        var visitor = seat.Front!;
        var first = guestFirst ? visitor : host;
        var second = guestFirst ? host : visitor;
        var npc = talk.Active.First();
        var speaker = world.Creatures[npc];
        var start = speaker.NpcActionCount;
        world.AtFront(first, () => talk.TalkSeams.LockReply(npc, first.Steered, 10, 2, 11));
        world.AtFront(second, () => talk.TalkSeams.LockReply(npc, second.Steered, 20, 3, 21));

        void Answer(PlayerFront front, int count, int resume)
        {
            world.AtFront(front, () =>
            {
                Assert.Equal(count, talk.Choices().Texts.Count);
                Assert.True(talk.Pick(count - 1));
                Assert.False(talk.Pick(0));
                var act = speaker.NpcActions[speaker.NpcActionCount - 1];
                Assert.Equal(front.Steered, act.By);
                Assert.Equal(resume, act.Resume);
                Assert.Equal(count - 1, act.Argument);
            });
        }

        Answer(first, 2, 10);
        Answer(second, 3, 20);
        Assert.Equal(start + 2, speaker.NpcActionCount);
    }

    private static int OpenSharedShop(WalkWorld world, int member)
    {
        var talk = world.Npcs;
        var npc = talk.Active.First();
        var trader = world.Creatures[npc];
        Array.Clear(trader.NpcStock);
        trader.NpcStock[0] = 8;
        trader.NpcStock[1] = 9;
        trader.NpcPrices[0] = trader.NpcPrices[1] = 50;
        foreach (var buyer in new[] { world.Steered, member })
        {
            talk.TradeSeams.Gold(buyer, 100);
            talk.Seams.OpenTrade(buyer, npc);
            Assert.Equal(ModeBalls.ShopMode, world.Controls.Modes[buyer]);
        }
        return npc;
    }

    [Fact]
    public void ALevelChangeClosesBothShopsAndKeepsTheCompletedPurchaseOnce()
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var member = seat.Front!.Steered;
        var npc = OpenSharedShop(world, member);
        var buyer = Member(rig, seat);
        var items = buyer.Items.Count(i => i.Id == 8);
        var gold = buyer.Gold;
        var hostGold = world.Inventory.Members[world.Steered]!.Gold;
        world.AtFront(seat.Front, () => world.Npcs.TradeEntry(member, npc, 0, world.Npcs.TradeList.Picked));
        Assert.Equal(1, world.Npcs.Trades);
        Assert.True(buyer.Gold < gold);
        Assert.Equal(items + 1, buyer.Items.Count(i => i.Id == 8));
        rig.Game.AskSegment(1, 1, 21, 1);
        rig.Turn(guest, Idle());
        rig.Turn(guest, Idle());
        var after = rig.Game.World;
        Assert.NotSame(world, after);
        Assert.Null(after.Npcs.Trading);
        foreach (var player in rig.Game.Seats)
        {
            var front = player.Front!;
            Assert.NotEqual(ModeBalls.ShopMode, after.Controls.Modes[front.Steered]);
            after.AtFront(front, () => Assert.Equal(-1, after.Npcs.TradeList.Npc));
        }
        after.AtFront(seat.Front, () => after.Npcs.TradeEntry(member, npc, 0, 0));
        Assert.Equal(0, after.Npcs.Trades);
        Assert.Equal(hostGold, after.Inventory.Members[after.Steered]!.Gold);
        Assert.Equal(buyer.Gold, Member(rig, seat).Gold);
        Assert.Equal(items + 1, Member(rig, seat).Items.Count(i => i.Id == 8));
        var saved = seat.Town!.Roster.Read(buyer.RosterSlot);
        Assert.Equal(buyer.Gold, saved.Gold);
        Assert.Equal(items + 1, saved.Items.Count(i => i.Id == 8));
    }

    [Fact]
    public void ASharedMerchantKeepsThePlayersSelectionsSeparateAndSellsAnOfferOnce()
    {
        if (Join() is not (var rig, _, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var talk = world.Npcs;
        var host = world.Steered;
        var member = seat.Front!.Steered;
        var npc = OpenSharedShop(world, member);
        var trader = world.Creatures[npc];
        var visitor = Member(rig, seat);
        var before = visitor.Gold;
        talk.TradeList.Scroll(host, 1);
        Assert.Equal(1, talk.TradeList.Picked);
        world.AtFront(seat.Front, () => Assert.Equal(0, talk.TradeList.Picked));
        talk.TradeList.Scroll(host, -1);
        talk.TradeEntry(host, npc, 0, talk.TradeList.Picked);
        Assert.Equal(0, trader.NpcStock[0]);
        Assert.Equal(1, talk.TradeList.Picked);

        // A sale can refill the same stock slot before the guest's turn.
        trader.NpcStock[0] = 9;
        trader.NpcPrices[0] = 75;
        world.AtFront(seat.Front, () =>
        {
            talk.TradeEntry(member, npc, 0, talk.TradeList.Picked);
            Assert.Equal(before, visitor.Gold);
            Assert.Equal(1, talk.Trades);
            Assert.Equal(0, talk.TradeList.Picked);
            talk.TradeEntry(member, npc, 0, talk.TradeList.Picked);
            Assert.Equal(2, talk.Trades);
        });
        Assert.Equal(0, trader.NpcStock[0]);
        Assert.Equal(9, trader.NpcStock[1]);
    }

    [Fact]
    public void ASharedQuestionGivesOnlyTheTalkerAReply()
    {
        if (Join() is not (var rig, _, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var talk = world.Npcs;
        var npc = talk.Npc.Npc = talk.Active.First();
        var member = talk.Npc.Dialogue.Member = seat.Front!.Steered;
        world.Creatures[npc].NpcGreeted[world.Steered] = 1;
        world.Creatures[npc].NpcGreeted[member] = 1;
        talk.Local.Response("Question?"u8.ToArray(), npc, 10, 2, 1, 11);
        var heard = talk.Messages.Queue.Last();
        Assert.Equal(member, heard.Member);
        Assert.Equal((0, 0, 0), (heard.Answers, heard.Resume, heard.Id));
        world.AtFront(seat.Front, () =>
        {
            var asked = talk.Messages.Queue.Last();
            Assert.Equal(heard.Text, asked.Text);
            Assert.Equal((2, 10, 11), (asked.Answers, asked.Resume, asked.Response));
        });
    }

    [Fact]
    public void LeavingATalkRemovesTheDepartingMembersQuestionAndQueuedActions()
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var talk = world.Npcs;
        var npc = talk.Active.First();
        var speaker = world.Creatures[npc];
        var host = world.Steered;
        var member = seat.Front!.Steered;
        speaker.NpcGreeted[host] = speaker.NpcGreeted[member] = 1;
        speaker.Npc = speaker.Npc!.Value with { TalkingTo = (sbyte)member };
        speaker.Mind!.Waits.Add(new ScriptWait { Member = (short)member, Kind = 1 });
        talk.TalkSeams.LockReply(npc, member, 10, 2, 11);
        talk.Local.Reply(npc, member, 10, 1, 11);
        talk.Local.Display("waiting"u8.ToArray(), npc, member, 10, 2, 0, 0, 11);
        guest.Dispose();
        rig.Host.Poll();
        Assert.True(seat.Away);
        Assert.Equal(0, talk.Messages.Replies[member].Waiting);
        Assert.DoesNotContain(talk.Messages.Queue, m => m.Member == member && m.Npc == npc);
        Assert.DoesNotContain(speaker.NpcActions.Take(speaker.NpcActionCount), a => a.By == member);
        Assert.DoesNotContain(speaker.Mind.Waits, w => w.Member == member);
        Assert.Equal(0, speaker.NpcGreeted[member]);
        Assert.Equal(1, speaker.NpcGreeted[host]);
        Assert.NotEqual(member, speaker.Npc.Value.TalkingTo);
        using var back = Rejoin(rig, seat);
        world.AtFront(seat.Front!, () => Assert.False(talk.Pick(0)));
        Assert.Empty(talk.Faults);
    }

    private NetGuest Rejoin(Rig rig, WalkSeat seat)
    {
        var back = new NetGuest(_network.Connect(), rig.Hello("Bo", "bo"));
        Assert.Same(seat, rig.Welcome(back));
        rig.Turn(back, Idle());
        rig.ThroughGate(back);
        return back;
    }
}
