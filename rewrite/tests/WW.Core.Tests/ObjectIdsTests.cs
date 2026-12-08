using WW.Core.Events;

namespace WW.Core.Tests;

/// <summary>The editor's object ids: an id the level has no object for reads as tag 0 and slot 0 (the original reads past its object tags and goes on).</summary>
public sealed class ObjectIdsTests
{
    // BSP 0's objects start at 10, BSP 1's at 20; the tags are their own numbers plus 1000
    private static ObjectIds Ids() => new([10, 20], [.. Enumerable.Range(0, 30).Select(n => 1000 + n)]);

    /// <summary>An id inside the level gives its object's tag.</summary>
    [Fact]
    public void AnIdOfTheLevelGivesItsTag()
    {
        var ids = Ids();
        Assert.Equal(1025, ids.Tag(100005));
        Assert.Equal(1025, ids.TagOrNone(100005));
    }

    /// <summary>An id past the level's objects, or of a BSP it does not have, is tag 0 and slot 0: no throw.</summary>
    [Fact]
    public void AnIdPastTheLevelsObjectsIsNothing()
    {
        var ids = Ids();
        Assert.Equal(0, ids.TagOrNone(100999));
        Assert.Equal(0, ids.Slot(100999));
        Assert.Equal(0, ids.Slot(200108));
        Assert.Equal(0, ids.Slot(900001));
    }
}
