namespace WW.Content.Records;

/// <summary>Monster appearance and equipment flags (record byte +0x130; medium confidence, meanings inferred from the records that set them).</summary>
// orig: SetMonEquipment_ (monster.c), SegRead_SetMonAttachments_ (segwrite.c)
[Flags]
public enum MonsterBodyFlags : byte
{
    /// <summary>None.</summary>
    None = 0,
    /// <summary>Humanoid hair.</summary>
    HumanoidHair = 0x01,
    /// <summary>Hood or hat hair.</summary>
    HoodHair = 0x02,
    /// <summary>Animal.</summary>
    Animal = 0x08,
    /// <summary>Rogue.</summary>
    Rogue = 0x20,
    /// <summary>Zombie.</summary>
    Zombie = 0x40,
}

/// <summary>Monster movement and model flags (record byte +0x131; the original reads it as byte 305).</summary>
// orig: InitMONSToMonster_ (monster.c), LoadMonsterGFX_ (monster.c), MonsterUpdateMON_ (monster.c)
[Flags]
public enum MonsterMovementFlags : byte
{
    /// <summary>None.</summary>
    None = 0,
    /// <summary>Flyer (bat).</summary>
    Flyer = 0x01,
    /// <summary>Mount (horse, trolley).</summary>
    Mount = 0x02,
    /// <summary>Translucent.</summary>
    Translucent = 0x04,
    /// <summary>Swimmer.</summary>
    Swimmer = 0x08,
    /// <summary>Has eyes.</summary>
    Eyes = 0x10,
    /// <summary>Amphibian.</summary>
    Amphibian = 0x20,
    /// <summary>Ship (a BSP rotating object).</summary>
    Ship = 0x40,
    /// <summary>Shipwreck.</summary>
    Shipwreck = 0x80,
}

/// <summary>Monster special-case flags (record byte +0x132; the original reads it as byte 306).</summary>
// orig: InitMONSToMonster_ (monster.c), MonsterEntry_ (monster.c)
[Flags]
public enum MonsterSpecialFlags : byte
{
    /// <summary>None.</summary>
    None = 0,
    /// <summary>Raft.</summary>
    Raft = 0x01,
    /// <summary>Big flyer (two bits, 2 and 4).</summary>
    BigFlyer = 0x06,
    /// <summary>May be placed in "hold" (ambush) mode.</summary>
    CanHold = 0x08,
    /// <summary>Ambient critter: no difficulty scaling, idle animations.</summary>
    AmbientCritter = 0x10,
    /// <summary>Unique monster.</summary>
    Unique = 0x40,
}

/// <summary>One equipment roll of a monster: what kind of slot, the chance and the item.</summary>
/// <param name="Kind">1 main weapon, 2 off-hand weapon, 6 missile weapon, others attachments; 0 = empty entry.</param>
/// <param name="ChancePercent">Chance in percent that the item is given.</param>
/// <param name="ItemId">D6ITEM record number.</param>
// orig: MakeMonAttachList_ (monster.c), GetMonWeaponType_ (monster.c)
public readonly record struct MonsterEquipment(byte Kind, byte ChancePercent, short ItemId);

/// <summary>One monster kind from D6MONS.DAT (record size 0x154 = 340 bytes, 372 records in the shipped game).</summary>
// orig: MonRec_Load_ (monster.c), InitMONSToMonster_ (monster.c)
public sealed record MonsterRecord
{
    /// <summary>Record number (1-based), the id used by object lists (M###) and scripts.</summary>
    public required int Id { get; init; }

    /// <summary>All 340 bytes of the record as read. Fields that are not decoded live only here.</summary>
    public required ReadOnlyMemory<byte> RecordBytes { get; init; }

    /// <summary>Display name (21 characters at most).</summary>
    public required string Name { get; init; }

    /// <summary>Creature class (0 animal, 1 humanoid, 2/3 undead, 4 vampire, 5 lycanthrope, 6 demon, 7 dragon, 8 insect/serpent, 9 slime, 10 plant, 11 fish, 12 invulnerable, 13 construct, 14 spirit, 15 object); medium confidence.</summary>
    public required short CreatureClass { get; init; }

    /// <summary>NPC id (D6NPC record); non-zero makes the monster a talking NPC.</summary>
    public required short NpcId { get; init; }

    /// <summary>0 male, 1 female.</summary>
    public required short Gender { get; init; }

    /// <summary>Clan / race 0..9 (Human .. Lizzord).</summary>
    public required short Clan { get; init; }

    /// <summary>Role 0..14 (Warrior .. Valkyrie).</summary>
    public required short Role { get; init; }

    /// <summary>Alignment 0..99 (divided by 33: 0 evil, 1 neutral, 2 good).</summary>
    public required short Alignment { get; init; }

    /// <summary>Unknown 16-bit value at +0x22 (0 or 50, never read; UNCERTAIN).</summary>
    public required short Reserved22 { get; init; }

    /// <summary>Mass for knock-back and pushing.</summary>
    public required short Weight { get; init; }

    /// <summary>Unknown 16-bit value at +0x26 (128..2048, perhaps a radius; never read; UNCERTAIN).</summary>
    public required short Reserved26 { get; init; }

    /// <summary>Movement speed.</summary>
    public required int Speed { get; init; }

    /// <summary>Strength, Intelligence, Spirit, Dexterity, Agility, Fortitude, Will, Presence (0..25).</summary>
    public required IReadOnlyList<short> Abilities { get; init; }

