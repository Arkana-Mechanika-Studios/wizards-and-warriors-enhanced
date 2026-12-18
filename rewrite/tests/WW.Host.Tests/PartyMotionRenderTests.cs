using SDL;
using WW.Host.Sdl;
using WW.Host.Sdl.Gpu;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Host.Tests;

// new: compare the moving silhouette and its pick buffer with a fixed camera and no scenery.
[Collection("console")]
public sealed unsafe class PartyMotionRenderTests
{
    private const int Size = 256;
    private const int Member = 1;
    private static readonly SceneMatrix Identity = new(1, 0, 0, 0, 1, 0, 0, 0, 1);
    private static readonly SceneCamera Camera = new(new SceneVec3(2700, 850, 0), new SceneMatrix(0, 0, -1, 0, 1, 0, 1, 0, 0), 5);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheWindowKeepsItsPartyMotionSettingWhenRebuildingTheDrawing(bool hosting)
    {
        if (TestSettings.GameFolder() is not { } folder || TestSettings.SaveFile(folder) is not { } save)
        {
            TestSettings.NotRun("NOT RUN: the host window needs the game copy and fixture save");
            return;
        }
        var temp = Directory.CreateTempSubdirectory("ww-motion-");
        var video = Environment.GetEnvironmentVariable("SDL_VIDEODRIVER");
        var audio = Environment.GetEnvironmentVariable("SDL_AUDIODRIVER");
        try
        {
            Environment.SetEnvironmentVariable("SDL_VIDEODRIVER", "dummy");
            Environment.SetEnvironmentVariable("SDL_AUDIODRIVER", "dummy");
            var settings = new GameSettings
            {
                Paths = new PathSettings { GameFolder = folder, SaveFolder = temp.FullName },
                Display = new DisplaySettings { Renderer = "cpu", Width = Size, Height = Size },
            };
            using var menu = new MenuHost(new SdlBackend(), settings, Path.Combine(temp.FullName, "settings.json"),
                (Size, Size), false, new MenuLayout(), "", plainMenus: true);
            var start = LevelLoader.LoadSave(File.ReadAllBytes(save), new DirectoryGameFiles(folder));
            const string model = "models/pc/HF.mdl#34.21.22.4.24.25";
            var game = new WalkGame(start with { MemberModels = [model, .. start.MemberModels.Skip(1)] });
            if (hosting)
            {
                game.StartSession();
            }
            var options = new WalkWindowOptions(1, false, _ => default, 1, null, 0, CameraMode.Party);
            var session = menu.Play(game, options, hosting ? game.Main : null);
            Assert.Equal(model, game.ModelNames[0]);
            Check(session.Drawing);
            using var next = session.Redraw!(["models/pc/HM.mdl#34.21.22.4.24.25"], []);
            Check(next);
        }
        finally
        {
            Environment.SetEnvironmentVariable("SDL_VIDEODRIVER", video);
            Environment.SetEnvironmentVariable("SDL_AUDIODRIVER", audio);
            temp.Delete(recursive: true);
        }

        void Check(IWalkDrawing drawing)
        {
            // Draw through the window's own renderer. No test-supplied scene assets or interface animation.
            drawing.Skin = null;
            var member = Body(103);
            drawing.World(Scene(&member), WalkOverlay.Empty, default, "", null);
            var first = drawing.Picture.Rgba.ToArray();
            member = Body(108);
            drawing.World(Scene(&member), WalkOverlay.Empty, default, "", null);
            Assert.Equal(hosting, !first.AsSpan().SequenceEqual(drawing.Picture.Rgba));
        }
    }

    [Theory]
    [InlineData("HM")]
    [InlineData("HF")]
    public void ThePickFollowsTheWalkingBootAndTheFallenBody(string body)
    {
        if (TestSettings.GameFolder() is not { } folder)
        {
            TestSettings.NotRun("NOT RUN: party rendering needs the game copy");
            return;
        }
        var files = new FolderGameFiles(folder);
        var assets = SceneAssets.ForMultiplayer(files);
        string[] names = [$"models/pc/{body}.mdl#34.21.22.4.24.25"];
        var renderer = new SceneRenderer(assets, names, []);
        var current = new SceneRenderer(new SceneAssets(files), names, []);
        var first = Draw(renderer, 103);
        var stride = Draw(renderer, 108);
        var fallen = Draw(renderer, 216);
        Assert.Equal(Draw(current, 103).Pick, Draw(current, 108).Pick);
        Assert.Equal(Draw(current, 123).Pick, Draw(renderer, 123).Pick);
        Assert.Equal(first.Pick, Draw(renderer, 103).Pick);
        Assert.Equal(Member, first.PickAt(Size / 2, Size / 2));
        Assert.Equal(ScenePick.None, fallen.PickAt(Size / 2, Size / 2));
        Assert.Contains(Member, fallen.Pick);
        var foot = PixelInsideOnly(stride, first);
        var down = PixelInsideOnly(fallen, Draw(renderer, 0));
        if (Environment.GetEnvironmentVariable("WW_TEST_GPU") == "1")
        {
            CheckGpu(assets, names, foot, down);
        }
    }

