using System.Reflection;
using System.Text;
using SDL;

namespace WW.Host.Sdl.Gpu;

/// <summary>
/// The host's GPU: an SDL_GPU device (Direct3D 12 with shaders in DXIL, or Vulkan with shaders in SPIR-V), the window's swapchain if there is a window, the samplers, and the pipelines every pass draws
/// with. One device serves the 3D world and the 2D canvas (the overlay, the screens). <see cref="TryCreate"/> says why when there is no device; the host then
/// draws with the software renderer.
/// </summary>
// new: no original counterpart; replaces the original's Direct3D/DirectDraw set-up for our own renderer
internal sealed unsafe class GpuDevice : IDisposable
{
    /// <summary>The depth format of every pass.</summary>
    public const SDL_GPUTextureFormat DepthFormat = SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_D32_FLOAT;

    /// <summary>The pick pass's colour format: one code a pixel.</summary>
    public const SDL_GPUTextureFormat PickFormat = SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_R32_UINT;

    private readonly List<nint> _shaders = [];

    private GpuDevice(SDL_GPUDevice* device, SDL_Window* window, SDL_GPUTextureFormat colour, SDL_GPUSampleCount samples, SDL_GPUShaderFormat format)
    {
        Device = device;
        ShaderFormat = format;
        Window = window;
        ColorFormat = colour;
        Samples = samples;
        Driver = SDL3.SDL_GetGPUDeviceDriver(device) ?? "?";
        Repeat = Sampler(SDL_GPUFilter.SDL_GPU_FILTER_LINEAR, SDL_GPUSamplerAddressMode.SDL_GPU_SAMPLERADDRESSMODE_REPEAT, anisotropy: 8);
        Clamp = Sampler(SDL_GPUFilter.SDL_GPU_FILTER_LINEAR, SDL_GPUSamplerAddressMode.SDL_GPU_SAMPLERADDRESSMODE_CLAMP_TO_EDGE, anisotropy: 0);
        Nearest = Sampler(SDL_GPUFilter.SDL_GPU_FILTER_NEAREST, SDL_GPUSamplerAddressMode.SDL_GPU_SAMPLERADDRESSMODE_CLAMP_TO_EDGE, anisotropy: 0);
        var world = Shader("world", "VSMain", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX, 0, 2);
        var water = Shader("world", "VSWater", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX, 0, 2);
        var surface = Shader("world", "PSMain", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, 3, 2);
        var room = Shader("world", "PSRoom", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, 3, 2);
        var waterSurface = Shader("world", "PSWater", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, 2, 2);
        var pick = Shader("world", "PSPick", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, 2, 2);
        var skyVertex = Shader("sky", "VSSky", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX, 0, 0);
        var sky = Shader("sky", "PSSky", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, 5, 1);
        var canvasVertex = Shader("canvas", "VSCanvas", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX, 0, 1);
        var canvas = Shader("canvas", "PSCanvas", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, 1, 0);
        var sharp = Shader("canvas", "PSSharp", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, 1, 0);
        var fsr = Shader("fsr", "PSFsr", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, 1, 0);
        var builder = new PipelineBuilder(device);
        Opaque = builder.Create(world, surface, VertexKind.World, colour, samples, Depth.TestAndWrite, blend: false, alphaToCoverage: false);
        Room = builder.Create(world, room, VertexKind.World, colour, samples, Depth.TestAndWrite, blend: false, alphaToCoverage: false);
        var coverage = samples != SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1;
        Masked = builder.Create(world, surface, VertexKind.World, colour, samples, Depth.TestAndWrite, blend: false, alphaToCoverage: coverage);
        RoomMasked = builder.Create(world, room, VertexKind.World, colour, samples, Depth.TestAndWrite, blend: false, alphaToCoverage: coverage);
        Translucent = builder.Create(world, surface, VertexKind.World, colour, samples, Depth.Test, blend: true, alphaToCoverage: false);
        Water = builder.Create(water, waterSurface, VertexKind.World, colour, samples, Depth.Test, blend: true, alphaToCoverage: false);
        Sky = builder.Create(skyVertex, sky, VertexKind.None, colour, samples, Depth.None, blend: false, alphaToCoverage: false);
        Pick = builder.Create(world, pick, VertexKind.World, PickFormat, SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1, Depth.TestAndWrite, blend: false, alphaToCoverage: false);
        Canvas = builder.Create(canvasVertex, canvas, VertexKind.Canvas, colour, SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1, Depth.None, blend: true, alphaToCoverage: false, depthTarget: false);
        CanvasSubtract = builder.Create(canvasVertex, canvas, VertexKind.Canvas, colour, SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1, Depth.None, blend: false, alphaToCoverage: false,
            depthTarget: false, subtract: true);
        CanvasSharp = builder.Create(canvasVertex, sharp, VertexKind.Canvas, colour, SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1, Depth.None, blend: true, alphaToCoverage: false, depthTarget: false);
        CanvasFsr = builder.Create(canvasVertex, fsr, VertexKind.Canvas, colour, SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1, Depth.None, blend: true, alphaToCoverage: false, depthTarget: false);
        foreach (var shader in _shaders)
        {
            SDL3.SDL_ReleaseGPUShader(device, (SDL_GPUShader*)shader);
        }
        _shaders.Clear();
    }

