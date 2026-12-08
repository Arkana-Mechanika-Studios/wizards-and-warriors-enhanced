namespace WW.Runner.Menus;

/// <summary>
/// One setting the interface look sets: its name in <see cref="DisplaySettings.EnhancedLook"/>, the values it may take,
/// the original's value, and how it is read and set.
/// </summary>
/// <param name="Name">Its name (the settings file's name of the value: <c>uiScaling</c>).</param>
/// <param name="Choices">The values it may take.</param>
/// <param name="Original">The value that shows the original's look.</param>
/// <param name="Get">Its value in settings.</param>
/// <param name="Set">The settings with its value set.</param>
// new: a part of our own interface look switch; nothing of the original's
public sealed record LookPart(string Name, IReadOnlyList<string> Choices, string Original, Func<GameSettings, string> Get, Func<GameSettings, string, GameSettings> Set);

/// <summary>
/// The interface look: a small preset over the settings that draw the interface. <b>Original</b> sets each part (<see cref="Parts"/>) to the original's value;
/// <b>Enhanced</b> gives back the player's own choices of them, kept in <see cref="DisplaySettings.EnhancedLook"/> while the look is the original's; a part
/// changed by hand while the look is the original's makes it <b>Custom</b>. A new part (the HD interface text, for one) is a line of <see cref="Parts"/>: its row
/// calls <see cref="Settle"/> after a step, and the switch, the file and the validation take it with no other change.
/// </summary>
// new: the user's "a choice to switch back to the original easily" (2026-12-06); the settings menu's and the launcher's Display row, the Ctrl-F9 key
public static class InterfaceLooks
{
    /// <summary>The looks' names in the settings file.</summary>
    public const string Enhanced = "enhanced", Original = "original", Custom = "custom";

    /// <summary>The looks a settings file may say.</summary>
    public static IReadOnlyList<string> Looks { get; } = [Enhanced, Original, Custom];

    /// <summary>
    /// The settings the look sets, with the original's values: the interface scaled <c>sharp</c> (each of the original's pixels a flat block, filling the window;
    /// at a whole-number scale exactly the nearest pixel, as <c>integer</c>, which at 1280 x 720 would show the interface at 1x with wide borders), the town's
    /// screen 4:3, black beside a 4:3 screen, the text in the player's own glyphs smoothed (HD original; the raw pixels stay a choice of the text's row).
    /// </summary>
    public static IReadOnlyList<LookPart> Parts { get; } =
    [
        new("uiScaling", DisplaySettings.UiScalings, "sharp", s => s.Display.UiScaling, (s, v) => s with { Display = s.Display with { UiScaling = v } }),
        new("townView", DisplaySettings.TownViews, "original", s => s.Display.TownView, (s, v) => s with { Display = s.Display with { TownView = v } }),
        new("sideBands", DisplaySettings.SideBandFills, "black", s => s.Display.SideBands, (s, v) => s with { Display = s.Display with { SideBands = v } }),
        new("text", DisplaySettings.Texts, "hdOriginal", s => s.Display.Text, (s, v) => s with { Display = s.Display with { Text = v } }),
    ];

    /// <summary>Every part has the original's value.</summary>
    public static bool IsOriginal(GameSettings s) => Parts.All(p => p.Get(s) == p.Original);

    /// <summary>
    /// The look after a part was set: Enhanced stays Enhanced (the parts are the player's choices); Original or Custom reads Original when every part has the
    /// original's value, else Custom.
    /// </summary>
    public static GameSettings Settle(GameSettings s) => s.Display.InterfaceLook == Enhanced ? s : WithLook(s, IsOriginal(s) ? Original : Custom, s.Display.EnhancedLook);

    /// <summary>The original's look: the player's enhanced choices kept (when the look was Enhanced; Custom keeps the ones kept before), every part the original's.</summary>
    public static GameSettings ToOriginal(GameSettings s)
    {
        var kept = s.Display.InterfaceLook == Enhanced ? Parts.ToDictionary(p => p.Name, p => p.Get(s)) : s.Display.EnhancedLook;
        return WithLook(Parts.Aggregate(s, (a, p) => p.Set(a, p.Original)), Original, kept);
    }

    /// <summary>The player's enhanced choices back (a part without a kept choice takes its default); Enhanced stays as it is.</summary>
    public static GameSettings ToEnhanced(GameSettings s)
    {
        if (s.Display.InterfaceLook == Enhanced)
        {
            return s;
        }
        var defaults = new GameSettings();
        var kept = s.Display.EnhancedLook ?? new Dictionary<string, string>();
        return WithLook(Parts.Aggregate(s, (a, p) => p.Set(a, kept.TryGetValue(p.Name, out var v) && p.Choices.Contains(v) ? v : p.Get(defaults))), Enhanced,
            new Dictionary<string, string>());
    }

    /// <summary>The look's key: the original's look when it is not exactly that (Enhanced or Custom), else the player's enhanced choices.</summary>
    public static GameSettings Toggled(GameSettings s) => s.Display.InterfaceLook == Original ? ToEnhanced(s) : ToOriginal(s);

    /// <summary>The look row's step: Enhanced and Original swap; Custom goes to Enhanced up, to Original down.</summary>
    public static GameSettings Stepped(GameSettings s, int step) => s.Display.InterfaceLook switch
    {
        Original => ToEnhanced(s),
        Enhanced => ToOriginal(s),
        _ => step > 0 ? ToEnhanced(s) : ToOriginal(s),
    };

    /// <summary>A look's name as the rows show it.</summary>
    public static string Name(string look) => look switch
    {
        Original => "Original",
        Custom => "Custom (original, changed)",
        _ => "Enhanced",
    };

    /// <summary>The kept enhanced choices with only known parts and their values (the rest named in <paramref name="problems"/> and left out).</summary>
    internal static IReadOnlyDictionary<string, string> ValidatedChoices(IReadOnlyDictionary<string, string>? kept, List<string> problems)
    {
        var valid = new Dictionary<string, string>();
        foreach (var (name, value) in kept ?? new Dictionary<string, string>())
        {
            if (Parts.FirstOrDefault(p => p.Name == name) is { } part && part.Choices.Contains(value))
            {
                valid[name] = value;
            }
            else
            {
                problems.Add($"enhanced look '{name}': '{value}' is not known: left out");
            }
        }
        return valid;
    }

    private static GameSettings WithLook(GameSettings s, string look, IReadOnlyDictionary<string, string> kept) =>
        s with { Display = s.Display with { InterfaceLook = look, EnhancedLook = kept } };
}
