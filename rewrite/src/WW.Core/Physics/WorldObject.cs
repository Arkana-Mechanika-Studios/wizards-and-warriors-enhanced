using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.World;

namespace WW.Core.Physics;

/// <summary>What the physics knows about how an object moved: <c>physics_state</c> in semantics/graphobj.flags.csv.</summary>
// orig: world_move_ (wcoll.c); the bits of GRAPHOBJ +0x7C, as the original behaves; tests: WorldMoveOracleTests
[Flags]
public enum PhysicsState : byte
{
    /// <summary>No bit set.</summary>
    None = 0,
    /// <summary>The last move ended on a floor.</summary>
    OnGround = 0x01,
    /// <summary>A jump is lifting the object.</summary>
    Jumping = 0x02,
    /// <summary>A jump was asked for this frame.</summary>
    JumpWish = 0x04,
    /// <summary>The last move ran into a wall.</summary>
    AtWall = 0x08,
    /// <summary>In the second liquid, or a floating prop in water.</summary>
    InLiquid = 0x10,
    /// <summary>The last move ran into a ceiling.</summary>
    AtCeiling = 0x20,
    /// <summary>A jump begun under a ceiling: no sideways movement during it.</summary>
    NoSideways = 0x40,
    /// <summary>Copy of the collide flag for steep ground.</summary>
    Steep = 0x80,
}

/// <summary>A creature's movement bits: <c>move_flags</c> in semantics/monster.csv.</summary>
// orig: world_physics_ (wcoll.c); the bits of MONSTER +0x270, as the original behaves; tests: WorldMoveOracleTests
[Flags]
public enum MoveFlags : byte
{
    /// <summary>No bit set.</summary>
    None = 0,
    /// <summary>A blast or leap is carrying it.</summary>
    Impulse = 0x04,
    /// <summary>Its head is under water.</summary>
    HeadUnder = 0x08,
    /// <summary>It is in water.</summary>
    InWater = 0x10,
    /// <summary>It flies.</summary>
    Hover = 0x20,
    /// <summary>It levitates.</summary>
    Levitate = 0x40,
    /// <summary>It keeps no head-above-water limit (meaning UNCERTAIN in the table).</summary>
    Straight = 0x80,
}

/// <summary>A creature's second movement bits: <c>move_flags2</c> in semantics/monster.csv.</summary>
// orig: world_physics_ (wcoll.c); the bits of MONSTER +0x271, as the original behaves; tests: WorldMoveOracleTests
[Flags]
public enum MoveFlags2 : byte
{
    /// <summary>No bit set.</summary>
    None = 0,
    /// <summary>It is under water, head and all (meaning UNCERTAIN): an item's spell may fizzle or turn on its caster.</summary>
    Submerged = 0x01,
    /// <summary>It moved this frame while flying or swimming.</summary>
    Moved = 0x02,
    /// <summary>It sinks at twice the swim rate.</summary>
    Sinking = 0x04,
    /// <summary>The sinking ended on a floor.</summary>
    Landed = 0x08,
    /// <summary>It touches a ladder.</summary>
    Ladder = 0x10,
}

/// <summary>A voice record's two countdowns, shared by the creatures of a type: the idle sound and the growl; and the record's sounds by kind.</summary>
// orig: MonsterUpdateMON_ (monster.c); the type's +0x150 record, words +0x1A and +0x24
public sealed class WalkVoice
{
    /// <summary>Milliseconds to the idle sound.</summary>
    public int Idle;
    /// <summary>Milliseconds to the growl.</summary>
    public int Growl;

    /// <summary>
    /// The record's sounds by kind (0 idle, 1 growl, 2 wound, 3 death, 4 attack, ...): how many there are to pick from and their numbers. Empty for a type with no
    /// sound record (the original's zeroed block): every kind has none.
    /// </summary>
    // orig: MonRec_Load_ (monster.c); the D6MONSND record it reads to +0x150
    public IReadOnlyList<VoiceSounds> Kinds { get; init; } = [];
}

/// <summary>One kind of sound of a voice record.</summary>
/// <param name="Count">How many of <paramref name="Numbers"/> one is picked from (the record's byte).</param>
/// <param name="Numbers">The sound numbers (three in the record).</param>
// orig: GetMonSound_ (combat.c); the record's 10-byte entry it reads
public sealed record VoiceSounds(int Count, IReadOnlyList<short> Numbers);

/// <summary>What a creature's type says about moving, from its template record.</summary>
/// <param name="KindFlags">The movement kind byte (+0x131).</param>
/// <param name="KindFlags2">The second movement kind byte (+0x132).</param>
/// <param name="Class">The class word (+0x16).</param>
/// <param name="CruiseHeight">The cruising height (+0x8A).</param>
/// <param name="Mass">The template's mass word (+0x24): a monster's climbing reach is its height less this.</param>
// orig: world_move_ (wcoll.c); template bytes +0x131, +0x132, words +0x16, +0x8A, as the original behaves; tests: WorldMoveOracleTests
// orig: CanClimbWall_ (wcoll.c); the template word +0x24 (Mass), as the original behaves
public sealed record CreatureType(byte KindFlags, byte KindFlags2, short Class, short CruiseHeight, short Mass = 0)
{
    /// <summary>It never moves.</summary>
    public bool IsStationary => (KindFlags & 0x80) != 0;

