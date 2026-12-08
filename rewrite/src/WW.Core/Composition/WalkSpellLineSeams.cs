using WW.Core.Encounters;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>
/// The walk's answers to the spells' line helpers (<see cref="SpellLines"/>): given them, the fight's deeds run the charms, raisings,
/// shapes and summonings in the C#, and summoning places its creatures through <see cref="Summoning"/>. A spell's visual is the effects', a line the
/// walk's reports, the level's areas the walk's. The shapes' sheets and models, banishing's places and the network are labelled stand-ins.
/// </summary>
// new: the composition of ISpellLineSeams over the started world
public sealed class WalkSpellLineSeams(ICombatLog reports, WalkLevel level, ObjectWorld world, CreatureTable table, Func<WalkEffects> effects) : ISpellLineSeams
{
    /// <inheritdoc/>
    /// <remarks>Single play: no other player to tell.</remarks>
    public void RegardTold(int npc, int member)
    {
    }

    /// <inheritdoc/>
    // orig: StartSpellEFX_ (combat.c); C# (EffectMaking.Start)
    public void StartEffect(int caster, int target, int effect) => effects().Making.Start(caster, target, effect);

    /// <inheritdoc/>
    // orig: SetMonsterShadow_ (monster.c); C# (MonsterAppearance.SetShadow): the body takes its template's shadow again
    public void ShadowRestored(int mon)
    {
        if (world.CreatureObjects.TryGetValue(mon, out var body))
        {
            _appearance.SetShadow(mon, body);
        }
    }

    private readonly Creatures.MonsterAppearance _appearance = new(table, new WalkAppearanceSeams(table));

    /// <inheritdoc/>
    public ICombatLog Log => reports;

    /// <summary>The banishing place's search (<see cref="Encounters.RandomEncounters.BanishPlace"/>), once the encounters exist; null: none.</summary>
    public Encounters.RandomEncounters? Encounters { get; set; }

    /// <summary>The group's teleport (<see cref="Fight.GroupTeleport"/>), once the events' moves exist; null: nobody moves.</summary>
    public Fight.GroupTeleport? Teleports { get; set; }

    /// <summary>The party's records, whose sheets change shape.</summary>
    public Characters.Party? Members { get; set; }

    /// <inheritdoc/>
    // orig: FindBanishDest_ (genenc.c); C# (RandomEncounters.BanishPlace)
    public Vec3? BanishPlace(int mon)
    {
        var place = default(Vec3);
        return Encounters is { } e && e.BanishPlace(mon, ref place) ? place : null;
    }

    /// <inheritdoc/>
    // orig: TeleportGroupToDest_ (combat.c); C# (GroupTeleport.Teleport)
    public void TeleportGroup(int mon, Vec3 to) => Teleports?.Teleport(mon, to);

    /// <inheritdoc/>
    public ILevelAreas Areas => level;

    /// <inheritdoc/>
    /// <remarks>The teleport passes the place's area where the room test takes an interior, as the original's call does.</remarks>
    // orig: ObjectSpaceOK_ (genenc.c); C# (ObjectSpace.IsFree), the drawn heights in play (WalkObjectSpaceSeams.InPlay)
    public bool SpaceFree(Vec3 at, float radius, int area) => ObjectSpace.IsFree(at, radius, area, world.Grid, table, _space);

    private readonly WalkObjectSpaceSeams _space = new(level, WalkObjectSpaceSeams.InPlay);

    /// <inheritdoc/>
    // orig: ReversePolymorph_ (combat.c); C# (ShapeSheets.Leave)
    public void ReverseShape(int member, int shape)
    {
        if (Members?[member] is { } m)
        {
            Characters.ShapeSheets.Leave(m, shape);
        }
    }

    /// <inheritdoc/>
    // orig: ApplyPolymorph_ (combat.c); C# (ShapeSheets.Take); the record's ramp time, most and present hit points after it
    public MemberVitals ApplyShape(int member, int shape)
    {
        if (Members?[member] is not { } m)
        {
            return new(table[member].ActionTime, table[member].MaxHitPoints, table[member].HitPoints);
        }
        Characters.ShapeSheets.Take(m, shape);
        return new(m.RampTime, m.MaxHitPoints, m.HitPoints);
    }

    /// <inheritdoc/>
    /// <remarks>Single play: no other player to tell.</remarks>
    public void ShapeTold(int member)
    {
    }

    /// <summary>A member's change of form: its model and its body (<see cref="WalkPolymorphSeams"/>), set by the walk; null: no body changes.</summary>
    public WalkPolymorphSeams? Forms { get; set; }

    /// <inheritdoc/>
    // orig: MyPCModel_ (monster.c); C# (MemberForms.Model)
    public int MemberModel(int member) => Forms?.MemberModel(member) ?? 0;

    /// <inheritdoc/>
    // orig: PolymorphMonsterModel_ (monster.c); C# (MonsterPolymorph.Change)
    public void ShapeModel(int member, int model) => Forms?.Polymorph.Change(member, model);

    /// <inheritdoc/>
    /// <remarks>Never reached: the fight's deeds are given the summons' parts, so Summoning answers it (PortedLineSeams).</remarks>
    public int SummonCreatures(int caster, int kind, int count, int how) => throw new InvalidOperationException("the fight's own (Summoning)");
}
