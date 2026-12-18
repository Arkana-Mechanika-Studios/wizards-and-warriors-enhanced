using WW.Core.Creatures;
using WW.Runner.Assets;
using WW.TestSupport;

namespace WW.Runner.Tests;

// new: distinguish advancing animation numbers from changes to the mesh.
public sealed class StoredPoseTests
{
    [Fact]
    public void MissingPlayerFramesShareGeometryWhileTheSkeletonWalks()
    {
        if (TestSettings.GameFolder() is not { } folder)
        {
            TestSettings.NotRun("NOT RUN: stored pose tests need the game copy");
            return;
        }
        var assets = new SceneAssets(new FolderGameFiles(folder));
        var player = assets.Model("models/pc/HM.mdl")!;
        var walk = player.Model.Animations[AnimationChoices.Walk];
        var run = player.Model.Animations[AnimationChoices.Run];
        var pose = player.Pose(walk.First);
        Assert.NotEmpty(pose);
        Assert.Same(pose, player.Pose(walk.Last));
        Assert.Same(pose, player.Pose(run.First));
        Assert.Same(pose, player.Pose(run.Last));

        var skeleton = assets.Model("models/monster/skeleton.mdl")!;
        var step = skeleton.Model.Animations[AnimationChoices.Walk].First;
        var start = skeleton.Pose(step).SelectMany(b => b.Vertices).ToArray();
        var next = skeleton.Pose(step + 1).SelectMany(b => b.Vertices).ToArray();
        Assert.NotEmpty(start);
        Assert.False(start.SequenceEqual(next));
    }
}
