using System.Runtime.CompilerServices;
using SDL;
using WW.Runner.Assets;

namespace WW.Host.Sdl.Gpu;

/// <summary>
/// The GPU's copy of every picture the runner's meshes name (<see cref="TextureImage"/>), made on first use and kept: RGBA, with mipmaps for the repeated surface
/// textures. A texel of alpha 0 (the original's colour index 0) takes its neighbours' colour before the upload, so that filtering and mipmaps do not darken a
/// masked edge; its alpha stays 0, and an unmasked surface still shows it black (world.hlsl).
/// An interface picture's copy (<see cref="Flat"/>) lives as long as the picture: a screen may make a picture each frame (the map book's window, the map mode's
/// small map), and its copy is released once the picture is gone (<see cref="ReleaseGone"/>).
/// </summary>
// new: no original counterpart; the original converts its 8-bit textures through shade tables in its span routines
internal sealed unsafe class GpuTextures : IDisposable
{
    private readonly GpuDevice _gpu;
    private readonly GpuUploads _uploads;
    private readonly Dictionary<TextureImage, nint> _textures = new(ReferenceEqualityComparer.Instance);
    private readonly ConditionalWeakTable<TextureImage, FlatCopy> _flat = [];
    private readonly List<(WeakReference<TextureImage> Image, FlatCopy Copy)> _flatMade = [];
    private readonly Dictionary<(int Width, int Height, int Key), nint> _changing = [];
    private readonly List<nint> _owned = [];
    private int _waterStep = -1;

    // an interface picture's texture and its bytes
    // new: no original counterpart
    private sealed record FlatCopy(nint Texture, long Bytes);

    /// <summary>Textures of <paramref name="gpu"/>, uploaded through <paramref name="uploads"/>.</summary>
    public GpuTextures(GpuDevice gpu, GpuUploads uploads)
    {
        _gpu = gpu;
        _uploads = uploads;
        White = Make(1, 1, [255, 255, 255, 255], mipmaps: false);
    }

    /// <summary>One white texel: the lightmap of a surface without one, the albedo of a plain colour.</summary>
    public SDL_GPUTexture* White { get; }

    /// <summary>Bytes of the textures made so far (their first levels; mipmaps add a third).</summary>
    public long Bytes { get; private set; }

    // The first mesh to use the picture uploads it through Of. Stream subsequent steps into that same texture.
    // orig: Card_UpdateLiquid_ (cardctrl.c)
    public void UpdateWater(SceneAssets assets, uint timeMs)
    {
        var step = assets.AdvanceWater(timeMs);
        var picture = assets.Water;
        if (step != _waterStep && _textures.TryGetValue(picture, out var texture))
        {
            _uploads.Texture((SDL_GPUTexture*)texture, (uint)picture.Width, (uint)picture.Height, picture.Rgba, mipmaps: true);
        }
        _waterStep = step;
    }

    /// <summary>The GPU texture of a picture, with mipmaps.</summary>
    public SDL_GPUTexture* Of(TextureImage image)
    {
        if (!_textures.TryGetValue(image, out var texture))
        {
            var sampled = image.Sampled;        // a mod's finer picture, when it brings one (texture coordinates count repeats, so any size fits)
            texture = (nint)Make(sampled.Width, sampled.Height, TextureDilation.Of(sampled), mipmaps: true);
            _textures[image] = texture;
        }
        return (SDL_GPUTexture*)texture;
    }

    /// <summary>The GPU texture of an interface picture: no mipmaps (it is drawn near its own size), the see-through texels' colour from their neighbours.</summary>
    public SDL_GPUTexture* Flat(TextureImage image)
    {
        if (!_flat.TryGetValue(image, out var copy))
        {
            var sampled = image.Sampled;        // the canvas's texture coordinates are fractions of the picture, so a finer one fits
            copy = new FlatCopy((nint)Make(sampled.Width, sampled.Height, TextureDilation.Of(sampled), mipmaps: false), (long)sampled.Width * sampled.Height * 4);
            _flat.Add(image, copy);
            _flatMade.Add((new WeakReference<TextureImage>(image), copy));
        }
        return (SDL_GPUTexture*)copy.Texture;
    }

    /// <summary>
    /// Releases the copies of the interface pictures that are gone (collected: no screen holds them any more). Called between frames: the renderer has waited for
    /// the last frame, so no drawing still reads them.
    /// </summary>
    public void ReleaseGone()
    {
        for (var i = _flatMade.Count - 1; i >= 0; i--)
        {
            var (image, copy) = _flatMade[i];
            if (image.TryGetTarget(out _))
            {
                continue;
            }
            SDL3.SDL_ReleaseGPUTexture(_gpu.Device, (SDL_GPUTexture*)copy.Texture);
            _owned.Remove(copy.Texture);
            Bytes -= copy.Bytes;
            _flatMade[i] = _flatMade[^1];
            _flatMade.RemoveAt(_flatMade.Count - 1);
        }
    }

    /// <summary>
    /// The GPU texture of a picture whose pixels change from frame to frame (a movie's, a plasma's): one texture for the picture's size and
    /// <paramref name="key"/> (the plasmas' one each), filled with the picture's pixels of the moment each time it is asked for, so that a movie makes one
    /// texture and not one a frame.
    /// </summary>
    public SDL_GPUTexture* Changing(TextureImage image, int key = 0)
    {
        if (_changing.TryGetValue((image.Width, image.Height, key), out var texture))
        {
            _uploads.Texture((SDL_GPUTexture*)texture, (uint)image.Width, (uint)image.Height, image.Rgba, mipmaps: false);
            return (SDL_GPUTexture*)texture;
        }
        var made = Make(image.Width, image.Height, image.Rgba, mipmaps: false);
        _changing[(image.Width, image.Height, key)] = (nint)made;
        return made;
    }

    /// <summary>Makes a texture from RGBA rows (no cache): a lightmap page, the sky, the canvas's letters.</summary>
    public SDL_GPUTexture* Make(int width, int height, byte[] rgba, bool mipmaps)
    {
        var levels = mipmaps ? (uint)(Math.Log2(Math.Max(width, height)) + 1) : 1u;
        var usage = SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER | (mipmaps ? SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET : 0);
        var texture = _gpu.Texture(SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_R8G8B8A8_UNORM, usage, (uint)width, (uint)height, levels);
        _uploads.Texture(texture, (uint)width, (uint)height, rgba, mipmaps && levels > 1);
        _owned.Add((nint)texture);
        Bytes += rgba.Length;
        return texture;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var texture in _owned)
        {
            SDL3.SDL_ReleaseGPUTexture(_gpu.Device, (SDL_GPUTexture*)texture);
        }
        _owned.Clear();
        _textures.Clear();
        _flat.Clear();
        _flatMade.Clear();
    }
}
