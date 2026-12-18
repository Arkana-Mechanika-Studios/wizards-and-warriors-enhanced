namespace WW.Core.Screens;

/// <summary>What the options bar's options open: the save screen, the yes/no question, the options screen, the end of the game in the world.</summary>
// orig: ExecSystemOption_ (d6spoke.c); its calls
public interface ISystemOptionSeams
{
    /// <summary>The save screen opens (the save mode); <paramref name="closed"/> gets what it gave back when it closes.</summary>
    // orig: SaveRestore_Display_ (sr_game.c) with the mode 0
    void SaveScreen(Action<int> closed);

    /// <summary>A yes/no question opens; <paramref name="answered"/> gets 1 for yes, 0 for no.</summary>
    // orig: YNReqSpoke_ (msgreq.c)
    void Ask(string question, Action<int> answered);

    /// <summary>The options screen (the host's own settings).</summary>
    // orig: ConFig_Display_ (config.c)
    void OptionsScreen();

    /// <summary>The game in the world ends: the main program goes on (<c>gGameState</c> 15).</summary>
    void LeaveGame();
}

/// <summary>
/// The options bar's options in the world: save (50) opens the save screen; quit (20) opens the same screen, and the game ends when it saved (or
/// chose a game), else after a yes to "Exit the game without saving?"; the options (52) are the host's.
/// </summary>
// orig: ExecSystemOption_ (d6spoke.c); as the original behaves. A network game's quit (gGameState 14) is not single play's
// tests: SaveLoadScreenTests, the replays
public static class SystemOptions
{
    /// <summary>The options' values.</summary>
    public const int Quit = 20, Save = 50, Options = 52;

    /// <summary>The option of a value is carried out; any other value does nothing.</summary>
    /// <param name="value">The option's value.</param>
    /// <param name="quitQuestion">"Exit The Game~Without Saving?" (string 5003).</param>
    /// <param name="seams">The screens it opens.</param>
    /// <param name="multiPlayer">A network game (<c>gMultiPlayer</c>): the save does nothing and the quit leaves the world for the player's town at once
    /// (<c>gGameState</c> 14), with no save screen and no question.</param>
    public static void Run(int value, string quitQuestion, ISystemOptionSeams seams, bool multiPlayer = false)
    {
        // orig: ExecSystemOption_ (d6spoke.c): case 50 returns when gMultiPlayer; case 20's network branch sets gGameState 14
        if (multiPlayer && value is Save or Quit)
        {
            if (value == Quit)
            {
                seams.LeaveGame();
            }
            return;
        }
        switch (value)
        {
            case Save:
                seams.SaveScreen(_ => { });
                break;
            case Options:
                seams.OptionsScreen();
                break;
            case Quit:
                seams.SaveScreen(result =>
                {
                    if (result == 0)
                    {
                        seams.LeaveGame();
                        return;
                    }
                    seams.Ask(quitQuestion, yes =>
                    {
                        if (yes != 0)
                        {
                            seams.LeaveGame();
                        }
                    });
                });
                break;
        }
    }
}
