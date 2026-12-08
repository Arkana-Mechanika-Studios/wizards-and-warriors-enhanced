namespace WW.Core.Screens;

/// <summary>
/// The values the options book shows and changes, as the original keeps them: the sound set (five volumes 0 to 100), the graphics set (ten values), the game
/// set (eight values), the mouse's two axes (0 look, 1 move) and each key action's keys (by key name, the newest first, at most two). The settings file
/// that holds them is the host's; this is the book's working copy.
/// </summary>
// orig: _s_curSound, _s_curGraphics, _s_curGame (config.c), g_mouse_X_axis, g_mouse_Y_axis, gKeyList (config.c); SOUNDOPTS, GFXOPTS, GAMEOPTS
public sealed class OptionSets
{
    /// <summary>The number of key actions of the key list (<c>gKeyList</c>).</summary>
    public const int KeyActions = 35;

    /// <summary>The graphics set's places: the preset level, the view size, the driver, the mip maps, the lighting (software cache), the mip detail, the
    /// polygon detail (model mip), the texture detail, the gamma, the view distance.</summary>
    public const int Level = 0, View = 1, Driver = 2, MipMaps = 3, Lighting = 4, MipDetail = 5, PolygonDetail = 6, TextureDetail = 7, Gamma = 8, Distance = 9;

    /// <summary>The game set's places: the preset, the encounters, the difficulty, the safe mode, the move arrows, the help cursors, (unused), the game speed.</summary>
    public const int Preset = 0, Spawn = 1, Difficulty = 2, SafeMode = 3, MoveArrows = 4, HelpCursors = 5, GameSpeed = 7;

    /// <summary>The sound set: master, music, speech, sound effects, ambient (0 to 100).</summary>
    public int[] Sound { get; init; } = [.. SoundDefaults];

    /// <summary>The graphics set (<see cref="Level"/> ... <see cref="Distance"/>).</summary>
    public int[] Graphics { get; init; } = [.. GraphicsDefaults[1]];

    /// <summary>The game set (<see cref="Preset"/> ... <see cref="GameSpeed"/>).</summary>
    public int[] Game { get; init; } = [.. GameDefaults[1]];

    /// <summary>The mouse's sideways and up-down axes: 0 look, 1 move.</summary>
    public int[] MouseAxes { get; init; } = [0, 0];

    /// <summary>Each key action's keys by name, the newest first (empty: none).</summary>
    public List<string>[] Keys { get; init; } = [.. Enumerable.Range(0, KeyActions).Select(_ => new List<string>())];

    /// <summary>A copy (the book changes its own).</summary>
    public OptionSets Copy() => new()
    {
        Sound = [.. Sound], Graphics = [.. Graphics], Game = [.. Game], MouseAxes = [.. MouseAxes], Keys = [.. Keys.Select(k => new List<string>(k))],
    };

    /// <summary>The sound set's defaults: master 100, music 75, the rest 100.</summary>
    // orig: _s_defSound (config.c)
    public static IReadOnlyList<int> SoundDefaults { get; } = [100, 75, 100, 100, 100];

    /// <summary>The graphics set's Low, Medium and High defaults.</summary>
    // orig: _s_defGraphicsLow, _s_defGraphicsMedium, _s_defGraphicsHigh (config.c); read from the EXE's data
    public static IReadOnlyList<IReadOnlyList<int>> GraphicsDefaults { get; } =
    [
        [0, 0, 0, 1, 0, 0, 1, 0, 0, 25],
        [1, 1, 0, 1, 0, 1, 2, 1, 0, 50],
        [2, 1, 0, 1, 1, 2, 3, 2, 0, 100],
    ];

    /// <summary>The game set's Easy, Normal and Hard defaults.</summary>
    // orig: _s_defGameLow, _s_defGameMedium, _s_defGameHigh (config.c); read from the EXE's data
    public static IReadOnlyList<IReadOnlyList<int>> GameDefaults { get; } =
    [
        [0, 0, 0, 0, 1, 1, 150, 0],
        [1, 1, 1, 2, 0, 1, 150, 0],
        [2, 2, 2, 2, 0, 1, 150, 0],
    ];

    /// <summary>The graphics set's defaults of a level with a driver kept: without a 3D driver the High set's mip detail is Medium and the Medium set's texture
    /// detail High.</summary>
    // orig: GraphicsOptions_SetDefaults_ (config.c)
    public void SetGraphicsDefaults(int level, int driver)
    {
        var set = GraphicsDefaults[ClassicOptionsBook.Within(level, 0, 2)].ToArray();
        set[Driver] = driver;
        if (driver == 0 && level == 2)
        {
            set[MipDetail] = 1;
        }
        if (driver == 0 && level == 1)
        {
            set[TextureDetail] = 2;
        }
        set.CopyTo(Graphics, 0);
    }

    /// <summary>The game set's defaults of a level (every game option, the player's choices too).</summary>
    // orig: GameOptions_SetDefaults_ (config.c)
    public void SetGameDefaults(int level) => GameDefaults[ClassicOptionsBook.Within(level, 0, 2)].ToArray().CopyTo(Game, 0);
}
