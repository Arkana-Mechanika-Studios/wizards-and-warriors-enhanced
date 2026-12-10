using WW.Core.Events;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Tests.SaveMaking;
using WW.Runner.Walk;
using WW.TestSupport;
using Xunit.Abstractions;

namespace WW.Runner.Tests;

/// <summary>
/// D-Q14/G13, fixed in both modes: the Colosseum's turning room (level 9, BSP 1 entity 2, trigger 17, speed 2) on frames shorter than
/// the design frame. The original rounds each frame's turn alone, so at 7 ms frames (144 Hz) it never turns; it now keeps the fraction and turns by the time.
/// The made save r3-q14 (repro 3) has the party in the room; frames of 45 ms play as before. And a MOVEENTITY (op 47), which counts its distance in raw
/// speed once a frame: level 2's trigger 72 moves BSP 2's entity 17 (speed 8, limit 64) eight frames, so at 7 ms frames it went a sixth of its way.
/// </summary>
public sealed class DesignFrameTests(ITestOutputHelper output)
{
    private const int RoomBsp = 1, RoomEntity = 2, StartAngle = 120;

    // the room's angle after the frames of frameMs that make up seconds of play
    private static float RoomAngle(string fixture, string game, uint frameMs, int seconds, ITestOutputHelper? log = null)
    {
        var walk = new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(fixture), new FolderGameFiles(game)));
        var frames = seconds * 1000 / (int)frameMs;
        var doors = walk.World.Events!.Doors[RoomBsp];
        var room = doors.Entities[doors.Lookup[RoomEntity]];
        for (var f = 1; f <= frames; f++)
        {
            walk.Frame(new FrameInput((uint)f, frameMs, 0, 320, 200, 0));
            if (log is not null && f % (5000 / (int)frameMs) == 0)
            {
                log.WriteLine($"{frameMs} ms frame {f}: angle {room.Angle}, clock {walk.World.Simulation.Clock.Seconds}");
            }
        }
        return room.Angle;
    }

    private static string? Fixture(out string? game)
    {
        game = WalkGameTests.GameFolder();
        var fixture = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "made-r3-q14.sav"));
        if (fixture is null || !File.Exists(fixture))
        {
            TestSettings.NotRun("NOT RUN: needs WW_GAME_DIR and the fixture made-r3-q14");
            return null;
        }
        return fixture;
    }

    [Trait("Speed", "Slow")]
    [Fact]
    public void TheTurningRoomTurnsOnShortFramesByTheTime()
    {
        if (Fixture(out var game) is not { } fixture)
        {
            return;
        }
        // 444 frames of 45 ms: 2 a frame, as the original (the rounded 1.8)
        var design = RoomAngle(fixture, game!, 45, 20, output);
        Assert.Equal(StartAngle + 2 * 444, design);
        // 2,857 frames of 7 ms: by the time, 2 each 50 ms (the step's fraction kept): 800, where the original stays at 120
        var fast = RoomAngle(fixture, game!, 7, 20, output);
        Assert.InRange(fast - StartAngle, 780, 820);
    }

    // level 2 from save100-game00's party: state 2,87 changed (trigger 72's MOVEENTITY), then frames of frameMs for a second; entity 17's place on its axis
    private static float CrusherMoved(string game, string fixtures, uint frameMs)
    {
        const int CrusherBsp = 2, Crusher = 17, State87 = 87, Read = 2;
        var made = SaveMaker.Make(SaveRecipe.Parse("save l2\nfrom save100-game00\nsegment 2,-1,-1,0,0\nframes 2\n")[0], fixtures, game);
        var walk = new WalkGame(LevelLoader.LoadSave(made.Save, new FolderGameFiles(game)));
        var events = walk.World.Events!;
        var at = events.MoveEntity(CrusherBsp, Crusher, 0f, 1, Read).Position;
        events.World.States[State87] = (byte)(events.World.States[State87] ^ 1);
        for (var f = 1; f <= 1000 / (int)frameMs; f++)
        {
            walk.Frame(new FrameInput((uint)f, frameMs, 0, 320, 200, 0));
        }
        return MathF.Abs(events.MoveEntity(CrusherBsp, Crusher, 0f, 1, Read).Position - at);
    }

    [Trait("Speed", "Slow")]
    [Fact]
    public void AMoveEntityGoesItsWayOnShortFrames()
    {
        var game = WalkGameTests.GameFolder();
        if (game is null || TestSettings.SaveFile(game) is not { } fixture)
        {
            TestSettings.NotRun("NOT RUN: needs WW_GAME_DIR and the fixture save");
            return;
        }
        var fixtures = Path.GetDirectoryName(fixture)!;
        var design = CrusherMoved(game, fixtures, 45);
        var fast = CrusherMoved(game, fixtures, 7);
        output.WriteLine($"45 ms: {design}, 7 ms: {fast}");
        // eight design frames of 8 * 45 / 50: 57.6
        Assert.Equal(57.6f, design, 0.01f);
        Assert.InRange(fast, design * 0.9f, design * 1.1f);
    }

    private static WalkGame? Fixture100()
    {
        var game = WalkGameTests.GameFolder();
        if (game is null || TestSettings.SaveFile(game) is not { } fixture)
        {
            TestSettings.NotRun("NOT RUN: needs WW_GAME_DIR and the fixture save");
            return null;
        }
        return new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(fixture), new FolderGameFiles(game)));
    }

    /// <summary>
    /// 1.1.21d, 1.1.22: the spell effects' step (HandleSpellEFX_), whose counts are per frame (a magic shield's 0.0625 a frame), is made once per design frame
    /// of time on short frames, with that time; on frames of 45 ms it is made every frame, as the original.
    /// </summary>
    [Fact]
    public void TheEffectsStepOncePerDesignFrame()
    {
        if (Fixture100() is not { } walk)
        {
            return;
        }
        var stepped = new List<int>();
        for (uint f = 1; f <= 14; f++)
        {
            walk.Frame(new FrameInput(f, 7, 0, 320, 200, 0));
            stepped.Add(walk.World.Effects.Table.FrameMs);
        }
        // the first six frames wait (the table keeps the load's 0), the seventh steps 49 ms, the fourteenth the next 49
        Assert.Equal([0, 0, 0, 0, 0, 0, 49, 49, 49, 49, 49, 49, 49, 49], stepped);
        walk.Frame(new FrameInput(15, 45, 0, 320, 200, 0));
        Assert.Equal(45, walk.World.Effects.Table.FrameMs);
    }

    /// <summary>
    /// 1.1.21e: a blast's push (BlastMonster_, the impulse in world_physics_) ends when the next frame's travel is under 16, so on short frames it ended early
    /// (at 7 ms while the push was six times as fast); a short frame now tests the design frame's travel, and the push lasts as long as on frames of 45 ms.
    /// The steered member walks forward (so its move and physics run each frame) and is blasted.
    /// </summary>
    [Fact]
    public void ABlastPushesAsLongOnShortFrames()
    {
        static int PushMs(WalkGame walk, uint frameMs)
        {
            var mon = walk.World.World.Party[0];
            walk.World.Deeds.Effects.Blast(mon, new Core.Vec3(1f, 0f, 0f), 40000f);
            var ms = 0;
            for (uint f = 1; f <= 3000 / frameMs && (walk.World.Creatures[mon].Flags & Core.Physics.MoveFlags.Impulse) != 0; f++)
            {
                walk.Frame(new FrameInput(f, frameMs, (ushort)WalkButtons.Forward, 320, 200, 0));
                ms += (int)frameMs;
            }
            return ms;
        }
        if (Fixture100() is not { } design || Fixture100() is not { } fast)
        {
            return;
        }
        var designMs = PushMs(design, 45);
        var fastMs = PushMs(fast, 7);
        output.WriteLine($"45 ms frames: {designMs} ms, 7 ms frames: {fastMs} ms");
        Assert.True(designMs >= 450, $"the push lasted {designMs} ms");
        Assert.InRange(fastMs, designMs * 0.8, designMs * 1.25);
    }
}
