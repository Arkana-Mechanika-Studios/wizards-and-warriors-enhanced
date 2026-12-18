using System.Numerics;
using SDL;
using WW.HostApi;
using WW.Host.Common;
using WW.Runner.Assets;

namespace WW.Host.Sdl.Gpu;

// new: the frame's air for the GPU renderer: the sky's pass, the world shader's per-frame constants (fog, far plane, lights) and a model's light level
internal sealed unsafe partial class GpuRenderer
{
    /// <summary>The view distance in tiles a recorded scene was played with (<see cref="Atmosphere.RecordedViewDistance"/>).</summary>
    public int RecordedViewDistance
    {
        get => _atmosphere.RecordedViewDistance;
        set => _atmosphere.RecordedViewDistance = value;
    }

    private Atmosphere.Look WorldLook(in SceneFrame scene, in ViewPoint display)
    {
        var look = _atmosphere.For(scene, Clock);
        // A cutaway on an outdoor map should have the same dark surround as a dungeon.
        return display.Subject?.Strategy?.Room is null ? look : look with { Clear = Vector3.Zero, ShowSky = false };
    }

    private void DrawSky(SDL_GPUCommandBuffer* commands, SDL_GPURenderPass* pass, in ViewPoint view, float aspect, in Atmosphere.Look look, in SceneFrame scene) =>
        _skyPass.Draw(commands, pass, view, aspect, look, scene, Clock ?? scene.Atmosphere.WorldClock, Gamma);

    // How far a pass draws, all round the eye: where the game has a far plane (its distance follows the view distance, gViewDist x 1,024), as far as that
    // plane reaches at our view's corners; without one, the fog's end
    private static float Reach(in Atmosphere.Look look, in ViewPoint view, float aspect) => look.Far > 0 ? view.Reach(look.Far, aspect) : look.Farthest;

    // the fog's tables, built anew a quarter a frame after the fog changes (FogTables)
    private readonly FogTables _fogTables = new();

    // Keep the floor and ceiling pairs out of the small Vulkan uniform buffer.
    // One streaming texture serves both the world and the independent pick pass.
    private TextureImage? _floorImage;
    private SDL_GPUTexture* _floorTexture;

    private void PrepareFloor(StrategicRoom? room)
    {
        _floorTexture = _textures.White;
        if (room is null)
        {
            return;
        }
        var image = _floorImage ??= new TextureImage(StrategicRoom.Size, StrategicRoom.Size, new byte[room.Columns.Length * 4]);
        for (var i = 0; i < room.Columns.Length; i++)
        {
            var pair = room.Columns[i];
            image.Rgba[i * 4] = (byte)pair;
            image.Rgba[i * 4 + 1] = (byte)(pair >> 8);
            image.Rgba[i * 4 + 2] = (byte)(pair >> 16);
            image.Rgba[i * 4 + 3] = (byte)(pair >> 24);
        }
        _floorTexture = _textures.Changing(image, int.MinValue);
    }

    private void BindFloor(SDL_GPURenderPass* pass)
    {
        var floor = new SDL_GPUTextureSamplerBinding { texture = _floorTexture, sampler = _gpu.Nearest };
        SDL3.SDL_BindGPUFragmentSamplers(pass, 0, &floor, 1);
    }

    // the world shader's constants for a pass seen from `view`: the fog (world.hlsl's FogAmount: depths along the view's forward) and its tables, brought to the
    // scene's time unless `world` is false (a screen's model, no fog), the far plane, the lights near
    private void PushFrame(SDL_GPUCommandBuffer* commands, in SceneFrame scene, in Atmosphere.Look look, in ViewPoint view, float aspect, bool world = true)
    {
        _lightHeld = scene.Atmosphere.SpriteLightHeld;
        if (world)
        {
            _fogTables.Advance(scene.TimeMs, look.FogColour);
        }
        var focus = view.Subject?.Strategy;
        var lights = _lights.Find(scene, focus?.Eye ?? view.Eye, scene.TimeMs);
        var fogOffset = focus is { } member ? Vector3.Distance(view.Eye, member.Eye) * member.Amount : 0;
        var frame = new FrameUniforms
        {
            FogColour = look.FogColour,
            Fog = new Vector4(look.FogStart, look.FogEnd, look.DayLight, lights.Count),
            Eye = new Vector4(view.Eye, fogOffset),
            // orig: Card_StoreTWaterPoly_ (cardctrl.c) modulates the texture with 0xC0C080.
            WaterDeep = new Vector4(192f / 255, 192f / 255, 128f / 255, 0.5f),
            Output = new Vector4(1 / Gamma, 0, 0, 0),
            ViewAxis = new Vector4(view.Forward, look.Far > 0 ? Reach(look, view, aspect) : 0),
            Edge = new Vector4(look.Horizon, look.Far),
        };
        frame.SetRoom(focus?.Room);
        for (var t = 0; t < PixelFog.Tables; t++)
        {
            var fog = world ? _fogTables.Table(t) : look.FogColour;
            (frame.FogTable[t * 4], frame.FogTable[(t * 4) + 1], frame.FogTable[(t * 4) + 2], frame.FogTable[(t * 4) + 3]) = (fog.X, fog.Y, fog.Z, fog.W);
        }
        var (building, buildFog, built) = world ? _fogTables.Building : (-1, default, 0);
        (frame.FogBuild, frame.FogBuilt) = (buildFog, new Vector4(building, built, 0, 0));
        for (var k = 0; k < lights.Count; k++)
        {
            var (at, reach, colour, _) = lights[k];
            (frame.LightPlace[k * 4], frame.LightPlace[(k * 4) + 1], frame.LightPlace[(k * 4) + 2], frame.LightPlace[(k * 4) + 3]) = (at.X, at.Y, at.Z, reach);
            (frame.LightColour[k * 4], frame.LightColour[(k * 4) + 1], frame.LightColour[(k * 4) + 2]) = (colour.X, colour.Y, colour.Z);
        }
        SDL3.SDL_PushGPUFragmentUniformData(commands, 0, (nint)(&frame), (uint)sizeof(FrameUniforms));
    }

    // The pick pass can run independently, including just after an interface draw.
    private static void PushPickRoom(SDL_GPUCommandBuffer* commands, in ViewPoint view)
    {
        var frame = new FrameUniforms();
        if (view.Subject?.Strategy is { } focus)
        {
            var canopy = focus.Room is null ? Vector3.Distance(view.Eye, focus.Eye) * focus.Amount : 0;
            frame.Eye = new Vector4(view.Eye, canopy);
            frame.ViewAxis = new Vector4(view.Forward, 0);
        }
        frame.SetRoom(view.Subject?.Strategy?.Room);
        SDL3.SDL_PushGPUFragmentUniformData(commands, 0, (nint)(&frame), (uint)sizeof(FrameUniforms));
    }

    // A model's shade row, 0 to 31: a negative light is a fixed row of its own (the trees RenderTile_ lights from their tile), else the light and the point light;
    // not faded by depth (per-pixel colouring keeps the light: the fog is FogAmount's)
    // orig: Part_Draw_ (model.c); its software path's face light (the light and point light bytes, kept within 0 to 31): SpriteLight.Level; a
    // FULLBRIGHT object (+0x75 bit 1) at row 31, its faces and its sprites
    private int ModelLevel(in SceneObject o) => SpriteLight.Level(o.Light, o.PointLight, o.FullyLit, 0f, 0f, 0f, perPixel: true, held: _lightHeld);

    // the frame's rules hold the light to its range (SceneAtmosphere.SpriteLightHeld: switch 1.1.25, Fixed)
    private bool _lightHeld;
}
