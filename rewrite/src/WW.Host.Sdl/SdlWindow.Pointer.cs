using SDL;

namespace WW.Host.Sdl;

// new: the look's hold of the system pointer (8.17, G22)
internal sealed unsafe partial class SdlWindow
{
    /// <inheritdoc/>
    // new: 8.17/G22, fixed in both modes: SDL's relative mode reports motion past the screen's edge (the plain motion stops there, so a long look stopped
    // turning while it still tilted); the pointer goes back to the held place when the hold ends
    public void HoldPointer(bool held)
    {
        if (held == _heldAt.HasValue)
        {
            return;
        }
        if (held)
        {
            _heldAt = (MouseX, MouseY);
            SDL3.SDL_SetWindowRelativeMouseMode(_window, true);
            return;
        }
        SDL3.SDL_SetWindowRelativeMouseMode(_window, false);
        SDL3.SDL_WarpMouseInWindow(_window, _heldAt!.Value.X, _heldAt.Value.Y);
        _heldAt = null;
    }

    private (int X, int Y)? _heldAt;                   // where the look's hold took the pointer (HoldPointer), null while it is free
}
