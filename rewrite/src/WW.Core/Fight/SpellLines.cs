using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Fight;

/// <summary>What a member's sheet holds after it changed shape: the action time, the most hit points and the hit points the creature record takes over.</summary>
/// <param name="ActionTime">pc +0x12C: the time an action takes, in ms.</param>
/// <param name="MaxHitPoints">pc +0xF8: the most hit points.</param>
/// <param name="HitPoints">pc +0xF6: the hit points.</param>
// orig: PolyMorph_ (combat.c); the three fields it copies from the record ApplyPolymorph_ changed
public readonly record struct MemberVitals(int ActionTime, short MaxHitPoints, short HitPoints);

/// <summary>
/// What the spells' line helpers call and do not own: the NPCs' regard told to the network, a spell's visual effect, the shadow, the world's places (banishing,
/// the portal, the space a body needs), the sheet's change of shape and its model, summoning creatures into the world, and the fight's log.
/// </summary>
// new: the boundary of the line helpers of combat.c; each call stands where the original makes it
public interface ISpellLineSeams
{
    /// <summary>The level's areas: which interior holds a point, and whose map rectangle.</summary>
    // new: the one service in place of the per-caller InBSPArea_ and InBSPBounds_ seams
    ILevelAreas Areas { get; }

    /// <summary>A member's regard for an NPC is told to the network.</summary>
    // orig: NetMsg_NPCREGS_ (network.c) seam
    void RegardTold(int npc, int member);

    /// <summary>A spell's visual effect starts.</summary>
    // orig: StartSpellEFX_ (combat.c) seam: presentation
    void StartEffect(int caster, int target, int effect);

    /// <summary>The creature's shadow is set again after it rose.</summary>
    // orig: SetMonsterShadow_ (monster.c) seam: drawing
    void ShadowRestored(int mon);

    /// <summary>The fight's log (<c>NetMsg_COMBMSG_</c>): where the lines go.</summary>
    // new: the one service in place of the per-caller NetMsg_COMBMSG_ seams
    ICombatLog Log { get; }

    /// <summary>Where a banished creature goes, or null when there is no such place.</summary>
    // orig: FindBanishDest_ (genenc.c) seam: the world's places
    Vec3? BanishPlace(int mon);

    /// <summary>The creature and its group are moved to the place.</summary>
    // orig: TeleportGroupToDest_ (combat.c) seam: the world's placement
    void TeleportGroup(int mon, Vec3 to);

    /// <summary>A body of the radius has room at the place, in the area's BSP (-1: none).</summary>
    // orig: ObjectSpaceOK_ (genenc.c) seam: the world's placement
    bool SpaceFree(Vec3 at, float radius, int area);

    /// <summary>The member's sheet leaves the shape it had.</summary>
    // orig: ReversePolymorph_ (combat.c) seam: the character sheet
    void ReverseShape(int member, int shape);

    /// <summary>The member's sheet takes the shape; what the record then holds.</summary>
    // orig: ApplyPolymorph_ (combat.c) seam: the character sheet; the three fields PolyMorph_ then reads
    MemberVitals ApplyShape(int member, int shape);

    /// <summary>The change of shape is told to the network.</summary>
    // orig: NetMsg_POLYMORPH_ (network.c) seam
    void ShapeTold(int member);

    /// <summary>The model the member's sheet asks for.</summary>
    // orig: MyPCModel_ (monster.c) seam: the models
    int MemberModel(int member);

    /// <summary>The member's body takes the model.</summary>
    // orig: PolymorphMonsterModel_ (monster.c) seam: the models; C# (MonsterPolymorph.Change), answered where a model loader exists
    void ShapeModel(int member, int model);

    /// <summary>Creatures of the kind are placed in the world for the caster; how many came.</summary>
    // orig: SummonMonsters_ (genenc.c) seam: places creatures in the world
    int SummonCreatures(int caster, int kind, int count, int how);
}

