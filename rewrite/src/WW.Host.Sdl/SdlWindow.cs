using SDL;
using WW.HostApi;
using WW.Runner.Menus;

namespace WW.Host.Sdl;

/// <summary>
/// One SDL3 window and its input. It shows a <see cref="Framebuffer"/> through a streaming texture (the software renderer), or is claimed by the GPU device
/// (<see cref="Gpu.GpuDevice"/>), which presents to it itself; then it can be resized and made full screen, at the display's own pixels.
/// All SDL calls of the host are here and in <see cref="Gpu"/>. With the environment variable SDL_VIDEODRIVER=dummy the window is not shown (used where there is no display).
/// </summary>
// new: no original counterpart; the original draws through DirectDraw (ddraw.dll)
// The original's key queue and clock (menu.c) read DirectInput and timeGetTime; the product's own input does this through SDL's events (TakeTyped, the keys):
// orig: MMClockTicks_, ClearKeyStates_, ProcessKeyStroke_ (menu.c): the product's own input
// orig: MyKBHit_, MyKBGet_, MyKBClear_ (menu.c): the product's own input (the typed keys' queue)
internal sealed unsafe partial class SdlWindow : IHostWindow
{
    private readonly SDL_Window* _window;
    private SDL_Renderer* _renderer;
    private SDL_Texture* _texture;
    private int _textureWidth, _textureHeight;
    private const byte LeftButton = 1;                 // SDL_BUTTON_LEFT
    private const byte RightButton = 3;                // SDL_BUTTON_RIGHT
    private bool _clicked;
    private bool _leftHeld, _rightHeld, _leftWentDown, _rightWentDown;
    private bool _trapKey, _fightClockKey, _passKey, _centerViewKey;
    private WalkCommands _commands, _cameraKeyCommands;         // the pressed key commands since the last take: by other keys, by the debug camera's keys
    private float _moveX, _moveY;
    private readonly System.Text.StringBuilder _typed = new(), _text = new();
    private bool _rightClicked;
    private CameraMode? _cameraKey;
    private WalkHotKey _hotKey;
    private float _wheel;
    private bool _menuAsked, _reportAsked, _markAsked, _inspectAsked, _settingsAsked, _lookAsked;
    private readonly List<MenuKey> _menuKeys = [];
    private string? _keyName;

    /// <summary>
    /// Opens a window of the given size. <paramref name="forGpu"/>: resizable, at the display's own pixels, for the GPU device to claim (the software picture is
    /// still shown if the device cannot be made); <paramref name="fullScreen"/> covers the display.
    /// </summary>
    /// <exception cref="InvalidOperationException">SDL could not start; the message is SDL's.</exception>
    public SdlWindow(string title, int width, int height, bool forGpu = false, bool fullScreen = false)
    {
        if (!SDL3.SDL_Init(SDL_InitFlags.SDL_INIT_VIDEO))
        {
            throw new InvalidOperationException("SDL_Init: " + SDL3.SDL_GetError());
        }
        var flags = forGpu ? SDL_WindowFlags.SDL_WINDOW_RESIZABLE | SDL_WindowFlags.SDL_WINDOW_HIGH_PIXEL_DENSITY : 0;
        flags |= fullScreen ? SDL_WindowFlags.SDL_WINDOW_FULLSCREEN : 0;
        _window = SDL3.SDL_CreateWindow(title, width, height, flags);
        if (_window == null)
        {
            throw new InvalidOperationException("SDL window: " + SDL3.SDL_GetError());
        }
        WindowIcon.Apply(_window);
        BindKeys(new KeySettings());
    }

    /// <summary>The SDL window, for the GPU device to claim.</summary>
    internal SDL_Window* Handle => _window;

    /// <summary>The window's size in its own units (the cursor's), which may differ from its pixels on a high-density display.</summary>
    public (int Width, int Height) Size
    {
        get
        {
            int w, h;
            SDL3.SDL_GetWindowSize(_window, &w, &h);
            return (w, h);
        }
    }

    /// <summary>The window's size in pixels.</summary>
    public (int Width, int Height) Pixels
    {
        get
        {
            int w, h;
            SDL3.SDL_GetWindowSizeInPixels(_window, &w, &h);
            return (w, h);
        }
    }

