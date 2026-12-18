using System.Text;
using WW.Core.Screens;
using WW.Core.Sound;
using WW.Core.Text;
using Xunit;

namespace WW.Core.Tests;

/// <summary>The original's main menu (Deep6Main_, MainBuild_, HandleCreditScreen_, deep6.c): its buttons' places and texts, the click, the blink, the credits.</summary>
public sealed class MainMenuTests
{
    private const int TurnMs = 45;

    // the four texts at spokestr 147, 43, 44 and 39 (strings 5000 + n)
    private static StringTable Strings()
    {
        var file = new List<byte>();
        var entries = new List<StringEntry>();
        foreach (var (id, text) in new[] { (5039, "QUIT THE GAME"), (5041, "MULTI-PLAYER CONNECT"), (5043, "PLAY INTRO"), (5044, "CREDITS"), (5147, "START THE GAME") })
        {
            entries.Add(new StringEntry(id, file.Count));
            file.AddRange(Encoding.Latin1.GetBytes(text));
            file.Add(0);
        }
        return new StringTable(entries, [.. file]);
    }

    [Fact]
    public void TheButtonsStandCentredFromTheBottomWithTheOriginalsTexts()
    {
        var menu = new MainMenu(Strings(), MainMenu.ClassicButton, null);
        var buttons = menu.Layout.Elements;
        Assert.Equal(["QUIT THE GAME", "CREDITS", "PLAY INTRO", "START THE GAME"], buttons.Select(b => b.Text));
        Assert.Equal([382, 352, 322, 292], buttons.Select(b => b.Area.Top));
        Assert.All(buttons, b => Assert.Equal((217, 423), (b.Area.Left, b.Area.Right)));        // 320 - 206 / 2, and the picture's width added
        Assert.Equal([1, 2, 3, 4], buttons.Select(b => b.Command));
    }

    [Fact]
    public void TheMultiplayerButtonStandsUnderStartAndTheOtherThreeStayPut()
    {
        var menu = new MainMenu(Strings(), MainMenu.ClassicButton, null, multiplayer: true);
        var buttons = menu.Layout.Elements;
        Assert.Equal(["QUIT THE GAME", "CREDITS", "PLAY INTRO", "MULTI-PLAYER CONNECT", "START THE GAME"], buttons.Select(b => b.Text));
        Assert.Equal([382, 352, 322, 292, 262], buttons.Select(b => b.Area.Top));
        Assert.Equal([1, 2, 3, 5, 4], buttons.Select(b => b.Command));
        foreach (var (y, chosen) in new[] { (270, FrontCommand.Start), (300, FrontCommand.Multiplayer) })
        {
            menu.Reopen();
            menu.Turn(new ScreenPointer(320, y, ScreenButtons.LeftPressed | ScreenButtons.LeftHeld), TurnMs, []);
            menu.Turn(new ScreenPointer(320, y, ScreenButtons.None), 400, []);
            Assert.Equal(chosen, menu.Chosen);
        }
    }

    [Fact]
    public void AClickPlaysTheClickShowsTheButtonDownAndChoosesAfter300Ms()
    {
        var sounds = new SoundCues();
        var menu = new MainMenu(Strings(), MainMenu.ClassicButton, sounds);
        menu.Turn(new ScreenPointer(320, 300, ScreenButtons.LeftPressed | ScreenButtons.LeftHeld), TurnMs, []);
        Assert.Single(sounds.Take(), c => c.Sound == InterfaceSounds.Click);
        Assert.True(menu.Layout.Elements[3].Pressed);
        Assert.Equal(FrontCommand.None, menu.Chosen);
        for (var t = 0; t < 6; t++)
        {
            menu.Turn(new ScreenPointer(320, 300, ScreenButtons.None), TurnMs, []);
        }
        Assert.Equal(FrontCommand.None, menu.Chosen);                     // 270 ms
        menu.Turn(new ScreenPointer(320, 300, ScreenButtons.None), TurnMs, []);
        Assert.Equal(FrontCommand.Start, menu.Chosen);
        Assert.False(menu.Layout.Elements[3].Pressed);
    }

    [Fact]
    public void NothingHappensOffTheButtonsOrOnKeys()
    {
        var sounds = new SoundCues();
        var menu = new MainMenu(Strings(), MainMenu.ClassicButton, sounds);
        menu.Turn(new ScreenPointer(100, 100, ScreenButtons.LeftPressed | ScreenButtons.LeftHeld), TurnMs, [13, 27, 32]);
        menu.Turn(new ScreenPointer(320, 300, ScreenButtons.None), 1000, []);
        Assert.Equal(FrontCommand.None, menu.Chosen);
        Assert.Empty(sounds.Take());
    }

    [Theory]
    [InlineData(27)]
    [InlineData(13)]
    [InlineData(32)]
    [InlineData(0)]
    public void TheCreditsAreLeftByEscapeReturnSpaceOrAClick(byte key)
    {
        var menu = new MainMenu(Strings(), MainMenu.ClassicButton, null);
        menu.ShowCredits();
        Assert.Equal(FrontPicture.Credits, menu.Picture);
        Assert.Empty(menu.Layout.Elements);
        menu.Turn(new ScreenPointer(0, 0, ScreenButtons.None), TurnMs, [65]);
        Assert.Equal(FrontPicture.Credits, menu.Picture);
        menu.Turn(new ScreenPointer(0, 0, key == 0 ? ScreenButtons.LeftPressed : ScreenButtons.None), TurnMs, key == 0 ? [] : [key]);
        Assert.Equal(FrontPicture.Menu, menu.Picture);
    }
}
