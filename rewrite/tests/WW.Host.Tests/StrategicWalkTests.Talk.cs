using WW.Core.Composition;
using WW.Host.Sdl;
using WW.HostApi;

namespace WW.Host.Tests;

public sealed partial class StrategicWalkTests
{
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void IdleTalkAllowsWalkingAndEndsOnlyAtTheConfirmedBlow(int seat)
    {
        if (Open("save100-game00", [88000, 2200, 31900, 130]) is not { } play) return;
        var (game, assets) = play;
        if (seat >= 0) game.AddSeat([game.World.World.Party.First(m => m != game.World.Steered)]);
        var picture = new Framebuffer(Size.Width, Size.Height);
        using var drawing = new SoftwareDrawing(null, new SceneRenderer(assets, game.ModelNames, game.BspNames), picture);
        var walker = new StrategicWalk();
        var camera = new FollowCamera(CameraMode.Strategic);
        var guest = new NetPlay.GuestView(CameraMode.Strategic);
        var input = Idle;
        var pixel = (X: 270, Y: 142);
        var struck = false;
        var member = -1;
        for (uint frame = 0; frame < 140; frame++)
        {
            var idle = Idle with { FrameNumber = frame };
            input = frame == 6 ? idle with { HotKey = WalkHotKey.Talk } : input with { FrameNumber = frame };
            var output = seat < 0 ? game.Frame(input) : game.PlaySeats(player =>
                player.Number == seat ? game.CheckTarget(input, player.TargetRevision) : idle)[seat];
            if (frame < 10) continue;
            var overlay = seat < 0 ? game.LastOverlay : game.Seats[seat].LastOverlay;
            if (struck)
            {
                Assert.False(overlay.CanResumeFight);
                Assert.Equal(PartyControls.FightMode, game.World.Controls.Modes[member]);
                return;
            }
            Assert.True(overlay.CanResumeFight);
            var scene = drawing.Scene = output.Scene;
            var view = camera.View(scene, overlay, drawing.CameraSpace, default, 0.033f, 0, game.SoloPoseFrame);
            member = view.Subject!.Value.Slot;
            if (frame == 14)
            {
                drawing.World(scene, overlay, view, "", null, true);
                pixel = Assert.IsType<(int, int)>(TacticalPicks.VisiblePixel(picture, Spider));
            }
            var press = frame == 10 ? Click : frame == 14 ? Click with { PickedObjectId = Spider } : idle;
            if (seat == 1) input = GuestControl(game, guest, drawing, output, overlay, pixel, press);
            else
            {
                walker.Show(scene, view, overlay);
                input = walker.Input(press, drawing, pixel, Size);
            }
            if (frame == 10) Assert.True(input.Commands == WalkCommands.StrategicStep, input.ToString());
            struck = input.Commands == WalkCommands.Strike;
        }
        Assert.Fail("The selected spider never received a strike.");
    }

    [Fact]
    public void NeitherAFriendlyPickNorALateStrikeCanDiscardConversationText()
    {
        if (Open("save100-game00", [91970, 2200, 36300, 512]) is not { } play) return;
        var game = play.Game;
        Settle(game);
        game.Frame(Idle with { FrameNumber = 5, Commands = WalkCommands.Interact, PickedObjectId = 17 });
        game.Frame(Idle with { FrameNumber = 6 });
        Assert.True(game.LastOverlay.CanResumeFight);
        var strike = Idle with { Commands = WalkCommands.Strike };
        game.Frame(strike with { FrameNumber = 7, PickedObjectId = 17 });
        Assert.True(game.Talking);
        game.Frame(Idle with { FrameNumber = 8, Typed = TypedKeys.Of("hello") });
        Assert.False(game.LastOverlay.CanResumeFight);
        game.Frame(strike with { FrameNumber = 9, PickedObjectId = Spider });
        Assert.True(game.Talking);
        Assert.Equal(5, game.World.Lexicon.Typed.Count);
    }
}
