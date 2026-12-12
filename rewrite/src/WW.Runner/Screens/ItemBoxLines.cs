using WW.Core.Fight;
using WW.Core.Text;

namespace WW.Runner.Screens;

/// <summary>
/// The lines of an item box. A stock item's come from its kind (a shop's buy list); an owned item's come from the item itself (the sheet's box, a shop's
/// sell, repair and identify lists). The lines are its kind, skill, strength, damage or armour, special attacks, protections, enchantment, hit and damage
/// bonus, toughness, armour and regeneration, spell, quantity or charges, weight, and an owned item's wear. The cursed and restricted line is kept apart:
/// it has its own colour.
/// </summary>
// orig: ShopBoxText_, ItemBoxText_ (pcinvent.c); as the original behaves (scratch spec checked against both listings)
// both fill the same twelve line buffers (xMsg0 .. xMsg11) and the protections' lines, then draw the non-empty ones in their order
internal sealed class ItemBoxLines(StringTable s, IReadOnlyList<SpellFacts> spells)
{
    // D6STRING: pccrstr 2700 + n; itemtype 9400, weaptype 9500, ammotype 9550, amortype 9600, skillstr 1800, satkstr 9900, resiststr 9950, the spells 9000
    private const int Restricted = 2700, Cursed = 2701, DamageLine = 2702, ArmourRating = 2703, GoldLine = 2704, Quantity = 2705, Weight = 2706, ShieldRating = 2707,
        Protection = 2708, Charges = 2709, Enchant = 2710, SpellLine = 2719, TwoHanded = 2793, SecondWeapon = 2794, SkillLine = 2795, Strength = 2796,
        Special = 2797, Protect = 2798, Wear = 2799, DamageBonus = 2800, Hit = 2801, Tough = 2802, Regen = 2803, ArmourBonus = 2804, OneCharge = 2805,
        Unidentified = 2806, BlackFire = 2812, Strange = 2813, ItemTypes = 9400, WeaponTypes = 9500, AmmoTypes = 9550, ArmourTypes = 9600, Skills = 1800,
        Attacks = 9900, Resists = 9950, SpellNames = 9000;

    // the template's flag (+0x98) of a second hand's weapon; its byte +0xAD's flag that keeps the spell line off; the spell id of the black fire; the first
    // creature spell row (ItemSpell_ gives such an id back as its row)
    private const short OffHand = 0x20;
    private const byte NoSpellLine = 0x20;
    private const int BlackFireSpell = 0x3F5, CreatureSpells = 1000;

    // the armour's share of its rating by its place (the exe's words), the subtype 5 counted as 2
    private static ReadOnlySpan<int> ArmourShares => [40, 30, 20, 15, 15, 0];

    // the protections the box lists (not 5, 7, 8, 11, 14), the elements (10) the mean of 10, 5, 8 and 7
    private static ReadOnlySpan<int> Listed => [0, 1, 2, 3, 4, 6, 9, 10, 12, 13, 15];

    // the line buffers of the two functions by their use, each empty where it has no line
    // orig: _xMsg0 .. _xMsg11, _protectStr (pcinvent.c)
    private sealed class Buffers
    {
        public string Kind = "", Damage = "", Skill = "", Strength = "", Weight = "", Count = "", Spell = "", Specials = "", Bonuses = "", Wear = "", Enchants = "";
        public List<string> Protections = [];
    }

    /// <summary>A stock item's lines in ShopBoxText_'s order; its restricted line and its price are the caller's.</summary>
    // orig: ShopBoxText_ (pcinvent.c); as the original behaves: drawn xMsg1, 3, 4, 2, 8, the protections, 11, 9, 7, 6, 5
    public IReadOnlyList<string> OfKind(ItemKind k)
    {
        var b = new Buffers();
        Wield(b, k, k.Category == ItemKind.Gold ? Text(ItemTypes + k.Category) : KindLine(k, k.ArmorClass), k.Damage, k.ArmorClass);
        b.Protections = Protections(k.Resistances, k);
        b.Enchants = Joined(Signed(Enchant, k.Heft), Signed(Hit, k.HitBonus));
        b.Bonuses = Joined(k.Toughness != 0 ? F(Tough, k.Toughness, '%') : "", Signed(Regen, k.Regeneration));
        if (k.Category != ItemKind.Gold)
        {
            var count = (k.Charges.Count * k.Charges.Sides) + k.Charges.Bonus;
            Counts(b, k, k.Spell, count);
        }
        return [b.Kind, b.Skill, b.Strength, b.Damage, b.Specials, .. b.Protections, b.Enchants, b.Bonuses, b.Spell, b.Count, b.Weight];
    }

