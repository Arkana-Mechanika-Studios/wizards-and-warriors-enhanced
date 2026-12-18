using SDL;
using WW.HostApi;

namespace WW.Host.Sdl.Gpu;

// orig: Card_TWaterDraw_ (cardctrl.c) binds the shared water texture before drawing the outdoor waves.
internal sealed unsafe partial class GpuRenderer
{
    private (int Draws, long Triangles) DrawWater(SDL_GPUCommandBuffer* commands, SDL_GPURenderPass* pass, in SceneFrame scene)
    {
        if (scene.InteriorBspId >= 0 || _level?.Water is not { } water)
        {
            return default;
        }
        SDL3.SDL_BindGPUGraphicsPipeline(pass, _gpu.Water);
        BindFloor(pass);
        var vertices = new SDL_GPUBufferBinding { buffer = (SDL_GPUBuffer*)water.Vertices };
        var indices = new SDL_GPUBufferBinding { buffer = (SDL_GPUBuffer*)water.Indices };
        SDL3.SDL_BindGPUVertexBuffers(pass, 0, &vertices, 1);
        SDL3.SDL_BindGPUIndexBuffer(pass, &indices, SDL_GPUIndexElementSize.SDL_GPU_INDEXELEMENTSIZE_32BIT);
        long triangles = 0;
        foreach (var part in water.Parts)
        {
            var surface = new SDL_GPUTextureSamplerBinding { texture = (SDL_GPUTexture*)part.Texture, sampler = _gpu.Repeat };
            SDL3.SDL_BindGPUFragmentSamplers(pass, 1, &surface, 1);
            SDL3.SDL_DrawGPUIndexedPrimitives(pass, part.IndexCount, 1, part.FirstIndex, part.VertexOffset, 0);
            triangles += part.IndexCount / 3;
        }
        return (water.Parts.Length, triangles);
    }
}
