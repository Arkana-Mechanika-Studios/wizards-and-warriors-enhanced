using WW.Core.Creatures;
using WW.Core.Screens;
using WW.Core.World;
using WW.HostApi;

namespace WW.Runner.Walk;

// new: a scene identifies a body by slot, while the party panel identifies a member by row.
public sealed partial class WalkGame
{
    private bool CanStrike(int member) =>
        (uint)member < CreatureTable.PartySlots && Interface.CanStepTo(member) &&
        _world.Motion.ActionQueue[member].Action == -1 && _world.Motion.ActionLock[member] == 0;

    // A strategic strike names one enemy. The attack key's nearest-enemy
    // fallback must never run when that pick is stale or no longer hostile.
    private void ActInView(FrameInput input, uint tag, bool talking)
    {
        var ui = Interface.Screen;
        if (ui.ViewClick) _world.Clicks?.Click(tag);
        if (talking && (input.Commands != WalkCommands.Strike || ui.Talk is not { CanResumeFight: true })) return;
        if (!input.Commands.HasFlag(WalkCommands.Interact))
        {
            if (input.Commands.HasFlag(WalkCommands.Attack)) AttackKey(tag);
            return;
        }
        if (ui.ViewClick || input.Commands is not (WalkCommands.Interact or WalkCommands.Strike or WalkCommands.StartPassage) ||
            input.PickSource != PickSource.Tactical) return;
        if (_seat.Away || (_seat.TakesEscape && !talking) || ui.Trap is { Open: true } || ui.PartyDrag.Active || ui.Drag.Active) return;
        var target = new ObjectRef(tag);
        var action = SeatPicks.Confirm(ui.Steered, input.PickedObjectId, target, talking);
        if (input.Commands == WalkCommands.StartPassage)
        {
            if (action != SceneAction.Switch ||
                !SeatPicks.CanStartPassage(ui.Steered, input.PickedObjectId, tag, out var key)) return;
            _world.Clicks?.Click(tag);
            var motion = _world.Motion;
            if (motion.OrderTarget[ui.Steered] == tag &&
                motion.OrderType[ui.Steered] == (short)Core.PartyMovement.OrderType.Switch)
                motion.SwitchKey[ui.Steered] = key;
            return;
        }
        if (input.Commands == WalkCommands.Strike)
        {
            if (action == SceneAction.Attack && CanStrike(ui.Steered) && !Interface.Apart(ui.Steered, target.Index).Blocked)
            {
                if (talking) ui.Talk!.ResumeFight();
                StrikeOnce(ui.Steered, tag);
            }
            return;
        }
        if (action == SceneAction.Talk)
        {
            Interface.Address(ui.Steered, target.Index);
            Interface.HotKeyMode = HotKeyMode(WalkHotKey.Talk);
        }
        else if (action is not (SceneAction.None or SceneAction.Attack))
        {
            _world.Clicks?.Click(tag);
        }
    }

    private void StrikeOnce(int member, uint tag)
    {
        _world.Clicks?.Click(tag);
        // A saved repeat flag must not leave the simulation attacking after
        // the player cancels, disconnects or changes view.
        ref var queued = ref _world.Motion.ActionQueue[member];
        if (queued.Action == Core.PartyMovement.DeedRequests.FightDeed) queued = queued with { Flags = 0 };
    }

    private uint _targetRevision;
    private uint _levelChanged;
    private readonly Target[] _bodies = new Target[CreatureTable.Slots];
    private readonly Target[] _portraits = new Target[CreatureTable.PartySlots];

    // new: a vacant slot has no player but still remembers when its previous occupant left.
    private readonly record struct Target(int? Player, uint Changed);

    private void LevelTargetsChanged()
    {
        if (_world.InSession)
        {
            _levelChanged = ++_targetRevision;
            _world.Load.CreatureMade = slot => _bodies[slot] = new Target(null, ++_targetRevision);
        }
    }

    // Take the stamp when the scene is built. A later seat can leave or change levels before the frames go out.
    private void RememberTargets()
    {
        if (_world.InSession)
        {
            RefreshTargets();
            _seat.TargetRevision = _targetRevision;
        }
    }

    // A player can also rearrange the portraits between two seat turns without anyone joining or leaving.
    private void RefreshTargets()
    {
        var party = _world.World.Party;
        for (var i = 0; i < CreatureTable.PartySlots; i++)
        {
            Refresh(ref _bodies[i], _world.Inventory.Members[i] is not null ? _world.Creatures[i].Player : null);
            Refresh(ref _portraits[i], i < party.Count ? _world.Creatures[party[i]].Player : null);
        }

        void Refresh(ref Target target, int? player)
        {
            if (target.Player != player)
            {
                target = new Target(player, ++_targetRevision);
            }
        }
    }

    /// <summary>Validate the target against the picture that supplied this input, just before the seat plays.</summary>
    public FrameInput CheckTarget(FrameInput input, uint shown)
    {
        if (!_seat.InTown) RefreshTargets();
        var idleTalk = _seat.LastOverlay.CanResumeFight && input.Commands is WalkCommands.StrategicStep or WalkCommands.Strike;
        if ((input.Commands & (WalkCommands.StrategicStep | WalkCommands.Interact)) != 0 && (_seat.InTown || (_seat.TakesEscape && !idleTalk) || _seat.Away ||
            _seat.LastFrame.Screen.Kind != ScreenKind.None || shown != _targetRevision))
        {
            return input with { PressedButtons = 0, Commands = WalkCommands.None, PickedObjectId = ScenePick.None };
        }
        if (_seat.InTown || shown == _targetRevision || !TargetChanged(input, shown))
        {
            return input;
        }
        // Clearing the pick alone would let the attack key choose a nearby foe or a spell hit the ground.
        return input with
        {
            PickedObjectId = ScenePick.None,
            Pointer = PointerButtons.None,
            PressedButtons = (ushort)(input.PressedButtons & ~(ushort)WalkButtons.Use),
            Commands = input.Commands & ~WalkCommands.Attack,
        };
    }

    private bool TargetChanged(FrameInput input, uint shown)
    {
        if (shown < _levelChanged)
        {
            return true;
        }
        if (_seat.Sheet is not null)
        {
            // The inventory validates its own portrait against the character present at pickup.
            return false;
        }
        for (var row = 0; row < _portraits.Length; row++)
        {
            if (_portraits[row].Changed > shown && (ClassicInterface.Portrait(row).Holds(input.MouseX, input.MouseY)
                || ClassicInterface.NameBar(row).Holds(input.MouseX, input.MouseY)))
            {
                return true;
            }
        }
        // Use the same lookup as the click so a helmet or a held model resolves to its wearer.
        var target = new ObjectRef(SeatPicks.TagOf(input.PickedObjectId));
        return target.IsCreature && target.Index < _bodies.Length && _bodies[target.Index].Changed > shown;
    }
}
