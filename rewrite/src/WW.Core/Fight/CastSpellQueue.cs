using WW.Core.Creatures;

namespace WW.Core.Fight;

/// <summary>
/// A spell is cast: the queue entries its effect makes, fired when the caster's animation reaches its frames. Most effects queue a visual effect at the target
/// (with the spell, an attachment point and flags) and a sound; the summonings queue the spell itself as a deed. Which entries, and on whom, is the rule; what
/// the effect and the sound look and sound like is presentation's.
/// </summary>
// orig: CastSpell_ (combat.c); as the original behaves: a switch over the spell row's external id (+0x20), or the creature spell's own number (1000 and up),
// compared unsigned; each case calls ATQAnimEfx_ then ATQAnimSfx_, or ATQAnimEvent_ then ATQAnimSfx_, with the animation the deed chose (gIAnimset);
// the table below was as the original behaves by walking every case; tests: WW.FunctionTests SpellLineAdapters
public sealed class CastSpellQueue(CreatureTable table, IReadOnlyList<SpellFacts> spells, AttackQueue queue, FightRules rules)
{
    private const int MonsterSpells = 1000, NoSound = -1, NoAttach = -1, NoArgument = -1;
    private const int DeedSpell = 16;
    // the attachment points of the rotating creature spells by the caster's counter (+0x6C): 2, 1, otherwise
    private const int AttachTurnTwo = 22, AttachTurnOne = 21;

    /// <summary>The entries one effect queues.</summary>
    /// <param name="Effect">The visual effect (<c>ATQAnimEfx_</c>'s effect).</param>
    /// <param name="Attach">Where it attaches on the body, -1 nowhere.</param>
    /// <param name="Sound">The sound queued after it, -1 none.</param>
    /// <param name="Flags">The effect's flags.</param>
    /// <param name="OnCaster">The entries are at the caster, whatever the target.</param>
    /// <param name="NoArgument">The effect carries -1, not the spell.</param>
    /// <param name="AttachByTurn">The attachment follows the caster's counter of the rotating spell.</param>
    /// <param name="OnSelf">A spell cast on oneself shows this effect at the caster, unattached, instead (0: the same entries).</param>
    /// <param name="IsDeed">The spell itself is queued as a deed (the summonings), then the sound.</param>
    // new: one row of the table this file builds from CastSpell_'s cases (castsim2.py walked the original)
    private readonly record struct Cue(int Effect, int Attach, int Sound, short Flags = 0, bool OnCaster = false, bool NoArgument = false, bool AttachByTurn = false,
        int OnSelf = 0, bool IsDeed = false)
    {
        public static Cue Deed(int sound) => new(0, NoAttach, sound, IsDeed: true);
    }

    /// <summary>The caster casts the spell (a row of the spell table, or a creature spell's number) at the target: its entries are queued.</summary>
    // orig: CastSpell_ (combat.c); as the original behaves (eax spell, edx caster, ebx target)
    public void Cast(int spell, int caster, int target)
    {
        var effect = spell >= MonsterSpells ? spell : spells[spell].Id;
        if (CueOf(effect) is not { } cue)
        {
            return;
        }
        var animation = rules.Animation;
        if (cue.IsDeed)
        {
            queue.AddDeed(caster, animation, target, DeedSpell, spell);
            queue.AddSound(caster, animation, target, cue.Sound);
            return;
        }
        var at = cue.OnCaster ? caster : target;
        if (cue.OnSelf != 0 && target == caster)
        {
            queue.AddEffect(caster, animation, caster, cue.OnSelf, spell, NoAttach, 0);
            queue.AddSound(caster, animation, caster, cue.Sound);
            return;
        }
        var attach = cue.AttachByTurn ? AttachOf(table[caster].CorpseTurn, cue.Attach) : cue.Attach;
        queue.AddEffect(caster, animation, at, cue.Effect, cue.NoArgument ? NoArgument : spell, attach, cue.Flags);
        if (cue.Sound != NoSound)
        {
            queue.AddSound(caster, animation, at, cue.Sound);
        }
    }

    // orig: CastSpell_ (combat.c); the rotating spells 1003, 1004 and 1021: the caster's counter (+0x6C, which OpSpell_ steps) picks the attachment
    private static int AttachOf(short turn, int otherwise) => turn switch { 2 => AttachTurnTwo, 1 => AttachTurnOne, _ => otherwise };

