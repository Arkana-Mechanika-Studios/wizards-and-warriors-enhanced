namespace WW.Core.Screens;

/// <summary>What a spot of the town's panorama is.</summary>
// orig: TownAVI_FieldTypUpdate_ (townavi.c); the field type it stores: 0, 'SHOP' or 'GATE'
public enum TownSpotKind
{
    /// <summary>Nothing the town knows.</summary>
    None,
    /// <summary>A building, by its number (0: no building; the open ground).</summary>
    Shop,
    /// <summary>A gate, by its number: a way out of the town.</summary>
    Gate,
}

/// <summary>What the town's panorama shows at a point: a building, a gate or nothing, with the map's value there.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Number">Which building or gate; -1 with <see cref="TownSpotKind.None"/>.</param>
/// <param name="MapValue">The mask movie's value at the point; 0 with <see cref="TownSpotKind.None"/>.</param>
// orig: TownAVI_SetMask_ (townavi.c); TownAVI_fieldTyp, TownAVI_fieldVal and TownAVI_mouseMaskVal
public readonly record struct TownSpot(TownSpotKind Kind, int Number, ushort MapValue)
{
    /// <summary>No spot.</summary>
    public static TownSpot Nothing { get; } = new(TownSpotKind.None, -1, 0);
}

/// <summary>Which part of the town's view the cursor is in, by what the view does there.</summary>
// orig: TownAVI_Point2Region_ (townavi.c); 'NULL', 'MIDL', 'LEFT', 'RIGH'
public enum TownRegion
{
    /// <summary>Outside the view.</summary>
    Outside,
    /// <summary>In the view, standing.</summary>
    Middle,
    /// <summary>In the view while it turns left.</summary>
    Left,
    /// <summary>In the view while it turns right.</summary>
    Right,
}

/// <summary>The town's mask values for its buildings and gates, and the frame the view starts at: compiled into the original, read by the content reader.</summary>
/// <param name="ShopValues">Per town, the mask value of building n (0 where there is none), without the end mark.</param>
/// <param name="GateValues">Per town, the mask value of gate n.</param>
/// <param name="StartFrame">The panorama frame the view shows first.</param>
// orig: TownAVI_maskShop0, TownAVI_maskGate0, TownAVI_CurrFrame (townavi.c)
public sealed record TownMapTables(IReadOnlyList<IReadOnlyList<ushort>> ShopValues, IReadOnlyList<IReadOnlyList<ushort>> GateValues, int StartFrame)
{
    /// <summary>The spot a mask value stands for in a town: the first building with the value, else the first gate, else nothing.</summary>
    // orig: TownAVI_SetMask_, TownAVI_mask2shop_, TownAVI_mask2gate_ (townavi.c)
    public TownSpot Spot(int town, ushort value)
    {
        if ((uint)town >= (uint)ShopValues.Count)
        {
            return TownSpot.Nothing;                                 // a town outside 0 to 2 has no table
        }
        var shop = IndexOf(ShopValues[town], value);
        if (shop >= 0)
        {
            return new TownSpot(TownSpotKind.Shop, shop, value);
        }
        var gate = IndexOf(GateValues[town], value);
        return gate >= 0 ? new TownSpot(TownSpotKind.Gate, gate, value) : TownSpot.Nothing;
    }

    private static int IndexOf(IReadOnlyList<ushort> values, ushort value)
    {
        for (var i = 0; i < values.Count; i++)
        {
            if (values[i] == value)
            {
                return i;
            }
        }
        return -1;
    }
}

/// <summary>
/// The town's view: a panorama of 64 frames that turns while an arrow is held, and what the cursor points at in it. The rules of the original's panorama code
/// without its drawing. The original turns one frame a redraw; this view turns one frame each <see cref="RedrawPace.RedrawMs"/> of the turns' time (a
/// redraw that is due steps, the others leave the frame), so its speed does not follow the display's refresh.
/// </summary>
// orig: TownAVI_Update_, TownAVI_Point2Region_, TownAVI_Draw_, TownAVI_SetInnCenter_ (townavi.c)
public sealed class TownView(int startFrame)
{
    /// <summary>The panorama's last frame.</summary>
    public const int LastFrame = 63;

