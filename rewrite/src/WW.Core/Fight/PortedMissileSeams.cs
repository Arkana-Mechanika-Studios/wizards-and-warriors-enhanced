using WW.Core.Items;
using WW.Core.Missiles;
using WW.Core.Physics;

namespace WW.Core.Fight;

/// <summary>
/// The missile's flight's seams with the fight's C# answering its own: a hit landing, a hit reaction queued and an item's spell, and, given the sweep, the line
/// through the level's objects and a thrown weapon's return. The world's (the object lists, the registry, the level's collision, the item objects), presentation
/// and the network go on to the seams it wraps.
/// </summary>
// new: the composition of the missile's flight with the fight (the sweep); each call stands where the original makes it
public sealed class PortedMissileSeams(IMissileWorldSeams inner, Fight fight, SpellRules spells, LevelObjectSweep? sweep = null, Items.ItemDeeds? itemDeeds = null, Action<int, int, int, Vec3>? bombSpell = null) : IMissileSeams
{
    /// <inheritdoc/>
    // orig: GraphObj_ValidAttach_ (graphobj.c); C# (ModelAttachments.Has) when the object has its model's attach points
    public bool HasAttach(WorldObject obj, int part) => obj.Attachments is { } a ? a.Has(part) : inner.HasAttach(obj, part);

    /// <inheritdoc/>
    // orig: GraphObj_CalcAttachBase_ (graphobj.c); C# (ModelAttachments.PointOf) when the object has its model's attach points
    public Vec3 AttachPoint(WorldObject obj, int part) => obj.Attachments is { } a ? a.PointOf(obj, part) : inner.AttachPoint(obj, part);

    /// <inheritdoc/>
    public void Unlist(WorldObject obj) => inner.Unlist(obj);

    /// <inheritdoc/>
    public void List(WorldObject obj) => inner.List(obj);

    /// <inheritdoc/>
    public void TerrainFollows(WorldObject obj) => inner.TerrainFollows(obj);

    /// <inheritdoc/>
    public int LevelHit(Vec3 from, ref Vec3 to) => inner.LevelHit(from, ref to);

    /// <inheritdoc/>
    public ILevelAreas Areas => inner.Areas;

    /// <inheritdoc/>
    // orig: SM_ObjectCollision_nof_ (obj_phys.c); C# (LevelObjectSweep.Sweep), the reach factors 1 and 1 that SM_Model_Collide_ passes
    public int ObjectSweep(WorldObject obj, Vec3 from, ref Vec3 to, bool outside, int shooter, int target, int how) =>
        sweep is not null ? sweep.Sweep(from, ref to, 1f, 1f, outside, shooter, target, how) : inner.ObjectSweep(obj, from, ref to, outside, shooter, target, how);

    /// <inheritdoc/>
    public int PartyGroup(int member) => inner.PartyGroup(member);

    /// <inheritdoc/>
    public MissileBody CreateItemObject(int kind, Vec3 at, Vec3 angles, out int number) => inner.CreateItemObject(kind, at, angles, out number);

    /// <inheritdoc/>
    // orig: GraphObj_SetOrigin_ (graphobj.c); C# (ModelAttachments.SetOrigin) when the object has its model's attach points and the point is one of them
    // C: the original reads the entry before the table for -1; that stays the seam's
    public void SetDrawingOrigin(MissileBody body, int attach)
    {
        if (body.Object.Attachments is { } a && attach >= 0)
        {
            a.SetOrigin(body.Object, attach);
            return;
        }
        inner.SetDrawingOrigin(body, attach);
    }

    /// <inheritdoc/>
    public uint LeaveTerrain(MissileBody body, int number) => inner.LeaveTerrain(body, number);

    /// <inheritdoc/>
    // orig: GraphObj_AttachObject_ (graphobj.c); C# (ModelAttachments.Hang) when the object has its model's attach points
    public void Attach(WorldObject to, int part, WorldObject obj)
    {
        if (to.Attachments is { } a)
        {
            a.Hang(to, part, obj);
            return;
        }
        inner.Attach(to, part, obj);
    }

    /// <inheritdoc/>
    public void LieInWorld(int number) => inner.LieInWorld(number);

    /// <inheritdoc/>
    public int DeadDownSequence(int mon, int sequence) => inner.DeadDownSequence(mon, sequence);

    /// <inheritdoc/>
    // orig: ATQAnimEvent_ (atqlist.c); C# (AttackQueue.AddDeed)
    public void QueueEvent(int mon, int sequence, int target, int deed, int argument) => fight.Queue.AddDeed(mon, sequence, target, deed, argument);

    /// <inheritdoc/>
    // orig: ExecMissile_ (combat.c); C# (BlowLanding.LandMissile)
    public int LandMissile(int shooter, int target, int end, in BlowLanding.MissileHit hit) => fight.Landing.LandMissile(shooter, target, end, hit);

    /// <inheritdoc/>
    public void ShowMessage() => inner.ShowMessage();

    /// <inheritdoc/>
    // orig: OpReturnItem_ (combat.c); C# (ItemDeeds.ReturnItem), given the item deeds
    public void ReturnItem(int mon, uint tag)
    {
        if (itemDeeds is not null)
        {
            itemDeeds.ReturnItem(mon, (int)tag);
            return;
        }
        inner.ReturnItem(mon, tag);
    }

    /// <inheritdoc/>
    public IItemSpellIndex ItemSpells => spells;

    /// <inheritdoc/>
    // orig: SpellCollide_ (combat.c) called by ExecMissileBomb_; C# (FightDeeds.SpellHitsAt) where the spells' effects are built
    public void SpellBursts(int spell, int caster, int target, in Vec3 place) => (bombSpell ?? ((s, c, t, p) => inner.SpellBursts(s, c, t, p)))(spell, caster, target, place);

    /// <inheritdoc/>
    public void Explode(int effect, Vec3 at) => inner.Explode(effect, at);

    /// <inheritdoc/>
    public void ExplosionTold(int effect, Vec3 at, int owner, int target, int spell) => inner.ExplosionTold(effect, at, owner, target, spell);

    /// <inheritdoc/>
    public void ItemCreatedTold(int number) => inner.ItemCreatedTold(number);

    /// <inheritdoc/>
    public void MissileTold(int number, bool on) => inner.MissileTold(number, on);

    /// <inheritdoc/>
    public void MissileMovedTold(int number) => inner.MissileMovedTold(number);

    /// <inheritdoc/>
    public void MissileOriginTold(int number, int attach) => inner.MissileOriginTold(number, attach);

    /// <inheritdoc/>
    public void MissileAttachedTold(int number, int mon, int part) => inner.MissileAttachedTold(number, mon, part);

    /// <inheritdoc/>
    public void ObjectDeletedTold(int number) => inner.ObjectDeletedTold(number);
}
