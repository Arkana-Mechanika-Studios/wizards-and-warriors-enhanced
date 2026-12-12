using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.RuleSets;
using WW.Core.Events;
using WW.Core.Physics;
using WW.Core.Scripts;
using WW.Core.Screens;
using WW.Core.World;
using Xunit;

namespace WW.Core.Tests;

/// <summary>
/// The pouch that holds items (switch 2.2.4, Fixed): small things only, a grid of 8 by 2 cells, the
/// contents weigh in full, an NPC does not buy a pouch that holds something, and a pouch dropped in a town gives up its contents with it. Classic keeps the
/// original's pouch, which holds nothing.
/// </summary>
// new: tests PouchRules, Inventory.Contents, Inventory.Load, Inventory.Empty and NpcTrade.Sell under both presets
public sealed class PouchRulesTests
{
    private const short Pouch = 1, Potion = 2, Sword = 3, Wand = 4, Ring = 5, Arrows = 6, Torch = 7, Staff = 8;

    private static readonly ItemKind[] Kinds =
    [
        new(),
        new() { Category = ItemKind.Resource, Weight = 1, Flags = 0x3802 },
        new() { Category = 7, Weight = 5, Flags = ItemKind.Stacks, Icon = 0 },
        new() { Category = ItemKind.Weapon, WeaponKind = ItemKind.CloseWeapon, Weight = 40, Icon = 1 },
        new() { Category = ItemKind.Weapon, WeaponKind = ItemKind.CloseWeapon, Spell = 12, Weight = 10, Icon = 2 },
        new() { Category = ItemKind.Jewelry, Weight = 1, Icon = 0 },
        new() { Category = ItemKind.Ammunition, Weight = 1, Flags = ItemKind.Stacks, Icon = 0 },
        new() { Category = ItemKind.Clothing, Weight = 10, Icon = 0 },
        new() { Category = 10, Weight = 30, Icon = 3 },
    ];

    // icon 0 one cell, 1 a sword (1 x 4), 2 a wand (1 x 2), 3 a staff (1 x 6)
    private static readonly IconSize[] Icons = [new(1, 1), new(1, 4), new(1, 2), new(1, 6)];

    private static IconSize Icon(int kind) => Icons[Kinds[kind].Icon];

    private static (Inventory Inventory, PartyMember Member, PouchContents Pouches) Make(GameRules rules)
    {
        var member = new PartyMember();
        var maker = new ItemMaker(Kinds, _ => 0);
        var equipment = new Equipment(maker, Icons, [], null, null);
        var pouches = new PouchContents();
        member.Items[1].Id = Pouch;
        var inventory = new Inventory(maker, equipment, Icons, [member], null, new GameRandom(1), null!) { GameRules = rules, Pouches = pouches };
        return (inventory, member, pouches);
    }

    private static InventoryItem Item(short kind, int charges = 1) => new() { Id = kind, Charges = charges };

    [Fact]
    public void SmallThingsGoInAndWornOrWieldedThingsGoldAndPouchesDoNot()
    {
        Assert.True(PouchRules.Takes(Kinds[Potion]));
        Assert.False(PouchRules.Takes(Kinds[Ring]));                // worn: jewellery stays out
        Assert.True(PouchRules.Takes(Kinds[Wand]));                 // a close weapon that casts a spell
        Assert.True(PouchRules.Takes(Kinds[Staff]));                // its icon, not its kind, keeps it out (FreeCell below)
        Assert.False(PouchRules.Takes(Kinds[Sword]));
        Assert.False(PouchRules.Takes(Kinds[Arrows]));
        Assert.False(PouchRules.Takes(Kinds[Torch]));
        Assert.False(PouchRules.Takes(Kinds[Pouch]));
        Assert.False(PouchRules.Takes(new ItemKind { Category = ItemKind.Armor }));
        Assert.False(PouchRules.Takes(new ItemKind { Category = ItemKind.Shield }));
        Assert.False(PouchRules.Takes(new ItemKind { Category = ItemKind.Gold }));
    }

