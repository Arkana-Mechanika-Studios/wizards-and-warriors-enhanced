using SDL;
using WW.Runner.Menus;

namespace WW.Host.Sdl;

// new: the program's own chord keys as the window takes them: the settings key (Alt-T) and the interface look key (Ctrl-F9) of the key map, on every screen
internal sealed unsafe partial class SdlWindow
{
    // the key map's settings key or interface look key, taken before any screen sees it: the original binds no Alt chord and nothing from F7 to F12
    // (KeyboardOptions_SetDefaults_), so it is not typed, not the walk's T nor the camera's F9. The chord's name is kept for a key row that waits for a key
    private bool TookPauseKey(in SDL_KeyboardEvent key)
    {
        var chord = ChordOf(key);
        var (settings, look) = (_bindings.OpensSettings(chord), _bindings.TogglesLook(chord));
        if (!(settings || look))
        {
            return false;
        }
        if (!key.repeat)
        {
            (_settingsAsked, _lookAsked, _keyName) = (_settingsAsked | settings, _lookAsked | look, chord);
        }
        return true;
    }

    // a key's name with the modifiers held before it (Ctrl+F9, Alt+T: KeySettings.Chord); a modifier key itself, or a key without Ctrl or Alt, by its name alone
    private string ChordOf(in SDL_KeyboardEvent key)
    {
        var name = NameOf(key.scancode);
        if (key.scancode is >= SDL_Scancode.SDL_SCANCODE_LCTRL and <= SDL_Scancode.SDL_SCANCODE_RGUI)
        {
            return name;
        }
        return KeySettings.Chord((key.mod & SDL_Keymod.SDL_KMOD_CTRL) != 0, (key.mod & SDL_Keymod.SDL_KMOD_ALT) != 0, name);
    }

    /// <summary>Whether the key map's settings key (Alt-T) went down since the last call.</summary>
    public bool TakeSettingsAsked()
    {
        var asked = _settingsAsked;
        _settingsAsked = false;
        return asked;
    }

    /// <summary>Whether the key map's interface look key (Ctrl-F9) went down since the last call.</summary>
    public bool TakeLookAsked()
    {
        var asked = _lookAsked;
        _lookAsked = false;
        return asked;
    }
}
