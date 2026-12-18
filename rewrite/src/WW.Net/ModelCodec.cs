using WW.HostApi;
using WW.Runner.Screens;

namespace WW.Net;

/// <summary>
/// A screen's 3D pictures on the wire (<see cref="WW.Runner.Walk.PanelValues.Models"/>: a town's left box member, a keeper): each picture's model, frame,
/// place, camera and light, the groups it hides and what hangs on it, so that a player's host draws its town's pictures as the host made them.
/// </summary>
// new: no original counterpart; the original drew these on each player's machine (PCMSnapshot_, DrawSKAnim_) from its own town
public static class ModelCodec
{
    /// <summary>Writes the pictures by name.</summary>
    public static void Write(BinaryWriter w, IReadOnlyDictionary<string, ScreenModel> models)
    {
        w.Write(models.Count);
        foreach (var (name, m) in models)
        {
            w.Write(name);
            w.Write(m.Model);
            w.Write(m.Frame);
            Vec(w, m.Position);
            Matrix(w, m.Orientation);
            Vec(w, m.Eye);
            Matrix(w, m.View);
            w.Write(m.Spread);
            w.Write(m.Brightness);
            w.Write(m.HiddenGroups);
            w.Write(m.ClipBottom);
            w.Write(m.Hung.Count);
            foreach (var hung in m.Hung)
            {
                w.Write(hung.Model);
                w.Write(hung.Place);
                Vec(w, hung.Fit.Offset);
                Matrix(w, hung.Fit.Turn);
            }
        }
    }

    /// <summary>Reads the pictures <see cref="Write"/> wrote.</summary>
    public static Dictionary<string, ScreenModel> Read(BinaryReader r)
    {
        var models = new Dictionary<string, ScreenModel>();
        for (var n = r.ReadInt32(); n > 0; n--)
        {
            var name = r.ReadString();
            var model = new ScreenModel(r.ReadString(), r.ReadInt32(), Vec(r), Matrix(r), Vec(r), Matrix(r), r.ReadSingle(), r.ReadSingle())
            {
                HiddenGroups = r.ReadUInt32(),
                ClipBottom = r.ReadSingle(),
            };
            models[name] = model with { Hung = [.. Enumerable.Range(0, r.ReadInt32()).Select(_ => new HungItem(r.ReadString(), r.ReadInt32(), new SceneFit(Vec(r), Matrix(r))))] };
        }
        return models;
    }

    private static void Vec(BinaryWriter w, SceneVec3 v)
    {
        w.Write(v.X);
        w.Write(v.Y);
        w.Write(v.Z);
    }

    private static SceneVec3 Vec(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

    private static void Matrix(BinaryWriter w, SceneMatrix m)
    {
        foreach (var f in (float[])[m.M11, m.M12, m.M13, m.M21, m.M22, m.M23, m.M31, m.M32, m.M33])
        {
            w.Write(f);
        }
    }

    private static SceneMatrix Matrix(BinaryReader r) =>
        new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
}