    /// <summary>The refresh rate of the display the window is on, in hertz (0 when SDL does not know it).</summary>
    public float RefreshRate
    {
        get
        {
            var mode = SDL3.SDL_GetCurrentDisplayMode(SDL3.SDL_GetDisplayForWindow(_window));
            return mode == null ? 0f : mode->refresh_rate;
        }
    }

    /// <summary>Shows the system's pointer, or hides it when the skin draws the game's.</summary>
    public void SystemCursor(bool shown)
    {
        if (shown)
        {
            SDL3.SDL_ShowCursor();
        }
        else
        {
            SDL3.SDL_HideCursor();
        }
    }

    /// <summary>The cursor in the window's pixels (what the GPU's pick reads).</summary>
    public (int X, int Y) MousePixel
    {
        get
        {
            var (size, pixels) = (Size, Pixels);
            return size.Width <= 0 || size.Height <= 0 ? (MouseX, MouseY) : (MouseX * pixels.Width / size.Width, MouseY * pixels.Height / size.Height);
        }
    }

    /// <summary>Shows the picture after reading the window's events. Returns false when the user closed the window or pressed Escape.</summary>
    public bool Present(Framebuffer picture)
    {
        var keepGoing = PollEvents();
        Show(picture);
        return keepGoing;
    }

    /// <summary>
    /// Escape ends the window's loop (the scene viewer, the prototype). The walk sets it false; the key map's menu key then asks for the in-game menu
    /// (<see cref="TakeMenuAsked"/>) and only closing the window ends.
    /// </summary>
    public bool EscapeQuits { get; set; } = true;

    // the key map of the walk's keys (the settings' keys), by SDL's key names
    private KeyBindings _bindings = null!;  // set by the constructor
    private readonly Dictionary<SDL_Scancode, string> _keyNames = [];
    private readonly Dictionary<string, SDL_Scancode> _codes = [];

    /// <inheritdoc />
    public void BindKeys(KeySettings keys) => _bindings = new KeyBindings(keys, CanonicalName);

    // SDL's own spelling of a key name (the one a pressed key gives), or null for a name SDL does not know; the scan code is kept for the held-key test
    private string? CanonicalName(string name)
    {
        var code = SDL3.SDL_GetScancodeFromName(name);
        if (code == SDL_Scancode.SDL_SCANCODE_UNKNOWN)
        {
            return null;
        }
        var canonical = NameOf(code);
        _codes[canonical] = code;
        return canonical;
    }

    // SDL's name of a pressed key (kept: a key goes down often, its name is looked up once)
    private string NameOf(SDL_Scancode code)
    {
        if (!_keyNames.TryGetValue(code, out var name))
        {
            _keyNames[code] = name = SDL3.SDL_GetScancodeName(code) ?? "";
        }
        return name;
    }

    // the key of a canonical name is down in SDL's keyboard state
    private bool IsHeld(string name) => _codes.TryGetValue(name, out var code) && SDL3.SDL_GetKeyboardState(null)[(int)code];

