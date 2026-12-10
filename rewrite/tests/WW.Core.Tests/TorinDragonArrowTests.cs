using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Physics;
using WW.Core.RuleSets;
using WW.Core.Scripts;
using WW.Core.World;

namespace WW.Core.Tests;

/// <summary>
/// Torin (NPC 89) takes a Dragon Arrow (256) even when his eight stock entries are full, in both presets (switch 8.2, data-protecting): the original's
/// <c>NPCGiveItem_</c> refuses an unbound kind with the stock full, so members after the first few could never hand their arrow in (original-register.md 8.2).
/// </summary>
// new: tests NpcTrade.Give against NPCGiveItem_ (npc.c)
public sealed class TorinDragonArrowTests
{
    private const int NpcSlot = 6, Torin = 89, DragonArrow = 256, Unbound = 1;

    private sealed class Seams : INpcTradeSeams, ITraitQueries
    {
        public readonly List<(int Act, int Argument)> Acts = [];
        public int SalePrice(int member, int kind, int slot) => 10;
        public ITraitQueries Traits => this;
        public bool HasTrait(int mon, int trait) => false;
        public bool TraitUsable(int mon, int trait) => false;
        public void NpcReacts(int npc, int by, int act, int argument) => Acts.Add((act, argument));
        public void Gold(int member, int amount) { }
        public void GiveItem(int member, int kind) { }
        public void RemoveItem(int member, int slot) => Members[member]!.Items[slot].Id = 0;
        public void TellStock(int npc, int entry, int kind, int price) { }
        public void TellRegisters(int npcNumber, int member) { }
        public void CannotPay(int member) { }
        public void Line(TradeLine line, int member, int kind, int price) { }
        public Party Members = null!;
    }

    private static (NpcTrade Trade, Creature Torin, PartyMember Member, Seams Seams) Make(GameRules rules, int number = Torin)
    {
        var members = new Party();
        var member = new PartyMember();
        member.Items[0].Id = DragonArrow;
        members[0] = member;
        var table = new CreatureTable();
        var torin = table[NpcSlot];
        torin.Mind = new NpcMind { Number = number, Purse = 1000 };
        for (var i = 0; i < NpcTrade.StockSize; i++)
        {
            torin.NpcStock[i] = Unbound;                            // his stock full of an unbound kind
        }
        var kinds = Enumerable.Range(0, DragonArrow + 1).Select(_ => new ItemKind()).ToArray();
        var dialogue = new DialogueTalk(members, new WorldStates(new byte[4096], 0), new short[256]);
        var npc = new NpcTalk(dialogue, table, new ObjectWorld(), members, new int[Party.Size]);
        var seams = new Seams { Members = members };
        // his script waits for the arrow as a hand-in: here a script that takes it (TAKEITEM 256), so it is a quest item (switch X3)
        var quest = new QuestKinds(kinds, [new DialogueScript([13, DragonArrow & 0xFF, DragonArrow >> 8], ScriptStrings.Empty, ScriptStrings.Empty)], []);
        return (new NpcTrade(npc, kinds, null!, new GameRandom(1), seams) { GameRules = rules, QuestItems = quest }, torin, member, seams);
    }

    [Theory]
    [InlineData(RulePreset.Classic)]
    [InlineData(RulePreset.Fixed)]
    public void TorinTakesTheArrowWithHisStockFull(RulePreset preset)
    {
        var (trade, torin, member, seams) = Make(GameRules.Of(preset));
        Assert.True(trade.Give(NpcSlot, 0, 0));
        Assert.Equal(0, member.Items[0].Id);
        // Fixed keeps a quest gift out of the stock for sale (switch X3: a negative entry, which GIVENPCITEM still finds)
        Assert.Equal(preset == RulePreset.Fixed ? -DragonArrow : DragonArrow, torin.NpcStock[NpcTrade.StockSize - 1]);
        Assert.Contains((4, DragonArrow), seams.Acts);           // his script is told (ONACT 4): it credits the quest or gives the arrow back
    }

    [Fact]
    public void AnotherNpcStillRefusesItWithAFullStock()
    {
        var (trade, _, member, _) = Make(GameRules.Fixed, number: 90);
        Assert.False(trade.Give(NpcSlot, 0, 0));
        Assert.Equal(DragonArrow, member.Items[0].Id);
    }

    [Fact]
    public void WithTheSwitchOffTorinRefusesItAsInTheOriginal()
    {
        var (trade, _, member, _) = Make(GameRules.Classic.With(RuleSwitches.TorinKeepsNoDragonArrow, false));
        Assert.False(trade.Give(NpcSlot, 0, 0));
        Assert.Equal(DragonArrow, member.Items[0].Id);
    }
}
