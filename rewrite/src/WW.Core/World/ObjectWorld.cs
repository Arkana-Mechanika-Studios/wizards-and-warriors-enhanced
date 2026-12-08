using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.World;

/// <summary>
/// The objects as the movement rules find them: by place through the <see cref="Grid"/>, and by the number a hit names. A hit word carries a creature's slot
/// or a terrain object's number in its low 16 bits; the push code turns it back into an object here.
/// </summary>
// new: replaces the tables gMonster[slot].gobj, gTerrObj, gPartyN, gPartyI and g_latchptr as
// the push code reads them; tests: WorldMoveOracleTests
public sealed class ObjectWorld
{
    /// <summary>The animated textures of creature objects in this level.</summary>
    public MonsterTextures MonsterTextures { get; } = new();

    /// <summary>Where the objects are.</summary>
    public ObjectGrid Grid { get; } = new();

    /// <summary>A creature's object by its slot: <c>gMonster[slot].gobj</c>.</summary>
    public Dictionary<int, WorldObject> CreatureObjects { get; } = [];

    /// <summary>A terrain object by its number: <c>gTerrObj[number]</c>.</summary>
    public Dictionary<int, WorldObject> TerrainObjects { get; } = [];

    /// <summary>The party's creature slots in order: <c>gPartyI[0 .. gPartyN)</c>.</summary>
    public List<int> Party { get; } = [];

    /// <summary><c>g_latchptr</c>: the object a party member holds on to, which weighs 1 when pushed (meaning UNCERTAIN).</summary>
    public WorldObject? Latched { get; set; }

    /// <summary>The object a hit word names, as objpush_r_ resolves it: a creature's, or the terrain object of that number whatever the word's kind.</summary>
    // orig: objpush_r_ (pushy.c); its lookup, as the original behaves
    public WorldObject? HitObject(int hit) =>
        (ObjectRef.Of(hit).IsCreature ? CreatureObjects : TerrainObjects).GetValueOrDefault(ObjectRef.Of(hit).Index);

    /// <summary>An object's mass: a monster's template's, the sum of its group's living party members' for a party member, a prop's (1 when it is latched).</summary>
    // orig: object_weight_ (pushy.c); checked against the original; tests: WorldMoveOracleTests
    public float WeightOf(WorldObject o)
    {
        if (new ObjectRef(o.ObjectTag).IsCreature)
        {
            var c = o.Creature!;
            if (new ObjectRef(o.ObjectTag).Index >= CreatureTable.PartySlots)
            {
                return c.TemplateMass;
            }
            var sum = 0f;
            foreach (var member in Party)
            {
                var m = CreatureObjects[member].Creature!;
                if (m.InUse != 0 && m.DeathState == 0 && m.Group == c.Group)
                {
                    sum = (float)((double)m.MemberMass + sum);
                }
            }
            return sum;
        }
        if (new ObjectRef(o.ObjectTag).IsProp)
        {
            return o == Latched ? 1f : o.PropMass;
        }
        return 0f;
    }

}
