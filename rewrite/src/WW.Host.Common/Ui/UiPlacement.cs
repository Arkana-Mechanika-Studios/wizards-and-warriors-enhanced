namespace WW.Host.Common.Ui;

/// <summary>How the game's 640 x 480 interface is scaled to the window (the host's display settings).</summary>
// new: no original counterpart (the host's display settings)
internal enum UiScaling
{
    /// <summary>By a whole number (1, 2, 3 ...): every pixel of a picture is a square of pixels, sharp; what is left of the window is border.</summary>
    Integer,

    /// <summary>By the largest factor that fits, fractions included, the pictures sampled smoothly (bilinear).</summary>
    Smooth,

    /// <summary>
    /// By the largest factor that fits, fractions included, sharp-bilinear: each texel's colour flat as the nearest texel gives it, the step between two
    /// texels blended over one window pixel (<see cref="Sampling.Sharp"/>). The default.
    /// </summary>
    Sharp,


    /// <summary>By the largest factor that fits, the pictures through AMD's FSR 1 (EASU and RCAS) on the GPU (<see cref="Sampling.Fsr"/>); the software renderer draws them sharp.</summary>
    Fsr,
}

/// <summary>
/// Where the 640 x 480 screen lies on a canvas: its scale, and for a screen with anchored regions (the world's interface) each region's place at its side
/// of the window. It maps both ways: a place of the 640 x 480 screen to canvas pixels for the drawing, and the pointer back to the 640 x 480 screen for the
/// rules (whose input stays the game's coordinates). Without regions the whole screen is centred. A pointer outside every region of an anchored screen is in
/// the 3D view, which fills the rest of the window: it is mapped onto the view's part of the 640 x 480 screen (the rest less the regions).
/// </summary>
// new: no original counterpart; the original draws on a 640 x 480 surface (cnc-ddraw scales it to the window)
internal sealed class UiPlacement
{
    /// <summary>The game's screen width.</summary>
    public const int ScreenWidth = 640;

    /// <summary>The game's screen height.</summary>
    public const int ScreenHeight = 480;

    private readonly IReadOnlyList<Region> _regions;
    private readonly (float X, float Y)[] _origins;
    private readonly (float X, float Y) _frame;
    private readonly (int Left, int Top, int Right, int Bottom) _view;            // the view's part of the 640 x 480 screen
    private readonly (float Left, float Top, float Right, float Bottom) _viewOnCanvas;

    /// <summary>
    /// The placement on a canvas of <paramref name="width"/> x <paramref name="height"/> pixels, each <paramref name="pixelsPerCanvas"/> window pixels wide
    /// (the GPU canvas's own scale), scaled as <paramref name="scaling"/> says, its <paramref name="regions"/> anchored; a screen laid out
    /// <paramref name="wide"/> columns wider than 640 (the town's wide hub) is centred whole at the same scale.
    /// </summary>
    public UiPlacement(int width, int height, int pixelsPerCanvas, UiScaling scaling, IReadOnlyList<Region> regions, int wide = 0)
    {
        (Width, Height, Wide, _pixelsPerCanvas, _scaling) = (width, height, Math.Max(0, wide), pixelsPerCanvas, scaling);
        var (windowWidth, windowHeight) = (width * pixelsPerCanvas, height * pixelsPerCanvas);
        Scale = scaling == UiScaling.Integer
            ? Math.Max(1, Math.Min(windowWidth / ScreenWidth, windowHeight / ScreenHeight)) / (float)pixelsPerCanvas
            : Math.Min(width / (float)ScreenWidth, height / (float)ScreenHeight);
        Sampling = SamplingOf(scaling);
        _scaleX = Scale;
        _regions = regions;
        _frame = ((width - (Columns * Scale)) / 2, (height - (ScreenHeight * Scale)) / 2);
        _origins = [.. regions.Select(Origin)];
        _view = (0, 0, ScreenWidth, ScreenHeight);
        _viewOnCanvas = (0, 0, width, height);
        foreach (var (r, at) in regions.Zip(_origins))
        {
            switch (r.Anchor)
            {
                case Anchor.Left:
                    (_view.Left, _viewOnCanvas.Left) = (r.X + r.Width, at.X + (r.Width * Scale));
                    break;
                case Anchor.Right:
                    (_view.Right, _viewOnCanvas.Right) = (r.X, at.X);
                    break;
                case Anchor.Bottom:
                    (_view.Bottom, _viewOnCanvas.Bottom) = (r.Y, at.Y);
                    break;
            }
        }
    }

