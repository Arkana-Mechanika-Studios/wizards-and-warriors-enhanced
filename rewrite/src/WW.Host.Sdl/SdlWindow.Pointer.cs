using SDL;

namespace WW.Host.Sdl;

// new: the look's hold of the system pointer (8.17, G22)
internal sealed unsafe partial class SdlWindow
{
    /// <inheritdoc/>
    // new: 8.17/G22, fixed in both modes: SDL's relative mode reports motion past the screen's edge (the plain motion stops there, so a long look stopped
    // turning while it still tilted); the pointer goes back to the held place when the hold ends
    // new: v18e: the held place is warped to while relative mode is still on (SDL keeps it as its own pointer's place) and only then is the mode left, as
    // SDL asks: leaving it first put the system pointer where SDL's hidden pointer had wandered with the hand (anywhere in the window) until the warp after
    // it came, and a warp that came late or not at all left it there (issue #4: "the cursor jumps at random positions" after a right-click look)
    public void HoldPointer(bool held)
    {
        _lookHeld = held;
        CapturePointer(_lookHeld || _orbitHeld);
    }

    private bool _canOrbit, _orbitHeld, _lookHeld, _recenter;
    private float _orbitPixels, _travel;

    public void EnableOrbit(bool enabled)
    {
        _canOrbit = enabled;
        if (enabled) return;
        _orbitPixels = 0;
        _recenter = false;
        _orbitHeld = false;
        CapturePointer(_lookHeld);
    }

    private void HandlePointerEvent(in SDL_Event e)
    {
        if (e.type == (uint)SDL_EventType.SDL_EVENT_MOUSE_WHEEL)
        {
            _wheel += e.wheel.y;
        }
        else if (e.type == (uint)SDL_EventType.SDL_EVENT_MOUSE_MOTION)
        {
            // a held pointer stays where the hold took it (HoldPointer); only its motion counts
            (MouseX, MouseY) = _heldAt ?? ((int)e.motion.x, (int)e.motion.y);
            // the relative motion, kept for the frame (the look reads it as the original reads the platform's)
            if (_orbitHeld)
            {
                _orbitPixels += e.motion.xrel;
                _travel += Math.Abs(e.motion.xrel) + Math.Abs(e.motion.yrel);
            }
            else (_moveX, _moveY) = (_moveX + e.motion.xrel, _moveY + e.motion.yrel);
        }
        else if (e.type == (uint)SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST)
        {
            EnableOrbit(false);
        }
        else if (e.type is (uint)SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN or (uint)SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP &&
            e.button.button == MiddleButton)
        {
            OrbitButton(e.type == (uint)SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN);
        }
        else if (e.type == (uint)SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN && e.button.button == LeftButton)
        {
            // a held pointer stays held: in relative mode SDL reports a button at its hidden pointer, which wanders with the hand (v18e, issue #4)
            (MouseX, MouseY) = _heldAt ?? ((int)e.button.x, (int)e.button.y);
            _clicked = true;
            _leftHeld = _leftWentDown = true;
        }
        else if (e.type == (uint)SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN && e.button.button == RightButton)
        {
            (MouseX, MouseY) = _heldAt ?? ((int)e.button.x, (int)e.button.y);
            _rightClicked = true;
            _rightHeld = _rightWentDown = true;
        }
        else if (e.type == (uint)SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP && e.button.button is LeftButton or RightButton)
        {
            _leftHeld &= e.button.button != LeftButton;
            _rightHeld &= e.button.button != RightButton;
        }
    }

    private void OrbitButton(bool down)
    {
        if (!_canOrbit || _orbitHeld == down) return;
        if (down) _travel = 0;
        else if (_travel < 3) _recenter = true;
        _orbitHeld = down;
        CapturePointer(_lookHeld || _orbitHeld);
    }

    private CameraKeys TakeOrbit(CameraKeys keys)
    {
        var result = keys with { OrbitPixels = _orbitPixels, Recenter = _recenter };
        _orbitPixels = 0;
        _recenter = false;
        return result;
    }

    private void CapturePointer(bool held)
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
        var (x, y) = _heldAt!.Value;
        SDL3.SDL_WarpMouseInWindow(_window, x, y);
        SDL3.SDL_SetWindowRelativeMouseMode(_window, false);
        (MouseX, MouseY) = (x, y);
        _heldAt = null;
    }

    private (int X, int Y)? _heldAt;                   // where the look's hold took the pointer (HoldPointer), null while it is free
}
