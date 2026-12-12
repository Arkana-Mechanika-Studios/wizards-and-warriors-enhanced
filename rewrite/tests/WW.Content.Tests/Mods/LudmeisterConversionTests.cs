using WW.Content.ExeTables;
using WW.Content.Mods;
using WW.TestSupport;
using Xunit;

namespace WW.Content.Tests.Mods;

/// <summary>
/// Ludmeister's mod v1.1 converted from the developer's copy (<see cref="LudmeisterConversion"/>): the pack's changes laid into the player's GOG files give
/// the mod's own data files field for field and the mod's two program tables; its formulas are the rule parameters; a copy that is not the mod is refused,
/// and the game's refusal of the mod's program says how to convert it. Needs the game files and the mod's (TestSettings.LudmeisterModFolder, never
/// committed); NOT RUN without the mod's files.
/// </summary>
// new: tests LudmeisterConversion and ExeImage's refusal of the mod's program
public sealed class LudmeisterConversionTests
{
    [Fact]
    public void TheConvertedChangesGiveTheModsFilesAndTables()
    {
        if (Folders() is not ({ } game, { } mod))
        {
            return;
        }
        var problems = new List<string>();
        var settings = LudmeisterConversion.Convert(game, mod, problems);
        Assert.Empty(problems);
        var content = ModContent.Compile(settings!, problems);
        Assert.Empty(problems);
        // the study's counts of records changed
        Assert.Equal((728, 125, 35), (Records("items"), Records("monsters"), Records("treasureLists")));
        foreach (var table in new[] { ModTables.Items, ModTables.Monsters, ModTables.TreasureLists })
        {
            var changed = ModContent.Apply(table.File, game(table.File)!, [("Ludmeister", content)]);
            var expected = mod(table.File)!;
            Assert.Equal(expected.Length, changed.Length);
            for (var record = 1; record <= table.Count; record++)
            {
                var at = record * table.Stride;
                Assert.All(table.Fields, f => Assert.Equal(f.Read(expected.AsSpan(at)), f.Read(changed.AsSpan(at))));
            }
        }
        var gameExe = ExeImage.Open(ModContent.Apply("deep6.exe", game("deep6.exe")!, [("Ludmeister", content)]));
        var modExe = mod("deep6.exe")!;
        foreach (var table in new[] { ModTables.Experience, ModTables.ClassSkills })
        {
            var extent = table.RecordOffset(table.Count - 1) + table.Fields.Max(f => f.Offset + f.Size);
            var at = gameExe.FileOffset(table.Address, extent);
            Assert.Equal(modExe.AsSpan(at, extent).ToArray(), gameExe.Bytes(table.Address, extent).ToArray());
        }
        Assert.Equal(("Cursed Rapier -1", "Topaz Gem"), (Value("items/816/name"), Value("items/164/name")));
        Assert.Equal((Core.RuleSets.SpellLevelRule?)Core.RuleSets.SpellLevelRule.SkillLessTwo, content.Rules.SpellLevel);
        Assert.Equal((Core.RuleSets.SkillPicksRule?)Core.RuleSets.SkillPicksRule.IntelligenceAndLevel, content.Rules.SkillPicks);
        Assert.Equal(15, content.Rules.QuickLearnerBonus);
        Assert.Equal([new(6144, 240000, 10000), new(4096, 180000, 6000), new Core.RuleSets.EncounterTimers(2048, 144000, 4000)], content.Rules.Encounters);
        Assert.Contains(content.Keys, k => k.StartsWith("classSkills/", StringComparison.Ordinal));
        Assert.Contains(content.Keys, k => k.StartsWith("experience/", StringComparison.Ordinal));

        int Records(string table) => content.Changes.Where(c => c.Table.Name == table).Select(c => c.Record).Distinct().Count();
        object Value(string key) => content.Changes.Single(c => c.Key == key).Value;
    }

    [Fact]
    public void ACopyThatIsNotTheModIsRefusedAndTheModsProgramNamesTheConverter()
    {
        if (Folders() is not ({ } game, { } mod))
        {
            return;
        }
        var problems = new List<string>();
        Assert.Null(LudmeisterConversion.Convert(game, name => name == "deep6.exe" ? game(name) : mod(name), problems));
        Assert.Equal($"the mod's deep6.exe is not Ludmeister's mod v1.1's (its SHA-256 is to be {LudmeisterConversion.ProgramSha256})", Assert.Single(problems));
        problems.Clear();
        Assert.Null(LudmeisterConversion.Convert(game, name => name == "D6MONS.DAT" ? null : mod(name), problems));
        Assert.Equal("the mod's folder holds no D6MONS.DAT", Assert.Single(problems));
        var refusal = ExeImage.Refusal(mod("deep6.exe"))!;
        Assert.Equal(("notice.exe.refusedLudmeister", "deep6.exe", "notice.exe.part.code"), (refusal.Key, refusal.Args[0], refusal.Args[1].ToString()));
        Assert.Equal("notice.exe.refused", ExeImage.Refusal([.. game("deep6.exe")!.Take(100)])!.Key);
    }

    // the game folder's files and the mod's, by name whatever their case; null without either
    private static (Func<string, byte[]?> Game, Func<string, byte[]?> Mod)? Folders([System.Runtime.CompilerServices.CallerMemberName] string test = "")
    {
        if (GameFiles.Find("deep6.exe", test: test).Count == 0)
        {
            return null;
        }
        if (TestSettings.LudmeisterModFolder(GameFiles.Directory) is not { } mod)
        {
            Console.WriteLine($"NOT RUN: {test} needs Ludmeister's mod");
            return null;
        }
        return (Reader(GameFiles.Directory!), Reader(mod));
    }

    private static Func<string, byte[]?> Reader(string folder) => name =>
        Directory.EnumerateFiles(folder).FirstOrDefault(f => string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase)) is { } file
            ? File.ReadAllBytes(file) : null;
}
