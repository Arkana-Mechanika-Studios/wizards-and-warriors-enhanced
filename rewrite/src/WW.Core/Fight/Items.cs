namespace WW.Core.Fight;

/// <summary>Dice: a count, the sides, a bonus.</summary>
/// <param name="Count">How many are rolled.</param>
/// <param name="Sides">Each one's sides.</param>
/// <param name="Bonus">Added to the sum.</param>
// orig: DiceRoll_ (deep6.c); the three ints of an item's damage (semantics/item_instance.csv damage)
public readonly record struct Dice(int Count, int Sides, int Bonus)
{
    /// <summary>The sum of the dice: each die a draw below its sides, plus 1, on the bonus.</summary>
    // orig: DiceRoll_ (deep6.c); as the original behaves; the one copy (the fight's Damage.Roll and party creation's rolls call it)
    public int Roll(GameRandom random)
    {
        var sum = Bonus;
        for (var n = Count; n > 0; n--)
        {
            sum += random.Next(Sides) + 1;
        }
        return sum;
    }
}

/// <summary>A kind of item, as far as the fight reads it (<c>Item[]</c>, 284 bytes a kind).</summary>
// orig: _Item (d6glob.c); the fields OpFight_ (combat.c) and the blow read
public sealed class ItemKind
{
    /// <summary>The kinds of weapon (+0x2E).</summary>
    public const short CloseWeapon = 0, ThrownWeapon = 1, Bow = 2;
    /// <summary>Flag (+0x98): counted in units, a stack.</summary>
    public const short Stacks = 0x10;
    /// <summary>Flag (+0x98): a thrusting weapon has its own thrust animation.</summary>
    public const short Thrusts = 0x20;

    /// <summary>The wear categories (+0x2C).</summary>
    public const short Weapon = 1, Ammunition = 2, Armor = 3, Shield = 4;

    /// <summary>What is worn or wielded (+0x2C): <see cref="Weapon"/>, <see cref="Armor"/>, <see cref="Shield"/>.</summary>
    public short Category;
    /// <summary>The weapon's kind (+0x2E): close, thrown, bow, or none of these.</summary>
    public short WeaponKind;
    /// <summary>The byte at +0x3C: 2 makes a struck NPC react (meaning UNCERTAIN).</summary>
    public byte Provokes;
    /// <summary>How the item is used (the same byte, +0x3C): 1 a plain use, 2 a gift that tells an NPC, 3 a lock pick (meaning UNCERTAIN beyond these).</summary>
    public byte UseKind { get => Provokes; set => Provokes = value; }
    /// <summary>The spell a creature's item of this kind casts (+0x5C), by its external id.</summary>
    public short Spell;
    /// <summary>The durability dice (+0x4C): their most is the item's full condition.</summary>
    public Dice Durability;
    /// <summary>How far it reaches (+0x9C).</summary>
    public int Reach;
    /// <summary>The nearest it can be used at (+0xA0).</summary>
    public int MinimumReach;
    /// <summary>The weapon kind of the ammunition a bow shoots (+0xAA): it matches the ammunition's <see cref="WeaponKind"/>.</summary>
    public short AmmunitionKind;
    /// <summary>The strength it needs (+0xA8).</summary>
    public short StrengthNeeded;
    /// <summary>Its toughness against wear (+0x110), for a creature's item.</summary>
    public short Toughness;
    /// <summary>The skill that wields it (+0x118), 0 none.</summary>
    public short Skill;
    /// <summary>The enchantments a mage or a priest may add to it (+0x11A), a bit per kind (<c>GetItemEnchantFlags_</c>); 0 none.</summary>
    public ushort EnchantKinds;
    /// <summary>The flags (+0x98).</summary>
    public short Flags;
    /// <summary>The attack's style (+0xAC): 0x40 a punch, 0x80 a kick.</summary>
    public byte StyleA;
    /// <summary>More style (+0xAD): 4 a bite, 2 a claw, 8 a stabbing weapon, 0x20 a monster's thrown weapon that comes back.</summary>
    public byte StyleB;
    /// <summary>The damage dice (+0xB0).</summary>
    public Dice Damage;
    /// <summary>Its four special effects (+0xC0).</summary>
    public IReadOnlyList<WeaponSpecial> Specials = [];
    /// <summary>The parry value (+0xBC).</summary>
    public short Parry;
    /// <summary>The enchantment, which the fight calls heft (+0x104).</summary>
    public short Heft;
    /// <summary>The bonus to hit (+0x106).</summary>
    public short HitBonus;
    /// <summary>The armour a worn piece adds to a made creature's shield value (+0x10A; <c>SetMonEquipment_</c>).</summary>
    public short ArmorValue;

