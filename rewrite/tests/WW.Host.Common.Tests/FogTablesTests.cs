using System.Numerics;
using WW.Host.Common.Gpu;

namespace WW.Host.Common.Tests;

/// <summary>
/// The fog's tables from frame to frame: a change of the fog's colour or percent is built into the 16 tables a quarter
/// table a 45 ms frame, nearest table first (Pix_ChangePixTables_, Pix_NormalChanges_); a change during a build waits for it to end.
/// </summary>
// new: tests of FogTables; replaces nothing in the original
public sealed class FogTablesTests
{
    private static readonly Vector4 Day = new(0.4f, 0.5f, 0.8f, 128 / 255f);
    private static readonly Vector4 Dusk = new(0.6f, 0.3f, 0.2f, 160 / 255f);
    private static readonly Vector4 Night = new(0.0f, 0.0f, 0.1f, 1f);

    [Fact]
    public void TheFirstFogIsTakenAtOnce()
    {
        var tables = new FogTables();
        tables.Advance(1000, Day);
        Assert.All(Enumerable.Range(0, 16), t => Assert.Equal(Day, tables.Table(t)));
        Assert.Equal(-1, tables.Building.Table);
    }

    [Fact]
    public void AChangeIsBuiltAQuarterTableAFrame()
    {
        var tables = new FogTables();
        tables.Advance(0, Day);

        // one frame: table 0 a quarter built (its 5-6-5 colours 0 to 0x3FFF), the rest still the day's
        tables.Advance(45, Dusk);
        Assert.Equal((0, Dusk, 0x4000), tables.Building);
        Assert.Equal(Day, tables.Table(0));

        // four frames: table 0 done, table 1 begun
        tables.Advance(4 * 45, Dusk);
        Assert.Equal(Dusk, tables.Table(0));
        Assert.Equal(Day, tables.Table(1));
        Assert.Equal((1, Dusk, 0), tables.Building);

        // 64 frames (2.88 seconds): all done; a part of a frame waits
        tables.Advance((64 * 45) + 44, Dusk);
        Assert.All(Enumerable.Range(0, 16), t => Assert.Equal(Dusk, tables.Table(t)));
        Assert.Equal(-1, tables.Building.Table);
    }

    [Fact]
    public void AChangeDuringABuildWaitsForIt()
    {
        var tables = new FogTables();
        tables.Advance(0, Day);
        tables.Advance(10 * 45, Dusk);
        tables.Advance(20 * 45, Night);

        // the dusk build goes on to its end (frame 64), then the night's starts
        Assert.Equal(Dusk, tables.Building.Fog);
        tables.Advance(64 * 45, Night);
        Assert.Equal(Dusk, tables.Table(15));
        tables.Advance(65 * 45, Night);
        Assert.Equal((0, Night, 0x4000), tables.Building);
        tables.Advance(128 * 45, Night);
        Assert.Equal(Night, tables.Table(15));
    }

    [Fact]
    public void TimeGoingBackSetsTheTablesAtOnce()
    {
        var tables = new FogTables();
        tables.Advance(5000, Day);
        tables.Advance(5045, Dusk);
        tables.Advance(100, Night);
        Assert.All(Enumerable.Range(0, 16), t => Assert.Equal(Night, tables.Table(t)));
    }
}