    /// <summary>
    /// An owned item's cursed and restricted line, and its lines in ItemBoxText_'s order (its wear before its weight). An item not identified shows its kind,
    /// "UNIDENTIFIED", a stack's quantity, its wear and its weight only.
    /// </summary>
    // orig: ItemBoxText_ (pcinvent.c); as the original behaves: drawn xMsg0, 1, 3, 4, 2, 8, the protections, 11, 9, 7, 6, 10, 5
    public (string Warning, IReadOnlyList<string> Lines) OfOwned(InventoryItem item, ItemKind k, bool usable)
    {
        var warning = (item.Flags & InventoryItem.CursedWorn) != 0 ? Text(Cursed) : "";
        if (!usable)
        {
            warning = Joined(warning, Text(Restricted));
        }
        var b = new Buffers();
        Wield(b, k, k.Category == ItemKind.Gold ? F(GoldLine, item.Charges) : KindLine(k, item.ArmorClass), item.Damage, item.ArmorClass);
        if (k.Category != ItemKind.Gold)
        {
            Counts(b, k, item.Spell, item.Charges);
        }
        b.Protections = Protections(item.Resistances, k);
        b.Wear = WearLine(item, k);
        b.Enchants = Joined(Signed(Enchant, item.Heft), Signed(Hit, item.HitBonus), Signed(DamageBonus, item.Damage.Bonus - k.Damage.Bonus));
        b.Bonuses = Joined(item.Toughness != 0 ? F(Tough, item.Toughness, '%') : "", Signed(ArmourBonus, item.ArmorClass - k.ArmorClass),
            Signed(Regen, item.Regeneration));
        if ((item.Flags & InventoryItem.Identified) == 0)
        {
            (b.Damage, b.Skill, b.Strength, b.Specials, b.Spell, b.Enchants, b.Bonuses) = (Text(Unidentified), "", "", "", "", "", "");
            b.Protections = [];
            if ((k.Flags & ItemKind.Stacks) == 0)
            {
                b.Count = "";
            }
        }
        return (warning, [b.Kind, b.Skill, b.Strength, b.Damage, b.Specials, .. b.Protections, b.Enchants, b.Bonuses, b.Spell, b.Count, b.Wear, b.Weight]);
    }

    // the kind line and, by the category, the weapon's skill, strength and special attacks and the damage or armour line (the jump table on the type +0x2C)
    private void Wield(Buffers b, ItemKind k, string kind, Dice damage, int armour)
    {
        b.Kind = kind;
        switch (k.Category)
        {
            case ItemKind.Weapon:
                b.Damage = k.WeaponKind != ItemKind.Bow ? DamageText(damage) : "";
                b.Skill = F(SkillLine, Text(Skills + k.Skill));
                b.Strength = F(Strength, k.StrengthNeeded);
                b.Specials = Specials(k);
                break;
            case ItemKind.Ammunition:
                b.Damage = DamageText(damage);
                b.Specials = Specials(k);
                break;
            case ItemKind.Armor:
                b.Damage = Armour(k, armour);
                break;
            case ItemKind.Jewelry when armour != 0:
                b.Damage = F(Protection, Sign(armour), Math.Abs(armour));
                break;
        }
    }

    // the kind line: a weapon's hands or kind, the ammunition's or armour's kind with the type, a shield's rating, else the type's name
    private string KindLine(ItemKind k, int armour)
    {
        var type = Text(ItemTypes + k.Category);
        return k.Category switch
        {
            ItemKind.Weapon => (k.Flags & ItemKind.TwoHanded) != 0 ? Text(TwoHanded) : (k.Flags & OffHand) != 0 ? Text(SecondWeapon)
                : $"{Text(WeaponTypes + k.WeaponKind)} {type}",
            ItemKind.Ammunition => $"{Text(AmmoTypes + k.WeaponKind)} {type}",
            ItemKind.Armor => $"{Text(ArmourTypes + k.WeaponKind)} {type}",
            ItemKind.Shield => F(ShieldRating, type, Sign(armour), Math.Abs(armour)),
            _ => type,
        };
    }

    // a stack's quantity and its weight; one's weight and, when it holds a spell the box may name, the spell and its charges
    private void Counts(Buffers b, ItemKind k, int spell, int count)
    {
        if ((k.Flags & ItemKind.Stacks) != 0)
        {
            b.Weight = F(Weight, k.Weight * count / 10, k.Weight * count % 10);
            b.Count = F(Quantity, count);
            return;
        }
        b.Weight = F(Weight, k.Weight / 10, k.Weight % 10);
        if (spell == 0 || (k.StyleB & NoSpellLine) != 0)
        {
            return;
        }
        b.Spell = SpellText(spell);
        if (count > 0)
        {
            b.Count = F(count == 1 ? OneCharge : Charges, count);
        }
    }

