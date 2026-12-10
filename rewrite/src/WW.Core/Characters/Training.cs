using WW.Core.Items;

namespace WW.Core.Characters;

/// <summary>What a guild offers to train: an ability, a skill or a trait, its number, and the role the offer stands for (the screen's column).</summary>
/// <param name="Kind">0 or 3 a trait, 1 an ability, 2 a skill (<see cref="Training.AbilityOffer"/>...).</param>
/// <param name="Value">The ability, skill or trait.</param>
/// <param name="Role">The role byte of the offer.</param>
// orig: _trainType (townsmit.c): 4 bytes an entry (the value word, the kind byte +2, the role byte +3), _trainTypeN
public readonly record struct TrainingOffer(byte Kind, short Value, byte Role);

/// <summary>What training calls that is not the training rules': the guild master's answers.</summary>
// new: the seams of Training, by the original callee each stands for
public interface ITrainingSeams
{
    /// <summary>The guild master answers a button (850 + ability trained, 865 trained, 900 too poor, 800 + role chosen).</summary>
    // orig: GMProcessButton_ (guild.c) seam: the guild master's talk
    void Answer(int member, int button);

    /// <summary>Input is blocked for a while (500 ms) before the guild master's answer.</summary>
    // orig: _gBlockInput seam: the screen
    void BlockInput();
}

/// <summary>
/// The guilds' training of the town's records: what each guild offers a member of a rank, what an ability, a skill or a trait costs, training one (once
/// per offer per level), joining a guild (500 gold, for the roles it admits), and changing role (which roles the member's abilities allow, and their price).
/// </summary>
// orig: SetTrainType_, GetTrainFlags_, GetTrainAbilPrice_, GetTrainSkillPrice_
// orig: GetTrainTraitPrice_ (towntmpl.c)
// orig: GUILDTrainAbil_, GUILDTrainSkill_, GUILDTrainTrait_, GUILDTrain_
// orig: GetGUILDRolePrice_ (towntmpl.c)
// orig: SmitGuildEligible_, SmitGuildJoin_, SMITGUILDRoleAscension_, SMITGUILDNewRole_ (townsmit.c); as the original behaves
// orig: MageGuildEligible_, MageGuildJoin_, MAGEGUILDRoleAscension_, MAGEGUILDNewRole_ (townmage.c); as the original behaves
// orig: TempleGuildEligible_, TempleGuildJoin_, TEMPLEGUILDRoleAscension_, TEMPLEGUILDNewRole_ (towntmpl.c)
// as the original behaves
// orig: DojoGuildEligible_, DOJOGUILDRoleAscension_ (towndojo.c), PawnGuildEligible_
// orig: PAWNGUILDRoleAscension_ (townpawn.c)
// as the original behaves (their joins and new roles the same); tests: WW.FunctionTests Items2AdaptersC
public sealed class Training(IReadOnlyList<PartyMember?> records, CharacterTables tables, Inventory inventory, Levels levels, ITrainingSeams seams)
{
    /// <summary>The kinds of offer.</summary>
    public const byte TraitOffer = 3, AbilityOffer = 1, SkillOffer = 2, PlainTraitOffer = 0;
    /// <summary>The guilds, by their rank's byte.</summary>
    public const int Smith = 0, Mage = 1, Temple = 2, Pawn = 3, Dojo = 4;

    /// <summary>A guild's price to join (the "Induct" line's).</summary>
    public const int JoinPrice = 500;

    private const int MostAbility = 20, MostSkillLevel = 12, TrainedButton = 865, TooPoorButton = 900, AbilityButton = 850, RoleButton = 800;
    /// <summary>A role's state in <see cref="Roles"/> (<c>roleok</c>): not offered, offered, short of abilities, closed, taken, unavailable (another in training).</summary>
    public const int NotOffered = 0, Offered = 1, Short = 2, Closed = 3, Taken = 4, Unavailable = 5;

