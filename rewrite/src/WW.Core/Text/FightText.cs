using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Fight;

namespace WW.Core.Text;

/// <summary>The names the fight's text needs that the C# fight does not keep: a member's name, a creature's template name, the item kinds' two names, a member item's own name, a prop's name.</summary>
// new: the walk answers what the original reads from its records (_pc's name at +8, gMonster's template pointer, the item record's two names, a named item's own name)
public interface IFightNames
{
    /// <summary>Monster record names available to the fight's summoned creature reports.</summary>
    IReadOnlyDictionary<int, string>? RecordNames => null;

    /// <summary>A party member's name (the character record's +8).</summary>
    string MemberName(int member);

    /// <summary>A creature's template name (the name its <c>gMonster</c> record's first word points at), or null when it has no template.</summary>
    string? TemplateName(int mon);

    /// <summary>An item kind's name for a creature's use (the item record's +0; for natural weapons an attack phrase with a <c>$</c> for the target).</summary>
    string KindName(int kind);

    /// <summary>An item kind's name as a member sees an unknown one (the item record's +0x16).</summary>
    string KindUnknownName(int kind);

    /// <summary>A member's named item's own name (the inventory entry's +0xA), or null to fall back to <see cref="KindName"/>.</summary>
    string? OwnItemName(int member, int slot);

    /// <summary>A prop's name by its terrain object slot (the prop table's name for <c>gTerrObjData</c>[slot]).</summary>
    string PropName(int slot);

    /// <summary>The combat string the last damage wrote when its victim lived on (131 cheated death, 163 the last stand), 0 when it wrote none (<c>Damage.SurvivalLine</c>).</summary>
    int DamageSurvivalLine => 0;

    /// <summary>A spell's name by its row in the spell table (<c>gSpellData</c>[row]'s +0, which the game fills at start with string 9000 + id - 1).</summary>
    string SpellName(int row);
}

/// <summary>
/// The fight's text: turns the fight's reports into the lines the original sends to the fight's log, in the order it sends them. The rules (who, which line,
/// which random wording) are the fight's; this class only formats the game's strings as the original's <c>sprintf_</c> calls do.
/// </summary>
// orig: MyName_ (combat.c), ItemName_ (combat.c), AttackString_ (combat.c), LPrefixString_ (langutil.c)
// orig: OpFight_ (combat.c), OutputFightMsg_ (combat.c)
// tests: WW.FunctionTests Window6bAdapters, WW.Core.Tests FightTextTests
public sealed class FightText(StringTable strings, CreatureTable table, Party party, IReadOnlyList<ItemKind> items, IFightNames names)
{
    /// <summary>The first string of <c>lprefstr</c> (the article before a consonant; the next one before a vowel).</summary>
    // orig: LoadStrings_ (d6string.c); the loop from mov edx, 0xF6E that fills _lprefstr with 2 pointers
    public const int ArticleBase = 3950;

    /// <summary>The first of the 7 weapon verbs (close 0 to 2, thrown 3 and 4, bow 5 and 6).</summary>
    // orig: LoadStrings_ (d6string.c); the loop from mov ebx, 0xC1C (cmp edx, 0x1C) whose array OpFight_ indexes from its start, +3 and +5
    public const int WeaponVerbBase = 3100;

    /// <summary>The first of the 3 parry words (ExecFight_'s parry and unhurt lines).</summary>
    // orig: LoadStrings_ (d6string.c); the loop from mov ebx, 0xC80 (cmp edx, 0xC)
    public const int ParryWordBase = 3200;

    /// <summary>The first of the 3 shield words (ExecFight_'s shield line).</summary>
    // orig: LoadStrings_ (d6string.c); the loop from mov ebx, 0xCE4 (cmp edx, 0xC)
    public const int ShieldWordBase = 3300;

    /// <summary>The first of the 170 creature-turn strings (drowning +57, poison +58, killed by poison +59, crushed +60).</summary>
    // orig: LoadStrings_ (d6string.c); the loop from mov edx, 0x1388 (cmp ebx, 0x2A8)
    public const int CreatureTextBase = 5000;

    // the letters that take the second article
    // orig: LPrefixString_ (langutil.c): its table of ten vowels (langutil's data)
    private const string Vowels = "AEIOUaeiou";

