using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.PartyMovement;
using WW.Core.Physics;

namespace WW.Core.Creatures;

/// <summary>One roll of a type's attach list (template +0xBC, four bytes): the place it fills (0 none), its chance in percent, the item kind.</summary>
// orig: MakeMonAttachList_, GetMonWeaponType_ (monster.c); the template's sixteen entries
public readonly record struct TemplateRoll(byte Place, byte Chance, short Item);

/// <summary>
/// What a made creature's set-up reads of its type record (a D6MONS record as <c>MonRec_Load_</c> leaves it in memory) and of its model. The two treasure
/// records are the creature's own copies: <c>MonRec_Load_</c> reads them from the file for each creature, and the treasure rule writes into them.
/// </summary>
/// <param name="TypeId">The model number (+0xB0): a few are given fixed heights.</param>
/// <param name="CreatureClass">The class (+0x16): 12 to 15 give flags.</param>
/// <param name="NpcId">The NPC number (+0x18), 0 for none: an NPC is not scaled by the difficulty.</param>
/// <param name="Speed">The walking speed (+0x28).</param>
/// <param name="Scores">The eight scores (+0x2C).</param>
/// <param name="Resistances">The sixteen resistances (+0x4C).</param>
/// <param name="HitDice">The hit points' dice (+0x6C).</param>
/// <param name="Accuracy">+0x7A.</param>
/// <param name="Defense">+0x7C.</param>
/// <param name="ArmorClass">+0x7E.</param>
/// <param name="Experience">+0x9C: the word the creature keeps at +0x258.</param>
/// <param name="ActionTime">+0x128.</param>
/// <param name="MovementFlags">The byte +0x131.</param>
/// <param name="SpecialFlags">The byte +0x132.</param>
/// <param name="Mana">The six mana words (+0xFC), copied whole.</param>
/// <param name="Rolls">The sixteen attach rolls (+0xBC).</param>
/// <param name="Kinds">The treasure record of the loot it drops (+0xA8), null none.</param>
/// <param name="Sizes">The treasure record of the loot it keeps (+0xAC), null none.</param>
/// <param name="ModelHeight">The model's height (<c>CalcModelHeight_</c> of the model, 0).</param>
/// <param name="ModelLift">The model's float +0x6A0 as loaded: the height its middle stands above its feet.</param>
// orig: MonRec_Load_ (monster.c)
// orig: InitMONSToMonster_, MakeMonInventory_, MakeMonAttachList_, SetMonEquipment_ (monster.c)
// the fields that the four functions of the second line read
public sealed record CreatureTemplate(short TypeId, short CreatureClass, short NpcId, int Speed, IReadOnlyList<short> Scores, IReadOnlyList<short> Resistances, Dice HitDice,
    short Accuracy, short Defense, short ArmorClass, int Experience, int ActionTime, byte MovementFlags, byte SpecialFlags, IReadOnlyList<short> Mana, IReadOnlyList<TemplateRoll> Rolls,
    IReadOnlyList<TreasureEntry>? Kinds, IReadOnlyList<TreasureEntry>? Sizes, float ModelHeight, float ModelLift)
{
    /// <summary>What the dressing's last part reads for the look (+0x130, +0x131, +0x1C, +0xB6).</summary>
    public CreatureLook Look { get; init; }
}

