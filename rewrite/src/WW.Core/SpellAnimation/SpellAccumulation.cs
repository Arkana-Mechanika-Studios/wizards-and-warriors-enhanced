using WW.Core.Collision;
using WW.Core.Creatures;
using AfflictionSlot = WW.Core.Creatures.Affliction;   // the method SpellAccumulation.Affliction hides the enum of that name inside this class
using WW.Core.Fight;
using WW.Core.World;

namespace WW.Core.SpellAnimation;

/// <summary>One spell building up on one creature from one caster: a record of <c>gSpellAccum</c> (28 bytes).</summary>
// orig: _gSpellAccum (combat.c); its record, read from FindSpellAccum_ and CheckSpellAccum_
public sealed class AccumulatedSpell
{
    /// <summary>The caster (+0).</summary>
    public int Owner;

    /// <summary>The creature it builds up on (+4).</summary>
    public int Target;

    /// <summary>The spell (+8).</summary>
    public int Spell;

    /// <summary>The damage built up so far (+0x0C): whole points land each second, the rest is kept.</summary>
    public float Amount;

    /// <summary>The afflictions it may bring (+0x10): one bit each.</summary>
    public int Afflictions;

    /// <summary>The milliseconds toward the next landing (+0x14): it lands past 1,000; a new record starts at 500.</summary>
    public int Clock;

    /// <summary>The milliseconds since the spell last touched the creature (+0x18): past 500 the record lands once more and ends.</summary>
    public int Idle;

    /// <summary>Copies another record over this one.</summary>
    public void CopyFrom(AccumulatedSpell other) =>
        (Owner, Target, Spell, Amount, Afflictions, Clock, Idle) = (other.Owner, other.Target, other.Spell, other.Amount, other.Afflictions, other.Clock, other.Idle);
}

/// <summary>
/// Spells that build up while a cloud, beam or breath touches a creature: each touch adds to the record of the spell, caster and creature; once a second the
/// whole points land as damage (and maybe afflictions) and the rest is kept; a record the spell stopped touching lands once more and ends. Also the death blasts
/// of one level's great beast.
/// </summary>
// orig: CheckSpellAccum_, SpellCollideAccum_, FindSpellAccum_, InitSpellAccum_
// orig: DoneSpellAccum_ (combat.c)
// orig: SetAffliAcc_, CheckCetDeath_, FinalCetDeath_ (combat.c); as the original behaves; tests: WW.FunctionTests AiAdaptersA
public sealed class SpellAccumulation(CreatureTable creatures, ObjectWorld world, IReadOnlyList<SpellFacts> spells, GameRandom random, ISpellAccumulationSeams seams)
{
    /// <summary>How many records the table has room for.</summary>
    public const int Capacity = 128;

    private const int CreatureSpells = 1000, LandEveryMs = 1000, IdleLimitMs = 500, StartClock = 500, Tomb = 5;
    private const int Reach = 0x400, FullReach = 0x300;

    // the level with the great beast whose death throws blasts about
    private const int BeastSpoke = 12;

    /// <summary>The records (<c>gSpellAccum</c>); only the first <see cref="Count"/> are live.</summary>
    public AccumulatedSpell[] Records { get; } = [.. Enumerable.Range(0, Capacity).Select(_ => new AccumulatedSpell())];

    /// <summary>The live records (<c>gSpellAccumN</c>).</summary>
    public int Count { get; set; }

    /// <summary>The death blasts still to come (<c>gCetDeathFlag</c>).</summary>
    public int BlastsLeft { get; set; }

    /// <summary>The milliseconds to the next death blast (<c>gCetDeathTimer</c>).</summary>
    public int BlastTimer { get; set; }

    /// <summary>Where the beast died (<c>gCetDeathBase</c>).</summary>
    public Vec3 BlastBase { get; set; }

    // the resistance the last landing of this frame used: a spell the function does not name lands with it (the original's local is set only in the cases it names)
    private int _resistance;

    /// <summary>A level begins: no records, no blasts.</summary>
    // orig: InitSpellAccum_ (combat.c); as the original behaves
    public void Start()
    {
        BlastsLeft = 0;
        BlastTimer = 0;
        Count = 0;
    }

    /// <summary>A level ends: no records.</summary>
    // orig: DoneSpellAccum_ (combat.c); as the original behaves
    public void Stop() => Count = 0;

