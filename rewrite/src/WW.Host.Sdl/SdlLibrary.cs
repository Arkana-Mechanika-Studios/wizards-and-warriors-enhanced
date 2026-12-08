using System.Reflection;
using System.Runtime.InteropServices;

namespace WW.Host.Sdl;

// new: which SDL3 library the program loads on Linux, after Darklands Restoration's SdlNative.ResolveLibrary (the user's own code, GPL-3): rewrite/PROVENANCE.md
/// <summary>
/// The SDL3 library on Linux: the <c>libSDL3.so.0</c> beside the program first (the release's own, built by packaging/build_sdl3.sh from the source
/// of the Windows SDL3.dll), then the system's (<c>libSDL3.so.0</c>, the soname SDL 3 installs; deleting the program's copy makes the system's the one used).
/// On Windows nothing changes: <c>SDL3.dll</c> beside the program is found by .NET's own search. Must run before the first SDL call.
/// </summary>
internal static class SdlLibrary
{
    /// <summary>The library's name in the bindings (ppy.SDL3-CS's imports).</summary>
    private const string ImportName = "SDL3";

    /// <summary>The names tried on Linux, in order: the program's copy, then the system's.</summary>
    internal static IEnumerable<string> LinuxCandidates(string programFolder) =>
        [Path.Combine(programFolder, "libSDL3.so.0"), "libSDL3.so.0", "libSDL3.so"];

    /// <summary>Points the bindings' imports at the program's or the system's SDL3 (not on Windows or macOS).</summary>
    public static void Use()
    {
        if (OperatingSystem.IsWindows() || OperatingSystem.IsMacOS())
        {
            return;
        }
        NativeLibrary.SetDllImportResolver(typeof(SDL.SDL3).Assembly, Resolve);
    }

    private static IntPtr Resolve(string name, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (name != ImportName)
        {
            return IntPtr.Zero;
        }
        foreach (var candidate in LinuxCandidates(AppContext.BaseDirectory))
        {
            if (NativeLibrary.TryLoad(candidate, out var handle))
            {
                return handle;
            }
        }
        Console.Error.WriteLine("SDL3 could not be loaded: neither libSDL3.so.0 beside the program nor the system's. Keep the release's libSDL3.so.0 beside "
            + "WizardsAndWarriorsEnhanced, or install SDL 3 (Debian/Ubuntu 25.04 and later: sudo apt install libsdl3-0; Arch: sudo pacman -S sdl3; Fedora: sudo dnf install SDL3).");
        return IntPtr.Zero;
    }
}
