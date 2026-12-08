using WW.Content.ExeTables;

namespace WW.Content.Tests.ExeTables;

/// <summary>The fight's sound tables from the game's EXE: their first entries are the sound list's armour, hit and stab sounds (MONSOUND.DAT 1, 4, 16 ...).</summary>
public sealed class SoundExeTablesTests
{
    [Fact]
    public void TheFightsSoundTablesAreTheImages()
    {
        var exes = GameFiles.Find("deep6.exe");
        if (exes.Count == 0)
        {
            return;
        }
        var sounds = SoundExeTables.Fight(ExeImage.Open(File.ReadAllBytes(exes[0])));
        Assert.Equal(new[] { 4, 18, 20, 566, 567, 568, 571, 572, 573, 574 }, sounds.Hit);
        Assert.Equal(new[] { 577, 578, 575 }, sounds.HitStone);
        Assert.Equal(new[] { 569, 570, 575 }, sounds.HitGhost);
        Assert.Equal(new[] { 5, 601, 602 }, sounds.HitPunch);
        Assert.Equal(new[] { 1, 16, 17, 21, 2, 19, 563, 564, 565 }, sounds.Armor);
        Assert.Equal(new[] { 582, 584, 566, 571, 583 }, sounds.MagicHit);
    }
}