    /// <summary>The device.</summary>
    public SDL_GPUDevice* Device { get; }

    /// <summary>The window it presents to; null when it only draws pictures to files.</summary>
    public SDL_Window* Window { get; }

    /// <summary>The colour format of the pictures (the swapchain's).</summary>
    public SDL_GPUTextureFormat ColorFormat { get; }

    /// <summary>Samples a pixel of the world's picture (anti-aliasing).</summary>
    public SDL_GPUSampleCount Samples { get; }

    /// <summary>The driver SDL chose (direct3d12 or vulkan on this machine; <c>--gpu-driver</c> asks for one).</summary>
    public string Driver { get; }

    /// <summary>How the window's pictures are presented (vsync, immediate, mailbox), for the console.</summary>
    public string PresentMode { get; private init; } = "no window";

    /// <summary>A frame shown in the window waits for the display's refresh (vsync): the window's loops need no rest of their own.</summary>
    public bool WaitsForRefresh { get; private init; }

    /// <summary>The shaders' format the driver takes: DXIL (Direct3D 12) or SPIR-V (Vulkan).</summary>
    public SDL_GPUShaderFormat ShaderFormat { get; }

    /// <summary>Linear, mipmapped, anisotropic, repeating: textures.</summary>
    public SDL_GPUSampler* Repeat { get; }

    /// <summary>Linear, clamped: lightmaps, the sky band.</summary>
    public SDL_GPUSampler* Clamp { get; }

    /// <summary>Nearest, clamped: the canvas's letters.</summary>
    public SDL_GPUSampler* Nearest { get; }

    /// <summary>Opaque surfaces.</summary>
    public SDL_GPUGraphicsPipeline* Opaque { get; }

    /// <summary>Indoor strategic view only. Cut wall ends sit behind the playable scene.</summary>
    public SDL_GPUGraphicsPipeline* Room { get; }
    public SDL_GPUGraphicsPipeline* RoomMasked { get; }

    /// <summary>Masked surfaces (holes where the texel's alpha is 0), smoothed by alpha to coverage.</summary>
    public SDL_GPUGraphicsPipeline* Masked { get; }

    /// <summary>Translucent surfaces: blended, no depth written.</summary>
    public SDL_GPUGraphicsPipeline* Translucent { get; }

    /// <summary>The outdoor water: waving, blended.</summary>
    public SDL_GPUGraphicsPipeline* Water { get; }

    /// <summary>The sky behind everything.</summary>
    public SDL_GPUGraphicsPipeline* Sky { get; }

    /// <summary>The pick pass: codes, not colours.</summary>
    public SDL_GPUGraphicsPipeline* Pick { get; }

