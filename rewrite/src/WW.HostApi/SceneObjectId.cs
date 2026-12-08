namespace WW.HostApi;

/// <summary>
/// Opaque identity of a drawn object: the same object has the same id in every frame of a run, two live objects never share one, and
/// hosts only compare ids (to find a parent, or to remember per-object state). The number carries no meaning.
/// </summary>
/// <param name="Value">The opaque number; -1 is <see cref="None"/>.</param>
// new: the original has no such id; it tells objects apart by slot and tag, which the runner hides
public readonly record struct SceneObjectId(int Value)
{
    /// <summary>No object (the parent of a free object).</summary>
    public static SceneObjectId None => new(-1);

    /// <summary>True for <see cref="None"/>.</summary>
    public bool IsNone => Value < 0;
}
