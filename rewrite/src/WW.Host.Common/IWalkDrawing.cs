using WW.Fonts;
using WW.Host.Common.Gpu;
using WW.Host.Common.Ui;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Host.Common;

/// <summary>
/// How the walk's frames are drawn: the GPU renderer (<c>GpuDrawing</c>, the default) or the software renderer (<see cref="SoftwareDrawing"/>, for a machine
/// without a GPU device and for SDL's dummy video driver). Either draws to the window, or without one into a picture for a PNG.
/// </summary>
// new: no original counterpart
internal interface IWalkDrawing : IDisposable
{
    /// <summary>What draws, for the console.</summary>
    string Name { get; }

    /// <summary>
    /// Draws the world from <paramref name="view"/> with the overlay over it and the debug camera's <paramref name="label"/>; returns what is under <paramref name="cursor"/>
    /// (window pixels), or <see cref="ScenePick.None"/>: as the scene's own camera has it, or with <paramref name="pickInView"/> as <paramref name="view"/> has it (the
    /// tactical pick, <see cref="PickSource.Tactical"/>, also used for the follow camera).
    /// </summary>
    int World(in SceneFrame scene, WalkOverlay overlay, in ViewPoint view, string label, (int X, int Y)? cursor, bool pickInView = false);

    /// <summary>Pick again in the last world scene at a new window pixel without presenting another picture.</summary>
    int PickAt((int X, int Y) cursor);

    /// <summary>Draws a 2D screen; <paramref name="cursor"/> is the pointer in window pixels (the skin's pointer and its buttons' "over" state).</summary>
    void Screen(in ScreenFrame screen, (int X, int Y)? cursor = null);

    /// <summary>Draws a movie's picture of the moment over black, scaled to the window, and the subtitle of the moment (null: none) over it (<see cref="MoviePainter"/>).</summary>
    void Movie(TextureImage picture, MovieCaption? caption = null);

    /// <summary>
    /// The skin the interface is drawn with, or null for the plain drawing (the overlay's stand-ins and the screens' boxes). The world's
    /// overlay and the screens go through it; <see cref="Members"/> are the party's panels a screen shows.
    /// </summary>
    SkinPainter? Skin { get; set; }

    /// <summary>
    /// Drawn over the finished interface of each world, screen or movie picture, on the same canvas (the inspect overlay's box, the glitch marker's crosses and note); null:
    /// nothing. Not part of the picture a save or a report keeps (<see cref="ViewPicture"/>).
    /// </summary>
    Action<ICanvas>? Over { get; set; }

    /// <summary>The party's panels for the screens that show them (the world's last overlay's).</summary>
    IReadOnlyList<MemberPanel> Members { get; set; }

    /// <summary>The screen frame's scene (the sheet's small view of the world and the left box's body draw from it); default: none.</summary>
    SceneFrame Scene { get; set; }

    /// <summary>The shown screen's values (a sheet's header and page, the save slots' pictures ...), read from the game after its frame.</summary>
    PanelValues Values { get; set; }

    /// <summary>The 640 x 480 screen's point under a window pixel: by the skin's last placement, else the window stretched over the screen.</summary>
    (int X, int Y) ToScreen(int x, int y, (int Width, int Height) window);

    /// <summary>The last picture drawn without a window, RGBA rows, top row first.</summary>
    (int Width, int Height, byte[] Rgba) Picture { get; }

    /// <summary>
    /// The world can be drawn from a view of its own (the debug cameras and the tactical pick): the GPU renderer can; the software renderer draws the party's view only.
    /// </summary>
    bool DrawsDebugViews => false;

    /// <summary>Level geometry available to the local follow camera.</summary>
    CameraSpace? CameraSpace => null;

    /// <summary>The visible ground at the window pixel in the displayed strategic view.</summary>
    System.Numerics.Vector3? GroundAt(ViewPoint view, (int X, int Y) pixel, (int Width, int Height) size) =>
        CameraSpace?.Ground(Scene, view, pixel, size);

    /// <summary>The picture's gamma, live (the settings change it); the software renderer has none.</summary>
    void SetGamma(float gamma)
    {
    }

    /// <summary>The pictures made without a window are not kept (a benchmark times the drawing, not the copy).</summary>
    void DiscardPictures()
    {
    }

    /// <summary>A line about the GPU's work for the profile; empty for the software renderer.</summary>
    string Counts { get; }

    /// <summary>A frame drawn to the window waits for the display's refresh (the GPU's vsync): the display paces the window's loop.</summary>
    bool WaitsForRefresh => false;

    /// <summary>The last frame's costs for the profile: bytes copied to the GPU, milliseconds waited for a swapchain picture and for the GPU, bytes of textures made so far.</summary>
    (int Uploaded, double PresentMs, double GpuMs, long TextureBytes) Costs => default;

    /// <summary>
    /// The picture last presented (a screen, a movie or the world with its interface) as RGBA rows, top row first, or null before the first picture. The software
    /// renderer's picture is the window's; the GPU renderer draws the canvas again into a picture of the window's size.
    /// </summary>
    // new: not in the original; the problem report's and the marker's picture on every screen
    (int Width, int Height, byte[] Rgba)? Presented() => Picture is { Width: > 0 } last && last.Rgba.Length >= last.Width * last.Height * 4 ? last : null;

    /// <summary>
    /// The world from the scene's camera as a small picture (RGBA rows, top row first) without the interface, for a save's picture of the view; null
    /// where this drawing cannot make one (the software renderer: the save keeps the game's own picture).
    /// </summary>
    byte[]? ViewPicture(in SceneFrame scene, int width, int height) => null;
}
