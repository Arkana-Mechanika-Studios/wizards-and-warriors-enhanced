using WW.Core.Fight;

namespace WW.Core.Creatures;

/// <summary>What a regrown item asks of the creature's hands and the network.</summary>
// new: the boundary of AttachmentRegrowth; each member names the original's call it stands for
public interface IRegrowSeams
{
    /// <summary>Whether nothing hangs on a place of the creature's model.</summary>
    // C: the creature object's attached pointer (+0x5C), place 13 or 14: C# (CreatureAttachments.Empty)
    bool PlaceEmpty(int mon, int place);

    /// <summary>An object of the item kind's model hangs on the creature's place.</summary>
    // orig: LoadAttachItemObject_ (scenload.c): C# (CreatureAttachments.Hang)
    void Hang(int mon, int place, int item);

    /// <summary>The other machines are told an item object hangs on a creature's place.</summary>
    // orig: NetMsg_NEWATTACH_ (network.c) seam: the network
    void TellAttached(int mon, int item, int place);
}

/// <summary>A creature takes back a weapon it threw: the item's object hangs in its empty hand again.</summary>
// orig: RegrowAttachItem_ (monster.c); as the original behaves; tests: WW.FunctionTests Logic1AdaptersB
// C: the creature's record word +0xFC is set to 0 first; no C# field holds it (nothing reads it)
public sealed class AttachmentRegrowth(IReadOnlyList<ItemKind> items, IRegrowSeams seams)
{
    /// <summary>
    /// A thrown weapon of a worn kind whose hand is empty hangs in it again (a thrusting weapon in the held place, any other in the weapon place) and the others are
    /// told; true when it did. A network game's follower does nothing.
    /// </summary>
    /// <param name="mon">The creature's slot.</param>
    /// <param name="item">The item kind.</param>
    /// <param name="multiPlayer"><c>gMultiPlayer</c>.</param>
    /// <param name="controller"><c>gController</c>.</param>
    // orig: RegrowAttachItem_ (monster.c); as the original behaves
    public bool Regrow(int mon, int item, bool multiPlayer, bool controller)
    {
        if (multiPlayer && !controller)
        {
            return false;
        }
        var kind = items[item];
        if (kind.Category != ItemKind.Weapon || (kind.Flags & ItemKind.Enchanted) == 0)
        {
            return false;
        }
        var place = (kind.Flags & ItemKind.Thrusts) != 0 ? CreatureAttachments.HeldPlace : CreatureAttachments.WeaponPlace;
        if (!seams.PlaceEmpty(mon, place))
        {
            return false;
        }
        seams.Hang(mon, place, item);
        seams.TellAttached(mon, item, place);
        return true;
    }
}
