using SDL;

namespace WW.Host.Sdl.Gpu;

/// <summary>What a pipeline's vertices are.</summary>
// new: no original counterpart; the host's vertex layouts
internal enum VertexKind
{
    /// <summary>No vertex buffer: the shader makes its corners (the sky's one triangle).</summary>
    None,

    /// <summary>The runner's mesh vertex (<see cref="WW.Runner.Assets.MeshBatch"/>): position, u v, brightness, lightmap u v; 32 bytes.</summary>
    World,

    /// <summary>The canvas's vertex (<see cref="CanvasVertex"/>): position, u v, colour, the drawn part; 36 bytes.</summary>
    Canvas,
}

/// <summary>How a pipeline uses the depth buffer (reverse depth: nearer is greater).</summary>
// new: no original counterpart
internal enum Depth
{
    /// <summary>No depth test, nothing written.</summary>
    None,

    /// <summary>Tested, not written: what lies behind shows through and stays.</summary>
    Test,

    /// <summary>Tested and written.</summary>
    TestAndWrite,
}

/// <summary>Builds the graphics pipelines of <see cref="GpuDevice"/>: two-sided triangles (the original draws every polygon from both sides), reverse depth.</summary>
/// <param name="device">The device.</param>
// new: no original counterpart
internal sealed unsafe class PipelineBuilder(SDL_GPUDevice* device)
{
    /// <summary>Makes one pipeline; <paramref name="subtract"/> blends by taking the colour drawn off what is there (the canvas's fades), else by alpha.</summary>
    public SDL_GPUGraphicsPipeline* Create(SDL_GPUShader* vertexShader, SDL_GPUShader* fragmentShader, VertexKind vertices, SDL_GPUTextureFormat colour, SDL_GPUSampleCount samples,
        Depth depth, bool blend, bool alphaToCoverage, bool depthTarget = true, bool subtract = false)
    {
        var buffer = new SDL_GPUVertexBufferDescription { slot = 0, input_rate = SDL_GPUVertexInputRate.SDL_GPU_VERTEXINPUTRATE_VERTEX };
        var attributes = stackalloc SDL_GPUVertexAttribute[4];
        uint count = 0;
        if (vertices == VertexKind.World)
        {
            buffer.pitch = 32;
            attributes[count++] = new SDL_GPUVertexAttribute { location = 0, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT3, offset = 0 };
            attributes[count++] = new SDL_GPUVertexAttribute { location = 1, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT2, offset = 12 };
            attributes[count++] = new SDL_GPUVertexAttribute { location = 2, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT, offset = 20 };
            attributes[count++] = new SDL_GPUVertexAttribute { location = 3, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT2, offset = 24 };
        }
        else if (vertices == VertexKind.Canvas)
        {
            buffer.pitch = (uint)sizeof(CanvasVertex);
            attributes[count++] = new SDL_GPUVertexAttribute { location = 0, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT2, offset = 0 };
            attributes[count++] = new SDL_GPUVertexAttribute { location = 1, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT2, offset = 8 };
            attributes[count++] = new SDL_GPUVertexAttribute { location = 2, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_UBYTE4_NORM, offset = 16 };
            attributes[count++] = new SDL_GPUVertexAttribute { location = 3, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT4, offset = 20 };
        }
        var target = new SDL_GPUColorTargetDescription { format = colour, blend_state = Blend(blend, subtract) };
        var info = new SDL_GPUGraphicsPipelineCreateInfo
        {
            vertex_shader = vertexShader,
            fragment_shader = fragmentShader,
            vertex_input_state = new SDL_GPUVertexInputState
            {
                vertex_buffer_descriptions = vertices == VertexKind.None ? null : &buffer,
                num_vertex_buffers = vertices == VertexKind.None ? 0u : 1u,
                vertex_attributes = attributes,
                num_vertex_attributes = count,
            },
            primitive_type = SDL_GPUPrimitiveType.SDL_GPU_PRIMITIVETYPE_TRIANGLELIST,
            rasterizer_state = new SDL_GPURasterizerState
            {
                fill_mode = SDL_GPUFillMode.SDL_GPU_FILLMODE_FILL,
                cull_mode = SDL_GPUCullMode.SDL_GPU_CULLMODE_NONE,
                front_face = SDL_GPUFrontFace.SDL_GPU_FRONTFACE_COUNTER_CLOCKWISE,
                enable_depth_clip = true,
            },
            multisample_state = new SDL_GPUMultisampleState { sample_count = samples, enable_alpha_to_coverage = alphaToCoverage },
            depth_stencil_state = new SDL_GPUDepthStencilState
            {
                compare_op = SDL_GPUCompareOp.SDL_GPU_COMPAREOP_GREATER,
                enable_depth_test = depth != Depth.None,
                enable_depth_write = depth == Depth.TestAndWrite,
            },
            target_info = new SDL_GPUGraphicsPipelineTargetInfo
            {
                color_target_descriptions = &target,
                num_color_targets = 1,
                depth_stencil_format = GpuDevice.DepthFormat,
                has_depth_stencil_target = depthTarget,
            },
        };
        var pipeline = SDL3.SDL_CreateGPUGraphicsPipeline(device, &info);
        return pipeline != null ? pipeline : throw new InvalidOperationException("SDL_CreateGPUGraphicsPipeline: " + SDL3.SDL_GetError());
    }

    // the colour target's blending: none; by alpha (the drawn colour over what is there by its alpha); or subtract (what is there less the colour drawn, at least
    // black, its alpha kept)
    private static SDL_GPUColorTargetBlendState Blend(bool blend, bool subtract) => subtract
        ? new SDL_GPUColorTargetBlendState
        {
            enable_blend = true,
            src_color_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE,
            dst_color_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE,
            color_blend_op = SDL_GPUBlendOp.SDL_GPU_BLENDOP_REVERSE_SUBTRACT,
            src_alpha_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ZERO,
            dst_alpha_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE,
            alpha_blend_op = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD,
        }
        : blend
            ? new SDL_GPUColorTargetBlendState
            {
                enable_blend = true,
                src_color_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_SRC_ALPHA,
                dst_color_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE_MINUS_SRC_ALPHA,
                color_blend_op = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD,
                src_alpha_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE,
                dst_alpha_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE_MINUS_SRC_ALPHA,
                alpha_blend_op = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD,
            }
            : default;
}
