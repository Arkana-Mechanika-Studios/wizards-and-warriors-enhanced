using WW.Core.Composition;
using WW.Core.Items;
using WW.Core.RuleSets;

namespace WW.Net.Tests;

public sealed partial class LootTests
{
    internal const int Torin = 89, DragonArrow = 256, ArrowQuest = 31, ArrowReward = 691;

    [Theory]
    [InlineData(RulePreset.Classic, false)]
    [InlineData(RulePreset.Fixed, false)]
    [InlineData(RulePreset.Classic, true)]
    [InlineData(RulePreset.Fixed, true)]
    public void TheDragonArrowHandInSurvivesADisconnect(RulePreset preset, bool afterFrame)
    {
        if (Join(GameRules.Of(preset)) is not (var rig, var guest, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var host = Member(rig, rig.Game.Seats[0]);
        var visitor = Member(rig, seat);
        var member = seat.Front!.Steered;
        var slot = LoadSpeaker(world, Torin);
        host.QuestFlags[ArrowQuest] = afterFrame ? (byte)1 : (byte)0;
        visitor.QuestFlags[ArrowQuest] = 1;
        var arrow = MakeGift(world, member, DragonArrow);
        Assert.True(world.Items.OfferToNpc(slot, member, arrow));
        var lines = world.Npcs.Messages.Queue.Where(m => m.Npc == slot && m.Member == member).ToArray();
        Assert.Equal(new[] { 72, 73, 74 }, lines.Select(m => m.Line));
        Assert.All(lines, line => Assert.Equal(0, line.Resume));
        if (afterFrame)
        {
            world.Npcs.Frame(0);
        }
        guest.Dispose();
        rig.Host.Poll();
        Assert.True(seat.Away);
        using var back = Rejoin(rig, seat);
        var returned = Member(rig, seat);
        Assert.Equal(4u, returned.NpcRegisters[Torin] & 4);
        Assert.Equal(afterFrame ? 4u : 0u, host.NpcRegisters[Torin] & 4);
        Assert.DoesNotContain(returned.Items, item => item.Id == DragonArrow);
        Assert.Single(returned.Items, item => item.Id == ArrowReward);
        Assert.DoesNotContain(host.Items, item => item.Id == ArrowReward);
        Assert.Empty(world.Npcs.Faults);
    }

    [Fact]
    public void ABusyTorinRefusesTheArrowWithoutTakingIt()
    {
        if (Join() is not (var rig, _, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var member = seat.Front!.Steered;
        var visitor = Member(rig, seat);
        visitor.QuestFlags[ArrowQuest] = 1;
        var arrow = MakeGift(world, member, DragonArrow);
        var slot = LoadSpeaker(world, Torin);
        var torin = world.Creatures[slot];
        var stock = torin.NpcStock.ToArray();
        torin.NpcActionCount = torin.NpcActions.Length;
        Assert.False(world.Items.OfferToNpc(slot, member, arrow));
        Assert.Equal(DragonArrow, visitor.Items[arrow].Id);
        Assert.Equal(stock, torin.NpcStock);
        Assert.Equal(0u, visitor.NpcRegisters[Torin] & 4);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ATimedHandInCompletesForTheGiverEvenWhenTheyDrop(bool dropDuringWait)
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        // NPC 2 accepts item 75, waits two seconds, says two lines and sets state 4 on map 1.
        const int Kind = 75, State = 256 + 4;
        var world = rig.Game.World;
        var member = seat.Front!.Steered;
        var slot = LoadSpeaker(world, 2);
        var states = world.Npcs.Npc.Dialogue.States.All;
        states[State] = 0;
        Assert.True(world.Items.OfferToNpc(slot, member, MakeGift(world, member, Kind)));
        var mind = world.Creatures[slot].Mind!;
        Assert.Contains(mind.Waits, w => w.Member == member && w.MsLeft == 2000);
        world.Npcs.Frame(1000);
        Assert.Equal(0, states[State]);
        if (!dropDuringWait)
        {
            world.Npcs.Frame(1000);
            Assert.Equal(1, states[State]);
        }
        guest.Dispose();
        rig.Host.Poll();
        Assert.Equal(1, states[State]);
        Assert.DoesNotContain(mind.Waits, w => w.Member == member);
        using var back = Rejoin(rig, seat);
        Assert.DoesNotContain(Member(rig, seat).Items, item => item.Id == Kind);
        Assert.Empty(world.Npcs.Faults);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHandInThatAsksAQuestionStillWaitsForTheGiver(bool answeredFirst)
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        // NPC 50 asks a real three-way question about item 201 after six lines of speech.
        var world = rig.Game.World;
        var member = seat.Front!.Steered;
        var slot = LoadSpeaker(world, 50);
        var mind = world.Creatures[slot].Mind!;
        mind.Flags[1] = 0;
        Assert.True(world.Items.OfferToNpc(slot, member, MakeGift(world, member, 201)));
        var talk = world.Npcs;
        world.AtFront(seat.Front, () =>
        {
            var question = talk.Messages.Queue.Last();
            Assert.Equal((member, 71, 3), (question.Member, question.Line, question.Answers));
            Assert.True(question.Resume > 0);
        });
        Assert.DoesNotContain(talk.Messages.Queue, m => m.Member == member && m.Answers != 0);
        if (answeredFirst)
        {
            Answer(71, 1);
        }
        guest.Dispose();
        rig.Host.Poll();
        Assert.DoesNotContain(talk.Messages.Queue, m => m.Npc == slot && m.Member == member);
        Assert.True(rig.Game.HasUnfinishedGifts);
        using var back = Rejoin(rig, seat);
        member = seat.Front!.Steered;
        var returned = Member(rig, seat);
        Assert.DoesNotContain(returned.Items, item => item.Id is 201 or 202);
        SpeakAgain(world, seat.Front, slot);
        if (!answeredFirst)
        {
            Answer(71, 1);
        }
        Answer(86, 0);
        Assert.False(rig.Game.HasUnfinishedGifts);
        Assert.Single(returned.Items, item => item.Id == 202);
        Assert.DoesNotContain(Member(rig, rig.Game.Seats[0]).Items, item => item.Id == 202);
        Assert.Empty(talk.Faults);

        void Answer(int line, int index)
        {
            world.AtFront(seat.Front!, () =>
            {
                var messages = talk.Messages;
                while (messages.Queue.Count > 0 && messages.Queue[0].Answers == 0)
                {
                    messages.StartDialog(0);
                    messages.Terminate(0);
                }
                Assert.NotEmpty(messages.Queue);
                Assert.Equal(line, messages.Queue[0].Line);
                messages.StartDialog(0);
                Assert.True(talk.Choose(index));
                messages.Terminate(0);
            });
            talk.Frame(0);
        }
    }

    [Fact]
    public void ASecondGiftTimerWaitsForTheOwnerToReturn()
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var slot = LoadSpeaker(world, 2);
        var mind = world.Creatures[slot].Mind!;
        // Append WAIT 1000, WAIT 2000, GIVEITEM 691, END. Keep the original farewell handler.
        mind.Handlers[4] = (short)mind.Script.Code.Length;
        mind.Script = mind.Script with { Code = [.. mind.Script.Code, 33, 232, 3, 33, 208, 7, 12, 179, 2, 1] };
        var member = seat.Front!.Steered;
        Assert.True(world.Items.OfferToNpc(slot, member, MakeGift(world, member, 75)));
        guest.Dispose();
        rig.Host.Poll();
        Assert.Empty(mind.Waits);
        using var back = Rejoin(rig, seat);
        var returned = Member(rig, seat);
        Assert.DoesNotContain(returned.Items, item => item.Id == ArrowReward);
        SpeakAgain(world, seat.Front!, slot);
        Assert.Contains(mind.Waits, w => w.Member == seat.Front!.Steered && w.MsLeft == 2000);
        world.Npcs.Frame(2000);
        Assert.Single(returned.Items, item => item.Id == ArrowReward);
        Assert.Empty(world.Npcs.Faults);
    }

    private static void SpeakAgain(WalkWorld world, PlayerFront front, int slot)
    {
        world.AtFront(front, () =>
        {
            world.Lexicon.Typed.AddRange("hello"u8.ToArray());
            world.Npcs.SendTalk(front.Steered, world.Lexicon, slot);
        });
        world.Npcs.Frame(0);
    }

    internal static int MakeGift(WalkWorld world, int member, int kind)
    {
        var visitor = world.Inventory.Members[member]!;
        var slot = world.Inventory.Inventory.FreeSlot(visitor, kind);
        world.Inventory.Maker.Make(visitor.Items[slot], kind, MakeMode.Whole);
        return slot;
    }

    // Load the shipped script and stock on an existing body without travelling across maps.
    internal static int LoadSpeaker(WalkWorld world, short species)
    {
        var slot = world.Npcs.Active.First();
        world.Npcs.ActiveList.Remove(slot);
        var npc = world.Creatures[slot];
        npc.Species = species;
        npc.NpcActionCount = 0;
        world.Npcs.EnterMade(slot);
        Assert.Empty(world.Npcs.Faults);
        Assert.True(npc.Mind!.Handlers[4] > 0);
        return slot;
    }
}
