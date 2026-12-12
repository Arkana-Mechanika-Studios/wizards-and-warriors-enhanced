using WW.Content.Saves;
using WW.Core.RuleSets;
using WW.Core.Screens;
using Xunit;

namespace WW.Content.Tests.Saves;

/// <summary>
/// The extras record's section of Call of Home's return trip (<see cref="HomeReturnSection"/>, Fixed 76): the level, the place and the facing read back as
/// written; nothing kept writes no section; bytes of another length, a level past the portal table or a facing past a turn are not its layout.
/// </summary>
// new: tests the return trip's section of the program's own game record
public sealed class HomeReturnSectionTests
{
    [Fact]
    public void ThePlaceReadsBackAsWritten()
    {
        var extras = new GameExtras { HomeReturn = new HomeReturn(11, new EntryPlace(-0x1F12, 0xC00, 0x45600, 0x3FF)) };
        var bytes = HomeReturnSection.Write(extras)!;
        Assert.Equal(15, bytes.Length);
        var read = new GameExtras();
        Assert.True(HomeReturnSection.Read(bytes, read));
        Assert.Equal(extras.HomeReturn, read.HomeReturn);
    }

    [Fact]
    public void NothingKeptWritesNoSection() => Assert.Null(HomeReturnSection.Write(new GameExtras()));

    [Fact]
    public void BytesNotOfTheLayoutAreRefused()
    {
        var good = HomeReturnSection.Write(new GameExtras { HomeReturn = new HomeReturn(3, new EntryPlace(1, 2, 3, 4)) })!;
        var level = (byte[])good.Clone();
        level[0] = 16;
        var facing = (byte[])good.Clone();
        facing[13] = 0x00;
        facing[14] = 0x04;
        foreach (var bytes in new[] { good[..14], [.. good, 0], level, facing })
        {
            var read = new GameExtras();
            Assert.False(HomeReturnSection.Read(bytes, read));
            Assert.Null(read.HomeReturn);
        }
    }
}
