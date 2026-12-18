namespace WW.HostApi;

/// <summary>
/// One drawable object, copied from the GRAPHOBJ of the original each frame (monsters, party members, props, items, effects). The host
/// draws the model at the frame it is told; it never advances animation itself. Only fields a host draws with are here: what the
/// original packs into tags and flag bytes is decoded by the runner, and bits whose meaning is not established are not passed on.
/// </summary>
/// <param name="Id">Opaque identity, stable across frames.</param>
/// <param name="Kind">What the object is.</param>
/// <param name="ModelId">Model id, resolved to a .mdl name by the runner assets.</param>
/// <param name="Position">Origin of the model in world units.</param>
/// <param name="Orientation">Rotation of the model (row vectors).</param>
/// <param name="Frame">Animation frame, absolute in the model frame table (told, never advanced by the host).</param>
/// <param name="Translucency">Translucency level, 0 = opaque up to 8 (GRAPHOBJ translucency bits 4..7).</param>
/// <param name="Visible">False = draws nothing.</param>
/// <param name="Light">Light level 0..31 of the leaf or tile the object stands in; a negative light is a fixed level of its own (minus the light), as the original
/// gives the trees it draws with their tile.</param>
/// <param name="PointLight">Extra light level from nearby light sources.</param>
/// <param name="Parent">The object this one hangs on (weapon, helmet, rider), <see cref="SceneObjectId.None"/> for a free object.</param>
/// <param name="AttachPoint">Slot of the parent model's attachment table this object sits at, -1 for a free object.</param>
/// <param name="TexturePhases">Where each of the model's animated textures stands in its set's frames, 16 bits each (the first in the lowest); 0 for a model without any.</param>
/// <param name="HiddenGroups">The polygon groups not drawn, a bit each (group 0 the lowest): the groups the object's table does not show; 0 draws every group.</param>
/// <param name="Fit">How a hung object sits at its point when not at the point itself (a helmet on a head: <see cref="SceneFit"/>); none for the rest.</param>
/// <param name="FullyLit">Drawn at the brightest light row whatever its light (GRAPHOBJ +117 bit 2, FULLBRIGHT: the props whose record says so, such as the
/// sconces, candles, glowstones and fires).</param>
// new: replaces the GRAPHOBJ fields Model_Draw_ reads (rewrite/semantics/graphobj.csv)
public readonly record struct SceneObject(
    SceneObjectId Id, SceneObjectKind Kind, int ModelId, SceneVec3 Position, SceneMatrix Orientation, int Frame, int Translucency,
    bool Visible, sbyte Light, sbyte PointLight, SceneObjectId Parent, int AttachPoint, ulong TexturePhases = 0, uint HiddenGroups = 0, SceneFit Fit = default,
    bool FullyLit = false)
{
    /// <summary>The approach offered to this seat in Fight mode. The game checks again before acting.</summary>
    public SceneInteraction Interaction { get; init; }

    /// <summary>Half the prop's collision width plus the local member's half width.</summary>
    public float PropClearance { get; init; }

    /// <summary>Height of the prop's collision box above its base.</summary>
    public float PropHeight { get; init; }

    /// <summary>Foliage placed by the terrain, including distant crowns.</summary>
    public bool IsTree { get; init; }
}
