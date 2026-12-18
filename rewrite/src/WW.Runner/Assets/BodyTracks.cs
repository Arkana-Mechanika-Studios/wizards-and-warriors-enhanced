using System.Numerics;
using WW.Content.Models;

namespace WW.Runner.Assets;

// new: infer which equipment track moves each vertex from the poses the body still stores.
internal sealed class BodyTracks(Model model)
{
    internal const int Waist = 11;
    private const int Count = 17;
    private static ReadOnlySpan<int> Samples => [276, 288, 311, 314, 317, 320, 323, 488, 498, 506, 644, 651];

    private readonly Matrix4x4[] _inverse = new Matrix4x4[Count];
    private readonly Matrix4x4[] _current = new Matrix4x4[Count];

    internal Vector3 Move(Vector3 vertex, int slot) => Vector3.Transform(vertex, _current[slot]);

    internal int[]? Bind(Vector3[] idle)
    {
        if (model.Attachments.Count < Count)
        {
            return null;
        }
        for (var slot = 0; slot < Count; slot++)
        {
            var frames = model.Attachments[slot].Frames;
            if (frames.Count != model.FrameCount || !Matrix4x4.Invert(Transform(frames[0]), out _inverse[slot]))
            {
                return null;
            }
        }

        // Sum the squared error over several stances, so a hand passing the waist
        // in one frame cannot accidentally move the belt for the whole cycle.
        var errors = new float[Count * idle.Length];
        foreach (var frame in Samples)
        {
            if (model.Parts[0].Frames[frame].Vertices is not { } target || target.Count != idle.Length ||
                !Read(frame))
            {
                return null;
            }
            for (var i = 0; i < idle.Length; i++)
            {
                var point = Position(target[i]);
                for (var slot = 0; slot < Count; slot++)
                {
                    var estimate = Move(idle[i], slot);
                    errors[i * Count + slot] += Vector3.DistanceSquared(estimate, point);
                }
            }
        }
        var bones = new int[idle.Length];
        for (var i = 0; i < idle.Length; i++)
        {
            var row = errors.AsSpan(i * Count, Count);
            for (var slot = 1; slot < Count; slot++)
            {
                if (row[slot] < row[bones[i]])
                {
                    bones[i] = slot;
                }
            }
        }
        return bones;
    }

    internal bool Read(int frame)
    {
        for (var slot = 0; slot < Count; slot++)
        {
            var track = model.Attachments[slot].Frames[frame];
            var delta = _inverse[slot] * Transform(track);
            // The retail tracks are rigid. Skip a replacement with an invalid basis or origin.
            if (delta.GetDeterminant() is not (> 0.9f and < 1.1f) || delta.Translation.LengthSquared() is not (< 1e8f))
            {
                return false;
            }
            _current[slot] = delta;
        }
        return true;
    }

    internal static Vector3 Position(ModelVertex v) => new(v.X, v.Y, v.Z);

    private static Matrix4x4 Transform(AttachmentFrame frame)
    {
        var r = frame.Rotation;
        var t = frame.Translation;
        return new Matrix4x4(r.M11, r.M12, r.M13, 0, r.M21, r.M22, r.M23, 0,
            r.M31, r.M32, r.M33, 0, t.X, t.Y, t.Z, 1);
    }
}
