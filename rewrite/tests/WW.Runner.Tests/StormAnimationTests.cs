using WW.Core;
using WW.Core.Composition;
using WW.Core.SpellAnimation;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The storms' drawing objects (<c>StormSpell_Animate_</c>): as the effects' ticks pass, a fire storm's pieces are drawn at the model's next frames and its texture's
/// next phases, wrapping into the second range, the same for every piece; every check reads the C# state.
/// </summary>
// new: the check of the storms' model animation (no rule function behind it)
public sealed class StormAnimationTests
{
    private const float SpiderX = 91970f, SpiderZ = 35391f;
    private const int FireStorm = 61;

    /// <summary>A fire storm's pieces start at frame 0 and phase 0; after ticks they share one frame inside the model's second range and a phase of its texture.</summary>
    [Fact]
    public void AFireStormsPiecesStepWithTheTicks()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = new WalkGame(LevelLoader.Placed(start, [SpiderX, 2200f, SpiderZ + 3000f, 512f]));
        var effects = game.World.Effects;
        var r = effects.Table.Storms[0];
        r.Clear();
        r.InUse = 1;
        r.Kind = FireStorm;
        (r.Side, r.Up, r.Forward) = (new Vec3(1f, 0f, 0f), new Vec3(0f, 1f, 0f), new Vec3(0f, 0f, 1f));
        for (var k = 0; k < 3; k++)
        {
            r.Pieces[k].Flags = StormPiece.Alive;
            r.Pieces[k].Position = new Vec3(SpiderX + (100f * k), 2200f, SpiderZ);
        }
        Assert.All(StormPieces(effects), p => Assert.Equal((0, 0UL), (p.Frame, p.TexturePhases)));
        var (first, last) = effects.Seams.ModelFrames(EffectModelKind.FireStorm, true);
        var textures = effects.Seams.TextureFrames[EffectModelKind.FireStorm];
        Assert.NotEmpty(textures);
        effects.Table.FrameCount = last + 3;
        effects.Seams.AnimateStormModels();
        var pieces = StormPieces(effects);
        Assert.Equal(3, pieces.Length);
        Assert.Single(pieces.Select(p => (p.Frame, p.TexturePhases)).Distinct());
        Assert.InRange(pieces[0].Frame, first, last);
        Assert.Equal(first + (2 % (last - first + 1)), pieces[0].Frame);
        Assert.Equal((ulong)((last + 3) % textures[0]), pieces[0].TexturePhases & 0xFFFF);
    }

    private static EffectPiece[] StormPieces(WalkEffects effects) => [.. Walk.EffectPieces.Pieces(effects).Where(p => p.Slot >= EffectTable.Slots)];
}
