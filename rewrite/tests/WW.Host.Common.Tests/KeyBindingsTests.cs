using WW.Host.Common;
using WW.HostApi;
using WW.Runner.Menus;
using Xunit;

namespace WW.Host.Common.Tests;

/// <summary>
/// The key map's commands beyond walking reach the walk's input: p pauses and w opens the dialog window once a press; Tab and the keypad's + and - hold the
/// y-axis and the view distance; r (viewres) gives nothing (the product's renderer has no half-size view). The original's defaults (KeyboardOptions_SetDefaults_).
/// </summary>
public sealed class KeyBindingsTests
{
    [Fact]
    public void TheDefaultMapGivesTheOriginalsKeysTheirCommands()
    {
        var keys = KeyBindings.Default;
        Assert.Equal(WalkCommands.Pause, keys.PressedCommands("P"));
        Assert.Equal(WalkCommands.DialogWindow, keys.PressedCommands("W"));
        Assert.Equal(WalkCommands.None, keys.PressedCommands("R"));
        Assert.Equal(WalkCommands.None, keys.PressedCommands("Tab"));     // a held command, not a pressed one
        Assert.Equal(WalkCommands.YAxisHeld, keys.HeldCommands(k => k == "Tab"));
        Assert.Equal(WalkCommands.ViewDistanceOut, keys.HeldCommands(k => k == "Keypad +"));
        Assert.Equal(WalkCommands.ViewDistanceIn, keys.HeldCommands(k => k == "Keypad -"));
        Assert.Equal(WalkCommands.ViewDistanceIn | WalkCommands.ViewDistanceOut | WalkCommands.YAxisHeld, keys.HeldCommands(_ => true));
        Assert.Equal(WalkCommands.None, keys.HeldCommands(k => k is "P" or "W" or "R"));
    }

    /// <summary>The settings key and the look key are chords of the map (Alt-T, Ctrl-F9 by default): the bare key or another chord is not them.</summary>
    [Fact]
    public void TheSettingsAndLookKeysAreTheMapsChords()
    {
        var keys = KeyBindings.Default;
        Assert.True(keys.OpensSettings("Alt+T"));
        Assert.False(keys.OpensSettings("T"));
        Assert.False(keys.OpensSettings("Ctrl+T"));
        Assert.True(keys.TogglesLook("Ctrl+F9"));
        Assert.False(keys.TogglesLook("F9"));
        var rebound = new KeyBindings(new KeySettings().Bound("Settings", "F11").Bound("InterfaceLook", "alt+ctrl+L"));
        Assert.True(rebound.OpensSettings("F11"));
        Assert.False(rebound.OpensSettings("Alt+T"));
        Assert.True(rebound.TogglesLook("Ctrl+Alt+L"));
    }

    [Fact]
    public void ARebindingMovesTheCommandAndNoKeyIsHardCoded()
    {
        var keys = new KeyBindings(new KeySettings().Bound("Pause", "F12").Bound("YAxisToggle", "P").Bound("DialogWindow", "Keypad +"));
        Assert.Equal(WalkCommands.Pause, keys.PressedCommands("F12"));
        Assert.Equal(WalkCommands.None, keys.PressedCommands("P"));
        Assert.Equal(WalkCommands.YAxisHeld, keys.HeldCommands(k => k == "P"));
        Assert.Equal(WalkCommands.None, keys.HeldCommands(k => k == "Tab"));
        // the keypad's + was taken from the farther view by the dialog window
        Assert.Equal(WalkCommands.DialogWindow, keys.PressedCommands("Keypad +"));
        Assert.Equal(WalkCommands.None, keys.HeldCommands(k => k == "Keypad +"));
    }

    [Fact]
    public void AKeyTheHostDoesNotKnowIsLeftOut()
    {
        var keys = new KeyBindings(new KeySettings().Bound("Pause", "Nonesuch"), name => name == "Nonesuch" ? null : name);
        Assert.Equal(WalkCommands.None, keys.PressedCommands("Nonesuch"));
    }
}
