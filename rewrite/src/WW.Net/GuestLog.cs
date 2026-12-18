using WW.HostApi;

namespace WW.Net;

/// <summary>
/// A player's machine's lines about its session in its log (v19c): the frames it draws read for what changed, not per frame. The world entered or left
/// (its town's screens), the creatures in its view (their count, at most every thirty seconds and whenever the view empties or fills), its own member's death
/// and life again. The joining, the leaving and a lost host are <see cref="NetGuest"/>'s own lines.
/// </summary>
// new: v19c (the play test's player log held nothing of the session); the original kept no log
public sealed class GuestLog(Action<string> log)
{
    // the frames between two lines of the creatures' count that only changed (about thirty seconds of the host's frames: a fight's count moves
    // every few frames, and the two-copy run's five seconds wrote 900 lines in an hour)
    private const int CountFrames = 30000 / (int)Runner.Walk.WalkScript.FrameMs;

    private bool? _inWorld;
    private int _creatures = -1;
    private uint _countAt;
    private bool _dead;

    /// <summary>The newest frame received: a line for what changed since the last.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="number">Its number in the session's messages (a town's frame carries none of its own).</param>
    public void Frame(NetFrame frame, uint number)
    {
        ArgumentNullException.ThrowIfNull(frame);
        var output = frame.Output();
        var inWorld = output.Party.Count == 0 && output.Scene.ObjectCount > 0;          // a town's screen shows its party at the right
        if (inWorld != _inWorld)
        {
            log(inWorld ? $"session: in the world (frame {number})" : $"session: in town (frame {number})");
            _inWorld = inWorld;
            _creatures = -1;
        }
        if (!inWorld)
        {
            return;
        }
        var members = frame.Overlay.Members;
        var creatures = Creatures(output.Scene, members);
        var countChanged = creatures != _creatures && (_creatures <= 0 || creatures == 0 || number - _countAt >= CountFrames);
        if (countChanged)
        {
            log(_creatures < 0 ? $"session: {creatures} creatures in view" : $"session: {creatures} creatures in view (were {_creatures})");
            (_creatures, _countAt) = (creatures, number);
        }
        if (members.FirstOrDefault(m => m.Steered) is { } own)
        {
            var dead = own.DeadPortrait >= 0;
            if (dead != _dead)
            {
                log(dead ? $"session: own member {own.Name} died (frame {number})" : $"session: own member {own.Name} lives again (frame {number})");
                _dead = dead;
            }
        }
    }

    // the creatures drawn that are no party member's body (a member's object id is its slot)
    private static int Creatures(SceneFrame scene, IReadOnlyList<Runner.Walk.MemberPanel> members)
    {
        var count = 0;
        foreach (var o in scene.ObjectSpan)
        {
            var id = o.Id.Value;
            if (o.Kind == SceneObjectKind.Creature && o.Visible && !members.Any(m => m.Slot == id))
            {
                count++;
            }
        }
        return count;
    }
}
