using System.Numerics;
using System.Runtime.InteropServices;
using SDL;
using WW.Runner.Assets;

namespace WW.Host.Sdl.Gpu;

/// <summary>
/// One draw of a mesh: a run of indices with its textures and style, and the sphere around its vertices (in the mesh's own space) for culling.
/// The pointers are kept as numbers so the part is plain data.
/// </summary>
/// <param name="FirstIndex">Its first index in the mesh's index buffer.</param>
/// <param name="IndexCount">How many indices.</param>
/// <param name="VertexOffset">Added to every index (a part of the pose arena).</param>
/// <param name="Texture">Its albedo (an SDL_GPUTexture).</param>
/// <param name="Lightmap">Its lightmap, white where there is none.</param>
/// <param name="Style">Masked or translucent.</param>
/// <param name="Facing">How it turns to the eye: a sprite's squares are built by the vertex shader (facing the camera, or upright), a one-sided surface is seen
/// from its front only.</param>
/// <param name="Centre">The sphere's centre, mesh space.</param>
/// <param name="Radius">The sphere's radius.</param>
/// <param name="Group">Which group of the mesh it belongs to: a building's BSP model (a door moves its own), 0 elsewhere.</param>
// new: no original counterpart
internal readonly record struct GpuPart(uint FirstIndex, uint IndexCount, int VertexOffset, nint Texture, nint Lightmap, MeshStyle Style, Facing Facing,
    Vector3 Centre, float Radius,
    int Group);

/// <summary>How a part turns to the eye (world.hlsl's Shade.y: the number).</summary>
// new: no original counterpart; the original builds its sprites in camera or world space and tests its terrain polygons' sides itself
internal enum Facing
{
    /// <summary>Drawn as placed, from both sides.</summary>
    Both = 0,

    /// <summary>Sprites: squares built about their centres in the camera's right and up.</summary>
    // orig: Part_DrawSprite_ (model.c)
    Camera = 1,

    /// <summary>Sprites turned about the vertical only: upright squares across the line from the object's place to the eye.</summary>
    // orig: Part_DrawSpriteLocY_ (model.c)
    Upright = 2,

    /// <summary>Seen from its front only (<see cref="MeshStyle.OneSided"/>).</summary>
    // orig: RenderTile_ (tnew.c)
    Front = 3,
}

/// <summary>A mesh on the GPU: a vertex buffer of the runner's mesh vertices, a 32-bit index buffer, and its parts.</summary>
/// <param name="Vertices">The vertex buffer (an SDL_GPUBuffer).</param>
/// <param name="Indices">The index buffer.</param>
/// <param name="Parts">Its draws.</param>
// new: no original counterpart
internal sealed record GpuMesh(nint Vertices, nint Indices, GpuPart[] Parts);

/// <summary>A vertex of the 2D canvas: its place in canvas pixels, its u v in its texture, its colour, the drawn part of the texture.</summary>
/// <param name="X">Column.</param>
/// <param name="Y">Row.</param>
/// <param name="U">Texture u.</param>
/// <param name="V">Texture v.</param>
/// <param name="Colour">Red, green, blue, alpha, a byte each (red lowest).</param>
/// <param name="Left">The drawn part's first column in texels (the interface's filters read inside the part only).</param>
/// <param name="Top">The part's first row.</param>
/// <param name="Right">The column after the part.</param>
/// <param name="Bottom">The row after the part.</param>
// new: no original counterpart
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct CanvasVertex(float X, float Y, float U, float V, uint Colour, float Left, float Top, float Right, float Bottom);

/// <summary>
/// Gathers mesh batches into parts that share textures and style, then hands the vertices and indices to the GPU: as a mesh of its own (<see cref="Build"/>)
/// or into the pose arena (<see cref="BuildInto"/>).
/// </summary>
// new: no original counterpart
internal sealed class MeshBuilder
{
    private const int Stride = MeshBatch.Stride;
    private readonly Dictionary<(nint Texture, nint Lightmap, MeshStyle Style, Facing Facing, int Group), (List<float> Vertices, List<uint> Indices)> _parts = [];

