using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.Items;
using WW.Core.Missiles;
using WW.Core.PartyMovement;
using WW.Core.Walking;
using WW.Core.World;

namespace WW.Core.Fight;

/// <summary>
/// The rules put together over the fight: the character sheet's derived values, the weapon choice, a kill's bookkeeping, the spells' rules and casting,
/// theft and hiding, using items, special deeds and smashing. The turns reach them through <see cref="FightTurnSeams"/>, the fight through
/// <see cref="PortedFightSeams"/> and the queue through <see cref="PortedQueueDeeds"/>.
/// </summary>
// new: the composition of the deeds' functions (fight.md); each call stands where the original makes it
public sealed class FightDeeds
{
    /// <summary>
    /// Builds them over the fight, its tables and its seams. A cast's queue entries and an enchantment's end are C#. Given the creatures'
    /// search by radius, the helpers' seams and the line helpers' seams, the spells' helpers and line helpers answer what the spell reaching its target calls;
    /// <paramref name="effectSeams"/> answers the rest. Given the missiles' parts, the queue's missiles fly in the
    /// C#; given the charges' parts, a thrown or shot item's charges are spent by the item rules; given the summons' parts, summoning is C#.
    /// </summary>
    public FightDeeds(Fight fight, CreatureTable table, ObjectWorld world, Party party, IReadOnlyList<ItemKind> items, IReadOnlyList<SpellFacts> spells, WorldStates states,
        FightSounds sounds, CreatureDecisions decisions, PartyMotion motion, SpellWorld spellWorld, GameRandom random, IFightSeams seams, IFightDeedWorldSeams deedSeams,
        ISpellWorldSeams effectSeams, TargetSearch targets, ISpellHelperWorldSeams helpers, ISpellLineSeams lineSeams, MissileParts? missiles = null,
        ChargeParts? charges = null, SummonParts? summons = null)
    {
        Party = party;
        Enchantments = new Enchantments(table, world, spellWorld, fight.Book, seams, deedSeams);
        CastQueue = new CastSpellQueue(table, spells, fight.Queue, fight.Rules);
        var deeds = new PortedDeedSeams(deedSeams, CastQueue, Enchantments, charges?.Inventory);
        Sheet = new CharacterSheet(table, party);
        Air = new AirSupply(table, party, Sheet);
        Weapons = new WeaponChoice(table, world, party, items, deeds);
        Bookkeeping = new KillBookkeeping(table, world, party, fight.Book, states, deeds);
        Spells = new SpellRules(table, party, spells, fight.Rules, fight.Specials, fight.Landing, Sheet, fight.Flags, fight.Book, sounds, random, seams, deeds, fight);
        Casting = new SpellCasting(table, party, spells, fight.Rules, fight.Queue, Spells, states, random, seams, deeds);
        Theft = new Deeds(table, world, party, items, fight.Rules, fight.Queue, fight.Landing, Sheet, fight.Book, Bookkeeping, decisions, random, seams, deeds);
        Use = new UseDeeds(table, world, party, items, spells, fight.Rules, fight.Queue, Sheet, Bookkeeping, Spells, random, seams, deeds);
        if (summons is not null)
        {
            Summons = new Summoning(table, world, summons.Terrain, summons.State, summons.Trig, fight.Damage, summons.RulesHere, summons.Seams);
            lineSeams = new PortedLineSeams(lineSeams, Summons);
        }
        Lines = new SpellLines(table, party, world, spellWorld, LineWorld, fight.Book, fight.Rules, Spells, fight.Specials, fight.Landing, decisions, Sheet,
            random, seams, lineSeams);
        Effects = new SpellEffects(table, world, party, targets, spellWorld, Spells, fight.Specials, fight.Landing, fight.Damage, Sheet, decisions, Enchantments, fight.Book,
            sounds, random, seams, fight, deeds, effectSeams, new PortedSpellHelperSeams(helpers, Air));
        _placed = new PortedSpellEffects(effectSeams, world, Effects, Enchantments, Lines);
        Collide = new SpellCollide(table, party, spells, world, motion, spellWorld, Spells, fight.Specials, fight.Damage, Sheet, random, fight, _placed);
        if (missiles is not null)
        {
            var sweep = missiles.Collider is { } collider ? new LevelObjectSweep(table, world, collider) : null;
            var missileSeams = new PortedMissileSeams(missiles.Seams, fight, Spells, sweep, missiles.ItemDeeds, SpellHitsAt);
            var flight = new MissileFlight(missiles.Table, table, world, items, random, missiles.Trig, new ModelSweep(table, world, random, missileSeams),
                missiles.RulesHere, missileSeams);
            Launcher = new MissileLauncher(table, flight);
        }
        if (charges is not null)
        {
            Charges = new ChargeRules(items, table, charges.Party, charges.Inventory, Weapons, random, charges.Seams);
        }
    }

    /// <summary>Summoning, when the summons' parts and the line helpers' seams were given.</summary>
    public Summoning? Summons { get; }