    /// <summary>
    /// The record of a caster's spell on a creature: the one there is, or a new one (amount 0, no afflictions, its clock at 500). -1 when the table is full: the
    /// last record is then written but not counted.
    /// </summary>
    // orig: FindSpellAccum_ (combat.c); as the original behaves
    public int Find(int owner, int target, int spell)
    {
        for (var i = 0; i < Count; i++)
        {
            var r = Records[i];
            if (r.Owner == owner && r.Target == target && r.Spell == spell)
            {
                return i;
            }
        }
        var n = Records[Count];
        (n.Owner, n.Target, n.Spell, n.Amount, n.Afflictions, n.Clock, n.Idle) = (owner, target, spell, 0f, 0, StartClock, 0);
        Count++;
        if (Count >= Capacity)
        {
            Count--;
            return -1;
        }
        return Count - 1;
    }

    /// <summary>
    /// A cloud, beam or breath touches a creature: the spell's record is kept alive and builds up by the spell's rate, scaled by the frame's length and the
    /// strength (by the distance, for the spells that fade between a near and a far reach); some spells add afflictions. Charm (17) builds nothing on a creature
    /// whose type is not of the two charmable classes.
    /// </summary>
    /// <param name="spell">The spell.</param>
    /// <param name="owner">The caster.</param>
    /// <param name="target">The creature touched.</param>
    /// <param name="reach">How far the creature is from the source.</param>
    /// <param name="strength">The source's strength: the larger, the slower it builds.</param>
    /// <param name="frameMs">The frame's length (<c>g_frameMS</c>).</param>
    // orig: SpellCollideAccum_ (combat.c); as the original behaves. eax spell, edx owner, ebx target, ecx the place (unused); reach and strength on the stack
    // C: a strength of 0 (either sign) adds nothing; the fading spells' rate is chopped to an integer
    public void Collide(int spell, int owner, int target, float reach, float strength, int frameMs)
    {
        if (target < 0 || creatures[target].InUse == 0 || spell < 0)
        {
            return;
        }
        var effect = EffectOf(spell);
        var immune = effect == Charm && creatures[target].Type is not { Class: 2 or 3 };
        var index = Find(owner, target, spell);
        if (index == -1)
        {
            return;
        }
        var r = Records[index];
        r.Idle = 0;
        if (immune)
        {
            r.Amount = 0f;
            r.Afflictions = 0;
            return;
        }
        var (rate, near, far, afflictions) = Buildup(effect);
        switch (Mode(effect))
        {
            case BuildMode.Rate:
                if (strength != 0f)
                {
                    Add(r, rate, strength, frameMs, afflictions);
                }
                break;
            case BuildMode.Ratio:
                if (strength != 0f)
                {
                    var ratio = (float)((double)reach / strength);
                    if (ratio != 0f)
                    {
                        r.Amount = (float)((double)rate * ratio + r.Amount);
                        r.Afflictions |= afflictions;
                    }
                }
                break;
            case BuildMode.Fading:
                Fade(r, rate, near, far, reach, strength, frameMs, afflictions);
                break;
        }
    }

    // orig: SpellCollideAccum_ (combat.c); the fading spells' tail: the rate falls from the near reach to the far one
    private static void Fade(AccumulatedSpell r, int rate, float near, float far, float reach, float strength, int frameMs, int afflictions)
    {
        if (X87.AboveOrEqual(reach, far))
        {
            return;
        }
        var span = (float)((double)far - near);
        var into = (float)((double)reach - near);
        if (X87.Above(0.0, into))
        {
            into = 0f;
        }
        var share = (float)(((double)span - into) / span);
        if (share == 0f)
        {
            return;
        }
        var faded = X87.Chop((double)rate * share);
        if (strength != 0f)
        {
            Add(r, faded, strength, frameMs, afflictions);
        }
    }

    // orig: SpellCollideAccum_ (combat.c); the build-up by rate: (ms x rate) / (strength x 1,000)
    private static void Add(AccumulatedSpell r, int rate, float strength, int frameMs, int afflictions)
    {
        var step = unchecked(frameMs * rate) / (strength * 1000.0);
        r.Afflictions |= afflictions;
        r.Amount = (float)(step + r.Amount);
    }

    private const int Charm = 17;

    // new: how a spell builds up, the two switches of SpellCollideAccum_
    private enum BuildMode { None, Rate, Ratio, Fading }