    /// <summary>Whether nothing was added.</summary>
    public bool IsEmpty => _parts.Count == 0;

    /// <summary>
    /// Adds a mesh batch's triangles (<see cref="MeshBatch.Stride"/> floats a vertex) to the part of its textures and style; a one-sided style is seen from its front.
    /// </summary>
    public void Add(ReadOnlySpan<float> vertices, ReadOnlySpan<int> indices, nint texture, nint lightmap, MeshStyle style, Facing facing = Facing.Both, int group = 0)
    {
        var key = (texture, lightmap, style, (style & MeshStyle.OneSided) != 0 ? Facing.Front : facing, group);
        if (!_parts.TryGetValue(key, out var part))
        {
            part = ([], []);
            _parts[key] = part;
        }
        var first = (uint)(part.Vertices.Count / Stride);
        part.Vertices.AddRange(vertices);
        part.Indices.EnsureCapacity(part.Indices.Count + indices.Length);
        foreach (var i in indices)
        {
            part.Indices.Add(first + (uint)i);
        }
    }

    /// <summary>A mesh with buffers of its own, uploaded at the next flush.</summary>
    public unsafe GpuMesh Build(GpuDevice gpu, GpuUploads uploads)
    {
        var (vertices, indices, parts) = Flatten(0, 0);
        var vertexBuffer = gpu.Buffer(SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_VERTEX, (uint)(vertices.Length * sizeof(float)));
        var indexBuffer = gpu.Buffer(SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_INDEX, (uint)(indices.Length * sizeof(uint)));
        fixed (float* v = vertices)
        fixed (uint* i = indices)
        {
            uploads.Buffer(vertexBuffer, 0, new ReadOnlySpan<byte>(v, vertices.Length * sizeof(float)));
            uploads.Buffer(indexBuffer, 0, new ReadOnlySpan<byte>(i, indices.Length * sizeof(uint)));
        }
        return new GpuMesh((nint)vertexBuffer, (nint)indexBuffer, parts);
    }

    /// <summary>The parts placed in the arena's buffers; null when the arena is full.</summary>
    public GpuPart[]? BuildInto(GpuArena arena, GpuUploads uploads)
    {
        var vertexCount = _parts.Values.Sum(p => p.Vertices.Count) / Stride;
        var indexCount = _parts.Values.Sum(p => p.Indices.Count);
        if (!arena.TryAllocate(vertexCount, indexCount, out var firstVertex, out var firstIndex))
        {
            return null;
        }
        var (vertices, indices, parts) = Flatten(firstVertex, firstIndex);
        arena.Upload(uploads, firstVertex, vertices, firstIndex, indices);
        return parts;
    }

    // all parts one after the other, copied once into arrays of their size; a part's indices count from its own first vertex, which VertexOffset gives
    private (float[] Vertices, uint[] Indices, GpuPart[] Parts) Flatten(int vertexBase, int indexBase)
    {
        var vertices = new float[_parts.Values.Sum(p => p.Vertices.Count)];
        var indices = new uint[_parts.Values.Sum(p => p.Indices.Count)];
        var parts = new GpuPart[_parts.Count];
        var (vertexAt, indexAt, n) = (0, 0, 0);
        foreach (var ((texture, lightmap, style, facing, group), part) in _parts)
        {
            var (centre, radius) = Sphere(part.Vertices, facing is Facing.Camera or Facing.Upright);
            parts[n++] = new GpuPart((uint)(indexBase + indexAt), (uint)part.Indices.Count, vertexBase + (vertexAt / Stride), texture, lightmap, style, facing,
                centre, radius, group);
            part.Vertices.CopyTo(vertices, vertexAt);
            part.Indices.CopyTo(indices, indexAt);
            (vertexAt, indexAt) = (vertexAt + part.Vertices.Count, indexAt + part.Indices.Count);
        }
        return (vertices, indices, parts);
    }