    /// <summary>The offers the last <see cref="Offer"/> made (<c>trainType</c>, <c>trainTypeN</c>).</summary>
    public List<TrainingOffer> Offers { get; } = [];

    /// <summary>Per role, how it stands for the member (<c>roleok</c>): 0 not offered here, 1 offered, 2 its abilities fall short, 3 closed, 4 its own or one it has a level in, 5 offered while another is closed.</summary>
    // orig: _roleok (pccreate.c); 15 ints
    public int[] Roles { get; } = new int[15];

    /// <summary>Per role, what each ability falls short of it (<c>XAbil</c>), 15 times 8.</summary>
    // orig: _XAbil (pccreate.c); 480 bytes
    public int[][] Shortfalls { get; } = Enumerable.Range(0, 15).Select(_ => new int[8]).ToArray();

    /// <summary>An offer is listed unless it is an ability already at 20 or a skill already at level 12.</summary>
    // orig: SetTrainType_ (towntmpl.c); as the original behaves
    public void AddOffer(int member, byte kind, short value, byte role)
    {
        var m = records[member]!;
        if ((kind == AbilityOffer && m.Abilities[value] >= MostAbility) || (kind == SkillOffer && m.BaseSkillLevel(value) >= MostSkillLevel))
        {
            return;
        }
        Offers.Add(new TrainingOffer(kind, value, role));
    }