    // orig: SpellCollideAccum_ (combat.c); its second switch: how each spell builds up
    private static BuildMode Mode(int effect) => effect switch
    {
        9 or 17 or 30 or 76 or 82 or 103 or 1002 or 1006 or 1013 or 1025 or 1032 or 1045 => BuildMode.Rate,
        25 or 43 or 71 or 1003 or 1004 or 1021 or 1028 => BuildMode.Ratio,
        23 or 27 or 32 or 46 or 65 or 66 or 1023 or 1024 => BuildMode.Fading,
        _ => BuildMode.None,
    };

    // orig: SpellCollideAccum_ (combat.c); its first switch: each spell's rate, near and far reach and the afflictions it brings (bits); others 6
    private static (int Rate, float Near, float Far, int Afflictions) Buildup(int effect) => effect switch
    {
        9 => (20, 0f, 0f, 0),
        17 => (250, 0f, 0f, 0),
        23 => (15, 512f, 1024f, 0),
        25 => (36, 0f, 0f, 0),
        27 => (60, 512f, 1024f, 0),
        30 => (80, 0f, 0f, 0),
        32 => (32, 1024f, 2548f, 0),
        43 => (32, 0f, 0f, 0x8),
        46 => (5, 1024f, 2048f, 0),
        65 => (15, 1520f, 2548f, 0),
        66 => (24, 1024f, 2548f, 0x240),
        71 => (18, 0f, 0f, 0x240),
        76 => (14, 0f, 0f, 0),
        82 => (48, 0f, 0f, 0),
        103 => (36, 0f, 0f, 0),
        1002 => (12, 0f, 0f, 0),
        1003 => (32, 0f, 0f, 0x8),
        1004 => (36, 0f, 0f, 0),
        1006 => (14, 0f, 0f, 0x108),
        1013 => (52, 0f, 0f, 0),
        1021 => (18, 0f, 0f, 0x240),
        1023 => (9, 1524f, 3072f, 0x201),
        1024 => (24, 1524f, 3072f, 0x248),
        1025 => (18, 0f, 0f, 0x100),
        1028 => (24, 0f, 0f, 0x8),
        1032 => (24, 0f, 0f, 0),
        1045 => (10000, 0f, 0f, 0x80),
        _ => (6, 0f, 0f, 0),
    };

    // orig: SpellCollideAccum_, CheckSpellAccum_ (combat.c); the spell's effect: its row's +0x20 below 1,000, else the number itself
    private int EffectOf(int spell) => spell < CreatureSpells ? spells[spell].Id : spell;

    /// <summary>An affliction's time on a creature grows (and a party member's sheet follows).</summary>
    // orig: SetAffliAcc_ (combat.c); as the original behaves
    public void AddAffliction(int mon, int index, int amount)
    {
        var c = creatures[mon];
        c.Afflictions[index] = unchecked(c.Afflictions[index] + amount);
        if (mon < CreatureTable.PartySlots)
        {
            c.MemberAfflictions[index] = c.Afflictions[index];
        }
    }

    /// <summary>
    /// The frame's step: the death blasts, then each record in order: its clocks run; past a second its built-up damage lands (whole points, from dice); a record
    /// idle past 500 ms lands and ends; one whose creature left play ends at once.
    /// </summary>
    /// <param name="frameMs">The frame's length (<c>g_frameMS</c>).</param>
    /// <param name="spoke">The level's kind (<c>gSpokeNumber</c>).</param>
    // orig: CheckSpellAccum_ (combat.c); as the original behaves
    public void Run(int frameMs, int spoke)
    {
        // C: the original's local starts at 0 on every call
        _resistance = 0;
        if (BlastsLeft >= 0)
        {
            Blasts(frameMs, spoke);
        }
        var i = 0;
        while (i < Count)
        {
            var r = Records[i];
            var status = 0;
            r.Clock = unchecked(r.Clock + frameMs);
            r.Idle = unchecked(r.Idle + frameMs);
            if (r.Clock > LandEveryMs)
            {
                status = 1;
                r.Clock = 0;
            }
            if (r.Idle > IdleLimitMs)
            {
                status = 3;
            }
            if (creatures[r.Target].InUse == 0)
            {
                status = 2;
            }
            if ((status & 1) != 0)
            {
                Land(r, (status & 2) != 0);
            }
            if ((status & 2) != 0)
            {
                Remove(i);
            }
            else
            {
                i++;
            }
        }
    }

    // Pending damage belongs to the original caster and victim, even when a new character takes the same slot.
    internal void ForgetMember(int member)
    {
        for (var i = Count - 1; i >= 0; i--)
        {
            if (Records[i].Owner == member || Records[i].Target == member)
            {
                Remove(i);
            }
        }
    }

