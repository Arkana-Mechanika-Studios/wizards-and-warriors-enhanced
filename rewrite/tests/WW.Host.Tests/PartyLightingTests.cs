using System.Numerics;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Host.Tests;

[Collection("console")]
public sealed unsafe class PartyLightingTests
{
    private readonly SceneAssets _empty = new(new DirectoryGameFiles(Path.GetTempPath()));

    [Fact]
    public void TheShadowCrossesTheFeetAtNoonAndLosesDirectionAtNight()
    {
        var space = new CameraSpace(_empty, [], []);
        var lighting = new PartyLighting(_empty, []);
        var sky = SkyScene.AtClock(default, 800);
        var scene = new SceneFrame(0, 0, -1, default, sky, null, 0, null, 0);
        var morning = lighting.At(space, scene, default, null).Main;
        var noon = lighting.At(space, scene, default, 1200).Main;
        var afternoon = lighting.At(space, scene, default, 1600).Main;
        var night = lighting.At(space, scene, default, 2300).Main;
        Assert.True(morning.Slope.X < -0.5f);
        Assert.True(noon.Slope.Length() < 0.001f);
        Assert.True(afternoon.Slope.X > 0.5f);
        Assert.Equal(-morning.Slope.X, afternoon.Slope.X, 4);
        Assert.Equal(ShadowLight.Contact, night);
        Assert.True(night.Opacity < morning.Opacity);
        Assert.Equal(800, scene.Atmosphere.WorldClock);
    }

    [Fact]
    public void ASpellCastsAwayFromItsCurrentPositionForEachMember()
    {
        var space = new CameraSpace(_empty, [], []);
        var lighting = new PartyLighting(_empty, []);
        var spell = new SceneLight(new SceneVec3(0, 1600, 0), 4096, 128, 5);
        var scene = new SceneFrame(0, 0, 1, default, default, null, 0, null, 0) { Lights = &spell, LightCount = 1 };
        var left = lighting.At(space, scene, new Vector3(-800, 0, 0), 800);
        var right = lighting.At(space, scene, new Vector3(800, 0, 0), 800);
        Assert.Equal(-0.5f, left.Main.Slope.X, 4);
        Assert.Equal(0.5f, right.Main.Slope.X, 4);
        Assert.Equal(left, lighting.At(space, scene, new Vector3(-800, 0, 0), 1600));
        spell = spell with { Position = new SceneVec3(-1600, 1600, 0) };
        Assert.Equal(right, lighting.At(space, scene, new Vector3(-800, 0, 0), 800));
        Assert.Equal(ShadowLight.Contact, lighting.At(space, scene, new Vector3(5000, 0, 0), null).Main);
        spell = spell with { Intensity = 0 };
        Assert.Equal(ShadowLight.Contact, lighting.At(space, scene, default, null).Main);
    }

    [Fact]
    public void TwoLampsCastSeparateShadowsWithBoundedOpacityAndIgnoreHiddenProps()
    {
        string[] names = ["models/prop/lamp.mdl"];
        var space = new CameraSpace(_empty, names, []);
        var lighting = new PartyLighting(_empty, names);
        var props = stackalloc SceneObject[2];
        props[0] = new SceneObject(new SceneObjectId(2), SceneObjectKind.Prop, 0, new SceneVec3(-500, 700, 0),
            DebugCamera.Axes(0, 0), 0, 0, true, 31, 0, SceneObjectId.None, -1);
        props[1] = props[0] with { Id = new SceneObjectId(3), Position = new SceneVec3(500, 700, 0) };
        var scene = new SceneFrame(0, 1, 0, default, default, props, 2, null, 0);
        var (main, other) = lighting.At(space, scene, default, null);
        Assert.True(main.Slope.X * other.Slope.X < 0);
        Assert.True(other.Opacity > 0);
        Assert.InRange(main.Opacity + other.Opacity, 0.5f, 0.571f);
        props[0] = props[0] with { Visible = false };
        (main, other) = lighting.At(space, scene, default, null);
        Assert.True(main.Slope.X < 0);
        Assert.Equal(default, other);
        props[1] = props[1] with { Visible = false };
        Assert.Equal(ShadowLight.Contact, lighting.At(space, scene, default, null).Main);
    }

    [Fact]
    public void AClusterOfDimEffectsDoesNotHideTheStrongerLight()
    {
        var space = new CameraSpace(_empty, [], []);
        var lighting = new PartyLighting(_empty, []);
        var sources = stackalloc SceneLight[LightSources.Most + 1];
        for (var i = 0; i < LightSources.Most; i++)
        {
            sources[i] = new SceneLight(new SceneVec3(-200, 900, 0), 1024, 128, 0.1f);
        }
        sources[LightSources.Most] = new SceneLight(new SceneVec3(600, 1100, 0), 4096, 128, 5);
        var scene = new SceneFrame(0, 1, 0, default, default, null, 0, null, 0) { Lights = sources, LightCount = LightSources.Most + 1 };
        var lights = lighting.At(space, scene, default, null);
        Assert.True(lights.Main.Slope.X < 0);
        Assert.True(lights.Main.Opacity > lights.Other.Opacity);
        Assert.Equal(LightSources.Most, new LightSources([]).Find(scene, default, 0).Count);
    }

    [Fact]
    public void TheCryptUsesTheActualFlameAttachmentAndRejectsLightThroughWalls()
    {
        var folder = TestSettings.GameFolder();
        var save = folder is null ? null : Path.Combine(folder, "../../fixtures/crypt-game00.sav");
        if (folder is null || !File.Exists(save))
        {
            TestSettings.NotRun("NOT RUN: sconce shadows need the game copy and the crypt save");
            return;
        }
        var files = new FolderGameFiles(folder);
        var game = new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(save), files));
        var scene = game.Frame(new FrameInput(0, 33, 0, 320, 200, ScenePick.None)).Scene;
        var assets = new SceneAssets(files);
        var space = new CameraSpace(assets, game.ModelNames, game.BspNames);
        var lighting = new PartyLighting(assets, game.ModelNames);
        var feet = ViewPoint.Of(scene.Camera).Eye - Vector3.UnitY * 1536;
        var torso = feet + Vector3.UnitY * 850;
        var lights = new LightSources(game.ModelNames).Find(scene, torso, scene.TimeMs, assets);
        Assert.True(lights.Count >= 2);
        var flame = lights.MinBy(l => l.Distance).At;
        Assert.True(space.LightReaches(scene, torso, flame - torso));
        Assert.Contains(lights, l => !space.LightReaches(scene, torso, l.At - torso));
        var shadow = lighting.At(space, scene, feet, null).Main;
        Assert.True(shadow.Opacity > ShadowLight.Contact.Opacity);
        Assert.Equal(ShadowLight.From(flame - feet, shadow.Opacity), shadow);
        var turned = scene with { Camera = scene.Camera with { ViewMatrix = DebugCamera.Axes(1.7f, 0) } };
        Assert.Equal(shadow, lighting.At(space, turned, feet, null).Main);
        // SceneFrame borrows pointers to pinned arrays owned by the game.
        GC.KeepAlive(game);
    }
}
