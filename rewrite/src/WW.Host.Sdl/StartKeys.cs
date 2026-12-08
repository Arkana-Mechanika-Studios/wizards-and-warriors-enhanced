using System.Runtime.InteropServices;
using SDL;

namespace WW.Host.Sdl;

// new: whether Shift is held as the program starts (the launcher's way in), after Darklands Restoration's StartKeys.ShiftHeldBeforeWindow
/// <summary>The keys held as the program starts.</summary>
internal static partial class StartKeys
{
    private const int VkShift = 0x10;

    /// <summary>Shift is held now: Windows' key state before any window exists; elsewhere SDL's modifier state after its events are read once.</summary>
    public static bool ShiftHeld()
    {
        if (OperatingSystem.IsWindows())
        {
            return (GetAsyncKeyState(VkShift) & 0x8000) != 0;
        }
        if (!SDL3.SDL_Init(SDL_InitFlags.SDL_INIT_VIDEO))
        {
            return false;
        }
        SDL3.SDL_PumpEvents();
        return (SDL3.SDL_GetModState() & SDL_Keymod.SDL_KMOD_SHIFT) != 0;
    }

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int key);
}