    /// <summary>The air under water: a spell that gives air fills it.</summary>
    public AirSupply Air { get; }

    /// <summary>The item rules' spending of a thrown or shot item's charges, when the charges' parts were given.</summary>
    public ChargeRules? Charges { get; }

    /// <summary>The member facts only the line helpers keep yet (the NPC regard, the raise draw): exposed for a test that compares them.</summary>
    public SpellLineWorld LineWorld { get; } = new();

    /// <summary>The queue's missiles' launch and their flight, when the missiles' parts were given.</summary>
    public MissileLauncher? Launcher { get; }

    /// <summary>The enchantments.</summary>
    public Enchantments Enchantments { get; }
    /// <summary>The spells' helpers.</summary>
    public SpellEffects Effects { get; }
    /// <summary>The spells' line helpers.</summary>
    public SpellLines Lines { get; }
    /// <summary>The queue entries a cast makes.</summary>
    public CastSpellQueue CastQueue { get; }

    /// <summary>The party's records.</summary>
    public Party Party { get; }
    /// <summary>The character sheet's derived values.</summary>
    public CharacterSheet Sheet { get; }
    /// <summary>The weapon choice.</summary>
    public WeaponChoice Weapons { get; }
    /// <summary>A kill's bookkeeping.</summary>
    public KillBookkeeping Bookkeeping { get; }
    /// <summary>The spells' small rules.</summary>
    public SpellRules Spells { get; }
    /// <summary>Choosing and starting spells.</summary>
    public SpellCasting Casting { get; }
    /// <summary>Theft and hiding.</summary>
    public Deeds Theft { get; }
    /// <summary>Using items, special deeds, smashing.</summary>
    public UseDeeds Use { get; }
    /// <summary>A spell reaching its target.</summary>
    public SpellCollide Collide { get; }

    private readonly PortedSpellEffects _placed;

    /// <summary>A spell reaches its target at a point (a bomb's burst): the area effects centre on the point.</summary>
    // orig: SpellCollide_ (combat.c) with the bomb's position as the place (ExecMissileBomb_)
    public void SpellHitsAt(int spell, int caster, int target, Vec3 place)
    {
        _placed.Landing = place;
        Collide.Hit(spell, caster, target, PortedSpellEffects.AtPlace);
    }

    /// <summary>A spell reaches its target.</summary>
    // orig: SpellCollide_ (combat.c); C# (SpellCollide.Hit)
    public void SpellHits(int spell, int caster, int target, int at) => Collide.Hit(spell, caster, target, at);
}

/// <summary>What the missiles' flight is built over beside the fight's tables: the 32 slots, the trigonometry, whether this machine flies them, and the seams.</summary>
/// <param name="Table">The missile slots.</param>
/// <param name="Trig">The sine and cosine tables.</param>
/// <param name="RulesHere">This machine runs the rules (single player, or the network game's controller).</param>
/// <param name="Seams">The flight's seams; the fight's own are answered by <see cref="PortedMissileSeams"/>.</param>
/// <param name="Collider">The walk's object tests: given, the sweep through the level's objects and wall tiles is C#; null, it is <paramref name="Seams"/>'.</param>
/// <param name="ItemDeeds">The item deeds: given, a thrown weapon's return is C# (items part 2's <c>OpReturnItem_</c>); null, it is <paramref name="Seams"/>'.</param>
// new: the parameters of MissileFlight that are not the fight's
public sealed record MissileParts(MissileTable Table, TrigTables Trig, bool RulesHere, IMissileWorldSeams Seams, Physics.ObjectCollider? Collider = null, ItemDeeds? ItemDeeds = null);

/// <summary>What the item rules' charges are built over beside the fight's tables: the members as the item rules see them, their inventory, and the seams.</summary>
/// <param name="Party">The six members (null where none).</param>
/// <param name="Inventory">The inventory rules over them.</param>
/// <param name="Seams">The charges' seams (the creature's hand swap and re-quivering are the weapon choice's, inside <see cref="ChargeRules"/> since items part 2).</param>
// new: the parameters of ChargeRules that are not the fight's
public sealed record ChargeParts(IReadOnlyList<PartyMember?> Party, Inventory Inventory, IChargeSeams Seams);

/// <summary>What summoning is built over beside the fight's tables: the outdoor map, the summoned creatures' slots, the trigonometry, whether this machine runs the rules, and the seams.</summary>
/// <param name="Terrain">The outdoor map (<c>gTerrain</c>), or null when none is loaded.</param>
/// <param name="State">The summoned creatures' slots and the grid of places.</param>
/// <param name="Trig">The sine and cosine tables.</param>
/// <param name="RulesHere">This machine runs the rules (single player, or the network game's controller).</param>
/// <param name="Seams">Summoning's seams.</param>
// new: the parameters of Summoning that are not the fight's
public sealed record SummonParts(Func<Physics.TerrainTiles?> Terrain, ConjureState State, TrigTables Trig, bool RulesHere, ISummonSeams Seams);