    // canvas pixels a screen pixel across; the same as Scale but in a nested placement (Within)
    private readonly float _scaleX;
    private readonly int _pixelsPerCanvas;
    private readonly UiScaling _scaling;

    /// <summary>The columns the screen has beyond 640 (the town's wide hub); 0 for every other screen.</summary>
    public int Wide { get; }

    /// <summary>The screen's width: 640 + <see cref="Wide"/>.</summary>
    public int Columns => ScreenWidth + Wide;

    /// <summary>The columns beyond 640 that fit the canvas at this scale, even (a screen that widens may use them); 0 for a nested placement.</summary>
    public int Room => _regions.Count > 0 || _pixelsPerCanvas == 0 ? 0 : Math.Max(0, (int)MathF.Floor((Width / Scale) + 0.01f) - ScreenWidth) & ~1;

    /// <summary>This placement for a screen <paramref name="wide"/> columns wider than 640, on the same canvas.</summary>
    public UiPlacement Widened(int wide) => wide == Wide || _pixelsPerCanvas == 0 ? this : new(Width, Height, _pixelsPerCanvas, _scaling, _regions, wide);

    /// <summary>
    /// A placement that lays the 640 x 480 screen's rectangle <paramref name="from"/> onto this placement's rectangle <paramref name="into"/>, scaled
    /// across and down each by its own (the town sheet's view: the town's 440 x 374 view part reduced to 136 x 111, as CreateTownThumb_ reduces it). Points
    /// outside <paramref name="from"/> land outside <paramref name="into"/>: the painter keeps to it.
    /// </summary>
    public UiPlacement Within((int X, int Y, int Width, int Height) from, (int X, int Y, int Width, int Height) into) => new(this, from, into);

    private UiPlacement(UiPlacement outer, (int X, int Y, int Width, int Height) from, (int X, int Y, int Width, int Height) into)
    {
        (Width, Height, Sampling, _regions, _origins) = (outer.Width, outer.Height, outer.Sampling, [], []);
        Scale = outer.Scale * into.Height / from.Height;
        _scaleX = outer._scaleX * into.Width / from.Width;
        var (x, y) = outer.ToCanvas(into.X, into.Y);
        _frame = (x - (from.X * _scaleX), y - (from.Y * Scale));
        _view = (0, 0, ScreenWidth, ScreenHeight);
        _viewOnCanvas = (0, 0, Width, Height);
    }

    /// <summary>The canvas's width.</summary>
    public int Width { get; }

    /// <summary>The canvas's height.</summary>
    public int Height { get; }

    /// <summary>Canvas pixels a pixel of the 640 x 480 screen.</summary>
    public float Scale { get; }

    /// <summary>The rows of the canvas above (and below) the 640 x 480 screen that integer scaling leaves: an anchored screen's border.</summary>
    public float Border => Math.Max(0, _frame.Y);

    /// <summary>How the pictures are sampled when they are enlarged (the scaling's filter).</summary>
    public Sampling Sampling { get; }

    /// <summary>The filter a scaling draws its pictures with: whole steps the nearest texel, the others as they say.</summary>
    public static Sampling SamplingOf(UiScaling scaling) => scaling switch
    {
        UiScaling.Integer => Sampling.Nearest,
        UiScaling.Smooth => Sampling.Smooth,
        UiScaling.Fsr => Sampling.Fsr,
        _ => Sampling.Sharp,
    };

