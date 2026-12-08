using System.Globalization;

namespace WW.Recording.Marks;

/// <summary>
/// What is under one point of the picture, as the renderer's pick and the game's records give it: what kind of thing it is, which model or building and the
/// original file it comes from, its record, where it stands and how it is lit; or, over the interface, the element and the picture file the skin draws it with.
/// </summary>
/// <param name="Kind">What it is: nothing (the sky or the ground), creature, item, prop, building, entity (a door or lever of a building), effect, interface.</param>
/// <param name="Pick">The renderer's pick code (<c>ScenePick</c>), -1 for nothing.</param>
/// <param name="Tag">The game's object tag of the pick (hex), empty for none.</param>
/// <param name="Name">The model's or building's name as the scene gives it.</param>
/// <param name="File">The original file it comes from (the model file, the building file, the interface picture).</param>
/// <param name="Costume">The overlays a dressed model carries (their numbers), empty for none.</param>
/// <param name="Record">The game's record of it: a creature's slot, level and hit points, an item's or prop's slot, a building's model, an entity's id.</param>
/// <param name="Place">Where it stands: its world position and tile, or the building's origin.</param>
/// <param name="Light">How it is lit (the object's light level and point light).</param>
/// <param name="Interface">The interface element under the point (command, argument, kind, box, files), empty for none.</param>
// new: not in the original; what a glitch mark and the inspect overlay say about a point
public sealed record PointFacts(string Kind, int Pick, string Tag, string Name, string File, string Costume, string Record, string Place, string Light, string Interface)
{
    /// <summary>Nothing under the point.</summary>
    public static PointFacts Nothing { get; } = new("nothing (sky or ground)", -1, "", "", "", "", "", "", "", "");

    /// <summary>The facts as short lines of text (the inspect overlay's box, a mark's list); only what is known.</summary>
    public IReadOnlyList<string> Lines()
    {
        var lines = new List<string>();
        if (Interface.Length > 0)
        {
            // the element's parts are kept in one string, "; " between them: the first names it, the rest are lines of their own
            var parts = Interface.Split("; ");
            lines.Add("interface: " + parts[0]);
            lines.AddRange(parts.Skip(1).Select(p => "  " + p));
        }
        if (Interface.Length == 0)
        {
            lines.Add(Kind + (Name.Length > 0 ? ": " + Name : ""));
        }
        Add(lines, "file", File);
        Add(lines, "costume", Costume);
        Add(lines, "record", Record);
        Add(lines, "at", Place);
        Add(lines, "light", Light);
        if (Pick >= 0 || Tag.Length > 0)
        {
            lines.Add("pick " + Pick.ToString("X8", CultureInfo.InvariantCulture) + (Tag.Length > 0 ? ", tag " + Tag : ""));
        }
        return lines;
    }

    private static void Add(List<string> lines, string label, string value)
    {
        if (value.Length > 0)
        {
            lines.Add(label + ": " + value);
        }
    }
}