    [Fact]
    public void TheGridIsEightByTwoAndAnIconFitsInsideItOnFreeCells()
    {
        List<PouchItem> items = [new(0, Item(Potion)), new(1, Item(Wand))];       // the wand at column 1 covers rows 0 and 1
        var grid = PouchRules.Grid(items, Icon);
        Assert.Equal(16, grid.Length);
        Assert.Equal([0, 1, -1, -1, -1, -1, -1, -1, -1, 1, -1, -1, -1, -1, -1, -1], grid);
        Assert.False(PouchRules.Fits(grid, 0, Icon(Ring)));
        Assert.False(PouchRules.Fits(grid, 9, Icon(Ring)));
        Assert.True(PouchRules.Fits(grid, 8, Icon(Ring)));
        Assert.False(PouchRules.Fits(grid, 10, Icon(Wand)));                      // the second row: no room below
        Assert.Equal(2, PouchRules.FreeCell(grid, Icon(Wand)));
        Assert.Equal(-1, PouchRules.FreeCell(grid, Icon(Staff)));                 // six rows high
        Assert.Equal(-1, PouchRules.FreeCell(grid, Icon(Sword)));
        Assert.Equal(-1, PouchRules.FreeCell(Enumerable.Repeat(0, 16).ToArray(), Icon(Ring)));
    }

    [Theory]
    [InlineData(RulePreset.Classic, 1)]
    [InlineData(RulePreset.Fixed, 1 + 5 + 3)]
    public void TheContentsWeighInFullInFixed(RulePreset preset, int load)
    {
        var (inventory, member, pouches) = Make(GameRules.Of(preset));
        pouches.Open(member.Items[1]).AddRange([new(0, Item(Potion)), new(1, Item(Arrows, 3))]);
        Assert.Equal(load, inventory.Load(member));
        Assert.Equal(preset == RulePreset.Fixed ? 2 : 0, inventory.Contents(member.Items[1]).Count);
        Assert.Empty(inventory.Contents(member.Items[0]));                        // an empty slot holds nothing
    }

    [Fact]
    public void APouchEmptiedGivesItsContentsAndItsKeyUp()
    {
        var (inventory, member, pouches) = Make(GameRules.Fixed);
        var pouch = member.Items[1];
        pouches.Open(pouch).Add(new(3, Item(Ring)));
        var key = pouch.PouchKey;
        var left = inventory.Empty(pouch);
        Assert.Equal(Ring, Assert.Single(left).Item.Id);
        Assert.Equal(PouchContents.None, pouch.PouchKey);
        Assert.False(pouches.ByKey.ContainsKey(key));
        Assert.Empty(inventory.Empty(pouch));
        // Classic: a pouch holds nothing, so nothing leaves it
        var (classic, m2, p2) = Make(GameRules.Classic);
        p2.Open(m2.Items[1]).Add(new(0, Item(Ring)));
        Assert.Empty(classic.Empty(m2.Items[1]));
        Assert.Single(p2.Of(m2.Items[1]));
    }

    private sealed class TradeSeams : INpcTradeSeams, ITraitQueries
    {
        public readonly List<TradeLine> Lines = [];
        public int SalePrice(int member, int kind, int slot) => 10;
        public ITraitQueries Traits => this;
        public bool HasTrait(int mon, int trait) => false;
        public bool TraitUsable(int mon, int trait) => false;
        public void NpcReacts(int npc, int by, int act, int argument) { }
        public void Gold(int member, int amount) { }
        public void GiveItem(int member, int kind) { }
        public void RemoveItem(int member, int slot) { }
        public void TellStock(int npc, int entry, int kind, int price) { }
        public void TellRegisters(int npcNumber, int member) { }
        public void CannotPay(int member) { }
        public void Line(TradeLine line, int member, int kind, int price) => Lines.Add(line);
    }

