using WW.Content.Saves;
using WW.Core;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Physics;
using WW.Core.RuleSets;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// The Fixed-only switches the walk's frames show, on the fixture save100-game00 played Classic and Fixed: the keys behind a question
/// (6.13), items dropped on a low object (KD-1), a rider at a ladder (8.19a), a gone prop's sound (PB-creak) and an NPC left alone (R2-encounters).
/// </summary>
// new: tests WalkGame.ScreenLoopKeys, ObjectCollider.Slide's marked items and PropSounds.Frame under both presets
public sealed class FixedWalkRulesTests
{
    private const uint FrameMs = 45;

    private static WalkStart? Start(GameRules rules)
    {
        var game = WalkGameTests.GameFolder();
        if (game is null || TestSettings.SaveFile(game) is not { } save)
        {
            TestSettings.NotRun("NOT RUN: needs WW_GAME_DIR and the fixture save");
            return null;
        }
        return LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(save)) with { GameRules = rules }, new FolderGameFiles(game)).WithoutSavedReadyModes();
    }

    private static void Frames(WalkGame walk, ref uint n, int count, WalkButtons buttons = WalkButtons.None, WalkCommands commands = WalkCommands.None)
    {
        for (var i = 0; i < count; i++)
        {
            walk.Frame(new FrameInput(n++, FrameMs, (ushort)buttons, 320, 200, 0) { Commands = commands });
        }
    }

    [Fact]
    public void TheViewDistanceKeysDoNotActBehindAQuestionInFixed()
    {
        foreach (var (rules, moves) in new[] { (GameRules.Classic, true), (GameRules.Fixed, false) })
        {
            if (Start(rules) is not { } start)
            {
                return;
            }
            var walk = new WalkGame(start);
            uint n = 0;
            Frames(walk, ref n, 3);
            Frames(walk, ref n, 1, commands: WalkCommands.Pause);
            Frames(walk, ref n, 2);
            Assert.NotNull(walk.Question);
            var before = walk.World.Sky.ViewDistance;
            Frames(walk, ref n, 6, commands: WalkCommands.ViewDistanceIn);
            Assert.Equal(moves, walk.World.Sky.ViewDistance != before);
        }
    }

    // the item dropped over a low prop of the level (a crate or a headstone: at most 700 wide and 600 high) falls for a few seconds: its height over the
    // prop's top, and its distance from the prop's middle
    private static (float OverTop, float FromMiddle)? DroppedOnAProp(GameRules rules)
    {
        if (Start(rules) is not { } start)
        {
            return null;
        }
        var probe = new WalkGame(start);
        var prop = probe.World.World.TerrainObjects.Values.Where(o => o.Kind == ObjectKind.Prop && o.ModelRadius is >= 256f and <= 700f && o.ModelLift is >= 100f and <= 600f)
            .OrderBy(o => o.ObjectTag).FirstOrDefault();
        Assert.NotNull(prop);
        var at = prop.CollisionBase;
        var walk = new WalkGame(LevelLoader.Placed(start, [at.X + 900f, at.Y + 200f, at.Z, 0f]));
        var slot = walk.World.Items.World.Drop(5, at with { Y = at.Y + prop.ModelLift + 1500f }, 0, null);
        Assert.NotEqual(0, slot);
        var body = walk.World.ItemObjects.Body(slot)!;
        uint n = 0;
        Frames(walk, ref n, 120);
        var (dx, dz) = (body.Position.X - at.X, body.Position.Z - at.Z);
        return (body.Position.Y - (at.Y + prop.ModelLift), MathF.Sqrt(dx * dx + dz * dz));
    }

    [Fact]
    public void AnItemDroppedOnALowObjectSlidesOffInFixed()
    {
        if (DroppedOnAProp(GameRules.Classic) is not { } classic || DroppedOnAProp(GameRules.Fixed) is not { } @fixed)
        {
            return;
        }
        Assert.True(classic.OverTop > -50f, $"Classic: the item lies {classic.OverTop} over the prop's top, {classic.FromMiddle} from its middle");
        Assert.True(@fixed.OverTop < -200f, $"Fixed: the item lies {@fixed.OverTop} over the prop's top, {@fixed.FromMiddle} from its middle");
    }

    // the steered member by the ladder of WalkEventInstructionsTests, marked as riding: whether the ladder's touch (LadderClimb_) takes hold of it
    private static bool? ARiderHolds(GameRules rules)
    {
        if (Start(rules) is not { } start)
        {
            return null;
        }
        var probe = new WalkGame(start);
        var ladderSlot = probe.World.Events!.World.Ids.Slot(WalkEventInstructionsTests.LadderObjectId);
        var walk = new WalkGame(LevelLoader.Placed(start, WalkEventInstructionsTests.ByTheLadder(probe.World.World.TerrainObjects[ladderSlot].Position)));
        uint n = 0;
        Frames(walk, ref n, 1);
        var events = walk.World.Events!;
        var steered = walk.World.Steered;
        walk.World.Creatures[steered].Flags2 &= ~MoveFlags2.Ladder;
        walk.World.Creatures[steered].Riding = CreatureTable.Slots - 1;
        new Core.Events.EventEffects(events.World, events.DeedState, null!) { GameRules = rules }.LadderClimb(steered, [ladderSlot]);
        return (walk.World.Creatures[steered].Flags2 & MoveFlags2.Ladder) != 0;
    }

    [Fact]
    public void ARiderTakesNoHoldOfALadderInFixed()
    {
        if (ARiderHolds(GameRules.Classic) is not { } classic || ARiderHolds(GameRules.Fixed) is not { } @fixed)
        {
            return;
        }
        Assert.True(classic);
        Assert.False(@fixed);
    }

    // a recorder of the props' sounds
    private sealed class Sounds : Core.Events.IPropSoundSeams
    {
        public List<int> Stopped { get; } = [];

        public int Play(int sound, int loop, Core.Sound.SoundPlace place, int obj, Vec3 offset) => 7;

        public void Stop(int sound, int voice) => Stopped.Add(sound);
    }

    [Fact]
    public void AGonePropsLoopingSoundStopsInFixed()
    {
        foreach (var (rules, stops) in new[] { (GameRules.Classic, false), (GameRules.Fixed, true) })
        {
            if (Start(rules) is not { } start)
            {
                return;
            }
            var walk = new WalkGame(start);
            var events = walk.World.Events!;
            var sounds = new Sounds();
            var table = new Core.Events.PropSounds(events.World, events.DeedState, sounds) { GameRules = rules };
            var prop = events.World.Objects.TerrainObjects.First(p => p.Value.Kind == ObjectKind.Prop);
            table.Table[0] = new Core.Events.PropSound { Object = prop.Key, Sound = 40, Radius = 10_000_000 };
            table.Count = 1;
            table.Frame(0);
            events.World.Objects.TerrainObjects.Remove(prop.Key);
            table.Frame(0);
            Assert.Equal(0, table.Count);
            Assert.Equal(stops, sounds.Stopped.Contains(40));
        }
    }

    // from made-fix4b-q5s (level 8, Skull Castle, the playroom water): the level's own looping prop sounds as its props loaded them (StartPropSounds); one
    // Mystic Fire's (sound 528, radius 3072) is copied into a recorded table, the listener set at the fire so its loop starts, then the fire is gone.
    // Returns whether the loop started, and whether its voice was stopped as the entry left the table (null: not run)
    private static (bool Started, bool Stopped)? AMysticFireGoes(GameRules rules)
    {
        const short MysticFire = 528;
        var game = WalkGameTests.GameFolder();
        var fixture = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "made-fix4b-q5s.sav"));
        if (fixture is null || !File.Exists(fixture))
        {
            TestSettings.NotRun("NOT RUN: needs WW_GAME_DIR and the fixture made-fix4b-q5s");
            return null;
        }
        var walk = new WalkGame(LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(fixture)) with { GameRules = rules }, new FolderGameFiles(game!)));
        var events = walk.World.Events!;
        var level = events.PropSounds;
        var fire = Enumerable.Range(0, level.Count).Select(i => level.Table[i]).First(e => e.Sound == MysticFire);
        var sounds = new Sounds();
        var table = new Core.Events.PropSounds(events.World, events.DeedState, sounds) { GameRules = rules };
        table.Table[0] = fire with { Playing = 0 };
        table.Count = 1;
        var listener = walk.World.World.Party[0];
        events.World.Creatures[listener].Position = events.World.Objects.TerrainObjects[fire.Object].Position;
        table.Frame(listener);
        var started = table.Table[0].Playing == 1;
        events.World.Objects.TerrainObjects.Remove(fire.Object);
        table.Frame(listener);
        return (started, sounds.Stopped.Contains(MysticFire));
    }

    [Fact]
    public void ASkullCastleFiresLoopStopsWhenItGoesInFixed()
    {
        if (AMysticFireGoes(GameRules.Classic) is not { } classic || AMysticFireGoes(GameRules.Fixed) is not { } @fixed)
        {
            return;
        }
        Assert.Equal((true, false), classic);
        Assert.Equal((true, true), @fixed);
    }

    // from made-brahmar (level 3, world state 4,56 set: Brahmar, NPC 34, leaves the party at once and stays in the level): the frames of 90 game seconds
    // whose NPC hold (gNpcStopTime) is 0, after the first 61 seconds (the hold the save and the leaving left has run out by then)
    private static int? FramesWithNoHold(GameRules rules)
    {
        var game = WalkGameTests.GameFolder();
        var fixture = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "made-brahmar.sav"));
        if (fixture is null || !File.Exists(fixture))
        {
            TestSettings.NotRun("NOT RUN: needs WW_GAME_DIR and the fixture made-brahmar");
            return null;
        }
        var walk = new WalkGame(LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(fixture)) with { GameRules = rules }, new FolderGameFiles(game!)));
        uint n = 0;
        var free = 0;
        for (var i = 0; i < 2000; i++)
        {
            Frames(walk, ref n, 1);
            free += i * FrameMs > 61_000 && walk.World.Npcs.Npc.StopTime == 0 ? 1 : 0;
        }
        return free;
    }

    [Fact]
    public void AnNpcLeftAloneHoldsBackNoEncounterInFixed()
    {
        if (FramesWithNoHold(GameRules.Classic) is not { } classic || FramesWithNoHold(GameRules.Fixed) is not { } @fixed)
        {
            return;
        }
        Assert.Equal(0, classic);
        Assert.True(@fixed > 100, $"Fixed: {@fixed} frames with no hold");
    }
}