    /// <summary>The template's gender, clan, role and alignment words (+0x1A, +0x1C, +0x1E, +0x20), which the NPCs' scripts read (additive).</summary>
    // orig: EvalExpr_ (npc.c); its reads of the template for who -2 and creature slots
    public short Gender { get; init; }

    /// <inheritdoc cref="Gender"/>
    public short Clan { get; init; }

    /// <inheritdoc cref="Gender"/>
    public short Role { get; init; }

    /// <inheritdoc cref="Gender"/>
    public short Alignment { get; init; }

    /// <summary>The two animation sets an NPC plays in modes 8 and 9 (+0x84, +0x86) (additive).</summary>
    // orig: GetNPCModeAnim_ (npc.c); its reads of the template words +0x84 and +0x86
    public short NpcAnimationA { get; init; }

    /// <inheritdoc cref="NpcAnimationA"/>
    public short NpcAnimationB { get; init; }

    /// <summary>Its body is a turning object: a ship, or moved like one.</summary>
    public bool HasTurningBody => (KindFlags & 0x40) != 0 || (KindFlags2 & 1) != 0;

    /// <summary>The chance (0..100) a flier-capable type takes to the air (+0x121).</summary>
    public byte FlyChance { get; init; }

    /// <summary>How many come when it is summoned (+0x13C count, +0x140 sides, +0x144 bonus): the most a summoning makes, capped by the spell's count.</summary>
    public Fight.Dice Appearing { get; init; }

    /// <summary>The template's name (+0x000), which a random encounter remembers for the party's trackers.</summary>
    // orig: GenerateEncounter_ (genenc.c); its strcpy of the template's first bytes to gTrackMonName
    public string Name { get; init; } = "";

    /// <summary>The group that may come after an encounter of this type (+0x148 percent, +0x14A kind, +0x14C the other kind).</summary>
    // orig: GenerateEncounter_ (genenc.c); its reads of the template words +0x148, +0x14A, +0x14C
    public Encounters.EncounterCompanions Companions { get; init; }

    /// <summary>The shadow texture (+0x88, -1 for none): <c>SetMonsterShadow_</c> hands it to the body.</summary>
    public short Shadow { get; init; }

    /// <summary>The type id (+0xB0): 33 never walks.</summary>
    public short TypeId { get; init; }

    /// <summary>The gait flags byte (+0x130): bit 8 can run.</summary>
    public byte GaitFlags { get; init; }

    /// <summary>The most mana of each of the six schools (+0xFC): a mana food fills a school to it.</summary>
    public short[] MaxMana { get; init; } = new short[6];

    /// <summary>The spell or item of its first special attack (+0x90).</summary>
    public short Item1 { get; init; }

    /// <summary>The spell or item of its second special attack (+0x92).</summary>
    public short Item2 { get; init; }

    /// <summary>A range that replaces the default ones when set (+0x94).</summary>
    public int RangeOverride { get; init; }

    /// <summary>It can fight hand to hand (+0x118).</summary>
    public byte CanMelee { get; init; }

    /// <summary>The percent chance it casts from its own list (+0x119).</summary>
    public byte CastChance { get; init; }

    /// <summary>The percent chance it uses its first special attack (+0x11B).</summary>
    public byte Item1SpellChance { get; init; }

    /// <summary>The percent chance it uses its second special attack (+0x11C).</summary>
    public byte Item2SpellChance { get; init; }

    /// <summary>The percent chance it steals (+0x11D).</summary>
    public byte StealChance { get; init; }

    /// <summary>Its level (+0x6C): practice against it stops at half of it; a third of it improves its natural weapons.</summary>
    public int Level { get; init; }

    /// <summary>Its size (+0x8E) against a weapon's heft.</summary>
    public short Size { get; init; }

    /// <summary>Its blood (+0x82): 0 red, 1 to 3 the hit's other effects; a vampire drinks only red.</summary>
    public short Blood { get; init; }

    /// <summary>Its treasure (+0xA8), dropped when it dies.</summary>
    public int Treasure { get; init; }

    /// <summary>The spells it may cast (+0x108, sixteen bytes by external id, 0 none).</summary>
    public IReadOnlyList<byte> Spells { get; init; } = [];

    /// <summary>How wary it is (+0x1E, meaning UNCERTAIN): 3 makes a theft from it 25 points harder.</summary>
    public short Wariness { get; init; }

    /// <summary>Its fighting skill (+0x80), as a party member's martial arts.</summary>
    public short Skill { get; init; }

    /// <summary>Frames after its bow animation begins before the arrow is in its hand (+0x12C).</summary>
    public int BowDelay { get; init; }
}

/// <summary>A party member or monster, as far as moving goes: named fields of semantics/monster.csv.</summary>
// orig: world_physics_ (wcoll.c); MONSTER fields; tests: WorldMoveOracleTests
public sealed class Creature
{
    /// <summary>The share of its height at which its chest is, where a spell aims at it and leaves it: three quarters.</summary>
    public const double ChestShare = 0.75;

