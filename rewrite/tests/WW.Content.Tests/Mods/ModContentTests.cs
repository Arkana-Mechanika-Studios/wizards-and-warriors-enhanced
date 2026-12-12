using WW.Content.ExeTables;
using WW.Content.Mods;
using WW.Content.Records;
using WW.Core.RuleSets;
using Xunit;

namespace WW.Content.Tests.Mods;

/// <summary>
/// A mod's content (<see cref="ModContent"/>): the tables' layouts cover every byte of a record once; a mod's values compile into changes by record and field
/// and rule parameters, and every value this version does not know is refused with a sentence; two mods setting one field clash; the changes are laid into
/// the game's files as they are read (<see cref="ModContent.Apply"/>), so the readers see them. The game-file cases use the player's files (NOT RUN without).
/// </summary>
// new: tests ModTables, ModField, ModContent
public sealed class ModContentTests
{
    private const string Items = "data/items.json", Rules = "rules.json";

    [Fact]
    public void EveryDataTableCoversEachByteOfItsRecordOnceWithUniqueNames()
    {
        foreach (var table in ModTables.All.Where(t => t.Place == TablePlace.DataFile || t.Name is "spells" or "shops" or "experience"))
        {
            var at = 0;
            foreach (var field in table.Fields)
            {
                Assert.Equal(at, field.Offset);
                at += field.Size;
            }
            Assert.Equal(table.Stride, at);
            Assert.Equal(table.Fields.Count, table.Fields.Select(f => f.Name).Distinct().Count());
        }
        Assert.Equal(32, ModTables.ClassSkills.Fields.Count);
        Assert.Equal(("sword", 15, "fiendcraft"), (ModTables.ClassSkills.Fields[0].Name, ModTables.ClassSkills.Fields[0].Offset, ModTables.ClassSkills.Field("fiendcraft")!.Name));
        Assert.Contains(ModTables.Items.Fields, f => f.Name == "raw.0x38" && f.Size == 4);
        Assert.Equal(["items", "monsters", "treasureLists", "spells", "shops", "experience", "classSkills"], ModTables.All.Select(t => t.Name));
    }

    [Fact]
    public void AModsValuesCompileIntoChangesAndParameters()
    {
        var problems = new List<string>();
        var content = ModContent.Compile(
        [
            new(Items, "items/163/name", "Topaz Gem"), new(Items, "items/163/price", 200L), new("data/monsters.json", "monsters/223/equipment.3.item", 12L),
            new(Rules, "experience/4/firstLevel", 1500L), new(Rules, "classSkills/6/vinecraft", 1L), new(Rules, "spellLevel", "skill-less-2"),
            new(Rules, "skillPicks", "intelligence-and-level"), new(Rules, "quickLearnerBonus", 15L),
            new(Rules, "encounters/many/walk", 2048L), new(Rules, "encounters/many/calmMs", 144000L), new(Rules, "encounters/many/rollMs", 4000L),
        ], problems);
        Assert.Empty(problems);
        Assert.Equal(5, content.Changes.Count);
        Assert.Equal((SpellLevelRule?)SpellLevelRule.SkillLessTwo, content.Rules.SpellLevel);
        Assert.Equal((SkillPicksRule?)SkillPicksRule.IntelligenceAndLevel, content.Rules.SkillPicks);
        Assert.Equal(15, content.Rules.QuickLearnerBonus);
        Assert.Equal([null, null, new EncounterTimers(2048, 144000, 4000)], content.Rules.Encounters);
        Assert.Equal(["items/163/name", "items/163/price", "monsters/223/equipment.3.item", "experience/4/firstLevel", "classSkills/6/vinecraft",
            "spellLevel", "skillPicks", "quickLearnerBonus", "encounters/many"], content.Keys);
    }

    [Theory]
    [InlineData(Items, "weapons/1/price", 1L, "there is no table weapons")]
    [InlineData(Items, "items/0/price", 1L, "names no record of items (they are 1 to 857; a mod changes records, it adds none)")]
    [InlineData(Items, "items/858/price", 1L, "names no record of items")]
    [InlineData(Items, "items/1/cost", 1L, "names no field of items")]
    [InlineData(Items, "items/1", 1L, "is not a field of a record")]
    [InlineData(Items, "items/1/weight", 40000L, "is 40000, outside -32768 to 32767")]
    [InlineData(Items, "items/1/weight", "heavy", "is to be a whole number")]
    [InlineData(Items, "items/1/name", "A name much longer than 21", "is longer than 22 letters")]
    [InlineData(Items, "items/1/name", "Épée", "outside printable ASCII")]
    [InlineData(Items, "items/1/raw.0x38", "00", "is to be 8 hexadecimal digits")]
    [InlineData(Items, "experience/1/growth", 1L, "the table experience belongs in rules.json")]
    [InlineData(Rules, "items/1/price", 1L, "the table items belongs in a file under data/")]
    [InlineData(Rules, "spellLevel", "quarter", "is to be one of \"half-skill\", \"skill-less-2\"")]
    [InlineData(Rules, "skillPicks", 3L, "is to be one of")]
    [InlineData(Rules, "quickLearnerBonus", 5000L, "is to be a whole number from 0 to 1000")]
    [InlineData(Rules, "encounters/often/walk", 1L, "is not a timer")]
    [InlineData(Rules, "encounters/few/walk", 0L, "is to be a whole number from 1 up")]
    [InlineData(Rules, "scripts", "x", "is not a rule parameter")]
    [InlineData(Rules, "classSkills/15/sword", 1L, "names no record of classSkills (they are 0 to 14")]
    public void AValueThisVersionDoesNotKnowIsRefusedWithASentence(string file, string path, object value, string problem)
    {
        var problems = new List<string>();
        _ = ModContent.Compile([new(file, path, value)], problems);
        Assert.Contains(problems, p => p.StartsWith($"{file}: {path} ", StringComparison.Ordinal) && p.Contains(problem, StringComparison.Ordinal));
    }

