using System.Diagnostics;
using SDL;
using WW.Host.Common;

namespace WW.Host.Sdl;

// new: an input script's steps given to the window as its own events (--input-script FILE; WindowScript): a check drives two programs of a session at once
// without a person
internal sealed unsafe partial class SdlWindow
{
    /// <summary>The script this window plays (<c>--input-script FILE</c>), null for none; the backend gives it to the run's first window (SdlBackend.Scripts).</summary>
    internal WindowScript? Script { private get; init; }

    private readonly Stopwatch _scriptClock = Stopwatch.StartNew();
    private readonly HashSet<SDL_Scancode> _scriptHeld = [];     // the keys a script holds down (SDL's keyboard state does not know them)
    private long _followAt;                                      // when the script's file is read again for lines added to it
    private const long FollowMs = 200;

    /// <summary>Reads the window's waiting events. Returns false when the user closed the window (or pressed Escape, while <see cref="EscapeQuits"/>).</summary>
    public bool PollEvents()
    {
        var keepGoing = ScriptedEvents();
        SDL_Event e;
        while (SDL3.SDL_PollEvent(&e))
        {
            keepGoing &= HandleEvent(e);
        }
        return keepGoing;
    }

    // the script's steps due now, handled as SDL's events; false when one ended the window's loop
    private bool ScriptedEvents()
    {
        var keepGoing = true;
        if (Script is not null && _scriptClock.ElapsedMilliseconds >= _followAt)
        {
            _followAt = _scriptClock.ElapsedMilliseconds + FollowMs;
            Script.Follow();
        }
        foreach (var step in Script?.Due(_scriptClock.ElapsedMilliseconds) ?? [])
        {
            foreach (var e in EventsOf(step))
            {
                keepGoing &= HandleEvent(e);
            }
        }
        return keepGoing;
    }

    // a step's events: the pointer moved there and the button down and up (or one of them); a key down, up or both; each typed character's key pressed (Shift as its mods)
    private List<SDL_Event> EventsOf(WindowStep step)
    {
        var events = new List<SDL_Event>();
        switch (step.Action)
        {
            case "move":
                events.Add(Motion(step.X, step.Y));
                break;
            case "click" or "rclick":
                events.Add(Motion(step.X, step.Y));
                var button = step.Action == "click" ? LeftButton : RightButton;
                events.Add(Button(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, button, step.X, step.Y));
                events.Add(Button(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, button, step.X, step.Y));
                break;
            case "hold" or "release":
                events.Add(Motion(step.X, step.Y));
                events.Add(Button(step.Action == "hold" ? SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN : SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, LeftButton, step.X, step.Y));
                break;
            case "down" or "up" or "press":
                var code = SDL3.SDL_GetScancodeFromName(step.Text);
                if (step.Action != "up")
                {
                    _scriptHeld.Add(code);
                    events.Add(Key(SDL_EventType.SDL_EVENT_KEY_DOWN, code, SDL_Keymod.SDL_KMOD_NONE));
                }
                if (step.Action != "down")
                {
                    _scriptHeld.Remove(code);
                    events.Add(Key(SDL_EventType.SDL_EVENT_KEY_UP, code, SDL_Keymod.SDL_KMOD_NONE));
                }
                break;
            case "type":
                foreach (var c in step.Text)
                {
                    SDL_Keymod mod;
                    var typed = SDL3.SDL_GetScancodeFromKey((SDL_Keycode)char.ToLowerInvariant(c), &mod);
                    mod = char.IsUpper(c) ? SDL_Keymod.SDL_KMOD_LSHIFT : mod;
                    events.Add(Key(SDL_EventType.SDL_EVENT_KEY_DOWN, typed, mod));
                    events.Add(Key(SDL_EventType.SDL_EVENT_KEY_UP, typed, mod));
                }
                break;
            default:
                Console.WriteLine($"input: mark {step.Text}");    // a tool takes the window's picture now
                break;
        }
        return events;
    }

    private static SDL_Event Motion(int x, int y)
    {
        var e = default(SDL_Event);
        e.type = (uint)SDL_EventType.SDL_EVENT_MOUSE_MOTION;
        (e.motion.x, e.motion.y) = (x, y);
        return e;
    }

    private static SDL_Event Button(SDL_EventType type, byte button, int x, int y)
    {
        var e = default(SDL_Event);
        e.type = (uint)type;
        (e.button.button, e.button.down, e.button.clicks, e.button.x, e.button.y) = (button, type == SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 1, x, y);
        return e;
    }

    private static SDL_Event Key(SDL_EventType type, SDL_Scancode code, SDL_Keymod mod)
    {
        var e = default(SDL_Event);
        e.type = (uint)type;
        e.key.scancode = code;
        e.key.key = SDL3.SDL_GetKeyFromScancode(code, SDL_Keymod.SDL_KMOD_NONE, false);
        e.key.mod = mod;
        e.key.down = type == SDL_EventType.SDL_EVENT_KEY_DOWN;
        e.key.timestamp = SDL3.SDL_GetTicksNS();
        return e;
    }
}
