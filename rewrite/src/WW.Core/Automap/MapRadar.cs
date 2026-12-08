using WW.Core.Composition;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Automap;

/// <summary>A radar's dot: a pixel of the map part's picture, red for a creature, white for a thing.</summary>
/// <param name="X">The picture's column.</param>
/// <param name="Y">The picture's row.</param>
/// <param name="Creature">A creature's (red), else a prop's or an item's (white).</param>
// orig: jhpMap_RecordObjects_ (jhpmap.c); its dots: the column in the low word, the row in the high word, the top bit red
public readonly record struct RadarDot(int X, int Y, bool Creature);

/// <summary>
/// The wizard eye's radar on the level's map: on while a member of the steered member's marching row has a spirit eye; the objects it shows (a prop a member
/// can work, an item, a creature not of the party, alive, not hidden and not in action 13), each as a pixel of the map part's picture where the party has
/// seen, around a place (the nine grid cells of the small map) or over the whole level (the map book's).
/// </summary>
// orig: SpiritEyeStatus_ (d6spoke.c); jhpMap_ObjectFilter_, jhpMap_ShowWizObjects_ (jhpmap.c)
// orig: jhpMap_CountObjects_, jhpMap_RecordObjects_ (jhpmap.c); _g_bMapRadar
// tests: MapRadarTests
public static class MapRadar
{
    // orig: jhpMap_ObjectFilter_ (jhpmap.c): a prop's type bytes +0x20 (bits 0, 2, 4) and +0x21 (bits 6, 7) that keep it; a creature hidden by
    // its AI word's bit 0x200000, dying from death state 3, or in action 13 is not shown; the party's slots 0 to 5 never are
    private const byte PropKept = 0x01 | 0x04 | 0x10, PropKept2 = 0x40 | 0x80;
    private const int HiddenCreature = 0x200000, Dying = 3, HiddenAction = 13, PartySlots = 6;

    /// <summary>The radar is on for the member: a member of the party in its marching row has a spirit eye.</summary>
    /// <param name="member">The steered member's slot.</param>
    /// <param name="party">The party's slots in order (<c>gPartyI</c>).</param>
    /// <param name="row">A member's marching row (pc +0x2758).</param>
    /// <param name="spiritEye">Each member's spirit eye's time left (<c>gPCSpiritEye</c>).</param>
    // orig: SpiritEyeStatus_ (d6spoke.c); as the original behaves
    public static bool On(int member, IReadOnlyList<int> party, Func<int, int> row, IReadOnlyList<int> spiritEye) =>
        party.Any(m => row(m) == row(member) && spiritEye[m] > 0);

    /// <summary>
    /// The objects in the nine grid cells around <paramref name="at"/> as dots of the small map's window (<paramref name="width"/> by <paramref name="height"/>
    /// pixels centred on the map's view pixel), each where the part's picture has been seen and inside the window.
    /// </summary>
    // orig: jhpMap_ShowWizObjects_ (jhpmap.c); as the original behaves: z outer, x inner, each cell newest object first
    public static List<RadarDot> Around(LevelAutomap map, Vec3 at, int width, int height, ObjectGrid grid, CreatureTable creatures,
        IReadOnlyDictionary<int, StartingProp> props)
    {
        var dots = new List<RadarDot>();
        if (map.CurrentPart is not { } part)
        {
            return dots;
        }
        var (cx, cz) = ObjectGrid.CellOf(at);
        var filter = new Filter(creatures, props);
        for (var z = cz - 1; z <= cz + 1; z++)
        {
            for (var x = cx - 1; x <= cx + 1; x++)
            {
                if (x is < 0 or >= ObjectGrid.Size || z is < 0 or >= ObjectGrid.Size)
                {
                    continue;
                }
                for (var o = grid.Head(x, z); o is not null; o = o.GridNext)
                {
                    if (filter.Shown(o) && Pixel(part, filter.Place) is { } p)
                    {
                        var (wx, wy) = (p.X - (map.ViewX - (width >> 1)), p.Y - (map.ViewY - (height >> 1)));
                        if (wx >= 0 && wx < width && wy >= 0 && wy < height)
                        {
                            dots.Add(new RadarDot(wx, wy, filter.Creature));
                        }
                    }
                }
            }
        }
        return dots;
    }