    private const int Stun = 1, Daze = 5, Fear = 6, Poisons = 7, Stone = 8, Slay = 9, ManaDrain = 10, Floor = 15;
    private const byte StyleBite = 4, StyleClaw = 2, StyleStab = 8, StylePunch = 0x40, StyleKick = 0x80, NamedItem = 4 | 8;
    private const int StabSequence = 56, StabVariants = 4, ScrollCategory = 15;

    private string C(int k, params object[] args) => CFormat.Sprintf(strings.Combat(k), args);

    /// <summary>A spell's name by its row in the spell table.</summary>
    // orig: _gSpellData (the entry's +0)
    public string SpellName(int row) => names.SpellName(row);

    /// <summary>A line of <c>spokestr</c> (string 5,000 + its number) with the creature's name in it.</summary>
    // orig: CombatMessage_ (combat.c)'s callers: sprintf_ of spokestr[line] with MyName_ (combat.c)
    public string Spoke(int line, int mon) => CFormat.Sprintf(strings.Text(CreatureTextBase + line), MyName(mon));

    /// <summary>A line of <c>spokestr</c> (string 5,000 + its number) as it stands, its format not filled.</summary>
    // orig: _spokestr (d6spoke.c)
    public string SpokeLine(int line) => strings.Text(CreatureTextBase + line);

    /// <summary>A creature's name: a member's own, else its template's, else <c>combatstr</c>[214].</summary>
    // orig: MyName_ (combat.c); as the original behaves: below slot 6 (signed) the member's record +8; else gMonster's first word when not 0, else combatstr[214]
    public string MyName(int mon) => mon < CreatureTable.PartySlots ? names.MemberName(mon) : names.TemplateName(mon) ?? strings.Combat(StringTable.ItIndex);

    /// <summary>An item's name as its holder's line shows it: a creature's kind's name; a member's named item its own name, an unnamed one the kind's unknown name.</summary>
    // orig: ItemName_ (combat.c)
    // as the original behaves: who below 6 tests the inventory entry's flags (+4) for 4 or 8 (own name at +0xA), else the record's +0x16
    // from 6 on the record's +0
    public string ItemName(int who, int kind, int slot)
    {
        if (who >= CreatureTable.PartySlots)
        {
            return names.KindName(kind);
        }
        var flags = party[who]?.Items[slot].Flags ?? 0;
        // new: a walk that cannot give the own name falls back to the kind's name
        return (flags & NamedItem) != 0 ? names.OwnItemName(who, slot) ?? names.KindName(kind) : names.KindUnknownName(kind);
    }

    /// <summary>The article before a name: the second when it starts with a vowel (or is empty), else the first.</summary>
    // orig: LPrefixString_ (langutil.c); as the original behaves: the first byte is looked for in the vowels including their terminating zero, so an empty name
    // takes the second article
    public string Article(string name) => name.Length == 0 || Vowels.Contains(name[0]) ? strings.Text(ArticleBase + 1) : strings.Text(ArticleBase);

    /// <summary>A natural weapon's attack phrase: the last <c>$</c> is the target (combatstr 62 for a member, 63 with an article for a creature), and what follows it is added after a space.</summary>
    // orig: AttackString_ (combat.c); as the original behaves: the name is scanned from its end for '$'; none: the name is copied; the '$' is cut, the head and the
    // name are formatted, then " " (D_005C6B34) and the tail are added when the tail is not empty (the cut stays in the caller's buffer)
    public string AttackString(int target, string itemName)
    {
        var at = itemName.LastIndexOf('$');
        if (at < 0)
        {
            return itemName;
        }
        var head = itemName[..at];
        var tail = itemName[(at + 1)..];
        var name = MyName(target);
        var line = target < CreatureTable.PartySlots ? C(62, head, name) : C(63, head, Article(name), name);
        return tail.Length == 0 ? line : line + " " + tail;
    }

