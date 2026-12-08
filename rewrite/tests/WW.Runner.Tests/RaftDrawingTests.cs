using WW.Core;
using WW.Core.Physics;
using WW.HostApi;
using WW.Runner.Replay;

namespace WW.Runner.Tests;

/// <summary>
/// The raft of session 10 is drawn rocking: its body's matrix, which the drawing rebuilt from its turning object's roll and pitch (DrawnTurning, held against
/// the original's <c>obj</c> column by <see cref="RecordedSessionsTests.TheProductHoldsTheRaft"/>), is the matrix the scene draws it by, not its creature's level one.
/// </summary>
// new: replaces nothing in the original; test of WalkScene.Turned (Model_Draw_'s object matrix +0x2C for a ship)
public sealed class RaftDrawingTests
{
    private const string RaftSession = "session10-raft-20261127", RaftFixture = "raft-game01";
    private const int Frames = 60;

    [Trait("Speed", "Slow")]
    [Fact]
    public void TheRaftIsDrawnByItsRockedMatrix()
    {
        if (SessionReplayTests.Load(RaftSession, RaftFixture) is not { } loaded)
        {
            return;
        }
        var replay = new SessionReplay(loaded.Session, loaded.Save, loaded.Start, null, SessionReplayTests.ScreenTurns(RaftSession));
        replay.Run(Frames, stopWhenAllDiffer: false);
        var game = replay.Game;
        var raft = game.World.World.CreatureObjects.Values.Single(DrawnTurning.Rocks);
        Assert.True(raft.Roll != 0f || raft.Pitch != 0f, "the raft rocks by frame 60");
        Assert.NotEqual(raft.Creature!.Orientation, raft.Orientation);

        var scene = game.Scene.Build(0);
        var drawn = Find(scene, raft.Position);
        var m = raft.Orientation;
        Assert.Equal(new SceneMatrix(m.M00, m.M01, m.M02, m.M10, m.M11, m.M12, m.M20, m.M21, m.M22), drawn.Orientation);
    }

    // the creature drawn at the body's place, near or far
    private static SceneObject Find(SceneFrame scene, Vec3 at)
    {
        var place = new SceneVec3(at.X, at.Y, at.Z);
        foreach (var o in scene.ObjectSpan)
        {
            if (o.Kind == SceneObjectKind.Creature && o.Position == place)
            {
                return o;
            }
        }
        foreach (var o in scene.FarObjectSpan)
        {
            if (o.Kind == SceneObjectKind.Creature && o.Position == place)
            {
                return o;
            }
        }
        throw new InvalidOperationException("the raft is not in the scene");
    }
}
