using SDL;
using WW.HostApi;

namespace WW.Host.Sdl;

// new: the walk's key commands beyond the buttons (the pause, the dialog window, the y-axis, the view distance) as the window takes them, and the keys the
// free camera keeps for itself while it flies
internal sealed unsafe partial class SdlWindow
{
    /// <summary>
    /// The walk's key commands beyond the buttons: those pressed since the last call and those whose keys are held now, by the key map. While the free camera
    /// flies (<paramref name="cameraFlies"/>) its keys are its own: a command bound to one of them (the dialog window's W by default) is not given.
    /// </summary>
    public WalkCommands TakeCommands(bool cameraFlies)
    {
        var held = _bindings.HeldCommands(name => IsHeld(name) && !(cameraFlies && _codes.TryGetValue(name, out var code) && CameraScancodes.Contains(code)));
        var taken = _commands | (cameraFlies ? WalkCommands.None : _cameraKeyCommands) | held;
        _commands = _cameraKeyCommands = WalkCommands.None;
        return taken;
    }

    // KeyDown handles remapped hotkeys and Ctrl shortcuts first.
    internal static CameraMode? CameraCommand(SDL_Scancode code, bool shift = false) =>
        code switch
        {
            SDL_Scancode.SDL_SCANCODE_F7 => CameraMode.Party,
            SDL_Scancode.SDL_SCANCODE_F8 => CameraMode.Free,
            SDL_Scancode.SDL_SCANCODE_F9 => shift ? CameraMode.Overhead : CameraMode.Strategic,
            SDL_Scancode.SDL_SCANCODE_F10 => CameraMode.Behind,
            SDL_Scancode.SDL_SCANCODE_F11 => CameraMode.Follow,
            SDL_Scancode.SDL_SCANCODE_F12 => CameraMode.Shoulder,
            _ => null,
        };

    // the debug camera's keys (HeldCameraKeys)
    private static readonly IReadOnlySet<SDL_Scancode> CameraScancodes = new HashSet<SDL_Scancode>
    {
        SDL_Scancode.SDL_SCANCODE_W, SDL_Scancode.SDL_SCANCODE_S, SDL_Scancode.SDL_SCANCODE_A, SDL_Scancode.SDL_SCANCODE_D, SDL_Scancode.SDL_SCANCODE_E,
        SDL_Scancode.SDL_SCANCODE_Q, SDL_Scancode.SDL_SCANCODE_LEFT, SDL_Scancode.SDL_SCANCODE_RIGHT, SDL_Scancode.SDL_SCANCODE_UP, SDL_Scancode.SDL_SCANCODE_PAGEUP,
        SDL_Scancode.SDL_SCANCODE_DOWN, SDL_Scancode.SDL_SCANCODE_PAGEDOWN, SDL_Scancode.SDL_SCANCODE_LSHIFT, SDL_Scancode.SDL_SCANCODE_RSHIFT,
        SDL_Scancode.SDL_SCANCODE_MINUS, SDL_Scancode.SDL_SCANCODE_EQUALS, SDL_Scancode.SDL_SCANCODE_LEFTBRACKET, SDL_Scancode.SDL_SCANCODE_RIGHTBRACKET,
    };
}