    // ---- the fields the inventory rules read ----------------------------------------------------------
    /// <summary>Flag (+0x98): a curse that keeps the member from leaving the party with it (<c>CheckDelPCInventory_</c>; meaning UNCERTAIN).</summary>
    public const short Bound = 1;
    /// <summary>Flag (+0x98): identified from the start (<c>ItemToInv_</c> marks the instance <see cref="InventoryItem.Identified"/>).</summary>
    public const short KnownAtOnce = 2;
    /// <summary>Flag (+0x98): an item for both hands.</summary>
    public const short TwoHanded = 0x40;
    /// <summary>Flag (+0x98): magical; a worn one changes the member's look (meaning UNCERTAIN beyond the tests that read it).</summary>
    public const short Enchanted = 0x200;
    /// <summary>Flag (+0x98): one charge only (<c>GetItemCharges_</c> gives 1 without rolling).</summary>
    public const short SingleCharge = 0x400;
    /// <summary>Flag (+0x98): worn alone in its place (<c>CheckEquipItem_</c> refuses it beside another of the flag; meaning UNCERTAIN).</summary>
    public const short Exclusive = 0x4000;
    /// <summary>Flag (+0x98, the byte at +0x99 bit 0x20): the kind is neither enchanted nor blessed in a shop (<c>BasicEnchantOK_</c>; meaning UNCERTAIN beyond that).</summary>
    public const short NoShopEnchanting = 0x2000;
    /// <summary>The highest flag bit (+0x98): <c>GetValidEquipSlots_</c> and <c>CheckEquipItem_</c> keep such a weapon out of the hands.</summary>
    public const short Unwieldy = unchecked((short)0x8000);
    /// <summary>The types (+0x2C) the inventory rules name.</summary>
    public const short Jewelry = 5, Gold = 12, Resource = 13, Wand = 10, Clothing = 14, Book = 15;

    /// <summary>The name as the file holds it (+0x00, 22 bytes): an instance copies it up to its first NUL.</summary>
    public byte[] Name = new byte[InventoryItem.NameSize];
    /// <summary>The name shown before the item is identified (+0x16, 22 bytes).</summary>
    public byte[] UnknownName = new byte[InventoryItem.NameSize];
    /// <summary>The icon (+0x30): its size on the pack's grid is the icon table's.</summary>
    public short Icon;
    /// <summary>The weight of one (+0x32).</summary>
    public short Weight;
    /// <summary>The kind of invocation (+0x34): what using the item does.</summary>
    public byte InvokeKind;
    /// <summary>The invocation's parameter (+0x35): a spell, a skill or a trait.</summary>
    public byte InvokeParameter;
    /// <summary>What the invocation uses up (+0x36).</summary>
    public short InvokeConsumes;
    /// <summary>The price (+0x58).</summary>
    public int Price;
    /// <summary>The message the item's text is (+0x6C), 0 none: the item box offers to read it.</summary>
    public int TextId;
    /// <summary>The charge dice (+0x60).</summary>
    public Dice Charges;
    /// <summary>Who may not use it (+0x70): a bit per race (0..9), per class (10 + class), per sex (25 + sex), per age band (27 + band; meaning UNCERTAIN).</summary>
    public uint Restrictions;
    /// <summary>Cursed (+0x74): 1 marks a worn instance cursed.</summary>
    public byte Cursed;
    /// <summary>The curse's effect (+0x75).</summary>
    public byte CurseEffect;
    /// <summary>The curse's ticks (+0x76).</summary>
    public short CurseTicks;
    /// <summary>The second of the two words after the damage (+0xBE): an instance copies it.</summary>
    public short Guard;
    /// <summary>The resistance bonus per kind of harm (+0xF0, 16 bytes, percent).</summary>
    public byte[] Resistances = new byte[InventoryItem.ResistanceCount];
    /// <summary>The penalty (+0x108).</summary>
    public short Penalty;
    /// <summary>The armour class (+0x10A).</summary>
    public short ArmorClass;
    /// <summary>The regeneration bonus (+0x10C).</summary>
    public short Regeneration;
    /// <summary>The costume a worn one gives (+0x112).</summary>
    public short Costume;
    /// <summary>The model (+0x114).</summary>
    public short Model;
}

/// <summary>An item a party member carries (86 bytes), as far as the fight reads it.</summary>
// orig: _pc (d6glob.c); the record's items at +0x298 (semantics/item_instance.csv)
public sealed class InventoryItem
{
    /// <summary>The kind (+0): 0 none.</summary>
    public short Id;
    /// <summary>Flag (+4): worn or wielded.</summary>
    public const byte Equipped = 1;
    /// <summary>Flag (+4): enchanted, its blows are magical.</summary>
    public const byte Magical = 0x20;

    /// <summary>The condition (+2): wear takes it down.</summary>
    public short Condition;
    /// <summary>The flags' low byte (+4).</summary>
    public byte Flags;
    /// <summary>Its toughness against wear (+0x4C).</summary>
    public short Toughness;
    /// <summary>Charges or the size of a stack (+6).</summary>
    public int Charges;
    /// <summary>The damage dice (+0x22), copied from the kind.</summary>
    public Dice Damage;
    /// <summary>The parry value (+0x2E).</summary>
    public short Parry;
    /// <summary>The enchantment, which the fight calls heft (+0x42).</summary>
    public short Heft;
    /// <summary>The bonus to hit (+0x44).</summary>
    public short HitBonus;
    /// <summary>The spell the item casts (+0x20), by its external id; 0 none.</summary>
    public short Spell;