    // "%s Spell" with the spell's name, or a creature's power: the black fire or a strange one
    // orig: ItemSpell_ (combat.c); the row's name is the spell's string. UNCERTAIN: an id that is no spell (the original reads the row before the
    // table, garbage) gives no line
    private string SpellText(int spell)
    {
        var row = SpellRules.ItemSpellRow(spells, spell);
        return row switch
        {
            < 0 => "",
            < CreatureSpells => F(SpellLine, Text(SpellNames + spells[row].Id - 1)),
            _ => Text(spell == BlackFireSpell ? BlackFire : Strange),
        };
    }

    // "Special" and each of the template's special attacks' names
    private string Specials(ItemKind k)
    {
        var names = k.Specials.Where(a => a.Kind != 0).Select(a => Text(Attacks + a.Kind)).ToList();
        return names.Count == 0 ? "" : string.Join(' ', [Text(Special), .. names]);
    }

    // "Protect Fire:25%" for each listed kind of harm with a protection; and, when wearing the item gives less than the whole (8.13, both modes), what it
    // gives worn: "Protect Fire:20% (worn 3%)"
    private List<string> Protections(byte[] r, ItemKind k)
    {
        var share = WornShare(k);
        var lines = new List<string>();
        foreach (var i in Listed)
        {
            var value = i == 10 ? (r[10] + r[5] + r[8] + r[7]) / 4 : r[i];
            if (value > 0)
            {
                var worn = share < Whole ? " " + string.Format(System.Globalization.CultureInfo.InvariantCulture, WornShareNote, value * share / Whole) : "";
                lines.Add($"{Text(Protect)} {CFormat.Sprintf("%s:%d%c", Text(Resists + i), value, '%')}{worn}");
            }
        }
        return lines;
    }

    /// <summary>
    /// The note of the share a protection gives worn (8.13): the rewrite's own text, after the game's protection line and a space; a key of our words
    /// (<c>ww:item.wornShare</c>), which the drawing recognises by its English as it recognises the game's own texts.
    /// </summary>
    internal const string WornShareNote = "(worn {0}%)";

    /// <summary>Our texts here by key (the table of our words, <c>WW.Runner.Menus.MenuTexts</c>).</summary>
    internal static IEnumerable<(string Key, string English)> Texts() => [("item.wornShare", WornShareNote)];

    private const int Whole = 100;

    // the share of an item's protections that wearing it gives, percent: armour by its body part's share, jewellery whole, any other item none
    // orig: ReEquip_ (pccreate.c); armour's resistances summed by _ACBodyPart and divided by 100, jewellery's added whole, a weapon's,
    // a shield's and clothing's not read (C# Equipment.Wear)
    private static int WornShare(ItemKind k) => k.Category switch
    {
        ItemKind.Armor => ArmourShare(k),
        ItemKind.Jewelry => Whole,
        _ => 0,
    };

    // "Repair Damage n%": the share of the full condition (the durability dice's most) the item has lost, when it has lost any
    private string WearLine(InventoryItem item, ItemKind k)
    {
        var full = (k.Durability.Count * k.Durability.Sides) + k.Durability.Bonus;
        var kept = full != 0 ? 100 * item.Condition / full : 100;
        return kept < 100 ? F(Wear, 100 - kept, '%') : "";
    }

    // "Damage lo-hi" of the dice: their count plus the bonus to count times sides plus the bonus
    private string DamageText(Dice d) => F(DamageLine, d.Count + d.Bonus, (d.Count * d.Sides) + d.Bonus);

    // "AC Rating a.b": the place's share times the armour class, in hundredths
    private string Armour(ItemKind k, int armour)
    {
        var v = ArmourShare(k) * armour;
        return F(ArmourRating, v / 100, v % 100);
    }

    // an armour's body part's share, percent (the sixth part counted as the third; no share outside the table)
    private static int ArmourShare(ItemKind k)
    {
        var place = k.WeaponKind == 5 ? 2 : k.WeaponKind;
        return place is >= 0 and < 6 ? ArmourShares[place] : 0;
    }

    // a bonus's piece ("Hit+1"), empty when it is zero
    private string Signed(int id, int value) => value != 0 ? F(id, Sign(value), Math.Abs(value)) : "";

    // the pieces of one line, a space between each (MakeEnchantStr_)
    private static string Joined(params string[] pieces) => string.Join(' ', pieces.Where(p => p.Length > 0));

    private string F(int id, params object[] args) => CFormat.Sprintf(s.Text(id), args);

    private string Text(int id) => s.Text(id);

    private static char Sign(int v) => v < 0 ? '-' : '+';
}
