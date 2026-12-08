using System.Numerics;

namespace WW.Content.Bsp;

/// <summary>Axis-aligned box stored as 16-bit integers (node and leaf bounds).</summary>
// orig: CreateBSPFile_ (bspfile.c)
public readonly record struct BspBox16(short MinX, short MinY, short MinZ, short MaxX, short MaxY, short MaxZ);

/// <summary>What fills a BSP leaf; the numbers are the Quake values stored in the leaf lump.</summary>
// orig: InBspWater_ (scenload.c) tests -3 (water) and -5 (lava); the other values are the Quake names
public enum BspContents
{
    /// <summary>Open space.</summary>
    Empty = -1,
    /// <summary>Solid rock.</summary>
    Solid = -2,
    /// <summary>Water (InBspWater_ answers 1).</summary>
    Water = -3,
    /// <summary>Slime: occurs in 10 level files but InBspWater_ treats it like empty space.</summary>
    Slime = -4,
    /// <summary>Lava (InBspWater_ answers 3).</summary>
    Lava = -5,
    /// <summary>Sky (Quake value; not seen in the game files).</summary>
    Sky = -6,
}

/// <summary>A splitting plane: <c>normal . p = distance</c>.</summary>
// orig: CreateBSPFile_ (bspfile.c)
public sealed record BspPlane(Vector3 Normal, float Distance, int AxisType);

/// <summary>An interior node of the render tree (hull 0). A negative child c means leaf <c>-(c+1)</c>.</summary>
// orig: CreateBSPFile_ (bspfile.c)
public sealed record BspNode(int PlaneIndex, short FrontChild, short BackChild, BspBox16 Bounds, ushort FirstFace, ushort FaceCount);

/// <summary>An interior node of a collision hull. A negative child is a <see cref="BspContents"/> value.</summary>
// orig: CreateBSPFile_ (bspfile.c)
public sealed record BspClipNode(int PlaneIndex, short FrontChild, short BackChild);

/// <summary>A leaf of the render tree.</summary>
// orig: CreateBSPFile_ (bspfile.c)
public sealed record BspLeaf(
    BspContents Contents,
    int VisibilityOffset,
    BspBox16 Bounds,
    ushort FirstMarkSurface,
    ushort MarkSurfaceCount,
    byte AmbientLight,
    byte AmbientUnused1,
    byte AmbientUnused2,
    byte AmbientUnused3);

/// <summary>How a face maps a texture; 52 bytes in the file (Quake has 40).</summary>
// orig: CompleteBSPFile_ (bspfile.c)
public sealed record BspTexInfo(Vector4 SAxis, Vector4 TAxis, Vector3 TextureOrigin, int Flags, int Runtime)
{
    /// <summary>Flags value meaning "no texture, face is not drawn".</summary>
    public bool IsNoDraw => Flags == -1;

    /// <summary>Index into the level's texture list (flag bits 0-11).</summary>
    public int TextureIndex => Flags & 0xFFF;
}

/// <summary>A polygon of the level.</summary>
// orig: CompleteBSPFile_ (bspfile.c)
public sealed record BspFace(
    short PlaneIndex,
    short Side,
    int FirstSurfEdge,
    short SurfEdgeCount,
    short TexInfoIndex,
    IReadOnlyList<byte> LightStyles,
    int LightOffset);

/// <summary>An edge between two vertex indices.</summary>
// orig: CompleteBSPFile_ (bspfile.c)
public readonly record struct BspEdge(ushort Vertex0, ushort Vertex1);

/// <summary>A sub-model (the world is model 0; doors are the others).</summary>
// orig: CreateBSPFile_ (bspfile.c)
public sealed record BspModel(
    Vector3 Mins,
    Vector3 Maxs,
    Vector3 Origin,
    IReadOnlyList<int> HeadNodes,
    int VisLeafCount,
    int FirstFace,
    int FaceCount,
    int EntityIndex);