    /// <summary>
    /// What a guild offers the member at its rank there: its own ability, traits and skills by rank, some by class and by the traits it already has (a trait
    /// it has is offered as the skill it leads to instead), listed through <see cref="AddOffer"/>.
    /// </summary>
    // orig: GetTrainFlags_ (towntmpl.c); as the original behaves; C: the role byte of an offer is often the class code's low byte
    public void Offer(int member, int guild)
    {
        Offers.Clear();
        var m = records[member]!;
        var rank = m.GuildRanks[guild];
        var cls = m.ClassCode;
        var own = (byte)cls;
        void Add(byte kind, int value, int role) => AddOffer(member, kind, (short)value, (byte)role);
        void Trait(int trait, int role)
        {
            if (!m.HasTrait((Trait)trait))
            {
                Add(TraitOffer, trait, role);
            }
        }
        // a trait the member lacks, else the skill it leads to
        void TraitOrSkill(int trait, int skill, int role) => Add(m.HasTrait((Trait)trait) ? SkillOffer : TraitOffer, m.HasTrait((Trait)trait) ? skill : trait, role);
        switch (guild)
        {
            case Smith:
                Add(AbilityOffer, 0, 0);
                if (rank > 5) Trait(45, 0);
                if (rank > 4)
                {
                    Trait(2, 0);
                    if (cls == 8) Trait(25, 8);
                    if (cls == 4) Trait(27, 4);
                }
                if (rank > 3) TraitOrSkill(23, 8, 0);
                if (rank > 2)
                {
                    TraitOrSkill(29, 24, 0);
                    Add(SkillOffer, 7, 4);
                    Add(SkillOffer, 20, 4);
                }
                if (rank > 1)
                {
                    Add(SkillOffer, 6, 4);
                    Add(SkillOffer, 9, 0);
                    Add(SkillOffer, 19, 4);
                }
                Add(SkillOffer, 1, 0);
                Add(SkillOffer, 2, 8);
                Add(SkillOffer, 3, 0);
                Add(SkillOffer, 4, 0);
                Add(SkillOffer, 5, 0);
                break;
            case Mage:
                Add(AbilityOffer, 1, 1);
                if (rank > 5) Trait(46, 1);
                if (rank > 4)
                {
                    Trait(55, 1);
                    Trait(33, 1);
                }
                if (rank > 3) TraitOrSkill(30, 26, 1);
                if (rank > 2) TraitOrSkill(28, 25, 1);
                if (rank > 1)
                {
                    if (m.MaxMana[2] > 0) Add(SkillOffer, 14, 11);
                    if (m.MaxMana[5] > 0) Add(SkillOffer, 17, 11);
                }
                if (m.MaxMana[1] > 0) Add(SkillOffer, 13, 1);
                if (m.MaxMana[4] > 0) Add(SkillOffer, 16, 1);
                break;
            case Temple:
                Add(AbilityOffer, 2, 2);
                if (rank > 5) Trait(46, 2);
                if (rank > 4)
                {
                    if (cls == 7) Trait(44, 7);
                    if (cls == 14) Trait(44, 14);
                    Trait(55, 2);
                    Trait(32, 2);
                }
                if (rank > 3) TraitOrSkill(31, 27, 2);
                if (rank > 2) TraitOrSkill(28, 25, 2);
                if (rank > 1)
                {
                    if (m.MaxMana[2] > 0) Add(SkillOffer, 14, 11);
                    if (m.MaxMana[5] > 0) Add(SkillOffer, 17, 11);
                }
                if (m.MaxMana[0] > 0) Add(SkillOffer, 12, 2);
                if (m.MaxMana[3] > 0) Add(SkillOffer, 15, 2);
                break;
            case Pawn:
                Add(AbilityOffer, 3, 3);
                if (rank > 5) Trait(15, 3);
                if (rank > 4)
                {
                    if (cls is 5 or 3 or 8) Trait(37, 5);
                    TraitOrSkill(61, 23, own);
                }
                if (rank > 3)
                {
                    if (cls is 5 or 3) Trait(8, 5);
                    Trait(56, own);
                }
                if (rank > 2)
                {
                    if (cls is 5 or 3 or 8) TraitOrSkill(28, 25, 3);
                    Trait(34, 3);
                    Add(SkillOffer, 20, 3);
                }
                if (rank > 1)
                {
                    Trait(6, own);
                    Add(SkillOffer, 21, 3);
                }
                if (cls == 5) TraitOrSkill(65, 32, 5);
                Add(SkillOffer, 5, 3);
                Add(SkillOffer, 6, 3);
                Add(SkillOffer, 7, 3);
                Add(SkillOffer, 22, 3);
                break;
            case Dojo:
                Add(AbilityOffer, 4, own);
                if (rank > 5)
                {
                    if (cls == 13 && m.Level > 17) Trait(16, 13);
                    Add(SkillOffer, 30, own);
                }
                if (rank > 4)
                {
                    if (cls == 10) Trait(15, 10);
                    if (cls == 13 && m.Level > 11) Trait(59, 13);
                    if (cls == 9) Trait(13, 9);
                }
                if (rank > 3)
                {
                    TraitOrSkill(23, 8, own);
                    if (cls == 9) Trait(54, own);
                    if (cls == 10) Trait(13, 10);
                }
                if (rank > 2)
                {
                    if (m.HasTrait(WW.Core.Characters.Trait.CloakOfNight)) Add(SkillOffer, 23, own);
                    if (cls != 6) Trait(56, own);
                    if (cls is 6 or 13) Trait(54, own);
                    if (cls is 9 or 13) Trait(12, own);
                    if (cls == 13) Trait(13, 13);
                    if (cls == 12) Trait(13, 12);
                }
                if (rank > 1 && cls != 6) Add(SkillOffer, 10, own);
                if (cls == 12) Trait(61, 12);
                if (cls != 9) Add(SkillOffer, 1, own);
                Add(SkillOffer, 4, own);
                Add(SkillOffer, 6, own);
                Add(SkillOffer, 19, own);
                break;
        }
    }

    /// <summary>The price of raising an ability by one: 100 per point up to 10, then 1,500 for 11, then 1,000 per point above 10.</summary>
    // orig: GetTrainAbilPrice_ (towntmpl.c); as the original behaves
    public int AbilityPrice(int member, int ability)
    {
        var next = records[member]!.Abilities[ability] + 1;
        return next <= 10 ? 100 * next : next == 11 ? 1500 : 1000 * (next - 10);
    }

