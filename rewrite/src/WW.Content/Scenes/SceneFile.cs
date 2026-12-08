namespace WW.Content.Scenes;

/// <summary>One BSP model of the world table of a scene frame: its name and where the game placed it.</summary>
/// <param name="Name">File name without folder and extension.</param>
/// <param name="Origin">World origin x, y, z.</param>
/// <param name="Box">World box minx, minz, maxx, maxz.</param>
// orig: Terrain_BSPLoad_ (terrain.c) fills the BSPFILE fields the tap copies
public sealed record SceneFileBsp(string Name, float[] Origin, float[] Box);

/// <summary>What sort of object a scene file record is (decoded from the tag byte and the id range by the reader).</summary>
// orig: Model_Draw_ (model.c) draws the object; the kind comes from the kind byte of GRAPHOBJ.object_tag (rewrite/semantics/graphobj.flags.csv)
public enum SceneFileObjectKind
{
    /// <summary>Tag 0x20: a creature or party member.</summary>
    Creature,

    /// <summary>Tag 0x08: a prop.</summary>
    Prop,

    /// <summary>Tag 0x40, 0x10 or 0x04: an item (lying, on a creature, on a ship wheel).</summary>
    Item,

    /// <summary>Id in the effect range: the model of an effect.</summary>
    Effect,

    /// <summary>Not recognised.</summary>
    Other,
}

/// <summary>
/// One drawable object of a scene frame (a GRAPHOBJ of the original at the start of the frame), decoded. The tap's packed fields
/// (object tag, translucency byte, id scheme) are decoded here; flag and physics bytes, leaf and BSP index are read and dropped
/// (meaning not established, or not used by any host).
/// </summary>
/// <param name="Key">The tap's object id (monster slot, 0x10000 + effect slot, 0x20000 + terrain object slot, + 0x100000 * (attach slot + 1) when attached). Only equality means anything outside the reader.</param>
/// <param name="Kind">Decoded kind.</param>
/// <param name="ModelId">Index into <see cref="SceneFile.ModelNames"/>.</param>
/// <param name="Position">x, y, z in world units.</param>
/// <param name="Matrix">Row-major 3 x 3 orientation.</param>
/// <param name="Frame">Absolute animation frame.</param>
/// <param name="Translucency">Translucency level 0..8 (bits 4..7 of GRAPHOBJ +117).</param>
/// <param name="Visible">GRAPHOBJ +125 is non-zero.</param>
/// <param name="Light">GRAPHOBJ +152.</param>
/// <param name="PointLight">GRAPHOBJ +153.</param>
/// <param name="ParentKey">Key of the object this one is attached to, -1 none.</param>
/// <param name="AttachPoint">Attach slot of the parent model, -1 none.</param>
/// <param name="FullyLit">Bit 2 of GRAPHOBJ +117 (FULLBRIGHT): drawn at the brightest light row.</param>
// orig: SetMonsterGraphObject_ (monster.c) keeps the GRAPHOBJ (172 bytes, rewrite/semantics/graphobj.csv) these fields come from
public sealed record SceneFileObject(
    int Key, SceneFileObjectKind Kind, int ModelId, float[] Position, float[] Matrix, int Frame, int Translucency,
    bool Visible, sbyte Light, sbyte PointLight, int ParentKey, int AttachPoint, bool FullyLit = false);

/// <summary>One frame of a scene file.</summary>
/// <param name="Number">Frame number of the tap (1-based).</param>
/// <param name="TimeMs">Game time relative to the first world frame.</param>
/// <param name="Spoke">World segment number.</param>
/// <param name="BspLevel">Index (into <paramref name="World"/>) of the BSP model the camera is in, -1 outdoors.</param>
/// <param name="Fade">gFadeColor, unpacked (it is 0x00RRGGBB). The tap also writes gBspSkyColor, which is 0 in every recorded frame and is dropped.</param>
/// <param name="FadePercent">gSkyColorPerc.</param>
/// <param name="Clock">gWorldClock.</param>
/// <param name="CameraPosition">Eye x, y, z.</param>
/// <param name="ViewMatrix">CAMERA.matrix, 9 floats.</param>
/// <param name="Zoom">CAMERA.zoom.</param>
/// <param name="World">The BSP models loaded at this frame, in the original list order.</param>
/// <param name="Objects">The objects.</param>
// orig: D6ProcessSpoke_ (d6spoke.c) draw half; the project's study files
public sealed record SceneFileFrame(
    uint Number, uint TimeMs, int Spoke, int BspLevel, (byte R, byte G, byte B) Fade, int FadePercent, int Clock,
    float[] CameraPosition, float[] ViewMatrix, float Zoom,
    IReadOnlyList<SceneFileBsp> World, IReadOnlyList<SceneFileObject> Objects);

/// <summary>A scene file written by the scene tap of the port: the draw data of the original, frame by frame.</summary>
/// <param name="ModelNames">Model file names as the original keeps them (<c>models/monster/SKELETON.MDL</c>), by model id.</param>
/// <param name="Frames">The frames in recorded order.</param>
// new: no original counterpart; the format is described in the project's design notes
public sealed record SceneFile(IReadOnlyList<string> ModelNames, IReadOnlyList<SceneFileFrame> Frames);