    /// <summary>Reads the window's waiting events. Returns false when the user closed the window (or pressed Escape, while <see cref="EscapeQuits"/>).</summary>
    public bool PollEvents()
    {
        var keepGoing = true;
        SDL_Event e;
        while (SDL3.SDL_PollEvent(&e))
        {
            if (e.type == (uint)SDL_EventType.SDL_EVENT_QUIT || (EscapeQuits && e.type == (uint)SDL_EventType.SDL_EVENT_KEY_DOWN && e.key.key == SDL_Keycode.SDLK_ESCAPE))
            {
                keepGoing = false;
            }
            else if (e.type == (uint)SDL_EventType.SDL_EVENT_KEY_DOWN && e.key.scancode == SDL_Scancode.SDL_SCANCODE_F12 && (e.key.mod & SDL_Keymod.SDL_KMOD_CTRL) != 0)
            {
                // Ctrl-F12 makes a problem report: the original binds nothing from F7 to F12 in play, and no key of ours (the camera's are F7 to F10); it goes no further
                _reportAsked |= !e.key.repeat;
            }
            else if (e.type == (uint)SDL_EventType.SDL_EVENT_KEY_DOWN && e.key.scancode is SDL_Scancode.SDL_SCANCODE_F11 or SDL_Scancode.SDL_SCANCODE_F10 && (e.key.mod & SDL_Keymod.SDL_KMOD_CTRL) != 0)
            {
                // Ctrl-F11 marks a glitch (the game pauses, the player clicks the spot and types a note); Ctrl-F10 shows or hides the inspect box. Like Ctrl-F12 they
                // are keys the original does not bind in play (F7 to F12), taken with Ctrl so that the camera's F10 stays; they go no further
                var fresh = !e.key.repeat;
                _markAsked |= fresh && e.key.scancode == SDL_Scancode.SDL_SCANCODE_F11;
                _inspectAsked |= fresh && e.key.scancode == SDL_Scancode.SDL_SCANCODE_F10;
            }
            else if (e.type == (uint)SDL_EventType.SDL_EVENT_KEY_DOWN && TookPauseKey(e.key))
            {
                // the settings key or the look key (SdlWindow.Chords.cs): it goes no further
            }
            else if (e.type == (uint)SDL_EventType.SDL_EVENT_KEY_DOWN)
            {
                // the menus' keys (repeats too, so that a held arrow moves on); the key's name for a key row and the menu key
                if (MenuKeyOf(e.key.scancode) is var menuKey and not MenuKey.None)
                {
                    _menuKeys.Add(menuKey);
                }
                Type(e.key);
                if (!e.key.repeat)
                {
                    _keyName = ChordOf(e.key);
                    _menuAsked |= _bindings.OpensMenu(NameOf(e.key.scancode));
                    KeyDown(e);
                }
            }
            else if (e.type == (uint)SDL_EventType.SDL_EVENT_TEXT_INPUT)
            {
                // the text the keyboard's layout and input method made of the keys (capitals, accents, any script), for the host's own tools
                _text.Append(Utf8(e.text.text));
            }
            else if (e.type == (uint)SDL_EventType.SDL_EVENT_MOUSE_WHEEL)
            {
                _wheel += e.wheel.y;
            }
            else if (e.type == (uint)SDL_EventType.SDL_EVENT_MOUSE_MOTION)
            {
                // a held pointer stays where the hold took it (HoldPointer); only its motion counts
                (MouseX, MouseY) = _heldAt ?? ((int)e.motion.x, (int)e.motion.y);
                // the relative motion, kept for the frame (the look reads it as the original reads the platform's)
                (_moveX, _moveY) = (_moveX + e.motion.xrel, _moveY + e.motion.yrel);
            }
            else if (e.type == (uint)SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN && e.button.button == LeftButton)
            {
                (MouseX, MouseY) = ((int)e.button.x, (int)e.button.y);
                _clicked = true;
                _leftHeld = _leftWentDown = true;
            }
            else if (e.type == (uint)SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN && e.button.button == RightButton)
            {
                (MouseX, MouseY) = ((int)e.button.x, (int)e.button.y);
                _rightClicked = true;
                _rightHeld = _rightWentDown = true;
            }
            else if (e.type == (uint)SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP && e.button.button is LeftButton or RightButton)
            {
                _leftHeld &= e.button.button != LeftButton;
                _rightHeld &= e.button.button != RightButton;
            }
        }
        return keepGoing;
    }

    // SDL's zero-ended UTF-8 text as a string
    private static string Utf8(byte* text)
    {
        var length = 0;
        while (text != null && text[length] != 0)
        {
            length++;
        }
        return text == null ? "" : System.Text.Encoding.UTF8.GetString(text, length);
    }

    // the key as the game's keyboard queue gets it: WndProc's WM_KEYDOWN (a held key repeats) calls ProcessKeyStroke_ with the virtual key, which looks the
    // character up in the US table by Shift and Caps Lock. Enter and Escape are not repeated here (a held Escape would close each screen it opens)
    // orig: ProcessKeyStroke_ (menu.c)
    private void Type(in SDL_KeyboardEvent key)
    {
        var shift = (key.mod & SDL_Keymod.SDL_KMOD_SHIFT) != 0;
        var code = KeyStrokes.Of(VirtualKey(key, (key.mod & SDL_Keymod.SDL_KMOD_NUM) != 0), shift, (key.mod & SDL_Keymod.SDL_KMOD_CAPS) != 0);
        if (code != 0 && !(key.repeat && code is (byte)KeyStrokes.Return or (byte)KeyStrokes.Escape))
        {
            _typed.Append((char)code);
        }
    }

