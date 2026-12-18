using System.Numerics;
using System.Runtime.CompilerServices;
using WW.HostApi;
using WW.Runner.Assets;

namespace WW.Host.Common;

/// <summary>
/// Draws textured triangles into a <see cref="Framebuffer"/> with a depth test: perspective-correct texture and lightmap coordinates,
/// repeating textures, triangles cut at the near plane, no back-face culling (every polygon is drawn two-sided).
/// A mesh batch or a triangle wholly outside the view is dropped before any pixel work. One rasteriser per picture: it keeps its work buffers.
/// </summary>
// new: no original counterpart; the original's draw routines are hand-written assembly spans (Part_Draw_, Terrain_Draw_)
public sealed class TriangleRasterizer
{
    // a vertex in camera space with its attributes: x, y, z, u, v, brightness, lightmap u, lightmap v
    private const int Attributes = MeshBatch.Stride;
    private const float MinimumArea = 0.000001f;

    // outcodes: which side of the view's five planes a camera-space point is on (0 = inside all)
    private const int Behind = 1, LeftOut = 2, RightOut = 4, TopOut = 8, BottomOut = 16;

    private float[] _camera = new float[64 * Attributes];
    private int[] _outcodes = new int[64];
    private readonly float[] _polygon = new float[4 * Attributes];

    /// <summary>
    /// What the mesh batches drawn next are, written to the picture's pick buffer wherever they win the depth test (<see cref="WW.HostApi.ScenePick"/>). The nearest drawn thing
    /// at a pixel is its pick, as in the original's software path, where the last triangle that raised the depth word under the mouse set <c>gTargetId</c>.
    /// </summary>
    public int CurrentPick { get; set; } = WW.HostApi.ScenePick.None;
    internal StrategicRoom? Room { get; set; }
    internal bool FilterScenery { get; set; }
    private readonly ConditionalWeakTable<TextureImage, SceneryTexture> _scenery = new();
    private readonly ConditionalWeakTable<TextureImage, SceneryTexture> _foliage = new();
    internal float TreeDepth { get; set; }
    internal bool CutCanopy { get; set; }
    private readonly List<(int Offset, byte Red, byte Green, byte Blue)> _ceiling = [];

    // Draw the surviving ceiling dots last so they never write depth or intercept a click.
    internal void FinishCeiling(Framebuffer target)
    {
        foreach (var dot in _ceiling)
        {
            target.Rgba[dot.Offset] = dot.Red;
            target.Rgba[dot.Offset + 1] = dot.Green;
            target.Rgba[dot.Offset + 2] = dot.Blue;
        }
        _ceiling.Clear();
    }

    /// <summary>Draws all triangles of a placed batch.</summary>
    public void Draw(Framebuffer target, in ViewTransform view, in PlacedBatch placed)
    {
        var batch = placed.Batch;
        var source = batch.Vertices;
        if (_camera.Length < source.Length)
        {
            _camera = new float[source.Length];
        }
        var camera = _camera;
        var r = placed.Rotation;
        var o = placed.Offset;
        for (var i = 0; i < source.Length; i += Attributes)
        {
            float x = source[i], y = source[i + 1], z = source[i + 2];
            var wx = (x * r.M11) + (y * r.M21) + (z * r.M31) + o.X;
            var wy = (x * r.M12) + (y * r.M22) + (z * r.M32) + o.Y;
            var wz = (x * r.M13) + (y * r.M23) + (z * r.M33) + o.Z;
            var (cx, cy, cz) = view.ToCamera(wx, wy, wz);
            camera[i] = cx;
            camera[i + 1] = cy;
            camera[i + 2] = cz;
            Array.Copy(source, i + 3, camera, i + 3, Attributes - 3);
            camera[i + 5] *= placed.Brightness;
        }
        DrawCameraSpace(target, view, batch, camera, source.Length / Attributes);
    }

