using WW.Content.ExeTables;

namespace WW.Content.Tests.ExeTables;

/// <summary>
/// The fountains' table of the game's EXE: 17 fountains before the -1, each a level object's id with effects and a power, no rest and no timer running.
/// </summary>
// new: content tests for FountainTableReader (orig: _gFountain, fountain.c)
public sealed class FountainTableReaderTests
{
    [Fact]
    public void TheTableIsTheGames()
    {
        if (GameFiles.Directory is not { } game)
        {
            GameFiles.ReportNotRun(nameof(TheTableIsTheGames), "the game copy");
            return;
        }
        var fountains = FountainTableReader.Read(ExeImage.Open(File.ReadAllBytes(Path.Combine(game, "deep6.exe"))));
        Assert.Equal(17, fountains.Length);
        Assert.Equal((100510, 0x201, (short)3), (fountains[0].Object, fountains[0].EffectBits, fountains[0].Power));
        Assert.Equal((100229, 0x203, (short)20), (fountains[16].Object, fountains[16].EffectBits, fountains[16].Power));
        Assert.All(fountains, f => Assert.True(f.Rest == 0 && f.Timer.All(t => t == 0) && f.EffectBits != 0));
    }
}
