using WW.Core.Fight;

namespace WW.Core.Tests;

/// <summary>The damage numbers over a member's picture (AddSplatter_, PopSplatter_, CheckSplatter_).</summary>
// orig: AddSplatter_, PopSplatter_, CheckSplatter_ (d6pc.c)
public sealed class SplatterQueueTests
{
    [Fact]
    public void ABlowsNumberShowsForASecondThenGoes()
    {
        var queue = new SplatterQueue();
        queue.Add(2, 17);
        Assert.Null(queue.Check(1, 16));                           // another member has none
        Assert.Equal(17, queue.Check(2, 400));
        Assert.Equal(17, queue.Check(2, 400));                    // 200 ms left
        Assert.Null(queue.Check(2, 400));                          // the time is up: popped, nothing waits
    }

    [Fact]
    public void ASecondBlowEndsTheFirstsTimeAndGetsItsOwnSecond()
    {
        var queue = new SplatterQueue();
        queue.Add(0, 5);
        queue.Add(0, 9);
        Assert.Equal(9, queue.Check(0, 16));                       // the first is dropped at once
        Assert.Equal(9, queue.Check(0, 900));
        Assert.Null(queue.Check(0, 200));
    }

    [Fact]
    public void AFullQueueDropsItsFirstNumberForTheNew()
    {
        var queue = new SplatterQueue();
        for (var n = 1; n <= 5; n++)
        {
            queue.Add(3, n);
        }
        // five were added to a queue of four: 1 was dropped, 2 to 5 wait, and each check drops the first of several at once
        Assert.Equal(3, queue.Check(3, 16));
        Assert.Equal(4, queue.Check(3, 16));
        Assert.Equal(5, queue.Check(3, 16));
        Assert.Equal(5, queue.Check(3, 16));                       // the last stays its second
    }

    [Fact]
    public void ASlotOutsideTheSixMembersIsIgnored()
    {
        var queue = new SplatterQueue();
        queue.Add(6, 1);
        queue.Add(-1, 1);
        Assert.Null(queue.Check(6, 16));
        Assert.Null(queue.Check(-1, 16));
    }
}
