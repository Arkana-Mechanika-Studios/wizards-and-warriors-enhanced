using System.Runtime.InteropServices;
using SDL;
using WW.Host.Sdl;

namespace WW.Host.Tests;

/// <summary>
/// The SDL window's keyboard as the game's typed keys (rewrite/public/the project's design notes; the name field of the creation): events pushed into a
/// window on SDL's dummy video driver come out of <c>TakeTyped</c> as the original's key table would give them.
/// </summary>
// new: tests of the window's typed keys, text and right click
[Collection("console")]
public sealed unsafe class SdlWindowKeysTests
{
    private static SdlWindow Open()
    {
        Environment.SetEnvironmentVariable("SDL_VIDEODRIVER", "dummy");
        return new SdlWindow("keys", 64, 48);
    }

    private static void Key(SDL_Scancode scancode, SDL_Keycode key, SDL_Keymod mod = 0, bool repeat = false)
    {
        var e = new SDL_Event();
        e.key.type = SDL_EventType.SDL_EVENT_KEY_DOWN;
        (e.key.scancode, e.key.key, e.key.mod, e.key.down, e.key.repeat) = (scancode, key, mod, true, repeat);
        Assert.True(SDL3.SDL_PushEvent(&e));
    }

    private static string Typed(SdlWindow window)
    {
        Assert.True(window.PollEvents());
        return window.TakeTyped();
    }

    /// <summary>Shift types capitals, digits and punctuation as the original's table has them; Caps Lock flips a letter; Escape, Enter and Backspace come as their codes.</summary>
    [Fact]
    public void KeysTypeWhatTheOriginalsTableGives()
    {
        using var window = Open();
        window.EscapeQuits = false;
        Key(SDL_Scancode.SDL_SCANCODE_Q, SDL_Keycode.SDLK_Q, SDL_Keymod.SDL_KMOD_LSHIFT);
        Key(SDL_Scancode.SDL_SCANCODE_U, SDL_Keycode.SDLK_U);
        Key(SDL_Scancode.SDL_SCANCODE_I, SDL_Keycode.SDLK_I, SDL_Keymod.SDL_KMOD_CAPS);
        Key(SDL_Scancode.SDL_SCANCODE_C, SDL_Keycode.SDLK_C, SDL_Keymod.SDL_KMOD_CAPS | SDL_Keymod.SDL_KMOD_RSHIFT);
        Key(SDL_Scancode.SDL_SCANCODE_1, SDL_Keycode.SDLK_1, SDL_Keymod.SDL_KMOD_LSHIFT);
        Key(SDL_Scancode.SDL_SCANCODE_2, SDL_Keycode.SDLK_2);
        Key(SDL_Scancode.SDL_SCANCODE_APOSTROPHE, SDL_Keycode.SDLK_APOSTROPHE, SDL_Keymod.SDL_KMOD_LSHIFT);
        Key(SDL_Scancode.SDL_SCANCODE_MINUS, SDL_Keycode.SDLK_MINUS, SDL_Keymod.SDL_KMOD_LSHIFT);
        Key(SDL_Scancode.SDL_SCANCODE_SPACE, SDL_Keycode.SDLK_SPACE);
        Key(SDL_Scancode.SDL_SCANCODE_BACKSPACE, SDL_Keycode.SDLK_BACKSPACE);
        Key(SDL_Scancode.SDL_SCANCODE_RETURN, SDL_Keycode.SDLK_RETURN);
        Key(SDL_Scancode.SDL_SCANCODE_ESCAPE, SDL_Keycode.SDLK_ESCAPE);
        Assert.Equal("QuIc!2\"_ \b\r\u001b", Typed(window));
    }

    /// <summary>
    /// v18h: more keys than a frame carries (<see cref="WW.HostApi.TypedKeys.Most"/>) come over the next calls, none lost (v18g: a chat line typed by a
    /// script stopped at 16 characters, the rest dropped by the frame's keys).
    /// </summary>
    [Fact]
    public void KeysPastAFramesComeInTheNextFrames()
    {
        using var window = Open();
        const string Line = "hello all and good morning";
        foreach (var c in Line)
        {
            Key(c == ' ' ? SDL_Scancode.SDL_SCANCODE_SPACE : SDL_Scancode.SDL_SCANCODE_A + (c - 'a'), (SDL_Keycode)c);
        }
        var first = Typed(window);
        Assert.Equal(WW.HostApi.TypedKeys.Most, first.Length);
        Assert.Equal(Line, first + window.TakeTyped() + window.TakeTyped());
    }

