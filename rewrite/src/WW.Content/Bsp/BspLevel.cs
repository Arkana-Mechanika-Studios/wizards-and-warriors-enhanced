using System.Numerics;

namespace WW.Content.Bsp;

/// <summary>A parsed level BSP file (Quake version 28 layout with the game's 52-byte texinfo and 68-byte model records).</summary>
// orig: LoadBSPFile_ (bspfile.c) whole-file loader; CreateBSPFile_ and CompleteBSPFile_ (bspfile.c) load the same lumps in two groups
public sealed record BspLevel(
    int Version,
    string EntityText,
    IReadOnlyList<BspEntity> Entities,
    IReadOnlyList<BspLightEntity> Lights,
    IReadOnlyList<BspDoorEntity> Doors,
    IReadOnlyList<BspPlane> Planes,
    IReadOnlyList<Vector3> Vertices,
    ReadOnlyMemory<byte> Visibility,
    IReadOnlyList<BspNode> Nodes,
    IReadOnlyList<BspTexInfo> TexInfos,
    IReadOnlyList<BspFace> Faces,
    IReadOnlyList<ushort> Lighting,
    IReadOnlyList<BspClipNode> ClipNodes,
    IReadOnlyList<BspLeaf> Leaves,
    IReadOnlyList<ushort> MarkSurfaces,
    IReadOnlyList<BspEdge> Edges,
    IReadOnlyList<int> SurfEdges,
    IReadOnlyList<BspModel> Models)
{
    /// <summary>Reads a whole .bsp file; raises <see cref="ContentFormatException"/> when the lump table or a record is malformed.</summary>
    public static BspLevel Parse(ReadOnlyMemory<byte> file) => BspLevelReader.Read(file);
}