    // ---- the rest of the 86 bytes, so that an instance is whole ------------------------------------------
    /// <summary>The size of the name (+0x0A).</summary>
    public const int NameSize = 22;
    /// <summary>The kinds of harm a resistance is kept for.</summary>
    public const int ResistanceCount = 16;
    /// <summary>The bytes after the toughness (+0x4E..+0x55): no rule names them; <c>ItemToInv_</c> clears the byte at +0x4F.</summary>
    public const int TailSize = 8;
    /// <summary>Flag (+4): cursed, found out when worn.</summary>
    public const byte CursedWorn = 2;
    /// <summary>Flag (+4): the member knows what it is.</summary>
    public const byte Identified = 4;
    /// <summary>Flag (+4): one of a kind; it stacks only with an equal one (its 76 bytes from the name on must match).</summary>
    public const byte Unique = 8;

    /// <summary>The flags' high byte (+5).</summary>
    public byte FlagsHigh;
    /// <summary>The name (+0x0A), copied from the kind.</summary>
    public byte[] Name = new byte[NameSize];
    /// <summary>The second of the two words after the damage (+0x30), copied from the kind.</summary>
    public short Guard;
    /// <summary>The resistance bonus per kind of harm (+0x32, percent), copied from the kind.</summary>
    public byte[] Resistances = new byte[ResistanceCount];
    /// <summary>The penalty (+0x46).</summary>
    public short Penalty;
    /// <summary>The armour class (+0x48).</summary>
    public short ArmorClass;
    /// <summary>The regeneration bonus (+0x4A).</summary>
    public short Regeneration;
    /// <summary>The bytes after the toughness (+0x4E..+0x55).</summary>
    public byte[] Tail = new byte[TailSize];

    // the pouch key's place in the tail: +0x52..+0x55, which no rule of the original reads or writes (semantics/item_instance.csv, unknown_4e)
    private const int PouchKeyInTail = 4;

    /// <summary>
    /// A pouch's key (+0x52, the tail's last four bytes, little-endian): ours, not the original's; 0 for an empty pouch and every other item. The record's
    /// copies carry it wherever the item goes (Items.PouchContents).
    /// </summary>
    // new: not in the original
    public uint PouchKey
    {
        get => (uint)(Tail[PouchKeyInTail] | (Tail[PouchKeyInTail + 1] << 8) | (Tail[PouchKeyInTail + 2] << 16) | (Tail[PouchKeyInTail + 3] << 24));
        set
        {
            for (var i = 0; i < sizeof(uint); i++)
            {
                Tail[PouchKeyInTail + i] = (byte)(value >> (8 * i));
            }
        }
    }

    /// <summary>Whether the 76 bytes from the name on equal another's (the original's compare of a unique item before it stacks).</summary>
    // orig: GiveItemToPC_ (townsmit.c); its repe cmpsb of 0x4C bytes from +0x0A
    public bool SameMake(InventoryItem other) =>
        Name.AsSpan().SequenceEqual(other.Name) && Spell == other.Spell && Damage == other.Damage && Parry == other.Parry && Guard == other.Guard
        && Resistances.AsSpan().SequenceEqual(other.Resistances) && Heft == other.Heft && HitBonus == other.HitBonus && Penalty == other.Penalty
        && ArmorClass == other.ArmorClass && Regeneration == other.Regeneration && Toughness == other.Toughness && Tail.AsSpan().SequenceEqual(other.Tail);

    /// <summary>Makes this instance a copy of another, all 86 bytes.</summary>
    // orig: GiveItemToPC_ (townsmit.c); its movsd of 0x56 bytes
    public void CopyFrom(InventoryItem from)
    {
        Id = from.Id; Condition = from.Condition; Flags = from.Flags; FlagsHigh = from.FlagsHigh; Charges = from.Charges;
        from.Name.CopyTo(Name, 0); Spell = from.Spell; Damage = from.Damage; Parry = from.Parry; Guard = from.Guard;
        from.Resistances.CopyTo(Resistances, 0); Heft = from.Heft; HitBonus = from.HitBonus; Penalty = from.Penalty; ArmorClass = from.ArmorClass;
        Regeneration = from.Regeneration; Toughness = from.Toughness; from.Tail.CopyTo(Tail, 0);
    }

    /// <summary>Empties the instance: all 86 bytes zero.</summary>
    // orig: ItemToInv_ (townsmit.c); its memset of 0x56 bytes
    public void Clear() => CopyFrom(new InventoryItem());

    /// <summary>A copy of the item as it lies in the record (a theft hands it on before the slot is cleared).</summary>
    // orig: ExecSteal_ (combat.c); its memcpy of the 86 bytes
    public InventoryItem Copy()
    {
        var copy = new InventoryItem();
        copy.CopyFrom(this);
        return copy;
    }
}
