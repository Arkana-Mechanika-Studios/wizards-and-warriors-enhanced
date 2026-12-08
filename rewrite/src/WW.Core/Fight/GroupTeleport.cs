using WW.Core.Characters;
using WW.Core.Creatures;

namespace WW.Core.Fight;

/// <summary>What a group's teleport calls out to.</summary>
// orig: TeleportGroupToDest_ (combat.c); its callee
public interface IGroupTeleportSeams
{
    /// <summary>A creature is put at a place (its path dropped, its object and mount following).</summary>
    // orig: TeleportMonsterToBase_ (events.c) seam; C#: EventMoves.TeleportToBase
    void ToBase(int who, Vec3 at);
}

/// <summary>A creature sent to a place: a party member's whole marching row goes, by its leader, or by the leader's mount when it rides.</summary>
// orig: TeleportGroupToDest_ (combat.c); as the original behaves (eax the creature, edx the place)
public sealed class GroupTeleport(CreatureTable table, Func<int, PartyMember?> member, IReadOnlyList<int> bannerLeader, IGroupTeleportSeams seams)
{
    private const short NotRiding = -1;

    /// <summary>Sends creature <paramref name="mon"/> (for a member: its row's leader, or what the leader rides) to <paramref name="to"/>.</summary>
    // C: the row is the member's record byte +0x2758, the leader gBannerLeader[row], its mount the creature word +0x274
    public void Teleport(int mon, Vec3 to)
    {
        if (mon < Party.Size)
        {
            var leader = bannerLeader[member(mon)?.Group ?? 0];
            var mount = table[leader].Riding;
            mon = mount != NotRiding ? mount : leader;
        }
        seams.ToBase(mon, to);
    }
}
