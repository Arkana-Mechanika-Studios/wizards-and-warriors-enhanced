using WW.Runner.Menus;

namespace WW.Host.Common;

// The host's options book: the original's (ConFig_Display_) over our settings, opened by the town hub's and the world's options balls. The game plays no frame
// while it is open (the original's world stands still behind it); when it closes the settings are applied and written.
// orig: ConFig_Display_ (config.c); ExecSystemOption_ (d6spoke.c) and the hub's options ball open it
internal sealed partial class MenuHost
{
    private OptionsScreen? _options;
    private Mode _optionsFrom;
    private (int Page, int KeyScreen) _optionsPlace = (2, 0);    // the book reopens where it was (gCurFDrop, gKeyCurScreen: the game page first)

    // the options ball's request of the hub (a new game's town) or of the walk: the book opens over it; reset adventures only in the town
    private bool OpenOptionsIfAsked()
    {
        var asked = _mode == Mode.NewGame ? _flow.NewGame?.Hub?.OptionsAsked == true : _session?.Game.OptionsAsked == true;
        if (!asked || _front is null)
        {
            return false;
        }
        _settings = _settings.AsPlayed(_session?.Game);          // the book shows the view distance and the y-axis as the keys left them
        _options = new OptionsScreen(_settings, GameFiles, _optionsPlace.Page, _optionsPlace.KeyScreen, canReset: _mode == Mode.NewGame, _texts, PackBookWidth());
        _optionsFrom = _mode;
        Console.WriteLine("options: the book opens");
        Enter(Mode.Options);
        return true;
    }

    // one turn of the book: the pointer, the key a key box waits for; closed, the settings applied and the game it came from goes on
    private void OptionsTurn()
    {
        var ms = _turnClock.Next();
        var book = _options!;
        var drawing = _session?.Drawing ?? _menuDrawing;
        var pointer = PointerTurn(drawing);
        var key = book.WaitsForKey && _window.TakeKeyName() is { } named ? KeySettings.Bare(named) : null;    // the book's actions take no chord
        Show(drawing, book.Turn(pointer.X, pointer.Y, pointer.Buttons, ms, key), "options book", CursorOf(drawing));
        if (book.TakeReset() && _flow.NewGame is { } game)
        {
            game.Town.ResetAdventures();                // the book allows it in the town only (canReset)
            Console.WriteLine("options: the adventures are reset");
        }
        if (!book.Closed)
        {
            Rest();
            return;
        }
        _optionsPlace = book.Place;
        _options = null;
        var before = _settings;
        var after = book.Settings;
        Apply(after, [.. RestartChanges(before, after)]);
        if (_optionsFrom == Mode.NewGame)
        {
            if (_flow.NewGame?.Hub is { } hub)
            {
                hub.OptionsAsked = false;
            }
            Enter(Mode.NewGame);
            return;
        }
        _recorder.Note("options-closed");
        _session?.Game.OptionsClosed();
        Resume();
    }

    // the settings that show after a restart (the window and the GPU device are made once)
    private static IEnumerable<string> RestartChanges(GameSettings before, GameSettings after)
    {
        var (b, a) = (before.Display, after.Display);
        return new[] { ("vertical sync", b.Vsync != a.Vsync), ("smoothing", b.Msaa != a.Msaa), ("card driver", b.GpuDriver != a.GpuDriver),
            ("renderer", b.Renderer != a.Renderer) }.Where(c => c.Item2).Select(c => c.Item1);
    }
}
