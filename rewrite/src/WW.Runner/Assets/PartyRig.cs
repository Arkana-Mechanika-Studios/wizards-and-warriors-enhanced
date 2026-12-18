using System.Numerics;
using WW.Content.Models;
using WW.Core.Creatures;
using WW.HostApi;

namespace WW.Runner.Assets;

// new: one rig per player model, shared across costumes. Build each missing clip
// on first use so walking through town does not allocate every combat pose.
internal sealed class PartyRig
{
    private readonly string _body;
    private readonly Model _model;
    private readonly HashSet<int> _attempted = [];
    private readonly BodyTracks _tracks;
    private readonly Vector3[] _idle;
    private readonly int[] _bones;
    private readonly bool[] _tail;
    private readonly float _height;
    private readonly bool _skirt;
    private readonly Vector3[] _right;
    private readonly Vector3[] _left;

    private PartyRig(string body, Model model, BodyTracks tracks, Vector3[] idle, int[] bones, float height)
    {
        _body = body;
        _model = model;
        _tracks = tracks;
        _idle = idle;
        _bones = bones;
        _height = height;
        _tail = Tail(body, model.Parts[0]);
        _skirt = body.EndsWith("robe", StringComparison.Ordinal) || body == "om";
        _right = Sole(true);
        _left = Sole(false);
    }

    internal static PartyRig? Create(string file, Model model)
    {
        if (!file.StartsWith("models/pc/", StringComparison.Ordinal) || !file.EndsWith(".mdl", StringComparison.Ordinal) ||
            file.Length < "models/pc/xx.mdl".Length ||
            model.FrameCount != 955 || model.StoredFrames is not { Count: 955 } ||
            model.Parts is not [{ Frames.Count: 955 } part] || part.Levels.Count == 0 ||
            model.Animations.Count <= 105 || part.Frames[0].Vertices is not { } rest ||
            model.Animations[AnimationSequences.Ready].First != 276)
        {
            return null;
        }
        var body = file["models/pc/".Length..^4];
        if (rest.Count != VertexCount(body) || rest.Count != part.VertexCount)
        {
            return null;
        }
        var tracks = new BodyTracks(model);
        var idle = rest.Select(BodyTracks.Position).ToArray();
        if (tracks.Bind(idle) is not { } bones)
        {
            return null;
        }
        var height = model.Attachments[BodyTracks.Waist].Frames[0].Translation.Y;
        if (height is not (> 500 and < 1100))
        {
            return null;
        }
        var rig = new PartyRig(body, model, tracks, idle, bones, height);
        return rig._skirt || (rig._right.Length >= 6 && rig._left.Length >= 6) ? rig : null;
    }

    // Only the known sparse meshes use this rig.
    private static int VertexCount(string body) => body switch
    {
        "df" => 562, "dfrobe" => 536, "dm" => 432, "dmrobe" => 386,
        "ef" => 594, "efrobe" => 561, "em" => 449, "emrobe" => 369,
        "gf" => 542, "gfrobe" => 522, "gm" => 448, "gmrobe" => 378,
        "hf" => 574, "hfrobe" => 541, "hm" => 450, "hmrobe" => 370,
        "kf" => 416, "kfrobe" => 354, "km" => 455, "kmrobe" => 369,
        "lm" => 535, "lmrobe" => 418, "om" => 361,
        "pf" => 534, "pfrobe" => 510, "pm" => 477, "pmrobe" => 436,
        "rm" => 464, "rmrobe" => 345, "wf" => 570, "wfrobe" => 481,
        "wm" => 473, "wmrobe" => 350,
        _ => -1
    };

    internal void Fill(int frame, MemberPose?[] poses)
    {
        foreach (var clip in PartyClip.All)
        {
            if (frame >= clip.First && frame <= clip.Last)
            {
                if (_attempted.Add(clip.Sequence) && !clip.HasSource(_body))
                {
                    Build(clip, poses);
                }
                return;
            }
        }
    }

