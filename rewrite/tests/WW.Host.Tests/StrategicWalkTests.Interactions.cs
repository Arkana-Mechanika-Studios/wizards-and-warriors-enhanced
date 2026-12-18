using WW.Core.Composition;
using WW.Host.Sdl;
using WW.HostApi;
using WW.Net;
using WW.Runner.Walk;

namespace WW.Host.Tests;

// new: Pick a visible pixel in a real scene, then let the ordinary turns
// execute the deed. Seat -1 plays solo, 0 hosts, 1 uses decoded pictures.
public sealed partial class StrategicWalkTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancelOrLoseTheItemBeforeArriving(bool replace)
    {
        if (Open("save100-game00", [210535, 32, 87513, 650]) is not { } play) return;
        var (game, assets) = play;
        using var drawing = Drawing(game, assets);
        var walk = new StrategicWalk();
        var input = Idle;
        var slot = 0;
        for (uint frame = 0; frame < 20; frame++)
        {
            var scene = game.Frame(input with { FrameNumber = frame }).Scene;
            if (frame == 0) slot = WalkChecks.DropLoot(game, 214100, 530, 84900).Slot;
            if (frame < 4) continue;
            drawing.Scene = scene;
            var view = walk.Show(scene, Strategic(scene, game, drawing), game.LastOverlay);
            var press = Idle;
            if (frame == 4)
            {
                var item = scene.ObjectSpan.ToArray().Single(o => o.Interaction.Action == SceneAction.Take);
                press = Click with { PickedObjectId = item.Id.Value };
                Assert.False(item.Interaction.Ready);
            }
            if (frame == 6 && !replace) press = Idle with { Pointer = PointerButtons.RightPressed };
            input = walk.Input(press, drawing, Road, Size);
            if (frame == 5)
            {
                Assert.NotNull(view.Destination?.Target);
                if (replace)
                {
                    game.World.ItemObjects.Remove(slot);
                    Assert.Equal(slot, WalkChecks.DropLoot(game, 214100, 530, 84900).Slot);
                }
            }
            if (frame < 6) continue;
            Assert.Equal(0, input.PressedButtons);
            Assert.Equal(WalkCommands.None, input.Commands);
            if (frame > 6) Assert.Null(view.Destination);
        }
        Assert.True(game.World.ItemObjects.Exists(slot));
    }

    [Fact]
    public void AnOutOfReachInteractionCannotStartANativeOrder()
    {
        if (Open("save100-game00", [210535, 32, 87513, 650]) is not { } play) return;
        var game = play.Game;
        game.Frame(Idle);
        var slot = WalkChecks.DropLoot(game, 214100, 530, 84900).Slot;
        var scene = game.Frame(Idle with { FrameNumber = 1 }).Scene;
        var item = scene.ObjectSpan.ToArray().Single(o => o.Interaction.Action == SceneAction.Take);
        Assert.False(item.Interaction.Ready);
        game.Frame(Idle with { FrameNumber = 2, Commands = WalkCommands.Interact, PickedObjectId = item.Id.Value });
        Assert.Equal(0, game.World.Motion.OrderType[game.World.Steered]);
        Assert.True(game.World.ItemObjects.Exists(slot));
    }

    [Fact]
    public void AWeaponOverrideKeepsTheOriginalClickOnFriendsAndEnemies()
    {
        if (Open("save100-game00", [91970, 2200, 36300, 512]) is not { } play) return;
        var (game, assets) = play;
        using var drawing = Drawing(game, assets);
        var walk = new StrategicWalk();
        var scene = drawing.Scene = Settle(game);
        walk.Show(scene, Strategic(scene, game, drawing), game.LastOverlay);
        var enemy = Click with { PickedObjectId = 62, SafeModeOverride = true };
        var deliberate = Click with { PickedObjectId = 17, SafeModeOverride = true };
        Assert.Equal(enemy, walk.Input(enemy, drawing, Road, Size));
        Assert.Equal(deliberate, walk.Input(deliberate, drawing, Road, Size));
        GC.KeepAlive(game);
    }

    [Theory]
    [InlineData(SceneAction.Take, -1)]
    [InlineData(SceneAction.Take, 0)]
    [InlineData(SceneAction.Take, 1)]
    [InlineData(SceneAction.Switch, -1)]
    [InlineData(SceneAction.Switch, 1)]
    [InlineData(SceneAction.Open, -1)]
    [InlineData(SceneAction.Open, 1)]
    [InlineData(SceneAction.Talk, -1)]
    [InlineData(SceneAction.Talk, 0)]
    [InlineData(SceneAction.Talk, 1)]
    public void OnePressActsOnceOnTheSelectedTarget(SceneAction action, int seat)
    {
        var start = action switch
        {
            SceneAction.Take => Open("save100-game00", [210535, 32, 87513, 650]),
            SceneAction.Talk => Open("save100-game00", [91970, 2200, 36300, 512]),
            _ => Open("made-g52-chest"),
        };
        if (start is not { } play) return;
        var (game, assets) = play;
        if (seat >= 0) game.AddSeat([game.World.World.Party.First(m => m != game.World.Steered)]);
        var picture = new Framebuffer(Size.Width, Size.Height);
        using var drawing = new SoftwareDrawing(null, new SceneRenderer(assets, game.ModelNames, game.BspNames), picture);
        var input = Idle;
        var drop = 0;
        var walker = new StrategicWalk();
        var camera = new FollowCamera(CameraMode.Strategic);
        var guest = new NetPlay.GuestView(CameraMode.Strategic);
        var pixel = Road;
        var orders = 0;
        var steps = 0;
        var member = -1;
        for (uint frame = 0; frame < 100; frame++)
        {
            var idle = Idle with { FrameNumber = frame };
            input = input with { FrameNumber = frame };
            var output = seat < 0 ? game.Frame(input) : game.Frames(seat == 0 ? [input, idle] : [idle, input])[seat];
            if (frame == 0 && action == SceneAction.Take) drop = WalkChecks.DropLoot(game, 214100, 530, 84900).Slot;
            if (frame < 4) continue;
            var overlay = seat < 0 ? game.LastOverlay : game.Seats[seat].LastOverlay;
            var scene = output.Scene;
            var view = camera.View(scene, overlay, drawing.CameraSpace, default, 0.033f, 0);
            if (frame == 4)
            {
                member = view.Subject!.Value.Slot;
                var target = scene.ObjectSpan.ToArray().First(o => o.Interaction.Action == action &&
                    (action != SceneAction.Talk || o.Id.Value == 17));
                drawing.World(scene, overlay, view, "", null, true);
                pixel = Assert.IsType<(int, int)>(TacticalPicks.VisiblePixel(picture, target.Id.Value));
            }
            var press = frame == 4 ? Click : idle;
            if (seat == 1) input = GuestControl(game, guest, drawing, output, overlay, pixel, press);
            else
            {
                drawing.Scene = scene;
                view = walker.Show(scene, view, overlay);
                if (frame == 4) press = press with { PickedObjectId = drawing.PickAt(pixel) };
                input = walker.Input(press, drawing, pixel, Size);
                if (frame == 5 && action is SceneAction.Take or SceneAction.Switch) Assert.NotNull(view.Destination?.Target);
            }
            if (input.Commands == WalkCommands.StrategicStep) steps++;
            if (input.Commands == WalkCommands.Interact) orders++;
            if (action == SceneAction.Talk && frame == 7) input = idle with { Typed = TypedKeys.Of("hello\r") };
            if (action == SceneAction.Talk && frame == 8) break;
            if (action == SceneAction.Open && frame == 10) break;
        }
        Assert.Equal(1, orders);
        Assert.Equal(action is SceneAction.Take or SceneAction.Switch, steps > 0);
        CheckResult(game, action, member, drop);
    }

    private static FrameInput GuestControl(WalkGame game, NetPlay.GuestView guest, SoftwareDrawing drawing, FrameOutput output,
        WalkOverlay overlay, (int X, int Y) pixel, FrameInput press, CameraKeys keys = default, float wheel = 0)
    {
        var level = NetFrame.Level(game.ModelNames, game.BspNames, output.Scene.Water);
        var sent = NetFrame.Of(output, overlay, PanelValues.Empty, level, game.Seats[1].TakesEscape);
        var decoded = FrameCodec.Decode(FrameCodec.Encode(sent, null), null);
        guest.Draw(drawing, decoded, pixel, Size, keys: keys, wheel: wheel, seconds: 0.033f);
        var input = guest.Input(press, pixel, Size);
        if (input.Commands is WalkCommands.Interact or WalkCommands.Strike)
        {
            guest.Draw(drawing, decoded, pixel, Size, seconds: 0.033f);
            Assert.Equal(WalkCommands.None, guest.Input(Idle, pixel, Size).Commands);
        }
        return input;
    }

    private static void CheckResult(WalkGame game, SceneAction action, int member, int drop)
    {
        var world = game.World;
        switch (action)
        {
            case SceneAction.Take:
                Assert.True(drop > 0 && !world.ItemObjects.Exists(drop));
                break;
            case SceneAction.Switch:
                Assert.Equal(1, WalkChecks.SwitchesOn(game));
                break;
            case SceneAction.Open:
                Assert.Equal(PartyControls.InspectMode, world.Controls.Modes[member]);
                break;
            case SceneAction.Talk:
                Assert.Equal(PartyControls.TalkMode, world.Controls.Modes[member]);
                var listener = world.Creatures[17];
                Assert.Contains(listener.NpcActions.Take(listener.NpcActionCount), a => a.By == member && a.Talk is { Length: 5 });
                break;
        }
    }
}