    /// <summary>The price of the next level of a skill: the points it lacks, times the level plus 4; 0 when none lack.</summary>
    // orig: GetTrainSkillPrice_ (towntmpl.c); as the original behaves
    public int SkillPrice(int member, int skill)
    {
        var m = records[member]!;
        var next = m.BaseSkillLevel(skill) + 1;
        var lack = Levels.PointsForLevel(next) - m.SkillPoints[skill];
        return lack > 0 ? (next + 4) * lack : 0;
    }

    /// <summary>The price of a trait (<c>epowerPrice</c>).</summary>
    // orig: GetTrainTraitPrice_ (towntmpl.c); as the original behaves
    public int TraitPrice(int trait) => tables.TraitPrices[trait];

    /// <summary>An offer is trained (each offer once per level): its kind's training.</summary>
    // orig: GUILDTrain_ (towntmpl.c); as the original behaves; C: the kind is compared unsigned; kind 0 trains nothing
    public bool Train(int member, int offer, int bit)
    {
        if (offer < 0 || offer >= Offers.Count || AlreadyTrained(member, bit))
        {
            return false;
        }
        var o = Offers[offer];
        return o.Kind switch
        {
            AbilityOffer => TrainAbility(member, o.Value, bit),
            SkillOffer => TrainSkill(member, o.Value, bit),
            TraitOffer => TrainTrait(member, o.Value, bit),
            _ => false,
        };
    }

    /// <summary>An ability is raised by one (below 20) for its price; the offer is marked taken.</summary>
    // orig: GUILDTrainAbil_ (towntmpl.c); as the original behaves
    public bool TrainAbility(int member, int ability, int bit)
    {
        var m = records[member]!;
        if (AlreadyTrained(member, bit) || m.Abilities[ability] >= MostAbility)
        {
            return false;
        }
        var price = AbilityPrice(member, ability);
        if (!Pay(member, price))
        {
            return false;
        }
        MarkTrained(m, bit);
        m.Abilities[ability]++;
        seams.Answer(member, ability + AbilityButton);
        return true;
    }

    /// <summary>A skill is raised to its next level's points (below level 12) for its price; the offer is marked taken.</summary>
    // orig: GUILDTrainSkill_ (towntmpl.c); as the original behaves
    public bool TrainSkill(int member, int skill, int bit)
    {
        var m = records[member]!;
        if (AlreadyTrained(member, bit) || m.BaseSkillLevel(skill) >= MostSkillLevel)
        {
            return false;
        }
        if (!Pay(member, SkillPrice(member, skill)))
        {
            return false;
        }
        MarkTrained(m, bit);
        m.SkillPoints[skill] = (short)Levels.PointsForLevel(m.BaseSkillLevel(skill) + 1);
        seams.Answer(member, TrainedButton);
        return true;
    }

    /// <summary>A trait is given for its price; the offer is marked taken.</summary>
    // orig: GUILDTrainTrait_ (towntmpl.c); as the original behaves; C: the trait is unsigned (GivePCTrait_)
    public bool TrainTrait(int member, int trait, int bit)
    {
        var m = records[member]!;
        if (AlreadyTrained(member, bit) || !Pay(member, TraitPrice(trait)))
        {
            return false;
        }
        MarkTrained(m, bit);
        m.TraitWords[(uint)trait >> 5] |= 1u << (trait & 31);
        seams.Answer(member, TrainedButton);
        return true;
    }

    /// <summary>Whether the guild of bit <paramref name="bit"/> has trained the member this level (in Fixed, in every round the member has: 8.10).</summary>
    // orig: GUILDTrain_, GUILDTrainText_ (towntmpl.c); the test of the guild's bit in pc +0x27BC (the shift's count is its low 5 bits)
    public bool AlreadyTrained(int member, int bit)
    {
        var m = records[member]!;
        return Rounds?.Trained(m, bit) ?? (m.TrainingsTaken & (1u << bit)) != 0;
    }

