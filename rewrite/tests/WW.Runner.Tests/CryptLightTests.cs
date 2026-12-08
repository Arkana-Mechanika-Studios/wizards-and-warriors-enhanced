using System.Numerics;
using WW.Content.Bsp;
using WW.Content.ExeTables;
using WW.Content.Textures;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// How the crypt is lit: a building face's corners take the lighting lump's light, the inside sky's fade, the models' glow
/// table and its chains, where a glow is drawn and how large, and a glow picture's blend.
/// </summary>
// new: tests of BspVertexLight, SkyScene.Inside, ModelGlowTableReader, ModelGlows, GlowSprite and EffectSpritePictures.GlowImage
public sealed class CryptLightTests
{
    private static BspLevel Level(ushort[] lighting, int surfEdges) =>
        new(0, "", [], [], [], [], [], default, [], [], [], lighting, [], [], [], [], [.. Enumerable.Range(0, surfEdges)], []);

    [Fact]
    public void ACornersLightIsItsLumpWordHeldTo0Through31()
    {
        var level = Level([0, 15, 31, 40, 0xFFFF], 5);
        Assert.Equal([0f, 15f, 31f, 31f, 0f], Enumerable.Range(0, 5).Select(i => BspVertexLight.Corner(level, i)));
        Assert.Equal(31f, BspVertexLight.Corner(Level([3, 3, 3], 4), 3));        // past the lump
    }

    [Fact]
    public void ALevelWithTooSmallALumpIsFullyLit()
    {
        var level = Level([5], 3);                                                     // 2 bytes for 3 surfedges
        Assert.True(BspVertexLight.IsFullBright(level));
        Assert.Equal(31f, BspVertexLight.Corner(level, 0));
        Assert.False(BspVertexLight.IsFullBright(Level([5, 5], 4)));
    }

    [Fact]
    public void ALightIsTheMeanOfItsShadeRow()
    {
        Assert.Equal(0.5f / 32, BspVertexLight.Brightness(0f));
        Assert.Equal(31.5f / 32, BspVertexLight.Brightness(31f));
        Assert.Equal(31.5f / 32, BspVertexLight.Brightness(40f));
    }

    [Fact]
    public void TheInsideSkyIsABlackFadeFrom10240To16384()
    {
        var inside = SkyScene.Inside(new SceneAtmosphere(new SceneColor(0, 0, 0), 255, 723), 1);
        Assert.Equal((10240f, 16384f, 16384f), (inside.LightFullOff, inside.LightFadeOff, inside.YonDistance));
        Assert.Equal((new SceneColor(0, 0, 0), 255), (inside.FogColor, inside.FogPercent));
    }

    [Fact]
    public void AGlowChainFollowsItsNextsFromEachAlphaExtension()
    {
        var glows = new ModelGlowEntry[]
        {
            new(13, 512, new Vector3(0, 288, -96), 0), new(14, 100, Vector3.Zero, 2), new(15, 200, Vector3.One, 0),
        };
        var extensions = new ModelExtension[]
        {
            new("", ModelExtensionKind.None, 0, 0),
            new("TORCH.ANT", ModelExtensionKind.AnimatedTexture, 2, 0),
            new("", ModelExtensionKind.AlphaEffect, 3, 0),
            new("", ModelExtensionKind.AlphaEffect, 0, 1),
        };
        Assert.Equal([glows[0], glows[1], glows[2]], ModelGlowTableReader.Chain(extensions, glows, 1));
        Assert.Empty(ModelGlowTableReader.Chain(extensions, glows, 0));
    }

    [Fact]
    public void AGlowIsPulledTowardsTheEyeAndKeepsItsScreenSize()
    {
        var eye = new Vector3(0, 0, 0);
        Assert.Equal(new Vector3(0, 0, 8976), GlowSprite.Pulled(new Vector3(0, 0, 10000), eye));
        Assert.Equal(new Vector3(0, 0, -149), GlowSprite.Pulled(new Vector3(0, 0, 875), eye));           // a near sconce's glow lands behind the eye
        Assert.Equal(512f, GlowSprite.Width(1600f, 512f));
        Assert.Equal(1024f, GlowSprite.Width(3200f, 512f));
        var turned = new SceneMatrix(0, 0, 1, 0, 1, 0, -1, 0, 0);                                       // a quarter turn about y
        Assert.Equal(new Vector3(-96 + 10, 288 + 20, 30), GlowSprite.Place(new Vector3(0, 288, 96), turned, new SceneVec3(10, 20, 30)));
        Assert.True(GlowSprite.InView(new Vector3(0, 0, 10), eye, Vector3.UnitZ));
        Assert.False(GlowSprite.InView(new Vector3(0, 0, -10), eye, Vector3.UnitZ));
    }

    [Fact]
    public void AGlowPictureAddsItsColourAndKeepsTheBackgroundByItsAlphaByte()
    {
        // alpha byte 31: left alone; 0: white over nothing kept; 15: half kept
        var picture = new GlowPicture(3, 1, [31, 0, 15], [0xFFFF, 0xFFFF, 0x4208]);
        var image = EffectSpritePictures.GlowImage(picture);
        Assert.Equal([0, 0, 0, 0], image.Rgba[..4]);
        Assert.Equal(255, image.Rgba[4]);
        Assert.Equal(31 * 255 / 32, image.Rgba[7]);
        Assert.Equal(16 * 255 / 32, image.Rgba[11]);
        // the blend gives back the file's colour: colour times alpha
        Assert.InRange(image.Rgba[8] * image.Rgba[11] / 255, 0x42 - 2, 0x42 + 2);
    }

    [Fact]
    public void TheDungeonSconceCarriesAFireGlow()
    {
        if (TestSettings.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: TheDungeonSconceCarriesAFireGlow needs a game folder (WW_GAME_DIR or local/rewrite-game-dir.txt)");
            return;
        }
        var glows = new ModelGlows(new FolderGameFiles(game));
        Assert.Equal([new ModelGlow(SceneGlow.SecondFire, 512, new Vector3(0, 288, -96))], glows.Of("models/prop/sconce-dungeon.mdl"));
        Assert.Empty(glows.Of("models/prop/bone.mdl"));
    }
}