/// <summary>The state the line helpers keep that no other model holds yet: each member's regard for each NPC and a word of its record drawn against on raising.</summary>
// orig: _pc (d6glob.c)
// pc +0x1DE6 (a signed byte per NPC species, after the quest flags) and the creature record's +0x1D6 for a member; to move onto PartyMember
// and Creature when those are modelled (as SpellWorld's fields)
public sealed class SpellLineWorld
{
    /// <summary>How many NPC species a member keeps a regard for.</summary>
    public const int NpcCount = 256;

    /// <summary>pc +0x1DE6 + species: a member's regard for an NPC, -100 to 100.</summary>
    public sbyte[][] NpcRegard { get; } = Enumerable.Range(0, CreatureTable.PartySlots).Select(_ => new sbyte[NpcCount]).ToArray();

    /// <summary>The creature record's +0x1D6 of a member: a raising fails (a draw up to it is 0) and the body sinks a state deeper (meaning UNCERTAIN).</summary>
    public short[] RaiseDraw { get; } = new short[CreatureTable.PartySlots];
}

/// <summary>
/// The spells' helpers that write a line of their own: charming, the twisted master, freeing the bound, stone to flesh, raising the dead, a spirit joining,
/// banishing, the portal, a member's change of shape and summoning. Each answers the line it left in its caller's buffer (null: none), or tells the log itself.
/// </summary>
// orig: CharmMonster_ (combat.c), TwistedMaster_ (combat.c), UnBindMonster_ (combat.c), UnStoneMonster_ (combat.c)
// orig: ResurrectMonster_ (combat.c), JoinWithCet_ (combat.c), BanishMonster_ (combat.c)
// orig: TeleportToPortal_ (combat.c)
// orig: PolyMorph_ (combat.c), SummonSpell_ (combat.c); as the original behaves; tests: WW.FunctionTests SpellLineAdapters
public sealed class SpellLines(CreatureTable table, Party party, ObjectWorld world, SpellWorld portals, SpellLineWorld state, KillBook book, FightRules rules,
    SpellRules spellRules, SpecialAttacks specials, BlowLanding landing, CreatureDecisions decisions, CharacterSheet sheet, GameRandom random, IFightSeams seams,
    ISpellLineSeams lines)
{
    // the combat strings (combatstr) the helpers write
    private const int LineNothing = 2, LineRaised = 3, LineShapeBack = 6, LineShapeTaken = 7, LineCharmResisted = 11, LineUnstoned = 138, LineStoned = 139, LineMasterFailed = 147;
    private const int LineMastered = 148, LineCharmed = 153, LineSummoned = 158, LineNoneSummoned = 159, LineFailed = 193, LineSinksDeeper = 194, LineSinksDeepest = 195;
    private const int LineBanished = 211, LineThroughPortal = 212;
    private const int ResistAllegiance = 2, ResistCharm = 14, CharmDraw = 100, MasterDraw = 125, StoneDraw = 8, StoneAbility = 5;
    private const int RegardMost = 100, RegardDraw = 4;
    private const int MasterEffect = 72;
    private const short DeepestDeath = 5;
    private const int LeastRaisedHitPoints = 5;
    private const MoveFlags2 SinkingOrLanded = MoveFlags2.Sinking | MoveFlags2.Landed;
    private const float RiseScale = 1e-4f;
    private const double PortalLift = 512.0, PortalRoom = 32.0;

    // a line of the combat strings naming a creature
    private static SpellReport Line(int line, int mon) => new(SpellLineKind.Text, line, mon, 0);

    /// <summary>
    /// The target may be charmed: one in play, alive and that can be hurt; the power is 75 plus the caster's focus on 25 against its resistance of kind 14 and a
    /// draw of 100, then the focused time against its resistance of kind 2. Charmed, its charm affliction grows by what is left; an NPC stops talking and a member
    /// caster's regard for it rises by 1 to 4; it drops its target.
    /// </summary>
    // orig: CharmMonster_ (combat.c); as the original behaves (eax target, edx caster, ebx the line buffer, ecx the time)
    public SpellReport? Charm(int target, int caster, int ms)
    {
        if (target == CreatureTable.NoTarget || table[target].InUse == 0 || table[target].DeathState != 0 || landing.Invulnerable(target, 0))
        {
            return null;
        }
        var resist = specials.Resist(target, ResistCharm, spellRules.Focus(caster, 25) + 75, caster);
        if (random.Next(CharmDraw) >= resist)
        {
            return Line(LineCharmResisted, target);
        }
        var time = specials.Resist(target, ResistAllegiance, spellRules.Focus(caster, ms), caster);
        if (time <= 0)
        {
            return Line(LineCharmResisted, target);
        }
        var c = table[target];
        decisions.SetAffliction(target, (int)Affliction.Calmed, c.Afflictions[Affliction.Calmed] + time);
        if (c.Npc is { } npc)
        {
            c.Npc = npc with { TalkingTo = -1 };
            if (caster is >= 0 and < CreatureTable.PartySlots)
            {
                var regard = state.NpcRegard[caster][c.Species] + random.Next(RegardDraw) + 1;
                state.NpcRegard[caster][c.Species] = (sbyte)(regard > RegardMost ? RegardMost : regard < -RegardMost ? -RegardMost : regard);
                lines.RegardTold(c.Species, caster);
            }
        }
        c.Target = CreatureTable.NoTarget;
        c.TargetFlag = 0;
        seams.StateTold(target);
        return Line(LineCharmed, target);
    }

    /// <summary>The target may be turned to stone by a spell (the focused power): the line it wrote, [139] when the creature turned to stone, [11] when it resisted.</summary>
    // orig: StoneMonster_ (combat.c); as the original behaves (eax target, edx caster, ebx the line buffer)
    public SpellReport? Petrify(int target, int caster) =>
        spellRules.Petrify(target, caster, true) ? Line(table[target].DeathState == DeathStates.Stone ? LineStoned : LineCharmResisted, target) : null;

    /// <summary>
    /// The caster takes the target over: one with hit points, alive and that can be hurt, not a member's spell on a member; the power is 75 plus the caster's focus
    /// on 25 against its resistance of kind 2 and a draw of 125; in a network game a member cannot be taken. Taken, its allegiance is the caster's and it drops its target.
    /// </summary>
    // orig: TwistedMaster_ (combat.c)
    // as the original behaves (eax target, edx caster, ebx the line buffer); C: it tests the hit points, not whether the target is in play
    public SpellReport? TwistedMaster(int target, int caster)
    {
        if (target == CreatureTable.NoTarget || table[target].HitPoints <= 0 || table[target].DeathState != 0 || landing.Invulnerable(target, 0))
        {
            return null;
        }
        if (caster < 0 || (target < CreatureTable.PartySlots && caster < CreatureTable.PartySlots))
        {
            return Line(LineMasterFailed, target);
        }
        var resist = specials.Resist(target, ResistAllegiance, spellRules.Focus(caster, 25) + 75, caster);
        if (random.Next(MasterDraw) >= resist || (target < CreatureTable.PartySlots && book.MultiPlayer))
        {
            return Line(LineMasterFailed, target);
        }
        lines.StartEffect(caster, target, MasterEffect);
        decisions.SetAffliction(target, (int)Affliction.Charmed, caster + 1);
        decisions.SetTarget(target, CreatureTable.NoTarget, 0);
        seams.StateTold(target);
        return Line(LineMastered, target);
    }

    /// <summary>
    /// The target is freed from sleep and binding: one in play and alive (else the "nothing" line). Asleep or bound, its clock is brought down to its next action's
    /// time; both afflictions end and its panel is drawn again.
    /// </summary>
    // orig: UnBindMonster_ (combat.c); as the original behaves (eax target, edx the line buffer)
    // C: the clock is lowered, never raised (compared unsigned); the panel flag is written for any slot: past gPartyU for a creature (not modelled: PanelStale is the party's)
    public SpellReport? Unbind(int target)
    {
        if (target == CreatureTable.NoTarget || table[target].InUse == 0 || table[target].DeathState != 0)
        {
            return Line(LineNothing, CreatureTable.NoTarget);
        }
        var c = table[target];
        if (c.Afflictions[Affliction.Asleep] != 0 || c.Afflictions[Affliction.Paralyzed] != 0)
        {
            var t = (uint)X87.Chop(rules.ActionTimeOf(target) * ((double)rules.PhaseMultiplier * RiseScale));
            if (t < c.PhaseClock)
            {
                c.PhaseClock = t;
            }
        }
        decisions.SetAffliction(target, (int)Affliction.Asleep, 0);
        decisions.SetAffliction(target, (int)Affliction.Paralyzed, 0);
        if (target < CreatureTable.PartySlots)
        {
            book.PanelStale[target] = true;
        }
        seams.StateTold(target);
        return null;
    }

    /// <summary>
    /// A stone target turns back to flesh: one in play and stone (else the "nothing" line); a member's spell on a creature fails when a draw on the member's sixth
    /// ability is below 8. It lives with at least 1 hit point and stands ready.
    /// </summary>
    // orig: UnStoneMonster_ (combat.c); as the original behaves (eax target, edx caster, ebx the line buffer)
    public SpellReport? Unstone(int target, int caster)
    {
        if (target == CreatureTable.NoTarget || table[target].InUse == 0 || table[target].DeathState != DeathStates.Stone)
        {
            return Line(LineNothing, CreatureTable.NoTarget);
        }
        if (target >= CreatureTable.PartySlots && caster is >= 0 and < CreatureTable.PartySlots && random.Next(party[caster]!.Abilities[StoneAbility]) < StoneDraw)
        {
            return Line(LineNothing, CreatureTable.NoTarget);
        }
        var c = table[target];
        c.DeathState = 0;
        if (c.HitPoints < 1)
        {
            c.HitPoints = 1;
        }
        if (target < CreatureTable.PartySlots)
        {
            c.MemberHitPoints = c.HitPoints;
            book.PanelStale[target] = true;
            party[target]!.Petrified = 0;
        }
        else if (c.Species != 0)
        {
            book.NpcStatus[c.Species] = c.DeathState;
        }
        StandUp(target, CreatureAction.Waiting, true);
        return Line(LineUnstoned, target);
    }

    /// <summary>
    /// A dead member may be raised: the spell's strength (3 or 5) must reach how dead it is. Beyond plain death, or with the weaker spell, a draw up to the record's
    /// word may be 0: the body then sinks a state deeper (up to 5) with its lines. Raised, it lives with all its hit points (a vampire with a tenth, at least 5) and stands ready.
    /// </summary>
    // orig: ResurrectMonster_ (combat.c); as the original behaves (eax target, ebx the line buffer, ecx the strength); only members: a creature target writes the
    // "nothing" line, so the creature branch after the raise (the NPC status, the type's flag) is never reached and not ported
    public SpellReport? Resurrect(int target, int strength)
    {
        if (target is CreatureTable.NoTarget or >= CreatureTable.PartySlots || table[target].InUse == 0 || table[target].DeathState < DeathStates.Dead || table[target].DeathState > strength)
        {
            return Line(LineNothing, CreatureTable.NoTarget);
        }
        var c = table[target];
        if ((c.DeathState > DeathStates.Dead || strength == DeathStates.Dead) && random.Next(state.RaiseDraw[target]) == 0)
        {
            var line = Line(LineFailed, CreatureTable.NoTarget);
            if (c.DeathState < DeepestDeath)
            {
                c.DeathState++;
                lines.Log.Report(line);
                line = Line(c.DeathState == DeathStates.Dead + 1 ? LineSinksDeeper : LineSinksDeepest, target);
            }
            party[target]!.Petrified = c.DeathState;
            book.PanelStale[target] = true;
            seams.StateTold(target);
            return line;
        }
        c.DeathState = 0;
        if (sheet.HasTrait(target, (int)Trait.Vampirism))
        {
            c.HitPoints = (short)(c.MaxHitPoints / 10);
            if (c.HitPoints < LeastRaisedHitPoints)
            {
                c.HitPoints = LeastRaisedHitPoints;
                if (c.HitPoints > c.MaxHitPoints)
                {
                    c.HitPoints = c.MaxHitPoints;
                }
            }
        }
        else
        {
            c.HitPoints = c.MaxHitPoints;
        }
        c.Flags2 &= ~SinkingOrLanded;
        c.MemberHitPoints = c.HitPoints;
        book.PanelStale[target] = true;
        party[target]!.Petrified = 0;
        StandUp(target, CreatureAction.Waiting, true);
        return Line(LineRaised, target);
    }

    /// <summary>
    /// A member is joined by its spirit: it lives with all its hit points, thirteen of its afflictions end, and it stands ready at once. A creature, or a member out of play, is not.
    /// </summary>
    // orig: JoinWithCet_ (combat.c); as the original behaves; C: it reads the slot's record before testing the slot, and the afflictions end in the order
    // 0, 3, 4, 5, 6, 7, 8, 9, 10, 2, 1, 13, 12
    public void JoinWithSpirit(int mon)
    {
        if (table[mon].InUse == 0 || mon is < 0 or >= CreatureTable.PartySlots)
        {
            return;
        }
        var c = table[mon];
        c.HitPoints = c.MaxHitPoints;
        c.DeathState = 0;
        foreach (var affliction in (ReadOnlySpan<int>)[(int)Affliction.Asleep, (int)Affliction.Paralyzed, (int)Affliction.Blinded, (int)Affliction.Insane, (int)Affliction.PoisonStrength, (int)Affliction.PoisonPeriod, (int)Affliction.PoisonClock, (int)Affliction.Nauseous, (int)Affliction.Diseased, (int)Affliction.Silenced, (int)Affliction.Frightened, (int)Affliction.Charmed, (int)Affliction.Cursed])
        {
            decisions.SetAffliction(mon, affliction, 0);
        }
        c.Flags2 &= ~SinkingOrLanded;
        c.MemberHitPoints = c.HitPoints;
        book.PanelStale[mon] = true;
        party[mon]!.Petrified = 0;
        StandUp(mon, CreatureAction.Ready, false);
    }

    // orig: UnStoneMonster_, ResurrectMonster_, JoinWithCet_ (combat.c); their common end, as the original behaves: the body stands ready
    // (waiting, or no action for the joining), its clock set to its next action's time (none for the joining), its animation played, its shadow set, its fall's
    // three fields cleared, told
    // C: the clock is ramp * (UserPhaseMult * 1e-4f) chopped as a 64-bit integer, its low word kept
    private void StandUp(int mon, short action, bool timed)
    {
        var c = table[mon];
        c.AiFlags &= ~CreatureFlags.HeldStill;
        c.Action = (ushort)action;
        c.ActionArg = action;
        c.Gait = 0;
        c.ActionAnimation = (short)seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready);
        c.PhaseClock = timed ? (uint)(long)X87.Truncate(rules.ActionTimeOf(mon) * ((double)rules.PhaseMultiplier * RiseScale)) : 0;
        seams.Animations.PlayAnimation(mon, c.ActionAnimation, -1, -1, -1);
        lines.ShadowRestored(mon);
        c.RiseLimit = 0;
        c.SinkClock = 0;
        c.FallStart = 0;
        seams.StateTold(mon);
    }

    /// <summary>The target is banished to a place the world finds, with its group; one that cannot be hurt, or with no place, is not. The line goes to the log.</summary>
    // orig: BanishMonster_ (combat.c); as the original behaves
    public void Banish(int target)
    {
        if (target < 0)
        {
            return;
        }
        var place = landing.Invulnerable(target, 0) ? null : lines.BanishPlace(target);
        if (place is { } to)
        {
            lines.TeleportGroup(target, to);
            lines.Log.Report(Line(LineBanished, target));
            return;
        }
        lines.Log.Report(Line(LineFailed, CreatureTable.NoTarget));
    }

    /// <summary>
    /// The target goes through the level's portal with its group: the portal must be set on this level, the target in play and able to be hurt, and the place, 512
    /// units above the portal and brought to the ground, must have room for its model and 32 more. The line goes to the log.
    /// </summary>
    // orig: TeleportToPortal_ (combat.c); as the original behaves
    public void TeleportToPortal(int target)
    {
        if (portals.PortalFlag[portals.Spoke] == 0)
        {
            lines.Log.Report(Line(LineNothing, CreatureTable.NoTarget));
            return;
        }
        if (table[target].InUse == 0 || landing.Invulnerable(target, 0))
        {
            lines.Log.Report(Line(LineFailed, CreatureTable.NoTarget));
            return;
        }
        var place = portals.PortalBase[portals.Spoke];
        place = place with { Y = (float)(place.Y + PortalLift) };
        place = place with { Y = seams.Ground.AdjustBase(place, 0f).Y };
        var area = lines.Areas.AreaAt(place);
        var radius = (float)(world.CreatureObjects[target].ModelRadius + PortalRoom);
        if (!lines.SpaceFree(place, radius, area))
        {
            lines.Log.Report(Line(LineFailed, CreatureTable.NoTarget));
            return;
        }
        lines.TeleportGroup(target, place);
        lines.Log.Report(Line(LineThroughPortal, target));
    }

    /// <summary>
    /// A member takes a shape (0 its own, 1 and 2 the others) unless it has it: the sheet leaves the old and takes the new, and the creature record takes the
    /// sheet's action time and hit points; the line, the network, the model and the panel follow.
    /// </summary>
    // orig: PolyMorph_ (combat.c); as the original behaves (eax member, edx shape); the shape is pc +0x2762 (PartyMember.WisdomTest)
    public void Polymorph(int member, int shape)
    {
        if (member is < 0 or >= CreatureTable.PartySlots || party[member]!.WisdomTest == shape)
        {
            return;
        }
        var p = party[member]!;
        var old = p.WisdomTest;
        p.WisdomTest = (short)shape;
        lines.ReverseShape(member, old);
        var vitals = lines.ApplyShape(member, shape);
        var c = table[member];
        c.ActionTime = vitals.ActionTime;
        c.MaxHitPoints = vitals.MaxHitPoints;
        c.HitPoints = vitals.HitPoints;
        if (shape == 0 ? old is 1 or 2 : shape is 1 or 2)
        {
            lines.Log.Report(Line(shape == 0 ? LineShapeBack : LineShapeTaken, member));
        }
        lines.ShapeTold(member);
        lines.ShapeModel(member, lines.MemberModel(member));
        book.PanelStale[member] = true;
    }

    /// <summary>Creatures of the kind are summoned for the caster: the line says how many came, or that none did.</summary>
    // orig: SummonSpell_ (combat.c); as the original behaves (eax caster, edx kind, ebx count, ecx the line buffer, the stack word how)
    public SpellReport Summon(int caster, int kind, int count, int how)
    {
        var n = lines.SummonCreatures(caster, kind, count, how);
        return n > 0 ? new SpellReport(SpellLineKind.Summoned, LineSummoned, kind, n) : Line(LineNoneSummoned, CreatureTable.NoTarget);
    }
}
