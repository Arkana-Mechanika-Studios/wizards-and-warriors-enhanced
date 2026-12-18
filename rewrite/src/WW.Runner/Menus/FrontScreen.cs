using WW.Content.Text;
using WW.Core.Screens;
using WW.Core.Sound;
using WW.Core.Text;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Screens;

namespace WW.Runner.Menus;

/// <summary>What the host must do after the main menu: the main program's next game state.</summary>
// orig: PlayDeep6_ (deep6.c); gGameState after Deep6Main_: 2 the town, 17 the intro, 99 the end (16, the credits, stays in the front end)
public enum FrontChoice
{
    /// <summary>Nothing yet: the menu or the credits are shown.</summary>
    None,
    /// <summary>START THE GAME: the village's hub.</summary>
    Start,
    /// <summary>PLAY INTRO: the intro movie, then the menu again.</summary>
    Intro,
    /// <summary>QUIT THE GAME: the program ends.</summary>
    Quit,
    /// <summary>MULTI-PLAYER CONNECT: the multiplayer's setup wizard.</summary>
    Multiplayer,
}

/// <summary>
/// The front end as the host drives it: the logo at start, the main menu and the credits (<see cref="MainMenu"/>) as frames of <see cref="ScreenKind.Front"/>,
/// the menu's click sound. The credits stay inside it; the start, the intro and the end are the host's (<see cref="Choice"/>).
/// </summary>
// orig: PlayDeep6_, Deep6Main_, HandleCreditScreen_ (deep6.c); the loop of game states 0 and 16
public sealed class FrontScreen
{
    private readonly MainMenu _menu;
    private readonly SoundCues _sounds = new();
    private readonly SoundFrameBuffer _soundFrame = new();
    private readonly ScreenFrameBuffer _frame = new();

    private FrontScreen(StringTable strings, bool multiplayer) => _menu = new MainMenu(strings, MainMenu.ClassicButton, _sounds, multiplayer);

    /// <summary>
    /// The front end over the game's string table, or null when the folder has none (no game); with <paramref name="multiplayer"/> the menu has MULTI-PLAYER
    /// CONNECT (the program's; the scripted playthrough's menu has the original's four).
    /// </summary>
    public static FrontScreen? Open(IGameFiles files, bool multiplayer = false) =>
        files.Exists(TextReaders.StringFile) ? new FrontScreen(TextReaders.ReadStrings(files.Read(TextReaders.StringFile)), multiplayer) : null;

    /// <summary>What the host must do now; None while the menu or the credits are shown.</summary>
    public FrontChoice Choice => _menu.Chosen switch
    {
        FrontCommand.Start => FrontChoice.Start,
        FrontCommand.Intro => FrontChoice.Intro,
        FrontCommand.Quit => FrontChoice.Quit,
        FrontCommand.Multiplayer => FrontChoice.Multiplayer,
        _ => FrontChoice.None,
    };

    /// <summary>The screen shown reads Escape: the credits (Escape, Return, Space or a click leave them); the main menu reads no key.</summary>
    // orig: HandleCreditScreen_ (deep6.c); GetAsyncKeyState(VK_ESCAPE); Deep6Main_ reads no key
    public bool TakesEscape => _menu.Picture == FrontPicture.Credits;

    /// <summary>The menu shows again (after the intro or a game).</summary>
    public void Reopen() => _menu.Reopen();

    /// <summary>The logo alone, as at start while the game loads.</summary>
    // orig: InitStuff_ (deep6.c); LOGO.BMP on the screen before the intro (the first presents of the capture)
    public ScreenFrame Logo() => _frame.Frame(ScreenKind.Front, (int)FrontPicture.Logo, 0, []);

    /// <summary>One turn: the cursor (640 x 480), the buttons and the keys typed; the frame to draw.</summary>
    public ScreenFrame Turn(short x, short y, PointerButtons buttons, uint ms, TypedKeys typed)
    {
        _menu.Turn(new ScreenPointer(x, y, (ScreenButtons)(byte)buttons), (int)ms, typed.ToArray());
        if (_menu.Chosen == FrontCommand.Credits)
        {
            _menu.ShowCredits();
        }
        return _frame.Frame(ScreenKind.Front, (int)_menu.Picture, 0, _menu.Layout.Elements);
    }

    /// <summary>The sound requests since the last call (the menu's click).</summary>
    public SoundFrame TakeSounds() => _soundFrame.Frame(_sounds.Take());
}