    [Fact]
    public void AFieldSetTwiceAndTimersSetInPartAreRefused()
    {
        var problems = new List<string>();
        _ = ModContent.Compile([new(Items, "items/5/price", 1L), new("data/more.json", "items/5/price", 2L), new(Rules, "encounters/few/walk", 100L)], problems);
        Assert.Equal(["data/more.json: items/5/price is set twice (also in data/items.json)",
            "rules.json: encounters/few sets some of its timers, not all three (walk, calmMs, rollMs)"], problems);
    }

    [Fact]
    public void TwoModsSettingOneFieldOrParameterClashAndOthersCombine()
    {
        var a = Compiled(new(Items, "items/163/name", "Topaz Gem"), new(Rules, "skillPicks", "intelligence-and-level"));
        var b = Compiled(new(Items, "items/163/name", "Topaz"), new(Items, "items/163/price", 5L), new(Rules, "skillPicks", "level-or-intelligence"));
        var c = Compiled(new ModSetting(Items, "items/164/name", "Amethyst"));
        Assert.Equal(["A and B both change items 163 name, skillPicks"], ModContent.Clashes([("A", a), ("B", b), ("C", c)]));
        Assert.Empty(ModContent.Clashes([("A", a), ("C", c)]));
        var many = Compiled([.. Enumerable.Range(1, 8).Select(i => new ModSetting(Items, $"items/{i}/price", 1L))]);
        var more = Compiled([.. Enumerable.Range(1, 8).Select(i => new ModSetting(Items, $"items/{i}/price", 2L))]);
        Assert.Equal(["X and Y both change items 1 price, items 2 price, items 3 price, items 4 price, items 5 price and 3 more"],
            ModContent.Clashes([("X", many), ("Y", more)]));
    }

    /// <summary>Two mods that set a field or a parameter to the same value combine: no clash, an overlap the checker notes.</summary>
    [Fact]
    public void TwoModsSettingAFieldToTheSameValueCombine()
    {
        var a = Compiled(new(Items, "items/163/name", "Topaz Gem"), new(Items, "items/163/price", 5L), new(Rules, "skillPicks", "intelligence-and-level"),
            new(Rules, "encounters/few/walk", 1L), new(Rules, "encounters/few/calmMs", 2L), new(Rules, "encounters/few/rollMs", 3L));
        var b = Compiled(new(Items, "items/163/name", "Topaz Gem"), new(Items, "items/163/price", 6L), new(Rules, "skillPicks", "intelligence-and-level"),
            new(Rules, "encounters/few/walk", 1L), new(Rules, "encounters/few/calmMs", 2L), new(Rules, "encounters/few/rollMs", 3L));
        Assert.Equal(["A and B both change items 163 price"], ModContent.Clashes([("A", a), ("B", b)]));
        Assert.Equal(["A and B both set items 163 name, skillPicks, encounters few to the same value"], ModContent.Overlaps([("A", a), ("B", b)]));
        var same = Compiled(new ModSetting(Items, "items/163/name", "Topaz Gem"));
        Assert.Empty(ModContent.Clashes([("A", a), ("S", same)]));
        Assert.Equal((object)"Topaz Gem", a.ValueOf("items/163/name"));
        Assert.Equal(new EncounterTimers(1, 2, 3), a.ValueOf("encounters/few"));
        Assert.Null(same.ValueOf("skillPicks"));
    }