    /// <summary>The 2D canvas over the picture.</summary>
    public SDL_GPUGraphicsPipeline* Canvas { get; }

    /// <summary>The 2D canvas's quads that take their colour off the picture (a fade to black's step).</summary>
    public SDL_GPUGraphicsPipeline* CanvasSubtract { get; }

    /// <summary>The 2D canvas's pictures scaled sharp-bilinear (the interface's "sharp" scaling; Shaders/canvas.hlsl PSSharp).</summary>
    public SDL_GPUGraphicsPipeline* CanvasSharp { get; }


    /// <summary>The 2D canvas's pictures through FSR 1, EASU and RCAS (Shaders/fsr.hlsl).</summary>
    public SDL_GPUGraphicsPipeline* CanvasFsr { get; }

    /// <summary>
    /// Makes the device, presenting to <paramref name="window"/> if it is not null; <paramref name="msaa"/> samples a pixel where the GPU has them (else fewer);
    /// <paramref name="vsync"/> false presents at once. Returns null with the reason when SDL has no GPU device here or the host was built without shaders.
    /// </summary>
    public static GpuDevice? TryCreate(SDL_Window* window, int msaa, bool vsync, out string why)
    {
        // the formats the host was built with (WW.Host.Sdl.csproj): DXIL for Direct3D 12, SPIR-V for Vulkan; SDL picks the driver (or the SDL_GPU_DRIVER hint: --gpu-driver)
        var built = (Embedded(SDL_GPUShaderFormat.SDL_GPU_SHADERFORMAT_DXIL) ? SDL_GPUShaderFormat.SDL_GPU_SHADERFORMAT_DXIL : 0)
            | (Embedded(SDL_GPUShaderFormat.SDL_GPU_SHADERFORMAT_SPIRV) ? SDL_GPUShaderFormat.SDL_GPU_SHADERFORMAT_SPIRV : 0);
        if (built == 0)
        {
            why = "the host was built without its shaders (no dxc.exe: see WW.Host.Sdl.csproj)";
            return null;
        }
        // the user's default (2026-11-15): Vulkan where it runs (faster on the user's machine: renderer.md B2.4), unless --gpu-driver asked for one;
        // otherwise SDL's own choice
        SDL_GPUDevice* device = null;
        if (SDL3.SDL_GetHint(SDL3.SDL_HINT_GPU_DRIVER) is null or "" && Embedded(SDL_GPUShaderFormat.SDL_GPU_SHADERFORMAT_SPIRV))
        {
            fixed (byte* vulkan = "vulkan\0"u8)
                device = SDL3.SDL_CreateGPUDevice(SDL_GPUShaderFormat.SDL_GPU_SHADERFORMAT_SPIRV, false, vulkan);
        }
        if (device == null)
            device = SDL3.SDL_CreateGPUDevice(built, false, (byte*)null);
        if (device == null)
        {
            why = "SDL_CreateGPUDevice: " + SDL3.SDL_GetError();
            return null;
        }
        var takes = SDL3.SDL_GetGPUShaderFormats(device);
        var format = (takes & SDL_GPUShaderFormat.SDL_GPU_SHADERFORMAT_DXIL & built) != 0 ? SDL_GPUShaderFormat.SDL_GPU_SHADERFORMAT_DXIL : SDL_GPUShaderFormat.SDL_GPU_SHADERFORMAT_SPIRV;
        var colour = SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_B8G8R8A8_UNORM;
        var presents = "no window";
        if (window != null)
        {
            if (!SDL3.SDL_ClaimWindowForGPUDevice(device, window))
            {
                why = "SDL_ClaimWindowForGPUDevice: " + SDL3.SDL_GetError();
                SDL3.SDL_DestroyGPUDevice(device);
                return null;
            }
            var mode = vsync ? SDL_GPUPresentMode.SDL_GPU_PRESENTMODE_VSYNC
                : SDL3.SDL_WindowSupportsGPUPresentMode(device, window, SDL_GPUPresentMode.SDL_GPU_PRESENTMODE_IMMEDIATE) ? SDL_GPUPresentMode.SDL_GPU_PRESENTMODE_IMMEDIATE
                : SDL_GPUPresentMode.SDL_GPU_PRESENTMODE_MAILBOX;
            SDL3.SDL_SetGPUSwapchainParameters(device, window, SDL_GPUSwapchainComposition.SDL_GPU_SWAPCHAINCOMPOSITION_SDR, mode);
            presents = mode.ToString().Replace("SDL_GPU_PRESENTMODE_", "", StringComparison.Ordinal).ToLowerInvariant();
            colour = SDL3.SDL_GetGPUSwapchainTextureFormat(device, window);
        }
        var samples = SampleCount(device, colour, msaa);
        why = string.Empty;
        return new GpuDevice(device, window, colour, samples, format) { PresentMode = presents, WaitsForRefresh = window != null && vsync };
    }