    // the guild's bit set: in the word (the original), or in Fixed in the first round with it free
    private void MarkTrained(PartyMember m, int bit)
    {
        if (Rounds is { } rounds)
        {
            rounds.Take(m, bit);
            return;
        }
        m.TrainingsTaken |= 1u << bit;
    }

    // the price is taken from the gold carried when it is enough (TakePCGold_, no member number), else the guild master says it is too dear
    private bool Pay(int member, int price)
    {
        var m = records[member]!;
        if (price > m.Gold)
        {
            seams.Answer(member, TooPoorButton);
            return false;
        }
        inventory.TakeGold(m, -1, price);
        return true;
    }

    /// <summary>Whether the member may join a guild: already a member, of one of its classes, or with a level in one of its roles.</summary>
    // orig: SmitGuildEligible_ (townsmit.c), MageGuildEligible_ (townmage.c), TempleGuildEligible_ (towntmpl.c)
    // orig: DojoGuildEligible_ (towndojo.c), PawnGuildEligible_ (townpawn.c)
    // as the original behaves
    // C: the roles are the signed bytes at +0x27AB (RoleMarks), tested for not 0
    // BUG: with switch R10 on (Fixed) only a role the member has risen to (mark above 0) opens its guild: a role quest begun sets the mark to -1, which the
    // original's test takes as a role, so a member joined another class's guild by beginning that role's quest, then cancelled it and kept the membership
    // (the manual, "Guild Benefits": a character joins other guilds as it ascends to the elite roles)
    public bool MayJoin(int member, int guild)
    {
        var m = records[member]!;
        if (m.GuildRanks[guild] != 0)
        {
            return true;
        }
        foreach (var r in MarkRoles(guild))
        {
            if (m.RoleMarks[r] != 0 && (m.RoleMarks[r] > 0 || !GameRules.IsOn(RuleSets.RuleSwitches.RisenRolesOnly)))
            {
                return true;
            }
        }
        return AdmitsClass(guild, m.ClassCode);
    }

    /// <summary>The rules the game plays with (Classic when none is given): the guilds' joining asks switch R10.</summary>
    public RuleSets.GameRules GameRules { get; init; } = RuleSets.GameRules.Classic;

    /// <summary>The member's spare rounds of training (switch 8.10, Fixed); null: the original's one round a level.</summary>
    public TrainingRounds? Rounds { get; init; }

    // per guild: the classes it admits (tested before the marks in the original; the order does not change the answer)
    private static bool AdmitsClass(int guild, short cls) => guild switch
    {
        Smith => cls is 0 or 4 or 6 or 7 or 8 or 10 or 12 or 13 or 14,
        Mage => cls is 1 or 5 or 6 or 11 or 12 or 13,
        Temple => cls is 2 or 7 or 9 or 11 or 14 or 13,
        Pawn => cls is 3 or 5 or 8 or 10 or 12,
        _ => cls is 6 or 9 or 10 or 12 or 13,
    };

    // per guild: the roles whose mark (+0x27AB) admits
    private static int[] MarkRoles(int guild) => guild switch
    {
        Smith => [4, 6, 7, 8, 10, 12, 13, 14],
        Mage => [5, 6, 11, 12, 13],
        Temple => [7, 9, 11, 14, 13],
        Pawn => [5, 8, 10, 12],
        _ => [6, 9, 10, 12, 13],
    };

    /// <summary>The member joins a guild for 500 gold (else the guild master says it is too dear).</summary>
    // orig: SmitGuildJoin_ (townsmit.c), MageGuildJoin_ (townmage.c), TempleGuildJoin_ (towntmpl.c), DojoGuildJoin_ (towndojo.c)
    // orig: PawnGuildJoin_ (townpawn.c)
    // as the original behaves
    public bool Join(int member, int guild)
    {
        var m = records[member]!;
        if (m.Gold < JoinPrice)
        {
            seams.Answer(member, TooPoorButton);
            return false;
        }
        inventory.TakeGold(m, -1, JoinPrice);
        m.GuildRanks[guild] = 1;
        return true;
    }

