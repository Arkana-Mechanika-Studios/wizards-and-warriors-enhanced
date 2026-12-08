using WW.Core.World;
using WW.Runner.Screens;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

public sealed class HoverHealthTests
{
    [Theory]
    [InlineData(1, 200, 50, 1, "low")]
    [InlineData(5, 8, 12, 7, "high")]
    [InlineData(4, 8, 12, 6, "middle")]
    [InlineData(9, 8, 12, 12, "high")]
    [InlineData(0, 200, 50, 0, "low")]
    public void RosterAndTargetUseTheTwoHitPointWords(short hp, short max, int width, int filled, string third)
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
            return;
        var game = new WalkGame(start);
        var slot = game.World.Steered;
        var creature = game.World.Creatures[slot];
        (creature.HitPoints, creature.MaxHitPoints) = (hp, max);
        var values = new WorldValues(game.World, start.Game, _ => 0);
        foreach (var prefix in new[] { "roster", "target" })
        {
            var panel = prefix == "roster" ? values.Parchment(slot, roster: new RosterTag(slot, default))
                : values.Parchment(slot, ObjectRef.Creature(slot).Value);
            Assert.Equal(third, panel.Text(prefix + ".third"));
            Assert.Equal(width.ToString(), panel.Text(prefix + ".width"));
            Assert.Equal(filled.ToString(), panel.Text(prefix + ".filled"));
        }
    }
}
