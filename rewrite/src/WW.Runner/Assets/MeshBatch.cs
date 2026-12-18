namespace WW.Runner.Assets;

/// <summary>An RGBA picture (4 bytes per pixel, row by row). Alpha 0 marks the colour index 0 of a source picture; only masked batches treat it as transparent.</summary>
/// <param name="Width">Width in pixels.</param>
/// <param name="Height">Height in pixels.</param>
/// <param name="Rgba">Width x Height x 4 bytes.</param>
// new: no original counterpart; the original keeps 8-bit pictures with shade tables and converts them in its draw routines
public sealed record TextureImage(int Width, int Height, byte[] Rgba)
{
    /// <summary>
    /// A finer picture of the same thing (a mod's picture larger than the original's: <see cref="ModPictures"/>), which a host that samples by texture
    /// coordinates draws in its place; <see cref="Rgba"/> is then that picture at this size, for everything that reads pixels. Null: none.
    /// </summary>
    public TextureImage? Detail { get; init; }

    /// <summary>The picture a host uploads to sample: the finer one when there is one, else this.</summary>
    public TextureImage Sampled => Detail ?? this;
}

/// <summary>How a mesh batch is drawn.</summary>
// orig: Part_Draw_ (model.c) polygon flag tests (masked 0x40, translucent 0x20, two-sided 0x80)
[Flags]
public enum MeshStyle
{
    /// <summary>Opaque.</summary>
    None = 0,

    /// <summary>Pixels of alpha 0 are not drawn.</summary>
    Masked = 1,

    /// <summary>Blended with what is behind.</summary>
    Translucent = 2,

    /// <summary>
    /// Blended with what is behind by the texel's alpha (an effect picture's colour index) less <see cref="MeshBatch.Cut"/>, over 256; the colour times the vertex
    /// brightness (the effects' mode 4, <see cref="WW.HostApi.SceneSpriteBlend.IndexWeighted"/>; the software drawing's only).
    /// </summary>
    IndexWeighted = 4,

    /// <summary>Blended with what is behind by the texel's alpha times the vertex brightness (the software drawing's only).</summary>
    Blended = 8,

    /// <summary>
    /// Seen from one side only: the side its triangles' normals point to (the cross product of the second corner less the first by the third less the first, in
    /// world space): the terrain's ground, its walls and their canopy.
    /// </summary>
    // orig: RenderTile_ (tnew.c); each polygon drawn only when the eye lies on its outer side of its plane (within one unit)
    OneSided = 16,

    /// <summary>A building's water boundary hidden while the outdoor wave tiles are drawn.</summary>
    InteriorOnly = 32,
}

/// <summary>
/// Triangles that share one texture (and one lightmap), ready for any rasteriser. A vertex is eight floats:
/// x, y, z, u, v, brightness, lightmap u, lightmap v. Texture coordinates count texture repeats (1 = once across), so they may leave 0..1.
/// </summary>
/// <param name="Vertices">Eight floats per vertex.</param>
/// <param name="Indices">Three per triangle, into the vertices.</param>
/// <param name="Texture">The texture.</param>
/// <param name="Lightmap">A per-face light picture, or null.</param>
/// <param name="Style">Masked or translucent.</param>
/// <param name="Cut">For <see cref="MeshStyle.IndexWeighted"/>: what is taken off every texel's alpha (0 to 255) before it weighs the texel.</param>
// new: no original counterpart; the common mesh form of terrain, BSP and models for the SDL host
public sealed record MeshBatch(float[] Vertices, int[] Indices, TextureImage Texture, TextureImage? Lightmap, MeshStyle Style, int Cut = 0)
{
    /// <summary>Floats per vertex.</summary>
    public const int Stride = 8;
}

/// <summary>A camera-facing square of a model (a one-corner polygon): its centre in model space, its size in world units, its picture (drawn masked).</summary>
/// <param name="X">Centre, model space.</param>
/// <param name="Y">Centre, model space (up).</param>
/// <param name="Z">Centre, model space.</param>
/// <param name="Width">Full width in world units (the corner's U).</param>
/// <param name="Height">Full height in world units (the corner's V).</param>
/// <param name="Texture">The whole picture, top row at the top.</param>
/// <param name="YLocked">
/// Turned about the vertical only (the model's first part y-locked: a tree's, a plant's, a sconce's): upright in the world, its right across the line from the object's
/// place to the eye; else it faces the camera whole.
/// </param>
// orig: Part_DrawSprite_ (model.c) builds this square in camera space around the transformed vertex
// orig: Part_DrawSpriteLocY_ (model.c) builds the y-locked one in world space (UprightSprite)
public sealed record MeshSprite(float X, float Y, float Z, float Width, float Height, TextureImage Texture, bool YLocked = false);
