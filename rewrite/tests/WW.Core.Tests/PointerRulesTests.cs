using WW.Core.Interface;
using WW.Core.PartyMovement;
using Xunit;

namespace WW.Core.Tests;

/// <summary>
/// The pointer's picture by what a click does, against the original's rules as the original behaves (SetActionCursor_, TargetPointerType_, DrawTargetName_,
/// d6spoke.c): a function test where the rule is the original's, through a table of facts.
/// </summary>
public sealed class PointerRulesTests
{
    private const uint Creature = 0x20000000, Item = 0x40000000, Trapped = 0x02000000, Prop = 0x08000000, Entity = 0x80000000, ShipPart = 0x04000000;
    private const int Spell = 0x10, Use = 0x11, Fight = 0x15, Guard = 0x1E, Give = 0x1F, Talk = 0x21, Steal = 0x22, Shop = 0x23, Inspect = 0x24, Special = 0x46, Map = 0x47;

    [Theory]
    [InlineData(Fight, 0, GamePointer.Fight)]
    [InlineData(Spell, 0, GamePointer.Sorcery)]
    [InlineData(Use, 0, GamePointer.Use)]
    [InlineData(Guard, 0, GamePointer.Drag)]
    [InlineData(Give, 0, GamePointer.Give)]
    [InlineData(Talk, 0, GamePointer.Talk)]
    [InlineData(Steal, 0, GamePointer.Thief)]
    [InlineData(Inspect, 0, GamePointer.Thief)]
    [InlineData(Shop, 0, GamePointer.Point)]
    [InlineData(Map, 0, GamePointer.Point)]
    [InlineData(Special, 0, GamePointer.Breath)]
    [InlineData(Special, 1, GamePointer.Gaze)]
    [InlineData(Special, 2, GamePointer.Curse)]
    [InlineData(Special, 3, GamePointer.Vampire)]
    [InlineData(Special, 4, GamePointer.Hide)]
    [InlineData(0x12, 0, GamePointer.Fight)]
    [InlineData(0x20, 0, GamePointer.Fight)]
    public void TheReadyModeChoosesThePointer(int mode, int special, GamePointer pointer) => Assert.Equal(pointer, PointerRules.Action(mode, special));

    [Fact]
    public void AHostileActionOnAMonsterIsRedAndAKindOneBlue()
    {
        var facts = new Facts { Mode = Fight };
        Assert.Equal(0, PointerRules.TargetType(facts, 0, Creature | 9, out _));
        facts.Mode = Talk;                                         // the talk is a kind action
        Assert.Equal(1, PointerRules.TargetType(facts, 0, Creature | 9, out _));
        facts.Mode = Spell;
        facts.SpellRow = 3;
        facts.Targetings[3] = 2;                                   // a heal
        Assert.Equal(1, PointerRules.TargetType(facts, 0, Creature | 9, out _));
        facts.Targetings[3] = 9;                                   // a trap or lock spell: never on a creature
        Assert.Equal(3, PointerRules.TargetType(facts, 0, Creature | 9, out _));
        facts.SpellRow = 1000;                                     // a creature's own spell row: kind
        Assert.Equal(1, PointerRules.TargetType(facts, 0, Creature | 9, out _));
    }

    [Fact]
    public void SafeModeForbidsStrikingAMemberAndAnNpcAtPeace()
    {
        var facts = new Facts { Mode = Fight, SafeMode = 1 };
        Assert.Equal(2, PointerRules.TargetType(facts, 0, Creature | 2, out var peace));
        Assert.True(peace);
        facts.Creatures[9] = new TargetCreature(0, 0, 0, NpcAtPeace: true);
        Assert.Equal(2, PointerRules.TargetType(facts, 0, Creature | 9, out peace));
        Assert.True(peace);
        facts.SafeMode = 0;
        Assert.Equal(0, PointerRules.TargetType(facts, 0, Creature | 9, out peace));
        Assert.False(peace);
    }

    [Fact]
    public void TheMemberItselfAndTheReadyTargets()
    {
        var facts = new Facts { Mode = Spell, SpellRow = 3 };
        facts.Targetings[3] = 4;                                   // a buff
        Assert.Equal(1, PointerRules.TargetType(facts, 0, Creature | 0, out _));
        facts.ReadyTargets[0] = 1;                                 // the spell is not for its caster
        Assert.Equal(3, PointerRules.TargetType(facts, 0, Creature | 0, out _));
        facts.ReadyTargets[0] = 2;                                 // nothing to aim at
        Assert.Equal(3, PointerRules.TargetType(facts, 0, Creature | 4, out _));
    }

    [Fact]
    public void OnlyTheGuardTheStealAndARaiseReachTheDead()
    {
        var facts = new Facts { Mode = Fight };
        facts.Creatures[9] = new TargetCreature(0, 0, 3, false);
        Assert.Equal(2, PointerRules.TargetType(facts, 0, Creature | 9, out _));
        facts.Mode = Steal;
        Assert.Equal(0, PointerRules.TargetType(facts, 0, Creature | 9, out _));
        facts.Mode = Guard;                                        // the guard drags the dead, not the living (state 0) nor state 2
        Assert.Equal(1, PointerRules.TargetType(facts, 0, Creature | 9, out _));
        facts.Creatures[9] = new TargetCreature(0, 0, 0, false);
        Assert.Equal(3, PointerRules.TargetType(facts, 0, Creature | 9, out _));
        facts.Mode = Spell;
        facts.SpellRow = 5;
        facts.Targetings[5] = 5;                                   // a resurrection
        facts.Creatures[9] = new TargetCreature(0, 0, 4, false);
        Assert.Equal(1, PointerRules.TargetType(facts, 0, Creature | 9, out _));
    }

