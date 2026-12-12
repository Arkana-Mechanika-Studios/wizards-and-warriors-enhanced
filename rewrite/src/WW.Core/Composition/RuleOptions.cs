using WW.Core.PartyMovement;

namespace WW.Core.Composition;

/// <summary>
/// The original's options that rules read, as the globals its options screen sets. The host's settings choose them; the
/// rules read the same variables with the same values as the original's. The help cursors, which the walk does not read (the pointer's shape is the host's), are
/// kept by the host's settings and listed there.
/// </summary>
/// <param name="SpawnFrequency">How often random encounters come (<c>gMonsterSpawnFreq</c>, 0 to 2).</param>
/// <param name="Difficulty">The creatures' difficulty (<c>gMonsterDifficulty</c>, 0 easy, 1 normal, 2 hard).</param>
/// <param name="SafeMode">Area spells spare the party above 2 (<c>gSafeMode</c>, 0 to 3).</param>
/// <param name="ViewDistance">The view distance in tiles (<c>gViewDist</c>, 8 to 16): the creatures beyond it and the sky read it.</param>
/// <param name="PhaseClock">The fight speed's phase clock (<c>g_CFGPhaseClock</c>, 100 to 1,000): the fight's real time.</param>
/// <param name="Mouse">The mouse's options (the look's button, the axes, the dead zone).</param>
// orig: _gMonsterSpawnFreq, _gMonsterDifficulty, _gSafeMode (d6glob.c), _gViewDist
// orig: _g_CFGPhaseClock (config.c)
public sealed record RuleOptions(int SpawnFrequency, int Difficulty, int SafeMode, int ViewDistance, int PhaseClock, MouseOptions Mouse)
{
    /// <summary>The move arrows and the view's tilt slider are shown beside the view (<c>gMoveArrowFlag</c>).</summary>
    // orig: _gMoveArrowFlag (d6glob.c); GameOptions_Update_ (config.c) sets it from v[4]
    public bool MoveArrows { get; init; }

    /// <summary>Each level starts in time-phase (the original's single play); false: in real time. A host's setting; replays set no options.</summary>
    // new: planned.md, "Time-phase by default" (user, 2026-12-10)
    public bool StartInTimePhase { get; init; }

    /// <summary>
    /// The view distance slider's value (0 to 100) these options came from, or as the options book shows <see cref="ViewDistance"/> when it opens: a value
    /// the book left unmoved keeps the distance the keys set (the book sets the distance only when its slider moved).
    /// </summary>
    // orig: GraphicsOptions_Query_ (config.c): s_curGraphics.dist = (int)(((gViewDist - 8) * 0.125) * 100.0); GraphicsOptions_Update_
    // sets gViewDist only when gConSlider[6].val differs from the queried s_lastGraphics.dist
    public int ViewSlider { get; init; } = -1;

    /// <summary>The view distance slider's value the options book shows for a distance in tiles.</summary>
    // orig: GraphicsOptions_Query_ (config.c)
    public static int SliderOf(int tiles) => (int)((tiles - NearestView) * SliderStep * SliderMost);

    /// <summary>The safe mode's choices on the options screen: the global is 3 less the choice.</summary>
    public const int SafeModeChoices = 4;

    /// <summary>The view distance slider's range (0 to 100) and the distances it gives (8 to 16 tiles).</summary>
    public const int SliderMost = 100, NearestView = 8, FarthestView = 16;

    /// <summary>The fight speed slider's range (0 to 10) and the phase clocks it gives (100 to 1,000).</summary>
    public const int SpeedMost = 10, SlowestPhase = 100, FastestPhase = 1000;

    private const double Percent = 0.01, SpeedStep = 0.1, PhaseSpan = 900.0, SliderStep = 0.125;

    /// <summary>The safe mode an options screen's choice (0 to 3) sets.</summary>
    // orig: GameOptions_Update_ (config.c); gSafeMode = 3 - s_curGame.v[3]
    public static int SafeModeOf(int choice) => SafeModeChoices - 1 - choice;

    /// <summary>The view distance the slider's value (0 to 100) sets, 8 to 16 tiles.</summary>
    // orig: GraphicsOptions_Update_ (config.c); dist = (int)(v * 0.01 * 8.0) + 8, held to 8 .. 16
    public static int ViewDistanceOf(int slider)
    {
        var tiles = (int)(slider * Percent * NearestView) + NearestView;
        return tiles < NearestView ? NearestView : tiles > FarthestView ? FarthestView : tiles;
    }

    /// <summary>The phase clock the fight speed slider's value (0 to 10) sets, 100 to 1,000 (<c>g_CFGPhaseClock</c>; the game time's multiplier is its square).</summary>
    // orig: GameOptions_Update_ (config.c); phase = (int)(v[7] * 0.1 * 900.0) + 100, held to 100 .. 1000
    public static int PhaseClockOf(int slider)
    {
        var phase = (int)(slider * SpeedStep * PhaseSpan) + SlowestPhase;
        return phase < SlowestPhase ? SlowestPhase : phase > FastestPhase ? FastestPhase : phase;
    }
}