    /// <summary>
    /// Draws a mesh batch whose first <paramref name="vertexCount"/> vertices are already in camera space (<paramref name="camera"/>, <see cref="MeshBatch.Stride"/> floats each);
    /// the mesh batch gives the indices, the texture and the style.
    /// </summary>
    public void DrawCameraSpace(Framebuffer target, in ViewTransform view, MeshBatch batch, float[] camera, int vertexCount)
    {
        if (_outcodes.Length < vertexCount)
        {
            _outcodes = new int[vertexCount];
        }
        var all = -1;
        for (var k = 0; k < vertexCount; k++)
        {
            _outcodes[k] = Outcode(view, target, camera, k * Attributes);
            all &= _outcodes[k];
        }
        if (all != 0)
        {
            return;                                     // every vertex is beyond the same plane: nothing of the mesh batch is seen
        }
        var indices = batch.Indices;
        var surface = new Surface(batch, CurrentPick);
        if (!surface.Translucent && !surface.Blended && !surface.IndexWeighted)
        {
            if ((FilterScenery || TreeDepth > 0) && !surface.Masked)
                surface.Scenery = _scenery.GetValue(batch.Texture, static texture => new SceneryTexture(texture));
            else if (TreeDepth > 0 && surface.Masked)
            {
                surface.Scenery = _foliage.GetValue(batch.Texture, static texture =>
                    new SceneryTexture(texture with { Rgba = Gpu.TextureDilation.Of(texture) }));
                var t = Math.Clamp((TreeDepth - 8600) / 11400, 0, 1);
                surface.LeafFilter = t * t * (3 - 2 * t);
            }
        }
        for (var t = 0; t + 2 < indices.Length; t += 3)
        {
            int a = indices[t], b = indices[t + 1], c = indices[t + 2];
            if ((_outcodes[a] & _outcodes[b] & _outcodes[c]) != 0)
            {
                continue;
            }
            if (surface.OneSided || (Room is not null && surface.Kind != RoomSurface.Other))
            {
                var normal = Normal(camera, a, b, c);
                var at = a * Attributes;
                if (surface.OneSided && Vector3.Dot(normal, new(camera[at], camera[at + 1], camera[at + 2])) > 0) continue;
                if (Room is not null && surface.Kind != RoomSurface.Other)
                    surface.Kind = Classify(normal, view.Axes);
            }
            // Lightmap U marks ring triangles in the unlit party atlas (see ShadowAtlas.AddVertex).
            surface.Ring = surface.Blended && !surface.Masked && camera[a * Attributes + 6] == 1;
            var count = ClipNear(camera, a, b, c, _polygon);
            for (var k = 1; k + 1 < count; k++)
            {
                Fill(target, view, surface, _polygon, 0, k, k + 1);
            }
        }
    }

    // Test against world up in camera space before clipping the triangle.
    private static RoomSurface Classify(Vector3 normal, SceneMatrix axes)
    {
        var vertical = Vector3.Dot(normal, new(axes.M21, axes.M22, axes.M23));
        var squared = normal.LengthSquared();
        if (vertical * vertical < 0.01f * squared) return RoomSurface.Wall;
        return vertical * vertical > 0.99f * squared ? RoomSurface.Tread : RoomSurface.Building;
    }

    // The same normal determines whether a one-sided triangle faces away from the eye.
    // orig: RenderTile_ (tnew.c); a terrain polygon is drawn when the eye is on its outer side of its plane
    private static Vector3 Normal(float[] v, int a, int b, int c)
    {
        int pa = a * Attributes, pb = b * Attributes, pc = c * Attributes;
        float ux = v[pb] - v[pa], uy = v[pb + 1] - v[pa + 1], uz = v[pb + 2] - v[pa + 2];
        float wx = v[pc] - v[pa], wy = v[pc + 1] - v[pa + 1], wz = v[pc + 2] - v[pa + 2];
        float nx = (uy * wz) - (uz * wy), ny = (uz * wx) - (ux * wz), nz = (ux * wy) - (uy * wx);
        return new(nx, ny, nz);
    }

