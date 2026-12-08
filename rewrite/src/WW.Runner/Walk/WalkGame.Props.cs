using WW.Core.Composition;

namespace WW.Runner.Walk;

// new: the walk's game, the part that builds a world with its props
public sealed partial class WalkGame
{
    // a world with its level's props placed as the load places them, then optioned
    private WalkWorld Built(WalkWorld world, WalkStart start)
    {
        LevelProps.Place(world, start);
        return Optioned(world);
    }
}
