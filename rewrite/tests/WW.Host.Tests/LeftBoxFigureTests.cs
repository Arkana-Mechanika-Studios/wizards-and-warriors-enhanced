using WW.Core.Fight;
using WW.Core.Items;
using WW.Host.Sdl;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.Runner.Screens;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Host.Tests;

/// <summary>
/// v18j (play test 6, 1.2.0): the left box's figure stays in its frame. A player's window in a session drew its member's live body there (our GPU's own
/// stand-in, framed to what hangs on the body), so a member with a long sword and a wakizashi in the other hand had the blade run from that hand out of the
/// arch, over the panel's right border to the view's edge. The original's box shows the snapshot (PCBox_ draws PCMSnapshot_'s picture: the idle frame from
/// the snapshot's camera, clipped to its 100 x 141 window), where the same blade ends inside the panel (as the capture of Johne's off hand shows). Drawn
/// through our GPU renderer: the snapshot leaves the panel's right border and everything outside the box as the panel is without a figure; the live body
/// does not (what a player's window drew before). NOT RUN without the game folder, the fixture or a GPU device.
/// </summary>
// new: a test of the left box's drawing (SkinPainter's left box, GpuRenderer's screen models); replaces nothing in the original
[Collection("console")]
public sealed class LeftBoxFigureTests
{
    private const short LongSword = 24, Wakizashi = 455;
    private const int Width = 640, Height = 480;
    // the box (the snapshot's window: PCBox_'s (0, 18), 100 x 141) and the panel's right border inside it, right of the bars' slots
    private const int BoxTop = 18, BoxBottom = 159, BoxRight = 100, BorderLeft = 95;

    [Fact]
    public void TheSnapshotsOffHandBladeStaysInsideThePanelWhereTheLiveBodysRanOut()
    {
        if (TestSettings.GameFolder() is not { } folder || !File.Exists(Fixture(folder)))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the left box's figure needs WW_GAME_DIR and fixtures/items-game01.sav");
            Console.WriteLine("NOT RUN: the left box's figure needs WW_GAME_DIR and fixtures/items-game01.sav");
            return;
        }
        Environment.SetEnvironmentVariable("SDL_VIDEODRIVER", "dummy");
        var files = new DirectoryGameFiles(folder);
        var save = File.ReadAllBytes(Fixture(folder));
        var display = new DisplaySettings();
        var first = new WalkGame(LevelLoader.LoadSave(save, files));
        using var drawing = InterfaceSkin.Attach(new SdlBackend().PictureDrawing(display, _ => null, first, new SceneAssets(files), Width, Height), files, null, display);
        if (!drawing.Name.StartsWith("GPU", StringComparison.Ordinal))
        {
            Console.WriteLine($"NOT RUN: no GPU device here ({drawing.Name})");
            return;
        }
        // the steered member (a human man) with a long sword readied and a wakizashi worn in the other hand, a few frames into the world
        var game = new WalkGame(LevelLoader.LoadSave(save, files));
        var member = game.World.Inventory.Members[game.World.Steered]!;
        (member.Items[Equipment.WornWeapon].Id, member.Items[Equipment.WornWeapon].Flags) = (LongSword, InventoryItem.Equipped);
        (member.Items[Equipment.WornOther].Id, member.Items[Equipment.WornOther].Flags) = (Wakizashi, InventoryItem.Equipped);
        member.Ready[Equipment.ReadyHand] = Equipment.WornWeapon;
        var stop = ScreenTour.Walked("world", game, 6, new ScreenTour.WorldClick(4, 300, 200, PointerButtons.None));
        var snapshot = new ScreenModels(files).Walk(game);
        Assert.Contains(snapshot[ScreenModels.Body].Hung, h => h.Place == CreatureHeldPlace);

        byte[] Drawn(IReadOnlyDictionary<string, ScreenModel>? models)
        {
            var overlay = models is null ? stop.World! : stop.World! with { Values = stop.World!.Values with { Models = models } };
            (drawing.Members, drawing.Values, drawing.Scene) = (stop.Members, overlay.Values, stop.Scene);
            drawing.World(stop.Scene, overlay, ViewPoint.Of(stop.Scene.Camera), "", null);
            return drawing.Picture.Rgba;
        }
        // the panel without a figure: a model the game folder lacks draws nothing in the box
        var bare = Drawn(new Dictionary<string, ScreenModel> { [ScreenModels.Body] = snapshot[ScreenModels.Body] with { Model = "models/pc/none.mdl", Hung = [] } });
        var withSnapshot = Drawn(snapshot);
        var live = Drawn(null);
        Assert.True(Changed(withSnapshot, bare, 0, BoxTop, BoxRight, BoxBottom) > 500, "the snapshot draws no figure");
        Assert.Equal(0, Changed(withSnapshot, bare, BorderLeft, BoxTop, BoxRight, BoxBottom));
        Assert.Equal(0, Changed(withSnapshot, bare, BoxRight, 0, BoxRight + 40, BoxBottom + 40));
        Assert.True(Changed(live, bare, BorderLeft, BoxTop, BoxRight, BoxBottom) > 0, "the live body's blade stays in the panel: the test no longer shows the old fault");
    }

    // the held place (13): the off hand's side weapon
    private const int CreatureHeldPlace = Core.Creatures.CreatureAttachments.HeldPlace;

    private static string Fixture(string folder) => Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", "items-game01.sav"));

    // the pixels of [x0, x1) x [y0, y1) whose colour differs between two pictures by more than a rounding
    private static int Changed(byte[] a, byte[] b, int x0, int y0, int x1, int y1)
    {
        var count = 0;
        for (var y = y0; y < y1; y++)
        {
            for (var x = x0; x < x1; x++)
            {
                var i = ((y * Width) + x) * 4;
                count += Math.Abs(a[i] - b[i]) + Math.Abs(a[i + 1] - b[i + 1]) + Math.Abs(a[i + 2] - b[i + 2]) > 6 ? 1 : 0;
            }
        }
        return count;
    }
}