    /// <summary><c>pos</c>: where it is, in world units. The caller puts the wanted place here before a move.</summary>
    public Vec3 Position;
    /// <summary><c>angle</c> (+0x1C): pitch, heading and roll in steps of 1/1024 of a turn.</summary>
    public Vec3 Angles;
    /// <summary><c>mat</c> (+0x28): its orientation, built from <see cref="Angles"/> by <see cref="PartyMovement.CreatureMotion.UpdateMatrix"/>.</summary>
    public Mat3 Orientation = Mat3.Identity;
    /// <summary><c>angle[1]</c> of the creature (+0x20): its heading in steps, which a ship's turn starts from.</summary>
    public float Angle { get => Angles.Y; set => Angles = Angles with { Y = value }; }
    /// <summary>The third row of its orientation (+0x40): the way it faces.</summary>
    public Vec3 Facing
    {
        get => new(Orientation.M20, Orientation.M21, Orientation.M22);
        set => Orientation = Orientation with { M20 = value.X, M21 = value.Y, M22 = value.Z };
    }
    /// <summary><c>last_displacement</c> (+0x50): the step its last move asked for.</summary>
    public Vec3 LastStep;
    /// <summary><c>fall_start_height</c> (+0x68): the height a fall began at, 0 when not falling.</summary>
    public int FallStart;
    /// <summary><c>walk_speed</c> (+0x70).</summary>
    public float WalkSpeed;
    /// <summary>The float at +0x74: a party member's movement budget in the fight ramp (meaning UNCERTAIN).</summary>
    public float MoveBudget;
    /// <summary>The word at +0xA8: the time until it thinks its path again (<c>MON_PATH_COST</c>).</summary>
    public int PathCost;
    /// <summary><c>path_state</c> (+0xB0): six path finder words, cleared when the player steers.</summary>
    public short[] PathState { get; } = new short[6];
    /// <summary>The walk goal (+0xBC): where the walking code takes the creature; an order's place (SetPCOrdersDest_).</summary>
    public Vec3 WalkGoal;
    /// <summary>The whole units to the walk goal at the creature's own height (+0xE4), as the order's aim left it.</summary>
    public int WalkDistance;
    /// <summary><c>previous_target</c> (+0xE8): the target a ready action locked, or -1.</summary>
    public int LockedTarget = -1;
    /// <summary>The creature it is after, -1 none; <c>target</c> (+0xF0): the walking AI's goal.</summary>
    public int Target = -1;
    /// <summary>Whether the target is held on purpose (+0xEC); the AI keeps it while the flag stands.</summary>
    public int TargetFlag;
    /// <summary>The point the path finder hands back: where it walks next (PATHST.next, +0x78).</summary>
    public Vec3 Way;
    /// <summary>The free width in that direction (+0x84).</summary>
    public float WayWidth;
    /// <summary>The goal the path finder had last time (+0x88), with its radius (+0x94).</summary>
    public Vec3 LastGoal;
    /// <summary>The radius of <see cref="LastGoal"/>.</summary>
    public float LastGoalRadius;
    /// <summary>The destination the path finder walks to (+0x98).</summary>
    public Vec3 PathGoal;
    /// <summary>The radius kept from the destination's model (+0xA4; 0: a place).</summary>
    public float GoalRadius;
    /// <summary>Milliseconds it still waits at a shut door (+0xAC).</summary>
    public int PathWait;
    /// <summary>The spot next to its target it walks to (+0xC8).</summary>
    public Vec3 RadiusDest;
    /// <summary>The point it turns and steps towards this frame (+0xD4).</summary>
    public Vec3 SteerPoint;
    /// <summary>The action's argument (+0x10A).</summary>
    public short ActionArg;
    /// <summary>The gait (+0x10C): 0 walk, 4 run, 5 flight.</summary>
    public short Gait;
    /// <summary>The hand an attack strikes with (+0x10C, the word the walk uses for its gait).</summary>
    public short AttackHand { get => Gait; set => Gait = value; }
    /// <summary>Game time left in the action (+0x110).</summary>
    public uint PhaseClock;
    /// <summary>The animation sequence playing (+0x11C).</summary>
    public short AnimSeq;
    /// <summary>Its kind (+0x0A): 26 must run.</summary>
    public short Kind;
    /// <summary>Its NPC species, 0 for a plain monster (+0x114).</summary>
    public short Species;
    /// <summary>The float at +0x60: not zero, it may not rise above where it started; a sinking body's floor.</summary>
    public float RiseLimit;
    /// <summary>The afflictions, one word per <see cref="Creatures.Affliction"/> (+0x214).</summary>
    public AfflictionWords Afflictions { get; } = new();
    /// <summary>A sinking body's step timer (+0x64).</summary>
    public int SinkClock;
    /// <summary>The fade's mode byte at +0x278 (3: the creature casts no spell of its own list).</summary>
    public byte FadeMode;
    /// <summary>The fade level byte at +0x279.</summary>
    public byte FadeLevel;
    /// <summary>The fade's direction at +0x27A: above 0 fading out, below 0 fading in, 0 none.</summary>
    public sbyte FadeDirection;
    /// <summary>The fade's last level at +0x27B.</summary>
    public byte FadeTarget;
    /// <summary>Milliseconds per fade step (+0x27C).</summary>
    public short FadePeriod;
    /// <summary>Milliseconds to the next step (+0x27E).</summary>
    public short FadeClock;
    /// <summary>The word at +0x258, which a summoning clears (meaning UNCERTAIN).</summary>
    public int SummonWord258;
    /// <summary>The breath of its own lungs (+0x280): the part of <see cref="Air"/> no worn tank holds.</summary>
    public short Breath;
    /// <summary>The most breath of its own lungs (+0x282): its score plus 10, a member's plus a fiftieth of its swimming points.</summary>
    public short BreathMax;
    /// <summary>The air the creature has (+0x284).</summary>
    public int Air;
    /// <summary>The most air it can have (+0x288).</summary>
    public int AirMax;
    /// <summary>Milliseconds until it next breathes under water (+0x28C).</summary>
    public int AirClock;
    /// <summary>Game time spent under water in a fight, towards the next cost in air (+0x290).</summary>
    public int AirDamage;
    /// <summary>The shadow's height offset, easing to 0 (+0x29C).</summary>
    public float ShadowOffset;
    /// <summary>A counter the action states reset (+0x2A4; meaning UNCERTAIN).</summary>
    public short ActionTimer;
    /// <summary>The creature it last bumped into (+0xE0), or -1.</summary>
    public short LastBump = -1;
    /// <summary>How many times in a row (+0xE2).</summary>
    public short BumpCount;
    /// <summary>The animation its action plays (+0x10E).</summary>
    public short ActionAnimation;
    /// <summary>What it carries in its hands and quiver (+0x126, item kinds): the weapon, the second hand's, two more, the ammunition (meaning UNCERTAIN of the middle two).</summary>
    public short[] Equipment { get; } = new short[5];
    /// <summary>A size-against-heft score (+0x1BC): its sign decides how a weapon too light or too heavy for the foe counts; added to the blow (meaning UNCERTAIN: might).</summary>
    public short Might;
    /// <summary>Its nimbleness (+0x1BE), added to its dodge (meaning UNCERTAIN).</summary>
    public short Agility;
    /// <summary>Armour beyond what it wears (+0x1C0).</summary>
    public short ArmorBonus;
    /// <summary>Its damage bonus (+0x1C2): above 0 a draw up to it is added, below 0 one is taken off.</summary>
    public short DamageBonus;
    /// <summary>The status byte at +0x1C8: 0x20 a state that helps its blows and hinders its dodge (meaning UNCERTAIN).</summary>
    public byte Status;
    /// <summary>The status byte at +0x1C9, cleared with the other when a creature kills itself (meaning UNCERTAIN).</summary>
    public byte Status2;
    /// <summary>Its tiredness (+0x200): a party member's dice weaken as it nears the member's limit.</summary>
    public short Fatigue;
    /// <summary>The turn its body is given as it falls (+0x6C), in steps of 1/1024 of a turn.</summary>
    public short CorpseTurn;
    /// <summary>The experience it is worth (+0x258).</summary>
    public int ExperienceValue;
    /// <summary>One bit per party member who hurt it (+0x272): the shares of its experience.</summary>
    public byte Damagers;
    /// <summary>Its strength (+0x1CC), against what a weapon needs.</summary>
    public short Strength;
    /// <summary>Its skill to hit (+0x202).</summary>
    public short Accuracy;
    /// <summary>Its dodge (+0x204).</summary>
    public short Defense;
    /// <summary>The armour it wears (+0x206).</summary>
    public short ArmorClass;
    /// <summary>Its shield's value (+0x208), 0 without one.</summary>
    public short ShieldValue;
    /// <summary>Steps of quickness (+0x1C6): each above 0 takes a part off its attack's wait, each below 0 adds one (meaning UNCERTAIN).</summary>
    public short Quickness;
    /// <summary>The blow's flags (+0x1CA): 1 a special blow, 2 an off-hand blow follows.</summary>
    public byte BlowFlags;
    /// <summary>The score the afflictions 9 and 12 roll against before they spoil an attack (+0x1D8; meaning UNCERTAIN).</summary>
    public short Composure;
    /// <summary>The time an action takes (+0x20C), in milliseconds.</summary>
    public int ActionTime;
    /// <summary>Time added once to the next action (+0x210).</summary>
    public int ExtraActionTime;
    /// <summary>The word at +0xFC: set from the missile when a thrown item leaves the hand, 0 when its weapon ran out (meaning UNCERTAIN).</summary>
    public int ThrownWord;
    /// <summary>The spell it is about to cast (+0xF4), or -1.</summary>
    public int CurrentSpell = -1;
    /// <summary>The item it is about to use (+0xF8), or -1.</summary>
    public int CurrentItem = -1;
    /// <summary>The reach of its weapon, from the item table (weapon at +0x126).</summary>
    public int WeaponReach;
    /// <summary>The second animation sequence (+0x11E).</summary>
    public short AnimSeqBack;
    /// <summary>The sequences queued after it (+0x120, three), -1 none: each moves up when one ends.</summary>
    public short[] LaterSequences { get; } = [-1, -1, -1];
    /// <summary>How many enchantments it has (+0x138).</summary>
    public short EnchantCount;
    /// <summary>The game time left on each enchantment (+0x17C, sixteen: the word after them is Might and Agility).</summary>
    public int[] EnchantTime { get; } = new int[16];
    /// <summary>The largest hit points (+0x1FE).</summary>
    public short MaxHitPoints;
    /// <summary>The eye polygon shown when shut (byte 5 of the object's polygon flags).</summary>
    public byte EyeShutShown;
    /// <summary>The eye polygon shown when open (byte 6 of the object's polygon flags).</summary>
    public byte EyeOpenShown;
    /// <summary>The model's polygon group count (object +0x68, then +0x68C, byte +0x88): only groups below it can be hidden or shown.</summary>
    public byte EyeParts;
    /// <summary>The voice record of its type (two countdowns the creatures of the type share).</summary>
    public WalkVoice? Voice;
    /// <summary>An NPC's range for greeting the party, in units (NPC record +0xE8).</summary>
    public int NpcGreetRange;
    /// <summary>An NPC's range for saying goodbye to a member it greeted, in units (NPC record +0xEC).</summary>
    public int NpcByeRange;
    /// <summary>Per party member: the NPC is not to speak to it (NPC record +0xCA).</summary>
    public byte[] NpcBusyFor { get; } = new byte[6];
    /// <summary>Per party member: already greeted (NPC record +0xC4).</summary>
    public byte[] NpcGreeted { get; } = new byte[6];
    /// <summary>Per party member: how long to wait before greeting again (NPC record +0xD0).</summary>
    public int[] NpcWait { get; } = new int[6];
    /// <summary>The actions queued on its NPC record for the script to take up (NPC record +0x208, at most 16).</summary>
    public NpcAction[] NpcActions { get; } = new NpcAction[16];
    /// <summary>How many actions are queued (NPC record +0x204).</summary>
    public int NpcActionCount;
    /// <summary>An NPC's stock for sale (NPC record +0x6C, eight item kinds; a negative kind is shown sold).</summary>
    public short[] NpcStock { get; } = new short[8];
    /// <summary>The prices of the stock (NPC record +0x7C).</summary>
    public int[] NpcPrices { get; } = new int[8];
    /// <summary>The loot a creature carries (+0x130, four item kinds; a negative kind counts by its size).</summary>
    public short[] Loot { get; } = new short[4];
    /// <summary>The kind of each enchantment (+0x13A): 3 hides it in the shadows.</summary>
    public short[] EnchantKinds { get; } = new short[17];
    /// <summary>The power of each enchantment (+0x15A): what it added, taken off again when it ends.</summary>
    public short[] EnchantPower { get; } = new short[16];
    /// <summary>The last two of its six mana words (+0x254); the first four share the bytes of afflictions 14 and 15 (+0x24C).</summary>
    public short[] ManaTail { get; } = new short[2];
    /// <summary>Its sleight of hand (+0x1D2, meaning UNCERTAIN): the theft's base chance.</summary>
    public short Sleight;
    /// <summary>A party member's player (pc +0): members of one player share the jump clock's flag.</summary>
    public int Player;
    /// <summary>A party member's follow byte (pc +10074), copied from its row's leader.</summary>
    public byte PartyFollow;
    /// <summary><c>water_y</c>: the water surface found by the physics flags.</summary>
    public float WaterY;
    /// <summary><c>height</c>: body height over the position.</summary>
    public float Height;
    /// <summary><c>action</c>: current action code.</summary>
    public ushort Action;
    /// <summary>The death state word at +0x20A; 0 is alive.</summary>
    public short DeathState;
    /// <summary><c>impulse_direction</c>: unit direction of a blast or leap.</summary>
    public Vec3 ImpulseDirection;
    /// <summary><c>impulse_speed</c>: its speed, in units per second.</summary>
    public float ImpulseSpeed;
    /// <summary><c>sink_time</c>.</summary>
    public int SinkTime;
    /// <summary><c>move_flags</c>.</summary>
    public MoveFlags Flags;
    /// <summary><c>move_flags2</c>.</summary>
    public MoveFlags2 Flags2;
    /// <summary>The template's movement facts; null for a creature with no template.</summary>
    public CreatureType? Type;
    /// <summary>The word at +8: the slot is in use when it is not 0.</summary>
    public short InUse;
    /// <summary>The AI flags word at +0xC: 0x20000000 cannot be targeted, 0x200000 (meaning UNCERTAIN) is passed through by the object test.</summary>
    public int AiFlags;
    /// <summary><c>riding</c> (+0x274): the creature it rides, or -1.</summary>
    public short Riding = -1;
    /// <summary>The word at +0x276, which the push code hands to <c>SetMonsterMount_</c> unless it is -1 (meaning UNCERTAIN: its mount or rider).</summary>
    public short Mount = -1;
    /// <summary>The template's mass (template +0x24), for a creature that is not a party member.</summary>
    public short TemplateMass;
    /// <summary>A party member's group (pc +10072): members of one group push as one.</summary>
    public byte Group;
    /// <summary>The next creature of the list <c>MonstersInRadius_</c> made, -1 at its end (+0x100); 0 in a record no list has held yet.</summary>
    public short NextInRadius;
    /// <summary>Its whole distance as that list measured it (+0x104).</summary>
    public float RadiusDistance;
    /// <summary>Whether it has a monster template (+0: not null; party members may have none).</summary>
    public bool HasTemplate;
    /// <summary>Its NPC record's facts for the target search (+0x118), null for none.</summary>
    public NpcFacts? Npc;
    /// <summary>The rest of its NPC record: its script and the script's state (+0x118), null for none (additive; the fields above stay where they are).</summary>
    public Scripts.NpcMind? Mind;
    /// <summary>The ability words +0x1D0, +0x1D2, +0x1D6, +0x1D8 a member's creature mirrors from its sheet (abilities 2, 3, 5, 6; the others are named above) (additive).</summary>
    public short[] OtherAbilities { get; } = new short[4];
    /// <summary>How far off it draws attention, in points of 1,024 units (+0x1C4; meaning UNCERTAIN).</summary>
    public short Threat;
    /// <summary>The perception it rolls against a hiding creature (+0x1CE; meaning UNCERTAIN).</summary>
    public short Spot;
    /// <summary>The stealth a searcher rolls against when it hides (+0x1D4; meaning UNCERTAIN).</summary>
    public short Sneak;
    /// <summary>A level-like value used in thirds (+0x1DA; meaning UNCERTAIN).</summary>
    public short Level;
    /// <summary>A percentage for keeping track of an unseen target (+0x1F6; meaning UNCERTAIN): the resistance of kind 13 (fear).</summary>
    public short Skill { get => Resistances[13]; set => Resistances[13] = value; }
    /// <summary>Its resistances by kind (+0x1DC, a word each), in percent.</summary>
    public short[] Resistances { get; } = new short[16];
    /// <summary>Its hit points (+0x1FC).</summary>
    public short HitPoints;
    /// <summary>
    /// A party member's afflictions as its character sheet keeps them (pc +0x1A0, written with those of the table): words 14 and 15 are the
    /// member's mana words. A member's creature shares its record's words (<see cref="ShareMemberRecord"/>); any other creature has words of its own.
    /// </summary>
    public AfflictionWords MemberAfflictions { get; private set; } = new MemberStatusWords().Afflictions;
    /// <summary>A party member's hit points as its character sheet keeps them (pc +0xF6, written when poison takes them).</summary>
    public short MemberHitPoints;
    /// <summary>A party member's mass (pc +254).</summary>
    public short MemberMass;

