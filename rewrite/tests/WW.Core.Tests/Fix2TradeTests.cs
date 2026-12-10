using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Physics;
using WW.Core.RuleSets;
using WW.Core.Scripts;
using WW.Core.World;
using Xunit;

namespace WW.Core.Tests;

/// <summary>
/// The trades' Fixed switches on hand-made NPCs and items: a haggler's buy-back never below what the NPC paid (X1), a poor NPC pays its purse and no
/// more (X1b), a quest gift is kept, not resold, another gift is (X3), a sale counts only the added enchantments (X2), an added spell is priced by its own kind (1.1.21i).
/// Classic keeps the original's prices (<c>GetNPCSellItemPrice_</c>, <c>NPCBuyItem_</c>, <c>NPCGiveItem_</c>, <c>CountItemEnchants_</c>).
/// </summary>
// new: tests NpcTrade.SellPrice, BuyPrice, Give and ItemEnchants.Count under both presets
public sealed class Fix2TradeTests
{
    private const int NpcSlot = 6, Kind = 5, HaggleAbility = 6;

    private sealed class Seams : INpcTradeSeams, ITraitQueries
    {
        public bool Merchant;
        public int SalePrice(int member, int kind, int slot) => 10;
        public ITraitQueries Traits => this;
        public bool HasTrait(int mon, int trait) => Merchant;
        public bool TraitUsable(int mon, int trait) => Merchant && trait == (int)Trait.Merchant;
        public void NpcReacts(int npc, int by, int act, int argument) { }
        public void Gold(int member, int amount) { }
        public void GiveItem(int member, int kind) { }
        public void RemoveItem(int member, int slot) => Members[member]!.Items[slot].Id = 0;
        public void TellStock(int npc, int entry, int kind, int price) { }
        public void TellRegisters(int npcNumber, int member) { }
        public void CannotPay(int member) { }
        public void Line(TradeLine line, int member, int kind, int price) { }
        public Party Members = null!;
    }

    // the quest items of an NPC script that takes the gift's kind (TAKEITEM, opcode 13, its kind word), or of no script
    private static QuestKinds QuestItems(IReadOnlyList<ItemKind> kinds, bool takesTheGift) =>
        new(kinds, takesTheGift ? [new DialogueScript([13, Kind, 0], ScriptStrings.Empty, ScriptStrings.Empty)] : [], []);

    private static (NpcTrade Trade, Creature Npc, PartyMember Member, Seams Seams) Make(GameRules rules, bool questGift = false)
    {
        var members = new Party();
        var member = new PartyMember();
        member.Items[0].Id = Kind;
        members[0] = member;
        var table = new CreatureTable();
        var npc = table[NpcSlot];
        npc.Mind = new NpcMind { Number = 40, Purse = 1000 };
        var kinds = Enumerable.Range(0, Kind + 1).Select(_ => new ItemKind { Price = 100 }).ToArray();
        var dialogue = new DialogueTalk(members, new WorldStates(new byte[4096], 0), new short[256]);
        var talk = new NpcTalk(dialogue, table, new ObjectWorld(), members, new int[Party.Size]);
        var seams = new Seams { Members = members };
        var trade = new NpcTrade(talk, kinds, null!, new GameRandom(1), seams) { GameRules = rules, QuestItems = QuestItems(kinds, questGift) };
        return (trade, npc, member, seams);
    }

    [Theory]
    [InlineData(RulePreset.Classic, 87)]
    [InlineData(RulePreset.Fixed, 100)]
    public void AHagglersBuyBackIsNeverBelowWhatTheNpcPaid(RulePreset preset, int price)
    {
        var (trade, npc, member, seams) = Make(GameRules.Of(preset));
        seams.Merchant = true;
        member.Abilities[HaggleAbility] = 25;                // 95 - 25 = 70 percent
        npc.NpcStock[0] = Kind;
        npc.NpcPrices[0] = 125;                              // the resale of the 100 it paid (125 percent)
        Assert.Equal(price, trade.BuyPrice(npc, 0, 0));
    }

