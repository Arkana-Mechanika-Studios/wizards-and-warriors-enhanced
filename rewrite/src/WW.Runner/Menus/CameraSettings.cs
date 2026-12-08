namespace WW.Runner.Menus;

/// <summary>The debug camera and the tactical pick: our own platform's.</summary>
// new: no original counterpart (the original has the party's view only)
public sealed record CameraSettings
{
    /// <summary>The views a window starts in.</summary>
    public static IReadOnlyList<string> Views { get; } = ["party", "overhead", "behind"];

    /// <summary>The view the window starts in (<see cref="Views"/>).</summary>
    public string StartView { get; init; } = "party";

    /// <summary>
    /// The debug camera's keys (F8 free, F9 overhead, F10 behind, F7 back) work. Off by default (release 0.9.0: a tool for testing, set in the settings file or
    /// with <c>--debug-views on</c>); off, the keys do nothing in play.
    /// </summary>
    public bool DebugViews { get; init; }

    /// <summary>
    /// A click in a tactical view (the debug camera's overhead or behind view) picks what is under the cursor in that view (a registered difference); off, it
    /// picks as the party's view has it. A part of the debug camera, so hidden from the settings pages with it.
    /// </summary>
    public bool TacticalPick { get; init; } = true;

    internal CameraSettings Validated(List<string> problems) => this with { StartView = GameSettings.OneOf(StartView, Views, "party", "camera start view", problems) };
}
