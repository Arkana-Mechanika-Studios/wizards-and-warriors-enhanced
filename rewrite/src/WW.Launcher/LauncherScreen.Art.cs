namespace WW.Launcher;

// new: the launcher's stateless drawing: the background, the panel, the plates, the icons and the rules, each from its art slot or
// drawn in code in the game's dark stone and gold (STAND-IN(-): the art is the user's to add); after Darklands Restoration's LauncherScreen.Art.cs (the user's own code, GPL-3): rewrite/PROVENANCE.md
internal sealed partial class LauncherScreen
{
    /// <summary>
    /// The painting's focus, the point of the picture that stays at <see cref="FocusAtX"/>, <see cref="FocusAtY"/> of the design while the painting is enlarged to cover the
    /// window: as fractions of the painting (0.5, 0.5 is its middle). A new painting with its subject elsewhere changes only these four numbers.
    /// </summary>
    private const double FocusX = 0.5, FocusY = 0.105;

    /// <summary>Where the focus sits in the design (1280 x 720): the logo's middle, at the top, so the logo stays whole when a wider window enlarges the painting.</summary>
    private const double FocusAtX = 640, FocusAtY = 76;

    /// <summary>Whether the painting is present (the title is then its logo and the panel lets it show through).</summary>
    private static bool HasPainting => Assets.Art("background") is not null;

    /// <summary>How wide the painting is on the design's width before it is enlarged to cover (1 = as wide as the design).</summary>
    private const double PaintingScale = 1.0;

    /// <summary>The painting (or a dusk-stone stand-in without it), enlarged around its focus to cover the window, darkened at the edges.</summary>
    private static void DrawPainting(Canvas canvas, View v)
    {
        var painting = Assets.Art("background");
        if (painting is null)
        {
            // STAND-IN(-): dark stone, lighter at the top, with a fine grain
            canvas.Paint(new Rect(0, 0, canvas.Width, canvas.Height), (x, y) =>
            {
                var grain = (0.6 * Noise(x / 37.0, y / 37.0, 5)) + (0.4 * Noise(x / 5.0, y / 5.0, 6));
                return Colours.Mix(Colours.Mix(0x37322CU, 0x12100EU, (int)(255 * Math.Clamp((double)y / canvas.Height * 1.2, 0, 1))), 0x6A6256U, (int)(40 * grain));
            });
        }
        else
        {
            // the focus's place on the canvas, and the scale that keeps it there and still covers every edge
            var cx = v.OffsetX + (FocusAtX * v.Scale);
            var cy = v.OffsetY + (FocusAtY * v.Scale);
            double fx = FocusX * painting.Width, fy = FocusY * painting.Height;
            var scale = Math.Max(PaintingScale * DesignWidth / painting.Width * v.Scale,
                Math.Max(Math.Max(cx / fx, (canvas.Width - cx) / (painting.Width - fx)), Math.Max(cy / fy, (canvas.Height - cy) / (painting.Height - fy))));
            var part = ImageOps.Resized(painting, fx - (cx / scale), fy - (cy / scale), canvas.Width / scale, canvas.Height / scale, canvas.Width, canvas.Height);
            canvas.Image(part, new Rect(0, 0, canvas.Width, canvas.Height));
        }
        // a little darker towards the edges, for the panel and the text on it
        double w = canvas.Width, h = canvas.Height;
        for (var y = 0; y < canvas.Height; y++)
        {
            for (var x = 0; x < canvas.Width; x++)
            {
                double dx = (x - (w / 2)) / (w / 2), dy = (y - (h / 2)) / (h / 2);
                canvas.Blend(x, y, Black, (int)(110 * Math.Clamp(((dx * dx) + (dy * dy) - 0.3) / 1.5, 0, 1)));
            }
        }
    }

