using WW.HostApi;

namespace WW.Net;

/// <summary>One guest's ordered actions and the motion since its last action.</summary>
// new: several guest inputs can arrive between two host ticks.
public sealed class PlayerInputs
{
    private const int MaxActions = 64;
    private readonly Queue<Sample> _actions = new();
    private Sample? _motion;

    // new: A queued action can wait behind a change of steered member.
    private readonly record struct Sample(FrameInput Input, uint Revision, int Member, uint Picture);

    /// <summary>Whether the host has an input to play.</summary>
    public bool Waiting => _actions.Count != 0 || _motion.HasValue;

    // Held controls still refer to the picture used by the last input we played.
    internal uint Revision { get; private set; }

    /// <summary>Keep each press with the pointer position, target and keys at the instant it happened.</summary>
    public void Add(FrameInput input, uint revision = 0, int member = -1, uint picture = 0)
    {
        if (_motion is { } motion)
        {
            input = InputCodec.AddMotion(motion.Input, input);
        }
        if (!InputCodec.HasAction(input))
        {
            _motion = new Sample(input, revision, member, picture);
            return;
        }
        // Bound the delay after a prolonged stall. Discard a stale action whole, never retarget it.
        if (_actions.Count == MaxActions)
        {
            _actions.Dequeue();
        }
        _actions.Enqueue(new Sample(input, revision, member, picture));
        _motion = null;
    }

    /// <summary>Play one action per tick. When caught up, use the most recent motion or repeat held keys.</summary>
    public FrameInput Take(in FrameInput previous, int member = -1, uint latest = 0)
    {
        if (!_actions.TryDequeue(out var next))
        {
            if (_motion is not { } motion)
            {
                return InputCodec.Held(previous);
            }
            next = motion;
            _motion = null;
        }
        Revision = next.Revision;
        if ((next.Input.Commands & (WalkCommands.StrategicStep | WalkCommands.Interact)) != 0 &&
            (member != next.Member || latest - next.Picture > 6))
        {
            return next.Input with { Commands = default, PressedButtons = 0, PickedObjectId = ScenePick.None };
        }
        return next.Input;
    }
}
