using WW.Core.Composition;
using WW.Core.Creatures;
using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.World;
using WW.HostApi;

namespace WW.Runner.Walk;

// new: Describe the actions offered in this seat's picture. The client can
// plan an approach, but the game alone decides whether the deed is legal.
public sealed partial class WalkScene
{
    private readonly Dictionary<uint, (WorldObject Body, uint Revision)> _lifetimes = [];
    private uint _revision;
    private int _offeredCount, _offeredTo;

    internal void OfferInteractions(int member, int count, bool talking)
    {
        _offeredCount = 0;
        if ((uint)member >= CreatureTable.PartySlots || !_world.World.CreatureObjects.ContainsKey(member) ||
            _world.Clicks is not { } clicks || (!talking && clicks.ReadyMode(member) != WalkClicks.FightReadyMode)) return;
        (_offeredTo, _offeredCount) = (member, count);
        for (var i = 0; i < count; i++)
        {
            ref var obj = ref _objects[i];
            if (!obj.Parent.IsNone || obj.Kind is SceneObjectKind.Effect || obj.Id.Value < _partyCount) continue;
            if (!obj.Visible && obj.Kind != SceneObjectKind.Creature) continue;
            var target = new ObjectRef(TagOf(obj.Id.Value));
            if (talking && !target.IsCreature) continue;
            var action = Offer(member, target, clicks);
            if (talking && action.Action != SceneAction.Attack) continue;
            if (action.Action != SceneAction.None) obj = obj with { Interaction = action };
        }
    }

    private SceneInteraction Offer(int member, ObjectRef target, WalkClicks clicks)
    {
        if (target.IsCreature) return CreatureOffer(member, target);
        if ((!target.IsItem && !target.IsProp) || _world.ItemObjects.Body(target.Index) is not { Visible: not 0 } body ||
            body.ObjectTag != target.Value || !_world.ItemObjects.Exists(target.Index)) return default;
        var (type, reach) = clicks.Approach(member, body);
        var action = type switch
        {
            OrderType.Take => SceneAction.Take,
            OrderType.Chest => SceneAction.Open,
            OrderType.Switch => SceneAction.Switch,
            OrderType.Fountain => SceneAction.Drink,
            _ => SceneAction.None,
        };
        if (action == SceneAction.None) return default;
        return new(action, clicks.InTouch(member, target.Value, reach), (ushort)Math.Min(reach, ushort.MaxValue), Revision(target, body));
    }

    private SceneInteraction CreatureOffer(int member, ObjectRef target)
    {
        var slot = target.Index;
        if (slot < CreatureTable.PartySlots || !_world.World.CreatureObjects.TryGetValue(slot, out var body) ||
            body.Visible == 0 || body.Creature is not { DeathState: DeathStates.Alive } creature) return default;
        if (AttackKey.AtPeace(_world, slot))
        {
            if (!Seen(body) || creature.Npc is null || !_world.Npcs.Active.Contains(slot)) return default;
            var from = _world.World.CreatureObjects[member].CollisionBase;
            var ready = PartyOrders.Distance(from, body.CollisionBase) <= WalkNpcTalk.NearRange;
            return new(SceneAction.Talk, ready, (ushort)WalkNpcTalk.NearRange, Revision(target, body));
        }

        // A conversation can make AtPeace false without making the listener a foe.
        if (creature.Npc is { TalkingTo: >= 0 } || creature.PartyFollow != 0 || creature.Afflictions[Affliction.Charmed] != 0 ||
            !AttackKey.Hostile(_world, slot) || _world.Inventory.Members[member] is null) return default;
        var reach = _world.Deeds.Weapons.MeleeReach(member, slot);
        return new(SceneAction.Attack, AttackKey.WeaponReaches(_world, member, slot),
            (ushort)Math.Clamp(reach, 0, ushort.MaxValue), Revision(target, body));
    }

    private uint Revision(ObjectRef target, WorldObject body)
    {
        if (!_lifetimes.TryGetValue(target.Value, out var last) || last.Body != body)
            _lifetimes[target.Value] = last = (body, ++_revision);
        return last.Revision;
    }

    // Run after the world step. A seat can lose its target to another
    // player between the displayed picture and this turn.
    internal SceneAction Confirm(int member, int pick, ObjectRef target, bool talking)
    {
        if (_offeredCount == 0 || _offeredTo != member || _world.Clicks is not { } clicks || (!talking && clicks.ReadyMode(member) != WalkClicks.FightReadyMode) ||
            _world.Creatures[member].DeathState != 0 || !_world.World.CreatureObjects.TryGetValue(member, out var actor))
            return SceneAction.None;
        foreach (ref readonly var shown in _objects.AsSpan(0, _offeredCount))
        {
            if (shown.Id.Value != pick || !shown.Interaction.Ready) continue;
            var current = Offer(member, target, clicks);
            if (current != shown.Interaction) break;
            var body = _lifetimes[target.Value].Body;
            var aim = body.Position with { Y = body.Position.Y + (target.IsCreature ? 850 : 100) };
            var eye = actor.Position with { Y = actor.Position.Y + 1200 };
            if ((_world.LevelLine(eye, aim) & 0xC) == 0) return current.Action;
            break;
        }
        return SceneAction.None;
    }
}