    /// <summary>The panel of the pages: its art (<c>card-settings</c>) in nine slices, or a dark stone panel framed in gold with iron corners (STAND-IN(-): drawn in code).</summary>
    private static void DrawPanel(Canvas canvas, View v, Rect area)
    {
        CardShadow(canvas, area, v);
        if (Assets.Art("card-settings") is { } art)
        {
            Sliced(canvas, v, art, "card-settings", area);
            return;
        }
        Shade(canvas, area, PanelFill, HasPainting ? 150 : 244);
        canvas.Frame(area, Math.Max(1, v.Len(2)), GoldDim);
        canvas.Frame(area.Inset(Math.Max(2, v.Len(5))), Math.Max(1, v.Len(1)), 0x3C3226);
        Corners(canvas, area, v);
    }

    /// <summary>The panel's corner pieces drawn as iron brackets with a gold stud (STAND-IN(-): drawn in code; the panel's art has its own).</summary>
    private static void Corners(Canvas canvas, Rect area, View v)
    {
        var bar = Math.Max(2, v.Len(5));
        var length = v.Len(34);
        var inset = v.Len(2);
        foreach (var (right, bottom) in new[] { (false, false), (true, false), (false, true), (true, true) })
        {
            var cx = right ? area.Right - inset - bar : area.X + inset;
            var cy = bottom ? area.Bottom - inset - bar : area.Y + inset;
            var horizontal = new Rect(right ? cx + bar - length : cx, cy, length, bar);
            var upright = new Rect(cx, bottom ? cy + bar - length : cy, bar, length);
            foreach (var piece in new[] { horizontal, upright })
            {
                canvas.Fill(piece, 0x3A3229);
                canvas.Frame(piece, Math.Max(1, v.Len(1)), 0x0F0C09);
            }
            var stud = Math.Max(2, v.Len(5));
            canvas.Fill(new Rect(cx + ((bar - stud) / 2), cy + ((bar - stud) / 2), stud, stud), Gold);
        }
    }

    /// <summary>A small plate (a tab, ‹ ›, Browse): the art <c>plate-small</c> (with its hover and pressed forms), or stone drawn with a gold hairline (STAND-IN(-): drawn in code).</summary>
    private static void DrawSmallPlate(Canvas canvas, View v, Rect area, bool lit, bool down)
    {
        var name = down && Assets.Art("plate-small-pressed") is not null ? "plate-small-pressed"
            : lit && Assets.Art("plate-small-hover") is not null ? "plate-small-hover" : "plate-small";
        if (Assets.Art(name) is { } art)
        {
            Sliced(canvas, v, art, name, area);
            return;
        }
        canvas.Paint(area, (_, y) => Colours.Mix(lit ? 0x5A5146U : 0x453F37U, lit ? 0x38312AU : 0x2A2622U, area.Height <= 1 ? 0 : 255 * y / (area.Height - 1)));
        canvas.Fill(new Rect(area.X, area.Y, area.Width, Math.Max(1, v.Len(1))), lit ? Gold : 0x7A6E5C);
        canvas.Frame(area, Math.Max(1, v.Len(1)), lit ? GoldDim : 0x120F0C);
        if (down)
        {
            Shade(canvas, area, Black, 70);
        }
    }

    /// <summary>A large plate: Save and quit (<c>plate-stone</c>, stone with a gold frame) or Play (<c>plate-red</c>, deep red with gold), from its art or drawn (STAND-IN(-): drawn in code).</summary>
    private static void DrawBigPlate(Canvas canvas, View v, Rect area, bool red)
    {
        var name = red ? "plate-red" : "plate-stone";
        if (Assets.Art(name) is { } art)
        {
            Sliced(canvas, v, art, name, area);
            return;
        }
        var (top, bottom, edge) = red ? (0x9A2A1CU, 0x58120BU, 0x2A0804U) : (0x5A5248U, 0x2E2924U, 0x100D0AU);
        canvas.Paint(area, (_, y) => Colours.Mix(top, bottom, area.Height <= 1 ? 0 : 255 * y / (area.Height - 1)));
        canvas.Frame(area, Math.Max(1, v.Len(2)), edge);
        canvas.Frame(area.Inset(Math.Max(2, v.Len(4))), Math.Max(1, v.Len(1)), red ? Gold : GoldDim);
    }