    /// <summary>Resistance in percent for the 16 resist types (Magic, Fire, Mind, Paralysis, Death, Petrification, Cold, Wind, Earth, Poison, Elements, Dispel, Silence, Light, Charm, Mavin).</summary>
    public required IReadOnlyList<short> Resistances { get; init; }

    /// <summary>Hit points as dice; the dice count is also the monster's level.</summary>
    public required DiceRoll HitPoints { get; init; }

    /// <summary>Unknown 16-bit value at +0x78 (scales with toughness; never read; UNCERTAIN).</summary>
    public required short Reserved78 { get; init; }

    /// <summary>To-hit rating.</summary>
    public required short Hit { get; init; }

    /// <summary>Parry rating.</summary>
    public required short Parry { get; init; }

    /// <summary>Armour rating.</summary>
    public required short Armor { get; init; }

    /// <summary>Kung Fu level used by natural punch and kick attacks.</summary>
    public required short KungFu { get; init; }

    /// <summary>Hit effect: 0 red blood (can be drained by vampires), 1..3 other effects.</summary>
    public required short BloodType { get; init; }

    /// <summary>Extra animation set / NPC talk animation (medium confidence).</summary>
    public required short NpcAnimationA { get; init; }

    /// <summary>Second NPC mode animation set (medium confidence).</summary>
    public required short NpcAnimationB { get; init; }

    /// <summary>Shadow texture; -1 = no shadow.</summary>
    public required short Shadow { get; init; }

    /// <summary>Melee engage distance (below 1 the game uses 1536).</summary>
    public required short Reach { get; init; }

    /// <summary>Unknown 16-bit value at +0x8C (0, 256 or 512; never read; UNCERTAIN).</summary>
    public required short Reserved8C { get; init; }

    /// <summary>Hit sound variant used by melee code (0..5, low confidence).</summary>
    public required short HitSoundVariant { get; init; }

    /// <summary>Special power A (below 1000: spell number, 1000 and up: monster power such as breath).</summary>
    public required short SpecialPowerA { get; init; }

    /// <summary>Special power B (same encoding as A).</summary>
    public required short SpecialPowerB { get; init; }

    /// <summary>Range of steal and special powers (0 means 8192, stealing 1536).</summary>
    public required int SpecialRange { get; init; }

    /// <summary>Overrides the model's collision height (negative becomes 0).</summary>
    public required int ModelHeight { get; init; }

    /// <summary>Experience points awarded.</summary>
    public required int Experience { get; init; }

    /// <summary>D6TREAS record whose items are dropped on death (0 = none).</summary>
    public required short DropTreasure { get; init; }

    /// <summary>D6TREAS record for the remaining inventory slots, never dropped (as stored; the game negates it).</summary>
    public required short CarriedTreasure { get; init; }

    /// <summary>Model number in the exe's monster model table (17..120; 0..16 are player bodies).</summary>
    public required short Model { get; init; }

    /// <summary>Skin overlay texture ids (low byte used), applied in the order 1, 4, 2, 0, 3.</summary>
    public required IReadOnlyList<short> Overlays { get; init; }

    /// <summary>Sixteen equipment rolls.</summary>
    public required IReadOnlyList<MonsterEquipment> Equipment { get; init; }

    /// <summary>Mana per realm: Spirit, Sun, Moon, Vine, Stone, Fiend (100 default, 9999 endless).</summary>
    public required IReadOnlyList<short> Mana { get; init; }

    /// <summary>Spell book: up to 16 spell numbers the AI chooses from.</summary>
    public required IReadOnlyList<byte> Spells { get; init; }

    /// <summary>Non-zero: fights with weapons.</summary>
    public required byte MeleePercent { get; init; }

    /// <summary>Chance in percent per AI tick to cast from the spell book.</summary>
    public required byte SpellPercent { get; init; }

    /// <summary>Unknown byte at +0x11A (never read; UNCERTAIN).</summary>
    public required byte Reserved11A { get; init; }

    /// <summary>Chance in percent to use special power A.</summary>
    public required byte SpecialAPercent { get; init; }

    /// <summary>Chance in percent to use special power B.</summary>
    public required byte SpecialBPercent { get; init; }

    /// <summary>Chance in percent to try stealing.</summary>
    public required byte StealPercent { get; init; }

    /// <summary>Unknown byte at +0x120 (never read; UNCERTAIN).</summary>
    public required byte Reserved120 { get; init; }

    /// <summary>Non-zero: a flying monster.</summary>
    public required byte FlyPercent { get; init; }

    /// <summary>Attack recovery time in milliseconds.</summary>
    public required int AttackDelay { get; init; }

    /// <summary>Unknown 32-bit value at +0x12C (11 on 31 small critters; never read; UNCERTAIN).</summary>
    public required int Reserved12C { get; init; }

    /// <summary>Appearance flags.</summary>
    public required MonsterBodyFlags BodyFlags { get; init; }

    /// <summary>Movement flags.</summary>
    public required MonsterMovementFlags MovementFlags { get; init; }

    /// <summary>Special-case flags.</summary>
    public required MonsterSpecialFlags SpecialFlags { get; init; }

    /// <summary>Encounter group size as dice.</summary>
    public required DiceRoll GroupSize { get; init; }

    /// <summary>Chance in percent that an encounter adds a companion group.</summary>
    public required short CompanionPercent { get; init; }

    /// <summary>D6MONS record of the companion group.</summary>
    public required short CompanionA { get; init; }

    /// <summary>Alternative companion (50/50 when non-zero).</summary>
    public required short CompanionB { get; init; }

    /// <summary>D6MONSND record holding this monster's sounds (0 = silent; normally equals the model).</summary>
    public required short SoundRecord { get; init; }
}
