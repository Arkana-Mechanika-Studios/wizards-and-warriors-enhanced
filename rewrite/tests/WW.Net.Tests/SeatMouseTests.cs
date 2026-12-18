using WW.Content.Saves;
using WW.HostApi;
using WW.Runner;
using WW.Runner.Menus;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Net.Tests;

/// <summary>
/// A network player's mouse on the host: its seat's motion turns its own member with the player's own mouse settings, as far as the same motion turns the steered
/// member of a single game played with those settings; inputs the host merges (several of the player's frames between two of its own) turn it as far again.
/// (The first multiplayer build gave a seat's look no motion at all.)
/// </summary>
public sealed class SeatMouseTests
{
    private const short InViewX = 320, InViewY = 200;
    // the motion of each frame; the last two still, so the turn of the last motion is made (a seat's turn steers its member in the world's next step)
    private static readonly short[] Motion = [3, 5, 0, 7, 12, 1, 1, 0, 4, 9, 0, 0];
    private static readonly MouseSettings Player = new() { Sensitivity = 1.5f };

    [Fact]
    public void ASeatsMotionTurnsItsMemberAsItsOwnProgramWouldEvenMerged()
    {
        if (Walk() is not { } single || Walk() is not { } hosted || Walk() is not { } merged)
        {
            return;
        }
        new GameSettings { Mouse = Player }.ApplyTo(single);
        var alone = Turn(single, single.World.Steered, () =>
        {
            for (var n = 0; n < Motion.Length; n++)
            {
                single.Frame(Look((uint)n, Motion[n]));
            }
        });
        var seatTurn = Seated(hosted, game =>
        {
            for (var n = 0; n < Motion.Length; n++)
            {
                game.Frames([WalkScript.For((uint)n), Look((uint)n, Motion[n])]);
            }
        });
        var mergedTurn = Seated(merged, game =>
        {
            // the player's frames reach the host two at a time: the host plays each pair as one input
            var inputs = new PlayerInputs();
            for (var n = 0; n < Motion.Length; n += 2)
            {
                inputs.Add(Look((uint)n, Motion[n]));
                inputs.Add(Look((uint)n + 1, Motion[n + 1]));
                game.Frames([WalkScript.For((uint)n), inputs.Take(default)]);
            }
        });
        Assert.Equal(42 * 0.8 * 1.15 * 1.5, alone, 3);                 // every pixel of the motion turned, from its first frame
        Assert.Equal(alone, seatTurn, 3);
        Assert.Equal(alone, mergedTurn, 3);
    }

    private static WalkGame? Walk()
    {
        if (TestSettings.GameFolder() is not { } folder || TestSettings.SaveFile(folder) is not { } save)
        {
            TestSettings.NotRun("NOT RUN: the seats' mouse needs the game copy and the fixture save");
            return null;
        }
        return new WalkGame(LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(save)), new FolderGameFiles(folder)));
    }

    // a second seat for a member other than the steered one, with the player's mouse; the heading its member turns by over the frames played
    private static float Seated(WalkGame game, Action<WalkGame> play)
    {
        var member = game.World.World.Party.First(m => m != game.World.Steered);
        game.AddSeat([member]).UseMouse(Player);
        return Turn(game, member, () => play(game));
    }

    private static float Turn(WalkGame game, int member, Action play)
    {
        var c = game.World.Creatures[member];
        var before = c.Angles.Y;
        play();
        return c.Angles.Y - before;
    }

    // a frame of the left button held in the view, the mouse moved sideways
    private static FrameInput Look(uint n, short motion) =>
        new(n, WalkScript.FrameMs, 0, InViewX, InViewY, -1) { Pointer = PointerButtons.LeftHeld, MouseMoveX = motion };
}