    // whether the shaders of a format are embedded
    private static bool Embedded(SDL_GPUShaderFormat format) => Assembly.GetExecutingAssembly().GetManifestResourceInfo($"shaders/world.VSMain{Extension(format)}") is not null;

    // the embedded file's extension of a shader format
    private static string Extension(SDL_GPUShaderFormat format) => format == SDL_GPUShaderFormat.SDL_GPU_SHADERFORMAT_SPIRV ? ".spv" : ".dxil";

    // the most samples up to the asked number that both the colour and the depth format take
    private static SDL_GPUSampleCount SampleCount(SDL_GPUDevice* device, SDL_GPUTextureFormat colour, int asked)
    {
        foreach (var (count, samples) in new[] { (8, SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_8), (4, SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_4), (2, SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_2) })
        {
            if (count <= asked && SDL3.SDL_GPUTextureSupportsSampleCount(device, colour, samples) && SDL3.SDL_GPUTextureSupportsSampleCount(device, DepthFormat, samples))
            {
                return samples;
            }
        }
        return SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1;
    }

    /// <summary>The number of samples a pixel, as a number.</summary>
    public int SampleNumber => Samples switch
    {
        SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_8 => 8,
        SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_4 => 4,
        SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_2 => 2,
        _ => 1,
    };

    /// <summary>Milliseconds the last frame waited: for a swapchain picture (the display's refresh with vsync), and for the GPU to finish it (the profile's).</summary>
    public (double Present, double Gpu) LastWaits { get; private set; }

    /// <summary>The window's next swapchain picture for <paramref name="commands"/> and its size, or null when there is none now (a minimised window).</summary>
    public SDL_GPUTexture* AcquireSwapchain(SDL_GPUCommandBuffer* commands, out uint width, out uint height)
    {
        SDL_GPUTexture* target;
        uint w, h;
        var start = System.Diagnostics.Stopwatch.GetTimestamp();
        var acquired = SDL3.SDL_WaitAndAcquireGPUSwapchainTexture(commands, Window, &target, &w, &h);
        LastWaits = (System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds, 0);
        (width, height) = (w, h);
        return acquired ? target : null;
    }

    /// <summary>Submits <paramref name="commands"/> and waits until the GPU has done them.</summary>
    public void SubmitAndWait(SDL_GPUCommandBuffer* commands)
    {
        var fence = SDL3.SDL_SubmitGPUCommandBufferAndAcquireFence(commands);
        var start = System.Diagnostics.Stopwatch.GetTimestamp();
        SDL3.SDL_WaitForGPUFences(Device, true, &fence, 1);
        LastWaits = LastWaits with { Gpu = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds };
        SDL3.SDL_ReleaseGPUFence(Device, fence);
    }

