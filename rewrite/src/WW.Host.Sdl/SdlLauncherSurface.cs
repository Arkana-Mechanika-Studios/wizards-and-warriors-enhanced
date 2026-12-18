using SDL;
using WW.Launcher;

namespace WW.Host.Sdl;

// new: the SDL window as the launcher's surface, after Darklands Restoration's SdlLauncherSurface.cs (its own native layer replaced by SDL3-CS; no frameless window)
/// <summary>
/// An SDL window as the launcher's surface: the launcher's frames shown through one streaming texture, SDL's events as its input, SDL's folder dialog
/// for the Browse buttons. The window is its own (the game opens another), so the launcher can leave without a game window ever showing.
/// </summary>
internal sealed unsafe class SdlLauncherSurface : ILauncherSurface, IDisposable
{
    /// <summary>The launcher's window size: the design 1280 x 720 at the scale 1; the window shrinks to 960 x 540 and the launcher scales to it.</summary>
    public const int WindowWidth = LauncherPictures.Width, WindowHeight = LauncherPictures.Height;

    private readonly SDL_Window* _window;
    private readonly SDL_Renderer* _renderer;
    private SDL_Texture* _texture;
    private (int Width, int Height) _textureSize;
    private float _wheel;                               // the wheel's turn not yet a whole step (a touchpad's turns are fractions)

    /// <summary>Opens the launcher's window (SDL is started if it is not).</summary>
    /// <exception cref="InvalidOperationException">SDL could not start or make the window; the message is SDL's.</exception>
    public SdlLauncherSurface(string title)
    {
        if (!SDL3.SDL_Init(SDL_InitFlags.SDL_INIT_VIDEO))
        {
            throw new InvalidOperationException("SDL_Init: " + SDL3.SDL_GetError());
        }
        _window = SDL3.SDL_CreateWindow(title, WindowWidth, WindowHeight, SDL_WindowFlags.SDL_WINDOW_RESIZABLE | SDL_WindowFlags.SDL_WINDOW_HIGH_PIXEL_DENSITY);
        _renderer = _window == null ? null : SDL3.SDL_CreateRenderer(_window, (string?)null);
        if (_window == null || _renderer == null)
        {
            throw new InvalidOperationException("SDL window: " + SDL3.SDL_GetError());
        }
        SDL3.SDL_SetWindowMinimumSize(_window, 960, 540);
        WindowIcon.Apply(_window);
    }

    /// <summary>The SDL window (the folder dialog is shown over it).</summary>
    internal SDL_Window* Window => _window;

    /// <inheritdoc />
    public (int Width, int Height) Size
    {
        get
        {
            int w, h;
            SDL3.SDL_GetRenderOutputSize(_renderer, &w, &h);
            return (Math.Max(1, w), Math.Max(1, h));
        }
    }

    /// <inheritdoc />
    public void Present(ReadOnlySpan<uint> pixels)
    {
        var size = Size;
        if (_texture == null || _textureSize != size)
        {
            if (_texture != null)
            {
                SDL3.SDL_DestroyTexture(_texture);
            }
            _texture = SDL3.SDL_CreateTexture(_renderer, SDL_PixelFormat.SDL_PIXELFORMAT_ARGB8888, SDL_TextureAccess.SDL_TEXTUREACCESS_STREAMING, size.Width, size.Height);
            SDL3.SDL_SetTextureScaleMode(_texture, SDL_ScaleMode.SDL_SCALEMODE_NEAREST);
            _textureSize = size;
        }
        fixed (uint* data = pixels)
        {
            SDL3.SDL_UpdateTexture(_texture, null, (nint)data, size.Width * 4);
        }
        SDL3.SDL_RenderClear(_renderer);
        SDL3.SDL_RenderTexture(_renderer, _texture, null, null);
        SDL3.SDL_RenderPresent(_renderer);
    }

    /// <inheritdoc />
    public IReadOnlyList<LauncherInput> Wait()
    {
        SDL_Event e;
        if (!SDL3.SDL_WaitEvent(&e))
        {
            return [new CloseRequested()];
        }
        var inputs = new List<LauncherInput>();
        do
        {
            if (ToInput(e) is { } input)
            {
                inputs.Add(input);
            }
        }
        while (SDL3.SDL_PollEvent(&e));
        // nothing the launcher reads (a key release, the pointer leaving): draw again anyway, harmlessly
        return inputs.Count > 0 ? inputs : [new SurfaceResized()];
    }

