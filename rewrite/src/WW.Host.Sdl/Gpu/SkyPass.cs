using System.Numerics;
using SDL;
using WW.Host.Common.Gpu;
using WW.HostApi;
using WW.Runner.Assets;

namespace WW.Host.Sdl.Gpu;

/// <summary>
/// The sky's pass of our renderer (sky.hlsl): the level's panorama band and, in the outdoor sky of spokes 0, 3 and 11, the sun and the moon, their directions by
/// the time of day and their pictures placed as the original's SunMoonDraw_ places them over its sky.
/// </summary>
// orig: SunMoonDraw_ (stars.c); drawn by our own renderer. HandleSky_ (atmos.c) calls it outdoors, above water
// Its blits (menu.c) are drawn by our sky shader (sky.hlsl, Body): the sun's alpha and the fade below the star clip, the moon's mask and its fade:
// orig: D6_Bitmap_AlphaXDraw565_, D6_Bitmap_AlphaXDraw555_ (menu.c): our sky shader's own
// orig: D6_Bitmap_ScaleAlphaXDraw565_, D6_Bitmap_ScaleAlphaXDraw555_ (menu.c): our sky shader's own
// orig: D6_Bitmap_FadeAlphaXDraw565_, D6_Bitmap_FadeAlphaXDraw555_ (menu.c): our sky shader's own
// orig: D6_Bitmap_ScaleFadeAlphaXDraw565_, D6_Bitmap_ScaleFadeAlphaXDraw555_ (menu.c): our sky shader's own
// orig: D6_Bitmap_StencilSunMoon565_, D6_Bitmap_StencilSunMoon555_ (menu.c): our sky shader's own
// orig: D6_Bitmap_ScaleStencilSunMoon565_, D6_Bitmap_ScaleStencilSunMoon555_ (menu.c): our sky shader's own
// orig: D6_Bitmap_DrawAreaM2K_, D6_Bitmap_ScaleDrawAreaM2K_ (menu.c); D6DrawHorizonSKY_'s band is drawn by our sky shader
internal sealed unsafe class SkyPass
{
    private readonly GpuDevice _gpu;
    private readonly SDL_GPUTexture* _band;
    private readonly SceneAssets _assets;
    private readonly (TextureImage Sun, TextureImage Moon)? _pictures;
    private readonly GpuTextures _textures;
    private readonly Dictionary<int, TreeLayer?> _trees = [];
    private readonly SDL_GPUTexture* _stars;

    // a spoke's horizon trees on the GPU: the picture, its rows and how many of them are the top's
    // new: no original counterpart
    private sealed record TreeLayer(nint Texture, int Width, int Rows, int TopRows);

    /// <summary>The sky on <paramref name="gpu"/>: the level's band (or none) and the game's sun and moon made into textures through <paramref name="textures"/>.</summary>
    public SkyPass(GpuDevice gpu, GpuTextures textures, SceneAssets assets, TextureImage? band)
    {
        (_gpu, _assets, _textures) = (gpu, assets, textures);
        _band = band is null ? textures.White : textures.Make(band.Width, band.Height, band.Rgba, mipmaps: false);
        _pictures = assets.SunAndMoon();
        SunTexture = _pictures is var (sun, _) ? textures.Make(sun.Width, sun.Height, sun.Rgba, mipmaps: false) : textures.White;
        MoonTexture = _pictures is var (_, moon) ? textures.Make(moon.Width, moon.Height, moon.Rgba, mipmaps: false) : textures.White;
        // the pictures are uploaded now, before any frame's pass (a texture made inside a pass is not there yet): the forest's drop serves spokes 0 and 3, the palms' spoke 11
        (_trees[0], _trees[11]) = (MakeTrees(0), MakeTrees(11));
        _trees[3] = _trees[0];
        _stars = textures.Make(StarField.MapWidth, StarField.MapHeight, StarField.Map(StarField.Make(), out _), mipmaps: false);
    }

