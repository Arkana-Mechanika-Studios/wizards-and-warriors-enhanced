using WW.Core;
using WW.Core.Collision;
using WW.Core.Physics;
using WW.Core.SpellAnimation;
using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The sprites of the spell effects' draw halves (<see cref="EffectHalfSprites"/>) on the user's save: each kind gives the pictures its draw function draws (the set or
/// glow, the size, the blend), the beams give strips along their line, and the empty halves give nothing. Every check reads the C# state.
/// </summary>
// new: the check of the draw halves' sprites (no rule function behind them)
public sealed class EffectHalfSpriteTests
{
    private const float SpiderX = 91970f, SpiderZ = 35391f, TowardsTheSpider = 512f, Near = 3000f;
    private const int FireGlow = -2 - (int)SceneGlow.Fire, MissileGlow = -2 - (int)SceneGlow.MagicMissile, SparkGlow = -2 - (int)SceneGlow.Spark;
    private const int DragonGlow = -2 - (int)SceneGlow.Dragon, LightBeamGlow = -2 - (int)SceneGlow.LightBeam1;

    private static WalkGame ByTheSpider(WalkStart start) => new(LevelLoader.Placed(start, [SpiderX, 2200f, SpiderZ + Near, TowardsTheSpider]));

    // the Giant Tree Spider's creature slot (EffectPairPictures' too)
    private const int Spider = 62;

    // a live effect of a kind at the spider's place, with the phase, the frame and the length of travel set
    private static (WalkGame Game, Effect E, List<SceneSprite> Sprites) Drawn(WalkStart start, int kind, int phase, float travel = 0f, int target = -1)
    {
        var game = ByTheSpider(start);
        var from = new Vec3(SpiderX, 2200f, SpiderZ);
        var to = new Vec3(SpiderX, 2200f, SpiderZ + 4000f);
        var slot = game.World.Effects.Making.Make(kind, from, to, start.Game.Steered, target, -1, 0);
        Assert.True(slot >= 0);
        var e = game.World.Effects.Table[slot]!;
        if (e.Drawing is EffectDrawing.BloodDraw or EffectDrawing.PlasmaDraw)
        {
            // the blood and the plasma stand at their target, behind the camera here: put at the spider, in front of it (they are drawn from 6 and 768 in front)
            e.Position = from;
        }
        e.Phase = phase;
        e.Frame = 2;
        if (travel != 0f)
        {
            e.Travel = travel;
        }
        var sprites = new List<SceneSprite>();
        EffectHalfSprites.AddTo(sprites, slot, e, game.World.Effects.Seams, game.World.Camera, EffectDrawContext.Of(game.World.Effects));
        return (game, e, sprites);
    }

    /// <summary>Each draw half draws the pictures of the sets and glows its draw function names, in its order, with a frame inside the set.</summary>
    [Theory]
    [InlineData(6, 0, new[] { MissileGlow })]
    [InlineData(6, 1, new[] { 0x23 })]
    [InlineData(13, 0, new[] { 0x1C, SparkGlow })]
    [InlineData(13, 1, new[] { 0x1D })]
    [InlineData(14, 0, new[] { 0x1B, DragonGlow })]
    [InlineData(14, 1, new[] { 0x22 })]
    [InlineData(17, 0, new[] { 0x15 })]
    [InlineData(17, 2, new[] { 0x16 })]
    [InlineData(21, 0, new[] { 20 })]
    [InlineData(81, 0, new[] { 40 })]
    [InlineData(26, 0, new[] { 0x15, FireGlow })]
    [InlineData(27, 0, new[] { 0xE })]
    [InlineData(27, 1, new[] { 0x1E })]
    [InlineData(29, 0, new[] { 7 })]
    [InlineData(35, 0, new[] { 10 })]
    [InlineData(33, 0, new[] { 4 })]
    [InlineData(66, 0, new int[0])]
    [InlineData(84, 0, new[] { 0x37 })]
    [InlineData(90, 1, new[] { 0x19 })]
    [InlineData(89, 1, new int[0])]
    [InlineData(85, 0, new int[0])]
    public void ADrawHalfGivesItsPictures(int kind, int phase, int[] items)
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var (game, e, sprites) = Drawn(start, kind, phase);
        Assert.Equal(items, sprites.Select(s => s.Item).ToArray());
        Assert.All(sprites.Where(s => s.Item >= 0), s => Assert.InRange(s.Frame, 0, game.World.Effects.Seams.FrameCount(s.Item) - 1));
        Assert.True(EffectHalfSprites.Draws(e));
    }

    /// <summary>A half whose effect keeps its model (the fist) draws only its glow; the twisted master with no creature draws nothing.</summary>
    [Fact]
    public void TheFlaresBesideModelsAreGlowsAndAMasterWithoutCreatureDrawsNothing()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var (_, fist, glows) = Drawn(start, 10, 0);
        Assert.False(EffectHalfSprites.Draws(fist));
        Assert.All(glows, s => Assert.Equal(SceneSprite.Glow(SceneGlow.Fist), s.Item));
        var (_, master, none) = Drawn(start, 72, 0);
        Assert.True(EffectHalfSprites.Draws(master));
        Assert.Empty(none);
    }

    /// <summary>
    /// The shield and the twisted master are drawn above their creature: the shield's set 0x29 at 384 square, 200 over its height; the master's own picture at
    /// four times its size, 256 over its height, weighted by its size of 256.
    /// </summary>
    [Fact]
    public void TheShieldAndTheMasterAreDrawnAboveTheirCreature()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var (game, _, shield) = Drawn(start, 66, 0, target: Spider);
        var spider = game.World.Creatures[Spider];
        var s = Assert.Single(shield);
        Assert.Equal((0x29, 384f), (s.Item, s.Width));
        Assert.Equal((float)((double)spider.Height + 200.0 + spider.Position.Y), s.Position.Y, 1);
        var (_, master, drawn) = Drawn(start, 72, 0, target: Spider);
        master.Size = 120f;
        drawn.Clear();
        EffectHalfSprites.AddTo(drawn, 0, master, game.World.Effects.Seams, game.World.Camera, EffectDrawContext.Of(game.World.Effects));
        var m = Assert.Single(drawn);
        var (width, height) = game.World.Effects.Seams.MasterPicture;
        Assert.True(width > 0 && height > 0);
        Assert.Equal((SceneSprite.TwistedMaster, 4f * width, 4f * height, SceneSpriteBlend.Translucent, 120f / 256f), (m.Item, m.Width, m.Height, m.Blend, m.Alpha));
    }

    /// <summary>
    /// The sizes come from the pictures: the dispel's plain set at four times its picture (its half-size twice), the blood's compressed set as DrawTransAnim_ draws it
    /// (its width at 1,000 over the depth in the original's pixels, back in the world at the main view's scale), the plasma's bitmap at its side times its rise
    /// over 64, weighted 0x30.
    /// </summary>
    [Fact]
    public void TheSizesComeFromThePictures()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var (game, _, dispel) = Drawn(start, 27, 0);
        var seams = game.World.Effects.Seams;
        var dispelPicture = seams.SetPicture(0xE);
        Assert.False(dispelPicture.Compressed);
        Assert.Equal((4f * dispelPicture.Width, 4f * dispelPicture.Height), (dispel[0].Width, dispel[0].Height));
        var (_, blood, drawn) = Drawn(start, 29, 0);
        var bloodPicture = seams.SetPicture(7);
        Assert.True(bloodPicture.Compressed);
        var depth = WW.Core.Atmosphere.Rain.ToView(game.World.Camera, blood.Position).Z;
        var pixels = (int)(bloodPicture.Width * (double)(float)(1000.0 * (float)(1.0 / depth)));
        Assert.Equal(pixels * depth / WW.Core.Atmosphere.Rain.ViewScale, drawn[0].Width, 1);
        var (_, plasma, smoke) = Drawn(start, 47, 0);
        var p = Assert.Single(smoke);
        Assert.Equal((SceneSprite.Bitmap(plasma.Extra), 1024f, SceneSpriteBlend.Translucent, 48f / 256f), (p.Item, p.Width, p.Blend, p.Alpha));
    }

    /// <summary>A compressed set's call anchored at 0.75 across is drawn a quarter of its width to the left; a call nearer than its scale over 3 stays at three times the picture.</summary>
    [Fact]
    public void ACompressedSetsCallIsPlacedByItsAnchorsAndKeepsItsMostSize()
    {
        var camera = new WW.Core.Camera.CameraState { Orientation = Mat3.Identity, View = Mat3.Identity };
        var picture = new EffectSetPicture(100, 40, true);
        var far = new TransAnimDraw(new Vec3(0f, 0f, 2000f), 7, 0, 1000f, 0.75f, 0.5f).Sprite(camera, picture)!.Value;
        var width = 50 * 2000f / WW.Core.Atmosphere.Rain.ViewScale;
        Assert.Equal((width, -width / 4f, 0f), (far.Width, far.Position.X, far.Position.Y));
        var near = new TransAnimDraw(new Vec3(0f, 0f, 100f), 7, 0, 1000f, 0.5f, 0.5f).Sprite(camera, picture)!.Value;
        Assert.Equal(300 * 100f / WW.Core.Atmosphere.Rain.ViewScale, near.Width, 3);
        Assert.Null(new TransAnimDraw(new Vec3(0f, 0f, 5f), 7, 0, 1000f, 0.5f, 0.5f).Sprite(camera, picture));
    }

    /// <summary>The missile's glow is 768 wide, the spark burst 1,024 wide pulled 256 toward the camera, the flare's glow four times its size.</summary>
    [Fact]
    public void SizesAndPullsAreTheOriginals()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var (_, _, missile) = Drawn(start, 6, 0);
        Assert.Equal((768f, 768f, SceneSpriteBlend.Blended), (missile[0].Width, missile[0].Height, missile[0].Blend));
        var (game, spark, burst) = Drawn(start, 13, 1);
        var forward = ModelAttachments.Turned(new Vec3(0f, 0f, 1f), game.World.Camera.Orientation);
        var tip = spark.Tip;
        Assert.Equal((1024f, SceneSpriteBlend.IndexWeighted), (burst[0].Width, burst[0].Blend));
        Assert.Equal(tip.X - (forward.X * 256f), burst[0].Position.X, 1);
        Assert.Equal(tip.Z - (forward.Z * 256f), burst[0].Position.Z, 1);
        var (_, flare, glow) = Drawn(start, 26, 0);
        Assert.Equal(flare.Size * 4f, glow[1].Width);
    }

    /// <summary>
    /// A lightning draws its segments as strips along its line, 752 wide (twice 376), then a glow at each end; a zap draws strips of its own set.
    /// </summary>
    [Theory]
    [InlineData(2, 0x24, 0x25, 752f)]
    [InlineData(22, 0x12, 0x13, 752f)]
    [InlineData(70, 0x26, 0x27, 752f)]
    [InlineData(9, 0x1F, 0x20, 256f)]
    public void ABeamGivesStripsAlongItsLine(int kind, int segments, int glows, float width)
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        const float Length = 3000f;
        var (_, e, sprites) = Drawn(start, kind, 0, Length);
        var strips = sprites.Where(s => s.Shape == SceneSpriteShape.Strip).ToArray();
        Assert.NotEmpty(strips);
        Assert.All(strips, s => Assert.Equal((segments, width), (s.Item, s.Width)));
        Assert.Equal(sprites.Count - 2, strips.Length);
        Assert.All(sprites.Skip(strips.Length), s => Assert.Equal(glows, s.Item));
        Assert.Equal(e.Position.X, strips[0].Position.X, 1);
        Assert.Equal(e.Position.Z, strips[0].Position.Z, 1);
        var far = e.Position.Z + (e.Direction.Z * (Length - 128f));
        Assert.Equal(far, strips[^1].To.Z, 1);
        for (var i = 1; i < strips.Length; i++)
        {
            Assert.Equal(strips[i - 1].To, strips[i].Position);
        }
    }

    /// <summary>The light beam is a chain of 32-wide strips of set 0x21 (one per 128 beyond 1,536) with a glow of the lightbeam set at each end.</summary>
    [Fact]
    public void TheLightBeamGivesStripsAndTwoGlows()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var (_, _, sprites) = Drawn(start, 45, 0, 4096f);
        var strips = sprites.Where(s => s.Shape == SceneSpriteShape.Strip).ToArray();
        Assert.Equal((4096 - 1536) / 128, strips.Length);
        Assert.All(strips, s => Assert.Equal((0x21, 32f), (s.Item, s.Width)));
        var glows = sprites.Where(s => s.Shape == SceneSpriteShape.Square).ToArray();
        Assert.Equal(2, glows.Length);
        Assert.All(glows, g => Assert.InRange(g.Item, LightBeamGlow - 3, LightBeamGlow));
    }

    /// <summary>The halves that are empty functions give no sprite and need no marker (their look is a storm's or an emitter's).</summary>
    [Fact]
    public void TheEmptyHalvesDrawNothingAndNeedNoMarker()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var (_, breath, sprites) = Drawn(start, 23, 0);
        Assert.True(EffectHalfSprites.Draws(breath));
        Assert.Empty(sprites);
    }
}
