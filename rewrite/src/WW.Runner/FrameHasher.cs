using WW.Content.Scenes;
using WW.HostApi;

namespace WW.Runner;

/// <summary>
/// A 64-bit FNV-1a hash of everything in a <see cref="FrameOutput"/>, field by field (floats by their bits), so two hosts that
/// were given the same frames can show they saw the same data (study section 6.7, "same hash on all hosts").
/// </summary>
// new: no original counterpart; the common check of the headless and SDL hosts
public static class FrameHasher
{
    /// <summary>The hash of one frame.</summary>
    public static ulong Hash(in FrameOutput frame)
    {
        var h = new Fnv1a64();
        h.Add(frame.FrameNumber);
        h.Add((uint)frame.StateHash);
        h.Add((uint)(frame.StateHash >> 32));
        h.Add((uint)frame.CursorShape);
        h.Add(frame.Ended ? 1 : 0);
        var scene = frame.Scene;
        h.Add(scene.TimeMs);
        h.Add(scene.Spoke);
        h.Add(scene.InteriorBspId);
        Add(ref h, scene.Camera.Position);
        Add(ref h, scene.Camera.ViewMatrix);
        h.Add(scene.Camera.Zoom);
        h.Add((uint)((scene.Atmosphere.FogColor.R << 16) | (scene.Atmosphere.FogColor.G << 8) | scene.Atmosphere.FogColor.B));
        h.Add(scene.Atmosphere.FogPercent);
        h.Add(scene.Atmosphere.WorldClock);
        h.Add(scene.PlacementCount);
        h.Add(scene.ObjectCount);
        foreach (var p in scene.PlacementSpan)
        {
            h.Add(p.BspId);
            Add(ref h, p.Origin);
            h.Add(p.MinX);
            h.Add(p.MinZ);
            h.Add(p.MaxX);
            h.Add(p.MaxZ);
        }
        foreach (var m in scene.ModelSpan)
        {
            // only moved models are listed, so a scene without any hashes as before
            h.Add(m.BspId);
            h.Add(m.Model);
            Add(ref h, m.Rotation);
            Add(ref h, m.Offset);
        }
        foreach (var o in scene.ObjectSpan)
        {
            h.Add(o.Id.Value);
            h.Add((int)o.Kind);
            h.Add(o.ModelId);
            Add(ref h, o.Position);
            Add(ref h, o.Orientation);
            h.Add(o.Frame);
            h.Add(o.Translucency);
            h.Add(o.Visible ? 1 : 0);
            h.Add((uint)((byte)o.Light | ((byte)o.PointLight << 8)));
            h.Add(o.Parent.Value);
            h.Add(o.AttachPoint);
            if (!o.Fit.IsNone)
            {
                // only a fitted hung object hashes its fit, so a scene without any hashes as before
                Add(ref h, o.Fit.Offset);
                Add(ref h, o.Fit.Turn);
            }
        }
        return h.Value;
    }

    /// <summary>The start value of a combined hash over many frames (the FNV-1a 64 offset basis).</summary>
    public const ulong CombinedStart = 14695981039346656037UL;

    /// <summary>Folds one frame's hash into the combined hash of a run: every host prints this number, so they must all use this method.</summary>
    public static ulong Combine(ulong combined, ulong frameHash) => (combined ^ frameHash) * 1099511628211UL;

    private static void Add(ref Fnv1a64 h, SceneVec3 v)
    {
        h.Add(v.X);
        h.Add(v.Y);
        h.Add(v.Z);
    }

    private static void Add(ref Fnv1a64 h, SceneMatrix m)
    {
        h.Add(m.M11);
        h.Add(m.M12);
        h.Add(m.M13);
        h.Add(m.M21);
        h.Add(m.M22);
        h.Add(m.M23);
        h.Add(m.M31);
        h.Add(m.M32);
        h.Add(m.M33);
    }
}
