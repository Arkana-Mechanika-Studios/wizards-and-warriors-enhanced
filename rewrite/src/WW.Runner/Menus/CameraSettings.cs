namespace WW.Runner.Menus;

/// <summary>First-person by default, optional experimental and debug views.</summary>
// new: no original counterpart (the original has the party's view only)
public sealed record CameraSettings
{
    /// <summary>The views a window starts in.</summary>
    public static IReadOnlyList<string> Views { get; } = ["party", "overhead", "behind", "follow", "strategic"];

    /// <summary>The view the window starts in (<see cref="Views"/>).</summary>
    public string StartView { get; init; } = "party";

    /// <summary>
    /// Enable F8 for free flight, Shift+F9 for overhead and F10 for the rear debug view.
    /// F7, F9, F11 and F12 work independently of this setting.
    /// </summary>
    public bool DebugViews { get; init; }

    /// <summary>
    /// A click in a tactical view (the debug camera's overhead or behind view) picks what is under the cursor in that view (a registered difference); off, it
    /// picks as the party's view has it. A part of the debug camera, so hidden from the settings pages with it.
    /// </summary>
    public bool TacticalPick { get; init; } = true;

    internal CameraSettings Validated(List<string> problems) => this with { StartView = GameSettings.OneOf(StartView, Views, "party", "camera start view", problems) };
}