    /// <summary>A fight report's line(s), each sent as it is made.</summary>
    // orig: OpFight_ (combat.c), OpBite_ (combat.c), CheckGag_ (combat.c), SpecialAttacks_ (combat.c)
    // orig: PoisonMonster_ (combat.c)
    // orig: MonsterSuicide_ (combat.c), MonsterUpdateMON_ (monster.c), BreathUnderwater_ (monster.c)
    // as the original behaves, not function-tested
    public IReadOnlyList<string> Fight(in FightReport r)
    {
        var name = MyName(r.Mon);
        return r.Line switch
        {
            // OpFight_: combatstr[64] with the attacker's name, sent alone
            FightLine.NoAmmunition => [C(64, name)],
            // OpFight_ and OpBite_: combatstr[70] with the attacker's name and the attack's words
            FightLine.Attack => [C(70, name, AttackWords(r))],
            // CheckGag_: the caller's string with the name and combatstr 203 (flustered) or 204 (dazed)
            FightLine.Spoiled => [C(r.Verb, name, strings.Combat(r.Special == (int)Affliction.Nauseous ? 203 : 204))],
            // MonsterSuicide_ shows DamageMonster_'s line: a death (combatstr 0 member, 1 creature); alive, the last stand's (163), as its status, cleared first, cannot cheat death
            FightLine.Death => [DeathLine(r.Mon, name)],
            FightLine.Effect => Effect(r, name),
            // MonsterUpdateMON_ and BreathUnderwater_: the creature-turn strings with the name and the amount
            FightLine.Poisoned => [CFormat.Sprintf(strings.Text(CreatureTextBase + 58), name, r.Special)],
            FightLine.PoisonKilled => [CFormat.Sprintf(strings.Text(CreatureTextBase + 59), name)],
            FightLine.Crushed => [CFormat.Sprintf(strings.Text(CreatureTextBase + 60), name, r.Special)],
            FightLine.Drowning => [CFormat.Sprintf(strings.Text(CreatureTextBase + 57), name, r.Special)],
            _ => [],
        };
    }

    // OpFight_'s attack words (the second %s of combatstr[70]): as the original behaves, not function-tested
    // C: by the weapon's style: bite, claw (StyleB 4, 2), punch, kick (StyleA 0x40, 0x80) and OpBite_ take AttackString_ of the item's name (the report's verb is -1
    // there); a stab (StyleB 8) shown as a stab takes combatstr[66], one that fell back to a swing combatstr[65] (told by the creature's sequence: OpFight_ tests
    // whether the stab's sequence is loaded), others combatstr[67]; the special blow replaces it with combatstr[161]; a thrown weapon combatstr[68] with verb 3+,
    // a bow's ammunition combatstr[69] with verb 5+
    private string AttackWords(in FightReport r)
    {
        var kind = items[r.Item];
        var name = ItemName(r.Mon, r.Item, r.Slot);
        if (kind.Category == ItemKind.Ammunition)
        {
            return C(69, strings.Text(WeaponVerbBase + 5 + r.Verb), name);
        }
        if (kind.WeaponKind == ItemKind.ThrownWeapon)
        {
            return C(68, strings.Text(WeaponVerbBase + 3 + r.Verb), name);
        }
        if (r.Verb < 0 || (kind.StyleB & (StyleBite | StyleClaw)) != 0 || (kind.StyleA & (StylePunch | StyleKick)) != 0)
        {
            return AttackString(r.Target, name);
        }
        if (r.Special != 0)
        {
            return C(161, name);
        }
        var verb = strings.Text(WeaponVerbBase + r.Verb);
        if ((kind.StyleB & StyleStab) == 0)
        {
            return C(67, verb, name);
        }
        var shown = table[r.Mon].ActionAnimation;
        return C(shown is >= StabSequence and < StabSequence + StabVariants ? 66 : 65, verb, name);
    }

    // SpecialAttacks_'s effect lines (each sends the line before it and stays in the buffer): as the original behaves, not function-tested
    private IReadOnlyList<string> Effect(in FightReport r, string name) => r.Verb switch
    {
        Stun => [C(72, name)],
        Daze => [C(74, name)],
        Fear => [C(24, name)],
        // PoisonMonster_'s line
        Poisons => [C(71, name)],
        // StoneMonster_: combatstr[139] when it turned the creature to stone (the report's Special 1), [11] when it resisted
        Stone => [C(r.Special != 0 ? 139 : 11, name)],
        ManaDrain => [C(219, name)],
        Floor => [C(210, name)],
        // SlayMonster_'s buffers: the report's Special is the SlayLine written
        Slay => SlayText((SlayLine)r.Special, name),
        // the chill's three lines are combat strings named by the report (208, 209, 73)
        _ => r.Verb is >= 0 and < StringTable.CombatCount ? [C(r.Verb, name)] : [],
    };

