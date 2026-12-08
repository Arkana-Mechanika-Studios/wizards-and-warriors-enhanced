using WW.TestSupport;
using WW.Content.Saves;
using WW.Core;
using WW.Core.Composition;
using WW.Core.Creatures;
using WW.Core.World;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The walk in the crypt (the original's save there, level 1):
/// - a crate or barrel clicked: the steered member walks to it, examines it (no trap), swings (SmashTheCrate_: the action word 10 and the queued smash) and the
///   swing's frame smashes it (ExecSmash_): the prop is replaced by its broken record in the same slot;
/// - a barrel grabbed with the latch tool (ready mode 0x1E): the member holds it (OpLatchProp_, line 29) and walking drags it along; a second grab lets go (line 30).
/// Every check reads the C# state; no game text is written here.
/// </summary>
// new: replaces nothing in the original; the walk's check of the smash order and the latch
public sealed class WalkSmashAndLatchTests
{
    private const int FrameMs = 33, LatchMode = 0x1E;
    private const byte Smashable = 0x40;
    private const float StandOff = 400f;

    private static WalkStart? Load()
    {
        var game = WalkGameTests.GameFolder();
        var save = string.IsNullOrEmpty(game) ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "crypt-game00.sav"));
        if (string.IsNullOrEmpty(game) || save is null || !File.Exists(save))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the walk needs WW_GAME_DIR and crypt-game00.sav");
            return null;
        }
        return LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(save)), new FolderGameFiles(game!)).WithoutSavedReadyModes();
    }

    private static void Frame(WalkGame game, ref uint n, WalkButtons buttons = WalkButtons.None, int pick = -1) =>
        game.Frame(new FrameInput(n++, FrameMs, (ushort)buttons, 0, 0, pick));

    private static int PickOf(WalkGame game, uint tag) => Enumerable.Range(0, 40000).First(p => game.Scene.TagOf(p) == tag);

    // a prop of a kind the test asks for, the nearest to the party's start that has a free side, and the party set down there (the members are all put on one
    // spot and spread out): a side is free when the steered member, set down there, can walk back from it
    private static (WalkGame Game, int Slot) Beside(WalkStart start, Func<StartingProp, bool> kind)
    {
        var probe = new WalkGame(start);
        var party = probe.World.World.CreatureObjects[start.Game.Steered].Position;
        var props = start.Game.Props.Where(p => kind(p.Value) && probe.World.World.TerrainObjects.ContainsKey(p.Key))
            .OrderBy(p => Distance(probe.World.World.TerrainObjects[p.Key].Position, party)).Select(p => p.Key).Take(8);
        foreach (var slot in props)
        {
            var at = probe.World.World.TerrainObjects[slot].Position;
            foreach (var (dx, dz) in new[] { (0f, StandOff), (StandOff, 0f), (0f, -StandOff), (-StandOff, 0f) })
            {
                var place = new[] { at.X + dx, at.Y + 50f, at.Z + dz, 0f };
                var trial = new WalkGame(LevelLoader.Placed(start, place));
                uint n = 0;
                Frame(trial, ref n);
                var from = trial.World.World.CreatureObjects[start.Game.Steered].Position;
                for (var i = 0; i < 30; i++)
                {
                    Frame(trial, ref n, WalkButtons.Back);
                }
                if (Distance(trial.World.World.CreatureObjects[start.Game.Steered].Position, from) > 200f && Distance(from, at) < 2f * StandOff)
                {
                    return (new WalkGame(LevelLoader.Placed(start, place)), slot);
                }
            }
        }
        throw new InvalidOperationException("no prop of the kind with a free side");
    }

    /// <summary>A crate is smashed: clicked, walked to, swung at, and replaced by its broken record; the member's action word was the smash's (10).</summary>
    [Fact]
    public void ACrateClickedIsSwungAtAndSmashed()
    {
        if (Load() is not { } start)
        {
            return;
        }
        var (game, slot) = Beside(start, p => (p.Kind2 & Smashable) != 0 && p.Replacement > 0);
        var replacement = start.Game.Props[slot].Replacement;
        var steered = start.Game.Steered;
        uint n = 0;
        Frame(game, ref n);
        Frame(game, ref n, WalkButtons.Use, PickOf(game, (uint)ObjectRef.Prop(slot).Word));
        var swung = false;
        for (var i = 0; i < 900 && game.World.Crates.Made.All(m => m.Slot != slot); i++)
        {
            swung |= game.World.Creatures[steered].Action == CreatureAction.Smashing;
            Frame(game, ref n);
        }
        Assert.True(swung, "the member swings (the smash's action word)");
        Assert.Single(game.World.Crates.Made, m => m.Slot == slot);
        Assert.Equal(replacement, start.Game.Props[slot].Record);
    }

    /// <summary>A barrel is grabbed with the latch tool and dragged as the party walks; grabbing it again lets it go.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void ABarrelGrabbedIsDraggedAndLetGo()
    {
        if (Load() is not { } start)
        {
            return;
        }
        var (game, slot) = Beside(start, p => p.Name.StartsWith("Barrel", StringComparison.Ordinal) && (p.MassBits & 0x7FFFFFFF) != 0);
        var steered = start.Game.Steered;
        game.World.Controls.Modes[steered] = LatchMode;
        var tag = ObjectRef.Prop(slot).Word;
        uint n = 0;
        Frame(game, ref n);
        Frame(game, ref n, WalkButtons.Use, PickOf(game, (uint)tag));
        for (var i = 0; i < 600 && game.World.Motion.LatchedProp[steered] != tag; i++)
        {
            Frame(game, ref n);
        }
        Assert.Equal(tag, game.World.Motion.LatchedProp[steered]);
        var barrel = game.World.World.TerrainObjects[slot];
        var me = game.World.World.CreatureObjects[steered];
        foreach (var walk in new[] { WalkButtons.Back, WalkButtons.StepLeft })
        {
            var (barrelFrom, memberFrom) = (barrel.Position, me.Position);
            for (var i = 0; i < 30; i++)
            {
                Frame(game, ref n, walk);
            }
            var moved = Distance(me.Position, memberFrom);
            Assert.True(moved > 200f, $"the member walks ({walk})");
            // the barrel is pulled along: it keeps to the member's side (within a tenth of the member's way)
            Assert.True(Distance(barrel.Position, barrelFrom) > 0.9f * moved, $"the barrel is dragged ({walk}: {barrelFrom} to {barrel.Position}, the member {moved})");
        }
        for (var i = 0; i < 30; i++)
        {
            Frame(game, ref n);
        }
        Frame(game, ref n, WalkButtons.Use, PickOf(game, (uint)tag));
        for (var i = 0; i < 600 && game.World.Motion.LatchedProp[steered] != 0; i++)
        {
            Frame(game, ref n);
        }
        Assert.Equal(0, game.World.Motion.LatchedProp[steered]);
    }

    private static float Distance(Vec3 a, Vec3 b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));
}
