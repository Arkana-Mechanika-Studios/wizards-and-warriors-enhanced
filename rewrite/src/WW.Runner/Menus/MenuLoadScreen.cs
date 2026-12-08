using WW.Content.Text;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Screens;
using WW.Runner.Walk;

namespace WW.Runner.Menus;

/// <summary>
/// The main menu's load: the save/load screen (<see cref="SaveLoadScreen"/>, in its load mode, over <see cref="WalkSave"/>'s slots) before any game
/// is running. A slot resumed gives its bytes; the host starts the walk from them. In a game the in-game menu's load is the game's own (<see cref="WalkGame.OpenSaveLoadScreen"/>).
/// </summary>
// new: the main menu's way into the load screen; the original's main menu sets the game state 9 and PlayDeep6_ runs SaveRestore_Display_ in the restore mode
public sealed class MenuLoadScreen
{
    /// <summary>The save slots (<see cref="SaveLoadScreen.Slots"/>).</summary>
    public const int Slots = SaveLoadScreen.Slots;

    private readonly SaveLoadScreen _screen;
    private readonly ISaveFolder _folder;
    private readonly ScreenFrameBuffer _frame = new();

    /// <summary>The load screen over a save folder, with the texts of the game's files (the date's format, the questions).</summary>
    public MenuLoadScreen(ISaveFolder folder, IGameFiles files)
    {
        _folder = folder;
        var texts = files.Exists(TextReaders.StringFile) ? SaveLoadTexts.From(TextReaders.ReadStrings(files.Read(TextReaders.StringFile)))
            : new SaveLoadTexts("", "", "", ["", "", "", ""], [.. Enumerable.Repeat("", 12)]);
        // the load mode saves nothing: the walk's state is never asked for
        var slots = new WalkSave(folder, texts, (_, _) => throw new InvalidOperationException("the main menu's load screen saves nothing"));
        _screen = new SaveLoadScreen(restore: true, new SaveLoadState(), slots, new ClassicSaveLoadLayout(), new ClassicRequestLayout(), texts);
    }

    /// <summary>The screen's values: the slots' pictures, the chosen slot's picture and party.</summary>
    public PanelValues Values => ScreenValues.SaveLoad(_screen);

    /// <summary>The screen closed (a slot resumed, or exit).</summary>
    public bool Closed => _screen.Closed;

    /// <summary>The bytes of the slot resumed, or null (exit, or the slot is empty).</summary>
    public byte[]? Chosen => _screen.Closed && _screen.Result == 0 && _screen.Chosen >= 0 ? _folder.Read(_screen.Chosen) : null;

    /// <summary>The screen reads Escape: a description's text request is open (the load screen itself drops its keys: SR_HandleKeys_ is a bare ret).</summary>
    public bool TakesEscape => _screen.Description is not null;

    /// <summary>One turn of the screen: the cursor (640 x 480), the buttons and the keys typed; the frame to draw.</summary>
    public ScreenFrame Turn(short x, short y, PointerButtons buttons, uint ms, TypedKeys typed)
    {
        _screen.Turn(new ScreenPointer(x, y, (ScreenButtons)(byte)buttons), (int)ms, typed.ToArray());
        var (kind, set, layout) = _screen.Question is { } q ? (ScreenKind.Request, 0, q.Layout)
            : _screen.Description is { } d ? (ScreenKind.Request, ClassicRequestLayout.TextFrameSet, d.Layout) : (ScreenKind.SaveLoad, 1, _screen.Layout);
        return _frame.Frame(kind, set, _screen.State.Slot, layout.Elements);
    }
}