    // orig: CheckSpellAccum_ (combat.c); a record's end: the later records move down one
    private void Remove(int index)
    {
        Count--;
        for (var j = index; j < Count; j++)
        {
            Records[j].CopyFrom(Records[j + 1]);
        }
    }

    // orig: CheckSpellAccum_ (combat.c); the landing of one record
    private void Land(AccumulatedSpell r, bool last)
    {
        var owner = r.Owner;
        var target = r.Target;
        var effect = EffectOf(r.Spell);
        var t = creatures[target];
        if (!X87.Below(0.0, r.Amount))
        {
            CameToNothing(owner, target);
            return;
        }
        var whole = X87.Chop(r.Amount + 0.5);
        r.Amount = (float)(r.Amount - (double)whole);
        if (X87.Above(0.0, r.Amount))
        {
            r.Amount = 0f;
        }
        var dice = whole > 6 ? new Dice(whole / 6, 6, whole / 6 + whole % 6) : new Dice(1, whole - whole / 2, whole / 2);
        var (sound, resistance, focused, tired) = Landing(effect);
        if (resistance is { } named)
        {
            _resistance = named;
        }
        if (tired)
        {
            dice = seams.Tire(owner, dice);
        }
        var damage = seams.Roll(dice);
        var hitPointsBefore = t.HitPoints;
        if (focused)
        {
            damage = seams.Focus(owner, damage);
        }
        seams.SpellDamage(target, damage, owner, target, Reach, FullReach, last ? 0 : sound, _resistance);
        Afflict(r, owner, target);
        r.Afflictions = 0;
        if (effect == Vampiric)
        {
            Drain(owner, target, hitPointsBefore);
        }
    }

    private const int Vampiric = 103;

    // orig: CheckSpellAccum_ (combat.c); nothing built up: a line, and an NPC struck by a member turns to it
    // C: the NPC record is read without a test for its presence; a creature of a species always has one
    private void CameToNothing(int owner, int target)
    {
        var t = creatures[target];
        if (t.DeathState >= DeathStates.Dead)
        {
            return;
        }
        seams.NothingLine(target);
        if (owner is < 0 or >= CreatureTable.PartySlots || target < CreatureTable.PartySlots || t.Species == 0 || t.DeathState != 0)
        {
            return;
        }
        var npc = t.Npc ?? throw new InvalidOperationException($"creature {target} of species {t.Species} has no NPC record");
        if (npc.TalkingTo != -1)
        {
            return;
        }
        seams.NpcReacts(target, owner, 0, 0);
        t.Npc = npc with { TalkingTo = (sbyte)owner };
        seams.SetTarget(target, owner, 1);
    }

    // orig: CheckSpellAccum_ (combat.c); its switch by spell: the sound, the resistance (null: the last one stays), whether the caster's focus counts
    // and whether a tired caster's dice weaken
    private static (int Sound, int? Resistance, bool Focused, bool Tired) Landing(int effect) => effect switch
    {
        9 => (59, 2, true, false),
        17 => (67, 11, true, false),
        23 or 25 or 27 or 32 => (11, 1, true, false),
        30 => (67, 1, true, false),
        43 => (59, 6, true, false),
        46 => (0x260, 7, true, false),
        65 => (66, 7, true, false),
        66 => (59, 9, true, false),
        71 => (59, 9, true, false),
        76 => (67, 10, true, false),
        82 => (60, 10, true, false),
        103 => (60, 0, true, false),
        1002 => (59, 0, true, false),
        1003 => (59, 6, true, true),
        1004 => (11, 1, true, true),
        1006 => (59, 3, true, true),
        1013 => (60, 15, false, false),
        1021 => (59, 9, true, true),
        1023 => (64, 7, true, true),
        1024 => (64, 7, true, true),
        1025 => (59, 5, true, false),
        1028 => (59, 6, true, true),
        1032 => (13, 10, true, false),
        1045 => (60, 15, false, false),
        _ => (0, null, true, false),
    };

