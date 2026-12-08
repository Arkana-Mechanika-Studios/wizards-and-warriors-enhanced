using WW.Content.ExeTables;

namespace WW.Content.Tests.ExeTables;

/// <summary>
/// The pools' and fires' tables of the game's EXE: three pools and four fires are defined, each with a period, the rest of the 32 entries empty; the kinds
/// are the ones InPool_ and InFire_ know.
/// </summary>
// new: content tests for HazardTablesReader (orig: _PoolData, _FireData, events.c)
public sealed class HazardTablesReaderTests
{
    [Fact]
    public void TheTablesAreTheGames()
    {
        if (GameFiles.Directory is not { } game)
        {
            GameFiles.ReportNotRun(nameof(TheTablesAreTheGames), "the game copy");
            return;
        }
        var exe = ExeImage.Open(File.ReadAllBytes(Path.Combine(game, "deep6.exe")));
        var pools = HazardTablesReader.ReadPools(exe);
        var fires = HazardTablesReader.ReadFires(exe);
        Assert.Equal(HazardTablesReader.EntryCount, pools.Length);
        Assert.Equal(HazardTablesReader.EntryCount, fires.Length);
        // pools: 0 restores, 1 poisons, 2 restores at a cost; fires: 0 burns, 1 heals, 2 is lava, 3 burns harder
        Assert.Equal([0, 2, 3], pools.Take(3).Select(p => (int)p.Kind));
        Assert.Equal([0, 1, 2, 0], fires.Take(4).Select(f => (int)f.Kind));
        Assert.All(pools.Take(3), p => Assert.True(p.Period > 0));
        Assert.All(fires.Take(4), f => Assert.True(f.Period > 0 && f.A > 0 && f.B > 0));
        Assert.All(pools.Skip(3), p => Assert.Equal(default, p));
        Assert.All(fires.Skip(4), f => Assert.Equal(default, f));
    }
}
