namespace WW.Core.Physics;

// The graphic object's marks that only the game's rules set: switch KD-1
// new: not in the original
public sealed partial class WorldObject
{
    /// <summary>A dropped item (a member's or a creature's loot) that goes out of an object's top by its nearest side, so it falls beside it (switch KD-1, Fixed).</summary>
    // new: not in the original; set by WorldItems.Drop under the game's rules
    public bool SlidesOffTops { get; set; }
}
