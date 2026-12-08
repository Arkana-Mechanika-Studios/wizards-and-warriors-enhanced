using WW.Core.Composition;
using WW.Core.Physics;

namespace WW.Core.Tests;

/// <summary>A stack item a member's hold dragged is listed once in the pushed objects (<c>push_addpushlist_</c>), as the original lists it after each move.</summary>
public sealed class LatchPushListTests
{
    [Fact]
    public void ADraggedStackItemIsListedOnce()
    {
        var list = new List<WorldObject>();
        var seams = new WalkLatchSeams(() => 0, () => 0, null!, null, list);
        var prop = new WorldObject();
        seams.Pushed(prop);
        seams.Pushed(prop);
        Assert.Single(list);
        Assert.Same(prop, list[0]);
    }
}
