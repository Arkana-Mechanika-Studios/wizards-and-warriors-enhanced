using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.RuleSets;
using WW.Core.World;
using Xunit;

namespace WW.Core.Tests;

/// <summary>
/// The worked example of a rules switch (register 1.1.18c): trap kind 2 picks its spell by the power, which <c>TrapEffect_</c> makes negative, so the
/// original always casts spell 93; Classic keeps that, Fixed picks it by the trap's level (below 4: 93, 4 to 8: 98, 9 and up: 102).
/// </summary>
// new: tests TrapRules.Effect's kind 2 under both presets (TrapEffect_)
public sealed class TrapKindTwoTests
{
    private const int Slot = 12, Member = 2, KindTwo = 2;

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(15)]
    public void ClassicAlwaysCastsSpell93(int level) => Assert.Equal(93, SpellOf(GameRules.Classic, level));

    [Theory]
    [InlineData(0, 93)]
    [InlineData(1, 93)]
    [InlineData(3, 93)]
    [InlineData(4, 98)]
    [InlineData(8, 98)]
    [InlineData(9, 102)]
    [InlineData(15, 102)]
    public void FixedPicksTheSpellByTheTrapsLevel(int level, int spell) => Assert.Equal(spell, SpellOf(GameRules.Fixed, level));

    [Fact]
    public void TheSwitchAloneDecidesNotThePreset()
    {
        Assert.Equal(98, SpellOf(GameRules.Classic.With(RuleSwitches.TrapKindTwoByLevel, true), 5));
        Assert.Equal(93, SpellOf(GameRules.Fixed.With(RuleSwitches.TrapKindTwoByLevel, false), 5));
    }

    [Fact]
    public void TheOtherKindsAreTheSameInBothPresets()
    {
        for (var kind = 1; kind <= 13; kind++)
        {
            if (kind != KindTwo)
            {
                Assert.Equal(SpellOf(GameRules.Classic, 9, kind), SpellOf(GameRules.Fixed, 9, kind));
            }
        }
    }

    [Fact]
    public void TrapRulesMadeWithoutRulesPlayClassic() => Assert.Equal(93, SpellOf(null, 9));

    // the spell row the trap of a kind and level casts at the member under the rules (the spells' rows are their ids)
    private static int SpellOf(GameRules? rules, int level, int kind = KindTwo)
    {
        var (trapRules, seams) = Rules(rules);
        trapRules.Effect(Member, kind, (int)ObjectRef.PropTag | Slot, level);
        return Assert.Single(seams.Spells);
    }

    private static (TrapRules Rules, Seams Seams) Rules(GameRules? rules)
    {
        var objects = new LevelObjects();
        objects.Slots[Slot] = new LevelObject { Place = new Vec3(100f, 100f, 300f) };
        var spells = Enumerable.Range(0, 200).Select(i => new SpellFacts((short)i, 1, 0)).ToList();
        var spellRules = new SpellRules(null!, null!, spells, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!);
        var seams = new Seams();
        var trapRules = new TrapRules([], null!, objects, new CreatureTable(), null!, null!, null!, [], null!, spellRules, null!, null!, new GameRandom(1), seams);
        return (rules is null ? trapRules : new TrapRules([], null!, objects, new CreatureTable(), null!, null!, null!, [], null!, spellRules, null!, null!, new GameRandom(1), seams)
        {
            GameRules = rules,
        }, seams);
    }

    private sealed class Seams : ITrapSeams
    {
        public List<int> Spells { get; } = [];

        public void TrapSpell(int effect, Vec3 from, Vec3 toward, int member, int power, int spellRow) => Spells.Add(spellRow);

        public void Sound(int sound, Vec3 at)
        {
        }

        public void Line(TrapLine line, int member, int kind, bool toPlayer) => throw new InvalidOperationException();

        public void Talk(int member, int cry) => throw new InvalidOperationException();

        public void OpenAnimation(int slot) => throw new InvalidOperationException();

        public void OpenSound(int slot) => throw new InvalidOperationException();

        public void HideLid(int slot) => throw new InvalidOperationException();

        public int ChestMonster(int member, Vec3 place, Vec3 turn, int type) => throw new InvalidOperationException();

        public void ReadyChestMonster(int mon, int sequence) => throw new InvalidOperationException();

        public void AddExtension(int slot, int other, int kind) => throw new InvalidOperationException();

        public void UpdateChestMonster(int slot) => throw new InvalidOperationException();

        public void HitSwitch(int member, int tag, int power) => throw new InvalidOperationException();

        public void RateLine(int member, int tag) => throw new InvalidOperationException();

        public void StartDisarming(int member) => throw new InvalidOperationException();

        public IReadOnlyList<TreasureEntry> TreasureRecord(int record) => throw new InvalidOperationException();
    }
}