    [Fact]
    public void TheRobedGourkDrawsEvenWhenFourPolygonsHaveAnEmptyTexture()
    {
        if (TestSettings.GameFolder() is not { } folder)
        {
            TestSettings.NotRun("NOT RUN: party rendering needs the game copy");
            return;
        }
        var files = new FolderGameFiles(folder);
        const string name = "models/pc/KFrobe.mdl#34.21.22.4.24.25.40";
        foreach (var assets in new[] { new SceneAssets(files), SceneAssets.ForMultiplayer(files) })
        {
            var renderer = new SceneRenderer(assets, [name], []);
            foreach (var frame in new[] { 0, 103, 108, 143 })
            {
                var batches = assets.PosedModel(name, frame, 0, 476, keep: true, member: true);
                Assert.DoesNotContain(batches, b => b.Texture.Width <= 0 || b.Texture.Height <= 0);
                Assert.Contains(Member, Draw(renderer, frame).Pick);
            }
        }
    }

    [Theory]
    [InlineData("HM")]
    [InlineData("HF")]
    public void TheHelmetFollowsTheFallenBody(string body)
    {
        if (TestSettings.GameFolder() is not { } folder)
        {
            TestSettings.NotRun("NOT RUN: equipment placement needs the game copy");
            return;
        }
        var assets = SceneAssets.ForMultiplayer(new FolderGameFiles(folder));
        string[] names = [$"models/pc/{body}.mdl", "models/item/helm-long.MDL"];
        var renderer = new SceneRenderer(assets, names, []);
        var objects = stackalloc SceneObject[2];
        objects[0] = Body(216);
        objects[1] = new SceneObject(new SceneObjectId(2), SceneObjectKind.Item, 1, default, Identity, 0,
            0, true, 31, 0, objects[0].Id, 8);
        var camera = Camera with { Zoom = 3, Position = new SceneVec3(2700, 850, -600) };
        var scene = new SceneFrame(0, 999, 0, camera, default, objects, 2, null, 0) { PartyCount = 2 };
        var picture = new Framebuffer(Size, Size);
        renderer.Render(scene, picture);
        var helmet = Array.IndexOf(picture.Pick, ScenePick.Object(objects[1].Id));
        Assert.True(helmet >= 0, "The attached helmet was missing.");
        Assert.True(helmet / Size > Size / 2, "The helmet stayed above the fallen character.");
        Assert.Equal(default, objects[0].Position);
        Assert.Equal(default, objects[1].Position);
    }

    private static Framebuffer Draw(SceneRenderer renderer, int frame)
    {
        var member = Body(frame);
        var picture = new Framebuffer(Size, Size);
        renderer.Render(Scene(&member), picture);
        return picture;
    }

    private static SceneObject Body(int frame) => new(new SceneObjectId(Member), SceneObjectKind.Creature, 0,
        default, Identity, frame, 0, true, 31, 0, SceneObjectId.None, -1, HiddenGroups: 476);

    private static SceneFrame Scene(SceneObject* member) =>
        new(0, 999, 0, Camera, new SceneAtmosphere(default, 255, 1200), member, 1, null, 0) { PartyCount = 2 };

    // Stay clear of triangle edges so both rasterizers agree even with different subpixel rounding.
    private static (int X, int Y) PixelInsideOnly(Framebuffer current, Framebuffer first)
    {
        for (var y = Size - 4; y > Size * 3 / 4; y--)
        {
            for (var x = 4; x < Size - 4; x++)
            {
                if (Inside(current, x, y, Member) && Inside(first, x, y, ScenePick.None))
                {
                    return (x, y);
                }
            }
        }
        throw new InvalidOperationException("No distinct pixel on the new silhouette.");
    }

    private static bool Inside(Framebuffer picture, int x, int y, int pick)
    {
        for (var row = y - 2; row <= y + 2; row++)
        {
            for (var column = x - 2; column <= x + 2; column++)
            {
                if (picture.PickAt(column, row) != pick)
                {
                    return false;
                }
            }
        }
        return true;
    }

    // Opt in on machines with the SDL shaders and a GPU. No window is created.
    private static void CheckGpu(SceneAssets assets, string[] names, (int X, int Y) foot, (int X, int Y) down)
    {
        Assert.True(SDL3.SDL_Init(SDL_InitFlags.SDL_INIT_VIDEO), SDL3.SDL_GetError());
        try
        {
            using var device = GpuDevice.TryCreate(null, 1, false, out var why);
            Assert.True(device is not null, why);
            using var renderer = new GpuRenderer(device, assets, names, []);
            int Pick(int frame, (int X, int Y) cursor)
            {
                var member = Body(frame);
                return renderer.Pick(Scene(&member), Size, Size, cursor);
            }
            Assert.Equal(ScenePick.None, Pick(103, foot));
            Assert.Equal(Member, Pick(108, foot));
            var poses = renderer.Totals.Poses;
            Assert.Equal(ScenePick.None, Pick(103, foot));
            Assert.Equal(poses, renderer.Totals.Poses);
            Assert.Equal(Member, Pick(108, (Size / 2, Size / 2)));
            Assert.Equal(ScenePick.None, Pick(216, (Size / 2, Size / 2)));
            Assert.Equal(Member, Pick(216, down));
            Assert.Equal(ScenePick.None, Pick(0, down));
            Assert.Equal(Member, Pick(0, (Size / 2, Size / 2)));
            Assert.Equal(0, renderer.Totals.Resets);
        }
        finally
        {
            SDL3.SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_VIDEO);
        }
    }
}
