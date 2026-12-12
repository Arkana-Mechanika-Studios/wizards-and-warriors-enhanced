using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Missiles;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>The straight line from a place toward another against the level (sliding, hull 0): its flags; <paramref name="to"/> may be cut short.</summary>
// orig: CameraHit_ (collide.c); new: the shape the missile's seam calls it with
public delegate int LevelLine(Vec3 from, ref Vec3 to);

/// <summary>
/// The walk's answers to a missile's flight: the object lists and the registry are the walk's, the line against the level is the ported straight line,
/// an item object is made and laid in the world by <see cref="WalkItemObjects"/> and items part 2's <see cref="WorldItems"/>, and a thrown weapon comes back by
/// <see cref="ItemDeeds.ReturnItem"/>. The fight's own answers (the hit, the reaction, an item's spell) are <see cref="PortedMissileSeams"/>'. Every stand-in
/// is labelled.
/// </summary>
// new: the composition of IMissileSeams over the started world
public sealed class WalkMissileSeams(ObjectWorld world, TerrainRegistry registry, WalkLevel level, WalkItemObjects objects, LevelLine line,
    Func<WorldItems> worldItems, Func<ItemDeeds> deeds, Func<int, int> partyGroup, Action showMessage, IAnimationSets animations) : IMissileWorldSeams
{
    /// <inheritdoc/>
    /// <remarks>The object's model's attach points (the ported C#); false for an object without them.</remarks>
    // orig: GraphObj_ValidAttach_ (graphobj.c); C# (ModelAttachments.Has)
    public bool HasAttach(WorldObject obj, int part) => obj.Attachments?.Has(part) ?? false;

    /// <inheritdoc/>
    /// <remarks>The ported C#; only asked after <see cref="HasAttach"/>.</remarks>
    // orig: GraphObj_CalcAttachBase_ (graphobj.c); C# (ModelAttachments.PointOf)
    public Vec3 AttachPoint(WorldObject obj, int part) => obj.Attachments!.PointOf(obj, part);

    /// <inheritdoc/>
    public void Unlist(WorldObject obj) => world.Grid.Remove(obj, obj.Position);

    /// <inheritdoc/>
    public void List(WorldObject obj) => world.Grid.Add(obj, obj.Position);

    /// <inheritdoc/>
    public void TerrainFollows(WorldObject obj) => registry.Move(obj, obj.Position);

    /// <inheritdoc/>
    public int LevelHit(Vec3 from, ref Vec3 to) => line(from, ref to);

    /// <inheritdoc/>
    public ILevelAreas Areas => level;

    /// <inheritdoc/>
    /// <remarks>Never reached; the fight's missiles are given the walk's <see cref="ObjectCollider"/>, so <see cref="PortedMissileSeams"/> sweeps with the ported C#.</remarks>
    public int ObjectSweep(WorldObject obj, Vec3 from, ref Vec3 to, bool outside, int shooter, int target, int how) =>
        throw new InvalidOperationException("the fight's own (LevelObjectSweep)");

    /// <inheritdoc/>
    public int PartyGroup(int member) => partyGroup(member);

    /// <inheritdoc/>
    public MissileBody CreateItemObject(int kind, Vec3 at, Vec3 angles, out int number)
    {
        var made = objects.Create(kind, at, angles, true);
        number = made.Slot;
        return made.Missile!;
    }

    /// <inheritdoc/>
    /// <remarks>The ported C# over the item model's attach points; STAND-IN(-): a model without them: the origin stays where the object is.</remarks>
    // orig: GraphObj_SetOrigin_ (graphobj.c); C# (ModelAttachments.SetOrigin)
    public void SetDrawingOrigin(MissileBody body, int attach)
    {
        if (body.Object.Attachments is { } points && attach >= 0 && attach < points.Count)
        {
            points.SetOrigin(body.Object, attach);
        }
    }

    /// <inheritdoc/>
    /// <remarks>The object leaves the item tables and the grid (<see cref="WalkItemObjects.Remove"/>), then its leaf's and its tile's lists: an arrow left on
    /// its tile's list while it hung on a creature was filed there again when it fell off, and the list went round for ever (issue #3's hang).</remarks>
    // orig: Missile_Attach_ (missile.c); RemOList_, bsp_remove_object_, Tile_RemoveObject_
    // C: the leaf and the tile each only when both their words are not -1
    public uint LeaveTerrain(MissileBody body, int number)
    {
        var record = (uint)objects.Objects.Data[number];
        objects.Remove(number);
        registry.Remove(body.Object);
        return record;
    }

    /// <inheritdoc/>
    /// <remarks>The missile hangs on the point (the ported C#); the scene draws it there.</remarks>
    // orig: GraphObj_AttachObject_ (graphobj.c); C# (ModelAttachments.Hang)
    public void Attach(WorldObject to, int part, WorldObject obj) => to.Attachments?.Hang(to, part, obj);

    /// <inheritdoc/>
    // orig: AddWorldItemList_ (treasure.c); C# (WorldItems.AddToList)
    public void LieInWorld(int number) => worldItems().AddToList(number);

    /// <inheritdoc/>
    // orig: Anim_DeadDown_ (asets.c); C# (AnimationSets.DeadDownAnimation)
    public int DeadDownSequence(int mon, int sequence) => animations.DeadDownAnimation(mon, sequence);

    /// <inheritdoc/>
    // orig: CombatMessage_ (combat.c); the hit's last line is shown, as a blow's
    public void ShowMessage() => showMessage();

    /// <inheritdoc/>
    // orig: OpReturnItem_ (combat.c); C# (ItemDeeds.ReturnItem)
    public void ReturnItem(int mon, uint tag) => deeds().ReturnItem(mon, (int)tag);

    /// <inheritdoc/>
    /// <remarks>Not cast here: the fight's (<see cref="PortedMissileSeams"/>) casts it where the spells' effects are built.</remarks>
    public void SpellBursts(int spell, int caster, int target, in Vec3 place)
    {
    }

    /// <summary>The spells' effects the explosions start in (set by the walk once they are built).</summary>
    public WalkEffects? Effects { get; set; }

    /// <summary>The world's sounds, for the explosion's (set by the walk).</summary>
    public Sound.WorldSounds? Sounds { get; set; }

    /// <inheritdoc/>
    // orig: SpellEff_CreateExplosion_ (spelleff.c); C# (EffectMaking.Explosion)
    public void Explode(int effect, Vec3 at) => Effects?.Making.Explosion(effect, at);

    /// <inheritdoc/>
    /// <remarks>Single play: the effect is made here (<c>ProcMsgEFX_</c>), then its sound plays at the place.</remarks>
    // orig: NetMsg_EFX_ (network.c); C# (EffectMaking.Tell); ExecMissileBomb_ (combat.c) then NetMsg_SFX_Ex_(14, 4, -1, place)
    // C: the facing told is the missile's matrix: the fire clouds it makes (0x44, 0x45) do not read it
    public void ExplosionTold(int effect, Vec3 at, int owner, int target, int spell)
    {
        Effects?.Making.Tell(effect, at, default, at, owner, target, spell, 0);
        Sounds?.Point(ExplosionSound, at);
    }

    // orig: ExecMissileBomb_ (combat.c); the sound after its NetMsg_EFX_ calls
    private const int ExplosionSound = 0xE;

    /// <inheritdoc/>
    /// <remarks>Single play: no other player to tell.</remarks>
    public void ItemCreatedTold(int number)
    {
    }

    /// <inheritdoc/>
    /// <remarks>Single play: no other player to tell.</remarks>
    public void MissileTold(int number, bool on)
    {
    }

    /// <inheritdoc/>
    /// <remarks>Single play: no other player to tell.</remarks>
    public void MissileMovedTold(int number)
    {
    }

    /// <inheritdoc/>
    /// <remarks>Single play: no other player to tell.</remarks>
    public void MissileOriginTold(int number, int attach)
    {
    }

    /// <inheritdoc/>
    /// <remarks>Single play: no other player to tell.</remarks>
    public void MissileAttachedTold(int number, int mon, int part)
    {
    }

    /// <inheritdoc/>
    /// <remarks>Single play: the object is removed here, as the message's handler removes it on every machine.</remarks>
    // orig: NetMsg_DELTERROBJ_ (network.c); its single-player path
    public void ObjectDeletedTold(int number) => objects.Remove(number);
}