    /// <summary>It cannot be targeted, and other untargetable creatures pass through it.</summary>
    public bool CannotBeTargeted => (AiFlags & CreatureFlags.Untargetable) != 0;

    /// <summary>
    /// Makes <see cref="MemberAfflictions"/> the member record's own words, so that the afflictions the fight writes on the member and the mana its
    /// spells spend are one state, as in the original's memory (pc +0x1A0 to +0x1E3: <see cref="MemberStatusWords"/>).
    /// </summary>
    public void ShareMemberRecord(PartyMember record) => MemberAfflictions = record.StatusWords.Afflictions;

    /// <summary>
    /// The record is cleared to zero bytes: every field 0, every list of zeros, no template, voice, NPC record or mind; the member's
    /// afflictions its own again. Fields whose C# default is not 0 (the targets, the mount, the matrix) are 0 too, as the memory is.
    /// </summary>
    // orig: MonsterEntry_ (monster.c); its memset of the 680-byte record (gMonster[slot]); tests: CreatureEntryTests (every field after it)
    public void Clear()
    {
        Position = Angles = LastStep = WalkGoal = Way = LastGoal = PathGoal = RadiusDest = SteerPoint = ImpulseDirection = default;
        Orientation = default;
        FallStart = PathCost = WalkDistance = LockedTarget = Target = TargetFlag = PathWait = SinkClock = SummonWord258 = Air = AirMax = AirClock = AirDamage = 0;
        ExperienceValue = ActionTime = ExtraActionTime = ThrownWord = CurrentSpell = CurrentItem = WeaponReach = NpcGreetRange = NpcByeRange = NpcActionCount = 0;
        Player = SinkTime = AiFlags = 0;
        WalkSpeed = MoveBudget = WayWidth = LastGoalRadius = GoalRadius = RiseLimit = ShadowOffset = WaterY = Height = ImpulseSpeed = RadiusDistance = 0f;
        ActionArg = Gait = AnimSeq = Kind = Species = FadePeriod = FadeClock = Breath = BreathMax = ActionTimer = LastBump = BumpCount = ActionAnimation = 0;
        Might = Agility = ArmorBonus = DamageBonus = Fatigue = CorpseTurn = Strength = Accuracy = Defense = ArmorClass = ShieldValue = 0;
        Quickness = Composure = AnimSeqBack = EnchantCount = MaxHitPoints = Sleight = DeathState = InUse = Riding = Mount = TemplateMass = NextInRadius = 0;
        Threat = Spot = Sneak = Level = HitPoints = MemberHitPoints = MemberMass = 0;
        PhaseClock = 0;
        Action = 0;
        FadeMode = FadeLevel = FadeTarget = Status = Status2 = Damagers = BlowFlags = EyeShutShown = EyeOpenShown = EyeParts = PartyFollow = Group = 0;
        FadeDirection = 0;
        Flags = default;
        Flags2 = default;
        HasTemplate = false;
        Type = null;
        Voice = null;
        Npc = null;
        Mind = null;
        Array.Clear(PathState);
        Afflictions.Clear();
        Array.Clear(Equipment);
        Array.Clear(LaterSequences);
        Array.Clear(EnchantTime);
        Array.Clear(NpcBusyFor);
        Array.Clear(NpcGreeted);
        Array.Clear(NpcWait);
        Array.Clear(NpcActions);
        Array.Clear(NpcStock);
        Array.Clear(NpcPrices);
        Array.Clear(Loot);
        Array.Clear(EnchantKinds);
        Array.Clear(EnchantPower);
        Array.Clear(ManaTail);
        Array.Clear(OtherAbilities);
        Array.Clear(Resistances);
        MemberAfflictions = new MemberStatusWords().Afflictions;
    }
}

