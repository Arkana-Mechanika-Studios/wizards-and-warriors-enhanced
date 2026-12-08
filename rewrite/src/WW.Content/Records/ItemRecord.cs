namespace WW.Content.Records;

/// <summary>One item kind from D6ITEM.DAT. Numbers are 1-based record ids; weights are in tenths of a pound; ranges in world units.</summary>
// orig: LoadItems_ (deep6.c), ItemToInv_ (townsmit.c), ItemBoxText_ (pcinvent.c)
public sealed record ItemRecord
{
    /// <summary>Record number (1-based), the id used by object lists, treasure and shops.</summary>
    public required int Id { get; init; }

    /// <summary>All 284 bytes of the record as read. Fields that are not decoded (editor-only or unknown) live only here.</summary>
    public required ReadOnlyMemory<byte> RecordBytes { get; init; }

    /// <summary>Identified name (natural attacks: the verb phrase, "$" is the target).</summary>
    public required string Name { get; init; }

    /// <summary>Name while unidentified (natural attacks: the attack name).</summary>
    public required string UnidentifiedName { get; init; }

    /// <summary>Item class.</summary>
    public required ItemType Type { get; init; }

    /// <summary>Class-specific sub-kind (weapon: 0 hand 1 throwing 2 ranged; ammo: 1 arrow 2 bolt; armour: 0 body .. 5 helm; jewelry: 0 ring .. 3 other).</summary>
    public required short Subtype { get; init; }

    /// <summary>Inventory icon number (the exe's icon table, 246 entries).</summary>
    public required short Icon { get; init; }

    /// <summary>Weight in tenths of a pound.</summary>
    public required short Weight { get; init; }

    /// <summary>Book effect: 1 ability +1, 2 skill +100, 3 give trait, 4 learn spell; 0 none.</summary>
    public required byte InvokeKind { get; init; }

    /// <summary>Ability, skill, trait or spell number the book effect applies to.</summary>
    public required byte InvokeParameter { get; init; }

    /// <summary>Non-zero: the item is used up after invoking.</summary>
    public required short InvokeConsumes { get; init; }

    /// <summary>0 not usable, 1 usable, 2 give/show to NPC, 3 lock pick.</summary>
    public required byte UseMode { get; init; }

    /// <summary>Durability dice (0 = never wears).</summary>
    public required DiceRoll Durability { get; init; }

    /// <summary>Base price (per unit for stackables).</summary>
    public required int Price { get; init; }

    /// <summary>Spell cast on use (&gt;= 1000: special power); 0 none.</summary>
    public required short Spell { get; init; }

    /// <summary>Charges or quantity rolled at creation.</summary>
    public required DiceRoll Charges { get; init; }

    /// <summary>Text-pack id shown by the READ option; 0 none.</summary>
    public required int ReadTextId { get; init; }

    /// <summary>Who may not use the item.</summary>
    public required ItemRestrictions Restrictions { get; init; }

    /// <summary>Non-zero: the item is cursed and sticks when equipped.</summary>
    public required byte Cursed { get; init; }

    /// <summary>Curse effect (1 = drains 1 hit point every <see cref="CurseTicks"/>); medium confidence.</summary>
    public required byte CurseEffect { get; init; }

    /// <summary>Curse period.</summary>
    public required short CurseTicks { get; init; }

    /// <summary>Unknown 16-bit value at +0x96 (1 or 2 on 35 items; never read by the game, UNCERTAIN).</summary>
    public required ushort Reserved96 { get; init; }

    /// <summary>Behaviour bits.</summary>
    public required ItemFlags Flags { get; init; }

    /// <summary>Weapons: maximum range; helms: helm index into D6HELM; body armour: player costume.</summary>
    public required int Range { get; init; }

    /// <summary>Minimum range for missile weapons.</summary>
    public required int MinimumRange { get; init; }

    /// <summary>Unknown 32-bit value at +0xA4 (1280 on 20 items, UNCERTAIN).</summary>
    public required int ReservedA4 { get; init; }

    /// <summary>Minimum strength (lock picks: the pick bonus).</summary>
    public required short MinimumStrength { get; init; }

    /// <summary>Launchers: ammo subtype required (1 arrow, 2 bolt).</summary>
    public required short AmmoType { get; init; }

    /// <summary>0x40/0x80: unarmed kung-fu attack (medium confidence).</summary>
    public required byte AttackFlags { get; init; }

    /// <summary>2 natural attack, 4 alternate animation, 8 thrust animations, 0x10 damage scales with level, 0x20 no use/charges (medium confidence).</summary>
    public required byte AttackFlags2 { get; init; }

    /// <summary>Damage dice.</summary>
    public required DiceRoll Damage { get; init; }

    /// <summary>Two extra damage values copied to the inventory instance (meaning unknown, 0..4).</summary>
    public required IReadOnlyList<short> DamageExtra { get; init; }

    /// <summary>Four special attack slots.</summary>
    public required IReadOnlyList<SpecialAttack> SpecialAttacks { get; init; }

    /// <summary>Resistance bonus in percent for the 16 resist types (Magic, Fire, Mind, Paralysis, Death, Petrification, Cold, Wind, Earth, Poison, Elements, Dispel, Silence, Light, Charm, Mavin).</summary>
    public required IReadOnlyList<byte> Resistances { get; init; }

    /// <summary>Enchantment level (+N).</summary>
    public required short Enchantment { get; init; }

    /// <summary>To-hit bonus.</summary>
    public required short HitBonus { get; init; }

    /// <summary>Penalty value, negative on heavy armour (copied to the instance; medium confidence).</summary>
    public required short Penalty { get; init; }

    /// <summary>Armour class bonus (shields: rating).</summary>
    public required short ArmorClass { get; init; }

    /// <summary>Regeneration bonus.</summary>
    public required short Regeneration { get; init; }

    /// <summary>Unknown 16-bit value at +0x10E (UNCERTAIN).</summary>
    public required short Reserved10E { get; init; }

    /// <summary>Toughness in percent (damage resistance of the item itself).</summary>
    public required short Toughness { get; init; }

    /// <summary>Player body / robe texture set (40..43 are robes).</summary>
    public required short Costume { get; init; }

    /// <summary>Index into the exe's item model table (below 240).</summary>
    public required short Model { get; init; }

    /// <summary>Skill used (1 Sword .. 9 Shield).</summary>
    public required short Skill { get; init; }

    /// <summary>Enchantments the item accepts.</summary>
    public required EnchantmentMask AllowedEnchantments { get; init; }
}
