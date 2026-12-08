using WW.Core.Collision;
using WW.Core.Physics;
using WW.Core.Walking;
using WW.Core.World;

namespace WW.Core.Creatures;

/// <summary>
/// When NPCs greet the party and say goodbye: an NPC in reach of the member the player steers greets it once (if it can see it, for the few kinds that look);
/// an NPC that greeted a member says goodbye when the member walks out of its farewell reach.
/// </summary>
// orig: CheckNPCSight_, NpcRadiusMove_, CheckNpcBye_ (monster.c); as the original behaves; tests: WW.FunctionTests AiAdaptersC
public sealed class NpcReach(CreatureTable creatures, ObjectWorld world, TargetSearch search, ICreatureAiSeams seams)
{
    // the action an NPC has when it is out of the story's way (it neither greets nor is greeted)

    // the death states that still greet: alive (0) and lying down (2)

    /// <summary>Whether an NPC sees a party member: only the four kinds that look need a free view.</summary>
    // orig: CheckNPCSight_ (monster.c); as the original behaves
    public bool Sees(int npc, int member) =>
        creatures[npc].Species is not (80 or 63 or 66 or 21) || search.Visible(npc, member);

    /// <summary>
    /// The NPCs in play greet the member the player steers when it comes within their greeting reach: once, when they are free to talk to it and its wait has
    /// run out. Only the machine with the rules does it.
    /// </summary>
    /// <param name="member">The member that moved.</param>
    /// <param name="activeNpcs">The NPCs in play, in order (<c>ActiveNpc</c>, <c>numActiveNpc</c>).</param>
    /// <param name="playerAop">Each player's steered member (<c>gPlayerPCAop</c>).</param>
    /// <param name="authority">This machine runs the rules.</param>
    // orig: NpcRadiusMove_ (monster.c); as the original behaves
    // C: a member whose record names no player only writes a debug line (D6Debug_) and stops
    public void Greetings(int member, IReadOnlyList<int> activeNpcs, IReadOnlyList<int> playerAop, bool authority)
    {
        if (!authority)
        {
            return;
        }
        var player = seams.PlayerIndex(member);
        if (player == -1 || playerAop[player] != member)
        {
            return;
        }
        foreach (var npc in activeNpcs)
        {
            var c = creatures[npc];
            if (c.Action == CreatureAction.Held || c.DeathState is not (DeathStates.Alive or DeathStates.Mount) || c.Npc is not { TalkingTo: -1 })
            {
                continue;
            }
            if (c.NpcGreeted[member] != 0 || c.NpcBusyFor[member] != 0 || c.NpcWait[member] > 0)
            {
                continue;
            }
            if (X87.Above(c.NpcGreetRange, Distance(npc, member)) && Sees(npc, member))
            {
                seams.Greet(npc, member);
            }
        }
    }

    /// <summary>
    /// Every NPC in play that greeted a party member says goodbye once the member is beyond its farewell reach, dropping the member's open reply to it first.
    /// </summary>
    /// <param name="party">The party's members in order (<c>gPartyI</c>, <c>gPartyN</c>).</param>
    /// <param name="activeNpcs">The NPCs in play, in order.</param>
    /// <param name="replyOpen">Whether each member waits on a reply (<c>PCReply</c>[m][0]).</param>
    /// <param name="replyFrom">The NPC whose reply each member waits on (<c>PCReply</c>[m][1]).</param>
    // orig: CheckNpcBye_ (monster.c); as the original behaves
    // C: a farewell reach of NaN length says goodbye (jae is false when unordered)
    public void Farewells(IReadOnlyList<int> party, IReadOnlyList<int> activeNpcs, IReadOnlyList<short> replyOpen, IReadOnlyList<short> replyFrom)
    {
        foreach (var member in party)
        {
            foreach (var npc in activeNpcs)
            {
                var c = creatures[npc];
                if (c.Npc is not { TalkingTo: -1 } || c.NpcGreeted[member] == 0 || c.NpcBusyFor[member] != 0)
                {
                    continue;
                }
                if (X87.AboveOrEqual(c.NpcByeRange, Distance(npc, member)))
                {
                    continue;
                }
                if (replyOpen[member] != 0 && replyFrom[member] == npc)
                {
                    seams.AbortReply(member);
                }
                seams.SayGoodbye(npc, member);
            }
        }
    }

    // orig: DeltaVec_ (deep6.c); from the NPC's collision base to the member's, its length a float
    private float Distance(int npc, int member)
    {
        var d = VectorMath.Delta(world.CreatureObjects[npc].CollisionBase, world.CreatureObjects[member].CollisionBase);
        return (float)X87.Sqrt(VectorMath.Dot(d, d));
    }
}