/// <summary>What the target search reads of an NPC's dialogue record.</summary>
/// <param name="TalkingTo">Whom it is in conversation with, -1 nobody (byte +0x65).</param>
/// <param name="BusyTime">Above 0 it does not look for a target this time (+0xC0; meaning UNCERTAIN).</param>
// orig: MonsterAIFindTarget_ (monster.c); the fields of the record at creature +0x118
public readonly record struct NpcFacts(sbyte TalkingTo, int BusyTime);

/// <summary>An action queued on an NPC's record: who did it, what, and with what (14 bytes an entry; the words at +4 and +8 are not written by the queue).</summary>
/// <param name="By">Who did it (+0): the member that struck it.</param>
/// <param name="Act">What (+2): 0 struck, 2 struck by a weapon that provokes (meaning UNCERTAIN beyond the fight's).</param>
/// <param name="Argument">Its argument (+6): the weapon.</param>
// orig: SetNPCAct_ (npc.c); the entries at NPC record +0x208; the dword at +0xA is cleared with each
public readonly record struct NpcAction(short By, short Act, short Argument)
{
    /// <summary>Where a resumed act (10) or a reply (8) starts the script (+4) (additive).</summary>
    public short Resume { get; init; }

    /// <summary>A reply's extra word, added to the answer for its echo (+8) (additive).</summary>
    public short Extra { get; init; }

    /// <summary>A talk act's typed text (the pointer at +0xA), null none (additive).</summary>
    public byte[]? Talk { get; init; }
}