/// <summary>
/// The rules of a creature made in play (a fauna, an encounter, a summoning): its record set from its type (hit points rolled, the game's difficulty applied,
/// flags from its class and type, its afflictions cleared, its mana copied, standing ready where it was put), its loot rolled, its attach list rolled and worn
/// (weapons by hand, a shield, armour added up).
/// </summary>
// orig: MonsterEntry_, InitMONSToMonster_, MakeMonAttachList_, SetMonEquipment_
// orig: GetMonWeaponType_ (monster.c)
// as the original behaves; tests: fq_cs_specs_replay4 (Replay4Adapters)
public sealed class CreatureEntry(CreatureTable table, AirSupply air, Damage dice, TreasureRules treasure, IReadOnlyList<ItemKind> items, GameRandom random,
    CreatureAttachments? attachments = null, IBodyLookSeams? look = null)
{
    /// <summary>The game's difficulties (<c>gMonsterDifficulty</c>).</summary>
    public const int Easy = 0, Normal = 1, Hard = 2;

    // hit points of 32,500 or more are drawn again between 32,000 and 32,499
    private const int HitPointCap = 32500, CapBase = 32000, CapRange = 500;
    private const int SmallestScaled = 3, LeastPace = 6, ToughnessStep = 2;
    // the fixed heights: the tall types stand 1,400 high with their middle at 700, type 76 is 256 high
    private const short TallA = 35, TallB = 58, TallC = 59, TallD = 75, Small = 76;
    private const float TallHeight = 1400f, TallLift = 700f, SmallHeight = 256f;
    private const double RunScale = 16.0, RunDouble = 2.0, HardSpeedUp = 4.0, HardSpeedThird = 0.3333333432674408;
    private const int AirScore = 5;
    // the type's flags: +0x132 0x10 harmless, 1 a raft, 2 and 4 big fliers; +0x131 1 a flier, 2 a mount, 0x40 a ship, 0x80 a wreck
    private const byte Harmless = 0x10, Raft = 0x01, BigFlierA = 0x02, BigFlierB = 0x04, Flier = 0x01, Mount = 0x02, Ship = 0x40, Wreck = 0x80;
    private const short Seats = 15, Invulnerable = 12, Construct = 13, Spirit = 14;
    // the enchantments' kinds and powers (+0x13A and +0x15A, sixteen words each); afflictions 0 to 13 (+0x214, 56 bytes), 14 and 15 being mana
    private const int EnchantWords = 16, ClearedAfflictions = 14;
    // MakeMonAttachList_: places 1 to 7 and 28 worn kinds; SetMonEquipment_: the fist in the first hand, none elsewhere
    private const int Places = 7, Worn = 28, Percent = 100;
    private const short Fist = 1, NoItem = -1;
    // SetMonEquipment_: the armour kind (+0x2E) of a helmet; the categories (+0x2C) of the things held in the hand beside clothing; the quiver's place among the hands
    private const short Helmet = 5, Plain = 0, Held = 9;
    private const int QuiverSlot = 4;

    /// <summary>The game's difficulty (<c>gMonsterDifficulty</c>), the image's value: where the options set it is not found (as the spawn frequency).</summary>
    // orig: _gMonsterDifficulty (d6glob.c)
    public int Difficulty { get; set; } = Normal;

    /// <summary>The record cleared, as <c>MonsterEntry_</c> clears it before the template is loaded; the object half then puts the creature in use.</summary>
    // orig: MonsterEntry_ (monster.c); the memset, the object pointer and the in-use word cleared
    public void Clear(int mon) => table[mon].Clear();

    /// <summary>The creature's loot rolled from its template's treasure (<c>MonsterEntry_</c>'s call after the record's set-up and the body's filing).</summary>
    // orig: MonsterEntry_ (monster.c); its call of MakeMonInventory_ (with 0x38); C# (TreasureRules.MakeLoot)
    public void Loot(int mon, CreatureTemplate t) => treasure.MakeLoot(table[mon], t.Kinds, t.Sizes);

    /// <summary>A member's air as its creature is set up: the most from its record's score (the sixth ability), and filled.</summary>
    // orig: InitPCToMonster_ (monster.c); its GetMaxAirSupply_ and RefreshAirSupply_ (pccreate.c) calls; C# (AirSupply)
    public void MemberAir(int mon, int score)
    {
        table[mon].AirMax = air.Max(mon, score);
        air.Refresh(mon);
    }

    /// <summary>The heights a type's model gives: its height and its middle's lift, with the tall and the small types' fixed values.</summary>
    // orig: InitMONSToMonster_ (monster.c)
    public static (float Height, float Lift) Heights(short typeId, float modelHeight, float modelLift) => typeId switch
    {
        TallA or TallB or TallC or TallD => (TallHeight, TallLift),
        Small => (SmallHeight, modelLift),
        _ => (modelHeight, modelLift),
    };

    /// <summary>
    /// The creature's record set from its template, at a place and turned: the step, offsets and fall cleared; its heights; no rider or mount; its speed, scores
    /// and resistances; hit points rolled (and scaled by the difficulty for a creature that is neither harmless nor an NPC); its fight values; its air; its
    /// flags; no afflictions; its mana; standing ready with no target, its walk goal where it stands.
    /// </summary>
    // orig: InitMONSToMonster_ (monster.c); as the original behaves (eax the slot, edx the place, ebx the angles, ecx the kind)
    // C: the record's fields it leaves alone keep what MonsterEntry_'s clearing and LoadMonsterGFX_ left (the caller's)
    public void Init(int mon, int kind, CreatureTemplate t, Vec3 at, Vec3 angles)
    {
        var c = table[mon];
        c.AiFlags = 0;
        c.LastStep = default;
        c.CorpseTurn = 0;
        c.ShadowOffset = 0f;
        c.Kind = (short)kind;
        (c.Height, var lift) = Heights(t.TypeId, t.ModelHeight, t.ModelLift);
        c.RiseLimit = 0f;
        c.SinkClock = 0;
        c.FallStart = 0;
        c.FadeDirection = 0;
        c.FadeLevel = 0;
        c.FadeClock = 0;
        c.FadePeriod = 0;
        c.Riding = -1;
        c.Mount = -1;
        c.WalkSpeed = t.Speed;
        c.EnchantCount = 0;
        Array.Clear(c.EnchantKinds, 0, EnchantWords);
        Array.Clear(c.EnchantPower);
        Array.Clear(c.EnchantTime);
        c.ActionTimer = 0;
        c.Might = c.Agility = c.ArmorBonus = c.DamageBonus = c.Threat = c.Quickness = 0;
        c.Status = c.Status2 = 0;
        SetScores(c, t.Scores);
        for (var i = 0; i < c.Resistances.Length; i++)
        {
            c.Resistances[i] = t.Resistances[i];
        }
        HitPoints(c, t);
        Toughness(c, t);
        c.AirMax = air.Max(mon, 2 * t.Scores[AirScore]);
        air.Refresh(mon);
        c.FadeMode = 0;
        c.DeathState = 0;
        Flags(c, t);
        c.Afflictions.Clear(ClearedAfflictions);
        c.Npc = null;
        c.Mind = null;
        c.Species = t.NpcId;
        CopyMana(c, t.Mana);
        c.Position = at;
        c.Angles = angles;
        CreatureMotion.UpdateMatrix(c);
        Ready(c, lift);
        if ((t.MovementFlags & Flier) != 0)
        {
            c.Flags |= MoveFlags.Hover;
        }
    }

    // the eight scores (+0x1CC) under the C#'s names: strength, spot, 2, sleight, sneak, 5, composure, level
    // orig: InitMONSToMonster_ (monster.c); the 16-byte copy from template +0x2C
    private static void SetScores(Creature c, IReadOnlyList<short> s)
    {
        for (var n = 0; n < CreatureScores.Count; n++)
        {
            CreatureScores.Set(c, n, s[n]);
        }
    }

    /// <summary>
    /// The draws the set-up makes for a creature a saved level restores: its hit points are rolled as for a made one, then the saved record
    /// is read over them, so only the draws remain.
    /// </summary>
    // orig: SegRead_MonsterData_ (segwrite.c); as the original behaves: InitMONSToMonster_ (monster.c) for each creature it reads, before the man record
    // (LoadNetManToMan_) is read over the record; the set-up's only draws are its hit points' (the load's callers: DiceRoll_ alone)
    public void RestoredDraws(CreatureTemplate t) => HitPoints(new Creature(), t);

    // the most hit points: the dice, 32,500 or more drawn again; then easy takes a quarter off (above 3, if the rest is above 0) and hard adds a half (32,500 or
    // more drawn again, kept only when larger); the hit points start full
    // orig: InitMONSToMonster_ (monster.c)
    // C: the roll is kept as a word; the scaling is reckoned from the word
    private void HitPoints(Creature c, CreatureTemplate t)
    {
        var roll = dice.Roll(t.HitDice);
        c.MaxHitPoints = (short)(roll >= HitPointCap ? random.Next(CapRange) + CapBase : roll);
        if (Scaled(t) && Difficulty == Easy && c.MaxHitPoints > SmallestScaled)
        {
            var less = 3 * c.MaxHitPoints / 4;
            if (less > 0)
            {
                c.MaxHitPoints = (short)less;
            }
        }
        else if (Scaled(t) && Difficulty == Hard)
        {
            var more = 3 * c.MaxHitPoints / 2;
            if (more < HitPointCap)
            {
                c.MaxHitPoints = (short)more;
            }
            else
            {
                var drawn = random.Next(CapRange) + CapBase;
                if (c.MaxHitPoints < drawn)
                {
                    c.MaxHitPoints = (short)drawn;
                }
            }
        }
        c.HitPoints = c.MaxHitPoints;
    }

    // a creature the difficulty scales: neither harmless nor an NPC
    private static bool Scaled(CreatureTemplate t) => (t.SpecialFlags & Harmless) == 0 && t.NpcId == 0;

    /// <summary>A creature restored from a save keeps the template's experience (the saved fields do not hold it): it is scaled by the difficulty of the game that loads it, as for a made creature.</summary>
    // orig: InitMONSToMonster_ (monster.c); SegRead_MonsterData_ (segwrite.c) reads the saved fields over it
    public void ScaleRestoredExperience(Creature c, CreatureTemplate t)
    {
        c.ExperienceValue = Scaled(t) ? ScaledExperience(t.Experience) : t.Experience;
    }

    // easy: four fifths (kept when above 6); hard: five quarters
    // orig: InitMONSToMonster_ (monster.c); the word +0x258
    private int ScaledExperience(int experience)
    {
        if (Difficulty == Easy)
        {
            var pace = 4 * experience / 5;
            return pace > LeastPace ? pace : experience;
        }
        return Difficulty == Hard ? 5 * experience / 4 : experience;
    }

    // the fight values from the template, then easy: 2 off each, its actions a third longer, the word +0x258 four fifths (kept when above 6); hard: 2 on each,
    // its actions a quarter shorter, the word five quarters, a third faster
    // orig: InitMONSToMonster_ (monster.c)
    // C: hard's speed is (speed x 4) x 0.33333334, kept as a float
    private void Toughness(Creature c, CreatureTemplate t)
    {
        c.Fatigue = 0;
        c.Accuracy = t.Accuracy;
        c.Defense = t.Defense;
        c.ArmorClass = t.ArmorClass;
        c.ShieldValue = 0;
        c.ActionTime = t.ActionTime;
        c.ExtraActionTime = 0;
        c.ExperienceValue = t.Experience;
        if (!Scaled(t))
        {
            return;
        }
        if (Difficulty == Easy)
        {
            c.Accuracy -= ToughnessStep;
            c.Defense -= ToughnessStep;
            c.ActionTime = 4 * c.ActionTime / 3;
            c.ArmorClass -= ToughnessStep;
            c.ExperienceValue = ScaledExperience(c.ExperienceValue);
        }
        else if (Difficulty == Hard)
        {
            c.ArmorClass += ToughnessStep;
            c.ActionTime = 3 * c.ActionTime / 4;
            c.ExperienceValue = ScaledExperience(c.ExperienceValue);
            c.WalkSpeed = (float)((double)c.WalkSpeed * HardSpeedUp * HardSpeedThird);
            c.Accuracy += ToughnessStep;
            c.Defense += ToughnessStep;
        }
    }

    // the flags its type gives: harmless ones cannot be targeted and stand still; class 15 (seats) and 13 (constructs) are ridden (death state word 2), 15, 12
    // and 13 solid, 15 still; mounts, ships, rafts, wrecks and class 14 stand still; a ridden mount is rideable; the big fliers' bits
    // orig: InitMONSToMonster_ (monster.c)
    private static void Flags(Creature c, CreatureTemplate t)
    {
        if ((t.SpecialFlags & Harmless) != 0)
        {
            c.AiFlags |= CreatureFlags.Untargetable | CreatureFlags.Pacifist;
        }
        if (t.CreatureClass == Seats)
        {
            c.DeathState = DeathStates.Mount;
            c.AiFlags |= CreatureFlags.SpecialKind | CreatureFlags.Pacifist;
        }
        if (t.CreatureClass == Invulnerable)
        {
            c.AiFlags |= CreatureFlags.SpecialKind;
        }
        if (t.CreatureClass == Construct)
        {
            c.DeathState = DeathStates.Mount;
            c.AiFlags |= CreatureFlags.SpecialKind;
        }
        if ((t.MovementFlags & (Mount | Ship | Wreck)) != 0 || (t.SpecialFlags & Raft) != 0 || t.CreatureClass == Spirit)
        {
            c.AiFlags |= CreatureFlags.SpecialKind | CreatureFlags.Pacifist;
        }
        if (c.DeathState == DeathStates.Mount && (t.MovementFlags & Mount) != 0)
        {
            c.AiFlags |= CreatureFlags.RideableAnimal;
        }
        if ((t.SpecialFlags & BigFlierA) != 0)
        {
            c.AiFlags |= CreatureFlags.Mount;
        }
        if ((t.SpecialFlags & BigFlierB) != 0)
        {
            c.AiFlags |= CreatureFlags.BigFlier;
        }
    }

    // the six mana words (template +0xFC) over +0x24C: the first four are afflictions 14 and 15, the last two the mana's tail
    // orig: InitMONSToMonster_ (monster.c); the 12-byte copy to +0x24C
    private static void CopyMana(Creature c, IReadOnlyList<short> mana)
    {
        c.Afflictions[Affliction.ManaLow] = (ushort)mana[0] | mana[1] << 16;
        c.Afflictions[Affliction.ManaHigh] = (ushort)mana[2] | mana[3] << 16;
        c.ManaTail[0] = mana[4];
        c.ManaTail[1] = mana[5];
    }

    // standing ready: action, argument, gait, its animation and phase 0; no target, nothing held, no bump; the path cleared; running 32 times its walk; its
    // walk goal where it stands, at its middle's height; no movement flags
    // orig: InitMONSToMonster_ (monster.c)
    // C: the run speed is (walk x 16) x 2 kept as a float; the goal's height is the place's plus the lift, kept as a float
    private static void Ready(Creature c, float lift)
    {
        c.Action = 0;
        c.ActionArg = 0;
        c.Gait = 0;
        c.ActionAnimation = 0;
        c.PhaseClock = 0;
        c.Target = -1;
        c.TargetFlag = 0;
        c.ThrownWord = 0;
        c.LastBump = -1;
        c.BumpCount = 0;
        c.PathCost = 0;
        c.PathWait = 0;
        Array.Clear(c.PathState);
        c.MoveBudget = (float)((double)c.WalkSpeed * RunScale * RunDouble);
        c.WalkGoal = new Vec3(c.Position.X, (float)((double)c.Position.Y + lift), c.Position.Z);
        c.Flags = 0;
        c.Flags2 = 0;
    }

    /// <summary>
    /// The kinds a creature wears, rolled from its type's attach list: each entry with a place passes its chance with a draw; the first to pass for a place takes
    /// the next of the 28 worn kinds, a later one for the same place takes its kind over.
    /// </summary>
    // orig: MakeMonAttachList_ (monster.c); as the original behaves; the 28 words are MonsterEntry_'s, cleared
    // DIVERGENCE: undefined-memory: a place of 7 or above reads a stack word the original never sets (it sets the words of places 1 to 6); here place 7 is
    // kept as the others and a higher one is taken as none yet (the function tests generate places 0 to 6)
    public short[] AttachList(CreatureTemplate t)
    {
        var worn = new short[Worn];
        Span<int> taken = stackalloc int[Places];
        taken.Fill(-1);
        var count = 0;
        foreach (var roll in t.Rolls)
        {
            if (roll.Place == 0 || random.Next(Percent) >= roll.Chance)
            {
                continue;
            }
            var known = roll.Place <= Places;
            var at = known ? taken[roll.Place - 1] : -1;
            if (at == -1)
            {
                at = count++;
            }
            worn[at] = roll.Item;
            if (known)
            {
                taken[roll.Place - 1] = at;
            }
        }
        return worn;
    }

    /// <summary>
    /// A creature is dressed: what hung on it is freed; the fist in its first hand, the other hands and the quiver empty, no shield value; a ship wears its wheel
    /// and nothing more; each worn weapon goes to the hand its type's list names, ammunition to the quiver, a shield adds its value; and the kinds with a model to hang
    /// hang on its model: a helmet on the head, a thrusting weapon in the holding hand, another weapon of the first hand in the weapon hand, a shield at its
    /// place, and a thing of category 0, 9 or 14 in the holding hand while it is empty. Then its eyes and hair (<see cref="CreatureDressing"/>), a helmet's data naming the hair.
    /// </summary>
    // orig: SetMonEquipment_ (monster.c); as the original behaves
    public void Equip(int mon, CreatureTemplate t, short[] worn)
    {
        var c = table[mon];
        attachments?.Free(mon);
        c.Equipment[0] = Fist;
        for (var i = 1; i < c.Equipment.Length; i++)
        {
            c.Equipment[i] = NoItem;
        }
        c.ShieldValue = 0;
        if ((t.MovementFlags & Ship) != 0)
        {
            attachments?.HangWheel(mon);
            Arm(c);
            return;
        }
        var helmed = false;
        var helmHair = CreatureDressing.BareHelmHair;
        foreach (var kind in worn)
        {
            if (kind == 0)
            {
                continue;
            }
            var item = items[kind];
            var hangs = (item.Flags & ItemKind.Enchanted) != 0;
            switch (item.Category)
            {
                case ItemKind.Armor:
                    if (IsHungHelmet(item))
                    {
                        Hang(mon, CreatureAttachments.HeadPlace, kind);
                        helmHair = look?.HelmHair(mon, t.TypeId, item.Reach) ?? helmHair;
                        helmed = true;
                    }
                    break;
                case ItemKind.Weapon:
                    var hand = WeaponType(t, kind);
                    c.Equipment[hand] = kind;
                    if ((item.Flags & ItemKind.Thrusts) != 0)
                    {
                        if (hangs)
                        {
                            Hang(mon, CreatureAttachments.HeldPlace, kind);
                        }
                    }
                    else if (hand == 0 && hangs)
                    {
                        Hang(mon, CreatureAttachments.WeaponPlace, kind);
                    }
                    break;
                case ItemKind.Ammunition:
                    c.Equipment[QuiverSlot] = kind;
                    break;
                case ItemKind.Shield:
                    c.ShieldValue += item.ArmorValue;
                    if (hangs)
                    {
                        Hang(mon, CreatureAttachments.ShieldPlace, kind);
                    }
                    break;
                case Plain or Held or ItemKind.Clothing:
                    if (attachments is not null && attachments.Empty(mon, CreatureAttachments.HeldPlace))
                    {
                        Hang(mon, CreatureAttachments.HeldPlace, kind);
                    }
                    break;
            }
        }
        Arm(c);
        if (look is not null)
        {
            CreatureDressing.Look(look, mon, t.Look, helmed, helmHair);
        }
    }

    private void Hang(int mon, int place, short kind) => attachments?.Hang(mon, place, kind);

    /// <summary>A creature restored from a saved level takes its eyes and hair as a dressed one does; a helmet saved on its head names the hair. A ship takes none.</summary>
    // orig: SegRead_SetMonAttachments_ (segwrite.c); as the original behaves: its helmet test (place 8), GetHelmData_, then SetMonEquipment_'s last part
    public void LookRestored(int mon, CreatureTemplate t, IReadOnlyList<short> kinds)
    {
        if (look is null || (t.MovementFlags & Ship) != 0)
        {
            return;
        }
        var helmed = false;
        var helmHair = CreatureDressing.BareHelmHair;
        if (kinds.Count > CreatureAttachments.HeadPlace && kinds[CreatureAttachments.HeadPlace] is var kind and > 0 && kind < items.Count && IsHungHelmet(items[kind]))
        {
            helmHair = look.HelmHair(mon, t.TypeId, items[kind].Reach) ?? helmHair;
            helmed = true;
        }
        CreatureDressing.Look(look, mon, t.Look, helmed, helmHair);
    }

    // a helmet with a model to hang (category 3, kind 5, the enchanted bit of +0x99)
    private static bool IsHungHelmet(ItemKind item) => item.Category == ItemKind.Armor && item.WeaponKind == Helmet && (item.Flags & ItemKind.Enchanted) != 0;

    /// <summary>
    /// A dead creature's hands after its loot fell: the fist in the first, the other two empty, then each hand takes the kind its type's list names for it
    /// unless that kind has a model to hang (those fell as items). The party's members keep theirs.
    /// </summary>
    // orig: ResetMonsterWeapon_ (monster.c); as the original behaves; a creature with no type keeps the fist
    public void ResetWeapons(int mon, CreatureTemplate? t)
    {
        if (mon < CreatureTable.PartySlots)
        {
            return;
        }
        var c = table[mon];
        c.Equipment[0] = Fist;
        c.Equipment[1] = NoItem;
        c.Equipment[2] = NoItem;
        if (t is null)
        {
            return;
        }
        foreach (var roll in t.Rolls)
        {
            var hand = HandOf(roll.Place);
            if (hand != -1 && roll.Item != 0 && (items[roll.Item].Flags & ItemKind.Enchanted) == 0)
            {
                c.Equipment[hand] = roll.Item;
            }
        }
    }

    // C: the original has no cached reach: InWeaponRange_ reads the hand's kind's reach each time; the C# Creature.WeaponReach is that value, kept where the hand is
    // C: dressed, as WeaponChoice.SwapCreature keeps it where the hand changes (an encounter's creature made after the start had none and never struck)
    private void Arm(Creature c)
    {
        var hand = c.Equipment[0];
        c.WeaponReach = hand >= 0 && hand < items.Count ? items[hand].Reach : 0;
    }

    /// <summary>The hand a weapon is held in: the first entry of the type's attach list for the kind whose place is a hand (1 the first, 2 the second, 6 the third); else the first.</summary>
    // orig: GetMonWeaponType_ (monster.c); as the original behaves (a creature with no template answers 0)
    public static int WeaponType(CreatureTemplate t, int kind)
    {
        foreach (var roll in t.Rolls)
        {
            var hand = HandOf(roll.Place);
            if (hand != -1 && roll.Item == kind)
            {
                return hand;
            }
        }
        return 0;
    }

    // the hand a place of the type's attach list names: 1 the first, 2 the second, 6 the third; -1 not a hand
    private static int HandOf(int place) => place switch
    {
        1 => 0,
        2 => 1,
        6 => 2,
        _ => -1,
    };
}