    /// <summary>The sun's picture (white without one: not drawn).</summary>
    public SDL_GPUTexture* SunTexture { get; }

    /// <summary>The moon's picture (white without one: not drawn).</summary>
    public SDL_GPUTexture* MoonTexture { get; }

    /// <summary>Draws the sky behind everything: one triangle over the picture, each pixel's ray picking its colour (sky.hlsl).</summary>
    // orig: D6DrawHorizonSKY_, MakeSkyPal2K555_ (d6spoke.c); our renderer's own panorama shader
    // orig: D6ReadyCanvas_ (d6spoke.c); the sky colour above the band, the trees' fill below (Atmosphere.Look.Zenith, Horizon)
    public void Draw(SDL_GPUCommandBuffer* commands, SDL_GPURenderPass* pass, in ViewPoint view, float aspect, in Atmosphere.Look look, in SceneFrame scene, int clock,
        float gamma)
    {
        var (across, up) = view.HalfTangents(aspect);
        var (sun, moon, rows) = For(scene, view, up, clock);
        var (trees, treeLook) = Trees(scene, view, aspect, look, out var treeTexture);
        // the band hung on the world: a column a 1,024th of a turn, the original's middle column in the view's middle (Sky 2)
        var sky = new SkyUniforms(new Vector4(view.Forward, 0), new Vector4(view.Right * across, 0), new Vector4(view.Up * up, 0), new Vector4(look.Zenith, 1 / gamma),
            new Vector4(look.Horizon, 0), new Vector4(Middle, BandPerStep, look.DayLight, 1), new Vector4(look.BandShift, 0), look.BandDim,
            new Vector4(look.SkyColour, 0), sun, moon, rows, trees, treeLook, StarsOf(scene, look), new Vector4(StarTop(look), 0));
        SDL3.SDL_BindGPUGraphicsPipeline(pass, _gpu.Sky);
        SDL3.SDL_PushGPUFragmentUniformData(commands, 0, (nint)(&sky), (uint)sizeof(SkyUniforms));
        var maps = stackalloc SDL_GPUTextureSamplerBinding[5];
        maps[0] = new SDL_GPUTextureSamplerBinding { texture = _band, sampler = _gpu.Repeat };
        maps[1] = new SDL_GPUTextureSamplerBinding { texture = SunTexture, sampler = _gpu.Clamp };
        maps[2] = new SDL_GPUTextureSamplerBinding { texture = MoonTexture, sampler = _gpu.Clamp };
        maps[3] = new SDL_GPUTextureSamplerBinding { texture = treeTexture, sampler = _gpu.Clamp };
        maps[4] = new SDL_GPUTextureSamplerBinding { texture = _stars, sampler = _gpu.Clamp };
        SDL3.SDL_BindGPUFragmentSamplers(pass, 0, maps, 5);
        SDL3.SDL_DrawGPUPrimitives(pass, 3, 1, 0, 0);
    }

    /// <summary>
    /// The sky shader's sun, moon and rows for a scene seen from <paramref name="view"/> (<paramref name="up"/> the tangent of half its height) at a time of day:
    /// none where the original loads no sun and moon (LoadSkyAndTree_: spokes 0, 3 and 11) or draws none (HandleSky_: inside a building's level).
    /// </summary>
    public (Vector4 Sun, Vector4 Moon, Vector4 Rows) For(in SceneFrame scene, in ViewPoint view, float up, int clock)
    {
        if (_pictures is not var (sun, moon) || scene.InteriorBspId >= 0 || scene.Spoke is not (0 or 3 or 11))
        {
            return (Vector4.Zero, Vector4.Zero, Rows(view, up, 0));
        }
        var ground = _assets.Horizon(scene.Spoke)?.Steady(new SceneVec3(view.Eye.X, view.Eye.Y, view.Eye.Z), Heading(view));
        // the band's rows first: the sun and the moon stand over its horizon
        var rows = Rows(view, up, TreesOf(scene.Spoke)?.Rows ?? 0, ground);
        return (Place(Sun(clock), view, up, sun.Height, rows.X), Place(Moon(clock), view, up, moon.Height, rows.X), rows);
    }

