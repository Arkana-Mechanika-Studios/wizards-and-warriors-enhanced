using System.Numerics;
using WW.Runner.Assets;

namespace WW.Host.Common;

// new: Give each visible face its own small piece of one streaming texture. Different
// depths can then share a light ray without printing the silhouette on both surfaces.
internal sealed class ShadowAtlas
{
    private const int Size = ShadowMap.Size;
    private const int Width = 256;
    private readonly TextureImage _texture = new(Width, Width, new byte[Width * Width * 4]);
    private readonly List<float> _vertices = [];
    private readonly List<int> _indices = [];
    private Region[] _regions = [];
    private readonly int[] _edges = new int[Size * Size];
    private int _x, _y, _nextRow;

    public void Clear()
    {
        _vertices.Clear();
        _indices.Clear();
        Array.Clear(_texture.Rgba);
        _x = _y = _nextRow = 0;
    }

    public MeshBatch? Mesh() => _indices.Count == 0 ? null
        : new MeshBatch(_vertices.ToArray(), _indices.ToArray(), _texture, null, MeshStyle.Blended);

    public void AddRing(ShadowMap map, (byte R, byte G, byte B) colour, ShadowProjection projection, Vector3 camera)
    {
        const int half = SelectionRing.HalfSize;
        const int start = Size / 2 - half;
        const int end = Size / 2 + half;
        var region = new Region { Left = start, Top = start, Right = end, Bottom = end };
        if (!Place(region, out var offset)) return;
        Copy(map, 1, region, offset, colour, useEdges: false);
        var first = _vertices.Count / MeshBatch.Stride;
        // Keep linear filtering inside this patch even if an arrow or shadow abuts it.
        const float low = start + 0.5f, high = end - 0.5f;
        Corner(low, low);
        Corner(high, low);
        Corner(high, high);
        Corner(low, high);
        for (var i = 1; i < 3; i++)
        {
            _indices.Add(first);
            _indices.Add(first + i);
            _indices.Add(first + i + 1);
        }

        void Corner(float x, float y)
        {
            // Pull along each camera ray so a nearby riser cannot split
            // the ring. Its centre and size on screen stay at the feet.
            var point = projection.Position(new Vector3(x, y, 0), bias: 0);
            var at = Vector3.Lerp(point, camera, SelectionRing.Clearance / camera.Y);
            AddVertex(at, (new Vector2(x, y) + offset) / Width, ring: true);
        }
    }

    public void Add(ShadowMap map, List<ShadowFace> faces, ShadowProjection projection, (byte R, byte G, byte B) colour)
    {
        if (_regions.Length <= faces.Count)
        {
            _regions = new Region[faces.Count + 1];
        }
        Array.Clear(_regions, 0, faces.Count + 1);
        for (var i = 0; i < map.Owner.Length; i++)
        {
            if (map.Owner[i] != 0)
            {
                _regions[map.Owner[i]].Include(i % Size, i / Size);
            }
        }
        if (map.HasMarker) Array.Clear(_edges);
        for (var id = 1; id <= faces.Count; id++)
        {
            var region = _regions[id];
            var face = faces[id - 1];
            if (map.HasMarker && map.OverlapsMarker(face.Bounds))
            {
                MarkEdge(map, id, face.A, face.B, ref region);
                MarkEdge(map, id, face.B, face.C, ref region);
                MarkEdge(map, id, face.C, face.A, ref region);
            }
            if (region.Right == 0 || !Place(region, out var offset))
            {
                continue;
            }
            Copy(map, id, region, offset, colour, map.HasMarker);
            Draw(face, region, offset, projection);
        }
    }

    // Narrow triangles on a stone lip can miss every sample centre. Visit the cells
    // along their edges as well. Draw still clips the marker to the actual stone.
    private void MarkEdge(ShadowMap map, int id, Vector3 a, Vector3 b, ref Region region)
    {
        var axis = Math.Abs(a.X - b.X) >= Math.Abs(a.Y - b.Y) ? 0 : 1;
        if (a[axis] > b[axis]) (a, b) = (b, a);
        var length = b[axis] - a[axis];
        if (length == 0) return;
        var start = Math.Max(2, (int)MathF.Floor(a[axis]));
        var end = Math.Min(Size - 3, (int)MathF.Floor(b[axis]));
        for (var cell = start; cell <= end; cell++)
        {
            var t = Math.Clamp((cell + 0.5f - a[axis]) / length, 0, 1);
            var point = Vector3.Lerp(a, b, t);
            var x = (int)point.X;
            var y = (int)point.Y;
            if (x < 2 || y < 2 || x >= Size - 2 || y >= Size - 2) continue;
            var i = y * Size + x;
            if (_edges[i] == id || !map.CanMarkEdge(i, point)) continue;
            _edges[i] = id;
            region.Include(x, y);
        }
    }