    [Theory]
    [InlineData(RulePreset.Classic, true, TradeLine.Sold)]
    [InlineData(RulePreset.Fixed, false, TradeLine.PouchNotEmpty)]
    public void AnNpcDoesNotBuyAPouchThatHoldsSomethingInFixed(RulePreset preset, bool sold, TradeLine line)
    {
        var rules = GameRules.Of(preset);
        var (inventory, member, pouches) = Make(rules);
        pouches.Open(member.Items[1]).Add(new(0, Item(Potion)));
        var party = new Party { [0] = member };
        var table = new CreatureTable();
        table[6].Mind = new NpcMind { Number = 40, Purse = 1000 };
        var talk = new NpcTalk(new DialogueTalk(party, new WorldStates(new byte[4096], 0), new short[256]), table, new ObjectWorld(), party, new int[Party.Size]);
        var seams = new TradeSeams();
        var trade = new NpcTrade(talk, Kinds, null!, new GameRandom(1), seams) { GameRules = rules, Pack = inventory };
        Assert.Equal(sold, trade.Sell(6, 0, 1));
        Assert.Equal(line, seams.Lines[^1]);
        // empty, it is sold in Fixed too
        if (!sold)
        {
            inventory.Empty(member.Items[1]);
            Assert.True(trade.Sell(6, 0, 1));
        }
    }

    [Fact]
    public void APouchLeavingTheGameForGoodTakesItsContentsUnlessARecordStillHoldsItsKey()
    {
        var (inventory, member, pouches) = Make(GameRules.Fixed);
        var dropped = member.Items[1].Copy();
        pouches.Open(dropped).Add(new(0, Item(Potion)));
        member.Items[1].PouchKey = dropped.PouchKey;
        var key = dropped.PouchKey;
        inventory.Release(dropped, []);                                         // the member's pouch has the key: kept
        Assert.True(pouches.ByKey.ContainsKey(key));
        member.Items[1].Id = 0;
        var other = dropped.Copy();
        inventory.Release(dropped, [other, null]);                              // another object in the world has it: kept
        Assert.True(pouches.ByKey.ContainsKey(key));
        inventory.Release(dropped, [dropped]);                                  // nothing else: gone
        Assert.False(pouches.ByKey.ContainsKey(key));
        // Classic keeps nothing to release
        var (classic, m2, p2) = Make(GameRules.Classic);
        var gone = m2.Items[1].Copy();
        p2.Open(gone).Add(new(0, Item(Potion)));
        m2.Items[1].Id = 0;
        classic.Release(gone, []);
        Assert.Single(p2.ByKey);
    }

    [Fact]
    public void APouchItemsBoxLendsItThePouchsSlotDividesIntoThePouchAndGathersItsStacks()
    {
        var (inventory, member, pouches) = Make(GameRules.Fixed);
        var pouch = member.Items[1];
        var potions = Item(Potion, 4);
        pouches.Open(pouch).AddRange([new(0, potions), new(5, Item(Potion, 2)), new(6, Item(Ring))]);
        var box = new PouchBoxItem(member, 1, potions, inventory, Icon);

        // a slot rule runs on the potions in the pouch's slot, then the pouch is back
        box.Lend(slot => member.Items[slot].Charges = 3);
        Assert.Equal((3, Pouch), (potions.Charges, pouch.Id));

        // a new place for a divided stack: the first free cell
        var place = box.NewPlace()!;
        Assert.Equal(1, pouches.Of(pouch).Single(p => ReferenceEquals(p.Item, place)).Cell);
        place.Id = 0;
        box.Tidy();                                                             // the empty record leaves
        Assert.Equal(3, pouches.Of(pouch).Count);

        // gathered by the pack's rule: the other potion stack joins, the ring stays
        box.Gather();
        box.Tidy();
        Assert.Equal(5, potions.Charges);
        Assert.Equal([Potion, Ring], pouches.Of(pouch).Select(p => p.Item.Id));
    }
}
