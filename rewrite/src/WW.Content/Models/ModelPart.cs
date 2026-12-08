using WW.Core;

namespace WW.Content.Models;

/// <summary>
/// One part of a model: its own vertices, polygons and textures (717 retail models have one part, 10 two, 1 three).
/// Vertices are numbered consecutively over the part's vertex paths; corners refer to them by that number.
/// </summary>
/// <param name="Flags">
/// Part flags as stored; 0 in every retail file. At run time the game sets bits here (8, 0x10 hidden, 0x20 y-locked sprite,
/// 0x40 perspective-correct), so a non-zero stored value would pre-set them.
/// </param>
/// <param name="Levels">Levels of detail: one for version 9, four for version 10 (the engine picks by camera depth).</param>
/// <param name="GroupCount">Number of mesh groups (size of the per-object group visibility table).</param>
/// <param name="PathLengths">
/// Vertex paths: each path stores a start vertex and then small steps to its next vertices, so a frame is stored compactly.
/// The lengths sum to <see cref="VertexCount"/>.
/// </param>
/// <param name="Frames">Per animation frame of this part (normally the model's frame count; one prop has one fewer).</param>
/// <param name="Textures">The part's textures, indexed by <see cref="Polygon.Texture"/>.</param>
/// <param name="TextureExtras">
/// Records of the "texture reference" list after the textures: the part's overlays (<see cref="ModelOverlay.Of"/>: a costume, a likeness, a beard),
/// which <c>Model_AddOverlay_</c> lays on the textures; empty in 690 models, present in the 33 player-character models and five others. Kept as raw
/// bytes, one list entry per record.
/// </param>
// orig: Model_Read_ (model.c) one part record, Part_Draw_ (model.c) for the meaning
public sealed record ModelPart(
    uint Flags,
    IReadOnlyList<DetailLevel> Levels,
    int GroupCount,
    IReadOnlyList<int> PathLengths,
    IReadOnlyList<PartFrame> Frames,
    IReadOnlyList<ModelTexture> Textures,
    IReadOnlyList<IReadOnlyList<byte>> TextureExtras)
{
    /// <summary>Number of vertices of every stored frame (sum of the path lengths).</summary>
    public int VertexCount => PathLengths.Sum();
}

/// <summary>One level of detail of a part: texture corners and the polygons built from them.</summary>
/// <param name="Corners">Polygon corners (vertex and texel coordinate), shared by consecutive polygons.</param>
/// <param name="Polygons">Polygons; each uses a run of consecutive corners.</param>
// orig: Model_Read_ (model.c) per-level corner and polygon lists
public sealed record DetailLevel(IReadOnlyList<PolygonCorner> Corners, IReadOnlyList<Polygon> Polygons);

/// <summary>One polygon corner.</summary>
/// <param name="Vertex">Vertex number within the part.</param>
/// <param name="U">Texel column in the polygon's texture (0..width); for a sprite, the sprite's width in world units.</param>
/// <param name="V">Texel row in the polygon's texture (0..height); for a sprite, its height (0 for bushes and trees).</param>
// orig: Model_Read_ (model.c) 6-byte texture-vertex record
// C: all three are signed 16-bit in the file; the loader sign-extends the vertex number
public readonly record struct PolygonCorner(short Vertex, short U, short V);

/// <summary>
/// One polygon: a fan over corners <see cref="FirstCorner"/> .. <see cref="FirstCorner"/> + <see cref="CornerCount"/> - 1
/// (triangles 0, k + 1, k + 2). A polygon with one corner is a camera-facing sprite centred on that corner's vertex.
/// </summary>
/// <param name="FirstCorner">First corner index in the level's corner list.</param>
/// <param name="CornerCount">Number of corners (1 = sprite, at most 32 in practice).</param>
/// <param name="Texture">
/// Texture index in the part. Part_Draw_ skips a polygon whose index is past the part's textures; 20 retail models have such
/// polygons (four effect models without textures, ten player-character models, five monsters, one prop; indices up to 250).
/// UNCERTAIN: whether textures are added at load for those (costumes, effects); not decoded here.
/// </param>
/// <param name="MeshGroup">Mesh group 0..31; drawn only when the object shows that group (group 0 by default).</param>
/// <param name="Style">Drawing flags.</param>
// orig: Model_Read_ (model.c) 4-byte polygon record and its flag byte; Part_Draw_ (model.c) for the flags
public readonly record struct Polygon(int FirstCorner, int CornerCount, int Texture, int MeshGroup, PolygonStyle Style)
{
    /// <summary>True for a one-corner sprite polygon.</summary>
    public bool IsSprite => CornerCount == 1;
}

/// <summary>Drawing flags of a polygon (the top three bits of its flag byte; the low five are the mesh group).</summary>
// orig: Part_Draw_ (model.c) polygon flag tests
[Flags]
public enum PolygonStyle
{
    /// <summary>Opaque, back faces culled.</summary>
    None = 0,

    /// <summary>Drawn 50 % translucent.</summary>
    Translucent = 0x20,

    /// <summary>Colour index 0 is transparent.</summary>
    Masked = 0x40,

    /// <summary>Drawn from both sides (no back-face culling).</summary>
    TwoSided = 0x80,
}

/// <summary>One animation frame of a part.</summary>
/// <param name="Vertices">The part's vertices in this frame (model space), or null when the file does not store the frame.</param>
/// <param name="Rotation">
/// Three floats stored for every frame; 0 in all but six frames of the retail files.
/// UNCERTAIN: our loader reads them as rotation angles x, y, z; the SDK calls them unknown. Nothing is known to use them.
/// </param>
/// <param name="RootMotion">How far the animation has moved the object by this frame (walk cycles grow along +Z); the vertices exclude it.</param>
// orig: Model_Read_ (model.c) 28-byte frame record
public sealed record PartFrame(IReadOnlyList<ModelVertex>? Vertices, Vec3 Rotation, Vec3 RootMotion);

/// <summary>A model vertex in model space (integer world units).</summary>
/// <param name="X">Right.</param>
/// <param name="Y">Up.</param>
/// <param name="Z">Forward.</param>
// new: plain value for one decoded vertex (the original keeps paths compressed and expands them while drawing)
public readonly record struct ModelVertex(int X, int Y, int Z);

/// <summary>An 8-bit indexed texture of a model part (row-major, colour indices into the model palette).</summary>
/// <param name="Width">Width in texels (0 for an unused slot).</param>
/// <param name="Height">Height in texels (0 for an unused slot).</param>
/// <param name="Pixels">Width x Height palette indices, row by row.</param>
// orig: Model_ResetTextures_ (model.c) not reconstructed yet; layout from the SDK, confirmed by all retail files
public sealed record ModelTexture(int Width, int Height, IReadOnlyList<byte> Pixels);
