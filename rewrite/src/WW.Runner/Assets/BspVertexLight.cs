using WW.Content.Bsp;

namespace WW.Runner.Assets;

/// <summary>
/// The light of a building's face corner as the original's software renderer draws it without the surface cache: the
/// level's lighting lump holds one light a surfedge (a face's corner), 0 to 31; the edge list carries it along the face's edges and spans (Gouraud), and a
/// pixel takes the texture palette's shade row of its light. The shipped game's graphics sets (Low, Medium, High) all turn the cache off, so the level's
/// lightmaps (.ls / .lss) are not drawn.
/// </summary>
// orig: bsp_sort_ (bsp.c); a corner's light: lightdata[firstedge + k] as a short, held to 0..31, or 31 when g_fullbright; plus g_tlightadj
// orig: LoadBSPFile_ (bspfile.c); g_fullbright = the lump's size in bytes is less than the surfedges' count
// orig: InitSpoke_ (d6spoke.c); swc_ActivateCache_ only when gNoSoftwareCache is 0 (GraphicsOptions_Update_ sets it to 1 - swcache: 0 in every set)
public static class BspVertexLight
{
    /// <summary>The brightest light (31.0f, bsp_sort_'s 0x41F80000).</summary>
    public const float Full = 31f;

    private const int ShadeRows = 32;

    /// <summary>Whether the level is drawn at full light: its lighting lump is smaller (in bytes) than its surfedges are many.</summary>
    public static bool IsFullBright(BspLevel level) => level.Lighting.Count * 2 < level.SurfEdges.Count;

    /// <summary>The light of surfedge <paramref name="surfEdge"/> (a face's first surfedge plus the corner's number), 0 to 31.</summary>
    public static float Corner(BspLevel level, int surfEdge)
    {
        if (IsFullBright(level) || surfEdge >= level.Lighting.Count)
        {
            // new: a surfedge past the lump reads 31 (the original would read past its copy of the lump)
            return Full;
        }
        // the lump's word read as a short, held to 0..31
        return Math.Clamp((float)(short)level.Lighting[surfEdge], 0f, Full);
    }

    /// <summary>
    /// The brightness a light gives the texture's full colour: shade row L is the colour times (L + 1) / 32 (RefPal16_Calculate_); the span drawer takes the
    /// row of the light cut to a whole number, so across a face the mean row of a light L is L + 0.5 below the next.
    /// </summary>
    // UNCERTAIN: the span drawer's cut (surf_draw_128_x_128_sub_16_ multiplies the span's light by a constant and stores it by fistp; the row's bits not read);
    // our light is interpolated per pixel without the cut, so its mean is taken: (L + 0.5) / 32
    public static float Brightness(float light) => (Math.Clamp(light, 0f, Full) + 0.5f) / ShadeRows;
}
