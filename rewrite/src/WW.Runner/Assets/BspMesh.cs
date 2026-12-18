using System.Numerics;
using WW.Content.Bsp;
using WW.Content.Textures;

namespace WW.Runner.Assets;

/// <summary>
/// The faces of a building (every BSP model: the static building and the doors, which stand closed) as triangles in world units relative to the building's origin (the BSP points times 16, as Bsp2WorldTrans_ does); the host adds the
/// building's world origin. Every face is a mesh batch of its own: the texture colour at full brightness times its corners' light (<see cref="BspVertexLight"/>),
/// carried across the face as the original's software renderer does; no lightmap (that is the 3D card's). The faces are kept per BSP model too (<see cref="ModelBatches"/>), so a
/// host can draw a moved door where the scene says (<c>SceneBspModel</c>).
/// </summary>
// orig: Bsp2WorldTrans_ (bspfile.c) the scale
// orig: bsp_sort_ (bsp.c) the corners' light (BspVertexLight)
// orig: bsp_3DCard_PolyDraw_, bsp_sort_ (bsp.c); the faces drawn as terrain (TerrainFaces)
// CompleteBSPFile_ (bspfile.c) the face, edge and texinfo lumps
public sealed class BspMesh
{
    private const float TextureScaleUnits = 32f;      // orig: bsp_3DCard_PolyDraw_ (SDK levels.md section 2): u = (dot(P, s.xyz) + s.w * 0.25) / 32, 1.0 = one texture repeat
    private const float TextureOriginWeight = 0.25f;  // the texinfo's origin term is added with this weight
    private const float WorldPerBspUnit = 16f;       // Bsp2WorldTrans_ scales a BSP point by 16 and adds the building's origin

    /// <summary>The mesh batches of the building's faces, every model's.</summary>
    public IReadOnlyList<MeshBatch> Batches { get; }

    /// <summary>The mesh batches of each BSP model's faces, by model number (0 is the building itself).</summary>
    public IReadOnlyList<IReadOnlyList<MeshBatch>> ModelBatches { get; }

    /// <summary>
    /// The level faces the original draws as terrain, not with their own texture: each a polygon (world units relative to the building's origin) that a host
    /// lays the terrain's tiles on (<see cref="TerrainMesh.Floor"/>). They are not in <see cref="Batches"/>.
    /// </summary>
    public IReadOnlyList<Vector3[]> TerrainFaces { get; }

    // the texinfo's flag of a face drawn as terrain (the byte at +0x2E, bit 1)
    private const int TerrainFaceFlag = 0x20000;
    private const int WaterFaceFlag = 0x8000;

    /// <summary>
    /// Builds the faces from the parsed files of one building; <paramref name="picture"/> gives a texture's picture in place of the one made from the wad (a
    /// mod's, <see cref="ModPictures"/>), or none. Water uses the shared animated picture from syswat.twd.
    /// </summary>
    public BspMesh(BspLevel level, TextureWad wad, Func<WadTexture, TextureImage, TextureImage>? picture = null, TextureImage? water = null)
    {
        var textures = wad.Textures.Select(t => WadPicture.Of(wad, t, picture)).ToArray();
        var batches = new List<MeshBatch>();
        var byModel = level.Models.Select(_ => new List<MeshBatch>()).ToArray();
        var modelOfFace = new int[level.Faces.Count];
        Array.Fill(modelOfFace, -1);
        for (var m = 0; m < level.Models.Count; m++)
        {
            for (var f = level.Models[m].FirstFace; f < level.Models[m].FirstFace + level.Models[m].FaceCount && f < modelOfFace.Length; f++)
            {
                modelOfFace[f] = m;
            }
        }
        var terrainFaces = new List<Vector3[]>();
        for (var f = 0; f < level.Faces.Count; f++)
        {
            var face = level.Faces[f];
            var info = level.TexInfos[face.TexInfoIndex];
            if (info.IsNoDraw || face.SurfEdgeCount < 3)
            {
                continue;
            }
            if (info.Flags > 0 && (info.Flags & TerrainFaceFlag) != 0)
            {
                // a level face (its plane's normal straight up or down) is drawn as terrain; a slanted one is not drawn at all
                if (Math.Abs(level.Planes[face.PlaneIndex].Normal.Y) == 1f)
                {
                    terrainFaces.Add(Corners(level, face));
                }
                continue;
            }
            // orig: bsp_3DCard_PolyDraw_ (bsp.c) selects the water pass before consulting the local texture index.
            var wet = info.Flags > 0 && (info.Flags & WaterFaceFlag) != 0;
            var texture = wet ? water : textures.ElementAtOrDefault(info.TextureIndex);
            if (texture is null)
            {
                continue;
            }
            var batch = FaceBatch(level, face, info, texture, wet);
            batches.Add(batch);
            if (byModel.Length > 0)
            {
                byModel[Math.Max(modelOfFace[f], 0)].Add(batch);  // a face no model names stays with the building
            }
        }
        Batches = batches;
        ModelBatches = byModel;
        TerrainFaces = terrainFaces;
    }

