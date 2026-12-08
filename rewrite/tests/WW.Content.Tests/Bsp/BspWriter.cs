using System.Numerics;
using System.Text;
using WW.Content.Bsp;

namespace WW.Content.Tests.Bsp;

/// <summary>Test-only serialiser: lays a <see cref="BspLevel"/> out the way the level compiler did, to prove the reader loses nothing.</summary>
// new: test support, no original counterpart
internal static class BspWriter
{
    // The compiler wrote lumps in this order (levels.md); each starts on a 4-byte boundary; lump 2 is empty with offset 0.
    private static ReadOnlySpan<int> LumpOrder => [1, 10, 3, 5, 6, 7, 9, 11, 13, 12, 14, 8, 4, 0];

    /// <summary>Serialises the level.</summary>
    public static byte[] Write(BspLevel b)
    {
        var lumps = new byte[15][];
        lumps[0] = [.. Encoding.ASCII.GetBytes(b.EntityText), 0];
        lumps[1] = Records(b.Planes, (w, p) => { Vec(w, p.Normal); w.Write(p.Distance); w.Write(p.AxisType); });
        lumps[2] = [];
        lumps[3] = Records(b.Vertices, Vec);
        lumps[4] = b.Visibility.ToArray();
        lumps[5] = Records(b.Nodes, (w, n) => { w.Write(n.PlaneIndex); w.Write(n.FrontChild); w.Write(n.BackChild); Box(w, n.Bounds); w.Write(n.FirstFace); w.Write(n.FaceCount); });
        lumps[6] = Records(b.TexInfos, (w, t) => { Vec4(w, t.SAxis); Vec4(w, t.TAxis); Vec(w, t.TextureOrigin); w.Write(t.Flags); w.Write(t.Runtime); });
        lumps[7] = Records(b.Faces, (w, f) => { w.Write(f.PlaneIndex); w.Write(f.Side); w.Write(f.FirstSurfEdge); w.Write(f.SurfEdgeCount); w.Write(f.TexInfoIndex); w.Write(f.LightStyles.ToArray()); w.Write(f.LightOffset); });
        lumps[8] = Records(b.Lighting, (w, v) => w.Write(v));
        lumps[9] = Records(b.ClipNodes, (w, c) => { w.Write(c.PlaneIndex); w.Write(c.FrontChild); w.Write(c.BackChild); });
        lumps[10] = Records(b.Leaves, (w, l) =>
        {
            w.Write((int)l.Contents); w.Write(l.VisibilityOffset); Box(w, l.Bounds); w.Write(l.FirstMarkSurface); w.Write(l.MarkSurfaceCount);
            w.Write(l.AmbientLight); w.Write(l.AmbientUnused1); w.Write(l.AmbientUnused2); w.Write(l.AmbientUnused3);
        });
        lumps[11] = Records(b.MarkSurfaces, (w, v) => w.Write(v));
        lumps[12] = Records(b.Edges, (w, e) => { w.Write(e.Vertex0); w.Write(e.Vertex1); });
        lumps[13] = Records(b.SurfEdges, (w, v) => w.Write(v));
        lumps[14] = Records(b.Models, (w, m) =>
        {
            Vec(w, m.Mins); Vec(w, m.Maxs); Vec(w, m.Origin);
            foreach (var h in m.HeadNodes) w.Write(h);
            w.Write(m.VisLeafCount); w.Write(m.FirstFace); w.Write(m.FaceCount); w.Write(m.EntityIndex);
        });

        var offsets = new int[15];
        var body = new MemoryStream();
        foreach (var i in LumpOrder)
        {
            while ((124 + body.Length) % 4 != 0) body.WriteByte(0);
            offsets[i] = 124 + (int)body.Length;
            body.Write(lumps[i]);
        }
        while ((124 + body.Length) % 4 != 0) body.WriteByte(0);

        var file = new MemoryStream();
        var h2 = new BinaryWriter(file);
        h2.Write(b.Version);
        for (var i = 0; i < 15; i++) { h2.Write(offsets[i]); h2.Write(lumps[i].Length); }
        body.WriteTo(file);
        return file.ToArray();
    }

    private static byte[] Records<T>(IEnumerable<T> items, Action<BinaryWriter, T> write)
    {
        var ms = new MemoryStream();
        var w = new BinaryWriter(ms);
        foreach (var item in items) write(w, item);
        return ms.ToArray();
    }

    private static void Vec(BinaryWriter w, Vector3 v) { w.Write(v.X); w.Write(v.Y); w.Write(v.Z); }
    private static void Vec4(BinaryWriter w, Vector4 v) { w.Write(v.X); w.Write(v.Y); w.Write(v.Z); w.Write(v.W); }

    private static void Box(BinaryWriter w, BspBox16 b)
    {
        w.Write(b.MinX); w.Write(b.MinY); w.Write(b.MinZ); w.Write(b.MaxX); w.Write(b.MaxY); w.Write(b.MaxZ);
    }
}
