using WW.HostApi;
using WW.Runner.Assets;

namespace WW.Host.Sdl.Gpu;

/// <summary>
/// What stands still in a level, built once on the GPU: the whole terrain (one part a tile texture), every building of the level's list with its lightmaps packed
/// into pages, and the outdoor water. The meshes come from the runner's assets (<see cref="SceneAssets"/>), the same the software renderer draws.
/// </summary>
// new: no original counterpart; stands in for Terrain_Draw_ and the BSP drawing's per-frame work, done once
internal sealed class LevelGeometry
{
    // Keep outdoor tiles separate from building faces that share their textures.
    public const int OutdoorTiles = -1;
    private readonly GpuMesh?[] _buildings;

    /// <summary>Builds the level's terrain and buildings, and its water from the scene; the copies go at the next flush.</summary>
    public LevelGeometry(GpuDevice gpu, GpuUploads uploads, GpuTextures textures, SceneAssets assets, IReadOnlyList<string> bspNames, in SceneFrame scene)
    {
        Spoke = scene.Spoke;
        var floors = new List<MeshBatch>();
        foreach (var placement in scene.PlacementSpan)
        {
            floors.AddRange(assets.Floor(scene.Spoke, bspNames[placement.BspId], placement.Origin));
        }
        Terrain = BuildTerrain(gpu, uploads, textures, assets.Terrain(scene.Spoke), floors);
        _buildings = new GpuMesh?[bspNames.Count];
        foreach (var placement in scene.PlacementSpan)
        {
            if (assets.Building(bspNames[placement.BspId]) is { } building)
            {
                _buildings[placement.BspId] = BuildBuilding(gpu, uploads, textures, building, scene.Water, placement.Origin);
            }
        }
        Water = BuildWater(gpu, uploads, textures, scene.Water, assets.Water);
    }

    /// <summary>The world segment it was built for.</summary>
    public int Spoke { get; }

    /// <summary>The terrain, null where the level has none.</summary>
    public GpuMesh? Terrain { get; }

    /// <summary>The outdoor water, null where there is none.</summary>
    public GpuMesh? Water { get; }

    /// <summary>Each placement has its own water coverage. A missing building has no mesh.</summary>
    public GpuMesh? Building(int id) => _buildings[id];

    // every chunk of the terrain, gathered by tile texture: about 166,000 triangles for spoke 0, drawn whole (the GPU culls what is off the picture); then the
    // buildings' faces drawn as terrain (SceneAssets.Floor)
    private static GpuMesh? BuildTerrain(GpuDevice gpu, GpuUploads uploads, GpuTextures textures, TerrainMesh? terrain, IReadOnlyList<MeshBatch> floors)
    {
        if (terrain is null)
        {
            return null;
        }
        var builder = new MeshBuilder();
        unsafe
        {
            for (var cz = 0; cz * TerrainMesh.ChunkTiles < terrain.Height; cz++)
            {
                for (var cx = 0; cx * TerrainMesh.ChunkTiles < terrain.Width; cx++)
                {
                    foreach (var batch in terrain.Chunk(cx, cz))
                    {
                        builder.Add(batch.Vertices, batch.Indices, (nint)textures.Of(batch.Texture), (nint)textures.White, batch.Style, group: OutdoorTiles);
                    }
                }
            }
            foreach (var batch in floors)
            {
                builder.Add(batch.Vertices, batch.Indices, (nint)textures.Of(batch.Texture), (nint)textures.White, batch.Style);
            }
        }
        return builder.IsEmpty ? null : builder.Build(gpu, uploads);
    }

    // a building's faces with their lightmaps in pages; one part a BSP model, texture and page, so a moved door draws on its own
    private static unsafe GpuMesh BuildBuilding(GpuDevice gpu, GpuUploads uploads, GpuTextures textures, BspMesh building, SceneWater water, SceneVec3 origin)
    {
        var faces = building.ModelBatches.SelectMany((batches, model) => batches.Select(batch => (Model: model, Batch: batch))).ToList();
        var atlas = new LightmapAtlas([.. faces.Select(f => f.Batch.Lightmap)]);
        var pages = atlas.Pages.Select(p => (nint)textures.Make(p.Width, p.Height, p.Rgba, mipmaps: false)).ToArray();
        var builder = new MeshBuilder();
        for (var f = 0; f < faces.Count; f++)
        {
            var (model, batch) = faces[f];
            var vertices = (float[])batch.Vertices.Clone();
            for (var at = 0; at < vertices.Length; at += MeshBatch.Stride)
            {
                (vertices[at + 6], vertices[at + 7]) = atlas.Map(f, batch.Lightmap, vertices[at + 6], vertices[at + 7]);
            }
            var style = WaterTiles.InteriorOnly(batch, model, water, origin) ? batch.Style | MeshStyle.InteriorOnly : batch.Style;
            builder.Add(vertices, batch.Indices, (nint)textures.Of(batch.Texture), pages[atlas.Places[f].Page], style, group: model);
        }
        return builder.Build(gpu, uploads);
    }

    // a quad a wet tile, each corner at its wave's rest, with the wave's amplitude where the corner waves and the wave's speeds for the vertex shader (world.hlsl, VSWater)
    private static unsafe GpuMesh? BuildWater(GpuDevice gpu, GpuUploads uploads, GpuTextures textures, SceneWater water, TextureImage picture)
    {
        var builder = new MeshBuilder();
        var quad = WaterTiles.Quad(picture);
        for (var z = 0; z < water.Height; z++)
        {
            for (var x = 0; x < water.Width; x++)
            {
                if (WaterTiles.Fill(water, x, z, quad.Vertices))
                {
                    builder.Add(quad.Vertices, quad.Indices, (nint)textures.Of(picture), (nint)textures.White, quad.Style);
                }
            }
        }
        return builder.IsEmpty ? null : builder.Build(gpu, uploads);
    }
}
