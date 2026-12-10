using System.Security.Cryptography;
using WW.Content.ExeTables;
using WW.Core.RuleSets;
using Xunit;

namespace WW.Content.Tests.ExeTables;

/// <summary>
/// Ludmeister's mod v1.1's deep6.exe (<see cref="LudmeisterBridge"/>): accepted by its exact SHA-256 and read as the GOG build; it differs from the GOG build only
/// in the mod's code patches and its two tables (<c>_expBase</c>, <c>_skilltable</c>), which come out as the mod has them; the same file with one more byte
/// changed is refused with the GOG build's message. Reads the player's GOG exe (game files) and the mod's (TestSettings.LudmeisterModFolder, never committed);
/// without either the test does not run.
/// </summary>
// new: tests the 1.0 bridge of Ludmeister's mod; removed with it in 1.1
public sealed class LudmeisterExeTests
{
    private const uint ExpBase = 0x5D4858, ExpBaseEnd = 0x5D490C, SkillTable = 0x5D4CD0, SkillTableEnd = 0x5D4EBF, DgroupStart = 0x5C0000, BegtextStart = 0x410000;
    private const int BegtextInFile = 0x400, DgroupInFile = 0x1A5400, DgroupEndInFile = 0x1D8A00;

    // the first address of each run of code bytes the mod changed (the project's study files: the mod's patches over v1.00, and the GOG
    // build's own patches over v1.00 that the mod, built on v1.00, does not have)
    private static readonly uint[] CodeRuns =
    [
        0x411F62, 0x411FFE, 0x4129E0, 0x412AC8, 0x413536, 0x4269EA, 0x426BEB, 0x426C44, 0x426E28, 0x438C0F, 0x43943A, 0x4394A6, 0x4394C0, 0x43AABD,
        0x43AACD, 0x44577A, 0x446BA7, 0x446BD7, 0x446C1F, 0x446C44, 0x446C5D, 0x44725F, 0x4F99A9, 0x4F9A09, 0x4F9A28, 0x4F9B34, 0x4F9B44, 0x4FE4F4,
        0x5056CD, 0x5056F7, 0x50571E, 0x56E240, 0x56E25A, 0x58C757, 0x58D6E0, 0x58DF87, 0x58DF93, 0x59026F, 0x590508, 0x590511, 0x590618,
    ];

    [Fact]
    public void TheModsExeIsAcceptedByItsHashAndReadAsTheGogBuild()
    {
        if (Exes() is not ({ } gog, { } mod))
        {
            return;
        }
        Assert.Equal(LudmeisterBridge.ModSha256, Convert.ToHexStringLower(SHA256.HashData(mod)));
        Assert.Null(ExeImage.Refusal(mod));
        Assert.Same(GameMods.Ludmeister, LudmeisterBridge.ModOf(mod));
        Assert.Null(LudmeisterBridge.ModOf(gog));
        _ = GameExeTables.Read(mod);
        // the two tables are the mod's, the others the GOG build's
        var (gogImage, modImage) = (ExeImage.Open(gog), ExeImage.Open(mod));
        Assert.NotEqual(CharacterExeTables.Read(gogImage).FirstLevel, CharacterExeTables.Read(modImage).FirstLevel);
        Assert.NotEqual(CreationExeTables.Read(gogImage).RoleSkills, CreationExeTables.Read(modImage).RoleSkills);
        Assert.Equal(CharacterExeTables.Read(gogImage).HitDie, CharacterExeTables.Read(modImage).HitDie);
        Assert.Equal(CreationExeTables.Read(gogImage).Heights, CreationExeTables.Read(modImage).Heights);
    }

    [Fact]
    public void TheModDiffersOnlyInItsCodePatchesAndItsTwoTables()
    {
        if (Exes() is not ({ } gog, { } mod))
        {
            return;
        }
        Assert.Equal(gog.Length, mod.Length);
        var codeRuns = new List<uint>();
        for (var at = 0; at < gog.Length; at++)
        {
            if (gog[at] == mod[at])
            {
                continue;
            }
            if (at is >= DgroupInFile and < DgroupEndInFile)
            {
                var va = (uint)(at - DgroupInFile) + DgroupStart;
                Assert.True(va is >= ExpBase and < ExpBaseEnd or >= SkillTable and < SkillTableEnd, $"DGROUP 0x{va:X} differs outside _expBase and _skilltable");
                continue;
            }
            Assert.True(at is >= BegtextInFile and < DgroupInFile, $"file offset 0x{at:X} differs outside the code and the data");
            var codeVa = (uint)(at - BegtextInFile) + BegtextStart;
            if (codeRuns.Count == 0 || gog[at - 1] == mod[at - 1])
            {
                codeRuns.Add(codeVa);
            }
        }
        // a run starts where the bytes before are equal; the diff tool joins runs a few equal bytes apart, so each run here starts in one of its runs
        Assert.All(codeRuns, va => Assert.Contains(CodeRuns, start => va >= start && va < start + 0xA0));
        Assert.All(CodeRuns, start => Assert.Contains(codeRuns, va => va >= start && va < start + 0xA0));
    }

    [Fact]
    public void TheModsExeWithOneMoreByteChangedIsRefused()
    {
        if (Exes() is not (_, { } mod))
        {
            return;
        }
        // a code byte the mod did not touch, a byte of its skill table, the debug information: each a file that is neither the GOG build nor the mod's, and
        // its code is not the GOG build's
        foreach (var offset in new[] { 0x1000, (int)(SkillTable - DgroupStart) + DgroupInFile, mod.Length - 1 })
        {
            var changed = (byte[])mod.Clone();
            changed[offset] ^= 1;
            var refusal = ExeImage.Refusal(changed);
            Assert.NotNull(refusal);
            Assert.StartsWith("deep6.exe: the code (BEGTEXT) differs from the GOG build's.", refusal);
            Assert.Contains("Only the GOG build, or a copy of it with only its text and data edited, is supported", refusal);
            Assert.Null(LudmeisterBridge.ModOf(changed));
            Assert.Throws<ContentFormatException>(() => ExeImage.Open(changed));
        }
    }

    // the player's GOG exe and the mod's, or null (the test does not run without them: the mod's files are the developer's copy, never committed)
    private static (byte[] Gog, byte[] Mod)? Exes([System.Runtime.CompilerServices.CallerMemberName] string test = "")
    {
        var gog = GameFiles.Find("deep6.exe", test: test);
        var mod = WW.TestSupport.TestSettings.LudmeisterModFolder(GameFiles.Directory) is { } folder ? Path.Combine(folder, "deep6.exe") : null;
        if (gog.Count == 0 || mod is null)
        {
            Console.WriteLine($"NOT RUN: {test} needs the game files and Ludmeister's mod");
            return null;
        }
        return (File.ReadAllBytes(gog[0]), File.ReadAllBytes(mod));
    }
}
