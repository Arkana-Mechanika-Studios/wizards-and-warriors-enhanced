using WW.HostApi;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// The scene file reader and the replay source: a small generated scene is read back value by value, the frame hash reacts to every
/// kind of change, and a real recording (when the player has made one with the port scene tap) replays with a stable hash.
/// </summary>
// new: replaces nothing in the original; tests of the scene viewer's data path (study section 4.2)
public sealed class SceneReplayTests
{
    private static byte[] SmallScene() =>
        new SceneWriter()
            .Model(0, "models/monster/SKELETON.MDL")
            .World(3, ("lm0b0", 1000f, -2048f, 3000f))
            .Frame(1, 3, 0, 5f, (7, 0, 100f, 12), (65536, 0, 200f, 0))
            .Frame(2, 3, -1, 6f, (65536, 0, 300f, 1), (7, 0, 110f, 13))
            .ToArray();

    [Fact]
    public void AGeneratedSceneReadsBackValueByValue()
    {
        var recording = SceneRecording.Parse(SmallScene());
        Assert.Equal(["models/monster/SKELETON.MDL"], recording.ModelNames);
        Assert.Equal(["lm0b0"], recording.BspNames);
        Assert.Equal(2, recording.Frames.Count);

        var first = new SceneReplay(recording).Advance(new FrameInput(0, 16, 0, 0, 0, -1));
        Assert.Equal(1u, first.FrameNumber);
        Assert.Equal(3, first.Scene.Spoke);
        Assert.Equal(0, first.Scene.InteriorBspId);
        Assert.Equal(5f, first.Scene.Camera.Position.X);
        Assert.Equal(2f, first.Scene.Camera.Zoom);
        Assert.Equal(25, first.Scene.Atmosphere.FogPercent);
        Assert.Equal(new SceneVec3(1000f, -2048f, 3000f), first.Scene.PlacementSpan[0].Origin);
        Assert.Equal(2, first.Scene.ObjectSpan.Length);
        Assert.Equal(new SceneColor(0x44, 0x55, 0x66), first.Scene.Atmosphere.FogColor);      // 0x00RRGGBB unpacked
        var skeleton = first.Scene.ObjectSpan[0];
        Assert.Equal((0, 0, 100f, 12), (skeleton.Id.Value, skeleton.ModelId, skeleton.Position.X, skeleton.Frame));
        Assert.Equal((SceneObjectKind.Creature, 3, true, (sbyte)12, (sbyte)3), (skeleton.Kind, skeleton.Translucency, skeleton.Visible, skeleton.Light, skeleton.PointLight));

        var second = new SceneReplay(recording).Advance(new FrameInput(1, 16, 0, 0, 0, -1));
        Assert.Equal(-1, second.Scene.InteriorBspId);       // outdoors
        // opaque ids: the same tap key keeps its id in later frames (7 = first object, 65536 = second), kinds come from tag and id range
        Assert.Equal([1, 0], second.Scene.ObjectSpan.ToArray().Select(o => o.Id.Value));
        Assert.Equal(SceneObjectKind.Effect, second.Scene.ObjectSpan[0].Kind);
        Assert.True(second.Scene.ObjectSpan[0].Parent.IsNone);
    }

    [Fact]
    public void TheFrameHashIsStableAndSeesEveryKindOfChange()
    {
        var replay = new SceneReplay(SceneRecording.Parse(SmallScene()));
        var one = FrameHasher.Hash(replay.Advance(new FrameInput(0, 16, 0, 0, 0, -1)));
        var again = FrameHasher.Hash(new SceneReplay(SceneRecording.Parse(SmallScene())).Advance(new FrameInput(0, 16, 0, 0, 0, -1)));
        var other = FrameHasher.Hash(replay.Advance(new FrameInput(1, 16, 0, 0, 0, -1)));
        Assert.Equal(one, again);
        Assert.NotEqual(one, other);

        var moved = new SceneWriter().Model(0, "m.mdl").World(3, ("lm0b0", 1000f, -2048f, 3000f))
            .Frame(1, 3, 0, 5f, (7, 0, 100.5f, 12), (65536, 0, 200f, 0)).ToArray();
        var animated = new SceneWriter().Model(0, "m.mdl").World(3, ("lm0b0", 1000f, -2048f, 3000f))
            .Frame(1, 3, 0, 5f, (7, 0, 100f, 13), (65536, 0, 200f, 0)).ToArray();
        var baseline = new SceneWriter().Model(0, "m.mdl").World(3, ("lm0b0", 1000f, -2048f, 3000f))
            .Frame(1, 3, 0, 5f, (7, 0, 100f, 12), (65536, 0, 200f, 0)).ToArray();
        var hashes = new[] { baseline, moved, animated }
            .Select(b => FrameHasher.Hash(new SceneReplay(SceneRecording.Parse(b)).Advance(new FrameInput(0, 16, 0, 0, 0, -1)))).ToArray();
        Assert.Equal(3, hashes.Distinct().Count());
    }

    [Fact]
    public void ABrokenFileIsRefused()
    {
        Assert.ThrowsAny<Exception>(() => SceneRecording.Parse(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }));
        var cut = SmallScene();
        Assert.ThrowsAny<Exception>(() => SceneRecording.Parse(cut.AsMemory(0, cut.Length - 5)));
    }

    [Trait("Speed", "Slow")]
    [Fact]
    public void ARealRecordingReplaysWithAStableHash()
    {
        var path = RecordingFile();
        if (path is null)
        {
            return;
        }
        var recording = SceneRecording.Parse(File.ReadAllBytes(path));
        Assert.True(recording.Frames.Count > 1000, $"only {recording.Frames.Count} frames");
        Assert.All(recording.ModelNames, name => Assert.EndsWith(".mdl", name, StringComparison.OrdinalIgnoreCase));
        // the user session never enters a building: all frames are outdoors (interior frames need another recording)
        Assert.Contains(recording.Frames, f => f.Scene.PlacementCount > 0);          // BSP buildings on the terrain are placed
        Assert.Contains(recording.Frames, f => f.Scene.InteriorBspId < 0);           // and some outdoors
        Assert.Contains(recording.Frames, f => f.Objects.Length > 20);               // with monsters about
        var replay = new SceneReplay(recording);
        var again = new SceneReplay(SceneRecording.Parse(File.ReadAllBytes(path)));
        for (uint i = 0; i < recording.Frames.Count; i += 37)
        {
            var input = new FrameInput(i, 16, 0, 0, 0, -1);
            Assert.Equal(FrameHasher.Hash(replay.Advance(input)), FrameHasher.Hash(again.Advance(input)));
        }
    }

    /// <summary>The recording named by WW_SCENE_FILE or local/rewrite-scene-file.txt; null (after reporting NOT RUN) without one.</summary>
    private static string? RecordingFile()
    {
        if (TestSettings.SceneFile() is { } path)
        {
            return path;
        }
        TestSettings.NotRun("NOT RUN: ARealRecordingReplaysWithAStableHash needs a scene file (WW_SCENE_FILE or local/rewrite-scene-file.txt)");
        return null;
    }
}