    // orig: CheckSpellAccum_ (combat.c); its jump table for bits 0 to 9
    // the afflictions, bit by bit: each set bit draws Random_(100) and acts below 20 (bit 7 always)
    private void Afflict(AccumulatedSpell r, int owner, int target)
    {
        var bits = r.Afflictions;
        for (var bit = 0; bit < 14; bit++)
        {
            if ((bits & (1 << bit)) == 0)
            {
                continue;
            }
            if (random.Next(100) >= 20 && bit != 7)
            {
                continue;
            }
            switch (bit)
            {
                case 0:
                    Affliction(owner, target, (int)AfflictionSlot.Asleep, new Dice(2, 5, 10), 2);
                    break;
                case 3:
                    Affliction(owner, target, (int)AfflictionSlot.Paralyzed, new Dice(1, 5, 5), 3);
                    break;
                case 9:
                    Affliction(owner, target, (int)AfflictionSlot.Nauseous, new Dice(2, 5, 10), 9);
                    break;
                case 6:
                    seams.Poison(target, owner, seams.Focus(owner, 2) - 1, PoisonResistance);
                    break;
                case 7:
                    if (creatures[target].DeathState >= DeathStates.Dead)
                    {
                        creatures[target].DeathState = Tomb;
                    }
                    break;
                case 8:
                    if (random.Next(4) == 0 && seams.Petrify(target, owner, 0))
                    {
                        seams.SendLine();
                    }
                    break;
            }
        }
    }

    // the poison's resistance: the register the call passes through (FocusValue_ keeps it)
    private const int PoisonResistance = 30;

    // orig: CheckSpellAccum_ (combat.c); an affliction for the seconds the dice give, focused, resisted
    private void Affliction(int owner, int target, int affliction, Dice seconds, int resistance)
    {
        var ms = seams.Focus(owner, unchecked(seams.Roll(seconds) * 1000));
        seams.SpellAffliction(target, affliction, ms, owner, target, Reach, FullReach, resistance);
    }

    // orig: CheckSpellAccum_ (combat.c); the vampiric spell heals its caster by what it took
    private void Drain(int owner, int target, int hitPointsBefore)
    {
        var drained = hitPointsBefore - creatures[target].HitPoints;
        if (drained <= 0 || owner < 0 || target == owner || creatures[owner].InUse == 0 || creatures[owner].DeathState != 0)
        {
            return;
        }
        if (seams.VampireHeal(owner, drained))
        {
            seams.SendLine();
        }
    }

    /// <summary>
    /// The beast's death blasts: while some are left on its level, every 100 to 199 ms an explosion goes off 512 to 1,023 units off its death place on each side
    /// across and 512 below to 511 above it, with a sound.
    /// </summary>
    // orig: CheckCetDeath_ (combat.c); as the original behaves
    // C: each offset is the base moved by 512 as a double, then the draw added or taken away, then stored as a float
    public void Blasts(int frameMs, int spoke)
    {
        if (BlastsLeft <= 0 || spoke != BeastSpoke)
        {
            return;
        }
        if (BlastTimer > frameMs)
        {
            BlastTimer -= frameMs;
            return;
        }
        BlastTimer = random.Next(100) + 100;
        var at = BlastBase;
        var x = Spread(at.X);
        var y = (float)(at.Y + -512.0 + random.Next(1024));
        var z = Spread(at.Z);
        var blast = new Vec3(x, y, z);
        seams.Explosion(DeathBlast, blast);
        seams.Sound(BlastSound, BlastKind, blast);
        BlastsLeft--;
        if (BlastsLeft < 0)
        {
            BlastsLeft = 0;
        }
    }

    // orig: CheckCetDeath_ (combat.c); one side's offset: Random_(2) picks the side, then Random_(512) the distance
    private float Spread(float coordinate) =>
        random.Next(2) != 0 ? (float)(coordinate + -512.0 - random.Next(512)) : (float)(coordinate + 512.0 + random.Next(512));

    /// <summary>The beast dies on its level: 7 to 9 blasts start at its place at once, with a great explosion and a sound.</summary>
    // orig: FinalCetDeath_ (combat.c); as the original behaves
    public void FinalBlast(int mon, int spoke)
    {
        if (spoke != BeastSpoke)
        {
            return;
        }
        BlastsLeft = random.Next(3) + 7;
        BlastTimer = 0;
        var b = world.CreatureObjects[mon].CollisionBase;
        BlastBase = new Vec3(X87.LoadStore(b.X), X87.LoadStore(b.Y), X87.LoadStore(b.Z));
        seams.Explosion(GreatBlast, BlastBase);
        seams.Sound(BlastSound, BlastKind, BlastBase);
    }

    private const int DeathBlast = 38, GreatBlast = 71, BlastSound = 14, BlastKind = 4;
}