    /// <inheritdoc />
    public void TextInput(bool on)
    {
        if (on)
        {
            SDL3.SDL_StartTextInput(_window);
        }
        else
        {
            SDL3.SDL_StopTextInput(_window);
        }
    }

    /// <inheritdoc />
    public string? Clipboard() => SDL3.SDL_GetClipboardText();

    /// <inheritdoc />
    public Func<string, string, string?>? PickFolder => (title, start) => FolderDialog.Pick(_window, title, start);

    private LauncherInput? ToInput(SDL_Event e)
    {
        switch ((SDL_EventType)e.type)
        {
            case SDL_EventType.SDL_EVENT_QUIT or SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED:
                return new CloseRequested();
            case SDL_EventType.SDL_EVENT_WINDOW_RESIZED or SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED:
                return new SurfaceResized();
            case SDL_EventType.SDL_EVENT_DROP_FILE:
                return NativeText.Utf8(e.drop.data) is { Length: > 0 } path ? new PathDropped(path) : null;
            case SDL_EventType.SDL_EVENT_TEXT_INPUT:
                return NativeText.Utf8(e.text.text) is { Length: > 0 } text ? new TextTyped(text) : null;
            case SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN when e.button.button == 1:
                var (x, y) = ToPixels(e.button.x, e.button.y);
                return new PointerPressed(x, y);
            case SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP when e.button.button == 1:
                var (ux, uy) = ToPixels(e.button.x, e.button.y);
                return new PointerReleased(ux, uy);
            case SDL_EventType.SDL_EVENT_MOUSE_MOTION:
                var (mx, my) = ToPixels(e.motion.x, e.motion.y);
                return new PointerMoved(mx, my);
            case SDL_EventType.SDL_EVENT_MOUSE_WHEEL:
                _wheel += e.wheel.direction == SDL_MouseWheelDirection.SDL_MOUSEWHEEL_FLIPPED ? -e.wheel.y : e.wheel.y;
                var steps = (int)MathF.Truncate(_wheel);
                _wheel -= steps;
                return steps != 0 ? new WheelTurned(steps) : null;
            case SDL_EventType.SDL_EVENT_KEY_DOWN:
                return KeyOf(e.key.key, e.key.mod) is { } key
                    ? new KeyPressed(key, (e.key.mod & SDL_Keymod.SDL_KMOD_SHIFT) != 0, (e.key.mod & SDL_Keymod.SDL_KMOD_CTRL) != 0)
                    : null;
            default:
                return null;
        }
    }

    // the keys the launcher reads; Ctrl+V and Shift+Insert paste
    private static LauncherKey? KeyOf(SDL_Keycode key, SDL_Keymod mod) => key switch
    {
        SDL_Keycode.SDLK_UP => LauncherKey.Up,
        SDL_Keycode.SDLK_DOWN => LauncherKey.Down,
        SDL_Keycode.SDLK_LEFT => LauncherKey.Left,
        SDL_Keycode.SDLK_RIGHT => LauncherKey.Right,
        SDL_Keycode.SDLK_RETURN or SDL_Keycode.SDLK_KP_ENTER => LauncherKey.Enter,
        SDL_Keycode.SDLK_ESCAPE => LauncherKey.Escape,
        SDL_Keycode.SDLK_TAB => LauncherKey.Tab,
        SDL_Keycode.SDLK_BACKSPACE => LauncherKey.Backspace,
        SDL_Keycode.SDLK_V when (mod & SDL_Keymod.SDL_KMOD_CTRL) != 0 => LauncherKey.Paste,
        SDL_Keycode.SDLK_INSERT when (mod & SDL_Keymod.SDL_KMOD_SHIFT) != 0 => LauncherKey.Paste,
        _ => null,
    };

    // events come in window units; on a high-density display the drawing area has more pixels
    private (int X, int Y) ToPixels(float x, float y)
    {
        int ww, wh;
        SDL3.SDL_GetWindowSize(_window, &ww, &wh);
        var (pw, ph) = Size;
        return ((int)MathF.Floor(x * pw / Math.Max(1, ww)), (int)MathF.Floor(y * ph / Math.Max(1, wh)));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_texture != null)
        {
            SDL3.SDL_DestroyTexture(_texture);
        }
        SDL3.SDL_DestroyRenderer(_renderer);
        SDL3.SDL_DestroyWindow(_window);
    }
}