    // Which planes of the view (near, left, right, top, bottom) a camera-space point lies beyond; the side planes pass through the eye.
    private static int Outcode(in ViewTransform view, Framebuffer target, float[] v, int at)
    {
        float x = v[at] * view.FocalLength, y = v[at + 1] * view.FocalLength, z = v[at + 2];
        var code = z < ViewTransform.NearPlane ? Behind : 0;
        code |= x < -view.CenterX * z ? LeftOut : 0;
        code |= x > (target.Width - view.CenterX) * z ? RightOut : 0;
        code |= y > view.CenterY * z ? TopOut : 0;
        code |= y < -(target.Height - view.CenterY) * z ? BottomOut : 0;
        return code;
    }

    // Sutherland-Hodgman against z = NearPlane; at most four vertices come out of three.
    private static int ClipNear(float[] vertices, int a, int b, int c, float[] output)
    {
        var count = 0;
        for (var k = 0; k < 3; k++)
        {
            var from = (k == 0 ? a : k == 1 ? b : c) * Attributes;
            var to = (k == 0 ? b : k == 1 ? c : a) * Attributes;
            var fromIn = vertices[from + 2] >= ViewTransform.NearPlane;
            var toIn = vertices[to + 2] >= ViewTransform.NearPlane;
            if (fromIn)
            {
                Array.Copy(vertices, from, output, count * Attributes, Attributes);
                count++;
            }
            if (fromIn != toIn)
            {
                var along = (ViewTransform.NearPlane - vertices[from + 2]) / (vertices[to + 2] - vertices[from + 2]);
                for (var j = 0; j < Attributes; j++)
                {
                    output[(count * Attributes) + j] = vertices[from + j] + (along * (vertices[to + j] - vertices[from + j]));
                }
                count++;
            }
        }
        return count;
    }

    // Walks the triangle's bounding box row by row; the barycentric weights are linear in x and y, so they step by a constant along a row.
    private void Fill(Framebuffer target, in ViewTransform view, in Surface surface, float[] v, int i0, int i1, int i2)
    {
        var p0 = Project(view, v, i0);
        var p1 = Project(view, v, i1);
        var p2 = Project(view, v, i2);
        var area = ((p1.X - p0.X) * (p2.Y - p0.Y)) - ((p2.X - p0.X) * (p1.Y - p0.Y));
        if (Math.Abs(area) < MinimumArea)
        {
            return;
        }
        var minX = Math.Max(0, (int)MathF.Floor(MathF.Min(p0.X, MathF.Min(p1.X, p2.X))));
        var maxX = Math.Min(target.Width - 1, (int)MathF.Ceiling(MathF.Max(p0.X, MathF.Max(p1.X, p2.X))));
        var minY = Math.Max(0, (int)MathF.Floor(MathF.Min(p0.Y, MathF.Min(p1.Y, p2.Y))));
        var maxY = Math.Min(target.Height - 1, (int)MathF.Ceiling(MathF.Max(p0.Y, MathF.Max(p1.Y, p2.Y))));
        if (minX > maxX || minY > maxY)
        {
            return;
        }
        var inverseArea = 1f / area;
        var texelScale = 0f;
        if (surface.Scenery is not null)
        {
            // Compare the triangle's texture area to its projected area.
            // Perspective scales that ratio by z³ at the pixel, divided
            // by the product of the three vertex depths.
            var a = i0 * Attributes + 3;
            var b = i1 * Attributes + 3;
            var c = i2 * Attributes + 3;
            var uvArea = (v[b] - v[a]) * (v[c + 1] - v[a + 1]) - (v[c] - v[a]) * (v[b + 1] - v[a + 1]);
            texelScale = MathF.Abs(uvArea * inverseArea) * surface.Width * surface.Height * p0.InvZ * p1.InvZ * p2.InvZ;
        }
        if (surface.LeafFilter > 0)
        {
            // Match the distant leaf filter in world.hlsl. Each step
            // down the mip chain covers four times the texture area.
            texelScale *= MathF.Pow(4, surface.LeafFilter);
        }
        var step0 = (p1.Y - p2.Y) * inverseArea;        // d(w0)/dx
        var step1 = (p2.Y - p0.Y) * inverseArea;        // d(w1)/dx
        for (var y = minY; y <= maxY; y++)
        {
            float px = minX + 0.5f, py = y + 0.5f;
            var w0 = (((p1.X - px) * (p2.Y - py)) - ((p2.X - px) * (p1.Y - py))) * inverseArea;
            var w1 = (((p2.X - px) * (p0.Y - py)) - ((p0.X - px) * (p2.Y - py))) * inverseArea;
            var row = y * target.Width;
            for (var x = minX; x <= maxX; x++, w0 += step0, w1 += step1)
            {
                var w2 = 1f - w0 - w1;
                if (w0 < 0 || w1 < 0 || w2 < 0)
                {
                    continue;
                }
                Shade(target, view, surface, row + x, p0, p1, p2, w0, w1, w2, texelScale);
            }
        }
    }