    /// <summary>The price of a new role: 250, 500 for roles 4 and 8, 750 (times its mark plus 1) for 5 to 7, 500 so for 9, 1,000 so for 10 and 11, 25,000 for 12 to 14.</summary>
    // orig: GetGUILDRolePrice_ (towntmpl.c); as the original behaves; C: the mark is the signed byte at +0x27AB + role
    public int RolePrice(int member, int role)
    {
        var mark = records[member]!.RoleMarks[role];
        return role switch
        {
            4 or 8 => 500,
            5 or 6 or 7 => 750 * mark + 750,
            9 => 500 * mark + 500,
            10 or 11 => 1000 * mark + 1000,
            12 or 13 or 14 => 25000,
            _ => 250,
        };
    }

    /// <summary>
    /// The roles a guild offers the member (each 1), marked by its abilities (2 short), a closed one (3; any closed role leaves the other offers at 5), and
    /// its own or one it has a level in (4).
    /// </summary>
    // orig: SMITGUILDRoleAscension_ (townsmit.c), TEMPLEGUILDRoleAscension_ (towntmpl.c); and the mage's, dojo's and pawn's; as the original behaves
    // C: the role levels are the record's bytes at +0x279C (RoleLevels)
    public void OfferRoles(int member, int guild)
    {
        Array.Clear(Roles);
        foreach (var s in Shortfalls)
        {
            Array.Clear(s);
        }
        foreach (var r in OfferedRoles(guild))
        {
            Roles[r] = Offered;
        }
        var m = records[member]!;
        levels.QualifyRoles(m, Roles, Shortfalls);
        var closed = false;
        for (var r = 0; r < Roles.Length; r++)
        {
            if (m.RoleMarks[r] < 0)
            {
                closed = true;
            }
            if (Roles[r] > NotOffered)
            {
                if (m.RoleMarks[r] < 0)
                {
                    Roles[r] = Closed;
                }
                if (r == m.ClassCode || m.RoleLevels[r] != 0)
                {
                    Roles[r] = Taken;
                }
            }
        }
        if (closed)
        {
            for (var r = 0; r < Roles.Length; r++)
            {
                if (Roles[r] == Offered)
                {
                    Roles[r] = Unavailable;
                }
            }
        }
    }

    // per guild: the roles it offers (the roleok entries it sets to 1)
    private static int[] OfferedRoles(int guild) => guild switch
    {
        Smith => [4, 6, 7, 8, 10],
        Mage => [5, 6, 11],
        Temple => [7, 9, 11],
        Pawn => [5, 10],
        _ => [6, 9, 10],
    };

    /// <summary>
    /// The member takes a new role: an open role that is offered costs its price (when it is not locked); a closed one is free. The guild master then
    /// answers with the role (after input is blocked).
    /// </summary>
    // orig: SMITGUILDNewRole_ (townsmit.c), TEMPLEGUILDNewRole_ (towntmpl.c); and the others; as the original behaves
    // orig: GuildTrainRole_ (towntmpl.c); gBlockInput 500 and GMProcessButton_(pc, role + 800): the answer below
    // C: the original writes the lock word back to itself (a no-op); the role screen's state is Roles
    public bool NewRole(int member, int role)
    {
        var m = records[member]!;
        if (m.RoleMarks[role] >= 0 && Roles[role] != Closed)
        {
            if (Roles[role] != Offered)
            {
                return false;
            }
            var price = RolePrice(member, role);
            if (price > m.Gold)
            {
                seams.Answer(member, TooPoorButton);
                return false;
            }
            if (m.RoleLock < 0)
            {
                return false;
            }
            inventory.TakeGold(m, -1, price);
        }
        seams.BlockInput();
        seams.Answer(member, role + RoleButton);
        return true;
    }
}