    // the Windows virtual key of an SDL key: a letter by what the layout calls it (the original's VK for 'A' to 'Z' is the letter's own), every other key by its
    // place on a US keyboard (the OEM keys' codes are places too); 0 for a key the original's table does not have
    private static int VirtualKey(in SDL_KeyboardEvent key, bool numLock)
    {
        var name = (int)key.key;
        if (name is >= 'a' and <= 'z')
        {
            return name - 'a' + 'A';
        }
        return key.scancode switch
        {
            >= SDL_Scancode.SDL_SCANCODE_A and <= SDL_Scancode.SDL_SCANCODE_Z => key.scancode - SDL_Scancode.SDL_SCANCODE_A + 'A',
            >= SDL_Scancode.SDL_SCANCODE_1 and <= SDL_Scancode.SDL_SCANCODE_9 => key.scancode - SDL_Scancode.SDL_SCANCODE_1 + '1',
            SDL_Scancode.SDL_SCANCODE_0 => '0',
            SDL_Scancode.SDL_SCANCODE_BACKSPACE => KeyStrokes.Back,
            SDL_Scancode.SDL_SCANCODE_RETURN or SDL_Scancode.SDL_SCANCODE_KP_ENTER => KeyStrokes.Return,
            SDL_Scancode.SDL_SCANCODE_ESCAPE => KeyStrokes.Escape,
            SDL_Scancode.SDL_SCANCODE_SPACE => KeyStrokes.Space,
            SDL_Scancode.SDL_SCANCODE_SEMICOLON => KeyStrokes.Semicolon,
            SDL_Scancode.SDL_SCANCODE_EQUALS => KeyStrokes.EqualsSign,
            SDL_Scancode.SDL_SCANCODE_COMMA => KeyStrokes.Comma,
            SDL_Scancode.SDL_SCANCODE_MINUS => KeyStrokes.Minus,
            SDL_Scancode.SDL_SCANCODE_PERIOD => KeyStrokes.Period,
            SDL_Scancode.SDL_SCANCODE_SLASH => KeyStrokes.Slash,
            SDL_Scancode.SDL_SCANCODE_GRAVE => KeyStrokes.Grave,
            SDL_Scancode.SDL_SCANCODE_LEFTBRACKET => KeyStrokes.OpenBracket,
            SDL_Scancode.SDL_SCANCODE_BACKSLASH => KeyStrokes.Backslash,
            SDL_Scancode.SDL_SCANCODE_RIGHTBRACKET => KeyStrokes.CloseBracket,
            SDL_Scancode.SDL_SCANCODE_APOSTROPHE => KeyStrokes.Quote,
            // the numpad's 5 with NumLock off is Windows' Clear key (a form feed in the table)
            SDL_Scancode.SDL_SCANCODE_KP_5 when !numLock => KeyStrokes.Clear,
            _ => 0,
        };
    }

    // a key went down (not a repeat): the walk's keys
    private void KeyDown(in SDL_Event e)
    {
        WalkKeyDownNs ??= e.key.timestamp;
        _trapKey |= _bindings.Disarms(NameOf(e.key.scancode));
        _fightClockKey |= _bindings.SwitchesFightClock(NameOf(e.key.scancode));
        _passKey |= _bindings.Passes(NameOf(e.key.scancode));
        _centerViewKey |= _bindings.CentersView(NameOf(e.key.scancode));
        if (CameraScancodes.Contains(e.key.scancode))
        {
            _cameraKeyCommands |= _bindings.PressedCommands(NameOf(e.key.scancode));
        }
        else
        {
            _commands |= _bindings.PressedCommands(NameOf(e.key.scancode));
        }
        // a mode hot key (the original's F1 to F6 and Return); a key the map gives to one is not the debug camera's
        if (_bindings.HotKey(NameOf(e.key.scancode)) is not WalkHotKey.None and var hot)
        {
            _hotKey = hot;
            return;
        }
        // the debug camera's modes: F7 the party's view, F8 free, F9 overhead, F10 behind and above. The original's key map binds F1 to F6 (the mode hot
        // keys) and none of F7 to F12 in play (KeyboardOptions_SetDefaults_; only its debug tools, Pal2048Convert_ and MIPTest_, read F12)
        _cameraKey = e.key.scancode switch
        {
            SDL_Scancode.SDL_SCANCODE_F7 => CameraMode.Party,
            SDL_Scancode.SDL_SCANCODE_F8 => CameraMode.Free,
            SDL_Scancode.SDL_SCANCODE_F9 => CameraMode.Overhead,
            SDL_Scancode.SDL_SCANCODE_F10 => CameraMode.Behind,
            _ => _cameraKey,
        };
    }

