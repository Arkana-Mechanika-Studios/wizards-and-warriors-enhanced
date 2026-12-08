using WW.Core.Interface;
using WW.Core.PartyMovement;
using WW.Core.Screens;
using Xunit;

namespace WW.Core.Tests;

/// <summary>
/// The rules of the walk's key commands beyond walking, as the original behaves: the view distance's held keys (Process_RepeatingKeys_), the y-axis switch
/// (Cmd_ToggleY_) and the dialog window's key (Cmd_WizardEyeToggle_); the mouse's look reads the switched axis and the tall window's bottom.
/// </summary>
public sealed class KeyCommandRulesTests
{
    [Theory]
    [InlineData(12, true, false, 11, true)]
    [InlineData(12, false, true, 13, true)]
    [InlineData(8, true, false, 8, false)]          // the nearest: no step, no sky reset
    [InlineData(16, false, true, 16, false)]        // the farthest
    [InlineData(12, true, true, 12, true)]          // both held: a tile off, a tile on, and the sky reset
    [InlineData(8, true, true, 9, true)]            // at the nearest both: only the farther key acts
    [InlineData(16, true, true, 16, true)]          // at the farthest both: 15, then 16 again
    [InlineData(12, false, false, 12, false)]
    [InlineData(3, false, false, 3, false)]         // a distance outside 8 .. 16 is kept as it is
    [InlineData(3, true, false, 3, false)]
    [InlineData(20, false, true, 20, false)]
    public void TheViewDistanceKeysStepATileWithinEightToSixteen(int distance, bool nearer, bool farther, int expected, bool reset) =>
        Assert.Equal((expected, reset), KeyCommandRules.ViewDistance(distance, nearer, farther));

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(2, 1)]                              // setne: anything but 1 gives 1
    [InlineData(-1, 1)]
    public void TheYAxisSwitchGivesOneFromAnythingButOne(int axis, int expected) => Assert.Equal(expected, KeyCommandRules.UpDownAxis(axis));

    [Theory]
    [InlineData(0, 0, 1)]
    [InlineData(1, 0, 0)]
    [InlineData(2, 0, null)]                        // the trap screen's window
    [InlineData(-1, 0, 1)]                          // jle: not above 0 opens
    [InlineData(5, 0, 0)]
    [InlineData(0, KeyCommandRules.InspectMode, null)]
    [InlineData(1, KeyCommandRules.InspectMode, null)]
    [InlineData(0, 4, 1)]
    public void TheDialogWindowKeyOpensAndClosesTheWindow(int size, int readyMode, int? expected) =>
        Assert.Equal(expected, KeyCommandRules.DialogWindow(size, readyMode));

    [Fact]
    public void TheSwitchedAxisMakesTheUpDownMotionStep()
    {
        var look = new MouseLook(MouseOptions.Gog, WorldViewArea.Initial);
        var tilt = Look(look, (0, 40));
        Assert.NotEqual(0f, tilt.Turn.X);
        Assert.Equal(0f, tilt.Step.Z);
        look.SwitchUpDownAxis();
        Assert.Equal(1, look.UpDownAxis);
        var step = Look(look, (0, 40));
        Assert.Equal(0f, step.Turn.X);
        Assert.NotEqual(0f, step.Step.Z);
        look.SwitchUpDownAxis();
        Assert.Equal(0, look.UpDownAxis);
    }

    [Fact]
    public void TheTallDialogWindowEndsTheLooksViewAtRow289()
    {
        var look = new MouseLook(MouseOptions.Gog, WorldViewArea.Initial);
        Assert.NotEqual(0f, Look(look, (40, 0), y: 300).Turn.Y);
        look = new MouseLook(MouseOptions.Gog, WorldViewArea.Initial) { TallDialog = true };
        Assert.Equal(0f, Look(look, (40, 0), y: 300).Turn.Y);
        Assert.NotEqual(0f, Look(look, (40, 0), y: 288).Turn.Y);
    }

    // one read of the mouse with the left button held at a place in the view (it looks without walking), moved by the motion
    private static SteeringVectors Look(MouseLook look, (int X, int Y) motion, int y = 200)
    {
        var v = new SteeringVectors();
        look.Read(0, new ScreenPointer(300, y, ScreenButtons.LeftHeld), () => motion, 33, v, (_, _) => 0, default);
        return v;
    }
}
