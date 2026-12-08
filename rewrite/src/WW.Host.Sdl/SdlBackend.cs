using SDL;
using WW.Host.Sdl.Audio;
using WW.Host.Sdl.Gpu;
using WW.HostApi;
using WW.Launcher;
using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.Runner.Walk;

namespace WW.Host.Sdl;

/// <summary>
/// The SDL host's libraries behind <see cref="IHostBackend"/>: the SDL window, the SDL_GPU device and the drawings made on it, SDL's audio device, the launcher's
/// window, SDL's pause and message box, and the checks that need the GPU renderer.
/// </summary>
// new: no original counterpart; what the host-neutral loops (WW.Host.Common) ask of SDL
internal sealed unsafe class SdlBackend : IHostBackend
{
    private GpuDevice? _gpu;

    /// <inheritdoc />
    public IHostWindow OpenWindow(string title, DisplaySettings display, bool forGpu)
    {
        if (display.GpuDriver.Length > 0)
        {
            SDL3.SDL_SetHint(SDL3.SDL_HINT_GPU_DRIVER, display.GpuDriver);
        }
        return new SdlWindow(title, display.Width, display.Height, forGpu, display.Fullscreen);
    }

    /// <inheritdoc />
    public string? StartGpu(IHostWindow window, DisplaySettings display)
    {
        _gpu = GpuDevice.TryCreate(((SdlWindow)window).Handle, display.Msaa, display.Vsync, out var why);
        return _gpu is null ? why : null;
    }

    /// <inheritdoc />
    public IWalkDrawing WindowDrawing(IHostWindow window, SceneAssets assets, IReadOnlyList<string> modelNames, IReadOnlyList<string> bspNames, (int Width, int Height) picture,
        float gamma, int? clock) =>
        _gpu is not null
            ? new GpuDrawing(_gpu, assets, modelNames, bspNames, picture.Width, picture.Height, gamma, clock, ownsDevice: false)
            : new SoftwareDrawing(window, new SceneRenderer(assets, modelNames, bspNames), new Framebuffer(picture.Width, picture.Height));

    /// <inheritdoc />
    // The drawing asked for: the GPU renderer (into pictures), or the software renderer when asked or when no GPU device can be made.
    public IWalkDrawing PictureDrawing(DisplaySettings display, Func<string, string?> option, WalkGame game, SceneAssets assets, int width, int height)
    {
        if (display.Renderer != "cpu")
        {
            StartVideo();
            if (GpuDevice.TryCreate(null, display.Msaa, display.Vsync, out var why) is { } gpu)
            {
                // --clock HHMM: the air drawn at that time of day (a look only: the game's clock is the game's)
                return new GpuDrawing(gpu, assets, game.ModelNames, game.BspNames, width, height, display.Gamma, int.TryParse(option("--clock"), out var clock) ? clock : null);
            }
            Console.WriteLine($"no GPU renderer: {why}; the software renderer draws");
        }
        return new SoftwareDrawing(null, new SceneRenderer(assets, game.ModelNames, game.BspNames), new Framebuffer(width, height));
    }

    /// <inheritdoc />
    public IGameSound OpenSound(IGameFiles files, SoundSettings settings, bool mute) => SoundPlayer.Open(files, settings, mute);

    /// <inheritdoc />
    public ILauncherSurface OpenLauncher(string title) => new SdlLauncherSurface(title);

    /// <inheritdoc />
    public bool ShiftHeld() => StartKeys.ShiftHeld();

    /// <inheritdoc />
    public void Pause(uint milliseconds) => SDL3.SDL_Delay(milliseconds);

    /// <inheritdoc />
    public void ShowMessage(IHostWindow window, string title, string text) =>
        SDL3.SDL_ShowSimpleMessageBox(SDL_MessageBoxFlags.SDL_MESSAGEBOX_INFORMATION, title, BoxText.Wrapped(text), ((SdlWindow)window).Handle);

    /// <inheritdoc />
    public bool Ask(IHostWindow window, string title, string question)
    {
        // SDL wants zero-ended UTF-8 texts that stay put while the box is open
        static byte[] Utf8(string text) => System.Text.Encoding.UTF8.GetBytes(text + "\0");
        byte[] titleText = Utf8(title), questionText = Utf8(BoxText.Wrapped(question)), yes = Utf8("Yes"), no = Utf8("No");
        fixed (byte* titlePointer = titleText, questionPointer = questionText, yesPointer = yes, noPointer = no)
        {
            // Enter answers the first button (Yes); Escape the second (No)
            var buttons = stackalloc SDL_MessageBoxButtonData[2];
            buttons[0] = new SDL_MessageBoxButtonData { flags = SDL_MessageBoxButtonFlags.SDL_MESSAGEBOX_BUTTON_RETURNKEY_DEFAULT, buttonID = 1, text = yesPointer };
            buttons[1] = new SDL_MessageBoxButtonData { flags = SDL_MessageBoxButtonFlags.SDL_MESSAGEBOX_BUTTON_ESCAPEKEY_DEFAULT, buttonID = 0, text = noPointer };
            var box = new SDL_MessageBoxData { flags = SDL_MessageBoxFlags.SDL_MESSAGEBOX_INFORMATION, window = ((SdlWindow)window).Handle, title = titlePointer, message = questionPointer,
                numbuttons = 2, buttons = buttons };
            var answer = 0;
            return SDL3.SDL_ShowMessageBox(&box, &answer) && answer == 1;
        }
    }

    /// <inheritdoc />
    public void ProfileTour(GameSettings settings, MenuLayout layout, string? skin, string? save, string[] tour, int framesEach, string? csv, string[] only) =>
        TourProfile.Run(settings, layout, skin, save, tour, framesEach, csv, only);

    /// <inheritdoc />
    public void TourPictures(GameSettings settings, MenuLayout layout, string folder, string? skin, string? save, string[] tour, bool gpu) =>
        Sdl.TourPictures.Draw(settings, layout, folder, skin, save, tour, gpu);

    /// <inheritdoc />
    public void ComparePicks(WalkGame game, SceneAssets assets, Func<uint, FrameInput> script, uint frames)
    {
        StartVideo();
        using var gpu = GpuDevice.TryCreate(null, 1, true, out var why) ?? throw new InvalidOperationException("no GPU device: " + why);
        PickComparison.Run(game, assets, gpu, script, frames);
    }

    /// <inheritdoc />
    public void CheckTacticalPicks(WalkGame game, SceneAssets assets, CameraMode mode)
    {
        StartVideo();
        using var gpu = GpuDevice.TryCreate(null, 1, true, out var why);
        if (gpu is null)
        {
            Console.WriteLine("no GPU device: " + why);
            return;
        }
        TacticalPicks.Run(game, assets, gpu, mode == CameraMode.Party ? CameraMode.Overhead : mode);
    }

    // SDL's video system for a GPU device that has no window (pictures, checks)
    private static void StartVideo()
    {
        if (!SDL3.SDL_Init(SDL_InitFlags.SDL_INIT_VIDEO))
        {
            Console.WriteLine("SDL_Init: " + SDL3.SDL_GetError());
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _gpu?.Dispose();
        _gpu = null;
    }
}
