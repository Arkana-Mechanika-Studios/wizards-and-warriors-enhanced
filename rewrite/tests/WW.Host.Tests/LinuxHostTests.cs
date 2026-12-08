using WW.Host.Sdl;
using WW.Runner.Menus;

namespace WW.Host.Tests;

/// <summary>
/// What the Linux release changes in the host, checked on any system: the SDL3 library looked for beside the program first, then
/// the system's; Direct3D 12 offered only on Windows.
/// </summary>
// new: the Linux release's host choices; replaces nothing in the original
public sealed class LinuxHostTests
{
    [Fact]
    public void OnLinuxTheProgramsOwnSdlIsTriedBeforeTheSystems()
    {
        var program = Path.Combine("opt", "wwe");
        Assert.Equal([Path.Combine(program, "libSDL3.so.0"), "libSDL3.so.0", "libSDL3.so"], SdlLibrary.LinuxCandidates(program));
    }

    [Fact]
    public void Direct3D12IsADriverOnlyOnWindows()
    {
        Assert.Equal(["", "vulkan", "direct3d12"], GpuDrivers.On(windows: true));
        Assert.Equal(["", "vulkan"], GpuDrivers.On(windows: false));
        Assert.Equal(GpuDrivers.On(OperatingSystem.IsWindows()), DisplaySettings.Drivers);
        Assert.Equal(["Automatic", "Vulkan", "Direct3D 12"], GpuDrivers.On(windows: true).Select(GpuDrivers.Label));
    }
}
