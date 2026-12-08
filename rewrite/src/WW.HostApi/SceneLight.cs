namespace WW.HostApi;

/// <summary>
/// A light a spell effect casts this frame: a place and how far it reaches. The original adds each to the lists of the world it shines on, with its own reach by list:
/// <see cref="ObjectRadius"/> on the objects, <see cref="WorldRadius"/> on the terrain. Presentation only: not part of the frame the game's rules know.
/// </summary>
/// <param name="Position">Where the light is, in world units.</param>
/// <param name="ObjectRadius">How far it lights objects (models).</param>
/// <param name="WorldRadius">How far it lights the terrain.</param>
/// <param name="Intensity">Its strength.</param>
// orig: SpellEff_AddDynamicLight_ (spelleff.c); its arguments to ptl_add_objlight_ (4096.0, 5.0) and terlight_add_ (2048.0, 5.0)
// new: carries the effects' lights to a host with no game types
public readonly record struct SceneLight(SceneVec3 Position, float ObjectRadius, float WorldRadius, float Intensity);
