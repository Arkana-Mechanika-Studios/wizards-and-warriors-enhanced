using WW.Core.Characters;
using WW.Core.Fight;

namespace WW.Core.Items;

/// <summary>Where an item came from, as the giving rule's callers say (and how its new instance is made).</summary>
// orig: GiveItemToPC_ (townsmit.c); its fourth argument, passed on to ItemToInv_ and GetItemCharges_
public enum ItemSource
{
    /// <summary>Found (treasure): rolled; found gold is a quarter more for a member of the trait.</summary>
    Found = MakeMode.Found,
    /// <summary>Made whole (bought, a reward).</summary>
    Whole = MakeMode.Whole,
    /// <summary>An instance handed on (from another member, a chest): it is copied.</summary>
    Handed = MakeMode.Existing,
}

/// <summary>
/// A member's items: the pack and its grid, finding, the weight carried, gold, and giving, taking and removing items. The rules work on one member's
/// record; those the original runs by a member's number take the number.
/// </summary>
// orig: GetNewInvSlot_, GiveItemToInv_, DupItemToInv_, MergeItem_, GiveItemToPC_
// orig: TakeItemFromPC_, PCHaveItem_, PCHaveEquipped_, CountPCGold_, RemovePCGold_
// orig: TakePCGold_, GivePCGold_, RemoveAllPCGold_, PoolPCGold_ (townsmit.c), MakeInventoryGrid_
// orig: GroupAllItem_ (pcinvent.c), CarryLoad_, CheckDelPCInventory_ (pccreate.c), CheckNoEquip_ (monster.c)
// orig: ProcMsgZEROINVITEM_ (network.c)
// as the original behaves; tests: WW.FunctionTests ItemAdapters
// a member outside the world (party creation) has no fight: its weapon choice is absent, and only the thrown weapons' pouch needs it
public sealed partial class Inventory(ItemMaker maker, Equipment equipment, IReadOnlyList<IconSize> icons, IReadOnlyList<PartyMember?> party, WeaponChoice? weapons, GameRandom random,
    IInventorySeams seams)
{
    /// <summary>The kind that is gold.</summary>
    public const short GoldKind = 50;
    /// <summary>No slot, no member.</summary>
    public const int None = -1;
    /// <summary>The most a stack holds.</summary>
    public const int StackLimit = 10_000_000;
    /// <summary>The trait that finds a quarter more gold.</summary>

    private const int PackSlots = Equipment.PackSlots, FirstWorn = Equipment.FirstWorn, Slots = Equipment.Slots;

    /// <summary>The pack's grid (the original's one global grid, built again for each member it looks at).</summary>
    public PackGrid Grid { get; } = new();

    /// <summary>The item maker (the bank's bag of gold, <c>ItemToInv_</c>).</summary>
    public ItemMaker Maker => maker;

    private ItemKind Kind(int id) => maker.Kinds[id];

    private IconSize Icon(int id) => icons[Kind(id).Icon];

    /// <summary>Builds the grid for a member's pack.</summary>
    // orig: MakeInventoryGrid_ (pcinvent.c); as the original behaves
    public void BuildGrid(PartyMember member)
    {
        Grid.Clear();
        for (var s = 0; s < PackSlots; s++)
        {
            var id = member.Items[s].Id;
            if (id != 0)
            {
                Grid.Fill(s, Icon(id).Width, Icon(id).Height);
            }
        }
    }

    /// <summary>The first empty pack slot where an item of a kind fits on the grid, or -1.</summary>
    // orig: GetNewInvSlot_ (townsmit.c); as the original behaves
    public int FreeSlot(PartyMember member, int kind)
    {
        BuildGrid(member);
        var size = Icon(kind);
        for (var s = 0; s < PackSlots; s++)
        {
            if (member.Items[s].Id == 0 && Grid.Fits(s, size.Width, size.Height))
            {
                return s;
            }
        }
        return None;
    }

    /// <summary>The first pack or worn slot that holds a kind, or -1.</summary>
    // orig: PCHaveItem_ (townsmit.c); as the original behaves: the pack first, then the worn slots; the natural weapons are not searched
    public static int Find(PartyMember member, int kind)
    {
        foreach (var s in Carried())
        {
            if (member.Items[s].Id == kind)
            {
                return s;
            }
        }
        return None;
    }

    /// <summary>The first worn slot that holds a kind and is worn, or -1.</summary>
    // orig: PCHaveEquipped_ (townsmit.c); as the original behaves
    public static int FindWorn(PartyMember member, int kind)
    {
        for (var s = FirstWorn; s < Slots; s++)
        {
            if (member.Items[s].Id == kind && (member.Items[s].Flags & InventoryItem.Equipped) != 0)
            {
                return s;
            }
        }
        return None;
    }

    // the slots a member carries: the pack (0..55), then the worn slots (60..77)
    private static IEnumerable<int> Carried() => Enumerable.Range(0, PackSlots).Concat(Enumerable.Range(FirstWorn, Slots - FirstWorn));

    /// <summary>Whether the member may leave the party: none of its items is of a bound kind (0), or -1.</summary>
    // orig: CheckDelPCInventory_ (pccreate.c); as the original behaves
    public int MayLeave(PartyMember member)
    {
        foreach (var s in Carried())
        {
            var id = member.Items[s].Id;
            if (id != 0 && (Kind(id).Flags & ItemKind.Bound) != 0)
            {
                return None;
            }
        }
        return 0;
    }

    /// <summary>Whether the member wears nothing (1); when it wears something its bare counter is cleared (0).</summary>
    // orig: CheckNoEquip_ (monster.c); as the original behaves
    public static int WearsNothing(PartyMember member)
    {
        for (var s = FirstWorn; s < Slots; s++)
        {
            if (member.Items[s].Id != 0)
            {
                member.BareCounter = 0;
                return 0;
            }
        }
        return 1;
    }

    /// <summary>The weight carried: each item's weight, a stack's times its count; gold weighs nothing; with switch 2.2.4 on what pouches hold too.</summary>
    // orig: CarryLoad_ (pccreate.c); as the original behaves; its search for the first two resources finds them and uses neither
    public int Load(PartyMember member)
    {
        var sum = PouchLoad(member);
        foreach (var s in Carried())
        {
            var it = member.Items[s];
            if (it.Id == 0)
            {
                continue;
            }
            var k = Kind(it.Id);
            sum += k.Category == ItemKind.Gold ? 0 : (k.Flags & ItemKind.Stacks) != 0 ? k.Weight * it.Charges : k.Weight;
        }
        return sum;
    }

    // the weight carried is counted again after every change of the items
    private void Reweigh(PartyMember member) => member.Carried = (short)Load(member);

    /// <summary>The gold in the pack: the count of every gold item.</summary>
    // orig: CountPCGold_ (townsmit.c); as the original behaves
    public static int GoldIn(PartyMember member)
    {
        var sum = 0;
        for (var s = 0; s < PackSlots; s++)
        {
            if (member.Items[s].Id == GoldKind)
            {
                sum += member.Items[s].Charges;
            }
        }
        return sum;
    }

    /// <summary>Gives a member one new whole item of a kind it carries none of: its slot, or -1 (it has one, or no room).</summary>
    // orig: GiveItemToInv_ (townsmit.c); as the original behaves
    public int GiveNew(PartyMember member, int kind)
    {
        if (Find(member, kind) != None)
        {
            return None;
        }
        var slot = FreeSlot(member, kind);
        if (slot != None)
        {
            maker.Make(member.Items[slot], kind, MakeMode.Whole);
        }
        return slot;
    }

    /// <summary>Gives a member new whole items of a kind until it carries <paramref name="count"/> (or the pack is full).</summary>
    // orig: DupItemToInv_ (townsmit.c); as the original behaves
    public void GiveUpTo(PartyMember member, int kind, int count)
    {
        var have = Carried().Count(s => member.Items[s].Id == kind);
        while (have < count)
        {
            var slot = FreeSlot(member, kind);
            if (slot == None)
            {
                return;
            }
            maker.Make(member.Items[slot], kind, MakeMode.Whole);
            have++;
        }
    }

    /// <summary>
    /// Adds to a stack in a slot as much of <paramref name="amount"/> as it holds (up to <see cref="StackLimit"/>); what is left stays in
    /// <paramref name="amount"/> and is returned. A full stack takes nothing and tells nobody; a member's number tells the others.
    /// </summary>
    // orig: MergeItem_ (townsmit.c); as the original behaves
    public int Merge(PartyMember member, int memberNumber, int slot, ref int amount)
    {
        var it = member.Items[slot];
        if (it.Charges >= StackLimit)
        {
            return amount;
        }
        var sum = it.Charges + amount;
        if (sum > StackLimit)
        {
            amount = sum - StackLimit;
            it.Charges = StackLimit;
        }
        else
        {
            it.Charges = sum;
            amount = 0;
        }
        if (memberNumber != None)
        {
            seams.TellItem(memberNumber, slot);
        }
        return amount;
    }

    /// <summary>
    /// Gives a member an item of a kind: gold and stacks first fill what the member has, the rest goes to new slots; what finds no room is dropped where
    /// the member stands. <paramref name="handed"/> is the instance handed on, if any; <paramref name="gold"/> is the gold given (0 for other kinds).
    /// Returns the last slot written, or -1 when something was dropped.
    /// </summary>
    // orig: GiveItemToPC_ (townsmit.c)
    // as the original behaves; C: the gold given counts what was dropped out; the dropped instance's place is the member's (a gold drop is lifted to the model's
    // height)
    public int Give(PartyMember member, int memberNumber, int kind, ItemSource source, InventoryItem? handed, out int gold)
    {
        gold = 0;
        var amount = maker.Charges(kind, (MakeMode)source, handed);
        var k = Kind(kind);
        if (k.Category == ItemKind.Gold)
        {
            return GiveGold(member, memberNumber, kind, source, amount, out gold);
        }
        if ((k.Flags & ItemKind.Stacks) != 0)
        {
            foreach (var s in Enumerable.Range(FirstWorn, Slots - FirstWorn).Concat(Enumerable.Range(0, PackSlots)))
            {
                if (member.Items[s].Id != kind || !Stacks(member.Items[s], handed))
                {
                    continue;
                }
                amount = Merge(member, memberNumber, s, ref amount);
                Reweigh(member);
                if (amount == 0)
                {
                    return s;
                }
            }
        }
        while (true)
        {
            var slot = k.Category == ItemKind.Resource ? ResourceSlot(member, kind) : FreeSlot(member, kind);
            if (slot == None)
            {
                if (source == ItemSource.Handed)
                {
                    handed!.Charges = amount;
                    if (memberNumber != None)
                    {
                        seams.DropInWorld(kind, memberNumber, false, handed);
                    }
                    return None;
                }
                var spare = new InventoryItem();
                maker.Make(spare, kind, (MakeMode)source);
                spare.Charges = amount;
                if (memberNumber != None)
                {
                    seams.DropInWorld(kind, memberNumber, false, spare);
                }
                return None;
            }
            var it = member.Items[slot];
            if (source == ItemSource.Handed)
            {
                handed!.Flags &= unchecked((byte)~(InventoryItem.Equipped | InventoryItem.CursedWorn));
                handed.Charges = amount;
                it.CopyFrom(handed);
                Reweigh(member);
                if (memberNumber != None)
                {
                    seams.TellItem(memberNumber, slot);
                }
                return slot;
            }
            maker.Make(it, kind, (MakeMode)source);
            it.Charges = 0;
            amount = Merge(member, memberNumber, slot, ref amount);
            Reweigh(member);
            if (amount <= 0)
            {
                return slot;
            }
        }
    }

    // a unique item stacks only on an equal unique one; any other only on a stack that is not unique
    private static bool Stacks(InventoryItem stack, InventoryItem? handed)
    {
        var handedUnique = handed is not null && (handed.Flags & InventoryItem.Unique) != 0;
        if ((stack.Flags & InventoryItem.Unique) == 0)
        {
            return !handedUnique;
        }
        return handedUnique && stack.SameMake(handed!);
    }

    // orig: GiveItemToPC_ (townsmit.c); its gold branch, as the original behaves
    // C: the stacks are always kind 50; a drop that finds no room is told the caller's kind (any kind of the gold type)
    private int GiveGold(PartyMember member, int memberNumber, int kind, ItemSource source, int amount, out int gold)
    {
        if (source == ItemSource.Found && member.HasTrait(Trait.GoldDigger))
        {
            amount += random.Next(amount / 4);
        }
        gold = amount;
        for (var s = 0; s < PackSlots; s++)
        {
            if (member.Items[s].Id != GoldKind)
            {
                continue;
            }
            amount = Merge(member, memberNumber, s, ref amount);
            if (amount == 0)
            {
                member.Gold += gold;
                return s;
            }
        }
        while (true)
        {
            var slot = FreeSlot(member, GoldKind);
            if (slot == None)
            {
                gold -= amount;
                member.Gold += gold;
                var spare = new InventoryItem();
                maker.Make(spare, GoldKind, MakeMode.Whole);
                spare.Charges = amount;
                if (memberNumber != None)
                {
                    seams.DropInWorld(kind, memberNumber, true, spare);
                }
                return None;
            }
            maker.Make(member.Items[slot], GoldKind, MakeMode.Whole);
            member.Items[slot].Charges = 0;
            amount = Merge(member, memberNumber, slot, ref amount);
            if (amount <= 0)
            {
                member.Gold += gold;
                return slot;
            }
        }
    }

    /// <summary>Gathers into a slot's stack every other pack stack of its kind (from slot 1 on), by the rule below.</summary>
    public void GroupStacks(PartyMember member, int slot) => GroupStacks(member.Items[slot], member.Items.Take(PackSlots).Skip(1));

    /// <summary>Gathers into a stack every other stack of its kind among records (the pack's from slot 1 on, or a pouch's items, switch 2.2.4): a unique
    /// stack takes only equal unique ones, any other only stacks that are not unique. Each one gathered is emptied; one identified makes all identified.</summary>
    // orig: GroupAllItem_ (pcinvent.c); as the original behaves; C: the search starts at slot 1, so slot 0 is never gathered into another
    public void GroupStacks(InventoryItem into, IEnumerable<InventoryItem> others)
    {
        var kind = into.Id;
        if (kind == 0 || (Kind(kind).Flags & ItemKind.Stacks) == 0)
        {
            return;
        }
        foreach (var it in others)
        {
            var unique = (it.Flags & InventoryItem.Unique) != 0;
            var matches = (into.Flags & InventoryItem.Unique) != 0 ? unique && into.SameMake(it) : !unique;
            if (ReferenceEquals(it, into) || it.Id != kind || !matches)
            {
                continue;
            }
            if ((it.Flags & InventoryItem.Identified) != 0)
            {
                into.Flags |= InventoryItem.Identified;
            }
            into.Charges += it.Charges;
            it.Id = 0;
        }
    }

    /// <summary>
    /// Takes the first item of a kind from a member (the pack first, then the worn slots): its slot, or -1. With a member's number the removal is the full
    /// one (<see cref="Remove"/>); without, the slot is just emptied, except gold in slot 0, which only loses its count.
    /// </summary>
    // orig: TakeItemFromPC_ (townsmit.c); as the original behaves; NetMsg_ZEROINVITEM_ (network.c) applies ProcMsgZEROINVITEM_ here
    public int Take(PartyMember member, int memberNumber, int kind)
    {
        var slot = Find(member, kind);
        if (slot == None)
        {
            return None;
        }
        if (memberNumber != None)
        {
            Remove(memberNumber, slot);
        }
        else if (slot == 0 && Kind(member.Items[slot].Id).Category == ItemKind.Gold)
        {
            member.Items[slot].Charges = 0;
        }
        else
        {
            member.Items[slot].Id = 0;
        }
        Reweigh(member);
        return slot;
    }

    /// <summary>
    /// Removes the item in a member's slot: a resource stays; gold in slot 0 only loses its count. Otherwise the slot is emptied, the gold and the weight
    /// are counted again, the hands let go of it (a thrown weapon is replaced by the next in a pouch), and a worn item is taken off: the member's sheet
    /// and its creature's armour are worked out again and the item's object comes off the model.
    /// </summary>
    // orig: ProcMsgZEROINVITEM_ (network.c)
    // as the original behaves; C: the slot's kind is read before it is emptied; the screen's redraw flag (gLexiClear) is presentation's
    public void Remove(int memberNumber, int slot)
    {
        var member = party[memberNumber]!;
        var it = member.Items[slot];
        var kindId = it.Id;
        var k = Kind(kindId);
        if (k.Category == ItemKind.Resource)
        {
            return;
        }
        if (k.Category == ItemKind.Gold && slot == 0)
        {
            it.Charges = 0;
            member.Gold = GoldIn(member);
            Reweigh(member);
            return;
        }
        var wasWorn = false;
        if (kindId != 0)
        {
            wasWorn = (it.Flags & InventoryItem.Equipped) != 0;
            if (wasWorn && k.Category == ItemKind.Shield)
            {
                member.ShieldRating = 0;
            }
        }
        it.Id = 0;
        it.Flags &= unchecked((byte)~InventoryItem.Equipped);
        member.Gold = GoldIn(member);
        Reweigh(member);
        var weaponObject = LetGo(member, memberNumber, slot, k);
        Equipment.SecondFist(member);
        if (!seams.LocalPlayerInWorld() || !wasWorn)
        {
            return;
        }
        if (seams.KeepsSheet(memberNumber))
        {
            equipment.Wear(member);
            seams.CopyArmorToCreature(memberNumber, member.ArmorClass, member.ShieldRating);
        }
        var place = ObjectPlace(memberNumber, k);
        if (place != None)
        {
            seams.DetachItemObject(memberNumber, place);
        }
        if (weaponObject != 0)
        {
            seams.ResetWeaponObject(memberNumber, weaponObject);
        }
    }

    // the hands let go of the slot: a hand that held it takes the next thrown weapon, or the other weapon, or the fists; the kind whose object the hand
    // then shows (an enchanted one), or 0
    private int LetGo(PartyMember member, int memberNumber, int slot, ItemKind removed)
    {
        var ready = member.Ready;
        var shown = 0;
        if (ready[Equipment.ReadyHand] == slot)
        {
            var next = removed.Category == ItemKind.Weapon && removed.WeaponKind == ItemKind.ThrownWeapon ? NextThrownSlot(member) : None;
            if (next != None)
            {
                ready[Equipment.ReadyHand] = (short)next;
                shown = Shown(member.Items[ready[Equipment.ReadyHand]].Id);
            }
            else if (ready[Equipment.ReadyThrown] == Equipment.NoSlot || ready[Equipment.ReadyThrown] == Equipment.FirstNatural
                     || member.Items[ready[Equipment.ReadyThrown]].Id == 0)
            {
                ready[Equipment.ReadyHand] = Equipment.FirstNatural;
                ready[Equipment.ReadyThrown] = Equipment.NoSlot;
            }
            else
            {
                shown = Shown(member.Items[ready[Equipment.ReadyThrown]].Id);
                ready[Equipment.ReadyHand] = ready[Equipment.ReadyThrown];
                ready[Equipment.ReadyThrown] = Equipment.NoSlot;
            }
        }
        if (ready[Equipment.ReadySecond] == slot)
        {
            ready[Equipment.ReadySecond] = Equipment.NoSlot;
        }
        if (ready[Equipment.ReadyThrown] == slot)
        {
            ready[Equipment.ReadyThrown] = Equipment.NoSlot;
        }
        if (ready[Equipment.ReadyAmmunition] == slot)
        {
            ready[Equipment.ReadyAmmunition] = Equipment.NoSlot;
        }
        return shown;
    }

    private int Shown(int id) => id != 0 && (Kind(id).Flags & ItemKind.Enchanted) != 0 ? id : 0;

    // the place on the model whose object a removed worn item had: a magical robe 8, a magical weapon 13 (thrusting) or 14, a magical shield 12, magical
    // clothing 13; other armour changes the costume instead (if the model is loaded); -1 none
    private int ObjectPlace(int memberNumber, ItemKind k)
    {
        var magical = (k.Flags & ItemKind.Enchanted) != 0;
        switch (k.Category)
        {
            case ItemKind.Armor:
                if (k.WeaponKind == ArmsPart)
                {
                    return magical ? RobePlace : None;
                }
                seams.Redress(memberNumber);
                return None;
            case ItemKind.Weapon:
                return !magical ? None : (k.Flags & ItemKind.Thrusts) != 0 ? ThrustPlace : WeaponPlace;
            case ItemKind.Shield:
                return magical ? ShieldPlace : None;
            case ItemKind.Clothing:
                return magical ? ThrustPlace : None;
            default:
                return None;
        }
    }

    private const int ArmsPart = 5, RobePlace = 8, ShieldPlace = 12, ThrustPlace = 13, WeaponPlace = 14;

    /// <summary>
    /// Takes gold from the stack in a slot: all of it when the stack is smaller (the slot is then removed, or emptied; slot 0 keeps its empty stack) and
    /// what is still owed is returned; otherwise the stack is lessened and 0 returned. The gold carried follows, and never goes below 0.
    /// </summary>
    // orig: RemovePCGold_ (townsmit.c); as the original behaves
    public int TakeGoldFrom(PartyMember member, int memberNumber, int slot, int owed)
    {
        var it = member.Items[slot];
        if (owed > it.Charges)
        {
            owed -= it.Charges;
            member.Gold -= it.Charges;
            it.Charges = 0;
            if (memberNumber != None)
            {
                Remove(memberNumber, slot);
            }
            else if (slot == 0)
            {
                it.Charges = 0;
            }
            else
            {
                it.Id = 0;
            }
        }
        else
        {
            it.Charges -= owed;
            member.Gold -= owed;
            owed = 0;
            if (memberNumber != None)
            {
                seams.TellItem(memberNumber, slot);
            }
        }
        if (member.Gold < 0)
        {
            member.Gold = 0;
        }
        return owed;
    }

    /// <summary>Takes an amount of gold from the pack's stacks in order: the slot that settled it, or -1 (not enough; the gold carried is then 0).</summary>
    // orig: TakePCGold_ (townsmit.c); as the original behaves
    public int TakeGold(PartyMember member, int memberNumber, int amount)
    {
        for (var s = 0; s < PackSlots; s++)
        {
            if (member.Items[s].Id == GoldKind)
            {
                amount = TakeGoldFrom(member, memberNumber, s, amount);
                if (amount == 0)
                {
                    return s;
                }
            }
        }
        member.Gold = 0;
        return None;
    }

    /// <summary>Gives a member an amount of gold, as a whole gold item handed on.</summary>
    // orig: GivePCGold_ (townsmit.c); as the original behaves
    public void GiveGold(PartyMember member, int memberNumber, int amount)
    {
        var gold = new InventoryItem();
        maker.Make(gold, GoldKind, MakeMode.Whole);
        gold.Charges = amount;
        Give(member, memberNumber, GoldKind, ItemSource.Handed, gold, out _);
    }

    /// <summary>Takes all of a member's gold: every gold stack is emptied (and removed, but for slot 0), and the gold carried is 0.</summary>
    // orig: RemoveAllPCGold_ (townsmit.c); as the original behaves
    public void TakeAllGold(PartyMember member, int memberNumber)
    {
        for (var s = 0; s < PackSlots; s++)
        {
            var it = member.Items[s];
            if (it.Id != GoldKind)
            {
                continue;
            }
            it.Charges = 0;
            if (memberNumber != None)
            {
                Remove(memberNumber, s);
            }
            else if (s != 0)
            {
                it.Id = 0;
            }
        }
        member.Gold = 0;
    }

    /// <summary>Gathers to one member the gold of the records of this machine's players (the original's second array of records, not the party's).</summary>
    // orig: PoolPCGold_ (townsmit.c); as the original behaves: the records are _lpc's, by gLocalI; with a member's number it only writes a debug line (D6Debug_)
    public void PoolGold(PartyMember to, int memberNumber, IReadOnlyList<PartyMember> localRecords)
    {
        if (memberNumber != None)
        {
            return;
        }
        var sum = 0;
        foreach (var from in localRecords)
        {
            sum += GoldIn(from);
            TakeAllGold(from, None);
        }
        GiveGold(to, None, sum);
    }

    /// <summary>A member's gold changes by an amount: given when above 0, taken (its absolute value) otherwise.</summary>
    // orig: NetMsg_PCGOLD_, ProcMsgPCGOLD_ (network.c)
    // as the original behaves: applied here, the network only told; its debug line for another player's member is not
    public void ChangeGold(int memberNumber, int amount)
    {
        var member = party[memberNumber]!;
        if (amount > 0)
        {
            GiveGold(member, memberNumber, amount);
        }
        else
        {
            TakeGold(member, memberNumber, amount < 0 ? -amount : amount);
        }
    }

    // orig: NextHurlSlot_ (combat.c); the weapon choice's pouch search for a thrown weapon
    // (items part 2: the seam it was is merged into WeaponChoice.Pouch)
    private int NextThrownSlot(PartyMember member) => (weapons ?? throw Equipment.OutsideTheWorld()).Pouch(member, k => k.Category == ItemKind.Weapon && k.WeaponKind == ItemKind.ThrownWeapon);
}