    /// <summary>The level's objects as dots of the map part's picture (the terrain objects from the level's first, then the creatures), as the map book records them when it opens.</summary>
    // orig: jhpMap_CountObjects_, jhpMap_RecordObjects_ (jhpmap.c); jhpMap_InitBigView_ calls them while g_bMapRadar is on
    public static List<RadarDot> Level(AutomapPart part, ObjectWorld world, int firstTerrainSlot, CreatureTable creatures, IReadOnlyDictionary<int, StartingProp> props)
    {
        var dots = new List<RadarDot>();
        var filter = new Filter(creatures, props);
        void Add(WorldObject? o)
        {
            if (o is not null && filter.Shown(o) && Pixel(part, filter.Place) is { } p)
            {
                dots.Add(new RadarDot(p.X, p.Y, filter.Creature));
            }
        }
        foreach (var (_, o) in world.TerrainObjects.Where(t => t.Key >= firstTerrainSlot).OrderBy(t => t.Key))
        {
            Add(o);
        }
        for (var slot = 0; slot < creatures.Count; slot++)
        {
            Add(world.CreatureObjects.GetValueOrDefault(slot));
        }
        return dots;
    }

    // a place's pixel of the part's picture where the part holds the place and the pixel has been seen: the distance from the part's west and north edges
    // over its units a pixel, rounded, kept inside the picture
    // orig: jhpMap_ShowWizObjects_ (jhpmap.c); the units a pixel are floats, the quotient x87 (here double), floor of it and 0.5
    private static (int X, int Y)? Pixel(AutomapPart part, Vec3 place)
    {
        if (!part.Holds(place))
        {
            return null;
        }
        var unitsX = (float)(((double)part.Max.X - part.Min.X) / part.Width);
        var unitsZ = (float)(((double)part.Max.Z - part.Min.Z) / part.Height);
        var x = Inside((int)X87.Floor(X87.Abs((double)place.X - part.Min.X) / unitsX + 0.5), part.Width);
        var y = Inside((int)X87.Floor(X87.Abs((double)(place.Z - part.Max.Z)) / unitsZ + 0.5), part.Height);
        return part.Explores(x, y) ? (x, y) : null;
    }

    // a pixel kept inside the picture: below 0 the first, from the side's length the last
    private static int Inside(int pixel, int side) => pixel < 0 ? 0 : pixel >= side ? side - 1 : pixel;

    // the object test, whose place and colour stay from the object before when an object is of no kind it knows (as the original's caller's locals do)
    // orig: jhpMap_ObjectFilter_ (jhpmap.c); as the original behaves. C: an object of none of the three kinds is shown at the last place in the last colour
    private sealed class Filter(CreatureTable creatures, IReadOnlyDictionary<int, StartingProp> props)
    {
        public Vec3 Place { get; private set; }

        public bool Creature { get; private set; }

        public bool Shown(WorldObject o)
        {
            var tag = new ObjectRef(o.ObjectTag);
            if (tag.IsProp)
            {
                (Place, Creature) = (o.Position, false);
                return props.TryGetValue(tag.Index, out var p) && ((p.Kind & PropKept) != 0 || (p.Kind2 & PropKept2) != 0);
            }
            if (tag.IsItem)
            {
                (Place, Creature) = (o.Position, false);
                return true;
            }
            if (tag.IsCreature)
            {
                if (tag.Index < PartySlots)
                {
                    return false;
                }
                var c = creatures[tag.Index];
                if (c.InUse == 0 || c.DeathState >= Dying || (c.AiFlags & HiddenCreature) != 0 || c.Action == HiddenAction)
                {
                    return false;
                }
                (Place, Creature) = (c.Position, true);
            }
            return true;
        }
    }
}
