using WW.HostApi;
using WW.Launcher;
using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.Runner.Walk;

namespace WW.Host.Common;

/// <summary>
/// What the host-neutral loops (<see cref="MenuHost"/>, <see cref="WalkLoop"/>, <see cref="WalkSession"/>) ask of the host's own libraries: a window, a GPU device and the
/// drawings made on it, the sound device, the launcher's window, a pause and a message box. The SDL host implements it (<c>SdlBackend</c>); a second host would too.
/// </summary>
// new: no original counterpart; the seam between the host-neutral program and a host's libraries
internal interface IHostBackend : IDisposable
{
    /// <summary>Opens the program's window: the settings' size and full screen; <paramref name="forGpu"/>: resizable, at the display's own pixels, for the GPU device to use.</summary>
    IHostWindow OpenWindow(string title, DisplaySettings display, bool forGpu);

    /// <summary>Makes the GPU device for the window; null when it was made, else why it was not (the software renderer then draws). Kept until the backend is disposed.</summary>
    string? StartGpu(IHostWindow window, DisplaySettings display);

    /// <summary>
    /// A drawing of a game's models (none for the menus) in the window: the GPU renderer on the device made by <see cref="StartGpu"/>, else the software renderer, with
    /// the picture's size for the software picture; <paramref name="gamma"/> and the time of day <paramref name="clock"/> (null: the game's) are the renderer's.
    /// </summary>
    IWalkDrawing WindowDrawing(IHostWindow window, SceneAssets assets, IReadOnlyList<string> modelNames, IReadOnlyList<string> bspNames, (int Width, int Height) picture,
        float gamma, int? clock);

    /// <summary>
    /// A drawing without a window, into pictures (the checks' <c>--png</c>, <c>--bench</c> and <c>--ui-pictures</c>): the GPU renderer when the display asks for it and a device can be
    /// made, else the software renderer.
    /// </summary>
    IWalkDrawing PictureDrawing(DisplaySettings display, Func<string, string?> option, WalkGame game, SceneAssets assets, int width, int height);

    /// <summary>A drawing without a window and without a game's models (a movie's pictures, <c>--play-movie --shot-at</c>): the GPU renderer as above, else the software renderer.</summary>
    IWalkDrawing PictureDrawing(DisplaySettings display, SceneAssets assets, int width, int height);

    /// <summary>The sound device and the sounds of the game folder, or silence when <paramref name="mute"/> or where a script or a test runs.</summary>
    IGameSound OpenSound(IGameFiles files, SoundSettings settings, bool mute);

    /// <summary>The launcher's window.</summary>
    ILauncherSurface OpenLauncher(string title);

    /// <summary>Shift is held now, before any window exists (the launcher's setup key).</summary>
    bool ShiftHeld();

    /// <summary>Waits that many milliseconds (a turn of a menu that has nothing to wait for).</summary>
    void Pause(uint milliseconds);

    /// <summary>Shows a message in a box over the window and returns when it is closed.</summary>
    void ShowMessage(IHostWindow window, string title, string text);

    /// <summary>Asks a yes or no question in a box over the window and returns the answer when it is closed (closing the box is a no).</summary>
    bool Ask(IHostWindow window, string title, string question);

    /// <summary>The check <c>--profile-tour</c>: the tour's screens shown in the window for N frames each and timed (<c>TourProfile</c>).</summary>
    void ProfileTour(GameSettings settings, MenuLayout layout, string? skin, string? save, string[] tour, int framesEach, string? csv, string[] only);

    /// <summary>
    /// The check <c>--menu-pictures</c>: each screen of the tour drawn into a PNG file of the folder, without a window, over <paramref name="files"/> (the
    /// settings' game folder with their look mods); <paramref name="gpu"/>: by the GPU renderer; <paramref name="words"/>: the settings' language pack and our
    /// own menus' words in it (null: English).
    /// </summary>
    void TourPictures(GameSettings settings, IGameFiles files, MenuLayout layout, string folder, string? skin, string? save, string[] tour, bool gpu,
        TourWords? words = null);

    /// <summary>The check <c>--pick-compare</c>: the GPU's pick against the software renderer's (<c>PickComparison</c>). A host without a GPU renderer says so.</summary>
    void ComparePicks(WalkGame game, SceneAssets assets, Func<uint, FrameInput> script, uint frames);

    /// <summary>The check <c>--tactical-pick</c>: the tactical pick on the nearest creature, item and door and what their clicks do (<c>TacticalPicks</c>).</summary>
    void CheckTacticalPicks(WalkGame game, SceneAssets assets, CameraMode mode);
}