    // the menus' keys: the arrows, Return, Escape and Backspace (fixed, whatever the key map says)
    private static MenuKey MenuKeyOf(SDL_Scancode code) => code switch
    {
        SDL_Scancode.SDL_SCANCODE_UP => MenuKey.Up,
        SDL_Scancode.SDL_SCANCODE_DOWN => MenuKey.Down,
        SDL_Scancode.SDL_SCANCODE_LEFT => MenuKey.Left,
        SDL_Scancode.SDL_SCANCODE_RIGHT => MenuKey.Right,
        SDL_Scancode.SDL_SCANCODE_RETURN or SDL_Scancode.SDL_SCANCODE_KP_ENTER => MenuKey.Enter,
        SDL_Scancode.SDL_SCANCODE_ESCAPE or SDL_Scancode.SDL_SCANCODE_BACKSPACE => MenuKey.Back,
        _ => MenuKey.None,
    };

    /// <summary>Whether Ctrl-F12 (a problem report) went down since the last call.</summary>
    public bool TakeReportAsked()
    {
        var asked = _reportAsked;
        _reportAsked = false;
        return asked;
    }

    /// <summary>Whether Ctrl-F11 (mark a glitch) went down since the last call.</summary>
    public bool TakeMarkAsked()
    {
        var asked = _markAsked;
        _markAsked = false;
        return asked;
    }

    /// <summary>Whether Ctrl-F10 (the inspect box on or off) went down since the last call.</summary>
    public bool TakeInspectAsked()
    {
        var asked = _inspectAsked;
        _inspectAsked = false;
        return asked;
    }

    /// <summary>Whether the key map's menu key went down since the last call.</summary>
    public bool TakeMenuAsked()
    {
        var asked = _menuAsked;
        _menuAsked = false;
        return asked;
    }

    /// <summary>The menus' keys that went down since the last call, in order.</summary>
    public IReadOnlyList<MenuKey> TakeMenuKeys()
    {
        MenuKey[] keys = [.. _menuKeys];
        _menuKeys.Clear();
        return keys;
    }

    /// <summary>The name of the last key that went down since the last call (SDL's name), or null; a key row of the settings binds it.</summary>
    public string? TakeKeyName()
    {
        var name = _keyName;
        _keyName = null;
        return name;
    }

    /// <summary>The input waiting is dropped (a menu that opens or closes does not pass its keys and clicks on).</summary>
    public void ForgetInput()
    {
        _menuKeys.Clear();
        _keyName = null;
        _markAsked = _inspectAsked = _settingsAsked = _lookAsked = false;
        _menuAsked = _clicked = _trapKey = _fightClockKey = _passKey = _centerViewKey = _leftWentDown = _rightWentDown = false;
        _commands = _cameraKeyCommands = WalkCommands.None;
        _hotKey = WalkHotKey.None;
        _moveX = _moveY = 0f;
        _typed.Clear();
        _text.Clear();
        _rightClicked = false;
        _cameraKey = null;
        _wheel = 0;
    }

    /// <summary>The window's size (live).</summary>
    public void Resize(int width, int height) => SDL3.SDL_SetWindowSize(_window, width, height);

    /// <summary>The window covers the display or not (live).</summary>
    public void FullScreen(bool on) => SDL3.SDL_SetWindowFullscreen(_window, on);

    /// <summary>The cursor's pixel column in the window, as of the last <see cref="PollEvents"/> (the window is the picture's size).</summary>
    public int MouseX { get; private set; }