    /// <summary>A plate lit: a warm glow around it fading out over a few pixels, and its face a little brighter: fully under the pointer, at about half for the keyboard's choice.</summary>
    private static void Glow(Canvas canvas, View v, Rect area, double strength)
    {
        var reach = Math.Max(4, v.Len(13));
        for (var y = Math.Max(0, area.Y - reach); y < Math.Min(canvas.Height, area.Bottom + reach); y++)
        {
            for (var x = Math.Max(0, area.X - reach); x < Math.Min(canvas.Width, area.Right + reach); x++)
            {
                var dx = Math.Max(Math.Max(area.X - x, x - (area.Right - 1)), 0);
                var dy = Math.Max(Math.Max(area.Y - y, y - (area.Bottom - 1)), 0);
                if (dx == 0 && dy == 0)
                {
                    continue;
                }
                var d = Math.Sqrt((dx * dx) + (dy * dy)) / reach;
                if (d < 1)
                {
                    canvas.Blend(x, y, GlowLight, (int)(235 * strength * (1 - d) * (1 - d)));
                }
            }
        }
        Shade(canvas, area.Inset(Math.Max(2, v.Len(4))), LampLight, (int)(60 * strength));
    }

    private static void CardShadow(Canvas canvas, Rect area, View v)
    {
        var reach = Math.Max(2, v.Len(14));
        var offset = v.Len(6);
        for (var y = Math.Max(0, area.Y - reach + offset); y < Math.Min(canvas.Height, area.Bottom + reach + offset); y++)
        {
            for (var x = Math.Max(0, area.X - reach + offset); x < Math.Min(canvas.Width, area.Right + reach + offset); x++)
            {
                var dx = Math.Max(Math.Max(area.X + offset - x, x - (area.Right + offset - 1)), 0);
                var dy = Math.Max(Math.Max(area.Y + offset - y, y - (area.Bottom + offset - 1)), 0);
                var d = Math.Sqrt((dx * dx) + (dy * dy)) / reach;
                var underCard = x >= area.X && x < area.Right && y >= area.Y && y < area.Bottom; // the card's own face is not darkened: it may be see-through
                if (d < 1 && !underCard)
                {
                    canvas.Blend(x, y, Black, (int)(150 * (1 - d) * (1 - d)));
                }
            }
        }
    }

    /// <summary>
    /// A piece of art in its box: in nine slices (its borders at half size: the art is made at twice the design's size), in three
    /// (a plate: its ends kept at the box's height), or stretched whole when it is not sliced.
    /// </summary>
    private static void Sliced(Canvas canvas, View v, Image art, string name, Rect area)
    {
        switch (Assets.Slice(name))
        {
            case { Top: 0, Bottom: 0 } plate:
                ImageOps.ThreeSlice(canvas, art, area, plate.Left, plate.Right);
                break;
            case { } nine:
                ImageOps.NineSlice(canvas, art, area, nine, v.Scale / 2);
                break;
            default:
                ImageOps.Draw(canvas, art, area);
                break;
        }
    }

