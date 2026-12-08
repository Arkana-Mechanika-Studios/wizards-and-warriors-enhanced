using WW.Core;
using WW.Core.Collision;
using WW.Core.Particles;
using WW.Core.Physics;
using WW.Core.SpellAnimation;
using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The spell effects' sprites (<see cref="EffectSprites"/>) on the user's save: a glow trail gives glow sprites of its own set, pulled toward the camera and sized in
/// eighths of its sprite size; an explosion gives one sprite of the set, lift, size and blend its draw half asks for, and no marker. Every check reads the C# state.
/// </summary>
// new: the check of the effects' sprites (no rule function behind them)
public sealed class EffectSpriteTests
{
    private const float SpiderX = 91970f, SpiderZ = 35391f, TowardsTheSpider = 512f, Near = 3000f, Ahead = 3000f;
    private const int GlowTrailKind = 39, GlowSet = 0x2C, SetPoints = 8, Frames = 4;

    private static WalkGame ByTheSpider(WalkStart start) => new(LevelLoader.Placed(start, [SpiderX, 2200f, SpiderZ + Near, TowardsTheSpider]));

    /// <summary>
    /// A glow trail started in front of the view: every sprite is of its set (item 0x2C for kind 39), as wide as 32 to 256 units in steps of 32 (128 times one to eight
    /// eighths, twice), and 1,024 nearer the camera than one of the trail's points; a second live set gives the next frame.
    /// </summary>
    [Fact]
    public void AGlowTrailGivesGlowSpritesPulledTowardTheCamera()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = ByTheSpider(start);
        var camera = game.World.Camera;
        var forward = ModelAttachments.Turned(new Vec3(0f, 0f, 1f), camera.Orientation);
        var from = VectorMath.Sum(camera.Position, VectorMath.Scale(forward, Ahead));
        var effects = game.World.Effects;
        var slot = effects.Trails.Start(GlowTrailKind, from, Mat3.Identity, from, start.Game.Steered, -1, 0, 0, camera);
        Assert.True(slot >= 0);
        var trail = effects.Trails.All[slot];
        var frames = effects.Seams.FrameCount(GlowSet);
        Assert.True(frames > 1, "the glow set has frames");
        var depths = new List<float>();
        void Collect()
        {
            depths.Clear();
            foreach (var set in trail.Sets.Where(s => s.Age != 0))
            {
                depths.AddRange(set.Points.Take(SetPoints).Select(p => ParticleTrails.Depth(p, camera) - 1024f));
            }
        }
        Collect();
        var sprites = EffectSprites.Of(effects, camera).Where(s => s.Item == GlowSet).ToArray();
        Assert.NotEmpty(sprites);
        Assert.All(sprites, s =>
        {
            Assert.Equal(SceneSpriteBlend.IndexWeighted, s.Blend);
            Assert.Equal(s.Width, s.Height);
            Assert.Contains((int)s.Width, new[] { 32, 64, 96, 128, 160, 192, 224, 256 });
            var depth = ParticleTrails.Depth(new Vec3(s.Position.X, s.Position.Y, s.Position.Z), camera);
            Assert.Contains(depths, d => MathF.Abs(d - depth) < 0.5f);
        });
        Assert.All(sprites, s => Assert.Equal(0, s.Frame));
        effects.Trails.NewSet(trail);
        var two = EffectSprites.Of(effects, camera).Where(s => s.Item == GlowSet).Select(s => s.Frame).Distinct().Order().ToArray();
        Assert.Equal([0, 1 % frames], two);
    }

    /// <summary>
    /// Each explosion with a picture of its own draws one sprite of the set its draw half asks for, at its place (lifted 256 where the draw half lifts it), 2,048 wide
    /// (1,300 for the blood bath's flash), at its frame, and gives no marker (the fire explosion's set is a compressed one).
    /// </summary>
    [Theory]
    [InlineData(36, 0x22, 0f, 2048f, SceneSpriteBlend.Opaque)]
    [InlineData(37, 0xF, 0f, 2048f, SceneSpriteBlend.Opaque)]
    [InlineData(38, 0x33, 256f, 2048f, SceneSpriteBlend.IndexWeighted)]
    [InlineData(60, 0x33, 256f, 2048f, SceneSpriteBlend.IndexWeighted)]
    [InlineData(64, 0x34, 256f, 2048f, SceneSpriteBlend.IndexWeighted)]
    [InlineData(65, 0x35, 256f, 2048f, SceneSpriteBlend.IndexWeighted)]
    [InlineData(83, 0x37, 256f, 1300f, SceneSpriteBlend.IndexWeighted)]
    [InlineData(76, 0x36, 256f, 2048f, SceneSpriteBlend.Opaque)]
    public void AnExplosionGivesItsOwnSprite(int kind, int item, float lift, float size, SceneSpriteBlend blend)
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = ByTheSpider(start);
        var at = new Vec3(SpiderX, 2200f, SpiderZ);
        var slot = game.World.Effects.Making.Make(kind, at, at, start.Game.Steered, -1, -1, 0);
        Assert.True(slot >= 0);
        var e = game.World.Effects.Table[slot]!;
        e.Frame = 3;
        var frames = game.World.Effects.Seams.FrameCount(item);
        Assert.True(frames > 0, "the set has frames");
        var sprite = Assert.Single(EffectSprites.Of(game.World.Effects, game.World.Camera), s => s.Item == item);
        Assert.Equal(new SceneSprite(new SceneVec3(e.Position.X, e.Position.Y + lift, e.Position.Z), item, 3 % frames, size, size, blend, 1f), sprite);
        Assert.DoesNotContain(Walk.EffectPieces.Pieces(game.World.Effects), p => p.Slot == slot);
    }

    /// <summary>
    /// The fire explosion's set (item 0xF, poof.ant) is a compressed one: it is read (12 frames of 51 x 106), each frame has see-through and coloured pixels, and
    /// the frames differ.
    /// </summary>
    [Fact]
    public void TheFireExplosionsCompressedSetIsRead()
    {
        var folder = WalkGameTests.GameFolder();
        if (string.IsNullOrEmpty(folder))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the game folder");
            return;
        }
        var set = WW.Content.Textures.AnimatedTextureSet.Read(File.ReadAllBytes(Path.Combine(folder, "efxgfx", "poof.ant")));
        Assert.NotNull(set);
        Assert.Equal((12, 51, 106), (set.Frames.Count, set.Width, set.Height));
        Assert.All(set.Frames, f => Assert.True(f.Contains((byte)0) && f.Any(b => b != 0), "a frame has see-through and coloured pixels"));
        Assert.NotEqual(set.Frames[0], set.Frames[6]);
        var pictures = new Assets.EffectSpritePictures(new WW.TestSupport.FolderGameFiles(folder));
        Assert.NotNull(pictures.Picture(0xF, 3));
    }
}