    /// <summary>
    /// v18h: a key the player's layout makes a sign types that sign, a letter its letter: on a French keyboard the comma sits at a US M's place and the M at
    /// the US semicolon's, and a chat's "all, ready" typed "allm ready" (v18g); the digits' row stays by place.
    /// </summary>
    [Fact]
    public void ASignTypesAsTheLayoutGivesIt()
    {
        using var window = Open();
        Key(SDL_Scancode.SDL_SCANCODE_M, (SDL_Keycode)',');
        Key(SDL_Scancode.SDL_SCANCODE_SEMICOLON, SDL_Keycode.SDLK_M);
        Key(SDL_Scancode.SDL_SCANCODE_COMMA, (SDL_Keycode)';');
        Key(SDL_Scancode.SDL_SCANCODE_SLASH, (SDL_Keycode)'!');
        Key(SDL_Scancode.SDL_SCANCODE_1, (SDL_Keycode)'&');
        Key(SDL_Scancode.SDL_SCANCODE_PERIOD, SDL_Keycode.SDLK_PERIOD);
        Assert.Equal(",m;!1.", Typed(window));
    }

    /// <summary>Keys the original's table does not have (the arrows, a function key, the numpad's 7) type nothing.</summary>
    [Fact]
    public void KeysOutsideTheTableTypeNothing()
    {
        using var window = Open();
        Key(SDL_Scancode.SDL_SCANCODE_LEFT, SDL_Keycode.SDLK_LEFT);
        Key(SDL_Scancode.SDL_SCANCODE_F5, SDL_Keycode.SDLK_F5);
        Key(SDL_Scancode.SDL_SCANCODE_KP_7, SDL_Keycode.SDLK_KP_7, SDL_Keymod.SDL_KMOD_NUM);
        Assert.Equal("", Typed(window));
    }

    /// <summary>A held key repeats as Windows' key-down messages do, except Enter and Escape (a held Escape would close every screen it opens).</summary>
    [Fact]
    public void AHeldKeyRepeatsButEnterAndEscapeDoNot()
    {
        using var window = Open();
        window.EscapeQuits = false;
        Key(SDL_Scancode.SDL_SCANCODE_BACKSPACE, SDL_Keycode.SDLK_BACKSPACE);
        Key(SDL_Scancode.SDL_SCANCODE_BACKSPACE, SDL_Keycode.SDLK_BACKSPACE, repeat: true);
        Key(SDL_Scancode.SDL_SCANCODE_A, SDL_Keycode.SDLK_A, repeat: true);
        Key(SDL_Scancode.SDL_SCANCODE_RETURN, SDL_Keycode.SDLK_RETURN, repeat: true);
        Key(SDL_Scancode.SDL_SCANCODE_ESCAPE, SDL_Keycode.SDLK_ESCAPE, repeat: true);
        Assert.Equal("\b\ba", Typed(window));
    }

    /// <summary>Text input gives any text the layout made, accents and other scripts too, only while it is on; a right click is seen once.</summary>
    [Fact]
    public void TextInputGivesAnyTextAndARightClickIsSeenOnce()
    {
        using var window = Open();
        window.TextInput(true);
        var text = Marshal.StringToCoTaskMemUTF8("Ünï Çafé 日本語 😀");
        try
        {
            var e = new SDL_Event();
            e.text.type = SDL_EventType.SDL_EVENT_TEXT_INPUT;
            e.text.text = (byte*)text;
            Assert.True(SDL3.SDL_PushEvent(&e));
            var click = new SDL_Event();
            click.button.type = SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN;
            (click.button.button, click.button.down, click.button.x, click.button.y) = (3, true, 12f, 34f);
            Assert.True(SDL3.SDL_PushEvent(&click));
            Assert.True(window.PollEvents());
            Assert.Equal("Ünï Çafé 日本語 😀", window.TakeText());
            Assert.True(window.TakeRightClick());
            Assert.False(window.TakeRightClick());
            Assert.Equal((12, 34), window.MousePixel);
            Assert.Equal("", window.TakeText());
        }
        finally
        {
            Marshal.FreeCoTaskMem(text);
        }
    }