    private TreeLayer? TreesOf(int spoke) => _trees.GetValueOrDefault(spoke);

    /// <summary>The stars' constants for the sky shader: x 1 when they are drawn (a sky outdoors and above the water, the stars' brightness above 0), y the twinkle's frame (a new twinkle every 45 ms of the scene's time: the original's frame).</summary>
    // orig: HandleSky_ (atmos.c); StarsDraw_ outdoors (gBspLevelNum -1), not under water; StarsDraw_ (stars.c): nothing when gStarBrite is 0
    private static Vector4 StarsOf(in SceneFrame scene, in Atmosphere.Look look)
    {
        var shown = scene.InteriorBspId < 0 && !scene.Atmosphere.Underwater && look.Stars > 0;
        return new Vector4(shown ? 1 : 0, scene.TimeMs / OriginalFrameMs % 0x10000, 0, 0);
    }

    // the brightest star's colour, 0 to 1 a channel
    // orig: StarsSetColors_ (stars.c); called by SetSkyColor_ with gSkyColor, gStarColor and gStarBrite
    private static Vector3 StarTop(in Atmosphere.Look look)
    {
        var sky = look.SkyColour * 255f;
        var top = StarField.Brightest(new SceneColor((byte)MathF.Round(sky.X), (byte)MathF.Round(sky.Y), (byte)MathF.Round(sky.Z)), look.Stars);
        return new Vector3(top.R, top.G, top.B) / 255f;
    }

    private TreeLayer? MakeTrees(int spoke) => _assets.TreeDrop(spoke) is { } picture
        ? new TreeLayer((nint)_textures.Make(picture.Image.Width, picture.Image.Height, picture.Image.Rgba, mipmaps: false), picture.Image.Width, picture.Image.Height, picture.TopRows)
        : null;

    /// <summary>
    /// The horizon trees' constants for the sky shader and their texture (white, not drawn, where there are none): x the first column of the picture the view's left
    /// edge shows, y the view's width in rows of a 374-row view, z the rows of the top, w the rows in all (0: none). The look: rgb the fade colour, w its percent.
    /// </summary>
    // orig: D6DrawHorizonTREES_ (d6spoke.c)
    // outdoors and above the water; the first tile starts at column (heading & 0x3FF) * 2 modulo the picture's width, the heading being the camera's yaw in
    // 1,024ths of a turn (Mat3_RotateY_ makes the forward vector (sin, 0, cos) of it)
    private (Vector4 Place, Vector4 Look) Trees(in SceneFrame scene, in ViewPoint view, float aspect, in Atmosphere.Look look, out SDL_GPUTexture* texture)
    {
        if (!look.ShowSky || scene.InteriorBspId >= 0 || scene.Atmosphere.Underwater || scene.Spoke is not (0 or 3 or 11) || TreesOf(scene.Spoke) is not { } layer)
        {
            texture = _textures.White;
            return (Vector4.Zero, Vector4.Zero);
        }
        texture = (SDL_GPUTexture*)layer.Texture;
        var fade = new Vector4(look.FogColour.X, look.FogColour.Y, look.FogColour.Z, look.PaletteFade);
        return (new Vector4(Middle, TreesPerStep(layer.Width), layer.TopRows, layer.Rows), fade);
    }

    // the camera's heading in 1,024ths of a turn (the camera's yaw, cam[22], & 0x3FF)
    private static int Heading(in ViewPoint view) => (int)MathF.Round(Turns(view)) & (Turn - 1);

