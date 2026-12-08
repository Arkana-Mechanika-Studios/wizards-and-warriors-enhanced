using WW.Runner.Menus;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WW.Recording;

/// <summary>
/// The settings as JSON text: the settings file's coding, shared by the host that writes the file and by an input recording, which keeps the settings a walk
/// was made with (the recording holds no path of the player's: <see cref="WithoutPaths"/>).
/// </summary>
// new: the settings file's JSON options, moved here from the SDL host so the recording and its replay read the same text
public static class GameSettingsJson
{
    /// <summary>The coding of the settings file: indented, camel case, comments and trailing commas read.</summary>
    public static JsonSerializerOptions Options { get; } = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>The settings as the file's text.</summary>
    public static string ToJson(GameSettings settings) => JsonSerializer.Serialize(settings, Options);

    /// <summary>The settings of a text, validated, with the problems found.</summary>
    public static GameSettings FromJson(string text, out IReadOnlyList<string> problems) =>
        (JsonSerializer.Deserialize<GameSettings>(text, Options) ?? new GameSettings()).Validated(out problems);

    /// <summary>The settings with the folders' places taken out (a recording is passed on).</summary>
    public static GameSettings WithoutPaths(GameSettings settings) => settings with { Paths = new PathSettings() };
}
