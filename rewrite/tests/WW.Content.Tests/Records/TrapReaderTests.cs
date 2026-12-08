using WW.Content.Records;
using WW.Core.Items;

namespace WW.Content.Tests.Records;

/// <summary>Every level's locks and traps read from the real files have the states, kinds and chances the trap rules assume.</summary>
// new: content tests of TrapReader
public sealed class TrapReaderTests
{
    [Fact]
    public void EveryLevelsTrapsAreReadable()
    {
        var read = 0;
        for (var spoke = 0; spoke < 10; spoke++)
        {
            var files = GameFiles.Find($"D6TRAP{spoke:D2}.DAT");
            if (files.Count == 0)
            {
                continue;
            }
            foreach (var t in TrapReader.Read(File.ReadAllBytes(files[0])))
            {
                var at = $"spoke {spoke} object {t.ObjectId}";
                Assert.True(t.State is Trap.Open or Trap.Undecided or Trap.Decided, $"{at} state {t.State}");
                Assert.True(t.Kinds >= 0 && t.Kinds < 1 << Trap.KindCount, $"{at} kinds {t.Kinds:x}");
                Assert.True(t.AbsentChance <= 100 && t.MonsterChance <= 100, $"{at} chances");
                Assert.True(t.MonsterKind is 0 or 1 or 2, $"{at} monster kind {t.MonsterKind}");
                read++;
            }
        }
        Assert.True(GameFiles.Directory is null || read > 0);
    }

    /// <summary>
    /// The shipped boxes do hold chest monsters: an untrapped box with a chance and a monster record lets it out when first touched (FixTheTrap_). 44 boxes
    /// of spokes 1, 4, 5, 6, 7 and 8 have one at 100 percent; spoke 4's object 100050 holds record 171 of kind 1, spoke 1's object 100406 record 268 of kind 2.
    /// </summary>
    [Fact]
    public void TheShippedBoxesHoldChestMonsters()
    {
        var monsters = new List<(int Spoke, Trap Trap)>();
        for (var spoke = 0; spoke <= 12; spoke++)
        {
            var files = GameFiles.Find($"D6TRAP{spoke:D2}.DAT");
            if (files.Count == 0)
            {
                continue;
            }
            monsters.AddRange(TrapReader.Read(File.ReadAllBytes(files[0])).Where(t => t.Kinds == 0 && t.MonsterChance > 0 && t.MonsterType > 0).Select(t => (spoke, t)));
        }
        if (GameFiles.Directory is null)
        {
            return;
        }
        Assert.Equal(44, monsters.Count);
        Assert.All(monsters, m => Assert.Equal(100, m.Trap.MonsterChance));
        Assert.Equal([1, 4, 5, 6, 7, 8], monsters.Select(m => m.Spoke).Distinct());
        Assert.Contains(monsters, m => m.Spoke == 4 && m.Trap.ObjectId == 100050 && m.Trap.MonsterType == 171 && m.Trap.MonsterKind == 1);
        Assert.Contains(monsters, m => m.Spoke == 1 && m.Trap.ObjectId == 100406 && m.Trap.MonsterType == 268 && m.Trap.MonsterKind == 2);
    }
}
