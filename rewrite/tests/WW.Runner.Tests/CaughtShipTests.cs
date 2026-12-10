using WW.Content.Saves;
using WW.Core;
using WW.Core.Collision;
using WW.Core.RuleSets;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// 8.19b-ships and G20: the Ship O' The Sea the original sailed into the shallows beside the Marooned Shipwreck (the fixture
/// made-runs4-shipj, the original's own save, member 0 at the wheel) has its footprint cutting into the wreck's. The original keeps it there whatever is
/// steered, and "Going ashore..." leaves the party aboard (fix4-b.md, Q17): a soft lock, so the fix is on in both modes. Classic and Fixed let it turn
/// and sail off; with the switch turned off it stays, as in the original.
/// </summary>
// new: tests TurningMover.Holds under both presets
public sealed class CaughtShipTests
{
    private const string Fixture = "made-runs4-shipj";
    private const int Ship = 19, Wreck = 24;
    private const uint FrameMs = 45;

    private static WalkGame? Start(GameRules rules)
    {
        var game = WalkGameTests.GameFolder();
        var save = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", Fixture + ".sav"));
        if (save is null || !File.Exists(save))
        {
            TestSettings.NotRun("NOT RUN: needs WW_GAME_DIR and the fixture " + Fixture);
            return null;
        }
        return new WalkGame(LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(save)) with { GameRules = rules }, new FolderGameFiles(game!)));
    }

    // the ship's place and heading after the wheel is steered: forward, a turn right held, forward again (the original's keys: up, keypad 6)
    private static (Vec3 From, Vec3 To, float Turned)? Steered(GameRules rules)
    {
        if (Start(rules) is not { } walk)
        {
            return null;
        }
        var body = walk.World.World.CreatureObjects[Ship];
        Assert.True(body.Turning!.MoveCollides(default, walk.World.World.CreatureObjects[Wreck].Turning!), "the fixture's ship is not caught on the wreck");
        var (from, heading) = (body.Position, body.Heading);
        uint n = 1;
        foreach (var (buttons, frames) in new[] { (WalkButtons.Forward, 60), (WalkButtons.TurnRight, 40), (WalkButtons.Forward, 120) })
        {
            for (var i = 0; i < frames; i++)
            {
                walk.Frame(new FrameInput(n++, FrameMs, (ushort)buttons, 320, 200, 0));
            }
        }
        return (from, body.Position, body.Heading - heading);
    }

    [Trait("Speed", "Slow")]
    [Fact]
    public void AShipCaughtOnTheWreckSailsOffInBothModesAndStaysWithTheSwitchOff()
    {
        if (Steered(GameRules.Classic.With(RuleSwitches.CaughtShipsGoFree, false)) is not { } original
            || Steered(GameRules.Classic) is not { } classic || Steered(GameRules.Fixed) is not { } fixd)
        {
            return;
        }
        Assert.Equal((original.From.X, original.From.Z), (original.To.X, original.To.Z));
        Assert.Equal(0f, original.Turned);
        foreach (var (name, run) in new[] { ("Classic", classic), ("Fixed", fixd) })
        {
            var sailed = VectorMath.Magnitude(VectorMath.Delta(run.From, run.To) with { Y = 0f });
            Assert.True(sailed > 1000f, $"in {name} the ship moved only {sailed} (turned {run.Turned})");
        }
    }
}