    /// <summary>One of the tab icons (art <c>icon-&lt;page&gt;</c>, else a drawn sign in <paramref name="ink"/>: STAND-IN(-): drawn in code).</summary>
    private static void Icon(Canvas canvas, string name, Rect area, uint ink)
    {
        if (Assets.Art(name) is { } art)
        {
            ImageOps.Draw(canvas, art, area);
            return;
        }
        var (cx, cy, r) = (area.X + (area.Width / 2), area.Y + (area.Height / 2), area.Width / 2);
        var stroke = Math.Max(1, area.Width / 9);
        switch (name)
        {
            case "icon-files":
                // a folder: a body with a tab
                canvas.Fill(new Rect(area.X, area.Y + (area.Height / 4), area.Width / 2, stroke * 2), ink);
                canvas.Frame(new Rect(area.X, area.Y + (area.Height / 4) + stroke, area.Width, area.Height * 2 / 3), stroke, ink);
                break;
            case "icon-display":
                // a screen on a foot
                canvas.Frame(new Rect(area.X, area.Y + (area.Height / 8), area.Width, area.Height * 5 / 8), stroke, ink);
                canvas.Fill(new Rect(cx - (r / 3), area.Bottom - (area.Height / 8) - stroke, r * 2 / 3, stroke), ink);
                canvas.Fill(new Rect(cx - stroke, area.Y + (area.Height * 3 / 4), stroke * 2, area.Height / 8), ink);
                break;
            case "icon-sound":
                // a quaver: a head, a stem and a flag
                var head = Math.Max(2, r * 2 / 5);
                Disc(canvas, cx - (r / 3), cy + (r / 2), head, ink);
                canvas.Fill(new Rect(cx - (r / 3) + head - stroke, cy - r, stroke, r * 3 / 2), ink);
                canvas.Fill(new Rect(cx - (r / 3) + head - stroke, cy - r, r * 2 / 3, stroke * 2), ink);
                break;
            case "icon-mods":
                // a gem: a diamond with a bar across its girdle
                Diamond(canvas, cx, cy, r, ink);
                canvas.Fill(new Rect(area.X - stroke, cy - (stroke / 2), area.Width + (stroke * 2), stroke), ink);
                break;
            case "icon-interface":
                // a window with its title bar
                canvas.Frame(new Rect(area.X, area.Y + (area.Height / 8), area.Width, area.Height * 3 / 4), stroke, ink);
                canvas.Fill(new Rect(area.X, area.Y + (area.Height / 8), area.Width, stroke * 3), ink);
                break;
            default:
                // a cross with pointed arms (the game)
                Diamond(canvas, cx, cy - (r / 2), r / 2, ink);
                Diamond(canvas, cx, cy + (r / 2), r / 2, ink);
                Diamond(canvas, cx - (r / 2), cy, r / 2, ink);
                Diamond(canvas, cx + (r / 2), cy, r / 2, ink);
                Disc(canvas, cx, cy, Math.Max(1, r / 4), ink);
                break;
        }
    }

    /// <summary>A rule with a fleuron at its middle (art <c>fleuron</c>, <c>rule-left</c>, <c>rule-right</c>; else a drawn diamond between two lines: STAND-IN(-): drawn in code).</summary>
    private static void Fleuron(Canvas canvas, View v, int cx, int cy, int halfWidth, uint ink)
    {
        if (Assets.Art("fleuron") is { } flower && Assets.Art("rule-left") is { } ruleLeft && Assets.Art("rule-right") is { } ruleRight)
        {
            var fh = v.Len(26);
            var fw = (int)Math.Round((double)fh * flower.Width / flower.Height);
            ImageOps.Draw(canvas, flower, new Rect(cx - (fw / 2), cy - (fh / 2), fw, fh));
            var rh = Math.Max(2, v.Len(7));
            var space = (fw / 2) + v.Len(4);
            if (halfWidth > space + rh)
            {
                // the knob end keeps its shape (three times the rule's height), the tapering line stretches
                var knob = ruleLeft.Height * 3;
                ImageOps.ThreeSlice(canvas, ruleLeft, new Rect(cx - halfWidth, cy - (rh / 2), halfWidth - space, rh), 0, Math.Min(knob, ruleLeft.Width / 2));
                ImageOps.ThreeSlice(canvas, ruleRight, new Rect(cx + space, cy - (rh / 2), halfWidth - space, rh), Math.Min(knob, ruleRight.Width / 2), 0);
            }
            return;
        }
        var gap = v.Len(26);
        var thick = Math.Max(1, v.Len(1));
        canvas.Fill(new Rect(cx - halfWidth, cy, halfWidth - gap, thick), ink);
        canvas.Fill(new Rect(cx + gap, cy, halfWidth - gap, thick), ink);
        Diamond(canvas, cx - halfWidth, cy, v.Len(2.5), ink);
        Diamond(canvas, cx + halfWidth, cy, v.Len(2.5), ink);
        Diamond(canvas, cx, cy, v.Len(6), ink);
        Disc(canvas, cx - v.Len(14), cy, Math.Max(1, v.Len(2)), ink);
        Disc(canvas, cx + v.Len(14), cy, Math.Max(1, v.Len(2)), ink);
    }

