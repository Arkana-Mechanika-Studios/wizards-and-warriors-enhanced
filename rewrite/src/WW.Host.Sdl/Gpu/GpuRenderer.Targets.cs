using SDL;

namespace WW.Host.Sdl.Gpu;

// new: the GPU colour and depth targets for the world pass
internal sealed unsafe partial class GpuRenderer
{
    // the multisampled colour and the depth of the world's pass, at the picture's size
    // orig: Camera_InitZBuf_ (camera.c); our renderer's own depth attachment
    private void EnsureTargets(int width, int height)
    {
        if (_targetSize == (width, height))
        {
            return;
        }
        ReleaseTargets();
        var samples = _gpu.Samples;
        if (samples != SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1)
        {
            _colour = _gpu.Texture(_gpu.ColorFormat, SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET, (uint)width, (uint)height, 1, samples);
        }
        _depth = _gpu.Texture(GpuDevice.DepthFormat, SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET, (uint)width, (uint)height, 1, samples);
        _targetSize = (width, height);
    }

    private void ReleaseTargets()
    {
        if (_colour != null)
        {
            SDL3.SDL_ReleaseGPUTexture(_gpu.Device, _colour);
            _colour = null;
        }
        if (_depth != null)
        {
            SDL3.SDL_ReleaseGPUTexture(_gpu.Device, _depth);
            _depth = null;
        }
        _targetSize = (0, 0);
    }
}