    // a face's corners in world units relative to the building's origin, in the face's order
    private static Vector3[] Corners(BspLevel level, BspFace face)
    {
        var corners = new Vector3[face.SurfEdgeCount];
        for (var k = 0; k < corners.Length; k++)
        {
            var edge = level.SurfEdges[face.FirstSurfEdge + k];
            corners[k] = level.Vertices[edge >= 0 ? level.Edges[edge].Vertex0 : level.Edges[-edge].Vertex1] * WorldPerBspUnit;
        }
        return corners;
    }

    private static MeshBatch FaceBatch(BspLevel level, BspFace face, BspTexInfo info, TextureImage texture, bool wet)
    {
        var vertices = new List<float>();
        var count = face.SurfEdgeCount;
        for (var k = 0; k < count; k++)
        {
            var edge = level.SurfEdges[face.FirstSurfEdge + k];
            var corner = level.Vertices[edge >= 0 ? level.Edges[edge].Vertex0 : level.Edges[-edge].Vertex1];
            var s = (corner.X * info.SAxis.X) + (corner.Y * info.SAxis.Y) + (corner.Z * info.SAxis.Z) + info.SAxis.W;
            var t = (corner.X * info.TAxis.X) + (corner.Y * info.TAxis.Y) + (corner.Z * info.TAxis.Z) + info.TAxis.W;
            var brightness = wet ? 1f : BspVertexLight.Brightness(BspVertexLight.Corner(level, face.FirstSurfEdge + k));
            var textureU = (s - info.SAxis.W + (TextureOriginWeight * info.SAxis.W)) / TextureScaleUnits;
            var textureV = (t - info.TAxis.W + (TextureOriginWeight * info.TAxis.W)) / TextureScaleUnits;
            vertices.AddRange([corner.X * WorldPerBspUnit, corner.Y * WorldPerBspUnit, corner.Z * WorldPerBspUnit, textureU, textureV, brightness, 0f, 0f]);
        }
        var indices = new List<int>();
        for (var k = 1; k + 1 < count; k++)
        {
            indices.AddRange([0, k, k + 1]);
        }
        // Water has opposite faces above and below the same surface. Blend only the one facing the camera.
        var style = wet ? MeshStyle.Translucent | MeshStyle.OneSided : MeshStyle.None;
        // orig: bsp_3DCard_PolyDraw_ (bsp.c) checks for an exactly vertical plane when g_nosideh2o is set.
        if (wet && level.Planes[face.PlaneIndex].Normal.Y == 0f)
        {
            style |= MeshStyle.InteriorOnly;
        }
        return new MeshBatch([.. vertices], [.. indices], texture, null, style);
    }
}