    /// <summary>
    /// 8.17 (the view stops turning): while the look holds the cursor, the pointer stays where the hold took it and the motion still counts, so a long turn has
    /// no edge; let go, the pointer moves again.
    /// </summary>
    [Fact]
    public void AHeldPointerStaysAndItsMotionStillCounts()
    {
        using var window = Open();
        Move(20, 10, 0, 0);
        Assert.True(window.PollEvents());
        window.TakeMouseMotion();
        window.HoldPointer(true);
        Move(63, 10, 43, 0);
        Move(63, 12, 30, 2);
        Assert.True(window.PollEvents());
        Assert.Equal(20, window.MouseX);
        Assert.Equal(((short)73, (short)2), window.TakeMouseMotion());
        window.HoldPointer(false);
        Move(30, 11, 10, 1);
        Assert.True(window.PollEvents());
        Assert.Equal(30, window.MouseX);
    }

    /// <summary>
    /// A right-click look (v18e, issue #4: "the cursor jumps at random positions"): while the look holds the pointer, a button pressed or let go is reported by SDL
    /// at its hidden pointer, which wanders with the hand; the pointer stays where the hold took it all the same, the buttons still count, and when the hold
    /// ends the pointer is where it was before the look, with no motion event needed to put it back.
    /// </summary>
    [Fact]
    public void ARightClickLookLeavesThePointerWhereItWas()
    {
        using var window = Open();
        Move(20, 10, 0, 0);
        Assert.True(window.PollEvents());
        window.HoldPointer(true);
        Move(40, 30, 90, 70);                          // the hand moves: SDL's hidden pointer wanders, the look turns
        Button(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 1, 55f, 41f);
        Button(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 3, 61f, 47f);
        Assert.True(window.PollEvents());
        Assert.Equal((20, 10), (window.MouseX, window.MouseY));
        Assert.True(window.TakeClick());
        Assert.True(window.TakeRightClick());
        Button(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, 3, 63f, 47f);
        Assert.True(window.PollEvents());
        window.HoldPointer(false);
        Assert.Equal((20, 10), (window.MouseX, window.MouseY));
        Assert.True(window.PollEvents());
        Assert.Equal((20, 10), (window.MouseX, window.MouseY));
    }

    [Fact]
    public void MiddleDragBelongsOnlyToTheStrategicCameraAndIsConsumedOnce()
    {
        using var window = Open();
        Move(20, 10, 0, 0);
        Assert.True(window.PollEvents());
        window.EnableOrbit(true);
        Button(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 2, 20, 10);
        Assert.True(window.PollEvents());
        Move(44, 13, 24, 3);
        Button(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, 2, 44, 13);
        Assert.True(window.PollEvents());
        var drag = window.HeldCameraKeys();
        Assert.Equal(24, drag.OrbitPixels);
        Assert.False(drag.Recenter);
        Assert.Equal(0, window.HeldCameraKeys().OrbitPixels);
        Assert.Equal((20, 10), (window.MouseX, window.MouseY));
        Assert.Equal(((short)0, (short)0), window.TakeMouseMotion());
        Assert.Equal(WW.HostApi.PointerButtons.None, window.TakePointer());
        Button(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 2, 20, 10);
        Button(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, 2, 20, 10);
        Assert.True(window.PollEvents());
        Assert.True(window.HeldCameraKeys().Recenter);
        Assert.False(window.HeldCameraKeys().Recenter);
        window.EnableOrbit(false);
        Button(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 2, 20, 10);
        Move(24, 11, 4, 1);
        Assert.True(window.PollEvents());
        Assert.Equal(((short)4, (short)1), window.TakeMouseMotion());
    }

    private static void Button(SDL_EventType type, byte button, float x, float y)
    {
        var e = new SDL_Event();
        e.button.type = type;
        (e.button.button, e.button.down, e.button.x, e.button.y) = (button, type == SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, x, y);
        Assert.True(SDL3.SDL_PushEvent(&e));
    }

    private static void Move(float x, float y, float dx, float dy)
    {
        var e = new SDL_Event();
        e.motion.type = SDL_EventType.SDL_EVENT_MOUSE_MOTION;
        (e.motion.x, e.motion.y, e.motion.xrel, e.motion.yrel) = (x, y, dx, dy);
        Assert.True(SDL3.SDL_PushEvent(&e));
    }
}
