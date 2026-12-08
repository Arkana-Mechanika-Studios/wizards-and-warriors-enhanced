namespace WW.HostApi;

/// <summary>What sort of thing a drawn object is.</summary>
// new: decoded from the kind byte of the object tag and the table an object comes from (rewrite/semantics/graphobj.flags.csv)
public enum SceneObjectKind : byte
{
    /// <summary>A creature, party member or NPC.</summary>
    Creature = 0,

    /// <summary>A prop (crate, barrel, fixture, tree).</summary>
    Prop = 1,

    /// <summary>An item lying in the world, or an item carried as a model on a creature or ship wheel.</summary>
    Item = 2,

    /// <summary>The model of an effect (missile, spell).</summary>
    Effect = 3,

    /// <summary>Anything the tap could not classify.</summary>
    Other = 4,
}