    /// <summary>Makes a 2D texture.</summary>
    public SDL_GPUTexture* Texture(SDL_GPUTextureFormat format, SDL_GPUTextureUsageFlags usage, uint width, uint height, uint levels = 1, SDL_GPUSampleCount samples = SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1)
    {
        var info = new SDL_GPUTextureCreateInfo
        {
            type = SDL_GPUTextureType.SDL_GPU_TEXTURETYPE_2D,
            format = format,
            usage = usage,
            width = width,
            height = height,
            layer_count_or_depth = 1,
            num_levels = levels,
            sample_count = samples,
        };
        var texture = SDL3.SDL_CreateGPUTexture(Device, &info);
        return texture != null ? texture : throw new InvalidOperationException("SDL_CreateGPUTexture: " + SDL3.SDL_GetError());
    }

    /// <summary>Makes a buffer.</summary>
    public SDL_GPUBuffer* Buffer(SDL_GPUBufferUsageFlags usage, uint size)
    {
        var info = new SDL_GPUBufferCreateInfo { usage = usage, size = Math.Max(size, 4u) };
        var buffer = SDL3.SDL_CreateGPUBuffer(Device, &info);
        return buffer != null ? buffer : throw new InvalidOperationException("SDL_CreateGPUBuffer: " + SDL3.SDL_GetError());
    }

    private SDL_GPUSampler* Sampler(SDL_GPUFilter filter, SDL_GPUSamplerAddressMode address, float anisotropy)
    {
        var info = new SDL_GPUSamplerCreateInfo
        {
            min_filter = filter,
            mag_filter = filter,
            mipmap_mode = filter == SDL_GPUFilter.SDL_GPU_FILTER_LINEAR ? SDL_GPUSamplerMipmapMode.SDL_GPU_SAMPLERMIPMAPMODE_LINEAR : SDL_GPUSamplerMipmapMode.SDL_GPU_SAMPLERMIPMAPMODE_NEAREST,
            address_mode_u = address,
            address_mode_v = address,
            address_mode_w = address,
            max_anisotropy = anisotropy,
            enable_anisotropy = anisotropy > 1,
            min_lod = 0,
            max_lod = 1000,
        };
        return SDL3.SDL_CreateGPUSampler(Device, &info);
    }

    // one compiled entry point of the embedded shaders in the device's format (WW.Host.Sdl.csproj names them shaders/<file>.<entry>.dxil and .spv)
    private SDL_GPUShader* Shader(string file, string entry, SDL_GPUShaderStage stage, uint samplers, uint uniformBuffers)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"shaders/{file}.{entry}{Extension(ShaderFormat)}")
            ?? throw new InvalidOperationException($"shader {file}.{entry} is not embedded");
        var code = new byte[stream.Length];
        stream.ReadExactly(code);
        var name = Encoding.UTF8.GetBytes(entry + "\0");
        fixed (byte* c = code)
        fixed (byte* e = name)
        {
            var info = new SDL_GPUShaderCreateInfo
            {
                code_size = (nuint)code.Length,
                code = c,
                entrypoint = e,
                format = ShaderFormat,
                stage = stage,
                num_samplers = samplers,
                num_uniform_buffers = uniformBuffers,
            };
            var shader = SDL3.SDL_CreateGPUShader(Device, &info);
            if (shader == null)
            {
                throw new InvalidOperationException($"SDL_CreateGPUShader {file}.{entry}: " + SDL3.SDL_GetError());
            }
            _shaders.Add((nint)shader);
            return shader;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        SDL3.SDL_WaitForGPUIdle(Device);
        foreach (var pipeline in new[] { Opaque, Room, Masked, RoomMasked, Translucent, Water, Sky, Pick, Canvas, CanvasSubtract, CanvasSharp, CanvasFsr })
        {
            SDL3.SDL_ReleaseGPUGraphicsPipeline(Device, pipeline);
        }
        SDL3.SDL_ReleaseGPUSampler(Device, Repeat);
        SDL3.SDL_ReleaseGPUSampler(Device, Clamp);
        SDL3.SDL_ReleaseGPUSampler(Device, Nearest);
        if (Window != null)
        {
            SDL3.SDL_ReleaseWindowFromGPUDevice(Device, Window);
        }
        SDL3.SDL_DestroyGPUDevice(Device);
    }
}
