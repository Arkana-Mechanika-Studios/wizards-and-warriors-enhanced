using System.Numerics;
using WW.HostApi;

namespace WW.Host.Common;

// new: Pursuit belongs to this window. A host never keeps swinging on
// behalf of a client that has stopped sending controls.
internal sealed partial class StrategicWalk
{
    private Vector3 _pursuitStart;
    private uint _pursuitMs, _strikeWait;
    private bool _retriedStrike, _hasApproach;

    private void ResetPursuit()
    {
        _hasApproach = _retriedStrike = false;
        _strikeWait = _pursuitMs = 0;
    }

    // Return null to continue along the ordinary walk route.
    private FrameInput? Fight(StrategicTarget previous, StrategicTarget enemy, FrameInput input,
        CameraSpace space, in SceneFrame scene, StrategicFocus focus)
    {
        _target = enemy;
        if (enemy.Use.Ready) _hasApproach = false;
        var elapsed = _elapsed;
        _elapsed = 0;
        if (_overlay is not { CanStrike: true })
        {
            // The game owns attack animations, hits and recovery, including
            // any automatic pass to the next member of this player's party.
            _strikeWait = 0;
            _retriedStrike = false;
            return input;
        }
        if (enemy.Use.Ready)
        {
            _pursuitMs = 0;
            return Strike(input, enemy.Pick, elapsed);
        }
        _strikeWait = 0;
        _retriedStrike = false;
        _pursuitMs += elapsed;
        if (_pursuitMs > 12000 || Vector3.DistanceSquared(enemy.At, _pursuitStart) > WalkSurface.Limit * WalkSurface.Limit)
        {
            Cancel();
            return input;
        }

        // Keep the path while it still ends within reach. Replan promptly
        // when an enemy leaves melee, or when the next member has less reach.
        var reach = Math.Max(0, enemy.Use.Reach - 144);
        var distance = Vector2.DistanceSquared(Horizontal(_goal!.Value), Horizontal(enemy.At));
        if (!_hasApproach || previous.Use.Reach != enemy.Use.Reach || distance > (float)reach * reach)
        {
            if (!enemy.Approach(_route!, space, scene, focus.Room, _feet))
            {
                _blockedMs = 500;
                _goal = enemy.At;
                return input;
            }
            _goal = _route!.Destination;
            _hasApproach = true;
            _previous = Horizontal(_feet);
            _best = float.PositiveInfinity;
            _sinceCheck = 0;
        }
        _elapsed = elapsed;
        return null;
    }

    private FrameInput Strike(FrameInput input, int pick, uint elapsed)
    {
        // A guest can see several ready pictures before the host receives
        // a blow. Wait for recovery before sending another. Allow one retry
        // if the input was lost, then stop on a persistent refusal.
        if (_strikeWait > 0)
        {
            _strikeWait -= Math.Min(elapsed, _strikeWait);
            if (_strikeWait > 0) return input;
            if (_retriedStrike)
            {
                _blockedMs = 500;
                return input;
            }
            _retriedStrike = true;
        }
        _strikeWait = 400;
        return input with { PickedObjectId = pick, Commands = WalkCommands.Strike, PickSource = PickSource.Tactical };
    }
}