    /// <summary>The cursor's pixel row.</summary>
    public int MouseY { get; private set; }

    /// <summary>
    /// What the mouse buttons did since the last call: a button that went down counts as pressed and held even if it is up again, as a
    /// screen's turn reads the original's latched buttons.
    /// </summary>
    public WW.HostApi.PointerButtons TakePointer()
    {
        var buttons = (_leftWentDown ? WW.HostApi.PointerButtons.LeftPressed | WW.HostApi.PointerButtons.LeftHeld : 0)
            | (_rightWentDown ? WW.HostApi.PointerButtons.RightPressed | WW.HostApi.PointerButtons.RightHeld : 0)
            | (_leftHeld ? WW.HostApi.PointerButtons.LeftHeld : 0) | (_rightHeld ? WW.HostApi.PointerButtons.RightHeld : 0);
        _leftWentDown = _rightWentDown = false;
        return buttons;
    }

    /// <summary>The text typed since the last call (while <see cref="TextInput"/> is on): what the layout and the input method make of the keys, capitals and accents too.</summary>
    public string TakeText()
    {
        var text = _text.ToString();
        _text.Clear();
        return text;
    }

    /// <summary>Text input is wanted (the host's own note boxes) or not: the system's input method and its text events are on only while it is.</summary>
    public void TextInput(bool on)
    {
        _ = on ? SDL3.SDL_StartTextInput(_window) : SDL3.SDL_StopTextInput(_window);
        _text.Clear();
    }

    /// <summary>Whether the right button went down since the last call.</summary>
    public bool TakeRightClick()
    {
        var clicked = _rightClicked;
        _rightClicked = false;
        return clicked;
    }

    /// <summary>Whether the left button went down since the last call.</summary>
    public bool TakeClick()
    {
        var clicked = _clicked;
        _clicked = false;
        return clicked;
    }

    /// <summary>The debug camera's mode key (F7 to F10) that went down since the last call, or null.</summary>
    public CameraMode? TakeCameraKey()
    {
        var pressed = _cameraKey;
        _cameraKey = null;
        return pressed;
    }

    /// <summary>The mode hot key that went down since the last call, or <see cref="WalkHotKey.None"/>.</summary>
    public WalkHotKey TakeHotKey()
    {
        var pressed = _hotKey;
        _hotKey = WalkHotKey.None;
        return pressed;
    }

    /// <summary>The wheel's turn since the last call, in notches (away from the user positive).</summary>
    public float TakeWheel()
    {
        var turned = _wheel;
        _wheel = 0;
        return turned;
    }

    /// <summary>The debug camera's keys held now: the walking keys (W A S D, the arrows, Page Up and Down, Q E, Shift) and [ ] - = for turning and distance.</summary>
    public CameraKeys HeldCameraKeys()
    {
        var keys = SDL3.SDL_GetKeyboardState(null);
        bool Held(SDL_Scancode code) => keys[(int)code];
        return new CameraKeys(
            Held(SDL_Scancode.SDL_SCANCODE_W), Held(SDL_Scancode.SDL_SCANCODE_S), Held(SDL_Scancode.SDL_SCANCODE_A), Held(SDL_Scancode.SDL_SCANCODE_D),
            Held(SDL_Scancode.SDL_SCANCODE_E), Held(SDL_Scancode.SDL_SCANCODE_Q),
            Held(SDL_Scancode.SDL_SCANCODE_LEFT), Held(SDL_Scancode.SDL_SCANCODE_RIGHT),
            Held(SDL_Scancode.SDL_SCANCODE_UP) || Held(SDL_Scancode.SDL_SCANCODE_PAGEUP), Held(SDL_Scancode.SDL_SCANCODE_DOWN) || Held(SDL_Scancode.SDL_SCANCODE_PAGEDOWN),
            Held(SDL_Scancode.SDL_SCANCODE_LSHIFT) || Held(SDL_Scancode.SDL_SCANCODE_RSHIFT),
            Held(SDL_Scancode.SDL_SCANCODE_MINUS), Held(SDL_Scancode.SDL_SCANCODE_EQUALS),
            Held(SDL_Scancode.SDL_SCANCODE_LEFTBRACKET), Held(SDL_Scancode.SDL_SCANCODE_RIGHTBRACKET));
    }

