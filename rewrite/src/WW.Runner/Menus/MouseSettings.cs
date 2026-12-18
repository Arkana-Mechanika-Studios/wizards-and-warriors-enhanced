using WW.Core.PartyMovement;

namespace WW.Runner.Menus;

/// <summary>
/// The mouse: the look's button, the axes and the dead zone are the original's options (<see cref="MouseOptions"/>); the sensitivity and the inversion are ours, on
/// the host's mouse motion where the original scales it.
/// </summary>
// orig: _gMouseConfigType (mouse.c), _g_mouse_X_axis, _g_mouse_Y_axis (config.c)
// orig: KeyboardOptions_Update_ (config.c); sets the axes
public sealed record MouseSettings
{
    /// <summary>The look's button choices (<c>gMouseConfigType</c>): 0 the left looks and the right looks and walks, 1 and 2 the right looks.</summary>
    public const int LookButtons = 3;

    /// <summary>The dead zones: the original code's 4, the GOG edition's 0 (its patch removes it).</summary>
    public static IReadOnlyList<int> DeadZones { get; } = [0, 4];

    /// <summary>Which buttons look (<c>gMouseConfigType</c>, 0 to 2).</summary>
    public int LookButton { get; init; }

    /// <summary>The up-down motion's dead zone: 0 (GOG, the user's game) or 4 (the original code).</summary>
    public int DeadZone { get; init; }

    /// <summary>The sideways motion steps sideways instead of turning (<c>g_mouse_X_axis</c>).</summary>
    public bool SidewaysSteps { get; init; }

    /// <summary>The up-down motion walks instead of tilting the view (<c>g_mouse_Y_axis</c>).</summary>
    public bool UpDownWalks { get; init; }

    /// <summary>
    /// Our factor on the host's mouse motion (the original has none), 0.25 to 3: the look's turn, step and steady-mode scales are multiplied by it
    /// (<c>MouseLook.Look</c>), in every host (the SDL host's GPU and software drawing alike); 1 is the original's. A scripted run keeps 1
    /// (<see cref="GameSettings.ForScriptedRun"/>).
    /// </summary>
    public float Sensitivity { get; init; } = 1f;

    /// <summary>Our inversion of the up-down motion (the original has none): its sign turned before the dead zone. A scripted run keeps it off.</summary>
    public bool InvertUpDown { get; init; }

    /// <summary>
    /// The original's filter of the motion (rounded, averaged with the last motions, small turns dropped, once a frame), in place of the direct look every game
    /// plays with (<see cref="MouseOptions.Direct"/>): a scripted run's, whose motion was made for it (<see cref="GameSettings.ForScriptedRun"/>). Not a
    /// setting: never in the settings file.
    /// </summary>
    internal bool OriginalFilter { get; init; }

    /// <summary>The original's mouse options these choose (the smoothing, the steady mode and the left button while looking stay the original's), the look direct.</summary>
    public MouseOptions Options() => new(TurnsWithX: SidewaysSteps ? 1 : 0, TurnsWithY: UpDownWalks ? 1 : 0, ButtonUse: LookButton, DeadZone: DeadZone,
        Sensitivity: Sensitivity, InvertUpDown: InvertUpDown, Direct: !OriginalFilter);

    internal MouseSettings Validated(List<string> problems) => this with
    {
        LookButton = GameSettings.Within(LookButton, 0, LookButtons - 1, 0, "mouse look button", problems),
        DeadZone = DeadZones.Contains(DeadZone) ? DeadZone : GameSettings.Replaced(problems, $"mouse dead zone {DeadZone} is not 0 or 4: 0 is used", 0),
        Sensitivity = Sensitivity is >= SettingRows.LeastSensitivity and <= SettingRows.MostSensitivity ? Sensitivity
            : GameSettings.Replaced(problems, $"mouse sensitivity {Sensitivity} is not in 0.25 to 3: 1 is used", 1f),
    };
}
