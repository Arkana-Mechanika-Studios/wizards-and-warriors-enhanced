using WW.TestSupport;
using WW.Content.Saves;
using WW.Core;
using WW.HostApi;
using WW.Runner;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The walk started from the fixture save, headless. It proves: the start, no exception for hundreds of frames, a deterministic hash, and the party moving as the input says, on the real ground.
/// It does not prove a match with the original: most of the frame is stand-ins.
/// </summary>
public sealed class WalkGameTests
{
    private const uint Frames = 600;

    private static WalkStart? Start()
    {
        if (GameFolder() is not { } game || TestSettings.SaveFile(game) is not { } path)
        {
            if (Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1")
            {
                Assert.Fail("NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            }
            return null;
        }
        return LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(path)), new FolderGameFiles(game));
    }

    internal static string? GameFolder() => TestSettings.GameFolder();

    private static List<ulong> Run(WalkStart start, out WalkGame game)
    {
        game = new WalkGame(start);
        var hashes = new List<ulong>();
        for (uint n = 0; n < Frames; n++)
        {
            hashes.Add(game.Frame(WalkScript.For(n)).StateHash);
        }
        return hashes;
    }

    [Trait("Speed", "Slow")]
    [Fact]
    public void TheWalkIsDeterministicAndThePartyGoesWhereTheScriptSays()
    {
        if (Start() is not { } start)
        {
            return;
        }
        var first = new WalkGame(start);
        var startAt = first.World.World.CreatureObjects[0].Creature!.Position;
        var one = Run(start, out var game);
        var two = Run(start, out _);
        Assert.Equal(one, two);

        var leader = game.World.World.CreatureObjects[0].Creature!;
        var dx = leader.Position.X - startAt.X;
        var dz = leader.Position.Z - startAt.Z;
        var walked = MathF.Sqrt((dx * dx) + (dz * dz));
        Assert.True(walked > 5000f, $"the party walked only {walked} units");

        // it still stands on the ground: the view is 1,536 units above the party's place, give or take the bob
        var camera = game.World.Camera;
        Assert.InRange(camera.Position.Y - leader.Position.Y, 1536f - 48f, 1536f + 48f);
        // the marching order: every follower is at the leader's place
        foreach (var slot in game.World.World.Party)
        {
            var member = game.World.World.CreatureObjects[slot].Creature!;
            Assert.Equal(leader.Position, member.Position);
        }
        // the time of day has moved on
        Assert.NotEqual(start.Game.WorldClockSeconds, game.World.Simulation.Clock.Seconds);
    }

    /// <summary>The closed gate in front of the save's start stops the party: it stands against the wall when the first walking phase ends (no event opens a door here).</summary>
    [Fact]
    public void AClosedGateStopsTheParty()
    {
        if (Start() is not { } start)
        {
            return;
        }
        var game = new WalkGame(start);
        for (uint n = 0; n <= 119; n++)
        {
            game.Frame(WalkScript.For(n));
        }
        var body = game.World.World.CreatureObjects[0];
        Assert.True(body.State.HasFlag(Core.Physics.PhysicsState.AtWall), $"not at a wall: {body.State}");
        Assert.InRange(body.Creature!.Position.X, 210000f, start.Game.Members[0].Position.X - 1000f);
    }

    /// <summary>The first frame's view and the props in range against the first frame of a recording made from this save (a scene file, version 2; not the oracle's stream).</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheFirstFrameIsTheRecordedView()
    {
        var scenePath = TestSettings.SceneFile();
        if (Start() is not { } start || string.IsNullOrEmpty(scenePath) || !File.Exists(scenePath))
        {
            if (Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1")
            {
                Assert.Fail("NOT RUN: the recorded scene (WW_SCENE_FILE)");
            }
            return;
        }
        var recording = SceneRecording.Parse(File.ReadAllBytes(scenePath));
        var recorded = recording.Frames[0].Scene;
        var game = new WalkGame(start);
        var scene = game.Frame(WalkScript.For(0)).Scene;
        Assert.Equal(recorded.Camera.Position, scene.Camera.Position);
        Assert.Equal(recorded.Camera.Zoom, scene.Camera.Zoom);
        AssertClose(recorded.Camera.ViewMatrix, scene.Camera.ViewMatrix);
        Assert.Equal(recorded.PlacementCount, scene.PlacementCount);
        for (var i = 0; i < scene.PlacementCount; i++)
        {
            Assert.Equal(recording.BspNames[recorded.PlacementSpan[i].BspId], game.BspNames[scene.PlacementSpan[i].BspId], ignoreCase: true);
            Assert.Equal(recorded.PlacementSpan[i].Origin.X, scene.PlacementSpan[i].Origin.X);
            Assert.Equal(recorded.PlacementSpan[i].MinZ, scene.PlacementSpan[i].MinZ);
        }

        // every prop of the scene but the trees stands where the recording has one, with its model and turned its way (a tree's model is a random pick: see WalkWorldContentsTests)
        var matched = 0;
        foreach (var mine in scene.ObjectSpan)
        {
            if (mine.Kind != SceneObjectKind.Prop || game.ModelNames[mine.ModelId].Contains("tree", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            foreach (var prop in recorded.ObjectSpan)
            {
                if (prop.Kind == SceneObjectKind.Prop && prop.Position.X == mine.Position.X && prop.Position.Z == mine.Position.Z)
                {
                    Assert.Equal(recording.ModelNames[prop.ModelId], game.ModelNames[mine.ModelId], ignoreCase: true);
                    Assert.Equal(prop.Position.Y, mine.Position.Y);
                    AssertClose(prop.Orientation, mine.Orientation);
                    Assert.Equal(prop.Light, mine.Light);
                    matched++;
                }
            }
        }
        Assert.True(matched > 0, "the scene has no prop in range");
    }

    private static void AssertClose(SceneMatrix a, SceneMatrix b)
    {
        float[] x = [a.M11, a.M12, a.M13, a.M21, a.M22, a.M23, a.M31, a.M32, a.M33], y = [b.M11, b.M12, b.M13, b.M21, b.M22, b.M23, b.M31, b.M32, b.M33];
        for (var i = 0; i < x.Length; i++)
        {
            Assert.InRange(y[i], x[i] - 0.002f, x[i] + 0.002f);
        }
    }

    [Trait("Speed", "Slow")]
    [Fact]
    public void ThreadedHostGivesTheSameFramesAsTheInlineOne()
    {
        if (Start() is not { } start)
        {
            return;
        }
        var inline = Run(start, out _);
        using var runner = new GameRunner(new WalkGame(start).Main);
        for (uint n = 0; n < Frames; n++)
        {
            Assert.Equal(inline[(int)n], runner.Advance(WalkScript.For(n)).StateHash);
        }
        Assert.True(runner.Advance(WalkScript.Close(Frames)).Ended);
    }

    [Fact]
    public void TheSceneHoldsTheBuildingsAndThePartyAtTheView()
    {
        if (Start() is not { } start)
        {
            return;
        }
        var game = new WalkGame(start);
        var scene = game.Frame(WalkScript.For(0)).Scene;
        Assert.Equal(start.Level.Interiors.Interiors.Count, scene.PlacementCount);
        Assert.Equal(start.Game.Spoke, scene.Spoke);
        Assert.True(scene.ObjectCount >= start.Game.Members.Count);
        var party = scene.ObjectSpan[0];
        Assert.Equal(SceneObjectKind.Creature, party.Kind);
        Assert.Equal(start.Game.Members[0].Position.X, party.Position.X);
        Assert.Equal(start.Game.Members[0].Position.X, scene.Camera.Position.X);
        Assert.Equal(start.Game.Members[0].Position.Z, scene.Camera.Position.Z);
    }
}
