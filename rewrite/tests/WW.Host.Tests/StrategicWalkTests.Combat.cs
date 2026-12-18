using WW.Core.Creatures;
using WW.Core.PartyMovement;
using WW.Core.World;
using WW.Host.Sdl;
using WW.HostApi;
using WW.Net;

namespace WW.Host.Tests;

// new: The spider at Lakeside moves across the party's path. Start with
// a real pixel and observe both the controls and the resulting fight.
public sealed partial class StrategicWalkTests
{
    private const int Spider = 62;

    [Fact]
    public void AnArcherFiresFromRangeAndSpendsOneArrowPerShot()
    {
        if (Open("save100-game00", [88000, 2200, 31900, 130]) is not { } play) return;
        var (game, assets) = play;
        var archer = game.World.Inventory.Members[game.World.Steered]!;
        Assert.True(game.ArmWithBow(12));
        using var drawing = Drawing(game, assets);
        var walk = new StrategicWalk();
        var input = Idle;
        var shots = 0;
        for (uint frame = 0; frame <= 105; frame++)
        {
            var scene = drawing.Scene = game.Frame(input with { FrameNumber = frame }).Scene;
            if (frame < 14) continue;
            walk.Show(scene, Strategic(scene, game, drawing), game.LastOverlay);
            input = walk.Input(frame == 14 ? Click with { PickedObjectId = Spider } : Idle, drawing, Road, Size);
            Assert.Equal(0, input.PressedButtons);
            if (input.Commands == WalkCommands.Strike) shots++;
        }
        Assert.Equal(2, shots);
        Assert.Equal(10, archer.Items[68].Charges);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DeathOrReplacementDuringPursuitClearsTheSelection(bool replace)
    {
        if (Open("save100-game00", [88000, 2200, 31900, 130]) is not { } play) return;
        var (game, assets) = play;
        using var drawing = Drawing(game, assets);
        var walk = new StrategicWalk();
        var scene = drawing.Scene = Settle(game);
        walk.Show(scene, Strategic(scene, game, drawing), game.LastOverlay);
        var move = walk.Input(Click with { PickedObjectId = Spider }, drawing, Road, Size);
        Assert.Equal(WalkCommands.StrategicStep, move.Commands);
        var slot = new ObjectRef(game.Scene.TagOf(Spider)).Index;
        var world = game.World;
        if (replace)
        {
            var enemy = world.Creatures[slot];
            enemy.InUse = 0;
            Assert.Equal(slot, world.MakeCreature(slot, enemy.Kind, enemy.Position, default, -1, 0));
        }
        else world.Fight.Damage.Hurt(slot, 30000, -1, -1, -1);
        scene = drawing.Scene = game.Frame(move with { FrameNumber = 5 }).Scene;
        Assert.Null(walk.Show(scene, Strategic(scene, game, drawing), game.LastOverlay).Destination);
        Assert.Equal(Idle, walk.Input(Idle, drawing, Road, Size));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void OneClickPursuesTheMovingSpiderAndRepeatsOnlyOnReadyTurns(int seat)
    {
        if (Open("save100-game00", [88000, 2200, 31900, 130]) is not { } play) return;
        var (game, assets) = play;
        if (seat >= 0) game.AddSeat([game.World.World.Party.First(m => m != game.World.Steered)]);
        var picture = new Framebuffer(Size.Width, Size.Height);
        using var drawing = new SoftwareDrawing(null, new SceneRenderer(assets, game.ModelNames, game.BspNames), picture);
        var camera = new FollowCamera(CameraMode.Strategic);
        var walk = new StrategicWalk();
        var guest = new NetPlay.GuestView(CameraMode.Strategic);
        var input = Idle;
        var pixel = Road;
        var strikes = 0;
        var steps = 0;
        var first = -1;
        var recovered = false;
        var cancelled = false;
        var cancelAt = uint.MaxValue;
        var world = game.World;
        var start = world.Messages!.Sent.Count;
        for (uint frame = 0; frame < 300; frame++)
        {
            var idle = Idle with { FrameNumber = frame };
            input = input with { FrameNumber = frame };
            var output = seat < 0 ? game.Frame(input) : game.Frames(seat == 0 ? [input, idle] : [idle, input])[seat];
            if (frame < 14) continue;
            var overlay = seat < 0 ? game.LastOverlay : game.Seats[seat].LastOverlay;
            var scene = drawing.Scene = output.Scene;
            var view = camera.View(scene, overlay, drawing.CameraSpace, default, 0.033f, 0);
            var member = view.Subject!.Value.Slot;
            var enemy = scene.ObjectSpan.ToArray().Single(o => o.Id.Value == Spider);
            if (frame == 14)
            {
                Assert.Equal(SceneAction.Attack, enemy.Interaction.Action);
                Assert.False(enemy.Interaction.Ready);
                drawing.World(scene, overlay, view, "", null, true);
                pixel = Assert.IsType<(int, int)>(TacticalPicks.VisiblePixel(picture, Spider));
                first = member;
            }
            if (seat == 1) Assert.Equal(first, member);
            if (strikes == 1 && !overlay.CanStrike) recovered = true;
            var press = frame == 14 ? Click with { PickedObjectId = drawing.PickAt(pixel) } : idle;
            if (frame == cancelAt)
            {
                press = idle with { Pointer = PointerButtons.RightPressed };
                cancelled = true;
            }
            if (seat == 1) input = GuestControl(game, guest, drawing, output, overlay, pixel, press);
            else
            {
                var shown = walk.Show(scene, view, overlay);
                if (frame == 15) Assert.True(shown.Destination?.Enemy);
                if (frame > cancelAt) Assert.Null(shown.Destination);
                input = walk.Input(press, drawing, pixel, Size);
            }
            if (cancelled)
            {
                Assert.Equal(WalkCommands.None, input.Commands);
                if (frame - cancelAt >= 35) break;
            }
            if (input.Commands == WalkCommands.StrategicStep) steps++;
            if (input.Commands != WalkCommands.Strike) continue;
            Assert.True(overlay.CanStrike);
            Assert.True(enemy.Interaction.Ready);
            Assert.Equal(Spider, input.PickedObjectId);
            Assert.Equal(PointerButtons.None, input.Pointer);
            if (++strikes == 2) cancelAt = frame + 3;
        }
        Assert.True(steps > 0);
        Assert.True(recovered);
        Assert.True(cancelled);
        Assert.Equal(2, strikes);
        var blows = world.Messages.Sent.Skip(start).Where(line => line.Contains(" swings at a Giant Tree Spider")).ToArray();
        Assert.Equal(2, blows.Length);
        if (seat < 0) Assert.NotEqual(blows[0], blows[1]);
        if (seat == 1) Assert.Equal(blows[0], blows[1]);
    }

    [Fact]
    public void AStrikeCannotQueueDuringRecoveryOrFallBackToAnotherCreature()
    {
        if (Open("save100-game00", [91970, 2200, 36300, 512]) is not { } play) return;
        var game = play.Game;
        Settle(game);
        var world = game.World;
        var member = world.Steered;
        var strike = Idle with { Commands = WalkCommands.Strike, FrameNumber = 5, PickedObjectId = Spider };
        game.Frame(strike with { PickedObjectId = 17 }); // peaceful toad beside the spider
        game.Frame(strike with { FrameNumber = 6, PickedObjectId = ScenePick.None });
        Assert.Equal(-1, world.Motion.ActionQueue[member].Action);
        game.Frame(strike with { FrameNumber = 7 });
        Assert.Equal(DeedRequests.FightDeed, world.Motion.ActionQueue[member].Action);
        game.Frame(strike with { FrameNumber = 8 });
        Assert.Equal(CreatureAction.Attacking, world.Creatures[member].Action);
        Assert.Equal(-1, world.Motion.ActionQueue[member].Action);
    }
}
