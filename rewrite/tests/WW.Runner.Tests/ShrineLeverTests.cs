using WW.Content.Saves;
using WW.Core.Events;
using WW.Core.RuleSets;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// Q6/Q7: the isle's shrine lever W4 (level 11) loads level 10 by trigger T10, and the original keeps the party's place
/// inside the shrine, which in level 10 is the flooded lever room: the party arrives under water and drowns standing. Fixed (switch Q6) sets it down in the
/// dry room below that room instead; Classic keeps the original. The fixture made-q6-lever is fix4b's made save, the party before the lever.
/// </summary>
public sealed class ShrineLeverTests
{
    private const int Lever = 4, Frames = 460;

    // the save played with the rules, the lever pulled by the leader, the segment's change and a few seconds after it: the leader's place and whether it is
    // under water, and the party's lowest hit points against their start
    private static (int Spoke, Core.Vec3 At, bool Under, bool Hurt)? Pull(GameRules rules)
    {
        var game = WalkGameTests.GameFolder();
        var path = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "made-q6-lever.sav"));
        if (game is null || path is null || !File.Exists(path))
        {
            TestSettings.NotRun("NOT RUN: ShrineLeverTests needs the game folder and fixtures/made-q6-lever.sav");
            return null;
        }
        var save = SaveGameReader.Parse(File.ReadAllBytes(path)) with { GameRules = rules };
        var walk = new WalkGame(LevelLoader.Load(save, new FolderGameFiles(game)));
        var events = walk.World.Events!;
        var lever = events.World.Switches[Lever];
        var key = lever.IsEntity == 1 ? SwitchHits.EntityKey | (uint)(lever.ObjectId / 100_000) << 16 | (uint)(lever.ObjectId % 100_000)
            : unchecked((uint)events.World.Ids.Tag(lever.ObjectId));
        var party = walk.World.World.Party;
        var before = party.Select(m => walk.World.Creatures[m].HitPoints).ToArray();
        events.HitTheSwitch(party[0], key, 0, 0);
        var underwater = false;
        for (uint f = 1; f <= Frames; f++)
        {
            walk.Frame(new HostApi.FrameInput(f, 45, 0, 320, 200, 0));
            underwater |= walk.Start.Spoke == 10 && f > 60 && walk.World.Simulation.Underwater;
        }
        var w = walk.World;
        var hurt = w.World.Party.Select((m, i) => w.Creatures[m].HitPoints < before[i] - 500).Any(h => h);
        return (walk.Start.Spoke, w.Creatures[w.World.Party[0]].Position, underwater, hurt);
    }

    [Fact]
    public void ClassicArrivesInTheFloodedLeverRoomAndFixedBelowIt()
    {
        if (Pull(GameRules.Classic) is not { } classic || Pull(GameRules.Fixed) is not { } fixedRules)
        {
            return;
        }
        // Classic: the place inside the shrine, which is the flooded room B32 of level 10 (fix4b's probe: 216160, -27616, 37644), and the party drowns
        Assert.Equal(10, classic.Spoke);
        Assert.Equal((216160f, 37644f), (classic.At.X, classic.At.Z));
        Assert.InRange(classic.At.Y, -28000f, -19024f);
        Assert.True(classic.Under && classic.Hurt, $"Classic: under water {classic.Under}, drowning {classic.Hurt}");
        // Fixed: the dry room's floor below it, dry, no drowning
        Assert.Equal(10, fixedRules.Spoke);
        Assert.True(fixedRules.At.Y < -33000f, $"Fixed: the party is at {fixedRules.At}, not in the room below the flooded one");
        Assert.False(fixedRules.Under, "Fixed: the party is under water");
        // the switch alone decides
        Assert.Equal(classic.At, Pull(GameRules.Fixed.With(RuleSwitches.ShrineLeverArrivesDry, false))!.Value.At);
    }
}
