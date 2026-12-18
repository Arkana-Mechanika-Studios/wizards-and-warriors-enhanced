using WW.Host.Common.Ui;
using WW.HostApi;
using WW.Runner.Flow;
using WW.Runner.Menus;

namespace WW.Host.Common;

// The host's front end: the original's start (the logo, the intro once), its main menu and credits, and the scripted clicks that drive them in checks.
// orig: PlayDeep6_, HandleIntro_, Deep6Main_ (deep6.c)
internal sealed partial class MenuHost
{
    private readonly FrontScreen? _front;                     // the original's front end; null with --plain-menus or without a game
    private readonly string _introOff;                        // our INTROOFF.DAT: the intro has been shown once
    private uint _logoMs;                                     // the logo's time left at start
    private readonly Queue<(int X, int Y, bool Click)> _scriptedClicks;   // --menu-clicks
    private int _scriptTurns;
    private const int ClickEveryTurns = 40;                   // a scripted click every 40 turns (about a second: a button's blink is 300 ms)

    // --menu-clicks X,Y;@X,Y;...: the clicks in order; "@" a pointer that rests there from then on (a hover), without a click
    private static Queue<(int X, int Y, bool Click)> ParseClicks(string? script) => new((script ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries)
        .Select(c => (Click: !c.StartsWith('@'), Xy: c.TrimStart('@').Split(',')))
        .Select(c => (int.Parse(c.Xy[0], System.Globalization.CultureInfo.InvariantCulture), int.Parse(c.Xy[1], System.Globalization.CultureInfo.InvariantCulture), c.Click)));

    // the pointer of a turn of the front end, the town, the load screen or the options book: the window's, or the script's (--menu-clicks: on the 640 x 480
    // screen, an entry every ClickEveryTurns turns; a check of the screens without a person)
    private (short X, short Y, PointerButtons Buttons) PointerTurn(IWalkDrawing drawing)
    {
        if (_playthrough is not null)
        {
            return PlaythroughPointer();
        }
        var at = _scriptedAt ?? Pointer(drawing);
        var buttons = _window.TakePointer() | _window.TakeWheelButtons();
        if (_scriptedClicks.Count > 0 && ++_scriptTurns % ClickEveryTurns == 0)
        {
            var (x, y, click) = _scriptedClicks.Dequeue();
            Console.WriteLine($"menu: a scripted {(click ? "click" : "rest")} at {x},{y}");
            _scriptedAt = (x, y);
            return ((short)x, (short)y, click ? PointerButtons.LeftPressed | PointerButtons.LeftHeld : PointerButtons.None);
        }
        return ((short)at.X, (short)at.Y, buttons);
    }

    private (int X, int Y)? _scriptedAt;

    // the cursor a drawing shows and hovers with, in window pixels: the mouse's, or the scripted pointer's (the placement's affine map inverted from two points
    // about the window's middle), so that a scripted check sees the hover texts a player's pointer gives
    private (int X, int Y) CursorOf(IWalkDrawing drawing)
    {
        if (_scriptedAt is not { } at)
        {
            return _window.MousePixel;
        }
        var (w, h) = _window.Pixels;
        const int Step = 64;
        var a = drawing.ToScreen(w / 2, h / 2, _window.Pixels);
        var b = drawing.ToScreen((w / 2) + Step, (h / 2) + Step, _window.Pixels);
        return ((w / 2) + ((at.X - a.X) * Step / Math.Max(1, b.X - a.X)), (h / 2) + ((at.Y - a.Y) * Step / Math.Max(1, b.Y - a.Y)));
    }

    // orig: HandleIntro_ (deep6.c); the file whose presence means the intro was shown (ours beside the settings, not in the game's folder)
    private const string IntroOffName = "INTROOFF.DAT";
    // the logo alone at start: the original held it about 3.5 s while InitStuff_ loaded (measured on the port of the original); ours as long
    private const uint LogoMs = 3500;

    // the main menu again: the original's (its picture and buttons) or our plain list
    // orig: PlayDeep6_ (deep6.c); gGameState 0 runs Deep6Main_ again
    private void BackToMenu()
    {
        if (_front is { } front)
        {
            front.Reopen();
            Console.WriteLine("front: the main menu");
            Enter(Mode.Front);
            return;
        }
        _list = MainList();
        Enter(Mode.MainMenu);
    }

    // the logo alone while the game starts (the original's InitStuff_), then the intro the first time, else the main menu
    // orig: PlayDeep6_ (deep6.c): InitStuff_; HandleIntro_(1); gGameState 0
    private void LogoTurn()
    {
        if (MenuAsked())
        {
            OpenSettings();                                     // new: the settings over the logo; its time waits
            return;
        }
        var ms = _turnClock.Next();
        Show(_menuDrawing, _front!.Logo(), "logo", _window.MousePixel);
        _logoMs -= Math.Min(_logoMs, ms);
        if (_logoMs > 0)
        {
            Rest();
            return;
        }
        if (File.Exists(_introOff))
        {
            // orig: HandleIntro_ (deep6.c); StartCDMusic_ at its end, the intro played or not
            _music.Start();
            BackToMenu();
            return;
        }
        WriteIntroOff();
        PlayIntro();
    }