    private bool Place(Region region, out Vector2 offset)
    {
        var width = region.Right - region.Left;
        var height = region.Bottom - region.Top;
        if (_x + width > Width)
        {
            _y = _nextRow;
            _x = 0;
        }
        offset = new Vector2(_x - region.Left, _y - region.Top);
        if (_y + height > Width)
        {
            return false;
        }
        _x += width;
        _nextRow = Math.Max(_nextRow, _y + height);
        return true;
    }

    private void Copy(ShadowMap map, int id, Region region, Vector2 offset, (byte R, byte G, byte B) colour, bool useEdges)
    {
        for (var y = region.Top; y < region.Bottom; y++)
        {
            for (var x = region.Left; x < region.Right; x++)
            {
                var i = y * Size + x;
                // Extend across the edge by one texel. The geometry is cut to the actual triangle.
                if (Touches(map.Owner, i, id) || (useEdges && Touches(_edges, i, id)))
                {
                    var pixel = (y + (int)offset.Y) * Width + x + (int)offset.X;
                    var rgba = _texture.Rgba;
                    (rgba[4 * pixel], rgba[4 * pixel + 1], rgba[4 * pixel + 2]) = colour;
                    rgba[4 * pixel + 3] = map.Alpha[i];
                }
            }
        }
    }

    private static bool Touches(int[] cells, int i, int id) =>
        cells[i] == id || cells[i - 1] == id || cells[i + 1] == id ||
        cells[i - Size] == id || cells[i + Size] == id;

    // Clip large level triangles to their own texture rectangle before sampling. The height
    // interpolates along every cut, so the resulting polygon stays on the original plane.
    private void Draw(ShadowFace face, Region region, Vector2 offset, ShadowProjection projection)
    {
        Span<Vector3> a = stackalloc Vector3[8];
        Span<Vector3> b = stackalloc Vector3[8];
        (a[0], a[1], a[2]) = (face.A, face.B, face.C);
        // Stop at texel centres so linear filtering cannot reach the neighbouring picture.
        var count = Clip(a[..3], b, 0, region.Left + 0.5f, 1);
        count = Clip(b[..count], a, 0, region.Right - 0.5f, -1);
        count = Clip(a[..count], b, 1, region.Top + 0.5f, 1);
        count = Clip(b[..count], a, 1, region.Bottom - 0.5f, -1);
        var first = _vertices.Count / MeshBatch.Stride;
        for (var i = 0; i < count; i++)
        {
            var point = a[i];
            var at = projection.Position(point);
            var pixel = (new Vector2(point.X, point.Y) + offset) / Width;
            AddVertex(at, pixel);
            if (i >= 2)
            {
                _indices.Add(first);
                _indices.Add(first + i - 1);
                _indices.Add(first + i);
            }
        }
    }

    // Write straight into the reusable list. A temporary array per vertex adds
    // up quickly on a staircase split into many narrow faces.
    private void AddVertex(Vector3 point, Vector2 pixel, bool ring = false)
    {
        _vertices.Add(point.X);
        _vertices.Add(point.Y);
        _vertices.Add(point.Z);
        _vertices.Add(pixel.X);
        _vertices.Add(pixel.Y);
        _vertices.Add(1);
        // The unlit atlas has no lightmap. Flag ring corners so both
        // renderers use the footprint test made before the depth bias.
        _vertices.Add(ring ? 1 : 0);
        _vertices.Add(0);
    }

    private static int Clip(ReadOnlySpan<Vector3> input, Span<Vector3> output, int axis, float edge, int sign)
    {
        if (input.IsEmpty)
        {
            return 0;
        }
        var count = 0;
        var previous = input[^1];
        var from = (previous[axis] - edge) * sign;
        foreach (var point in input)
        {
            var to = (point[axis] - edge) * sign;
            if ((from < 0) != (to < 0))
            {
                output[count++] = Vector3.Lerp(previous, point, from / (from - to));
            }
            if (to >= 0)
            {
                output[count++] = point;
            }
            previous = point;
            from = to;
        }
        return count;
    }

    // new: Bounds of the visible samples, including one texel around the edges.
    private struct Region
    {
        public int Left, Top, Right, Bottom;

        public void Include(int x, int y)
        {
            Left = Right == 0 ? x - 1 : Math.Min(Left, x - 1);
            Top = Bottom == 0 ? y - 1 : Math.Min(Top, y - 1);
            Right = Math.Max(Right, x + 2);
            Bottom = Math.Max(Bottom, y + 2);
        }
    }
}
