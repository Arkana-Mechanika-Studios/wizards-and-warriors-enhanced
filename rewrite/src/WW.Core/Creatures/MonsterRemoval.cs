using WW.Core.World;

namespace WW.Core.Creatures;

/// <summary>What taking a creature's body and model out of play asks of the rest of the game.</summary>
// new: the boundary of MonsterRemoval; each member names the original's call it stands for
public interface IMonsterRemovalSeams : ICreatureClearSeams
{
    /// <summary>The creature gets off the mount it rides, and what rides it gets off.</summary>
    // orig: DismountRider_ (combat.c) seam: the mounts (called with the creature, the mount, 0 and 1)
    void DismountRider(int mon, int mount);

    /// <summary>A model's memory is given back.</summary>
    // orig: Model_Free_ (model.c) seam: the models
    void FreeModel(uint handle);

    /// <summary>Every enchantment on a member ends.</summary>
    // orig: RemoveAllEnchantments_ (enchants.c) seam: the enchantments
    void RemoveAllEnchantments(int member);

    /// <summary>A member's talk window is let go.</summary>
    // orig: FreePCTalk_ (pctalk.c) seam: the talk
    void FreePartyTalk(int member);
}

/// <summary>A party member leaves play, or a creature's model is taken off its body to be replaced.</summary>
// orig: PCMonsterRemove_ (monster.c), RemoveMonsterModel_ (monster.c); as the original behaves; tests: WW.FunctionTests Logic1AdaptersB
public sealed class MonsterRemoval(CreatureTable table, ModelTable models, int[] playerReview, IMonsterRemovalSeams seams)
{
    /// <summary>
    /// A member is taken out of play: its enchantments end, its talk and its review are let go, it dismounts (a network game's followers leave that to the
    /// controller), its body is detached and freed, its model is freed, and its slot is empty; the pointer lets go of it. A slot beyond the party does nothing.
    /// </summary>
    /// <param name="member">The member's slot.</param>
    /// <param name="multiPlayer"><c>gMultiPlayer</c>.</param>
    /// <param name="controller"><c>gController</c>.</param>
    // orig: PCMonsterRemove_ (monster.c); as the original behaves
    public void RemoveMember(int member, bool multiPlayer, bool controller)
    {
        if (member >= CreatureTable.PartySlots)
        {
            return;
        }
        seams.RemoveAllEnchantments(member);
        seams.FreePartyTalk(member);
        playerReview[member] = 0;
        DismountFromMount(member, multiPlayer, controller);
        var c = table[member];
        if (seams.ObjectOf(member) is { } body)
        {
            CreatureClearing.Detach(seams, member, body, c.Position);
            seams.FreeObject(member);
        }
        FreeMemberModel(member);
        c.InUse = 0;
        c.HasTemplate = false;
        c.Type = null;
        if (seams.Target == ObjectRef.Creature(member).Value)
        {
            seams.ClearTarget();
        }
    }

    /// <summary>
    /// A creature's model comes off its body: it dismounts as a member leaving does, its body is detached (not freed: the new model's body replaces it) and a
    /// member's own model is freed.
    /// </summary>
    /// <param name="mon">The creature's slot.</param>
    /// <param name="multiPlayer"><c>gMultiPlayer</c>.</param>
    /// <param name="controller"><c>gController</c>.</param>
    // orig: RemoveMonsterModel_ (monster.c); as the original behaves
    public void RemoveModel(int mon, bool multiPlayer, bool controller)
    {
        DismountFromMount(mon, multiPlayer, controller);
        if (seams.ObjectOf(mon) is { } body)
        {
            CreatureClearing.Detach(seams, mon, body, table[mon].Position);
        }
        if (mon < CreatureTable.PartySlots)
        {
            FreeMemberModel(mon);
        }
    }

    private void DismountFromMount(int mon, bool multiPlayer, bool controller)
    {
        if ((!multiPlayer || controller) && table[mon].Riding != -1)
        {
            seams.DismountRider(mon, table[mon].Riding);
        }
    }

    private void FreeMemberModel(int member)
    {
        var slot = ModelTable.MemberSlot(member);
        if (models[slot] != 0)
        {
            seams.FreeModel(models[slot]);
        }
        models[slot] = 0;
    }
}
