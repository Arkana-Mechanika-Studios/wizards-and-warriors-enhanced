using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Items;

namespace WW.Core.Composition;

/// <summary>
/// The party's inventory in the walk: the members' records with their 78 items from the save, and items part 1's rules over them
/// (<see cref="Inventory"/>, <see cref="Equipment"/>, <see cref="ChargeRules"/>, <see cref="KeyRules"/>). This is the one place they are composed, so that
/// a change of the item rules' composition changes only this file (items part 2 moved the carrier's fields onto <see cref="PartyMember"/>). The seams the rules call are answered here:
/// the network's are no-ops in single play, the item objects in the world and the member's look are labelled stand-ins.
/// </summary>
/// <remarks>
/// The members' item fields (gold, alignment, body weight, ratings, resistances, spells known, the most hit points and mana) are <see cref="PartyMember"/>'s since
/// items part 2; they are what the save's reader fills (fields it does not read yet start at 0).
/// </remarks>
// new: the walk's composition of WW.Core.Items
public sealed class WalkInventory : IInventorySeams, IKeySeams, IItemSpellSeams, IChargeSeams
{
    private const int NoSlot = -1;

    private readonly Levels _levels;
    private readonly CreatureTable _table;

    /// <summary>Composes the rules over the walk's party records, item kinds and tables.</summary>
    /// <param name="party">The walk's party records (the save's, with their items).</param>
    /// <param name="kinds">The item kinds (D6ITEM.DAT, every field the item rules read).</param>
    /// <param name="icons">The pack's icon sizes (the EXE's <c>_icondata</c>).</param>
    /// <param name="spells">The spells' places (the EXE's <c>_gSpellData</c>).</param>
    /// <param name="table">The creature table.</param>
    /// <param name="random">The world's random numbers.</param>
    /// <param name="dice">The fight's dice (an item's rolled charges and scores, <c>RollDice_</c>).</param>
    /// <param name="spellRules">The fight's spell rules (an item's spell, <c>SpellRules.ItemSpell</c>).</param>
    /// <param name="levels">The level rules (an item's spell level test).</param>
    /// <param name="weapons">The fight's weapon choice (a pouch's next slot, re-quivering after a stack is spent, a creature's hands).</param>
    public WalkInventory(Party party, IReadOnlyList<ItemKind> kinds, IReadOnlyList<IconSize> icons, IReadOnlyList<SpellPlace> spells, CreatureTable table, GameRandom random,
        Damage dice, SpellRules spellRules, WeaponChoice weapons, Levels levels)
    {
        _levels = levels;
        _table = table;
        Kinds = kinds;
        Members = new PartySlots(party);
        Maker = new ItemMaker(kinds, dice.Roll);
        Equipment = new Equipment(Maker, icons, spells, spellRules, this);
        Inventory = new Inventory(Maker, Equipment, icons, Members, weapons, random, this);
        Charges = new ChargeRules(kinds, table, Members, Inventory, weapons, random, this);
        Keys = new KeyRules(kinds, Members, table, this, this);
    }

    /// <summary>The item kinds the rules read.</summary>
    public IReadOnlyList<ItemKind> Kinds { get; }

    /// <summary>Each member's record; null for an empty slot. The party's own slots, so a member a session's player brings in later is read too.</summary>
    public IReadOnlyList<PartyMember?> Members { get; }

    /// <summary>Making an item of a kind, its charges and scores rolled.</summary>
    public ItemMaker Maker { get; }

    /// <summary>Where an item that does not fit goes (dropped in the world where the member stands); null: it is lost.</summary>
    public Action<int, int, bool, InventoryItem>? Dropping { get; set; }

    /// <summary>The pack: finding, giving, taking, gold.</summary>
    public Inventory Inventory { get; }

    /// <summary>Who may use and wear what.</summary>
    public Equipment Equipment { get; }

    /// <summary>Spending a thrown or shot item: the fight reaches it through the walk's seams (<c>DepletePCCharges_</c>, <c>DepleteMONCharges_</c>).</summary>
    public ChargeRules Charges { get; }

    /// <summary>Keys and the quest items' scores.</summary>
    public KeyRules Keys { get; }

    /// <summary>The member's lines about a key, oldest first (each also said: <see cref="MemberTalk"/>).</summary>
    public List<(int Member, KeyTalk Line)> Talked { get; } = [];

    /// <summary>The first pack slot of the member holding an item of the kind, or -1 (also for an empty party slot).</summary>
    // orig: PCHaveItem_ (townsmit.c); C# (Inventory.Find)
    public int Find(int member, int kind) => (uint)member < Members.Count && Members[member] is { } c ? Inventory.Find(c, kind) : NoSlot;

    /// <summary>
    /// The arming key: the member is given the first bow of the kinds that has ammunition, worn (slot 66), and a stack of its arrows in the first pouch
    /// (slot 68) with the count given, then wears them (<c>ReEquip_</c>). STAND-IN(-): the inventory screen, where the player drags them there. The kinds, or
    /// -1 and
    /// -1 when there is no such pair or the member is not in the party.
    /// </summary>
    // new: STAND-IN(-): the inventory screen's drag into the worn and pouch slots (out of the walk's scope); the wearing is ReEquip_ (pccreate.c) through
    // Equipment.Wear
    public (int Bow, int Arrow) ArmWithBow(int member, int arrows)
    {
        if ((uint)member >= Members.Count || Members[member] is not { } m)
        {
            return (-1, -1);
        }
        for (var bow = 1; bow < Kinds.Count; bow++)
        {
            var k = Kinds[bow];
            if (k.Category != ItemKind.Weapon || k.WeaponKind != ItemKind.Bow)
            {
                continue;
            }
            for (var arrow = 1; arrow < Kinds.Count; arrow++)
            {
                if (Kinds[arrow].Category == ItemKind.Ammunition && Kinds[arrow].WeaponKind == k.AmmunitionKind)
                {
                    Put(m, WornBowSlot, bow, 1);
                    Put(m, FirstPouchSlot, arrow, arrows);
                    Equipment.Wear(m);
                    return (bow, arrow);
                }
            }
        }
        return (-1, -1);
    }

