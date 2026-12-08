using WW.TestSupport;
using WW.Content.Objects;
using WW.Content.Saves;
using WW.Core;
using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.Composition;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;
using ObjectKind = WW.Content.Objects.ObjectKind;

namespace WW.Runner.Tests;

/// <summary>
/// The creatures and the solid things of the walking world, from the fixture save. It proves the start against the recording's first frame, and that the party is stopped by a tree and a prop.
/// It does not prove a match with the original after the start: the project's design notes.
/// </summary>
public sealed class WalkWorldContentsTests
{
    private const float PlaceTolerance = 64f;
    private const int LongRun = 4000;

    private static WalkStart? Start()
    {
        var game = WalkGameTests.GameFolder();
        var save = Environment.GetEnvironmentVariable("WW_SAVE_FILE");
        save = !string.IsNullOrEmpty(save) ? save : string.IsNullOrEmpty(game) ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game) || save is null || !File.Exists(save))
        {
            if (Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1")
            {
                Assert.Fail("NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            }
            return null;
        }
        return LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(save)), new FolderGameFiles(game));
    }

    [Fact]
    public void TheWorldHoldsTheSavedCreaturesAndTheSolidThings()
    {
        if (Start() is not { } start)
        {
            return;
        }
        var game = new WalkGame(start);
        Assert.Equal(111, game.World.Creatures.Count);
        var inPlay = Enumerable.Range(0, game.World.Creatures.Count).Count(i => game.World.Creatures[i].InUse != 0);
        Assert.Equal(6 + 99, inPlay);
        // 2,715 trees of the .FOL and 345 props of the save, all in the world's object list and the grid
        Assert.Equal(345, game.World.World.TerrainObjects.Count - 2715);
        foreach (var o in game.World.World.TerrainObjects.Values.Take(50))
        {
            Assert.True(o.ModelRadius > 0f, "a prop with no radius");
        }
    }

    /// <summary>Every creature in the first frame's draw range stands where the recording has one of the same model, and every recorded prop in range is in the scene.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheFirstFrameHoldsTheRecordedCreaturesAndProps()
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

        // every creature of the table stands where the recording has one of its model; the recording's tap lists them at any distance
        var checkedCreatures = 0;
        foreach (var (slot, drawn) in start.CreatureModels)
        {
            var c = game.World.Creatures[slot];
            var found = false;
            foreach (var other in recorded.ObjectSpan)
            {
                if (other.Kind == SceneObjectKind.Creature && Math.Abs(other.Position.X - c.Position.X) <= PlaceTolerance && Math.Abs(other.Position.Z - c.Position.Z) <= PlaceTolerance
                    && string.Equals(recording.ModelNames[other.ModelId], drawn.ModelName, StringComparison.OrdinalIgnoreCase))
                {
                    found = true;
                    break;
                }
            }
            Assert.True(found, $"the recording has no {drawn.ModelName} at {c.Position.X}, {c.Position.Z}");
            checkedCreatures++;
        }
        Assert.Equal(99, checkedCreatures);

        var trees = TreeSpots();
        var checkedProps = 0;
        var checkedTrees = 0;
        foreach (var prop in recorded.ObjectSpan)
        {
            if (prop.Kind != SceneObjectKind.Prop)
            {
                continue;
            }
            var match = default(SceneObject);
            var found = false;
            foreach (var mine in scene.ObjectSpan)
            {
                if (mine.Kind == SceneObjectKind.Prop && mine.Position.X == prop.Position.X && mine.Position.Z == prop.Position.Z)
                {
                    match = mine;
                    found = true;
                    break;
                }
            }
            Assert.True(found, $"no prop at {prop.Position.X}, {prop.Position.Z}: {recording.ModelNames[prop.ModelId]}");
            var isTree = trees.Contains((prop.Position.X, prop.Position.Z));
            Assert.InRange(match.Position.Y, prop.Position.Y - 8f, prop.Position.Y + 8f);
            if (isTree)
            {
                checkedTrees++;
            }
            else
            {
                Assert.Equal(recording.ModelNames[prop.ModelId], game.ModelNames[match.ModelId], ignoreCase: true);
                checkedProps++;
            }
        }
        Assert.True(checkedTrees > 10 && checkedProps > 0, $"props {checkedProps}, trees {checkedTrees}");
    }

    private static HashSet<(float, float)> TreeSpots()
    {
        var game = WalkGameTests.GameFolder()!;
        var list = ObjectListReader.Parse(File.ReadAllBytes(Path.Combine(game, "SPOKE00.FOL")));
        return [.. list.Records.Where(r => r.Kind == ObjectKind.Foliage).Select(r => (r.Position.X, r.Position.Z))];
    }

    [Trait("Speed", "Slow")]
    [Fact]
    public void FourThousandFramesRunWithoutAnExceptionAndSomeCreaturesMove()
    {
        if (Start() is not { } start)
        {
            return;
        }
        var game = new WalkGame(start);
        var before = Enumerable.Range(6, game.World.Creatures.Count - 6).Where(i => game.World.Creatures[i].InUse != 0).ToDictionary(i => i, i => game.World.Creatures[i].Position);
        for (uint n = 0; n < LongRun; n++)
        {
            game.Frame(WalkScript.For(n));
        }
        // in the session's recording 9 of these 99 move by more than 100 units in 5,700 frames, so a few is what to expect
        var moved = before.Count(p => Distance(p.Value, game.World.Creatures[p.Key].Position) > 100f);
        Assert.True(moved >= 3, $"only {moved} of {before.Count} creatures moved");
        foreach (var slot in before.Keys)
        {
            var at = game.World.Creatures[slot].Position;
            Assert.True(float.IsFinite(at.X) && float.IsFinite(at.Y) && float.IsFinite(at.Z), $"creature {slot} at {at}");
        }
    }

    /// <summary>The party set down with a tree dead ahead does not pass it: it stops at its radius.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void ATreeStopsTheParty()
    {
        if (Start() is not { } start)
        {
            return;
        }
        var game = new WalkGame(start);
        // a tree that stands on open ground, away from the buildings and the water
        var tree = game.World.World.TerrainObjects.Values.Where(o => o.Slot < 2715 && o.ModelRadius >= 200f).First(o => StandsClear(game, o));
        AssertBlockedBy(start, tree, "tree");
    }

    /// <summary>The same with a prop of the level's own list.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void APropStopsTheParty()
    {
        if (Start() is not { } start)
        {
            return;
        }
        var game = new WalkGame(start);
        var prop = game.World.World.TerrainObjects.Values.Where(o => o.Slot >= 2715 && o.ModelRadius >= 200f && o.Visible != 0).First(o => StandsClear(game, o));
        AssertBlockedBy(start, prop, "prop");
    }

    // new: an object with a free run of 3,000 units west of it, on land, away from the buildings
    private static bool StandsClear(WalkGame game, WorldObject o)
    {
        const float Corridor = 1200f, Run = 4000f;
        var world = game.World.World;
        if (o.Position.Y <= 100f || InBuilding(game, o))
        {
            return false;
        }
        return world.TerrainObjects.Values.All(k => k == o || k.Position.X >= o.Position.X || k.Position.X < o.Position.X - Run || MathF.Abs(k.Position.Z - o.Position.Z) > Corridor);
    }

    private static bool InBuilding(WalkGame game, WorldObject o) => game.Scene.BspNames.Count > 0 && Enumerable.Range(0, game.Scene.BspNames.Count).Any(i =>
    {
        var p = game.Scene.Placements[i];
        return o.Position.X >= p.MinX - 2000f && o.Position.X <= p.MaxX + 2000f && o.Position.Z >= p.MinZ - 2000f && o.Position.Z <= p.MaxZ + 2000f;
    });

    private static void AssertBlockedBy(WalkStart start, WorldObject target, string what)
    {
        var at = target.Position;
        var startAt = new Vec3(at.X - 3000f, at.Y + 100f, at.Z);
        var blocked = WalkEastFrom(start, startAt);
        var distance = Distance(blocked, at);
        Assert.True(Distance(blocked, startAt) > 1500f, $"the party did not walk: it is at {blocked}, it set off from {startAt}");
        Assert.True(distance >= target.ModelRadius * 0.7f, $"the party is {distance} from the {what}, whose radius is {target.ModelRadius}: it walked through it");
        Assert.True(blocked.X < at.X, $"the party passed the {what}: {blocked}");

        // the same walk with the object taken away goes past it: the object is what stopped it
        //
        var without = start with
        {
            Objects = start.Objects.Where(o => o.Placed.Tag != target.ObjectTag).ToList(),
            Foliage = [.. start.Foliage.Select(f => f with { ByKind = [.. f.ByKind.Select(o => o?.Placed.Tag == target.ObjectTag ? null : o)] })],
        };
        var free = WalkEastFrom(without, startAt);
        Assert.True(free.X > at.X + 200f, $"with the {what} gone the party still stopped at {free}, the {what} stands at {at}: something else is in the way");
    }

    private static Vec3 WalkEastFrom(WalkStart start, Vec3 startAt)
    {
        const uint Frames = 450;
        var heading = HeadingFor(new Vec3(1f, 0f, 0f));
        var members = start.Game.Members.Select(m => m with { Position = startAt, Angles = new Vec3(0f, heading, 0f) }).ToList();
        var rotation = start.Game.CameraRotation.Select(_ => new Vec3(0f, heading, 0f)).ToList();
        var game = new WalkGame(start with { Game = start.Game with { Members = members, CameraRotation = rotation } });
        var forward = (ushort)WalkButtons.Forward;
        for (uint n = 0; n < Frames; n++)
        {
            game.Frame(new FrameInput(n, 33, forward, 0, 0, -1));
        }
        return game.World.World.CreatureObjects[start.Game.Steered].Creature!.Position;
    }

    // new: finds the heading whose orientation faces a direction, by trying them
    private static float HeadingFor(Vec3 direction)
    {
        var best = 0f;
        var bestDot = -2.0;
        for (var h = 0; h < 1024; h += 8)
        {
            var c = new Creature { Angles = new Vec3(0f, h, 0f) };
            CreatureMotion.UpdateMatrix(c);
            var dot = c.Facing.X * direction.X + c.Facing.Z * direction.Z;
            if (dot > bestDot)
            {
                bestDot = dot;
                best = h;
            }
        }
        return best;
    }

    private static float Distance(Vec3 a, Vec3 b)
    {
        var dx = a.X - b.X;
        var dz = a.Z - b.Z;
        return MathF.Sqrt((dx * dx) + (dz * dz));
    }
}