    // orig: CastSpell_ (combat.c); every case of its switch, as the original behaves; an id with no case queues nothing
    private static Cue? CueOf(int effect) => effect switch
    {
        2 or 7 or 13 or 69 or 70 => new(48, -1, 10),
        3 or 14 or 62 => new(87, -1, 10),
        4 => new(44, -1, 52),
        5 or 1040 or 1041 or 1042 => new(87, -1, 64),
        6 => new(48, -1, 53),
        8 or 64 or 85 => new(88, -1, 10),
        9 or 1002 or 1025 => new(22, 17, 59),
        10 => new(86, -1, 59),
        11 or 15 => new(48, -1, 61),
        12 => new(27, -1, 56),
        17 => new(9, 14, 67),
        18 or 89 or 92 or 95 or 1016 => new(88, -1, 64),
        19 => new(87, -1, 63),
        20 => new(89, 14, 54),
        21 or 28 => new(17, 14, 54),
        22 => new(84, 14, 64),
        23 => new(95, -1, 59),
        24 => new(0, 14, 11),
        25 => new(25, 18, 11),
        26 => new(82, -1, 64),
        27 => new(41, -1, 11),
        29 or 81 => new(86, -1, 53),
        30 or 76 => new(9, 14, 67, OnSelf: 85),
        31 => new(4, 14, 11),
        32 => new(69, -1, 11),
        33 => new(61, -1, 11),
        35 => new(73, 14, 604),
        36 => new(78, -1, 64),
        37 or 39 or 44 or 55 or 73 or 79 or 80 => new(87, -1, 53),
        38 or 94 => new(88, -1, 609),
        41 or 97 or 1000 => new(23, -1, 63),
        42 or 83 => new(94, 14, 59),
        43 or 1028 => new(24, 18, 604),
        45 => new(8, 14, 57),
        46 => new(93, -1, 608),
        47 or 49 or 50 or 51 => new(33, -1, 61),
        48 => new(63, -1, 604),
        52 => new(87, -1, 609),
        53 or 1022 => new(91, -1, 64),
        54 or 56 or 1008 or 1043 => new(86, -1, 64),
        57 or 74 or 91 => new(85, -1, 65),
        58 or 63 => new(5, -1, 53, Flags: 32),
        59 => new(49, -1, 611),
        60 => new(50, -1, 611),
        61 => new(77, 14, 59),
        65 => new(20, -1, 66),
        66 => new(68, -1, 64),
        67 or 84 => new(86, -1, 10),
        71 => new(67, 18, 11),
        72 => new(13, 14, 13),
        75 => new(74, 14, 11),
        77 => new(6, 14, 12),
        82 => new(2, 14, 60, OnSelf: 87),
        86 => new(85, -1, 53),
        87 => new(62, -1, 11),
        90 => new(90, 14, 62),
        93 or 98 or 102 => new(88, -1, 605),
        96 => new(10, 14, 58),
        99 or 105 => new(11, 14, 55),
        100 or 1012 => new(85, -1, 64),
        103 => new(70, 14, 60, OnSelf: 88),
        104 => new(75, -1, 605),
        1001 => new(81, 18, NoSound),
        1003 => new(24, 18, 604, AttachByTurn: true),
        1004 => new(25, 18, 11, AttachByTurn: true),
        1005 => new(26, -1, 54),
        1006 => new(22, 18, 59),
        1007 or 1009 => new(88, -1, 64, Flags: 4),
        1010 => new(88, -1, 64, OnCaster: true),
        1011 => new(87, -1, 64, OnCaster: true),
        1013 => new(46, 14, 60, OnSelf: 87),
        1014 => new(88, 14, 605),
        1015 or 1029 => new(21, 18, NoSound),
        1017 => new(88, -1, 64, NoArgument: true),
        1018 => new(89, 18, 54),
        1019 or 1020 or 1026 or 1027 or 1030 or 1031 or 1033 or 1037 or 1038 or 1039 or 1044 or 1046 => Cue.Deed(64),
        1021 => new(67, 18, 11, AttachByTurn: true),
        1023 or 1024 => new(96, 18, 64),
        1032 => new(2, 18, 13),
        1035 => new(23, 18, 63),
        1036 => new(82, 17, 64),
        1045 => new(46, 14, 60),
        _ => null,
    };
}
