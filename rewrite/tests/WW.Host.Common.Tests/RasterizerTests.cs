using WW.HostApi;
using WW.Runner.Assets;

namespace WW.Host.Common.Tests;

/// <summary>The SDL host's software rasteriser: what it draws, what it drops before pixel work, masking and sprites.</summary>
// new: no original counterpart; ordinary tests of host drawing code
public sealed class RasterizerTests
{
    private const int Size = 64;
    private static readonly SceneMatrix Identity = new(1, 0, 0, 0, 1, 0, 0, 0, 1);

    // camera at the origin looking down +z (the identity view), 90 degrees across
    private static ViewTransform View => ViewTransform.For(new SceneCamera(new SceneVec3(0, 0, 0), Identity, 2f), Size, Size);

    // a white 2 x 1 texture; the right texel is index 0 (alpha 0) when masked is asked
    private static TextureImage Texture(bool rightTexelKeyed) => new(2, 1, [255, 255, 255, 255, 255, 255, 255, (byte)(rightTexelKeyed ? 0 : 255)]);

    // a square facing the camera at depth z, x and y from -half to half, u across 0..1
    private static MeshBatch Square(float z, float half, MeshStyle style, bool keyed = false) => new(
        [
            -half, half, z, 0, 0, 1, 0, 0,
            half, half, z, 1, 0, 1, 0, 0,
            half, -half, z, 1, 1, 1, 0, 0,
            -half, -half, z, 0, 1, 1, 0, 0,
        ],
        [0, 1, 2, 0, 2, 3], Texture(keyed), null, style);

    private static int Lit(Framebuffer picture) => Enumerable.Range(0, Size * Size).Count(i => picture.Rgba[i * 4] != 0);

    [Fact]
    public void ASquareInFrontFillsItsPartOfThePicture()
    {
        var picture = new Framebuffer(Size, Size);
        picture.Clear(0, 0, 0);
        new TriangleRasterizer().Draw(picture, View, new PlacedBatch(Square(1000, 250, MeshStyle.None), Identity, new SceneVec3(0, 0, 0), 1f));
        // focal length 32: a half-size of 250 at 1,000 is 8 pixels each way, so 16 x 16
        Assert.InRange(Lit(picture), 15 * 15, 17 * 17);
    }

    [Fact]
    public void ASquareBehindOrBesideTheViewDrawsNothing()
    {
        var picture = new Framebuffer(Size, Size);
        picture.Clear(0, 0, 0);
        var rasterizer = new TriangleRasterizer();
        rasterizer.Draw(picture, View, new PlacedBatch(Square(-1000, 250, MeshStyle.None), Identity, new SceneVec3(0, 0, 0), 1f));
        rasterizer.Draw(picture, View, new PlacedBatch(Square(1000, 250, MeshStyle.None), Identity, new SceneVec3(5000, 0, 0), 1f));
        Assert.Equal(0, Lit(picture));
    }

    [Fact]
    public void ASquareThroughTheNearPlaneIsCutNotDropped()
    {
        var picture = new Framebuffer(Size, Size);
        picture.Clear(0, 0, 0);
        // a floor from behind the eye to far in front: only its front part is drawn, below the horizon
        MeshBatch floor = new([-500, -100, -500, 0, 0, 1, 0, 0, 500, -100, -500, 1, 0, 1, 0, 0, 500, -100, 5000, 1, 1, 1, 0, 0, -500, -100, 5000, 0, 1, 1, 0, 0], [0, 1, 2, 0, 2, 3], Texture(false), null, MeshStyle.None);
        new TriangleRasterizer().Draw(picture, View, new PlacedBatch(floor, Identity, new SceneVec3(0, 0, 0), 1f));
        Assert.True(Lit(picture) > 0);
        Assert.True(Enumerable.Range(0, (Size / 2) * Size).All(i => picture.Rgba[i * 4] == 0), "nothing above the horizon");
    }

    [Fact]
    public void AMaskedTexelOfIndexZeroIsNotDrawn()
    {
        var opaque = new Framebuffer(Size, Size);
        opaque.Clear(0, 0, 0);
        new TriangleRasterizer().Draw(opaque, View, new PlacedBatch(Square(1000, 250, MeshStyle.None, keyed: true), Identity, new SceneVec3(0, 0, 0), 1f));
        var masked = new Framebuffer(Size, Size);
        masked.Clear(0, 0, 0);
        new TriangleRasterizer().Draw(masked, View, new PlacedBatch(Square(1000, 250, MeshStyle.Masked, keyed: true), Identity, new SceneVec3(0, 0, 0), 1f));
        // the right half of the square is the keyed texel: it shows in the opaque square only
        Assert.InRange(Lit(masked), (Lit(opaque) / 2) - 16, (Lit(opaque) / 2) + 16);
    }

    [Fact]
    public void TheNearerSquareWinsWhicheverIsDrawnFirst()
    {
        var picture = new Framebuffer(Size, Size);
        picture.Clear(0, 0, 0);
        var rasterizer = new TriangleRasterizer();
        rasterizer.Draw(picture, View, new PlacedBatch(Square(1000, 250, MeshStyle.None), Identity, new SceneVec3(0, 0, 0), 1f));
        rasterizer.Draw(picture, View, new PlacedBatch(Square(2000, 2000, MeshStyle.None), Identity, new SceneVec3(0, 0, 0), 0.5f));
        var centre = ((Size / 2 * Size) + (Size / 2)) * 4;
        Assert.Equal(255, picture.Rgba[centre]);
    }

    [Fact]
    public void ThePickUnderAPixelIsTheNearestThingDrawnThere()
    {
        var picture = new Framebuffer(Size, Size);
        picture.Clear(0, 0, 0);
        var rasterizer = new TriangleRasterizer();
        Assert.Equal(ScenePick.None, picture.PickAt(Size / 2, Size / 2));
        rasterizer.CurrentPick = ScenePick.BspModel(6, 3);
        rasterizer.Draw(picture, View, new PlacedBatch(Square(2000, 2000, MeshStyle.None), Identity, new SceneVec3(0, 0, 0), 1f));
        rasterizer.CurrentPick = ScenePick.Object(new SceneObjectId(42));
        rasterizer.Draw(picture, View, new PlacedBatch(Square(1000, 250, MeshStyle.None), Identity, new SceneVec3(0, 0, 0), 1f));
        Assert.Equal(42, picture.PickAt(Size / 2, Size / 2));
        var edge = picture.PickAt(2, 2);
        Assert.True(ScenePick.IsBspModel(edge) && ScenePick.BspOf(edge) == 6 && ScenePick.ModelOf(edge) == 3);
        Assert.Equal(ScenePick.None, picture.PickAt(-1, 0));
    }

    [Fact]
    public void AMaskedTexelIsNotPicked()
    {
        var picture = new Framebuffer(Size, Size);
        picture.Clear(0, 0, 0);
        var rasterizer = new TriangleRasterizer { CurrentPick = 7 };
        rasterizer.Draw(picture, View, new PlacedBatch(Square(1000, 250, MeshStyle.Masked, keyed: true), Identity, new SceneVec3(0, 0, 0), 1f));
        // the square spans columns 24..40: its left half is the white texel, its right half the keyed one
        Assert.Equal(7, picture.PickAt(27, Size / 2));
        Assert.Equal(ScenePick.None, picture.PickAt(37, Size / 2));
    }
}
