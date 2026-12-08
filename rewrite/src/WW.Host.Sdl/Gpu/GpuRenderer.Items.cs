using System.Numerics;
using WW.Host.Common.Gpu;

namespace WW.Host.Sdl.Gpu;

// The renderer's draw lists' items and what a pass keeps of them (moved out of GpuRenderer.cs, its size ratchet).
// new: no original counterpart
internal sealed unsafe partial class GpuRenderer
{
    // A drawn part: which mesh and part, where (three rows of the placing), how lit, what it picks as, and its sphere in the world.
    // new: no original counterpart
    private readonly record struct DrawItem(GpuMesh Mesh, GpuPart Part, Vector4 Row0, Vector4 Row1, Vector4 Row2, float Brightness, float Alpha, int Pick, Vector3 Centre, float Radius,
        bool Unlit, bool Pickable)
    {
        // world.hlsl's Mode.z: 0 lit, 1 unlit, 2 a shadow
        public float Shading { get; init; } = Unlit ? 1 : 0;

        // an object's part (a model, a crown, a sprite: the arena's poses), drawn whole or not at all by its place's distance from the eye; the terrain's and the
        // buildings' are cut at that distance pixel by pixel
        public bool Whole { get; init; }

        // where the part's object stands: the placing's move
        public Vector3 Place => new(Row0.W, Row1.W, Row2.W);
    }

    // What a pass sees: its view, the device-space window (the whole view, or one pixel), how far.
    // new: no original counterpart
    private readonly record struct Cull(ViewPoint View, float Aspect, float Farthest, float Left, float Right, float Bottom, float Top)
    {
        public bool Sees(Vector3 centre, float radius) => View.Sees(centre, radius, Aspect, Farthest, Left, Right, Bottom, Top);

        // a draw seen by the pass; one drawn whole only while its object stands within the far distance of the eye, which way the view looks changes nothing
        //
        public bool Keeps(in DrawItem item) => Sees(item.Centre, item.Radius) && (!item.Whole || Vector3.Distance(item.Place, View.Eye) <= Farthest);
    }
}