    private const int WornBowSlot = 66, FirstPouchSlot = 68;

    // an item of a kind made whole in a slot (ItemMaker), its count set
    private void Put(PartyMember member, int slot, int kind, int count)
    {
        member.Items[slot].CopyFrom(new InventoryItem());
        Maker.Make(member.Items[slot], kind, MakeMode.Whole);
        member.Items[slot].Charges = count;
    }

    /// <summary>The scores an event gives the item in a member's slot, in <c>SetItemStats_</c>'s argument order.</summary>
    // orig: SetItemStats_ (events.c)
    // its arguments: the member, the slot, the spell, the damage dice's count, sides and bonus, the enchantment, the bonus
    // to hit, the charges; C# (KeyRules.SetStats)
    public void SetItemStats(int member, int slot, int spell, int count, int sides, int bonus, int enchantment, int hitBonus, int charges) =>
        Keys.SetStats(member, slot, spell, new Dice(count, sides, bonus), enchantment, hitBonus, charges);

    // ---- IInventorySeams ----

    /// <inheritdoc/>
    /// <remarks>Single play: no other player to tell.</remarks>
    public void TellItem(int member, int slot)
    {
    }

    /// <inheritdoc/>
    /// <remarks>Dropped in the world (<see cref="Dropping"/>, <c>NetMsg_DROPITEM_</c>'s path); lost where none is set.</remarks>
    public void DropInWorld(int kind, int member, bool lifted, InventoryItem item) => Dropping?.Invoke(kind, member, lifted, item);

    /// <inheritdoc/>
    /// <remarks>Single play: the one player is in the world.</remarks>
    public bool LocalPlayerInWorld() => true;

    /// <inheritdoc/>
    /// <remarks>Single play: this machine keeps every member's sheet.</remarks>
    public bool KeepsSheet(int member) => true;

    /// <inheritdoc/>
    // orig: ProcMsgZEROINVITEM_ (network.c); the member's creature takes the record's armour class and shield rating (+0x206, +0x208)
    public void CopyArmorToCreature(int member, short armorClass, short shieldRating)
    {
        _table[member].ArmorClass = armorClass;
        _table[member].ShieldValue = shieldRating;
    }

    /// <inheritdoc/>
    /// <remarks>STAND-IN(ResetWeaponAttach_): the hands' item objects are not drawn in the walk.</remarks>
    public void ResetWeaponObject(int member, int kind)
    {
    }

    /// <inheritdoc/>
    /// <remarks>STAND-IN(GraphObj_UnAttachObject_, GraphObj_Free_): the hands' item objects are not drawn in the walk.</remarks>
    public void DetachItemObject(int member, int place)
    {
    }

    /// <inheritdoc/>
    /// <remarks>STAND-IN(SetPCCostume_): the rules hang no item objects on the members' bodies; the drawn bodies and the left box are dressed from the sheets by the scene (WW.Runner MemberDress).</remarks>
    public void Redress(int member)
    {
    }

    // ---- IKeySeams ----

    /// <summary>A member's own numbered line, with a text for its '$' (empty none), to the dialog window (<see cref="WalkWorld.MemberTalk"/>), set by the walk.</summary>
    public Action<int, int, string>? MemberTalk { get; set; }

    /// <inheritdoc/>
    /// <remarks>The line is noted in <see cref="Talked"/> and said.</remarks>
    // orig: NetMsg_PCTALK_ (network.c); C# (WalkWorld.MemberTalk)
    public void Talk(int member, KeyTalk line)
    {
        Talked.Add((member, line));
        MemberTalk?.Invoke(member, (int)line, "");
    }

    // ---- IItemSpellSeams ----

    /// <inheritdoc/>
    // orig: SpellLevelTest_ (pccreate.c); C# (Levels.SpellLevel), asked with the spell's school
    public int HighestSpellLevel(PartyMember member, int school) => _levels.SpellLevel(member, school);

    /// <inheritdoc/>
    /// <remarks>The item rules always name a school (<see cref="Equipment"/>); no member can learn a spell of no school.</remarks>
    public int HighestSpellLevel(PartyMember member) => 0;

    // ---- IChargeSeams ----

    /// <inheritdoc/>
    /// <remarks>Single play: the one player is this machine's and in the world, so a member's readying is applied here.</remarks>
    public bool ReadiesHere(int member) => true;

    // new: the party's slots as the item rules read them (gPC's six records): the party itself, not a copy of the records at the world's build
    private sealed class PartySlots(Party party) : IReadOnlyList<PartyMember?>
    {
        public int Count => Party.Size;

        public PartyMember? this[int index] => party[index];

        public IEnumerator<PartyMember?> GetEnumerator() => Enumerable.Range(0, Party.Size).Select(i => party[i]).GetEnumerator();

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