/// <summary>The kinds <c>classify_graphobj_</c> tells apart.</summary>
// orig: classify_graphobj_ (wcoll.c); tests: WorldMoveOracleTests
public enum ObjectKind
{
    /// <summary>None of the three: only the state update runs.</summary>
    Other,
    /// <summary>A pushable prop.</summary>
    Prop,
    /// <summary>A party member or monster.</summary>
    Creature,
    /// <summary>An item lying in the world.</summary>
    Item,
}

/// <summary>A graphic object, as far as moving goes: named fields of semantics/graphobj.csv.</summary>
// orig: world_move_ (wcoll.c); GRAPHOBJ fields; tests: WorldMoveOracleTests
public sealed partial class WorldObject
{
    private const byte PropFixedFlag = 0x08;

    /// <summary><c>position</c>. A creature's place is <see cref="Creature.Position"/> during a move.</summary>
    public Vec3 Position;
    /// <summary><c>collision_base</c>: the hull's base point.</summary>
    public Vec3 CollisionBase;
    /// <summary><c>object_tag</c>: kind in the high byte, slot in the low word.</summary>
    public uint ObjectTag;
    /// <summary><c>object_flags</c>.</summary>
    public byte ObjectFlags;
    /// <summary><c>physics_state</c>.</summary>
    public PhysicsState State;
    /// <summary><c>tile_x</c> (+0x24): the terrain tile it is registered on, or -1: owned by <see cref="World.TerrainRegistry"/>.</summary>
    public short TileX;
    /// <summary><c>tile_z</c> (+0x26), or -1: owned by <see cref="World.TerrainRegistry"/>.</summary>
    public short TileZ = -1;
    /// <summary><c>leaf</c> (+0x28): the BSP leaf it is registered in, or -1: owned by <see cref="World.TerrainRegistry"/>.</summary>
    public short Leaf = -1;
    /// <summary><c>bsp</c> (+0x2A): the interior (bspListBSP entry) of that leaf, or -1.</summary>
    public short LeafInterior = -1;
    /// <summary><c>leafnext</c> (+4): the next object of the tile or leaf list it is on, or null; one link for both kinds of list.</summary>
    public WorldObject? RegistryNext;
    /// <summary><c>light</c> (+0x98): 0 to 31, from its tile's corners or its leaf; the renderer reads it. A new object is fully lit (renderer.md "Light 1").</summary>
    public sbyte Light = 31;   // C: GraphObj_Create_ (graphobj.c) sets its byte +152 to 31, a creature steps down from there
    /// <summary>The byte at +0x7D (<c>visible</c>): the registry clears it when the object stands on no tile and in no interior.</summary>
    public byte Visible;
    /// <summary>+0x7E: the shadow texture drawn under it (<c>SetMonsterShadow_</c>'s), <see cref="NoShadow"/> new (GraphObj_Create_), dead or buried.</summary>
    public byte ShadowTexture = NoShadow;
    /// <summary>The shadow byte of an object without a shadow (-1, the 0xFF <c>GraphObj_Create_</c> writes).</summary>
    public const byte NoShadow = 0xFF;
    /// <summary>The byte at +0x75: bit 1 lights it fully on a tile (meaning UNCERTAIN).</summary>
    public byte LightFlags;
    /// <summary>Its attached parts (+0x5C, one per attach point of its model, model +0x690 of them; null where none): they take its light.</summary>
    public WorldObject?[] Parts = [];
    /// <summary><c>fall_time</c>: seconds since it left the floor.</summary>
    public float FallTime;
    /// <summary>The model's collision lift (model +1696).</summary>
    public float ModelLift;
    /// <summary>A prop whose record says it floats.</summary>
    public bool PropFloats;
    /// <summary>Its turning object's flag byte (+8), or 0 without one.</summary>
    public byte TurningMode => (byte)(Turning?.Flags ?? 0);
    /// <summary>The byte at +0x6C: bit 0 keeps a turning object from carrying it (meaning UNCERTAIN).</summary>
    public byte Flags108;
    /// <summary>+0x88: a turning object's move marks what it has looked at in a cell with the object itself; scratch, cleared per cell before the look.</summary>
    public WorldObject? CarryMark;
    /// <summary><c>frame</c> (+0x20): the animation frame it shows.</summary>
    public int Frame;
    /// <summary>Its model's animations, by number (model +0x82, 256 of them): which frames each plays.</summary>
    public IReadOnlyList<Fight.AnimationSequence> Sequences = [];
    /// <summary>Its model's animation sets (the sequences above and their loaded bits, model +1748), shared by the bodies of one model; null when none were given.</summary>
    public Creatures.ModelAnimations? Animations;
    /// <summary>The creature this object draws, if its tag says so.</summary>
    public Creature? Creature;
    /// <summary>The model's horizontal radius (model +1692): the object's box is this times 0.7071 on each side.</summary>
    public float ModelRadius;
    /// <summary>A prop's mass, from its type record (+0x28); 0 for anything else.</summary>
    public float PropMass;
    /// <summary><c>angle[0]</c> (+0x14): the pitch (moved here from the missile's body).</summary>
    public float Pitch;
    /// <summary><c>angle[1]</c> (+0x18): the heading, in steps of <see cref="TrigTables.Steps"/> to the turn; a turning object's model turns with it.</summary>
    public float Heading;
    /// <summary><c>angle[2]</c> (+0x1C): the roll (moved here from the missile's body).</summary>
    public float Roll;
    /// <summary><c>orientation</c> (+0x2C): its drawing matrix, rows times which a model's points turn; built from the angles or from what it hangs on.</summary>
    public Mat3 Orientation = Mat3.Identity;
    /// <summary>Its model's attach points (model +0x690 to +0x698), or null when no model's were given (the attach seams then answer).</summary>
    public ModelAttachments? Attachments;
    /// <summary><c>+0x94</c>: the helmet record (D6HELM.DAT, by the creature's model and the helmet) its head's object is fitted by, null for none.</summary>
    public (int Model, int Helm)? HelmData;
    /// <summary>Its model's frames' moves and turns (model +0x68C, part +0x90), or null when no model's were given: an object that follows its creature is put where they say.</summary>
    public ModelFrameMotion? FrameMotion;
    /// <summary><c>+0x60</c>: the attach point its drawing origin was put at, -1 none.</summary>
    public int OriginAttach = -1;
    /// <summary>The path finder's obstacle list: the next object (one search only; +0x90).</summary>
    public WorldObject? PathNext;
    /// <summary>The ring of the group it belongs to during a search (+0x94).</summary>
    public WorldObject? PathRing;
    /// <summary>The group's first member during a search (+0x98).</summary>
    public WorldObject? PathGroup;
    /// <summary>Its turning object (+0xA0), or null.</summary>
    public TurningObject? Turning;
    /// <summary>The object has a turning object of its own (+0xA0 is set): the object test passes through it.</summary>
    public bool HasTurningObject => Turning is not null;
    /// <summary>The next object in the same grid cell (<c>onext</c>), or null: owned by <see cref="World.ObjectGrid"/>.</summary>
    public WorldObject? GridNext;
    /// <summary>The previous object in the same grid cell (<c>oprev</c>), or null: owned by <see cref="World.ObjectGrid"/>.</summary>
    public WorldObject? GridPrevious;