    private const int NoFrame = -1;
    private const ushort NoValue = 0xFFFF;
    private ushort _oldMapValue = NoValue;
    private readonly RedrawPace _pace = new();           // the turning's pace (one frame a step)
    private bool _turning;                                // the last turn's look found the view turning

    /// <summary>The frame shown.</summary>
    public int Frame { get; private set; } = startFrame;

    /// <summary>The frame shown before the last redraw.</summary>
    public int PreviousFrame { get; private set; } = NoFrame;

    /// <summary>The frame whose map the cursor is read against: the frame of the last redraw that did not turn the view.</summary>
    // C: the original fetches the mask's frame only in a redraw that left the frame as it was, so while the view turns the cursor reads the map of where it started
    public int MapFrame { get; private set; } = startFrame;

    /// <summary>Where the cursor is.</summary>
    public TownRegion Region { get; private set; } = TownRegion.Outside;

    /// <summary>What the cursor points at.</summary>
    public TownSpot Spot { get; private set; } = TownSpot.Nothing;

    /// <summary>The hub is entered: the next redraw counts as a new picture.</summary>
    // orig: TownAVI_SetInnCenter_ (townavi.c)
    public void Enter()
    {
        _oldMapValue = NoValue;
        PreviousFrame = NoFrame;
    }

    /// <summary>
    /// One turn's look at the cursor: its region by the scroll command the last turn left, and the spot under it. True when the view has to be drawn again:
    /// it turns, the spot changed, or the last redraw turned it.
    /// </summary>
    /// <param name="inView">The cursor is inside the view.</param>
    /// <param name="scrollCommand">The scroll command: 0 none, 1 left, 2 right.</param>
    /// <param name="spot">What the map has under the cursor (outside the view the map reads 0: no building).</param>
    /// <param name="elapsedMs">The turn's milliseconds: while the view keeps turning they bring its next frame due (the first turning turn steps at once).</param>
    // orig: TownAVI_Update_, TownAVI_MouseUpdate_, TownAVI_Point2Region_, TownAVI_SetMask_ (townavi.c)
    public bool Update(bool inView, int scrollCommand, TownSpot spot, int elapsedMs)
    {
        Region = !inView ? TownRegion.Outside : scrollCommand == 1 ? TownRegion.Left : scrollCommand == 2 ? TownRegion.Right : TownRegion.Middle;
        var turning = (Region == TownRegion.Left && Frame != 0) || (Region == TownRegion.Right && Frame != LastFrame);
        if (turning && _turning)
        {
            _pace.Pass(elapsedMs);
        }
        else
        {
            _pace.Restart();
        }
        _turning = turning;
        Spot = spot;
        var changed = spot.MapValue != _oldMapValue;
        _oldMapValue = spot.MapValue;
        if (turning || changed)
        {
            return true;
        }
        return Region != TownRegion.Outside && Frame != PreviousFrame;
    }

    /// <summary>
    /// A redraw: the view turns towards its region by the frames due (one each <see cref="RedrawPace.RedrawMs"/>; the original: one a redraw), and a redraw that
    /// leaves the frame fetches its map.
    /// </summary>
    // orig: TownAVI_Draw_ (townavi.c); the frame step at its start and which frames it fetches; the step paced by time (original-register.md 8.20)
    public void Draw()
    {
        PreviousFrame = Frame;
        if (Region is TownRegion.Left or TownRegion.Right)
        {
            var steps = _pace.Take();
            Frame += Region == TownRegion.Left ? -steps : steps;
        }
        Frame = Frame < 0 ? 0 : Frame > LastFrame ? LastFrame : Frame;
        if (Frame == PreviousFrame)
        {
            MapFrame = Frame;
        }
    }
}
