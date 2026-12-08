using WW.Core.Screens;

namespace WW.Core.Tests;

/// <summary>
/// The move arrows and the tilt slider: the places, the order and the values of the fields <c>MoveArrows_</c> registers, the thumb's place from the pitch, and
/// <c>ScrollCamUD_</c>'s drag; the expected values are as the original behaves (d6spoke.c).
/// </summary>
public sealed class MoveArrowPanelTests
{
    private static readonly ScreenElement Before = new((int)WorldCommand.Mode, 0, new ScreenArea(0, 0, 1, 1), ScreenElementKind.Button);

    private static (MoveArrowPanel Panel, List<ScreenElement> Elements) Registered(float pitch, int dialogSize = 0, Func<int, bool>? pressed = null)
    {
        var panel = new MoveArrowPanel { Shown = true };
        var e = new List<ScreenElement> { Before, Before };
        panel.Register(e, false, dialogSize, pitch, pressed ?? (_ => false));
        return (panel, e);
    }

    [Fact]
    public void HiddenArrowsRegisterNothing()
    {
        var panel = new MoveArrowPanel();
        var e = new List<ScreenElement> { Before };
        panel.Register(e, false, 0, 0f, _ => false);
        Assert.Single(e);
        Assert.Equal(0, panel.FieldCount);
        Assert.Equal(0, panel.FirstField);
    }

    [Fact]
    public void TheSixArrowsAndTheSliderComeAfterTheFieldsBeforeThem()
    {
        var (panel, e) = Registered(0f);
        var fields = e.Where(x => x.Command != 0).Skip(2).ToList();
        Assert.Equal(2, panel.FirstField);
        Assert.Equal(7, panel.FieldCount);
        Assert.Equal([0, 1, 2, 3, 4, 5, 7], fields.Select(f => f.Argument));
        Assert.All(fields, f => Assert.Equal((int)WorldCommand.MoveArrow, f.Command));
        Assert.Equal(new ScreenArea(466, 328, 483, 345), fields[0].Area);
        Assert.Equal(new ScreenArea(504, 328, 521, 345), fields[2].Area);
        Assert.Equal(new ScreenArea(485, 347, 502, 364), fields[4].Area);
        // level: the thumb at 18, its field 14 past its corner at (524, 321 + 18)
        Assert.Equal(18, panel.Thumb);
        Assert.Equal(new ScreenArea(524, 339, 538, 353), fields[6].Area);
        var panelPicture = e.Single(x => x.Command == 0 && x.Argument == MoveArrowPanel.PanelPicture);
        Assert.Equal((528, 328), (panelPicture.Area.Left, panelPicture.Area.Top));
    }

    [Fact]
    public void APressedArrowIsDrawnOnePixelDownAndRightButItsFieldStays()
    {
        var (_, e) = Registered(0f, pressed: arrow => arrow == 4);
        var field = e.Single(x => x.Command == (int)WorldCommand.MoveArrow && x.Argument == 4);
        var picture = e.Single(x => x.Command == 0 && x.Argument == 4);
        Assert.True(field.Pressed);
        Assert.Equal((485, 347), (field.Area.Left, field.Area.Top));
        Assert.Equal((486, 348), (picture.Area.Left, picture.Area.Top));
    }

    [Fact]
    public void TheMiddleDialogWindowCoversThePanel()
    {
        var (panel, e) = Registered(0f, dialogSize: 1);
        Assert.Equal(2, e.Count);
        Assert.Equal(2, panel.FirstField);
        Assert.Equal(0, panel.FieldCount);
    }

    [Theory]
    [InlineData(0f, 18)]
    [InlineData(8f, 18)]       // 18.5 truncated
    [InlineData(-8f, 17)]      // 17.5 truncated toward zero
    [InlineData(-288f, 0)]
    [InlineData(288f, 36)]
    [InlineData(400f, 36)]
    [InlineData(-400f, 0)]
    public void TheThumbStandsAtThePitch(float pitch, int thumb) => Assert.Equal(thumb, Registered(pitch).Panel.Thumb);

    [Fact]
    public void TheDraggedThumbSetsThePitchUntilTheButtonIsUp()
    {
        var (panel, _) = Registered(0f);
        panel.Take(2, 328 + 18 + 5);                 // taken five rows below the thumb's top
        Assert.Equal(2, panel.Tilting);
        Assert.Equal(160f, panel.Drag(328 + 28 + 5, held: true));
        Assert.Equal(28, panel.Thumb);
        Assert.Equal(288f, panel.Drag(1000, held: true));
        Assert.Equal(36, panel.Thumb);
        Assert.Equal(-288f, panel.Drag(-1000, held: true));
        Assert.Equal(2, panel.Tilting);
        // the pass with the button up keeps the thumb, gives its pitch and is the last
        Assert.Equal(-288f, panel.Drag(328 + 18, held: false));
        Assert.Null(panel.Tilting);
    }

    [Fact]
    public void OnlyAMemberTakesTheSlider()
    {
        var panel = new MoveArrowPanel { Shown = true };
        panel.Take(6, 340);
        Assert.Null(panel.Tilting);
    }
}
