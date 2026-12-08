// The shaders' texture bindings for both drivers. Direct3D 12 reads the HLSL registers (SDL_GPU's spaces: a fragment shader's textures and samplers in space2).
// Vulkan (SPIR-V, dxc -spirv defines __spirv__): SDL_GPU takes a fragment shader's textures as combined image samplers in set 2, each texture and its sampler at
// one binding; the uniform buffers' registers map to their sets by themselves (space1 to set 1, space3 to set 3).
#ifndef BINDINGS_HLSLI
#define BINDINGS_HLSLI

#ifdef __spirv__
#define TEXTURE_BINDING(n) [[vk::combinedImageSampler]][[vk::binding(n, 2)]]
#else
#define TEXTURE_BINDING(n)
#endif

#endif
