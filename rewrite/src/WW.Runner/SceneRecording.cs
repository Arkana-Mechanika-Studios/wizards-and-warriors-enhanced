using WW.Content.Scenes;
using WW.HostApi;

namespace WW.Runner;

/// <summary>One recorded frame: plain scene data whose arrays are pinned so a <see cref="SceneFrame"/> can point at them.</summary>
/// <param name="FrameNumber">Frame number as the tap wrote it (1-based in the original trace).</param>
/// <param name="Objects">Pinned object array.</param>
/// <param name="Placements">Pinned placement array.</param>
/// <param name="Scene">The frame with pointers into the two arrays.</param>
// new: no original counterpart; storage of one scene file frame
public sealed record RecordedFrame(uint FrameNumber, SceneObject[] Objects, SceneBspPlacement[] Placements, SceneFrame Scene);

/// <summary>
/// A scene file written by the scene tap of the port turned into host frames: the draw data of the original,
/// frame by frame, with the names of the models and BSP models it uses. Parsing takes bytes (the host reads the file), so the runner does no I/O.
/// </summary>
// new: no original counterpart; the scene files of the viewer step
public sealed class SceneRecording
{
    private SceneRecording(IReadOnlyList<RecordedFrame> frames, IReadOnlyList<string> modelNames, IReadOnlyList<string> bspNames)
    {
        Frames = frames;
        ModelNames = modelNames;
        BspNames = bspNames;
    }

    /// <summary>The frames in recorded order.</summary>
    public IReadOnlyList<RecordedFrame> Frames { get; }

    /// <summary>Model file names (as the original keeps them, e.g. <c>models/monster/SKELETON.MDL</c>) by model id.</summary>
    public IReadOnlyList<string> ModelNames { get; }

    /// <summary>BSP model names (without folder and extension) by BSP id, in order of first appearance.</summary>
    public IReadOnlyList<string> BspNames { get; }

    /// <summary>Parses a whole scene file.</summary>
    /// <exception cref="WW.Content.ContentFormatException">The file is not a version 2 scene file or is cut short.</exception>
    public static SceneRecording Parse(ReadOnlyMemory<byte> file)
    {
        var parsed = SceneFileReader.Parse(file);
        var bspNames = new List<string>();
        var objectIds = new Dictionary<int, int>();
        var frames = new List<RecordedFrame>(parsed.Frames.Count);
        foreach (var frame in parsed.Frames)
        {
            frames.Add(Convert(frame, bspNames, objectIds));
        }
        return new SceneRecording(frames, parsed.ModelNames, bspNames);
    }

    // orig: D6ProcessSpoke_ (d6spoke.c) draw half; the tap copies what Model_Draw_ and the sky/fog code read
    private static unsafe RecordedFrame Convert(SceneFileFrame frame, List<string> bspNames, Dictionary<int, int> objectIds)
    {
        var placements = GC.AllocateArray<SceneBspPlacement>(frame.World.Count, pinned: true);
        for (var i = 0; i < placements.Length; i++)
        {
            var bsp = frame.World[i];
            var id = bspNames.IndexOf(bsp.Name);
            if (id < 0)
            {
                id = bspNames.Count;
                bspNames.Add(bsp.Name);
            }
            placements[i] = new SceneBspPlacement(id, Vec3(bsp.Origin), bsp.Box[0], bsp.Box[1], bsp.Box[2], bsp.Box[3]);
        }
        var objects = GC.AllocateArray<SceneObject>(frame.Objects.Count, pinned: true);
        for (var i = 0; i < objects.Length; i++)
        {
            var o = frame.Objects[i];
            objects[i] = new SceneObject(Opaque(objectIds, o.Key), Kind(o.Kind), o.ModelId, Vec3(o.Position), Matrix(o.Matrix), o.Frame,
                o.Translucency, o.Visible, o.Light, o.PointLight, o.ParentKey < 0 ? SceneObjectId.None : Opaque(objectIds, o.ParentKey), o.AttachPoint, FullyLit: o.FullyLit);
        }
        var interior = frame.BspLevel >= 0 && frame.BspLevel < placements.Length ? placements[frame.BspLevel].BspId : -1;
        var camera = new SceneCamera(Vec3(frame.CameraPosition), Matrix(frame.ViewMatrix), frame.Zoom);
        var atmosphere = new SceneAtmosphere(new SceneColor(frame.Fade.R, frame.Fade.G, frame.Fade.B), frame.FadePercent, frame.Clock);
        fixed (SceneObject* o = objects)
        fixed (SceneBspPlacement* p = placements)
        {
            // the arrays are pinned for the life of the recording, so the addresses stay valid after the fixed block
            var scene = new SceneFrame(frame.TimeMs, frame.Spoke, interior, camera, atmosphere, o, objects.Length, p, placements.Length);
            return new RecordedFrame(frame.Number, objects, placements, scene);
        }
    }

    // The tap's ids come from slot numbers; the host sees dense numbers in order of first appearance (the same key always gets the same id).
    private static SceneObjectId Opaque(Dictionary<int, int> ids, int key)
    {
        if (!ids.TryGetValue(key, out var id))
        {
            id = ids.Count;
            ids[key] = id;
        }
        return new SceneObjectId(id);
    }

    private static SceneObjectKind Kind(SceneFileObjectKind kind) => kind switch
    {
        SceneFileObjectKind.Creature => SceneObjectKind.Creature,
        SceneFileObjectKind.Prop => SceneObjectKind.Prop,
        SceneFileObjectKind.Item => SceneObjectKind.Item,
        SceneFileObjectKind.Effect => SceneObjectKind.Effect,
        _ => SceneObjectKind.Other,
    };

    private static SceneVec3 Vec3(float[] v) => new(v[0], v[1], v[2]);

    private static SceneMatrix Matrix(float[] m) => new(m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[7], m[8]);
}
