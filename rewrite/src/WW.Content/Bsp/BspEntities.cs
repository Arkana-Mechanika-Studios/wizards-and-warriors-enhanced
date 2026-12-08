using System.Numerics;

namespace WW.Content.Bsp;

/// <summary>One block of the entity text with its key/value pairs.</summary>
// orig: SetRuntimeEntities_ (bspfile.c) parses the entity text with COM_Parse_
public sealed record BspEntity(string ClassName, IReadOnlyDictionary<string, string> Properties);

/// <summary>A point light (<c>light</c> entity, d6type 3); duplicates the .lgt file.</summary>
// orig: SetRuntimeEntities_ (bspfile.c) light entities
public sealed record BspLightEntity(Vector3 Origin, int Light, int EntityId);

/// <summary>How a door moves.</summary>
// orig: SetRuntimeEntities_ (bspfile.c) d6type of func_door
public enum BspDoorKind
{
    /// <summary>Slides along an axis by MaxMove.</summary>
    Slide = 1,
    /// <summary>Rotates around the axis.</summary>
    Rotate = 2,
}

/// <summary>A <c>func_door</c> entity bound to a sub-model.</summary>
// orig: SetRuntimeEntities_ (bspfile.c) func_door entities
public sealed record BspDoorEntity(
    int ModelIndex,
    BspDoorKind Kind,
    int Axis,
    float MaxMove,
    int RotX,
    int RotY,
    int RotZ,
    int Flags,
    int EntityId,
    string? Name);
