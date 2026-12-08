namespace WW.Runner.Menus;

/// <summary>
/// The GPU drivers the settings offer by system (<see cref="DisplaySettings.Drivers"/>): Direct3D 12 only on Windows; elsewhere (Linux) Vulkan alone, so a
/// Direct3D 12 in a settings file brought from Windows is reported and replaced by the default.
/// </summary>
// new: replaces the original's list of its DirectDraw drivers (GraphicsOptions_Update_, config.c); this product's GPU renderer runs on SDL_GPU
public static class GpuDrivers
{
    /// <summary>The drivers of a system; empty: SDL's choice (Vulkan where it runs).</summary>
    public static IReadOnlyList<string> On(bool windows) => windows ? ["", "vulkan", "direct3d12"] : ["", "vulkan"];

    /// <summary>A driver's name in the options screen.</summary>
    public static string Label(string driver) => driver switch { "" => "Automatic", "vulkan" => "Vulkan", "direct3d12" => "Direct3D 12", _ => driver };
}