    [Fact]
    public void TheNpcsOwnStockKeepsTheHagglersPriceInBothPresets()
    {
        foreach (var preset in new[] { RulePreset.Classic, RulePreset.Fixed })
        {
            var (trade, npc, member, seams) = Make(GameRules.Of(preset));
            seams.Merchant = true;
            member.Abilities[HaggleAbility] = 25;
            npc.NpcStock[0] = Kind;
            npc.NpcPrices[0] = 100;                          // its own price of the kind: nothing was paid
            Assert.Equal(70, trade.BuyPrice(npc, 0, 0));
        }
    }

    [Theory]
    [InlineData(RulePreset.Classic, 5, 6)]                  // 20 asked: (20 - 5) / 10 + 5, a tenth from nothing
    [InlineData(RulePreset.Fixed, 5, 5)]
    [InlineData(RulePreset.Classic, -3, -1)]
    [InlineData(RulePreset.Fixed, -3, 0)]
    public void APoorNpcPaysItsPurse(RulePreset preset, int purse, int price)
    {
        var (trade, npc, _, _) = Make(GameRules.Of(preset));
        npc.Mind!.Purse = purse;
        Assert.Equal(price, trade.SellPrice(npc.Mind, 0, 0));
    }

    [Theory]
    [InlineData(RulePreset.Classic, true, Kind)]
    [InlineData(RulePreset.Fixed, true, -Kind)]
    [InlineData(RulePreset.Classic, false, Kind)]
    [InlineData(RulePreset.Fixed, false, Kind)]
    public void AQuestGiftIsKeptOtherGiftsAreResold(RulePreset preset, bool questGift, int stocked)
    {
        var (trade, npc, member, _) = Make(GameRules.Of(preset), questGift);
        Assert.True(trade.Give(NpcSlot, 0, 0));
        Assert.Equal(0, member.Items[0].Id);
        Assert.Equal(stocked, npc.NpcStock[0]);
    }

    // a kind with its own fire resistance 40, heft 2 and regeneration 1, as a shop sells it
    private static (PartyMember Member, ItemKind Kind) ShopItem()
    {
        var kind = new ItemKind { Category = ItemKind.Weapon, Price = 100, Heft = 2, Regeneration = 1 };
        kind.Resistances[1] = 40;
        var member = new PartyMember();
        member.Items[0].Id = 1;
        member.Items[0].Resistances[1] = 40;
        member.Items[0].Heft = 2;
        member.Items[0].Regeneration = 1;
        return (member, kind);
    }

    [Theory]
    [InlineData(RulePreset.Classic, 5)]                     // fire 2, heft 2, regeneration 1: the kind's own counted as added
    [InlineData(RulePreset.Fixed, 0)]
    public void ASaleCountsOnlyTheAddedEnchantments(RulePreset preset, int total)
    {
        var (member, kind) = ShopItem();
        Assert.Equal(total, ItemEnchants.Count(member, kind, 0, new int[ItemEnchants.Kinds], GameRules.Of(preset)));
    }

    [Theory]
    [InlineData(RulePreset.Classic, 24, ItemEnchants.Spell)]
    [InlineData(RulePreset.Classic, 35, ItemEnchants.Spell)]
    [InlineData(RulePreset.Fixed, 24, 1)]
    [InlineData(RulePreset.Fixed, 35, 2)]
    [InlineData(RulePreset.Fixed, 76, ItemEnchants.Spell)]
    public void AnAddedSpellCountsUnderItsOwnKind(RulePreset preset, short spell, int counted)
    {
        var (member, _) = ShopItem();
        var kind = new ItemKind { Category = ItemKind.Weapon, Price = 100 };
        member.Items[0].Resistances[1] = 0;
        member.Items[0].Heft = 0;
        member.Items[0].Regeneration = 0;
        member.Items[0].Spell = spell;
        var counts = new int[ItemEnchants.Kinds];
        Assert.Equal(1, ItemEnchants.Count(member, kind, 0, counts, GameRules.Of(preset)));
        Assert.Equal(1, counts[counted]);
    }
}