    /// <summary>The camera's heading in 1,024ths of a turn, not cut: 0 up to 1,024 (the forward (sin, 0, cos) of it).</summary>
    public static float Turns(in ViewPoint view)
    {
        var turns = MathF.Atan2(view.Forward.X, view.Forward.Z) * Turn / MathF.Tau;
        return turns < 0 ? turns + Turn : turns;
    }

    /// <summary>
    /// Sky 2 (play test 9): the backdrop's columns hang on the world. A ray's compass direction as the sky shader finds it (Compass):
    /// in 1,024ths of a turn, 0 up to 1,024, the heading's way.
    /// </summary>
    public static float Compass(Vector3 ray)
    {
        var compass = MathF.Atan2(ray.X, ray.Z) * Turn / MathF.Tau;
        return compass < 0 ? compass + Turn : compass;
    }

    /// <summary>
    /// The band's column a ray shows (the shader's: the floor of its place, half a column on): its compass direction, a column a 1,024th of a turn, so a hill
    /// keeps its compass direction at every heading and pitch, and the view's middle shows the original's middle column (its first column the heading cut,
    /// 220 more in the middle of its 440).
    /// </summary>
    // orig: D6DrawHorizonSKY_ (d6spoke.c); the first column (int)cam[22] & 0x3FF at the view's left edge, a column a pixel (ours: Sky 2)
    public static int BandColumn(Vector3 ray) => (int)MathF.Floor(Middle + (Compass(ray) * BandPerStep) - 0.5f) & (Turn - 1);

    /// <summary>
    /// The horizon trees' columns a 1,024th of a turn for a picture <paramref name="width"/> columns wide: about the original's two (its first column the heading
    /// times 2), made a whole number of pictures a turn so that the strip has no seam.
    /// </summary>
    // orig: D6DrawHorizonTREES_ (d6spoke.c); the first column (heading & 0x3FF) * 2 % width at the view's left edge (ours: Sky 2)
    public static float TreesPerStep(int width) => MathF.Max(1, MathF.Round(2f * Turn / width)) * width / Turn;

    // the band's place at the compass's 0: the original's middle column (220 of 440) shows in the view's middle, plus half a column for the shader's floor
    private const float Middle = (ViewColumns / 2) + 0.5f;

    // the band's columns a 1,024th of a turn: one, as the original's band (1,024 columns) turns once a turn
    private const float BandPerStep = 1f;

    private const int Turn = 1024;                   // the sine table's steps a whole turn (gSin, gCos)
    private const uint OriginalFrameMs = 45;         // the original's frame step (a new Random_ draw a star each frame)
    private const int ViewRows = 374;                // the world view's height the original's pictures and rows are made for (0x176)
    private const int ViewColumns = 440;             // the world view's width there (gWorldView_w): the band's first column is at its left edge

    // D6GetHorizon_: the tree drop's top is its rows and its top's above the horizon's row less 24; the star clip 78 rows above that (h * 78 / 374)
    private const int DropBelowHorizon = 24, StarClipAboveTrees = 78;

    /// <summary>The sun's direction at a time of day (hhmm): a turn of the x-y plane, overhead at noon.</summary>
    // orig: SetSunPosition_, SpaceSphericalVector_ (stars.c); angle (160 * (minutes - 720) / 360 + 1280) % 1024 at elevation 0
    public static Vector3 Sun(int clock) => OnTurn(((160 * ((60 * (clock / 100)) + (clock % 100) - 720) / 360) + 1280) % Turn);

    /// <summary>The moon's direction at a time of day (hhmm): its own faster turn, overhead at midnight.</summary>
    // orig: SetMoonPosition_ (stars.c): minutes before noon count as the next day's; angle (160 * (minutes - 1440) / 240 + 1280) % 1024
    public static Vector3 Moon(int clock)
    {
        var minutes = (60 * (clock / 100)) + (clock % 100);
        minutes += minutes < 720 ? 1440 : 0;
        return OnTurn(((160 * (minutes - 1440) / 240) + 1280) % Turn);
    }

