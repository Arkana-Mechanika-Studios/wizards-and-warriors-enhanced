using WW.HostApi;
using WW.Runner.Playthrough;

namespace WW.Host.Common;

// The playthrough in the window (--playthrough; the project's design notes, the playthrough): the scripted player's input for each turn of the front end, the new
// game's screens, the load screen and the walk, and what the host shows handed back to it after the turn. A person watches one whole game played.
// new: no original counterpart; the window's side of WW.Runner.Playthrough
internal sealed partial class MenuHost
{
    private readonly PlaythroughView _playView;
    private readonly PlaythroughScript? _playthrough;
    private TypedKeys _playTyped;
    private ScreenFrame _lastScreen;               // the 2D screen the last turn of the front end, the new game or the load screen drew

    // the turn's typed keys: the window's, or the playthrough's; a script's Escape after them (--menu-keys "escape", as the key types it)
    private TypedKeys TypedTurn()
    {
        var typed = _playthrough is null ? TypedKeys.Of(_window.TakeTyped()) : _playTyped;
        return Take(ref _scriptEscape) ? TypedKeys.Of(new string([.. typed.ToArray().Select(b => (char)b), ''])) : typed;
    }

    // the playthrough's pointer for a screen's turn; its typed keys kept for the same turn, its place shown as the cursor
    private (short X, short Y, PointerButtons Buttons) PlaythroughPointer()
    {
        var input = NextPlaythroughInput();
        _playTyped = input.Typed;
        _scriptedAt = (input.MouseX, input.MouseY);
        return (input.MouseX, input.MouseY, input.Pointer);
    }

    // the script's next input; once it is done (or broke) the program ends
    private FrameInput NextPlaythroughInput()
    {
        var script = _playthrough!;
        try
        {
            var input = script.Next();
            if (script.Done)
            {
                Console.WriteLine("playthrough: the whole game played");
                Enter(Mode.Done);
            }
            return input;
        }
        catch (PlaythroughBreak e)
        {
            Console.WriteLine($"playthrough: BROKE: {e.Message}");
            Enter(Mode.Done);
            return default;
        }
    }

    // after a turn: what the host shows, for the script's next turn
    private void PlaythroughSees()
    {
        if (_playthrough is null)
        {
            return;
        }
        _playView.Screen = _session is { } session && _mode is Mode.Playing ? session.LastScreen : _lastScreen;
    }
}
