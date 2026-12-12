using WW.Localization;

namespace WW.Host.Common.Languages;

/// <summary>
/// The lines the game joins from parts, each a key of ours (<c>ww:join.NAME</c>) whose
/// arguments are the parts, so that a pack writes the whole line in its own word order (<see cref="TextJoin"/>). Their English is the join as the game
/// makes it; without a pack nothing reads them. The parts name the keys the game takes them from.
/// </summary>
// orig: PCNameSet_, AlignString_ (pccreate.c); DrawReadyData_ (d6spoke.c); InvItemText_ (pcinvent.c)
// orig: OpFight_, AttackString_, ExecFight_, ExecMissile_, OpSpell_ (combat.c)
// orig: GUILDRoleText_ (towntmpl.c); ShowClanAbils_, ShowGenderAbils_ (pccreate.c)
// orig: SR_MakeDateString_ (sr_game.c); ShopBoxText_, ItemBoxText_ (pcinvent.c)
// orig: MakeEnchantStr_ (pcinvent.c), InvokeTheItem_ (pcinvent.c)
internal static class JoinedLines
{
    private static IEnumerable<string> Str(int first, int count) => Enumerable.Range(first, count).Select(n => $"str:{n}");

    private static string Join(string name) => TranslatorTemplate.JoinPrefix + name;

    // D6STRING: abilstr short names 1200, clanstr (races) 1300, gendstr 1500, alignstr 1600, pccrstr 2700 (+0 restricted, +1 cursed, +5 quantity, +39 the
    // height and weight, +40 the age), combatstr 3400 (+51 silenced, +166 fizzles), the weapon verbs 3100, the parry words 3200, the shield words 3300,
    // lprefstr (the articles) 3950, spokestr 5000 (+109 to +113 how hard a trap looks), tshopstr 8584 (the abilities to improve); mfadjstr 2500 (a sex's
    // adjustments), clanadjstr 2600 (two lines a race, the second empty for the human); the item box's: pccrstr 2700 (+19 a spell's line, +91 and +92 what an
    // item taught, +97 special, +98 protect, +10 and +100 to +104 the bonuses), sptypestr 2000, itemtype 9400 (+1 weapon, +2 ammunition, +3 armour), weaptype
    // 9500, ammotype 9550, amortype 9600, satkstr 9900, resiststr 9950
    private static readonly JoinPart Races = JoinPart.OneOf("the race (str:1300 ...)", Str(1300, 10));
    private static readonly JoinPart Sexes = JoinPart.OneOf("the sex (str:1500, str:1501)", Str(1500, 2));
    private static readonly JoinPart Name = JoinPart.Text("a name (a member's stays as typed)");
    private static IEnumerable<string> Every(int first, int count, int step) => Enumerable.Range(0, count).Select(n => $"str:{first + (n * step)}");

    // the races (clanadjstr: two lines of adjustments each); the item box's protection word and kinds of harm, and what an item taught
    private const int RaceCount = 10;
    private static readonly JoinPart Protect = JoinPart.OneOf("the word (str:2798 Protect)", ["str:2798"]);
    private static readonly JoinPart Harms = JoinPart.OneOf("the kind of harm (str:9950 ...)", Str(9950, 16));
    private static readonly JoinPart Learned = JoinPart.OneOf("what came of it (str:2791 increased, str:2792 acquired)", Str(2791, 2));

    private static TextJoin Kind(string name, int first, int count, int type) =>
        new(Join(name), "{0} {1}", [JoinPart.OneOf($"the kind (str:{first} ...)", Str(first, count)), JoinPart.OneOf($"the type (str:{type})", [$"str:{type}"])]);