    /// <summary>Whether the screen has anchored regions (the world's interface): the rest of the window is the 3D view.</summary>
    public bool Anchored => _regions.Count > 0;

    /// <summary>The canvas place of a point of the 640 x 480 screen: by the region it is in, else by the centred screen.</summary>
    public (float X, float Y) ToCanvas(float x, float y)
    {
        for (var i = 0; i < _regions.Count; i++)
        {
            var r = _regions[i];
            if (x >= r.X && x < r.X + r.Width && y >= r.Y && y < r.Y + r.Height)
            {
                return (_origins[i].X + ((x - r.X) * Scale), _origins[i].Y + ((y - r.Y) * Scale));
            }
        }
        return (_frame.X + (x * _scaleX), _frame.Y + (y * Scale));
    }

    /// <summary>A rectangle of the 640 x 480 screen on the canvas, placed by its top left corner's region (an element lies in one region).</summary>
    public (float X0, float Y0, float X1, float Y1) ToCanvas(float left, float top, float right, float bottom)
    {
        var (x, y) = ToCanvas(left, top);
        return (x, y, x + ((right - left) * _scaleX), y + ((bottom - top) * Scale));
    }

    /// <summary>The 640 x 480 screen's point under a canvas pixel: the region's, else the view's (anchored) or the centred screen's, clamped to the screen.</summary>
    public (int X, int Y) ToScreen(float x, float y)
    {
        for (var i = 0; i < _regions.Count; i++)
        {
            var (r, at) = (_regions[i], _origins[i]);
            if (x >= at.X && x < at.X + (r.Width * Scale) && y >= at.Y && y < at.Y + (r.Height * Scale))
            {
                return Clamped(r.X + ((x - at.X) / Scale), r.Y + ((y - at.Y) / Scale));
            }
        }
        if (Anchored)
        {
            // the 3D view fills the window's rest: its pixels go onto the view's part of the screen, so a click there is a click into the view
            var (v, c) = (_view, _viewOnCanvas);
            var sx = v.Left + ((x - c.Left) * (v.Right - v.Left) / Math.Max(1f, c.Right - c.Left));
            var sy = v.Top + ((y - c.Top) * (v.Bottom - v.Top) / Math.Max(1f, c.Bottom - c.Top));
            return Clamped(Math.Clamp(sx, v.Left, v.Right), Math.Clamp(sy, v.Top, v.Bottom));
        }
        return Clamped((x - _frame.X) / Scale, (y - _frame.Y) / Scale, Columns);
    }

    /// <summary>How the screen is placed, for the console and the report.</summary>
    public string Describe() => Anchored
        ? $"anchored at {Scale:0.###} canvas pixels a screen pixel: " + string.Join(", ", _regions.Zip(_origins).Select(p => $"{p.First.Anchor} ({p.First.X},{p.First.Y} {p.First.Width}x{p.First.Height}) at {p.Second.X:0},{p.Second.Y:0}"))
        : $"centred at {Scale:0.###} canvas pixels a screen pixel, at {_frame.X:0},{_frame.Y:0}";

    private static (int X, int Y) Clamped(float x, float y, int columns = ScreenWidth) =>
        ((int)Math.Clamp(MathF.Floor(x), 0, columns - 1), (int)Math.Clamp(MathF.Floor(y), 0, ScreenHeight - 1));

    // a region's top left on the canvas: at its side of the window; the rows (left and right) or the columns (bottom) of the centred screen
    private (float X, float Y) Origin(Region r) => r.Anchor switch
    {
        Anchor.Left => (0, _frame.Y + (r.Y * Scale)),
        Anchor.Right => (Width - ((ScreenWidth - r.X) * Scale), _frame.Y + (r.Y * Scale)),
        Anchor.Bottom => (_frame.X + (r.X * Scale), Height - ((ScreenHeight - r.Y) * Scale) - _frame.Y),
        _ => (_frame.X + (r.X * Scale), _frame.Y + (r.Y * Scale)),
    };
}
