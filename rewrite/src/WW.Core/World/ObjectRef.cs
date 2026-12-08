namespace WW.Core.World;

/// <summary>
/// An object's tag as the original passes it (a hit word, a target id, an order's target, a graph object's tag): a kind bit in the high byte and the
/// slot in the low word. A creature is <c>0x20000000 | slot</c>, a terrain item <c>0x40000000 | slot</c>, a prop <c>0x08000000 | slot</c>. The pointer's
/// target word also uses <see cref="ShipPartTag"/>, <see cref="HeldItemBit"/> and <see cref="EntityTag"/>. Other words that hold the same values
/// (the AI flags' <see cref="Creatures.CreatureFlags.Untargetable"/>, for one) are other facts and keep their own names.
/// </summary>
// orig: DrawTargetName_ (d6spoke.c); gTargetId's kind bits in its byte 3 and the slot in its low word
public readonly record struct ObjectRef(uint Value)
{
    /// <summary>The kind bit of a creature or party member.</summary>
    public const uint CreatureTag = 0x20000000;
    /// <summary>The kind bit of an item lying in the world.</summary>
    public const uint ItemTag = 0x40000000;
    /// <summary>The kind bit of a prop.</summary>
    public const uint PropTag = 0x08000000;
    /// <summary>The kind bit of a warship's part (the pointer's target word).</summary>
    public const uint ShipPartTag = 0x04000000;
    /// <summary>With <see cref="ItemTag"/>, the item is held or trapped (the pointer's target word and the party's orders).</summary>
    public const uint HeldItemBit = 0x02000000;
    /// <summary>The kind bit of a BSP entity (a door, a lever; the pointer's target word).</summary>
    public const uint EntityTag = 0x80000000;
    /// <summary>The slot's bits.</summary>
    public const uint IndexMask = 0xFFFF;

    /// <summary>The tag of a creature's slot.</summary>
    public static ObjectRef Creature(int slot) => new(CreatureTag | (uint)slot);

    /// <summary>The tag of a terrain item's slot.</summary>
    public static ObjectRef Item(int slot) => new(ItemTag | (uint)slot);

    /// <summary>The tag of a prop's slot.</summary>
    public static ObjectRef Prop(int slot) => new(PropTag | (uint)slot);

    /// <summary>A tag the original keeps in a signed word.</summary>
    public static ObjectRef Of(int word) => new((uint)word);

    /// <summary>It names a creature or party member.</summary>
    public bool IsCreature => (Value & CreatureTag) != 0;

    /// <summary>It names an item lying in the world.</summary>
    public bool IsItem => (Value & ItemTag) != 0;

    /// <summary>It names a prop.</summary>
    public bool IsProp => (Value & PropTag) != 0;

    /// <summary>The slot (the low word).</summary>
    public int Index => (int)(Value & IndexMask);

    /// <summary>The tag as the signed word the original keeps.</summary>
    public int Word => unchecked((int)Value);
}