    /// <summary>
    /// A blow's lines, in the order the original sends them: the blow's line, the special effects' lines (melee: after it; a missile: after the death's line), then
    /// as OutputFightMsg_ rotates its buffers the armour's line, the death's line and the broken weapon's line. The last line is the one the original leaves in the
    /// caller's buffer for CombatMessage_; it is sent all the same.
    /// </summary>
    /// <param name="m">The blow's message.</param>
    /// <param name="attacker">Who struck.</param>
    /// <param name="defender">Who was struck.</param>
    /// <param name="weapon">The attacker's weapon kind (for the broken weapon's line).</param>
    /// <param name="missile">The blow is a missile's (ExecMissile_'s strings 87 to 97) rather than ExecFight_'s (76 to 86).</param>
    /// <param name="effects">The lines of the <see cref="FightLine.Effect"/> reports made during this blow.</param>
    /// <param name="hurtWroteLine">DamageMonster_ wrote a line for the defender (a death or death cheated).</param>
    /// <param name="brokenArmor">The kind of the defender's armour piece that broke (ArmorDamage_), 0 none.</param>
    // orig: ExecFight_ (combat.c), ExecMissile_ (combat.c), OutputFightMsg_ (combat.c), ArmorDamage_ (combat.c)
    // as the original behaves, not function-tested
    // C: OutputFightMsg_(a, c, b, d) sends a when b is set, then b when d is set, then d when c is set, each time copying the next into a: so the order is
    // a, b (ArmorDamage_'s buffer), d (DamageMonster_'s), c (the broken weapon's), the last staying in a. A broken item is named after NetMsg_ZEROINVITEM_ has emptied
    // its entry: a member's then has no own name and shows the kind's unknown name
    public IReadOnlyList<string> Blow(in BlowMessage m, int attacker, int defender, int weapon, bool missile, IReadOnlyList<string>? effects = null, bool hurtWroteLine = false,
        int brokenArmor = 0)
    {
        var att = MyName(attacker);
        var def = MyName(defender);
        var o = missile ? 11 : 0;
        string line;
        switch (m.Line)
        {
            case BlowLine.OutOfReach:
                return [C(missile ? 89 : 76, att)];
            case BlowLine.Unhurt:
                return [m.Variant < 0 ? C(85, def, m.Amount) : C(77 + o, def, strings.Text(ParryWordBase + m.Variant))];
            case BlowLine.AlreadyDead:
                return [C(missile ? 90 : 78, def)];
            case BlowLine.TooClose:
                return [C(79, att)];
            case BlowLine.Miss or BlowLine.MissedByMode:         // a missile's miss by its hit mode writes combatstr[87] (ExecMissile_)
                return [C(m.Line == BlowLine.MissedByMode ? 87 : missile ? 92 : 80, att)];
            case BlowLine.ShieldBlocks:
                line = C(82 + o, def, strings.Text(ShieldWordBase + m.Variant));
                break;
            case BlowLine.Parried:
                line = C(83 + o, def, strings.Text(ParryWordBase + m.Variant));
                break;
            case BlowLine.NoDamage:
                line = C(84 + o, def);
                break;
            case BlowLine.Hit:
                line = C(85 + o, def, m.Amount);
                break;
            case BlowLine.HitNothing:
                line = C(86 + o, def);
                break;
            default:
                return [];
        }
        var lines = new List<string> { line };
        var death = hurtWroteLine ? DeathLine(defender, def) : null;
        if (missile && death is not null)
        {
            lines.Add(death);
            death = null;
        }
        lines.AddRange(effects ?? []);
        if (brokenArmor != 0)
        {
            lines.Add(C(75, def, names.KindUnknownName(brokenArmor)));
        }
        if (death is not null)
        {
            lines.Add(death);
        }
        if (m.WeaponBroke)
        {
            lines.Add(C(81, att, attacker < CreatureTable.PartySlots ? names.KindUnknownName(weapon) : names.KindName(weapon)));
        }
        return lines;
    }

    // DamageMonster_'s line in the caller's buffer: the survival's (131 cheated death, 163 the last stand: Damage.SurvivalLine) when the victim lived on, else a death
    // (combatstr 0 member, 1 creature)
    private string DeathLine(int mon, string name) =>
        C(names.DamageSurvivalLine != 0 ? names.DamageSurvivalLine : mon < CreatureTable.PartySlots ? 0 : 1, name);

    /// <summary>The line <c>DamageMonster_</c> wrote for a creature it hurt (its death, or death cheated), as a caller shows it after its own.</summary>
    public string DamageLine(int mon) => DeathLine(mon, MyName(mon));

