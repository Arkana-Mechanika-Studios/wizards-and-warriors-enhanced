using WW.Core.Sound;
using WW.Core.Text;

namespace WW.Core.Screens;

/// <summary>The main menu's buttons, as its mouse fields' numbers: the bottom button is the first field.</summary>
// orig: Deep6Main_ (deep6.c); ProcessMouseIO_'s field 1 to 4 for MakeLOButt_'s buttons 0 to 3 (MainBuild_)
public enum FrontCommand
{
    /// <summary>Nothing.</summary>
    None = 0,
    /// <summary>QUIT THE GAME: the program ends (gGameState 99).</summary>
    Quit = 1,
    /// <summary>CREDITS: the credits' picture (gGameState 16).</summary>
    Credits = 2,
    /// <summary>PLAY INTRO: the intro movie again (gGameState 17).</summary>
    Intro = 3,
    /// <summary>START THE GAME: the town's hub (gGameState 2), after a fade out.</summary>
    Start = 4,
}

/// <summary>What the front end shows: the picture set of its frames.</summary>
// orig: InitStuff_, Deep6Main_, HandleCreditScreen_ (deep6.c); LOGO.BMP alone at start, LOGO.BMP with the buttons, CREDITS.BMP
public enum FrontPicture
{
    /// <summary>The logo alone, while the game loads at start.</summary>
    Logo = 0,
    /// <summary>The main menu: the logo and its four buttons.</summary>
    Menu = 1,
    /// <summary>The credits' picture.</summary>
    Credits = 2,
}

/// <summary>
/// The original's main menu: the logo with four buttons (START THE GAME, PLAY INTRO, CREDITS, QUIT THE GAME), centred at the bottom. A click plays the
/// click sound and shows the button down for 300 ms, then the choice is made (<see cref="Chosen"/>); the credits are a picture left by Escape, Return,
/// Space or a click. The menu reads no keys and changes nothing under the pointer.
/// </summary>
// orig: Deep6Main_, MainBuild_, HandleCreditScreen_, CreditScreenBuild_ (deep6.c)
// orig: BlinkLOButt_, DrawLOButt_ (menu.c); tests: MainMenuTests
// orig: MakeLOButt_, UpdateLOButt_ (menu.c): the four buttons made at their places and shown up or down
public sealed class MainMenu
{
    // spokestr[n] is string 5000 + n: 147 START THE GAME, 43 PLAY INTRO, 44 CREDITS, 39 QUIT THE GAME
    private const int StartText = 5147, IntroText = 5043, CreditsText = 5044, QuitText = 5039;
    // BlinkLOButt_: the button down for 300 ms of timeGetTime
    private const int BlinkMs = 300;
    // MainBuild_: x = 320 - the button's width / 2; the buttons' rows, the first field (QUIT) at the bottom
    private const int CentreX = 320;
    private static int[] Rows => [382, 352, 322, 292];
    // HandleCreditScreen_: GetAsyncKeyState(VK_ESCAPE), (VK_RETURN), (VK_SPACE) as typed codes
    private const byte Escape = 27, Return = 13, Space = 32;

    private readonly string[] _labels;
    private readonly ScreenSize _button;
    private readonly SoundCues? _sounds;
    private FrontCommand _blinking;
    private int _blinkMs;

    /// <summary>The menu over the string table, its buttons of <paramref name="button"/>'s size (<c>tpbutt00.bmp</c>: 206 x 24), its click on <paramref name="sounds"/>.</summary>
    public MainMenu(StringTable strings, ScreenSize button, SoundCues? sounds)
    {
        _labels = [strings.Text(QuitText), strings.Text(CreditsText), strings.Text(IntroText), strings.Text(StartText)];
        _button = button;
        _sounds = sounds;
    }

    /// <summary>The classic button's size: <c>tpbutt00.bmp</c>'s.</summary>
    public static ScreenSize ClassicButton { get; } = new(206, 24);

    /// <summary>What is shown: the menu or the credits.</summary>
    public FrontPicture Picture { get; private set; } = FrontPicture.Menu;

    /// <summary>The button chosen once its blink is over, None until then; the host carries it out and calls <see cref="Reopen"/> when the menu shows again.</summary>
    public FrontCommand Chosen { get; private set; }

    /// <summary>The menu shows again with nothing chosen (after the credits, the intro, a game).</summary>
    // orig: Deep6Main_ (deep6.c); gGameState back to 0 rebuilds the menu (MainBuild_)
    public void Reopen()
    {
        Chosen = FrontCommand.None;
        Picture = FrontPicture.Menu;
        _blinking = FrontCommand.None;
    }

    /// <summary>The credits are shown (the host's choice after <see cref="FrontCommand.Credits"/>).</summary>
    // orig: HandleCreditScreen_ (deep6.c)
    public void ShowCredits()
    {
        Chosen = FrontCommand.None;
        Picture = FrontPicture.Credits;
    }

    /// <summary>The elements of the screen shown: the four buttons (the one blinking down), or none for the credits (the picture only).</summary>
    // orig: MainBuild_ (deep6.c): MakeLOButt_(0, spokestr[39], x, 382) ... MakeLOButt_(3, spokestr[147], x, 292); CreditScreenBuild_: no field
    public ScreenLayout Layout
    {
        get
        {
            if (Picture == FrontPicture.Credits)
            {
                return ScreenLayout.Empty;
            }
            var x = CentreX - (_button.Width / 2);
            return new ScreenLayout([.. Rows.Select((y, i) => new ScreenElement(i + 1, i, ScreenArea.OfPicture(x, y, _button), ScreenElementKind.Button, _labels[i],
                _blinking == (FrontCommand)(i + 1)))]);
        }
    }

    /// <summary>One turn: a click on a button starts its blink; the blink's end makes the choice; on the credits a key or a click goes back to the menu.</summary>
    // orig: Deep6Main_ (deep6.c): Audio__WavePlay_(sfxHandle[23]), BlinkLOButt_, gGameState
    // orig: HandleCreditScreen_ (deep6.c); the escape, return and space keys or a click leave the credits
    public void Turn(ScreenPointer pointer, int elapsedMs, IReadOnlyList<byte> typed)
    {
        if (Picture == FrontPicture.Credits)
        {
            if (pointer.Clicked || typed.Any(k => k is Escape or Return or Space))
            {
                Reopen();
            }
            return;
        }
        if (_blinking != FrontCommand.None)
        {
            _blinkMs -= elapsedMs;
            if (_blinkMs <= 0)
            {
                Chosen = _blinking;
                _blinking = FrontCommand.None;
            }
            return;
        }
        if (Chosen == FrontCommand.None && pointer.Clicked && Layout.FieldAt(pointer.X, pointer.Y) is var field and > 0)
        {
            _sounds?.Play(InterfaceSounds.Click);
            _blinking = (FrontCommand)field;
            _blinkMs = BlinkMs;
        }
    }
}