    // the box's centre and the farthest vertex from it; a sprite's square reaches its corner offset (the lightmap u v) beyond its centre
    private static (Vector3 Centre, float Radius) Sphere(List<float> v, bool sprite)
    {
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        for (var i = 0; i < v.Count; i += Stride)
        {
            var p = new Vector3(v[i], v[i + 1], v[i + 2]);
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }
        var centre = (min + max) / 2;
        var radius = 0f;
        for (var i = 0; i < v.Count; i += Stride)
        {
            var reach = Vector3.Distance(centre, new Vector3(v[i], v[i + 1], v[i + 2])) + (sprite ? new Vector2(v[i + 6], v[i + 7]).Length() : 0);
            radius = Math.Max(radius, reach);
        }
        return (centre, radius);
    }
}

/// <summary>
/// One large vertex buffer and index buffer that the models' poses are placed in one after the other (a pose is small and there are thousands; a buffer each
/// would waste the GPU's allocation granularity). When it is full the pose cache empties it and starts again.
/// </summary>
// new: no original counterpart
internal sealed unsafe class GpuArena : IDisposable
{
    private readonly GpuDevice _gpu;
    private readonly int _vertexCapacity;
    private readonly int _indexCapacity;
    private int _vertices;
    private int _indices;

    /// <summary>An arena of the given capacities.</summary>
    public GpuArena(GpuDevice gpu, int vertices, int indices)
    {
        _gpu = gpu;
        _vertexCapacity = vertices;
        _indexCapacity = indices;
        Vertices = gpu.Buffer(SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_VERTEX, (uint)(vertices * MeshBatch.Stride * sizeof(float)));
        Indices = gpu.Buffer(SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_INDEX, (uint)(indices * sizeof(uint)));
    }

    /// <summary>The vertex buffer.</summary>
    public SDL_GPUBuffer* Vertices { get; }

    /// <summary>The index buffer.</summary>
    public SDL_GPUBuffer* Indices { get; }

    /// <summary>The arena as a mesh with no parts (the buffers a pose's parts are drawn from).</summary>
    public GpuMesh Mesh => new((nint)Vertices, (nint)Indices, []);

    /// <summary>How full it is, 0 to 1.</summary>
    public float Fill => Math.Max(_vertices / (float)_vertexCapacity, _indices / (float)_indexCapacity);

    /// <summary>Room for so many vertices and indices; false when full.</summary>
    public bool TryAllocate(int vertices, int indices, out int firstVertex, out int firstIndex)
    {
        (firstVertex, firstIndex) = (_vertices, _indices);
        if (_vertices + vertices > _vertexCapacity || _indices + indices > _indexCapacity)
        {
            return false;
        }
        _vertices += vertices;
        _indices += indices;
        return true;
    }

    /// <summary>Empties the arena (every part placed in it is gone).</summary>
    public void Reset() => (_vertices, _indices) = (0, 0);

    /// <summary>Copies a pose's vertices and indices to their places.</summary>
    public void Upload(GpuUploads uploads, int firstVertex, float[] vertices, int firstIndex, uint[] indices)
    {
        fixed (float* v = vertices)
        fixed (uint* i = indices)
        {
            uploads.Buffer(Vertices, (uint)(firstVertex * MeshBatch.Stride * sizeof(float)), new ReadOnlySpan<byte>(v, vertices.Length * sizeof(float)));
            uploads.Buffer(Indices, (uint)(firstIndex * sizeof(uint)), new ReadOnlySpan<byte>(i, indices.Length * sizeof(uint)));
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        SDL3.SDL_ReleaseGPUBuffer(_gpu.Device, Vertices);
        SDL3.SDL_ReleaseGPUBuffer(_gpu.Device, Indices);
    }
}