    // One pixel inside the triangle: depth test, texture, brightness, lightmap, blend.
    private void Shade(Framebuffer target, in ViewTransform view, in Surface surface, int pixel, in Projected p0, in Projected p1, in Projected p2, float w0, float w1, float w2, float texelScale)
    {
        var depth = target.Depth;
        var invZ = (w0 * p0.InvZ) + (w1 * p1.InvZ) + (w2 * p2.InvZ);
        if (invZ <= depth[pixel])
        {
            return;
        }
        // attributes are linear in screen space after dividing by z: undo that per pixel
        var z = 1f / invZ;
        var light = 1f;
        var selectable = true;
        var backdrop = false;
        var coverage = surface.Ring ? 1 : TreeDepth > 0 && (CutCanopy || surface.LeafFilter > 0)
            ? FilterTree(view, pixel % target.Width, pixel / target.Width, z, surface.LeafFilter, ref texelScale)
            : Room?.Pixel(view, pixel % target.Width, pixel / target.Width, z, surface.Kind,
                out light, out selectable, out backdrop) ?? 1;
        // Match PSRoom. Weight the darkest shades most strongly so even
        // a dimly lit stair can show behind a black cut near the lens.
        if (backdrop)
        {
            var offset = 2 * StrategicRoom.Radius * (1 - MathF.Sqrt(light));
            invZ = Math.Min(1, z / 1600) / (65536 + z + offset);
            if (invZ <= depth[pixel]) return;
        }
        if (coverage == 0)
        {
            return;
        }
        var u = ((w0 * p0.U) + (w1 * p1.U) + (w2 * p2.U)) * z;
        var v = ((w0 * p0.V) + (w1 * p1.V) + (w2 * p2.V)) * z;
        var brightness = ((w0 * p0.Bright) + (w1 * p1.Bright) + (w2 * p2.Bright)) * z;
        var texels = surface.Texels;
        Vector4 colour;
        if (surface.Scenery is { } scenery)
        {
            colour = scenery.Sample(u, v, texelScale * z * z * z);
            if (surface.Masked)
            {
                DrawLeaf(target, pixel, colour, coverage, brightness);
                // Only solid parts of the original mask intercept a click.
                if (coverage == 1 && texels[surface.TexelOffset(u, v) + 3] != 0)
                {
                    depth[pixel] = invZ;
                    target.Pick[pixel] = surface.Pick;
                }
                return;
            }
        }
        else
        {
            var at = surface.TexelOffset(u, v);
            if (surface.Masked && texels[at + 3] == 0) return;
            if (surface.IndexWeighted)
            {
                var weight = texels[at + 3] - surface.Cut;
                if (weight > 0) Weigh(target.Rgba, pixel * 4, texels, at, brightness, weight / 256f);
                return;
            }
            if (surface.Blended)
            {
                Mix(target.Rgba, pixel * 4, texels, at, brightness * texels[at + 3] / 255f);
                return;
            }
            colour = new Vector4(texels[at], texels[at + 1], texels[at + 2], 255);
        }
        float red = colour.X * brightness, green = colour.Y * brightness, blue = colour.Z * brightness;
        if (surface.Luxels is { } luxels)
        {
            var lu = ((w0 * p0.LightU) + (w1 * p1.LightU) + (w2 * p2.LightU)) * z;
            var lv = ((w0 * p0.LightV) + (w1 * p1.LightV) + (w2 * p2.LightV)) * z;
            var shade = SampleLight(surface, luxels, lu, lv);
            red *= shade.X;
            green *= shade.Y;
            blue *= shade.Z;
        }
        WritePixel(target, surface, pixel, invZ, coverage, red * light, green * light, blue * light, selectable);
    }

