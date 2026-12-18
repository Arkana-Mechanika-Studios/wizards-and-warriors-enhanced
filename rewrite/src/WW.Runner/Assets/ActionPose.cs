using System.Numerics;
using WW.Content.Models;
using WW.Core.Creatures;

namespace WW.Runner.Assets;

// new: place the feet in the body's own idle or fighting stance while the upper body
// follows its recorded tracks. Work in waist heights relative to the ground.
internal sealed class ActionPose
{
    private readonly Vector3 _offset;
    private readonly Vector3 _stanceOffset;
    private readonly IReadOnlyList<ModelVertex> _stance;
    private readonly Vector3 _shift;
    private readonly float _height;
    private readonly float _fall;
    private readonly float _kick;
    private readonly Matrix4x4 _thigh;
    private readonly Matrix4x4 _shin;

    internal ActionPose(Model model, PartyClip clip, int frame, float height, Vector3 offset)
    {
        _height = height;
        // The bow and the two upright gestures start with feet parallel.
        var basis = clip.Sequence is 70 or 100 or 105 ? 0 : model.Animations[AnimationSequences.Ready].First;
        _stance = model.Parts[0].Frames[basis].Vertices!;
        _stanceOffset = Motion(model, basis) / height;
        _offset = offset / height;
        _shift = (Waist(model, frame) - Waist(model, basis)) / height;
        if (clip.Falling)
        {
            // The legs stay planted through the recoil, then turn as the shoulders land.
            _fall = clip.Sequence == AnimationSequences.DeadDown ? 1 : Ease((frame - clip.First - 12) / 11f);
        }
        if (clip.Sequence is 93 or 94)
        {
            // Raise the thigh before extending the shin at the game's hit frame.
            var time = frame - clip.Action;
            _kick = Ease(1 - MathF.Abs(time) / 8);
            var extension = Ease(1 - MathF.Abs(time) / 4);
            var thigh = _kick * (clip.Sequence == 94 ? 1.96f : 1.64f);
            var knee = _kick * (1 - extension) * 1.45f;
            var pivot = new Vector3(0, 0.865f, 0);
            _thigh = Matrix4x4.CreateRotationX(-thigh, pivot) * Matrix4x4.CreateTranslation(_shift * _kick);
            _shin = Matrix4x4.CreateRotationX(knee, new Vector3(0, 0.45f, 0)) * _thigh;
        }
    }

    private static Vector3 Motion(Model model, int frame)
    {
        var v = model.Parts[0].Frames[frame].RootMotion;
        return new Vector3(v.X, v.Y, v.Z);
    }

    private static Vector3 Waist(Model model, int frame)
    {
        var a = model.Attachments[10].Frames[frame].Translation;
        var b = model.Attachments[BodyTracks.Waist].Frames[frame].Translation;
        return new Vector3(a.X + b.X, a.Y + b.Y, a.Z + b.Z) * 0.5f + Motion(model, frame);
    }

    internal Vector3 Lower(int i, Vector3 idle, Vector3 waist, bool tail, bool skirt)
    {
        var anchor = BodyTracks.Position(_stance[i]) / _height + _stanceOffset;
        var height = idle.Y;
        var knee = Ease((height - 0.14f) / 0.37f);
        // Flex the knees as the waist drops. The sole stays fixed in the starting stance.
        var shift = _shift * 0.4f;
        shift.Z += MathF.Max(0, -_shift.Y) * 0.52f;
        var point = anchor + shift * knee;
        if (tail)
        {
            point = anchor + _shift * Ease(height / 0.72f);
        }
        else if (_kick > 0)
        {
            if (skirt)
            {
                // Extend the front of a continuous hem, leaving the back on the planted side.
                var front = Math.Clamp(0.24f + idle.Z * 3 + idle.X * 1.35f, 0, 1);
                point += new Vector3(0, 0.80f - height * 0.7f, 0.76f - height * 0.55f) * (_kick * front);
            }
            else if (idle.X > 0)
            {
                point = Vector3.Lerp(Vector3.Transform(anchor, _shin), Vector3.Transform(anchor, _thigh), knee);
            }
        }
        if (_fall > 0)
        {
            point = Vector3.Lerp(point, Down(idle, tail, skirt), _fall);
        }
        var blend = Ease((height - 0.49f) / 0.43f);
        var result = Vector3.Lerp(point - _offset, waist / _height, blend);
        result.Y = MathF.Max(result.Y, -_offset.Y);
        return result * _height;
    }

    // Turn the legs onto their backs with the heels apart. Let the tail lie to one side.
    private static Vector3 Down(Vector3 idle, bool tail, bool skirt)
    {
        if (tail)
        {
            return new Vector3(-0.15f + idle.X + idle.Z, 0.06f, 0.38f - idle.Y);
        }
        var spread = skirt ? 0 : MathF.CopySign(0.10f, idle.X);
        return new Vector3(idle.X + 0.1f + spread * (1 - idle.Y),
            (skirt ? 0.20f : 0.125f) + idle.Z + spread * 0.8f, 0.47f - idle.Y);
    }

    private static float Ease(float value)
    {
        var t = Math.Clamp(value, 0, 1);
        return t * t * (3 - 2 * t);
    }
}
