using WW.Core.Characters;
using WW.Core.Fight;

namespace WW.Core.Items;

/// <summary>The item box's two notices: the first is the plain one (done, or nothing to do), the second the failure.</summary>
// orig: TryToIDItem_ (pcinvent.c); the two string pointers it copies to gItemBoxMessage
public enum ItemNotice
{
    /// <summary>Done, or nothing to do.</summary>
    Plain = 0,
    /// <summary>The skill is too low.</summary>
    Failed = 1,
}

/// <summary>The notices the item skills show.</summary>
// new: the seam of ItemSkills
public interface IItemNoticeSeams
{
    /// <summary>The item box shows a notice for two seconds.</summary>
    // orig: TryToIDItem_ (pcinvent.c) seam: its copies into gItemBoxMessage and the timer (the screen's)
    void Notice(ItemNotice notice);
}

/// <summary>
/// Identifying and repairing an item by the member's own skill: the item's level is told by its price, the skill's level must reach it.
/// </summary>
// orig: GetIDLevel_, IDAllOfAKind_, TryToIDItem_, TryToRepairItem_ (pcinvent.c)
// as the original behaves; tests: WW.FunctionTests ItemAdapters
public sealed class ItemSkills(IReadOnlyList<ItemKind> kinds, IItemNoticeSeams seams)
{
    /// <summary>The notice the item box shows now (set by an identification or a repair).</summary>
    public ItemNoticeBoard Board { get; } = new();

    // the box shows the notice and the seam is told
    private void Tell(ItemNotice notice)
    {
        Board.Post(notice);
        seams.Notice(notice);
    }

    // the price limits of the levels 1 to 11 (above the last, 12; at 0 or below, 0)
    private static ReadOnlySpan<int> PriceLevels => [100, 250, 500, 1000, 2500, 5000, 10000, 15000, 20000, 25000, 50000];

    /// <summary>The level of skill an item of a kind needs, by its price: 0 for none, 1 up to 100, ... 12 above 50,000.</summary>
    // orig: GetIDLevel_ (pcinvent.c); as the original behaves
    public int Level(int kind)
    {
        var price = kinds[kind].Price;
        if (price <= 0)
        {
            return 0;
        }
        for (var level = 0; level < PriceLevels.Length; level++)
        {
            if (price <= PriceLevels[level])
            {
                return level + 1;
            }
        }
        return PriceLevels.Length + 1;
    }

    /// <summary>Every item of a kind the member carries (pack and worn) becomes identified.</summary>
    // orig: IDAllOfAKind_ (pcinvent.c); as the original behaves
    public static void IdentifyAll(PartyMember member, int kind)
    {
        for (var s = 0; s < Equipment.Slots; s++)
        {
            if (s is >= Equipment.FirstNatural and < Equipment.FirstWorn)
            {
                continue;
            }
            if (member.Items[s].Id == kind)
            {
                member.Items[s].Flags |= InventoryItem.Identified;
            }
        }
    }

    /// <summary>The member tries to identify the item in a slot: known already, or the skill's level is enough (then every one of its kind is known), or not.</summary>
    // orig: TryToIDItem_ (pcinvent.c); as the original behaves
    public void Identify(PartyMember member, int slot)
    {
        var it = member.Items[slot];
        var kind = it.Id;
        if (kind == 0)
        {
            return;
        }
        if ((it.Flags & InventoryItem.Identified) != 0)
        {
            Tell(ItemNotice.Plain);
            return;
        }
        if (member.SkillLevel(Skill.Artifacts) < Level(kind))
        {
            Tell(ItemNotice.Failed);
            return;
        }
        it.Flags |= InventoryItem.Identified;
        IdentifyAll(member, kind);
        Tell(ItemNotice.Plain);
    }

    /// <summary>The member tries to repair the item in a slot to its full condition: nothing to repair, the skill's level is enough, or not.</summary>
    // orig: TryToRepairItem_ (pcinvent.c); as the original behaves; C: the full condition is count*sides+bonus in 32 bits, compared with the 16-bit condition
    public void Repair(PartyMember member, int slot)
    {
        var it = member.Items[slot];
        var kind = it.Id;
        if (kind == 0)
        {
            return;
        }
        var d = kinds[kind].Durability;
        var full = d.Count * d.Sides + d.Bonus;
        if (full <= 0)
        {
            return;
        }
        if (full - it.Condition <= 0)
        {
            Tell(ItemNotice.Plain);
            return;
        }
        if (member.SkillLevel(Skill.Forge) < Level(kind))
        {
            Tell(ItemNotice.Failed);
            return;
        }
        it.Condition = (short)full;
        Tell(ItemNotice.Plain);
    }
}