    // Orbit and zoom move leaves faster near the edge of the view.
    // Widen the texture sample there, including on upright tree sprites.
    private float FilterTree(in ViewTransform view, int x, int y, float depth, float filter, ref float texelScale)
    {
        var dx = (x + 0.5f - view.CenterX) / view.FocalLength;
        var dy = (y + 0.5f - view.CenterY) / view.FocalLength;
        var radiusSquared = dx * dx + dy * dy;
        texelScale *= 1 + 0.5f * filter * Math.Min(radiusSquared, 1);
        if (!CutCanopy) return 1;

        // Match CutCanopy. Only the crown opens around the party.
        var edge = (radiusSquared - 0.12f) / 0.34f;
        var behind = (depth / TreeDepth - 0.88f) * 5;
        var cover = Math.Clamp(Math.Max(edge, behind), 0, 1);
        return cover * cover * (3 - 2 * cover);
    }

    // Blend the part of the pixel occupied by leaves over the scenery.
    // The opening around the party also fades continuously.
    private static void DrawLeaf(Framebuffer target, int pixel, Vector4 leaf, float coverage, float brightness)
    {
        var amount = coverage * (leaf.W / 255f);
        var rgba = target.Rgba;
        var at = pixel * 4;
        for (var c = 0; c < 3; c++)
        {
            var shade = Math.Min(255, leaf[c] * brightness);
            rgba[at + c] = (byte)MathF.Round(float.Lerp(rgba[at + c], shade, amount));
        }
    }

    private void WritePixel(Framebuffer target, in Surface surface, int pixel, float invZ, float coverage,
        float red, float green, float blue, bool selectable)
    {
        var rgba = target.Rgba;
        var o = pixel * 4;
        if (surface.Translucent)
        {
            rgba[o] = (byte)((rgba[o] + Math.Min(red, 255f)) / 2);
            rgba[o + 1] = (byte)((rgba[o + 1] + Math.Min(green, 255f)) / 2);
            rgba[o + 2] = (byte)((rgba[o + 2] + Math.Min(blue, 255f)) / 2);
            return;
        }
        static byte Channel(float value) => (byte)Math.Min(value, 255f);
        if (coverage < 1)
        {
            _ceiling.Add((o, Channel(red), Channel(green), Channel(blue)));
            return;
        }
        rgba[o] = Channel(red);
        rgba[o + 1] = Channel(green);
        rgba[o + 2] = Channel(blue);
        target.Depth[pixel] = invZ;
        target.Pick[pixel] = selectable ? surface.Pick : ScenePick.None;
    }

    // a glow's or a blended texel over the pixel: added at its weight, or the pixel taken toward it by its weight; the depth is not written
    private static void Mix(byte[] rgba, int o, byte[] texels, int at, float weight)
    {
        for (var c = 0; c < 3; c++)
        {
            var mixed = rgba[o + c] + ((texels[at + c] - rgba[o + c]) * Math.Clamp(weight, 0f, 1f));
            rgba[o + c] = (byte)Math.Clamp(mixed, 0f, 255f);
        }
    }

    // the texel's colour, darkened by the brightness, over what is behind by the weight (the effects' mode 4)
    // orig: asm_TriChunkAlphaFade_ (_mpoly.ASM); out = (src w + dst (256 - w)) / 256, the light table's row giving src
    private static void Weigh(byte[] rgba, int o, byte[] texels, int at, float brightness, float weight)
    {
        for (var c = 0; c < 3; c++)
        {
            var mixed = (texels[at + c] * brightness * weight) + (rgba[o + c] * (1f - weight));
            rgba[o + c] = (byte)Math.Clamp(mixed, 0f, 255f);
        }
    }

