using WW.HostApi;

namespace WW.Host.Common;

// new: a frame of a session's world behind the host's own menus (round R6 of the project's design notes, D29): the host's menus no longer pause every
// player; the host's member stands (no key, no click, its pointer off the picture) while the world and the other players go on. No original counterpart:
// the original's network game had no menu over its world.
internal sealed partial class WalkSession
{
    // the pointer of a quiet frame: off the 640 x 480 screen, so that it is over nothing of the game's
    private const short OffScreen = -1000;

    // one frame played with no input of the window's: its sounds played, its picture kept (the world's view and overlay, or the screen's values) and drawn by
    // the host's menu's next DrawUnder; false when the walk ended
    private bool QuietStep()
    {
        _walk.Reset();
        var elapsed = _clock.Next();
        var input = new FrameInput(_played, elapsed, 0, OffScreen, OffScreen, ScenePick.None) { PickSource = _pickSource };
        var output = Advance(input);
        KeepFrame(output, scripted: true);
        _sound?.Play(output.Sounds, output.Music);
        _played++;
        if (output.Ended)
        {
            return false;
        }
        if (InScreen)
        {
            Drawing.Members = output.Party.Given ? Runner.Screens.TownPanels.Of(output.Party) : Runner.Screens.ScreenValues.Panels(_game);
            Drawing.Values = ScreenValues(elapsed);
            Drawing.Scene = output.Scene;
        }
        else
        {
            PrepareWorld(output.Scene, elapsed, quiet: true);
        }
        _pick = ScenePick.None;
        _drawnPixels = default; // The first click after closing a menu needs a fresh pick.
        CollectAfterLoad(output.Scene.Spoke);
        return true;
    }
}
