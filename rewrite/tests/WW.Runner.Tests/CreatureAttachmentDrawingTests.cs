using WW.Core.Creatures;
using WW.Core.World;
using WW.Core.Physics;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// What hangs on the level's creatures is drawn as the original draws it: a helmet whose record the body keeps (+0x94, <c>GetHelmData_</c>) is fitted to
/// the head (<c>Attachment_DrawModified_</c>), and a ship's wheel (<c>LoadShipWheelAttachObject_</c>, tagged as the ship's part) is drawn with item model 140.
/// </summary>
// new: replaces nothing in the original; test of WalkScene.Hung over two fixtures' saved levels
public sealed class CreatureAttachmentDrawingTests
{
    // save100-game00's level 0: creature 39 wears a helmet with a record; brimloch-game01's level: creatures 19 and 20 are ships
    private const int Helmed = 39, Ship = 19;

    [Trait("Speed", "Slow")]
    [Fact]
    public void ACreaturesHelmetIsFittedToItsHead()
    {
        if (Start("save100-game00") is not { } start)
        {
            return;
        }
        var game = new WalkGame(start);
        var body = game.World.World.CreatureObjects[Helmed];
        Assert.NotNull(body.HelmData);
        var (model, helm) = body.HelmData!.Value;
        var fit = start.HelmFitOf(model, helm);
        Assert.False(fit.IsNone);
        var (creature, objects) = HungOn(game, body);
        Assert.Equal(fit, objects.Single(o => o.AttachPoint == CreatureAttachments.HeadPlace).Fit);
        // the hair the helmet's record names: its other hair groups are not drawn (TwiddleHair_ over the body's group table)
        Assert.NotEqual(0u, creature.HiddenGroups);
    }

    [Fact]
    public void AShipsWheelIsDrawn()
    {
        if (Start("brimloch-game01") is not { } start)
        {
            return;
        }
        var game = new WalkGame(start);
        var body = game.World.World.CreatureObjects[Ship];
        var wheel = HungOn(game, body).Hung.Single();
        Assert.Equal(start.ItemModels[CreatureAttachments.WheelModel], game.Scene.ModelNames[wheel.ModelId]);
        Assert.True(wheel.Fit.IsNone);
        // a pick of the wheel is the ship's part (its own +0x70, which ProcessAction_ mounts by), a pick of the hull the ship
        Assert.Equal(ObjectRef.ShipPartTag + (uint)Ship, game.Scene.TagOf(wheel.Id.Value));
        Assert.Equal(ObjectRef.Creature(Ship).Value, game.Scene.TagOf(wheel.Parent.Value));
    }

    // the creature's object and the objects the scene hangs on its body, the body put where the camera is so that it is drawn near
    private static (SceneObject Creature, List<SceneObject> Hung) HungOn(WalkGame game, WorldObject body)
    {
        var eye = game.World.Camera.Position;
        body.Position = eye;
        var scene = game.Scene.Build(0);
        var place = new SceneVec3(eye.X, eye.Y, eye.Z);
        var objects = scene.ObjectSpan.ToArray();
        var creature = objects.First(o => o.Kind == SceneObjectKind.Creature && o.Position == place);
        return (creature, [.. objects.Where(o => o.Kind == SceneObjectKind.Item && o.Parent == creature.Id)]);
    }

    private static WalkStart? Start(string fixture)
    {
        if (TestSettings.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: the creatures' attachments need a game folder (WW_GAME_DIR or local/rewrite-game-dir.txt)");
            return null;
        }
        var save = Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", fixture + ".sav"));
        return LevelLoader.LoadSave(File.ReadAllBytes(save), new FolderGameFiles(game));
    }
}