    private static void Diamond(Canvas canvas, int cx, int cy, int r, uint colour)
    {
        for (var dy = -r; dy <= r; dy++)
        {
            var w = r - Math.Abs(dy);
            canvas.Fill(new Rect(cx - w, cy + dy, (2 * w) + 1, 1), colour);
        }
    }

    private static void Disc(Canvas canvas, int cx, int cy, int r, uint colour)
    {
        for (var dy = -r; dy <= r; dy++)
        {
            var w = (int)Math.Round(Math.Sqrt((r * r) - (dy * dy)));
            canvas.Fill(new Rect(cx - w, cy + dy, (2 * w) + 1, 1), colour);
        }
    }

    /// <summary><paramref name="colour"/> laid over <paramref name="area"/> at <paramref name="alpha"/>.</summary>
    private static void Shade(Canvas canvas, Rect area, uint colour, int alpha)
    {
        for (var y = Math.Max(0, area.Y); y < Math.Min(canvas.Height, area.Bottom); y++)
        {
            for (var x = Math.Max(0, area.X); x < Math.Min(canvas.Width, area.Right); x++)
            {
                canvas.Blend(x, y, colour, alpha);
            }
        }
    }

    /// <summary>Smooth value noise in 0..1 (a fixed pattern for each seed).</summary>
    private static double Noise(double x, double y, int seed)
    {
        int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
        double tx = x - x0, ty = y - y0;
        tx = tx * tx * (3 - (2 * tx));
        ty = ty * ty * (3 - (2 * ty));
        double a = Hash(x0, y0, seed), b = Hash(x0 + 1, y0, seed), c = Hash(x0, y0 + 1, seed), d = Hash(x0 + 1, y0 + 1, seed);
        return a + ((b - a) * tx) + ((c - a) * ty) + ((a - b - c + d) * tx * ty);
    }

    private static double Hash(int x, int y, int seed)
    {
        unchecked
        {
            var h = (uint)((x * 374761393) + (y * 668265263) + (seed * 2147483647));
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0xFFFFFF) / (double)0xFFFFFF;
        }
    }

    /// <summary>The text wrapped at spaces to <paramref name="width"/>; a word longer than a line (a path) is broken where it must (after a separator when it can).</summary>
    internal static List<string> WrapAll(TextFace face, string text, int width)
    {
        var lines = new List<string>();
        foreach (var line in face.Wrap(text, width))
        {
            var rest = line;
            while (face.Measure(rest) > width && rest.Length > 1)
            {
                // the longest start that fits, broken after a path's separator when there is one in it
                var cut = 1;
                while (cut < rest.Length && face.Measure(rest.AsSpan(0, cut + 1)) <= width)
                {
                    cut++;
                }
                var separator = rest.AsSpan(0, cut).LastIndexOfAny('\\', '/');
                if (separator > cut / 2)
                {
                    cut = separator + 1;
                }
                lines.Add(rest[..cut]);
                rest = rest[cut..];
            }
            lines.Add(rest);
        }
        return lines;
    }

    /// <summary>The text cut to <paramref name="width"/> with "…": at its end, or (<paramref name="fromEnd"/>) at its start, because the end of a path tells folders apart.</summary>
    internal static string Fit(TextFace face, string text, int width, bool fromEnd)
    {
        if (face.Measure(text) <= width)
        {
            return text;
        }
        for (var keep = text.Length - 1; keep > 0; keep--)
        {
            var cut = fromEnd ? "…" + text[^keep..] : text[..keep] + "…";
            if (face.Measure(cut) <= width)
            {
                return cut;
            }
        }
        return "…";
    }
}