    /// <summary>Every join, in the order the overlay tries them (a line with more parts before one it holds).</summary>
    public static IReadOnlyList<TextJoin> All { get; } =
    [
        // the sheet's second line: the race, the sex and the alignment (ScreenValues.Header)
        new(Join("raceSexAlignment"), "{0} {1} - {2}", [Races, Sexes, JoinPart.OneOf("the alignment (str:1600 ...)", Str(1600, 3))]),
        new(Join("raceSex"), "{0} {1}", [Races, Sexes]),
        // creation's help in the text window for a race and a sex under the pointer: the name, then its adjustments to the abilities, a line each ('~')
        new(Join("raceHelp"), "{0}~{1}~{2}", [Races, JoinPart.OneOf("the race's first line of adjustments (str:2600, str:2602 ...)", Every(2600, RaceCount, 2)),
            JoinPart.OneOf("the race's second line of adjustments (str:2601, str:2603 ...; empty for a race with one)", Every(2601, RaceCount, 2)) with { Optional = true }]),
        new(Join("sexHelp"), "{0}~{1}", [Sexes, JoinPart.OneOf("the sex's adjustments (str:2500, str:2501)", Str(2500, 2))]),
        // the sheet's third line: the height and weight, then the age
        new(Join("sizeAge"), "{0}{1}", [JoinPart.Formatted("the height and weight (str:2739, ending in a space)", "str:2739"),
            JoinPart.Formatted("the age (str:2740)", "str:2740")]),
        // how hard a trap looks, between the parchment's stars
        new(Join("trapDifficulty"), "* {0} *", [JoinPart.OneOf("how hard it looks (str:5109 ...)", Str(5109, 5))]),
        // a fight's blows: a natural weapon's name holds a '$' for the target (combatstr 63 with the article before a creature, 62 a member); a weapon's
        // verb and name (combatstr 65 to 69); the parry and shield words (combatstr 77, 83, 88, 94; 82, 93)
        new(Join("fight.atCreature"), "{0} {1}{2} {3}", [Name, JoinPart.Head("what the natural weapon does, before its target (an item's name up to its $)", IsNaturalWeapon),
            JoinPart.OneOf("the article (str:3950 a, str:3951 an)", Str(3950, 2)), JoinPart.Text("the creature attacked")]),
        new(Join("fight.atMember"), "{0} {1}{2}", [Name, JoinPart.Head("what the natural weapon does, before its target (an item's name up to its $)", IsNaturalWeapon),
            JoinPart.Text("the member attacked (as typed)")]),
        new(Join("fight.weapon"), "{0} {1} {2}", [Name, JoinPart.OneOf("the weapon's verb (str:3100 ...)", Str(3100, 7)), JoinPart.Text("the weapon's name")]),
        new(Join("fight.parry"), "{0} {1}", [Name, JoinPart.OneOf("the parry word (str:3200 ...)", Str(3200, 3))]),
        new(Join("fight.shield"), "{0} {1}", [Name, JoinPart.OneOf("the shield word (str:3300 ...)", Str(3300, 3))]),
        // a spell that fizzled or was spoiled: the cast line, then the failure's text
        new(Join("fight.castFailed"), "{0}{1}", [JoinPart.Text("the cast line (str:3438 ...)"), JoinPart.OneOf("the failure (str:3566, str:3451)", ["str:3566", "str:3451"])]),
        // an item's info line: its name and its tags, then a stack's quantity
        new(Join("item.quantity"), "{0} - {1}", [JoinPart.Text("the item's name (and its tags)"), JoinPart.Formatted("the quantity (str:2705)", "str:2705")]),
        // the item box's lines: the kind and its type's word; the special attacks; a protection, with the share worn gives (ours); the bonuses' pieces and the
        // cursed and restricted tags, a space between
        Kind("item.weaponKind", 9500, 3, 9401),
        Kind("item.ammoKind", 9550, 3, 9402),
        Kind("item.armourKind", 9600, 6, 9403),
        new(Join("item.specials"), "{0} {1}", [JoinPart.OneOf("the word (str:2797 Special)", ["str:2797"]),
            JoinPart.Several("the special attacks (str:9900 ...), a space between", Str(9900, 16), " ")]),
        new(Join("item.protectionWorn"), "{0} {1}:{2}% {3}", [Protect, Harms, JoinPart.Number("the protection, percent"),
            JoinPart.Formatted("what it gives worn (ww:item.wornShare)", "ww:item.wornShare")]),
        new(Join("item.protection"), "{0} {1}:{2}%", [Protect, Harms, JoinPart.Number("the protection, percent")]),
        new(Join("item.pieces"), "{0}", [JoinPart.Several("the pieces, a space between: the bonuses (str:2710, str:2800 to str:2804), the tags (str:2700, str:2701)",
            ["str:2710", .. Str(2800, 5), .. Str(2700, 2)], " ")]),
        // the item box's notice after an item taught something: the name between stars, then what came of it (a spell's: its school's line first)
        new(Join("item.taughtName"), "*{0}*", [JoinPart.Text("the name taught (an ability's, a skill's, a trait's or a spell's)")]),
        new(Join("item.taughtSpell"), "{0} {1}", [JoinPart.Formatted("the spell's school line (str:2719)", "str:2719"), Learned]),
        // a save's slot: its description as typed, then its date (one of the four formats by the hour, the month's name in it)
        new(Join("saveSlot"), "{0}~{1}", [JoinPart.Typed("the save's description (as typed)"),
            JoinPart.Formatted("the save's date (str:5074 to str:5077, the month's name str:6900 ...)", [.. Str(5074, 4)])]),
        new(Join("item.tag"), "{0} {1}", [JoinPart.Text("the item's name"), JoinPart.OneOf("the tag (str:2700 restricted, str:2701 cursed)", Str(2700, 2))]),
        // a guild's role line for a member short of abilities: each ability's short name and how much it lacks
        new(Join("guild.shortfall"), "{0}+{1}", [JoinPart.OneOf("the ability's short name (str:1200 ...)", Str(1200, 8)), JoinPart.Number("how much it lacks")]),
        new(Join("guild.improve"), "{0}{1}", [JoinPart.Formatted("the line with the member's name (str:8584, ending in a space)", "str:8584"),
            JoinPart.Repeated("the shortfalls, each a guild.shortfall line, a space between", Join("guild.shortfall"), " ")]),
    ];

    // an item's name with the '$' of a natural weapon's target (item:N.name "bites at $")
    private static bool IsNaturalWeapon(string key) => key.StartsWith("item:", StringComparison.Ordinal);

    /// <summary>Every join's key and English (the template's and the check's).</summary>
    public static IEnumerable<(string Key, string English)> English() => All.Select(j => (j.Key, j.English));

    /// <summary>The template's words for a join's arguments (null for a key that is no join).</summary>
    public static string? Note(string key) => All.FirstOrDefault(j => j.Key == key)?.Described();
}
