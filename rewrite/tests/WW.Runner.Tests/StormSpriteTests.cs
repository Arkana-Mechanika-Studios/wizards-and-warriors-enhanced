using WW.Core;
using WW.Core.Composition;
using WW.Core.SpellAnimation;
using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The storm records' pictures (<see cref="StormSprites"/>, and the models <see cref="Walk.EffectDrawing"/> gives a storm's pieces) and the effects' lights and see-through
/// level, on the user's save: each family's pieces are the sprites, sizes and blends <c>StormSpell_Draw_</c> gives, the model pieces are the kind's model, a lit effect's
/// place is collected as a light, and a body's see-through level reaches the scene's piece. Every check reads the C# state.
/// </summary>
// new: the check of the storm records' pictures, the effects' lights and translucency (no rule function behind them)
public sealed class StormSpriteTests
{
    private const float SpiderX = 91970f, SpiderZ = 35391f, TowardsTheSpider = 512f, Near = 3000f;

    private static WalkGame ByTheSpider(WalkStart start) => new(LevelLoader.Placed(start, [SpiderX, 2200f, SpiderZ + Near, TowardsTheSpider]));

    // a record in use of a kind, its pieces 0 to count - 1 alive at places 100 apart
    private static StormRecord Record(WalkGame game, int kind, int count)
    {
        var r = game.World.Effects.Table.Storms[0];
        r.Clear();
        r.InUse = 1;
        r.Kind = kind;
        r.LeastSpeed = 100f;
        r.Spread = 300f;
        r.Side = new Vec3(1f, 0f, 0f);
        r.Up = new Vec3(0f, 1f, 0f);
        r.Forward = new Vec3(0f, 0f, 1f);
        for (var k = 0; k < count; k++)
        {
            r.Pieces[k].Flags = StormPiece.Alive;
            r.Pieces[k].Position = new Vec3(SpiderX + (100f * k), 2200f, SpiderZ);
        }
        return r;
    }

    private static SceneSprite[] SpritesOf(WalkGame game, int item) => [.. EffectSprites.Of(game.World.Effects, game.World.Camera).Where(s => s.Item == item)];