    [Fact]
    public void ShipsMountsWrecksItemsPropsAndDoors()
    {
        var facts = new Facts { Mode = Fight };
        facts.Creatures[9] = new TargetCreature(0x40, 0, 0, false);
        Assert.Equal(1, PointerRules.TargetType(facts, 0, Creature | 9, out _));
        Assert.Equal(1, PointerRules.TargetType(facts, 0, ShipPart | 9, out _));
        facts.Creatures[9] = new TargetCreature(0x80, 0, 0, false);
        Assert.Equal(3, PointerRules.TargetType(facts, 0, Creature | 9, out _));
        Assert.Equal(3, PointerRules.TargetType(facts, 0, ShipPart | 9, out _));
        facts.Creatures[9] = new TargetCreature(2, 0, 0, false);
        Assert.Equal(1, PointerRules.TargetType(facts, 0, Creature | 9, out _));
        Assert.Equal(1, PointerRules.TargetType(facts, 0, Item | 7, out _));
        Assert.Equal(3, PointerRules.TargetType(facts, 0, Item | Trapped | 7, out _));
        Assert.Equal(1, PointerRules.TargetType(facts, 0, Entity | 0x10003, out _));
        facts.Props[4] = new PropKind(0x10, 0, 0);                 // a box
        Assert.Equal(1, PointerRules.TargetType(facts, 0, Prop | 4, out _));
        facts.Props[4] = new PropKind(0, 0x40, 0);
        Assert.Equal(0, PointerRules.TargetType(facts, 0, Prop | 4, out _));
        facts.Props[4] = new PropKind(0, 0, 0);                    // a prop nothing can be done to
        Assert.Equal(3, PointerRules.TargetType(facts, 0, Prop | 4, out _));
        facts.Mode = Guard;
        Assert.Equal(1, PointerRules.TargetType(facts, 0, Prop | 4, out _));
    }

    [Fact]
    public void AReadiedItemsSpellDecidesItsKind()
    {
        var facts = new Facts { Mode = Use, ItemSlot = 2 };
        Assert.Equal(0, PointerRules.TargetType(facts, 0, Creature | 9, out _));    // no item there: a hostile use
        facts.Items[2] = (40, 77);
        facts.SpellRows[77] = 6;
        facts.Targetings[6] = 3;                                   // a cure
        Assert.Equal(1, PointerRules.TargetType(facts, 0, Creature | 9, out _));
    }

    [Fact]
    public void TheWorldsPointerTargetHoldOffAndMode()
    {
        var facts = new Facts { Mode = Talk };
        Assert.Equal(GamePointer.BlueTarget, PointerRules.World(facts, 0, Creature | 9, holdMode: 0, outsideView: false));
        Assert.Equal(GamePointer.Look, PointerRules.World(facts, 0, Creature | 9, holdMode: 1, outsideView: false));
        Assert.Equal(GamePointer.Walk, PointerRules.World(facts, 0, 0, holdMode: 2, outsideView: false));
        Assert.Equal(GamePointer.Point, PointerRules.World(facts, 0, 0, holdMode: 0, outsideView: true));
        Assert.Equal(GamePointer.Talk, PointerRules.World(facts, 0, 0, holdMode: 0, outsideView: false));
        Assert.True(PointerRules.OutsideView(99, 10, 0));
        Assert.True(PointerRules.OutsideView(300, 374, 0));
        Assert.False(PointerRules.OutsideView(300, 300, 0));
        Assert.True(PointerRules.OutsideView(300, 300, 1));
    }

    // a table of the facts the rules read
    private sealed class Facts : IPointerFacts
    {
        public int Mode;
        public int Special { get; set; }
        public int SpellRow = -1;
        public int ItemSlot = -1;
        public int[] ReadyTargets { get; } = new int[6];
        public Dictionary<int, int> Targetings { get; } = [];
        public Dictionary<int, int> SpellRows { get; } = [];
        public Dictionary<int, (int, int)> Items { get; } = [];
        public Dictionary<int, TargetCreature> Creatures { get; } = [];
        public Dictionary<int, PropKind> Props { get; } = [];

        public int SafeMode { get; set; }

        public bool SafeModeOverride => false;

        public int ReadyMode(int member) => Mode;

        public int SpecialOperation(int member) => Special;

        public int ReadyTarget(int member) => ReadyTargets[member];

        public int ReadySpellRow(int member) => SpellRow;

        public int ReadyItemSlot(int member) => ItemSlot;

        public (int Kind, int Spell) Item(int member, int slot) => Items.TryGetValue(slot, out var item) ? item : (0, 0);

        public int ItemSpellRow(int spellId) => SpellRows.TryGetValue(spellId, out var row) ? row : -1;

        public int Targeting(int row) => Targetings.TryGetValue(row, out var t) ? t : 0;

        public TargetCreature Creature(int slot) => Creatures.TryGetValue(slot, out var c) ? c : default;

        public PropKind? Prop(int objectSlot) => Props.TryGetValue(objectSlot, out var p) ? p : null;
    }
}
