using WW.HostApi;
using WW.Runner.Assets;

namespace WW.Host.Common;

// new: shared by the software and GPU renderers so the terrain and a building never draw the same pond twice.
internal static class WaterTiles
{
    private const float Size = TerrainMesh.TileSize;

    // Doors and lifts can move independently of the terrain. Only the static building has fixed coverage.
    public static bool InteriorOnly(MeshBatch face, int model, SceneWater water, SceneVec3 origin) =>
        (face.Style & MeshStyle.InteriorOnly) != 0 ||
        (model == 0 && (face.Style & MeshStyle.Translucent) != 0 && Covered(water, origin, face.Vertices));

    // A flat face belongs to the outdoor waves if every tile under its bounds has the same resting height.
    public static bool Covered(SceneWater water, SceneVec3 origin, ReadOnlySpan<float> vertices)
    {
        if (water.TileSpan.IsEmpty || vertices.IsEmpty)
        {
            return false;
        }
        var (left, right) = (vertices[0], vertices[0]);
        var (top, bottom) = (vertices[2], vertices[2]);
        for (var i = MeshBatch.Stride; i < vertices.Length; i += MeshBatch.Stride)
        {
            if (vertices[i + 1] != vertices[1])
            {
                return false;
            }
            left = Math.Min(left, vertices[i]);
            right = Math.Max(right, vertices[i]);
            top = Math.Min(top, vertices[i + 2]);
            bottom = Math.Max(bottom, vertices[i + 2]);
        }
        var firstX = (int)MathF.Floor((origin.X + left) / Size);
        var firstZ = (int)MathF.Floor((origin.Z + top) / Size);
        var endX = (int)MathF.Ceiling((origin.X + right) / Size);
        var endZ = (int)MathF.Ceiling((origin.Z + bottom) / Size);
        if (firstX < 0 || firstZ < 0 || endX > water.Width || endZ > water.Height)
        {
            return false;
        }
        for (var z = firstZ; z < endZ; z++)
        {
            for (var x = firstX; x < endX; x++)
            {
                if (!TryWave(water, x, z, out var wave) || wave.Rest != origin.Y + vertices[1])
                {
                    return false;
                }
            }
        }
        return true;
    }

    // One tile's reusable quad. The GPU uses the last three vertex fields for amplitude and speeds.
    public static MeshBatch Quad(TextureImage picture) =>
        new(new float[4 * MeshBatch.Stride], [0, 1, 2, 2, 1, 3], picture, null, MeshStyle.Translucent);

    public static bool Fill(SceneWater water, int x, int z, Span<float> vertices)
    {
        if (!TryWave(water, x, z, out var wave))
        {
            return false;
        }
        for (var k = 0; k < 4; k++)
        {
            var (cx, cz) = (x + (k & 1), z + (k >> 1));
            var corner = cx < water.Width && cz < water.Height ? water.TileSpan[cz * water.Width + cx] : default;
            var at = k * MeshBatch.Stride;
            (vertices[at], vertices[at + 1], vertices[at + 2]) = (cx * Size, wave.Rest, cz * Size);
            (vertices[at + 3], vertices[at + 4]) = (cx, cz);
            vertices[at + 5] = corner.CornerWaves ? wave.Amplitude : 0f;
            (vertices[at + 6], vertices[at + 7]) = (wave.SpeedX, wave.SpeedZ);
        }
        return true;
    }

    // orig: Terrain_IsUnderwater_ (terrain.c). The same corner heights as VSWater in world.hlsl.
    public static void ApplyWaves(Span<float> vertices, int phase)
    {
        const float radians = MathF.Tau / 1024;
        for (var i = 0; i < vertices.Length; i += MeshBatch.Stride)
        {
            var amplitude = vertices[i + 5];
            if (amplitude != 0f)
            {
                var along = ((int)(vertices[i] / 16) + (int)(phase * vertices[i + 6])) & 1023;
                var across = ((int)(vertices[i + 2] / 16) + (int)(phase * vertices[i + 7])) & 1023;
                vertices[i + 1] += amplitude * (MathF.Sin(along * radians) + MathF.Cos(across * radians));
            }
            vertices[i + 5] = 1f; // the software rasterizer expects brightness here
        }
    }

    private static bool TryWave(SceneWater water, int x, int z, out SceneWave wave)
    {
        var index = water.TileSpan[z * water.Width + x].Wave;
        var wet = index > 0 && index < water.WaveCount;
        wave = wet ? water.WaveSpan[index] : default;
        return wet;
    }
}