    /// <summary>A deed's line: theft and hiding, with the actor's name.</summary>
    // orig: OpSteal_ (combat.c), ExecSteal_ (combat.c), OpHide_ (combat.c); as the original behaves, not function-tested
    // C: combatstr 98 (reaching out), 99 to 102, the noticed and failed lines by the victim's kind (member 103/104, NPC 105/106, creature 107/108, an NPC being a
    // creature with a species as ExecSteal_'s branches), 167 hidden, 168 failed to hide; each with MyName_ of the actor alone
    public IReadOnlyList<string> Deed(in DeedReport r)
    {
        var name = MyName(r.Mon);
        var victimKind = r.Victim < CreatureTable.PartySlots ? 0 : table[r.Victim].Species != 0 ? 2 : 4;
        int k = r.Line switch
        {
            DeedLine.Stealing => 98,
            DeedLine.StealVictimBusy => 99,
            DeedLine.StealVictimDown => 100,
            DeedLine.StealOutOfReach => 101,
            DeedLine.StolenFromMember => 102,
            DeedLine.StealNoticed => 103 + victimKind,
            DeedLine.StealFailed => 104 + victimKind,
            DeedLine.Hidden => 167,
            DeedLine.HideFailed => 168,
            _ => -1,
        };
        return k < 0 ? [] : [C(k, name)];
    }

    /// <summary>The use of an item's line: a scroll (category 15) combatstr[224], else combatstr 52 (a member) or 53 (a creature), with the user's and the item's names.</summary>
    // orig: OpUse_ (combat.c); as the original behaves, not function-tested
    // C: one line whatever the use's end: the three sprintf_ write the one buffer that is sent
    public IReadOnlyList<string> Use(int mon, int item, int slot, UseLine line)
    {
        var name = ItemName(mon, item, slot);
        var k = items[item].Category == ScrollCategory ? 224 : mon < CreatureTable.PartySlots ? 52 : 53;
        return [C(k, MyName(mon), name)];
    }

    /// <summary>A creature's special deed's line: cast 169 to 171, resisted 172 to 174 by the deed.</summary>
    // orig: OpSpecOp_ (combat.c); as the original behaves, not function-tested
    // C: the buffer is sent with the cast line, or the resisted line copied over it; the third ending (the cast line and combatstr[51]) is unreachable (SpecialDeedLine)
    public IReadOnlyList<string> SpecialDeed(int mon, int deed, SpecialDeedLine line)
    {
        if ((uint)deed > 2)
        {
            return [];
        }
        var name = MyName(mon);
        return [C((line == SpecialDeedLine.Resisted ? 172 : 169) + deed, name)];
    }

    /// <summary>A smash's line: combatstr[189] with the attacker's name and the prop's.</summary>
    // orig: ExecSmash_ (combat.c); as the original behaves, not function-tested
    public IReadOnlyList<string> Smash(int attacker, int slot) => [C(189, MyName(attacker), names.PropName(slot))];

    /// <summary>
    /// A spell's casting line: a spell (a row under 1000) says combatstr[38] with the caster's and the spell's names; a creature's ability (1000 and up) its own
    /// line (<see cref="CastFormat"/>). A cast that fizzled or was spoiled is the same line with the failure's text joined on (combatstr[166] for a failed
    /// spell, combatstr[51] for one an affliction spoiled); one line in all, as OpSpell_ sends it.
    /// </summary>
    /// <remarks>
    /// Known difference: the stance ability (1034) is reported after OpSpell_ turned it into 1003, 1004 or 1021, so the 1004 turn shows combatstr[44]
    /// where the original shows 1034's combatstr[43]: the function test of OpSpell_ shows it (224 of 12,000 states, all of them this case; 0 when the spell before the
    /// turn is passed). The fix is SpellCasting's: pass the spell before the turn to CastReport.
    /// </remarks>
    // orig: OpSpell_ (combat.c); as the original behaves (its jump table, cases 1000 to 1046; the fizzle's strcat); the format is
    // function-tested (CastFormat), the joined failure text is not (strcat is inlined and its buffer is not logged)
    public IReadOnlyList<string> Cast(int mon, int target, CastLine line, int spell)
    {
        var format = CastFormat(spell, target);
        var text = format == SpellCastLine ? C(format, MyName(mon), names.SpellName(spell))
            : format is ChargedLine or AbilityAtLine ? C(format, MyName(mon), MyName(target)) : C(format, MyName(mon));
        return line switch
        {
            CastLine.Fizzled => [text + strings.Combat(FailedCastLine)],
            CastLine.Spoiled => [text + strings.Combat(SpoiledCastLine)],
            _ => [text],
        };
    }