    /// <summary>
    /// A mod's shop lists: the shops' first stocks (numbered 1 pawn shop to 5 shipyard), each an array of its own in the program; the stock files of the shops
    /// it changes are the ones a new game (or the mod's first load) starts afresh.
    /// </summary>
    [Fact]
    public void AModsShopListsAreLaidIntoTheProgramsFirstStocks()
    {
        var exe = GameFiles.Find("deep6.exe");
        var mod = Compiled(new("data/shops.json", "shops/4/stock.0.item", 164L), new("data/shops.json", "shops/4/stock.0.count", 7L),
            new("data/shops.json", "shops/5/stock.0.item", 0L));
        Assert.Equal(["D6SMIT00.DAT", "D6SMIT01.DAT", "D6SMIT02.DAT", "D6YARD00.DAT", "D6YARD01.DAT", "D6YARD02.DAT"], ModTables.StockFilesOf(mod.Changes));
        Assert.Empty(ModTables.StockFilesOf(Compiled(new ModSetting(Items, "items/1/price", 1L)).Changes));
        var problems = new List<string>();
        _ = ModContent.Compile([new("data/shops.json", "shops/6/stock.0.item", 1L), new("rules.json", "shops/1/stock.0.item", 1L)], problems);
        Assert.Equal(2, problems.Count);
        if (exe.Count == 0)
        {
            return;
        }
        var (before, after) = (ExeImage.Open(File.ReadAllBytes(exe[0])), ExeImage.Open(ModContent.Apply("deep6.exe", File.ReadAllBytes(exe[0]), [("M", mod)])));
        Assert.Equal(((short)164, 7), (after.ReaderAt(0x5D97EC, 8).ReadInt16(), Count(after, 0x5D97EC)));
        Assert.Equal(0, after.ReaderAt(0x5EFDD8, 2).ReadInt16());
        Assert.NotEqual(0, before.ReaderAt(0x5EFDD8, 2).ReadInt16());
        Assert.Equal(before.ReaderAt(0x5EEA04, 8).ReadInt16(), after.ReaderAt(0x5EEA04, 8).ReadInt16());

        static int Count(ExeImage image, uint at)
        {
            var reader = image.ReaderAt(at + 4, 4);
            return reader.ReadInt32();
        }
    }

    [Fact]
    public void ChangesAreLaidIntoADataFileByRecordAndField()
    {
        var file = new byte[3 * 0x3C];
        BitConverter.GetBytes(2).CopyTo(file, 0);
        var mod = Compiled(new("data/t.json", "treasureLists/2/name", "Hoard"), new("data/t.json", "treasureLists/2/ranges.9.last", -3L));
        var before = (byte[])file.Clone();
        var changed = ModContent.Apply("d6trlist.dat", file, [("M", mod)]);
        Assert.NotSame(file, changed);
        Assert.Equal(before, file);
        var lists = TreasureListDatabase.Parse(changed);
        Assert.Equal(("", "Hoard", (short)-3), (lists.Records[0].Name, lists.Records[1].Name, lists.Records[1].Ranges[9].Last));
        Assert.Same(file, ModContent.Apply("D6ITEM.DAT", file, [("M", mod)]));
        var beyond = Compiled(new ModSetting("data/t.json", "treasureLists/3/name", "Gone"));
        Assert.Equal("M changes treasureLists record 3, but D6TRLIST.DAT holds 2 records of 60 bytes",
            Assert.Throws<ContentFormatException>(() => ModContent.Apply("D6TRLIST.DAT", file, [("M", beyond)])).Message);
    }

    [Fact]
    public void TheReadersSeeAModsChangesToTheGameFilesAndTheProgramsTables()
    {
        var (items, exe) = (GameFiles.Find("D6ITEM.DAT"), GameFiles.Find("deep6.exe"));
        if (items.Count == 0 || exe.Count == 0)
        {
            return;
        }
        var mod = Compiled(new(Items, "items/816/name", "Cursed Rapier -1"), new(Items, "items/5/damage.sides", 9L), new(Items, "items/5/resistances.3", 20L),
            new(Rules, "experience/2/growth", 777L), new(Rules, "classSkills/0/vinecraft", 1L), new("data/spells.json", "spells/1/manaCost", 42L));
        var item = ItemDatabase.Parse(ModContent.Apply("D6ITEM.DAT", File.ReadAllBytes(items[0]), [("M", mod)]));
        Assert.Equal(("Cursed Rapier -1", 9, (byte)20), (item.Records[815].Name, item.Records[4].Damage.Sides, item.Records[4].Resistances[3]));
        var plain = File.ReadAllBytes(exe[0]);
        var changed = ModContent.Apply("deep6.exe", plain, [("M", mod)]);
        var (before, after) = (ExeImage.Open(plain), ExeImage.Open(changed));
        Assert.Equal(777, CharacterExeTables.Read(after).Growth[2]);
        Assert.Equal(CharacterExeTables.Read(before).FirstLevel, CharacterExeTables.Read(after).FirstLevel);
        Assert.False(CreationExeTables.Read(before).CanTrain(15, 0));
        Assert.True(CreationExeTables.Read(after).CanTrain(15, 0));
        Assert.Equal(42, SpellTableReader.Read(after)[0].ManaCost);
    }

    private static ModContent Compiled(params ModSetting[] settings)
    {
        var problems = new List<string>();
        var content = ModContent.Compile(settings, problems);
        Assert.Empty(problems);
        return content;
    }
}