    /// <summary>The object test stands its box 4,096 units lower at the bottom (<c>object_flags</c> bit 4; meaning UNCERTAIN).</summary>
    public bool ReachesDown => (ObjectFlags & 0x04) != 0;

    /// <summary>Which rules move it.</summary>
    // orig: classify_graphobj_ (wcoll.c); C: the monster bit is tested first, then prop, then item
    public ObjectKind Kind =>
        new ObjectRef(ObjectTag).IsCreature ? ObjectKind.Creature :
        new ObjectRef(ObjectTag).IsProp ? ObjectKind.Prop :
        new ObjectRef(ObjectTag).IsItem ? ObjectKind.Item : ObjectKind.Other;

    /// <summary>The slot in its table.</summary>
    public int Slot => new ObjectRef(ObjectTag).Index;

    /// <summary>A prop fixed in place.</summary>
    public bool IsPropFixed => (ObjectFlags & PropFixedFlag) != 0;

    /// <summary>Puts the collision base at a position, lifted by the model.</summary>
    // orig: GraphObj_CalcCollBase_ (graphobj.c); checked against the original; tests: WorldMoveOracleTests
    public void SetCollisionBase(Vec3 at) => CollisionBase = at with { Y = (float)((double)ModelLift + at.Y) };
}

/// <summary>One call of the movement step: <c>PHYSREQ</c> in the original.</summary>
// orig: world_move_ (wcoll.c); its argument record; tests: WorldMoveOracleTests
public sealed class MoveRequest
{
    /// <summary>Where the object was before this move.</summary>
    public Vec3 OldPosition;
    /// <summary>The object that moves.</summary>
    public required WorldObject Object;
    /// <summary>The step-up height handed to the world clip.</summary>
    public float Radius;
    /// <summary>Bit 1 walking, 2 physics first, 4 push by <see cref="PushVector"/>, 8 no pushing, 0x10 keep the push list.</summary>
    public byte Mode;
    /// <summary>The explicit push (mode bit 4).</summary>
    public Vec3 PushVector;
    /// <summary>Result: what the last world clip returned.</summary>
    public int WallHit;
    /// <summary>Result: what the object test answered.</summary>
    public int HitObject;
}

/// <summary>What a move reads from the frame and the tunable constants; DesignPace: the walk keeps the 45 ms pace on short frames (1.1.21e).</summary>
// orig: world_physics_ (wcoll.c); g_sysframetime, pl_gravity, pl_swimsink, pl_jumpvel; tests: WorldMoveOracleTests
public readonly record struct PhysicsFrame(float FrameTime, float Gravity, float SwimSink, float JumpVelocity, bool DesignPace = false);
