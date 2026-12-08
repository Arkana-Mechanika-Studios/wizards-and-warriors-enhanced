namespace WW.Content.Records;

/// <summary>The class of an item (what slots it fits and how it is used).</summary>
// orig: ItemBoxText_ (pcinvent.c), CheckEquipItem_ (pcinvent.c); the numbers are the file's, the names come from D6STRING 9400
public enum ItemType : short
{
    /// <summary>Special / unclassified.</summary>
    Special = 0,
    /// <summary>Weapon (subtype: hand, throwing, ranged).</summary>
    Weapon = 1,
    /// <summary>Ammunition (subtype: arrow, bolt).</summary>
    Ammo = 2,
    /// <summary>Armour (subtype: body, leg, head, hand, foot, helm).</summary>
    Armor = 3,
    /// <summary>Shield.</summary>
    Shield = 4,
    /// <summary>Jewelry (ring, amulet, bracelet, other).</summary>
    Jewelry = 5,
    /// <summary>Scroll.</summary>
    Scroll = 6,
    /// <summary>Potion.</summary>
    Potion = 7,
    /// <summary>Powder.</summary>
    Powder = 8,
    /// <summary>Key.</summary>
    Key = 9,
    /// <summary>Book or tome.</summary>
    Book = 10,
    /// <summary>Food.</summary>
    Food = 11,
    /// <summary>Gold coins.</summary>
    Gold = 12,
    /// <summary>Storage (bags, resources).</summary>
    Storage = 13,
    /// <summary>Light source.</summary>
    Light = 14,
    /// <summary>Musical instrument.</summary>
    Instrument = 15,
}

/// <summary>Per-item behaviour bits.</summary>
// orig: ItemBoxText_ (pcinvent.c), CheckEquipItem_ (pcinvent.c); bit meanings from the SDK, high confidence unless noted
[Flags]
public enum ItemFlags : ushort
{
    /// <summary>No flag.</summary>
    None = 0,
    /// <summary>Quest / plot item.</summary>
    Quest = 0x0001,
    /// <summary>Always identified.</summary>
    AlwaysIdentified = 0x0002,
    /// <summary>Stackable (charges field is the quantity).</summary>
    Stackable = 0x0010,
    /// <summary>Weapon for the off hand.</summary>
    OffHandWeapon = 0x0020,
    /// <summary>Two-handed.</summary>
    TwoHanded = 0x0040,
    /// <summary>Missile with special collision (the original's returning weapons).</summary>
    MissileSpecialCollision = 0x0080,
    /// <summary>Shows a model on the wearer.</summary>
    ShowsModel = 0x0200,
    /// <summary>Charges are rolled at creation.</summary>
    RandomCharges = 0x0400,
    /// <summary>Cannot be sold.</summary>
    NotSellable = 0x0800,
    /// <summary>Cannot be stolen.</summary>
    Unstealable = 0x1000,
    /// <summary>Cannot be enchanted.</summary>
    NotEnchantable = 0x2000,
    /// <summary>Helm / armour equip conflict check (UNCERTAIN).</summary>
    HelmConflictCheck = 0x4000,
    /// <summary>Can only go in the off hand.</summary>
    OffHandOnly = 0x8000,
}

/// <summary>Who may NOT use an item (a set bit excludes that clan, role, gender or alignment).</summary>
// orig: IsItemUsableByPC_ (pcinvent.c); clan names D6STRING 1300, role names D6STRING 1400
[Flags]
public enum ItemRestrictions : uint
{
    /// <summary>No restriction.</summary>
    None = 0,
    /// <summary>Human excluded.</summary>
    Human = 1u << 0,
    /// <summary>Elf excluded.</summary>
    Elf = 1u << 1,
    /// <summary>Dwarf excluded.</summary>
    Dwarf = 1u << 2,
    /// <summary>Gnome excluded.</summary>
    Gnome = 1u << 3,
    /// <summary>Pixie excluded.</summary>
    Pixie = 1u << 4,
    /// <summary>Omphaaz excluded.</summary>
    Omphaaz = 1u << 5,
    /// <summary>Whiskah excluded.</summary>
    Whiskah = 1u << 6,
    /// <summary>Gourk excluded.</summary>
    Gourk = 1u << 7,
    /// <summary>Ratling excluded.</summary>
    Ratling = 1u << 8,
    /// <summary>Lizzord excluded.</summary>
    Lizzord = 1u << 9,
    /// <summary>Warrior excluded.</summary>
    Warrior = 1u << 10,
    /// <summary>Wizard excluded.</summary>
    Wizard = 1u << 11,
    /// <summary>Priest excluded.</summary>
    Priest = 1u << 12,
    /// <summary>Rogue excluded.</summary>
    Rogue = 1u << 13,
    /// <summary>Ranger excluded.</summary>
    Ranger = 1u << 14,
    /// <summary>Bard excluded.</summary>
    Bard = 1u << 15,
    /// <summary>Samurai excluded.</summary>
    Samurai = 1u << 16,
    /// <summary>Paladin excluded.</summary>
    Paladin = 1u << 17,
    /// <summary>Barbarian excluded.</summary>
    Barbarian = 1u << 18,
    /// <summary>Monk excluded.</summary>
    Monk = 1u << 19,
    /// <summary>Ninja excluded.</summary>
    Ninja = 1u << 20,
    /// <summary>Warlock excluded.</summary>
    Warlock = 1u << 21,
    /// <summary>Assassin excluded.</summary>
    Assassin = 1u << 22,
    /// <summary>Zenmaster excluded.</summary>
    Zenmaster = 1u << 23,
    /// <summary>Valkyrie excluded.</summary>
    Valkyrie = 1u << 24,
    /// <summary>Male characters excluded.</summary>
    Male = 1u << 25,
    /// <summary>Female characters excluded.</summary>
    Female = 1u << 26,
    /// <summary>Evil alignment excluded.</summary>
    Evil = 1u << 27,
    /// <summary>Neutral alignment excluded.</summary>
    Neutral = 1u << 28,
    /// <summary>Good alignment excluded.</summary>
    Good = 1u << 29,
}

/// <summary>Which enchantments an item accepts.</summary>
// orig: GetItemEnchantFlags_ (pcinvent.c), BasicEnchantOK_ (pcinvent.c)
[Flags]
public enum EnchantmentMask : ushort
{
    /// <summary>None allowed.</summary>
    None = 0,
    /// <summary>Zap.</summary>
    Zap = 1 << 0,
    /// <summary>Flamestrike.</summary>
    Flamestrike = 1 << 1,
    /// <summary>Iceball.</summary>
    Iceball = 1 << 2,
    /// <summary>Protection from fire.</summary>
    ProtectFire = 1 << 3,
    /// <summary>Protection from ice.</summary>
    ProtectIce = 1 << 4,
    /// <summary>Protection from magic.</summary>
    ProtectMagic = 1 << 5,
    /// <summary>To-hit bonus.</summary>
    Hit = 1 << 6,
    /// <summary>Damage bonus.</summary>
    Damage = 1 << 7,
    /// <summary>Toughness.</summary>
    Toughness = 1 << 8,
    /// <summary>Armour bonus.</summary>
    Armor = 1 << 9,
    /// <summary>Regeneration.</summary>
    Regenerate = 1 << 10,
    /// <summary>Special attack.</summary>
    Special = 1 << 11,
    /// <summary>Recharge.</summary>
    Recharge = 1 << 12,
}
