namespace WW.HostApi;

/// <summary>
/// The 3D scene for one frame: everything a host needs to draw the world, and no game types. The two arrays are owned by the
/// runner and valid until the next <c>Advance</c>; they are a pointer and a count so that the struct stays blittable and mirrors
/// a C struct.
/// </summary>
/// <remarks>Objects, placements and moved BSP models are each a pointer and a count.</remarks>
// new: replaces the draw half of D6ProcessSpoke_ reading the globals of the original
public readonly unsafe struct SceneFrame(
    uint timeMs, int spoke, int interiorBspId, SceneCamera camera, SceneAtmosphere atmosphere,
    SceneObject* objects, int objectCount, SceneBspPlacement* placements, int placementCount, SceneBspModel* models = null, int modelCount = 0)
{
    /// <summary>Simulation time of the frame in milliseconds.</summary>
    public uint TimeMs { get; } = timeMs;

    /// <summary>Number of the world segment (terrain) the game is in.</summary>
    public int Spoke { get; } = spoke;

    /// <summary>Id of the BSP model the camera is inside, -1 when outdoors.</summary>
    public int InteriorBspId { get; } = interiorBspId;

    /// <summary>The viewer.</summary>
    public SceneCamera Camera { get; init; } = camera;

    /// <summary>Sky, fog and time of day.</summary>
    public SceneAtmosphere Atmosphere { get; } = atmosphere;

    /// <summary>First of <see cref="ObjectCount"/> objects.</summary>
    public SceneObject* Objects { get; } = objects;

    /// <summary>Number of objects.</summary>
    public int ObjectCount { get; } = objectCount;

    /// <summary>First of <see cref="PlacementCount"/> BSP placements.</summary>
    public SceneBspPlacement* Placements { get; } = placements;

    /// <summary>Number of BSP placements.</summary>
    public int PlacementCount { get; } = placementCount;

    /// <summary>First of <see cref="ModelCount"/> moved BSP models (doors, lifts); null when none moved.</summary>
    public SceneBspModel* Models { get; } = models;

    /// <summary>Number of moved BSP models.</summary>
    public int ModelCount { get; } = modelCount;

    /// <summary>The moved BSP models as a span (valid until the next frame is produced).</summary>
    public ReadOnlySpan<SceneBspModel> ModelSpan => Models == null ? default : new ReadOnlySpan<SceneBspModel>(Models, ModelCount);

    /// <summary>Nearby doors and lifts with a known means of passage.</summary>
    public ScenePassage* Passages { get; init; }

    /// <summary>Number of entries in the passage list.</summary>
    public int PassageCount { get; init; }

    /// <summary>Passages in the displayed frame. Valid until the next update.</summary>
    public ReadOnlySpan<ScenePassage> PassageSpan => new(Passages, PassageCount);

    /// <summary>The objects as a span (valid until the next frame is produced).</summary>
    public ReadOnlySpan<SceneObject> ObjectSpan => Objects == null ? default : new ReadOnlySpan<SceneObject>(Objects, ObjectCount);

    /// <summary>The BSP placements as a span (valid until the next frame is produced).</summary>
    public ReadOnlySpan<SceneBspPlacement> PlacementSpan => Placements == null ? default : new ReadOnlySpan<SceneBspPlacement>(Placements, PlacementCount);

    /// <summary>
    /// First of <see cref="FarObjectCount"/> objects past the game's own draw range (trees, props, creatures further away), for a host that sees further than the original:
    /// presentation only, not part of the frame the game's rules or hash know. Null when the game gives none.
    /// </summary>
    public SceneObject* FarObjects { get; init; }

    /// <summary>Number of far objects.</summary>
    public int FarObjectCount { get; init; }

    /// <summary>First of <see cref="SpriteCount"/> camera-facing sprites (spell effects' glows, bubbles, explosions); null when none.</summary>
    public SceneSprite* Sprites { get; init; }

    /// <summary>Number of sprites.</summary>
    public int SpriteCount { get; init; }

    /// <summary>The sprites as a span (valid until the next frame is produced).</summary>
    public ReadOnlySpan<SceneSprite> SpriteSpan => Sprites == null ? default : new ReadOnlySpan<SceneSprite>(Sprites, SpriteCount);

    /// <summary>First of <see cref="BitmapCount"/> changing pictures the sprites name (<see cref="SceneSprite.Bitmap"/>: the plasmas'); null when none.</summary>
    public SceneBitmap* Bitmaps { get; init; }

    /// <summary>Number of changing pictures.</summary>
    public int BitmapCount { get; init; }

    /// <summary>The changing pictures as a span (valid until the next frame is produced).</summary>
    public ReadOnlySpan<SceneBitmap> BitmapSpan => Bitmaps == null ? default : new ReadOnlySpan<SceneBitmap>(Bitmaps, BitmapCount);

    /// <summary>First of <see cref="LightCount"/> lights the spell effects cast this frame; null when none.</summary>
    public SceneLight* Lights { get; init; }

    /// <summary>Number of lights.</summary>
    public int LightCount { get; init; }

    /// <summary>The lights as a span (valid until the next frame is produced).</summary>
    public ReadOnlySpan<SceneLight> LightSpan => Lights == null ? default : new ReadOnlySpan<SceneLight>(Lights, LightCount);

    /// <summary>First of <see cref="ShadowCount"/> shadows under the drawn objects (<see cref="SceneShadow"/>); null when none.</summary>
    public SceneShadow* Shadows { get; init; }

    /// <summary>Number of shadows.</summary>
    public int ShadowCount { get; init; }

    /// <summary>First of <see cref="ShadowVertexCount"/> corners of the shadows' polygons.</summary>
    public SceneShadowVertex* ShadowVertices { get; init; }

    /// <summary>Number of shadow corners.</summary>
    public int ShadowVertexCount { get; init; }

    /// <summary>The shadows as a span (valid until the next frame is produced).</summary>
    public ReadOnlySpan<SceneShadow> ShadowSpan => Shadows == null ? default : new ReadOnlySpan<SceneShadow>(Shadows, ShadowCount);

    /// <summary>The shadows' corners as a span (valid until the next frame is produced).</summary>
    public ReadOnlySpan<SceneShadowVertex> ShadowVertexSpan => ShadowVertices == null ? default : new ReadOnlySpan<SceneShadowVertex>(ShadowVertices, ShadowVertexCount);

    /// <summary>The far objects as a span (valid until the next frame is produced).</summary>
    public ReadOnlySpan<SceneObject> FarObjectSpan => FarObjects == null ? default : new ReadOnlySpan<SceneObject>(FarObjects, FarObjectCount);

    /// <summary>
    /// How many party members there are: an object whose id is below this number is one (presentation only, not in the hash). The game hides their bodies in its
    /// first-person view; a host's other cameras may show them.
    /// </summary>
    public int PartyCount { get; init; }

    /// <summary>The level's outdoor water (static for the level; empty where the game gives none).</summary>
    public SceneWater Water { get; init; }
}