    /// <summary>The keys typed since the last call, as the game's key codes.</summary>
    public string TakeTyped()
    {
        var typed = _typed.ToString();
        _typed.Clear();
        return typed;
    }

    /// <summary>The walk's command keys that went down since the last call: the disarming key, the fight clock's, the pass key and the centre-view key.</summary>
    public WalkButtons TakePressedKeys()
    {
        var pressed = (_trapKey ? WalkButtons.Disarm : WalkButtons.None) | (_fightClockKey ? WalkButtons.FightClock : WalkButtons.None)
            | (_passKey ? WalkButtons.Pass : WalkButtons.None) | (_centerViewKey ? WalkButtons.CenterView : WalkButtons.None);
        _trapKey = _fightClockKey = _passKey = _centerViewKey = false;
        return pressed;
    }

    /// <summary>
    /// The mouse's relative motion since the last call, in whole window pixels: the fractions SDL reports are kept for the next call, so a
    /// slow motion is not lost.
    /// </summary>
    public (short X, short Y) TakeMouseMotion()
    {
        var (x, y) = (MathF.Truncate(_moveX), MathF.Truncate(_moveY));
        (_moveX, _moveY) = (_moveX - x, _moveY - y);
        return ((short)Math.Clamp(x, short.MinValue, short.MaxValue), (short)Math.Clamp(y, short.MinValue, short.MaxValue));
    }

    /// <summary>When the first key of the frames since <see cref="TakeKeyDownNsAgo"/> went down, in SDL's nanosecond clock; null when none did.</summary>
    private ulong? WalkKeyDownNs { get; set; }

    /// <summary>How many nanoseconds ago a key went down since the last call, or null; for the host's key-to-motion measurement.</summary>
    public ulong? TakeKeyDownNsAgo()
    {
        var at = WalkKeyDownNs;
        WalkKeyDownNs = null;
        return at is { } ns ? SDL3.SDL_GetTicksNS() - ns : null;
    }

    /// <summary>Copies the picture into the window and shows it (the software renderer; the renderer and its texture are made on first use).</summary>
    public void Show(Framebuffer picture)
    {
        if (_renderer == null)
        {
            _renderer = SDL3.SDL_CreateRenderer(_window, (string?)null);
        }
        if (_texture == null || _textureWidth != picture.Width || _textureHeight != picture.Height)
        {
            if (_texture != null)
            {
                SDL3.SDL_DestroyTexture(_texture);
            }
            _texture = SDL3.SDL_CreateTexture(_renderer, SDL_PixelFormat.SDL_PIXELFORMAT_ABGR8888, SDL_TextureAccess.SDL_TEXTUREACCESS_STREAMING, picture.Width, picture.Height);
            (_textureWidth, _textureHeight) = (picture.Width, picture.Height);
        }
        if (_renderer == null || _texture == null)
        {
            throw new InvalidOperationException("SDL renderer: " + SDL3.SDL_GetError());
        }
        fixed (byte* pixels = picture.Rgba)
        {
            SDL3.SDL_UpdateTexture(_texture, null, (nint)pixels, picture.Width * 4);
        }
        SDL3.SDL_RenderClear(_renderer);
        SDL3.SDL_RenderTexture(_renderer, _texture, null, null);
        SDL3.SDL_RenderPresent(_renderer);
    }

    /// <summary>The walking keys held now, as of the last <see cref="PollEvents"/>, by the key map (the key map; the default map is the visible walk's keys).</summary>
    public WalkButtons HeldWalkButtons() => _bindings.Held(IsHeld);

    /// <summary>The safe mode's override key is held now, by the key map.</summary>
    public bool SafeModeOverrideHeld() => _bindings.OverrideHeld(IsHeld);

    /// <inheritdoc />
    public void Dispose()
    {
        if (_texture != null)
        {
            SDL3.SDL_DestroyTexture(_texture);
        }
        if (_renderer != null)
        {
            SDL3.SDL_DestroyRenderer(_renderer);
        }
        SDL3.SDL_DestroyWindow(_window);
        SDL3.SDL_Quit();
    }
}
