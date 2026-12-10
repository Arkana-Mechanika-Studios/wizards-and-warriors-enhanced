using WW.Core.Physics;
using WW.Core.RuleSets;
using WW.Core.SpellAnimation;
using Xunit;

namespace WW.Core.Tests;

/// <summary>
/// Two Fixed-only switches of the movement: G17, a ladder climbed down by a step backwards (<c>Calc_LadderVelocity_</c> has no speed
/// below 0), and 1.1.17d, a clipped effect's graphic object moved by the clip's difference (<c>EFX_Move_Collide_</c> adds the clipped place itself).
/// </summary>
// new: tests WorldMover.LadderSpeed and EffectSteering.BodyShift under both presets
public sealed class FixedMoveRulesTests
{
    // a member facing north (heading 0: +z) at the origin
    private static Creature Member(Vec3 at) => new() { Position = at };

    [Fact]
    public void AStepForwardOnALadderClimbsUpEitherWay()
    {
        foreach (var rules in new[] { GameRules.Classic, GameRules.Fixed })
        {
            var c = Member(new Vec3(0f, 0f, 20f));
            Assert.Equal(4000f, WorldMover.LadderSpeed(c, default, rules));
        }
    }

    [Fact]
    public void AStepBackwardsOnALadderClimbsUpInClassicAndDownInFixed()
    {
        var classic = Member(new Vec3(0f, 0f, -20f));
        Assert.Equal(4000f, WorldMover.LadderSpeed(classic, default, GameRules.Classic));
        Assert.Equal(-20f, classic.Position.Z);
        var @fixed = Member(new Vec3(0f, 0f, -20f));
        Assert.Equal(-4000f, WorldMover.LadderSpeed(@fixed, default, GameRules.Fixed));
        Assert.Equal(0f, @fixed.Position.Z);          // the step back is undone: the member stays at the rungs
    }

    [Fact]
    public void AClippedEffectsBodyMovesByTheClipInFixed()
    {
        var (unclipped, clipped) = (new Vec3(1000f, 50f, 2000f), new Vec3(990f, 50f, 1980f));
        Assert.Equal(clipped, EffectSteering.BodyShift(unclipped, clipped, GameRules.Classic));
        Assert.Equal(new Vec3(-10f, 0f, -20f), EffectSteering.BodyShift(unclipped, clipped, GameRules.Fixed));
    }
}
