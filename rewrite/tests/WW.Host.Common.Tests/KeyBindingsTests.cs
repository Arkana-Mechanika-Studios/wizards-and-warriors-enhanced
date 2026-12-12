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

    /// <summary>
    /// The attack key is F by default, a pressed command; the player rebinds it (another action's key taken from that action) or clears it, and a saved map
    /// from before the key takes F unless another action of that map has it.
    /// </summary>
    [Fact]
    public void TheAttackKeyIsFAndThePlayerRebindsOrClearsIt()
    {
        Assert.Equal(WalkCommands.Attack, KeyBindings.Default.PressedCommands("F"));
        var rebound = new KeyBindings(new KeySettings().Bound("Attack", "Space"));
        Assert.Equal(WalkCommands.Attack, rebound.PressedCommands("Space"));
        Assert.Equal(WalkCommands.None, rebound.PressedCommands("F"));
        Assert.False(rebound.Passes("Space"));
        var cleared = new KeyBindings(new KeySettings { Map = new Dictionary<string, IReadOnlyList<string>>(KeySettings.Defaults) { ["Attack"] = [] } });
        Assert.Equal(WalkCommands.None, cleared.PressedCommands("F"));
        var older = new KeySettings { Map = KeySettings.Defaults.Where(a => a.Key != "Attack").ToDictionary(a => a.Key, a => a.Value) };
        Assert.Equal(["F"], new GameSettings { Keys = older }.Validated(out _).Keys.KeysOf("Attack"));
        var fTaken = new KeySettings { Map = KeySettings.Defaults.Where(a => a.Key != "Attack").ToDictionary(a => a.Key, a => a.Key == "Pause" ? (IReadOnlyList<string>)["F"] : a.Value) };
        var valid = new GameSettings { Keys = fTaken }.Validated(out var problems);
        Assert.Empty(valid.Keys.KeysOf("Attack"));
        Assert.Contains(problems, p => p.Contains("'Attack'", StringComparison.Ordinal));
    }

    [Fact]
    public void AKeyTheHostDoesNotKnowIsLeftOut()
    {
        var keys = new KeyBindings(new KeySettings().Bound("Pause", "Nonesuch"), name => name == "Nonesuch" ? null : name);
        Assert.Equal(WalkCommands.None, keys.PressedCommands("Nonesuch"));
    }
}
