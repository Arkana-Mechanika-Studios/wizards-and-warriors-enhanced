using System.Reflection;
using SDL;

namespace WW.Host.Sdl;

// new: no original counterpart; the program's icon in its windows (the game's and the launcher's), on Windows and Linux alike
/// <summary>
/// The window icon: the 256 px PNG of rewrite/packaging/icon (the user's own art), embedded in this assembly as <c>icon.png</c>, decoded by SDL and set on a window.
/// Windows shows the exe's own icon in Explorer; this is the one the title bar, the taskbar and the Alt+Tab list show for the running window, and the only one
/// Linux has (the window manager's). A missing or undecodable icon leaves the window as it was: the icon is decoration, never a reason to stop.
/// </summary>
internal static unsafe class WindowIcon
{
    /// <summary>Sets <paramref name="window"/>'s icon; false (and the window unchanged) if the picture is not embedded or SDL cannot decode it.</summary>
    public static bool Apply(SDL_Window* window)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("icon.png");
        if (stream is null || window == null)
        {
            return false;
        }
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        fixed (byte* data = bytes)
        {
            // SDL_LoadPNG_IO reads the memory whole inside this call (and closes the stream), so the pinned array outlives it
            var io = SDL3.SDL_IOFromConstMem((nint)data, (nuint)bytes.Length);
            if (io == null)
            {
                return false;
            }
            var surface = SDL3.SDL_LoadPNG_IO(io, true);
            if (surface == null)
            {
                return false;
            }
            var done = SDL3.SDL_SetWindowIcon(window, surface);
            SDL3.SDL_DestroySurface(surface);
            return done;
        }
    }
}