    /// <summary>A breath's flame (kinds 24, 25, 67) grows by its travel, then fades: item 0, 1 or 2, a glow.</summary>
    [Theory]
    [InlineData(25, 0)]
    [InlineData(24, 1)]
    [InlineData(67, 2)]
    public void ABreathsFlamesAreGlowsThatGrowThenFade(int kind, int item)
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = ByTheSpider(start);
        var r = Record(game, kind, 2);
        // half way along its length: half-width 100 + 0.5 * (300 - 100), alpha 100 + 145 / 2
        r.Pieces[0].Speed = 5f;
        r.Pieces[0].Life = 10f;
        // fading, a second of the fade time's 3/2: t = 2/3, half-width 300 - 2/3 * 200, alpha 240 (1 - 2/3)
        r.Pieces[1].Flags |= StormPiece.Fading;
        r.Pieces[1].Speed = 1f;
        var sprites = SpritesOf(game, item);
        Assert.Equal(2, sprites.Length);
        Assert.All(sprites, s => Assert.Equal(SceneSpriteBlend.IndexWeighted, s.Blend));
        Assert.Equal(400f, sprites[0].Width);
        Assert.Equal((int)(100f + (145f * 0.5f)) / 255f, sprites[0].Alpha);
        Assert.Equal(2f * (300f - ((2f / 3f) * 200f)), sprites[1].Width, 0.01f);
        Assert.Equal((int)(240f - (240f * (2f / 3f))) / 255f, sprites[1].Alpha, 0.01f);
        Assert.DoesNotContain(Walk.EffectPieces.Pieces(game.World.Effects), p => p.Slot >= EffectTable.Slots);
    }

    /// <summary>A cloud's flame (kinds 68, 69, 96): its age sets the size; the spore cloud has a set of its own (item 0x5D).</summary>
    [Theory]
    [InlineData(69, 0)]
    [InlineData(68, 2)]
    [InlineData(96, 0x5D)]
    public void ACloudsFlamesGrowByTheirAge(int kind, int item)
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = ByTheSpider(start);
        var r = Record(game, kind, 1);
        r.Pieces[0].Life = 0.75f;
        var sprite = Assert.Single(SpritesOf(game, item));
        // t = 0.75 * 2/3 = 0.5
        Assert.Equal(400f, sprite.Width, 0.01f);
        Assert.Equal(SceneSpriteBlend.IndexWeighted, sprite.Blend);
    }

    /// <summary>The fire bomb (kind 4): piece 0 is an opaque ball (item 3) 200 above its place, 800 wide; the rest are its glow trail (item 0), alpha 240 times their size.</summary>
    [Fact]
    public void TheFireBombIsABallWithAGlowTrail()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = ByTheSpider(start);
        var r = Record(game, 4, 3);
        r.Pieces[2].Size = 0.5f;
        var ball = Assert.Single(SpritesOf(game, 3));
        Assert.Equal(new SceneVec3(SpiderX, 2400f, SpiderZ), ball.Position);
        Assert.Equal((800f, SceneSpriteBlend.Opaque), (ball.Width, ball.Blend));
        var trail = SpritesOf(game, 0);
        Assert.Equal(2, trail.Length);
        Assert.All(trail, s => Assert.Equal((800f, SceneSpriteBlend.IndexWeighted), (s.Width, s.Blend)));
        Assert.Equal(0f, trail[0].Alpha);
        Assert.Equal(120f / 255f, trail[1].Alpha, 0.001f);
        Assert.DoesNotContain(Walk.EffectPieces.Pieces(game.World.Effects), p => p.Slot >= EffectTable.Slots);
    }

    /// <summary>An explosion ring's sparks (kind 71) grow from 300 to 1,068 half-width and fade as the record ages over its duration.</summary>
    [Fact]
    public void ARingsSparksGrowAndFade()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = ByTheSpider(start);
        var r = Record(game, 71, 3);
        r.Duration = 2f;
        r.Age = 1f;
        var sparks = SpritesOf(game, 0);
        Assert.Equal(3, sparks.Length);
        Assert.All(sparks, s => Assert.Equal((2f * (300f + 384f), 120f / 255f, SceneSpriteBlend.IndexWeighted), (s.Width, s.Alpha, s.Blend)));
    }

    /// <summary>
    /// A ball's body (the fireball, kind 0) is the fire model at piece 0 with its trail a glow of item 0x58; a rock storm's every piece is the rock model, turned
    /// half about the vertical; a record of the blood bath (kind 75) draws nothing here.
    /// </summary>
    [Fact]
    public void ABallsBodyAndAStormsPiecesAreModels()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = ByTheSpider(start);
        Record(game, 0, 3);
        var body = Assert.Single(Walk.EffectPieces.Pieces(game.World.Effects), p => p.Slot >= EffectTable.Slots);
        Assert.Equal((EffectModels.FireStorm, Mat3.Identity), (body.Model, body.Turn));
        Assert.Equal(2, SpritesOf(game, 0x58).Length);
        Record(game, 62, 3);
        var rocks = Walk.EffectPieces.Pieces(game.World.Effects).Where(p => p.Slot >= EffectTable.Slots).ToArray();
        Assert.Equal(3, rocks.Length);
        Assert.All(rocks, p => Assert.Equal((EffectModels.RockStorm, new Mat3(-1f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, -1f)), (p.Model, p.Turn)));
        Record(game, 75, 3);
        Assert.DoesNotContain(Walk.EffectPieces.Pieces(game.World.Effects), p => p.Slot >= EffectTable.Slots);
    }

    /// <summary>A lit effect's place is collected as a light by the frame's step, and clearing the lights leaves none.</summary>
    [Fact]
    public void ALitEffectsPlaceIsCollectedAsALight()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = ByTheSpider(start);
        var at = new Vec3(SpiderX, 2200f, SpiderZ);
        var effects = game.World.Effects;
        var slot = effects.Making.Make(38, at, at, start.Game.Steered, -1, -1, 0);
        Assert.True(slot >= 0);
        effects.Run(45, 0.045f);                     // a design frame: a shorter one waits for 45 ms of time (1.1.21d)
        var place = effects.Table[slot]!.Position;
        Assert.Contains(effects.Seams.Lights, l => Math.Abs(l.At.X - place.X) + Math.Abs(l.At.Y - place.Y) + Math.Abs(l.At.Z - place.Z) < 1f && l.WorldReach == 2048f && l.ObjectReach == 0f);
        effects.Seams.ClearLights();
        Assert.Empty(effects.Seams.Lights);
    }

    /// <summary>A body's see-through level (0 to 8, as <c>GraphObj_SetTL_</c> clamps it) is kept on its look, survives a model change and reaches the scene's piece.</summary>
    [Fact]
    public void ABodysSeeThroughLevelReachesItsPiece()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = ByTheSpider(start);
        var effects = game.World.Effects;
        var at = new Vec3(SpiderX, 2200f, SpiderZ);
        var slot = effects.Making.Make(38, at, at, start.Game.Steered, -1, -1, 0);
        var body = effects.Seams.CreateBody(EffectModelKind.Vortex);
        effects.Table[slot]!.Body = body;
        effects.Seams.SeeThrough(body, 12);
        Assert.Equal(8, effects.Seams.Bodies[body].SeeThrough);
        effects.Seams.SetModel(body, EffectModelKind.Vortex);
        effects.Seams.SeeThrough(body, 5);
        Assert.Equal(5, Assert.Single(Walk.EffectPieces.Pieces(effects), p => p.Slot == slot).Translucency);
    }
}
