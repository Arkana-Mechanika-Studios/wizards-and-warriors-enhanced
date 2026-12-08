using System.Runtime.CompilerServices;
using WW.Content.ExeTables;

namespace WW.Content.Tests.Records;

/// <summary>The advancement tables read from the real deep6.exe have the shapes and ranges the rules assume.</summary>
// new: content tests of CharacterExeTables
public sealed class CharacterExeTablesTests
{
    private static byte[]? File1(string name, [CallerMemberName] string test = "")
    {
        var files = GameFiles.Find(name, test: test);
        return files.Count == 0 ? null : File.ReadAllBytes(files[0]);
    }

    [Fact]
    public void EveryClassLevelsAndRollsHitPoints()
    {
        if (File1("deep6.exe") is not { } exe)
        {
            return;
        }
        var t = CharacterExeTables.Read(ExeImage.Open(exe));
        for (var cls = 0; cls < CharacterExeTables.Classes; cls++)
        {
            Assert.True(t.FirstLevel[cls] > 0 && t.Growth[cls] > 0 && t.GrowthDivisor[cls] > 0, $"class {cls} experience");
            Assert.True(t.HitDie[cls] is > 0 and <= 100 && t.ConstitutionDivisor[cls] > 0, $"class {cls} hit die");
        }
        Assert.All(t.ClanResistances, r => Assert.Equal(16, r.Length));
    }

    [Fact]
    public void RolesSchoolsAndTraitsAreInRange()
    {
        if (File1("deep6.exe") is not { } exe)
        {
            return;
        }
        var t = CharacterExeTables.Read(ExeImage.Open(exe));
        Assert.All(t.RoleMinimums, r => Assert.True(r.Length == 8 && r.All(a => a <= 25)));
        Assert.All(t.SchoolAbility, a => Assert.InRange(a, (short)0, (short)7));
        Assert.All(t.TraitPrices, p => Assert.True(p >= 0));
    }
}
