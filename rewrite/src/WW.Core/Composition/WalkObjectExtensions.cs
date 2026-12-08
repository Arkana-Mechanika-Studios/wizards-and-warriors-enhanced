using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>
/// The objects bound to a terrain object (<c>gTerrObjExt</c>): a box carries its treasure (each item with its offset from the box), a trapped box its monster
/// (140 above the box). When a pushed prop is one of these, what it carries moves with it; the creature follows its box until it is gone.
/// </summary>
// orig: ProcMsgADDOEXT_, ProcMsgDELOEXT_ (network.c)
// orig: ObjExt_Create_, FindObjExtItem_, UpdateChestMonster_ (objext.c)
// orig: UpdateExtObjects_, CheckPushyExtObjects_ (objext.c); single play: each message applied at once
// C: the original's extension is one union of a carrier's items and a chest monster's number and offset; a box that has both kinds is not modelled apart from the kind it got first
public sealed class WalkObjectExtensions(WalkItemObjects objects, CreatureTable table, ObjectWorld world)
{
    /// <summary>The extension kinds a message adds: a carrier's, a chest monster's.</summary>
    public const int CarrierKind = 0, ChestMonsterKind = 3;

    private const int MostItems = 10;
    private const float ChestMonsterLift = 140.0f;

    // new: one terrain object's extension record (OBJEXT)
    private sealed class Extension(int type)
    {
        public int Type { get; } = type;
        public int[] Items { get; } = new int[MostItems];
        public Vec3[] Offsets { get; } = new Vec3[MostItems];
        public int Monster;
        public Vec3 MonsterOffset;
    }

    private readonly Dictionary<int, Extension> _by = [];

    /// <summary>Puts a creature's object where its record says (<c>SetMonsterGraphObject_</c>); set by the world.</summary>
    public Action<int>? SyncCreature { get; set; }

    /// <summary>What is bound now: the box, the bound object (an item's slot or a creature's), the kind.</summary>
    public IEnumerable<(int Box, int Other, int Kind)> Entries =>
        _by.SelectMany(e => e.Value.Type == ChestMonsterKind ? [(e.Key, e.Value.Monster, ChestMonsterKind)]
            : e.Value.Items.Where(i => i > 0).Select(i => (e.Key, i, e.Value.Type)));

    /// <summary>An object is bound to a box: a carrier keeps the item and its offset (the box's place less the item's) in its first free place of ten; a chest monster is kept with its offset.</summary>
    // orig: ProcMsgADDOEXT_ (network.c); the debug line of an eleventh item is dropped
    public void Add(int box, int other, int kind)
    {
        if (!_by.TryGetValue(box, out var ext))
        {
            _by[box] = ext = new Extension(kind);
        }
        if (kind == CarrierKind)
        {
            var free = Array.FindIndex(ext.Items, i => i <= 0);
            if (free >= 0 && objects.Objects[box] is { } owner && objects.Objects[other] is { } item)
            {
                ext.Items[free] = other;
                ext.Offsets[free] = Difference(owner.Place, item.Place);
            }
        }
        else if (kind == ChestMonsterKind)
        {
            ext.Monster = other;
            ext.MonsterOffset = new Vec3(0f, ChestMonsterLift, 0f);
        }
    }

    /// <summary>An item taken from the world is let go from the box that carries it; a box left with nothing loses its lid (polygon group 1) and its extension.</summary>
    // orig: FindObjExtItem_ (objext.c); ProcMsgDELOEXT_ (network.c)
    // the carrier is found by its items; a box with none left hides group 1 and is freed
    public void Remove(int item)
    {
        foreach (var (box, ext) in _by.Where(e => e.Value.Type == CarrierKind && e.Value.Items.Contains(item)).ToList())
        {
            for (var k = 0; k < MostItems; k++)
            {
                if (ext.Items[k] == item)
                {
                    ext.Items[k] = 0;
                }
            }
            if (!ext.Items.Any(i => i > 0))
            {
                objects.Body(box)?.SetPolygonGroup(1, 0);
                _by.Remove(box);
            }
            return;
        }
    }

    /// <summary>The pushed props that carry something move it along.</summary>
    // orig: CheckPushyExtObjects_ (objext.c): each object of the list with the prop bit whose slot has an extension
    public void Pushed(IEnumerable<WorldObject> pushList)
    {
        foreach (var o in pushList.ToList())
        {
            var tag = new ObjectRef(o.ObjectTag);
            if (tag.IsProp && _by.ContainsKey(tag.Index))
            {
                Update(tag.Index);
            }
        }
    }

    /// <summary>The chest monster bound to a box follows it.</summary>
    // orig: UpdateChestMonster_ (objext.c); OpenTheBox_ asks it once the monster is bound
    public void Follow(int box)
    {
        if (_by.TryGetValue(box, out var ext) && ext.Type == ChestMonsterKind)
        {
            FollowBox(box, ext);
        }
    }

    // orig: UpdateExtObjects_ (objext.c)
    private void Update(int box)
    {
        var ext = _by[box];
        if (ext.Type == ChestMonsterKind)
        {
            FollowBox(box, ext);
        }
        else if (ext.Type == CarrierKind && objects.Objects[box] is { } owner)
        {
            for (var k = 0; k < MostItems; k++)
            {
                if (ext.Items[k] != 0 && objects.Objects[ext.Items[k]] is { } item)
                {
                    objects.Settle(ext.Items[k], Difference(owner.Place, ext.Offsets[k]), item.Turn);
                }
            }
        }
    }

    // orig: UpdateChestMonster_ (objext.c)
    // a creature no longer in use frees the extension; one still in play is put at the box's place plus its offset, at the box's angles
    private void FollowBox(int box, Extension ext)
    {
        var c = table[ext.Monster];
        if (c.InUse == 0)
        {
            _by.Remove(box);
        }
        else if ((c.AiFlags & CreatureFlags.Gone) == 0 && objects.Objects[box] is { } owner && world.CreatureObjects.TryGetValue(ext.Monster, out var body))
        {
            world.Grid.Remove(body, c.Position);
            c.Position = new Vec3(owner.Place.X + ext.MonsterOffset.X, owner.Place.Y + ext.MonsterOffset.Y, owner.Place.Z + ext.MonsterOffset.Z);
            c.Angles = owner.Turn;
            world.Grid.Add(body, c.Position);
            body.SetCollisionBase(c.Position);
            SyncCreature?.Invoke(ext.Monster);
        }
    }

    // orig: Vec3_SubVec3Copy_ (vector.c); the first less the second, as single floats
    private static Vec3 Difference(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
}
