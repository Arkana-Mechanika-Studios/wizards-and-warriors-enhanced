using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Frame;
using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>What the walk's party and member seams are given for what follows a move, a fall and a latch: the C# rules over the walk's own answers.</summary>
/// <param name="Table">The creatures.</param>
/// <param name="World">The objects.</param>
/// <param name="Pusher">The push code.</param>
/// <param name="Damage">The damage rules.</param>
/// <param name="Sheet">The character sheet.</param>
/// <param name="Members">The party's records.</param>
/// <param name="ItemObjects">The loose items.</param>
/// <param name="Kinds">The item kinds.</param>
/// <param name="Inventory">The packs.</param>
/// <param name="Requests">The members' requests of objects.</param>
/// <param name="Simulation">The frame's state (the ramp, the update rate).</param>
/// <param name="FrameMs">The frame's milliseconds.</param>
/// <param name="Spoke">The game number (<c>gSpokeNumber</c>).</param>
/// <param name="Pulls">The held objects' pulls (DragMBody_, DragProp_).</param>
/// <param name="Seating">The riders' seating on their mounts (<c>SetMonsterMount_</c>).</param>
/// <param name="Messages">The dialog window's messages (a fall's line), or null.</param>
/// <param name="Moves">The world's mover of objects (a dragged stack's moves), or null.</param>
/// <param name="PushList">The objects a move pushed (<c>g_pushlist</c>), or null.</param>
// new: the parts WalkPartyWiring.Wire needs
public sealed record PartyWiringParts(CreatureTable Table, ObjectWorld World, Pusher Pusher, Damage Damage, CharacterSheet Sheet, Party Members, WalkItemObjects ItemObjects,
    IReadOnlyList<ItemKind> Kinds, WalkInventory Inventory, ItemRequests Requests, Simulation Simulation, Func<int> FrameMs, int Spoke, LatchPulls Pulls, MountSeating Seating, WalkMessages? Messages = null, WalkObjectMoveSeams? Moves = null, List<WorldObject>? PushList = null);

/// <summary>Sets the party seams' and member seams' callbacks to the ported rules.</summary>
// new: the composition of GatherAmmoInRadius_, SetMonsterMount_, FallDamage_ and DragLatchedProp_ (monster.c) over the walk
public static class WalkPartyWiring
{
    private const float GatherRadius = 768f;

    /// <summary>Wires what follows a move (ammunition gathered, riders seated), a hard landing, the latch's drag and the use's acknowledgement.</summary>
    // orig: MoveInTheWorld_ (monster.c); the calls after world_move_ and the landing; MonsterUpdatePC_ (monster.c); its DragLatchedProp_ call
    // orig: NetMsg_USEACK_ (network.c); MonsterUpdatePC_'s call, C# (ItemRequests.UseTold)
    public static void Wire(WalkPartySeams party, WalkMemberSeams member, PartyWiringParts p)
    {
        var gathering = new AmmoGathering(p.World.Grid, new WalkAmmoSeams(() => p.Simulation.Ramping, p.ItemObjects, p.Kinds, p.Inventory, p.Requests));
        party.Followed = (who, host) =>
        {
            if (who == host)
            {
                gathering.Gather(host, p.Table[host].Position, GatherRadius);
            }
            else
            {
                p.Seating.Seat(host, p.Table[host].Mount);
            }
        };
        member.UseTold = p.Requests.UseTold;
        party.Falls = new FallDamage(p.Table, p.World, new WalkFallSeams(p.Damage, p.Sheet, slot => p.Members[slot]!, p.Spoke, p.Messages));
        member.Drag = new LatchDragging(p.Table, p.World, p.Pusher, new WalkLatchSeams(p.FrameMs, () => (int)p.Simulation.UpdateFrequency, p.Pulls, p.Moves, p.PushList)
        {
            LatchLetGo = m => member.LatchLetGo?.Invoke(m),
        }).Drag;
    }
}