    /// <summary>
    /// A body's place for the sky shader: x, y its middle as the camera's right and up tangents, z its picture's half size in tangents (its rows of a 374-row
    /// view, scaled as the view is), w 1 when it is in front of the camera. Across: the body's direction projected, as the world is (it keeps its place
    /// among the stars and the trees while the view turns). Up: a deviation of ours: the tangent of its height above
    /// the level, over <paramref name="horizon"/> (the band's horizon, <see cref="Rows"/>' x; the level horizon when not given), so the body keeps its
    /// height over the band and the horizon trees at every heading and pitch. The original projects it as a point of the world (below), and on a view
    /// turned or tipped up that moved it up and down against the band, which is drawn flat from the horizon's row: the play test's sun sank into the
    /// band and rose two band heights above it at three headings from one spot. Straight ahead on a level view both are the same place.
    /// </summary>
    // orig: SunMoonDraw_ (stars.c); Camera_TransformVert_ (drawn when z > 1) and Camera_ProjectVert_; the picture scaled by gWorldView_h / 374
    // and centred on the projected point (its row: ours, above)
    public static Vector4 Place(Vector3 direction, in ViewPoint view, float halfTangentUp, int pictureRows, float? horizon = null)
    {
        var facing = Vector3.Dot(direction, view.Forward);
        var level = MathF.Sqrt((direction.X * direction.X) + (direction.Z * direction.Z));
        if (facing <= 0 || level < 1e-6f)
        {
            return Vector4.Zero;
        }
        var rowsPerTangent = ViewRows / 2f / halfTangentUp;
        var over = horizon ?? Rows(view, halfTangentUp, 0).X;
        return new Vector4(Vector3.Dot(direction, view.Right) / facing, over + (direction.Y / level), pictureRows / 2f / rowsPerTangent, 1);
    }

    /// <summary>
    /// The rows for the shader's backdrop and fade: x the horizon's up tangent, y the rows of a 374-row view per tangent, z the star clip (the band's top) in those
    /// rows above the horizon (below it a body fades out in 16 rows). The horizon is <paramref name="ground"/> (<see cref="HorizonGround"/>) as the view sees it;
    /// without it, or with it behind the eye, the level horizon. Looking straight up or down there is no horizon: no clip.
    /// </summary>
    // orig: D6GetHorizon_ (d6spoke.c); the horizon's row is the ground 16384 units ahead projected; gD6TreeHorizonTop is that row + 24 rows less
    // the tree drop's and its top's rows; gD6StarHorizonClip is 78 rows above it (all times gWorldView_h / 374)
    public static Vector4 Rows(in ViewPoint view, float halfTangentUp, int treeDropRows, SceneVec3? ground = null)
    {
        var level = new Vector3(view.Forward.X, 0, view.Forward.Z);
        var rowsPerTangent = ViewRows / 2f / halfTangentUp;
        if (level.LengthSquared() < 1e-6f)
        {
            return new Vector4(0, rowsPerTangent, -1e6f, 0);
        }
        level = Vector3.Normalize(level);
        if (ground is { } at && Vector3.Dot(new Vector3(at.X, at.Y, at.Z) - view.Eye, view.Forward) > 1f)
        {
            level = new Vector3(at.X, at.Y, at.Z) - view.Eye;
        }
        var horizon = Vector3.Dot(level, view.Up) / Vector3.Dot(level, view.Forward);
        return new Vector4(horizon, rowsPerTangent, treeDropRows - DropBelowHorizon + StarClipAboveTrees, 0);
    }

    // SpaceSphericalVector_(0, angle, r): (cos angle, sin angle, 0), the turn in steps of 1/1024
    private static Vector3 OnTurn(int angle) => new(MathF.Cos(angle * MathF.Tau / Turn), MathF.Sin(angle * MathF.Tau / Turn), 0);
}
