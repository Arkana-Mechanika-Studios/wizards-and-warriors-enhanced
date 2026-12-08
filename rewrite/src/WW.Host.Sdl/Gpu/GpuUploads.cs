using SDL;

namespace WW.Host.Sdl.Gpu;

/// <summary>
/// The copies to the GPU that a frame asks for (a level's meshes, a model's new pose, a texture, the canvas's quads), gathered in one staging array and sent in
/// one copy pass at the start of the frame's command buffer (<see cref="Flush"/>); textures that want mipmaps get them right after.
/// A destination is written while no earlier frame reads it: the renderer waits for each frame's end before the next begins.
/// </summary>
// new: no original counterpart
internal sealed unsafe class GpuUploads
{
    private readonly GpuDevice _gpu;
    private readonly List<(nint Buffer, uint Offset, int From, int Length)> _buffers = [];
    private readonly List<(nint Texture, uint Width, uint Height, int From, bool Mipmaps)> _textures = [];
    private byte[] _staging = new byte[1 << 20];
    private int _used;

    /// <summary>Uploads through <paramref name="gpu"/>.</summary>
    public GpuUploads(GpuDevice gpu) => _gpu = gpu;

    /// <summary>Bytes sent by the last <see cref="Flush"/> (for the frame times).</summary>
    public int LastBytes { get; private set; }

    /// <summary>Asks for <paramref name="data"/> to be copied into a buffer at a byte offset.</summary>
    public void Buffer(SDL_GPUBuffer* target, uint offset, ReadOnlySpan<byte> data)
    {
        _buffers.Add(((nint)target, offset, Stage(data), data.Length));
    }

    /// <summary>Asks for the first level of a texture to be filled from RGBA (or the texture's own byte order) rows; with <paramref name="mipmaps"/> the rest are made from it.</summary>
    public void Texture(SDL_GPUTexture* target, uint width, uint height, ReadOnlySpan<byte> pixels, bool mipmaps)
    {
        _textures.Add(((nint)target, width, height, Stage(pixels), mipmaps));
    }

    // copies into the staging array, 16-byte aligned, and returns where
    private int Stage(ReadOnlySpan<byte> data)
    {
        var at = (_used + 15) & ~15;
        if (at + data.Length > _staging.Length)
        {
            Array.Resize(ref _staging, Math.Max(_staging.Length * 2, at + data.Length));
        }
        data.CopyTo(_staging.AsSpan(at));
        _used = at + data.Length;
        return at;
    }

    /// <summary>Records every asked copy into <paramref name="commands"/>: one transfer buffer, one copy pass, then the mipmaps.</summary>
    public void Flush(SDL_GPUCommandBuffer* commands)
    {
        LastBytes = _used;
        if (_used == 0)
        {
            return;
        }
        var device = _gpu.Device;
        var info = new SDL_GPUTransferBufferCreateInfo { usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_UPLOAD, size = (uint)_used };
        var transfer = SDL3.SDL_CreateGPUTransferBuffer(device, &info);
        var mapped = (byte*)SDL3.SDL_MapGPUTransferBuffer(device, transfer, false);
        _staging.AsSpan(0, _used).CopyTo(new Span<byte>(mapped, _used));
        SDL3.SDL_UnmapGPUTransferBuffer(device, transfer);
        var pass = SDL3.SDL_BeginGPUCopyPass(commands);
        foreach (var (buffer, offset, from, length) in _buffers)
        {
            var source = new SDL_GPUTransferBufferLocation { transfer_buffer = transfer, offset = (uint)from };
            var target = new SDL_GPUBufferRegion { buffer = (SDL_GPUBuffer*)buffer, offset = offset, size = (uint)length };
            SDL3.SDL_UploadToGPUBuffer(pass, &source, &target, false);
        }
        foreach (var (texture, width, height, from, _) in _textures)
        {
            var source = new SDL_GPUTextureTransferInfo { transfer_buffer = transfer, offset = (uint)from, pixels_per_row = width, rows_per_layer = height };
            var target = new SDL_GPUTextureRegion { texture = (SDL_GPUTexture*)texture, w = width, h = height, d = 1 };
            SDL3.SDL_UploadToGPUTexture(pass, &source, &target, false);
        }
        SDL3.SDL_EndGPUCopyPass(pass);
        foreach (var (texture, _, _, _, mipmaps) in _textures)
        {
            if (mipmaps)
            {
                SDL3.SDL_GenerateMipmapsForGPUTexture(commands, (SDL_GPUTexture*)texture);
            }
        }
        SDL3.SDL_ReleaseGPUTransferBuffer(device, transfer);
        _buffers.Clear();
        _textures.Clear();
        _used = 0;
    }
}