    private void Build(PartyClip clip, MemberPose?[] poses)
    {
        var range = _model.Animations[clip.Sequence];
        if (range.First != clip.First || range.Last != clip.Last || range.ActionFrame != clip.Action)
        {
            return;
        }
        var frames = new MemberPose[clip.Last - clip.First + 1];
        for (var f = clip.First; f <= clip.Last; f++)
        {
            var frame = _model.Parts[0].Frames[f];
            if (poses[f] is not null || _model.StoredFrames![f] || frame.Vertices is not null ||
                frame.Rotation != default || !_tracks.Read(f))
            {
                return;
            }
            var move = frame.RootMotion;
            var index = f - clip.First;
            if (clip.Travel)
            {
                var run = clip.Sequence == AnimationChoices.Run;
                var right = Stride.At(run, index);
                var left = Stride.At(run, index + frames.Length / 2);
                var vertices = Step(right, left, move.Y / _height);
                frames[index] = new MemberPose(vertices, new SceneVec3(move.X, move.Y, 0));
            }
            else
            {
                frames[index] = Action(clip, f, new Vector3(move.X, move.Y, move.Z));
            }
        }
        // Expose a full sequence or leave the original lookup in place.
        frames.CopyTo(poses, clip.First);
    }

    // Keep lowered arms and hands on their tracks, even below the belt.
    private bool UpperBody(int i) => _idle[i].Y / _height >= 0.95f || _bones[i] is 5 or 6 or 12 or 13 or 14;

    private MemberPose Action(PartyClip clip, int frame, Vector3 offset)
    {
        // Broader bodies can hit the floor sooner. Lift the torso and attachments together,
        // keeping the heels and the hem independent of the correction.
        if (clip.Falling)
        {
            for (var i = 0; i < _idle.Length; i++)
            {
                if (UpperBody(i))
                {
                    offset.Y = Math.Max(offset.Y, -_tracks.Move(_idle[i], _bones[i]).Y);
                }
            }
        }
        var pose = new ActionPose(_model, clip, frame, _height, offset);
        var vertices = new ModelVertex[_idle.Length];
        for (var i = 0; i < vertices.Length; i++)
        {
            var point = UpperBody(i) ? _tracks.Move(_idle[i], _bones[i]) :
                pose.Lower(i, _idle[i] / _height, _tracks.Move(_idle[i], BodyTracks.Waist), _tail[i], _skirt);
            vertices[i] = Vertex(point);
        }
        return new MemberPose(vertices, new SceneVec3(offset.X, offset.Y, offset.Z));
    }

    private static ModelVertex Vertex(Vector3 point) =>
        new((int)MathF.Round(point.X), (int)MathF.Round(point.Y), (int)MathF.Round(point.Z));

    private Vector3[] Sole(bool right) => _skirt ? [] : _idle
        .Where((v, i) => !_tail[i] && (v.X > 0) == right && v.Y < _height * 0.115f)
        .Select(v => v / _height).ToArray();

    private ModelVertex[] Step(Stride right, Stride left, float rise)
    {
        var rightBoot = _skirt ? default : right.Boot(_right, rise);
        var leftBoot = _skirt ? default : left.Boot(_left, rise);
        var vertices = new ModelVertex[_idle.Length];
        for (var i = 0; i < _idle.Length; i++)
        {
            var v = _idle[i] / _height;
            Vector3 point;
            if (UpperBody(i))
            {
                point = _tracks.Move(_idle[i], _bones[i]);
            }
            else
            {
                var waist = _tracks.Move(_idle[i], BodyTracks.Waist);
                var lower = _tail[i] ? TailPoint(waist / _height, v.Y) :
                    _skirt ? Stride.Hem(v, right, left, rise) :
                    v.X > 0 ? right.Leg(v, rightBoot) : left.Leg(v, leftBoot);
                var blend = Math.Clamp((v.Y - 0.56f) / 0.36f, 0, 1);
                point = Vector3.Lerp(lower * _height, waist, blend);
            }
            vertices[i] = Vertex(point);
        }
        return vertices;
    }

    // Lift the tip behind the ankles as the pelvis turns.
    private static Vector3 TailPoint(Vector3 waist, float y) =>
        waist + new Vector3(0, 0.12f, -0.24f) * Math.Clamp(1 - y / 0.72f, 0, 1);

    // Tail vertices share the height of the shins. Identify them by the model's texture slots.
    private static bool[] Tail(string body, ModelPart part)
    {
        var tail = new bool[part.VertexCount];
        var level = part.Levels[0];
        foreach (var polygon in level.Polygons)
        {
            var match = body switch
            {
                "lm" => polygon.Texture == 8,
                "rm" => polygon.Texture is 12 or 13 or 71,
                "wf" => polygon.Texture is 8 or 9,
                "wm" => polygon.Texture is 5 or 6,
                _ => false
            };
            if (match)
            {
                for (var i = 0; i < polygon.CornerCount; i++)
                {
                    tail[level.Corners[polygon.FirstCorner + i].Vertex] = true;
                }
            }
        }
        return tail;
    }
}