    /// <summary>
    /// The combat string a cast's line is formatted from: combatstr[38] for a spell (a row under 1000); for a creature's ability its own, by OpSpell_'s jump table;
    /// 191 and 215 also name the target (a party member for 1014's, any for 1017's).
    /// </summary>
    // orig: OpSpell_ (combat.c); the switch (sub eax, 0x3E8; above 1046 the default); 1014, 1017
    // as the original behaves; tests: WW.FunctionTests DeedAdapters (OpSpell_, the format given to sprintf_)
    public static int CastFormat(int spell, int target) => spell switch
    {
        < FirstAbility => SpellCastLine,
        1014 => target is >= 0 and < CreatureTable.PartySlots ? ChargedLine : 192,
        1017 => target >= 0 ? AbilityAtLine : 216,
        _ => AbilityFormat(spell),
    };

    private const int FirstAbility = 1000, SpellCastLine = 38, FailedCastLine = 166, SpoiledCastLine = 51, OtherAbilityLine = 50, ChargedLine = 191, AbilityAtLine = 215;

    // the ability's combatstr index by OpSpell_'s jump table (cited at CastFormat); the ones not listed (1005, and above 1046) take combatstr[50]
    private static int AbilityFormat(int spell) => spell switch
    {
        1000 => 39, 1001 => 40, 1002 or 1025 => 41, 1003 or 1018 or 1021 or 1023 or 1024 or 1028 or 1034 => 43, 1004 => 44, 1006 => 42, 1007 => 45, 1008 => 46,
        1009 => 47, 1010 => 48, 1011 => 49, 1012 => 164, 1013 => 190, 1015 or 1029 => 198, 1016 => 171, 1022 => 218, 1031 => 220, 1032 => 221, 1035 => 222,
        1036 => 223, 1040 or 1041 or 1042 => 227, 1043 => 228, 1044 => 229, 1045 => 231,
        1019 or 1020 or 1026 or 1027 or 1030 or 1033 or 1037 or 1038 or 1039 or 1046 => 217,
        _ => OtherAbilityLine,
    };

    /// <summary>The name of a monster record, or the level's unknown-monster text (spokestr[162]).</summary>
    // orig: GetMonRecName_ (combat.c); a successful summon has loaded the record by the time this line is formatted
    public static string RecordName(int id, IReadOnlyDictionary<int, string>? records, string unknown) =>
        records is not null && records.TryGetValue(id, out var name) ? name : unknown;

    // SlayMonster_'s lines: 140 resisted, 141 struck, 142 died
    private IReadOnlyList<string> SlayText(SlayLine line, string name) => line switch
    {
        SlayLine.Resisted => [C(140, name)],
        SlayLine.Struck => [C(141, name)],
        SlayLine.Died => [C(142, name)],
        _ => [],
    };

    /// <summary>A spell's line, as SpellCollide_ leaves it in its buffer; the spell sends it when <see cref="ICombatLog.Report(in SpellReport)"/> is called.</summary>
    // orig: SpellCollide_ (combat.c), HealMonster_ (combat.c), SlayMonster_ (combat.c); as the original behaves, not function-tested
    // C: a text line is its combat string with the name and the amount; heal: 2 cannot, 4 healed, 5 a vampire healed (name, amount); slay: 140 resisted,
    // 141 struck, 142 died
    public IReadOnlyList<string> Spell(in SpellReport r)
    {
        if (r.Kind == SpellLineKind.Summoned)
        {
            return [C(r.Line, r.Amount, RecordName(r.Mon, names.RecordNames, strings.Text(5162)))];
        }
        var name = r.Mon >= 0 ? MyName(r.Mon) : string.Empty;
        return r.Kind switch
        {
            SpellLineKind.Text => [C(r.Line, name, r.Amount)],
            // the healed amount is the report's
            SpellLineKind.Heal => (HealLine)r.Line switch
            {
                HealLine.CannotHeal => [C(2, name)],
                HealLine.Healed => [C(4, name, r.Amount)],
                HealLine.VampireHealed => [C(5, name, r.Amount)],
                _ => [],
            },
            SpellLineKind.Slay => SlayText((SlayLine)r.Line, name),
            // DamageMonster_'s line in the spell's buffer: the death's or the survival's
            SpellLineKind.Effect => [DeathLine(r.Mon, name)],
            _ => [],
        };
    }
}