    // Interpolate the nearest four luxels, clamping at the edge of the lightmap.
    private static Vector3 SampleLight(in Surface surface, byte[] luxels, float lu, float lv)
    {
        var fx = (lu * surface.LightWidth) - 0.5f;
        var fy = (lv * surface.LightHeight) - 0.5f;
        var x0 = (int)MathF.Floor(fx);
        var y0 = (int)MathF.Floor(fy);
        var ax = fx - x0;
        var ay = fy - y0;
        var l00 = LightAt(surface, luxels, x0, y0);
        var l10 = LightAt(surface, luxels, x0 + 1, y0);
        var l01 = LightAt(surface, luxels, x0, y0 + 1);
        var l11 = LightAt(surface, luxels, x0 + 1, y0 + 1);
        return new Vector3(
            Lerp(Lerp(l00.R, l10.R, ax), Lerp(l01.R, l11.R, ax), ay) / 255f,
            Lerp(Lerp(l00.G, l10.G, ax), Lerp(l01.G, l11.G, ax), ay) / 255f,
            Lerp(Lerp(l00.B, l10.B, ax), Lerp(l01.B, l11.B, ax), ay) / 255f);
    }

    private static float Lerp(float a, float b, float t) => a + ((b - a) * t);

    private static (byte R, byte G, byte B) LightAt(in Surface surface, byte[] luxels, int column, int row)
    {
        var at = ((Math.Clamp(row, 0, surface.LightHeight - 1) * surface.LightWidth) + Math.Clamp(column, 0, surface.LightWidth - 1)) * 4;
        return (luxels[at], luxels[at + 1], luxels[at + 2]);
    }

    // new: no original counterpart; what the pixel loop reads of a mesh batch, taken out of it once per batch
    private struct Surface(MeshBatch batch, int pick)
    {
        public readonly int Pick = pick;
        public RoomSurface Kind = ScenePick.IsBspModel(pick) ? RoomSurface.Building : RoomSurface.Other;
        public bool Ring;
        public SceneryTexture? Scenery;
        public float LeafFilter;
        public readonly byte[] Texels = batch.Texture.Rgba;
        public readonly int Width = batch.Texture.Width;
        public readonly int Height = batch.Texture.Height;
        public readonly bool Masked = (batch.Style & MeshStyle.Masked) != 0;
        public readonly bool Translucent = (batch.Style & MeshStyle.Translucent) != 0;
        public readonly bool IndexWeighted = (batch.Style & MeshStyle.IndexWeighted) != 0;
        public readonly int Cut = batch.Cut;
        public readonly bool Blended = (batch.Style & MeshStyle.Blended) != 0;
        public readonly bool OneSided = (batch.Style & MeshStyle.OneSided) != 0;
        public readonly byte[]? Luxels = batch.Lightmap?.Rgba;
        public readonly int LightWidth = batch.Lightmap?.Width ?? 0;
        public readonly int LightHeight = batch.Lightmap?.Height ?? 0;

        public readonly int TexelOffset(float u, float v)
        {
            var x = SceneryTexture.Wrap((int)MathF.Floor(u * Width), Width);
            var y = SceneryTexture.Wrap((int)MathF.Floor(v * Height), Height);
            return (y * Width + x) * 4;
        }
    }

    // new: no original counterpart; one vertex after projection, with its attributes divided by depth
    private readonly record struct Projected(float X, float Y, float InvZ, float U, float V, float Bright, float LightU, float LightV);

    private static Projected Project(in ViewTransform view, float[] v, int index)
    {
        var at = index * Attributes;
        var invZ = 1f / v[at + 2];
        return new Projected(
            view.CenterX + (view.FocalLength * v[at] * invZ),
            view.CenterY - (view.FocalLength * v[at + 1] * invZ),
            invZ, v[at + 3] * invZ, v[at + 4] * invZ, v[at + 5] * invZ, v[at + 6] * invZ, v[at + 7] * invZ);
    }
}