    // orig: HandleIntro_ (deep6.c); INTROOFF.DAT made the first time, so that the intro plays once at start
    private void WriteIntroOff()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_introOff)!);
            File.WriteAllBytes(_introOff, []);
        }
        catch (IOException e)
        {
            Console.WriteLine($"intro: {_introOff} not written ({e.Message})");
        }
    }

    // one turn of the original's main menu or the credits; its choice: the village's hub, the intro, the end
    // orig: Deep6Main_, HandleCreditScreen_ (deep6.c)
    private void FrontTurn()
    {
        var front = _front!;
        if (MenuAsked() && !front.TakesEscape && _menuDrawing.Skin is not { FadingOut: true })
        {
            OpenSettings();                                     // new: the main menu reads no key; the credits keep Escape
            return;
        }
        var ms = _turnClock.Next();
        if (_menuDrawing.Skin is { FadingOut: true } fading)
        {
            FadeOutTurn(fading);
            return;
        }
        var pointer = PointerTurn(_menuDrawing);
        _lastFront = front.Turn(pointer.X, pointer.Y, pointer.Buttons, ms, TypedTurn());
        _lastScreen = _lastFront;
        Show(_menuDrawing, _lastFront, "front end", CursorOf(_menuDrawing));
        if (front.Choice != FrontChoice.None)
        {
            Console.WriteLine($"front: {front.Choice}");
        }
        switch (front.Choice)
        {
            case FrontChoice.Start when _menuDrawing.Skin is { Effects: true } skin:
                // orig: Deep6Main_ (deep6.c): FadeOut_(gCanvas) and gFadeInFlag after START THE GAME's blink
                skin.FadeOut();
                Rest();
                break;
            case FrontChoice.Start:
                BeginNewGame(atHub: true);
                break;
            case FrontChoice.Intro:
                PlayIntro();
                break;
            case FrontChoice.Multiplayer:
                OpenMultiplayer();
                break;
            case FrontChoice.Quit:
                Enter(Mode.Done);
                break;
            default:
                Rest();
                break;
        }
    }

    // the main menu's last picture, painted again while it fades to black; the frame stays valid as the front end takes no turn meanwhile
    private ScreenFrame _lastFront;

    // a step of the main menu's fade to black; after the last, the village's hub, which fades in from black (TownBuild_'s FadeIn_ while gFadeInFlag is set)
    // orig: Deep6Main_ (deep6.c); TownBuild_ (townhub.c)
    private void FadeOutTurn(SkinPainter fading)
    {
        Show(_menuDrawing, _lastFront, "front end (fading)", CursorOf(_menuDrawing));
        if (fading.FadingOut)
        {
            Rest();
            return;
        }
        fading.FadeInNext();
        BeginNewGame(atHub: true);
    }

    // --menu-keys FRAME:KEY,KEY;FRAME:...: at that frame of a walk the in-game menu opens and the keys (up, down, left, right, enter, back) are pressed in it, one a
    // turn, and in the menus after it; "start:KEY,..." presses keys in the main menu at start; "tTURN:KEY,..." at that turn of the host's loop, on any screen.
    // The keys "settings", "look" and "menu" are the settings key, the look key and the menu key (a frame whose keys begin with one of them opens no menu itself).
    // A scripted check of the menus without a person (dummy video)
    private Dictionary<uint, string[]> ParseMenuScript(string? script)
    {
        var parsed = new Dictionary<uint, string[]>();
        foreach (var part in (script ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var (at, names) = (part.Split(':')[0], part.Split(':').ElementAtOrDefault(1) ?? "");
            string[] keys = [.. names.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(k => k.Trim().ToLowerInvariant())];
            foreach (var key in keys.Where(k => !HostToken(k)))
            {
                _ = Enum.Parse<MenuKey>(key, ignoreCase: true);     // an unknown key fails at start, not in the middle of the run
            }
            if (at == "start")
            {
                Array.ForEach([.. keys.Select(k => Enum.Parse<MenuKey>(k, ignoreCase: true))], _scriptedKeys.Enqueue);
                continue;
            }
            if (at.StartsWith('t'))
            {
                _scriptedTurns[long.Parse(at[1..], System.Globalization.CultureInfo.InvariantCulture)] = keys;
                continue;
            }
            parsed[uint.Parse(at, System.Globalization.CultureInfo.InvariantCulture)] = keys;
        }
        return parsed;
    }

    // the main menu as things stand: a save to continue, a starting save, a game folder
    private ListMenu MainList()
    {
        var hasGame = Directory.Exists(_settings.Paths.GameFolder);
        var menu = ListMenu.Main(canContinue: hasGame && _flow.Folder.Newest() is not null,
            canStartNew: hasGame, canLoad: hasGame, _texts, multiplayer: hasGame && _multiplayerMenu ? MultiplayerWords().Game(Core.Screens.MainMenu.MultiplayerText) : null);
        menu.Notice = hasGame ? "" : _texts["menus.notice.noGameFolder"];
        return menu;
    }
}
