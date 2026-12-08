namespace WW.Core.Atmosphere;

/// <summary>
/// The sky's and the fog's colours by time of day, place and water, as the original keeps them in its sky globals: the sky's colour from the clock, the colour everything far
/// fades to (the fade colour) and how strongly, the distances over which the world's light fades, the stars' brightness, the sky band's dimming at night and the colour the
/// palettes are faded to. Colours are 0xRRGGBB. Read-only for a renderer (the scene's atmosphere); written by the frame's sky step (<c>SkyUpdate_</c>).
/// </summary>
// orig: SetSkyColor_ (d6spoke.c), CreateSkyColor_ (d6spoke.c), CreateFadeColor_ (d6spoke.c)
// orig: SetSkyFade_ (d6spoke.c)
// orig: ResetTheSky_ (d6spoke.c), SkyUpdate_ (d6spoke.c) the outdoor half, RPal__SetColor_ (rpal.c)
// orig: RPal__Update_ (rpal.c)
// orig: _origSkyRGB (d6spoke.c), _gWaterColor (d6spoke.c), _gViewDist (d6spoke.c)
// as the original behaves; tests: SkyAdapters (function tests), SkyTests (the session's recorded frames)
public sealed class Sky
{
    /// <summary>The sky type outdoors (<c>gSkyType</c> 0).</summary>
    public const int Outdoors = 0;

    /// <summary>The sky type inside a building (1).</summary>
    public const int Inside = 1;

    /// <summary>The sky type under water (2).</summary>
    public const int Underwater = 2;

    /// <summary>The colour under water (<c>gWaterColor</c>, never written).</summary>
    public const int WaterColor = 0x082E46;

    /// <summary>The sky's colour inside a building (<c>gBspSkyColor</c>, never written: black).</summary>
    public const int BuildingSkyColor = 0;

    /// <summary>The stars' colour (<c>gStarColor</c>, never written: white).</summary>
    public const int StarColor = 0xFFFFFF;

    /// <summary>The view distance in tiles at start (<c>gViewDist</c> is 16 until the options set it, 8 to 16).</summary>
    public const int DefaultViewDistance = 16;

    private const int AreaOutdoors = -1;
    private const int FullDay = 198;                    // the most daylight: the percent would be 255 - 198 = 57, and stops at 128
    private const int PercentFloor = 128, PercentCeiling = 255;
    private const int PaletteSlots = 0x400;             // RPal__List's 1,024 entries
    private const int PaletteBatch = 1024;              // SkyUpdate_ passes RPal__Update_ 1,024

    // the four colours the sky moves between (origSkyRGB): day, sunset, night, dawn
    private const int Day = 0, Sunset = 1, Night = 2, Dawn = 3;
    private static (int R, int G, int B) SkyColors(int index) => index switch
    {
        Day => (0x31, 0x6B, 0xC1),
        Sunset => (0x9F, 0x24, 0x0F),
        Night => (0x00, 0x00, 0x15),
        Dawn => (0x78, 0x53, 0x1C),
        _ => throw new ArgumentOutOfRangeException(nameof(index), index, "the sky has four colours"),
    };

    // the constants of d6spoke.c's data in their order (its data after SetSkyFade_'s first): their bits as the original reads them
    private const double NearShare = 0.8;
    private const double OneOver128 = 0.0078125;
    private const float Half = 0.5f;
    private const float OneOver255F = 1f / 255f;
    private const double OneOver255 = 1.0 / 255;
    private const double HalfD = 0.5;
    private const double RedStep = 4.25;    // the sky band's red falls 4.25 a minute at dawn, rises at dusk
    private const double FullRed = 255.0;
    private const double StarFade = 1.33;
    private const double OneOver127 = 1.0 / 127;

    /// <summary>The sky's colour (<c>gSkyColor</c>).</summary>
    public int SkyColor { get; set; }

    /// <summary>How dark the sky is, 128 by day to 255 by night (<c>gSkyPerc</c>).</summary>
    public int SkyPercent { get; set; } = PercentCeiling;

    /// <summary>How far the palettes' darkest shades are taken toward the fade colour, 128 (by day: half) to 255 (by night: all) (<c>gSkyColorPerc</c>).</summary>
    public int SkyColorPercent { get; set; } = PercentCeiling;

    /// <summary>The colour everything far fades to (<c>gFadeColor</c>).</summary>
    public int FadeColor { get; set; }

    /// <summary>A fog's colour (<c>gFogColor</c>; the shipped game never sets one).</summary>
    public int FogColor { get; set; }

    /// <summary>A fog's strength, 0 none (<c>gFogPerc</c>; the shipped game never sets one).</summary>
    public int FogPercent { get; set; }

    /// <summary>The stars' brightness, 0 to 1 (<c>gStarBrite</c>).</summary>
    public float StarBrightness { get; set; } = 1f;

    /// <summary>The sky band's dimming: 0 by day, 1 at dawn and dusk (the colour below), -1 by night (<c>gDimBright</c>).</summary>
    public int DimBright { get; set; }

    /// <summary>The dimming the band was last made with (<c>gLastDimBright</c>, 1 at start).</summary>
    public int LastDimBright { get; set; } = 1;

    /// <summary>The sky band's colour weights at dawn, dusk and night (<c>gDimBrightRED</c>, <c>GREEN</c>, <c>BLUE</c>), 0 to 255.</summary>
    public (int Red, int Green, int Blue) DimBrightColor { get; set; }

    /// <summary>The ambient sound's part of the day, 0 to 5 (<c>ambSound</c>).</summary>
    public int AmbientSound { get; set; }

    /// <summary>The clock the sky was last made for (<c>gLastSkyClock</c>; -1 forgets it).</summary>
    public uint LastSkyClock { get; set; }

    /// <summary>The colours and percents the palettes were last faded with (<c>gLastSkyColor</c> .. <c>gLastFogPerc</c>).</summary>
    public (int SkyColor, int SkyPercent, int SkyColorPercent, int FogColor, int FogPercent) Last { get; set; } = (0, PercentCeiling, 0, 0, 0);

    /// <summary>The distance at which the world's light starts to fade (<c>gLightFullOff</c>).</summary>
    public float LightFullOff { get; set; }

    /// <summary>The distance at which it has faded out (<c>gLightFadeOff</c>).</summary>
    public float LightFadeOff { get; set; }

    /// <summary>The far plane (<c>gYonDist</c>).</summary>
    public float YonDistance { get; set; }

    /// <summary>The light added to the terrain's light (<c>g_tlightadj</c>; the sky sets it to 0).</summary>
    public int LightAdjust { get; set; }

    /// <summary>The view distance in tiles (<c>gViewDist</c>).</summary>
    public int ViewDistance { get; set; } = DefaultViewDistance;

    /// <summary>The colour queued for the palettes (<c>RPal__QColor</c>).</summary>
    public int PaletteColor { get; set; }

    /// <summary>Its percent, the queued value modulo 256 (<c>RPal__QPerc</c>).</summary>
    public int PalettePercent { get; set; }

    /// <summary>The next palette slot to fade (<c>RPal__working</c>); 1,024 when all are done.</summary>
    public uint PaletteWorking { get; set; }

    /// <summary>The colour and percent the palettes show: on a 3D card (as this renderer is) they follow the queue every frame (<c>Card_RPal_Update_</c>).</summary>
    public (int Color, int Percent) PaletteFade { get; private set; }

    // whether the frame's sky step went outdoors (SkyUpdate_ forgets the clock on every other frame)
    private bool _outdoorsThisFrame;

    /// <summary>The sky set up afresh for the place: under water, inside a building (<paramref name="area"/> not -1) or outdoors; returns the sky type, unchanged when it already was.</summary>
    // orig: ResetTheSky_ (d6spoke.c)
    // the caches' flush, the stars' and the band's palettes, the radial fog (an empty body) and the card's fog are drawing
    public int Reset(int area, bool underwater, int skyType, uint clock)
    {
        LastSkyClock = uint.MaxValue;
        if (underwater)
        {
            if (skyType == Underwater)
            {
                return skyType;
            }
            SkyColor = WaterColor;
            SkyPercent = SkyColorPercent = area != AreaOutdoors ? PercentCeiling : 225;
            Remember();
            FadeColor = SkyColor;
            SetPaletteColor(SkyColor, SkyColorPercent);
            SetSkyFade(true);
            return Underwater;
        }
        if (area != AreaOutdoors)
        {
            if (skyType == Inside)
            {
                return skyType;
            }
            DimBright = LastDimBright = 0;
            SkyColor = BuildingSkyColor;
            SkyPercent = SkyColorPercent = PercentCeiling;
            Remember();
            CreateFadeColor(SkyColor);
            SetPaletteColor(FadeColor, SkyColorPercent);
            StarBrightness = 0f;
            LightAdjust = 0;
            (LightFullOff, LightFadeOff, YonDistance) = (10240f, 16384f, 16384f);
            return Inside;
        }
        SetSkyColor(clock);
        if (skyType == Outdoors)
        {
            return skyType;
        }
        Remember();
        if (DimBright > 0)
        {
            DimBright = 0;
        }
        LastDimBright = DimBright;
        CreateFadeColor(SkyColor);
        SetPaletteColor(FadeColor, SkyColorPercent);
        SetSkyFade(false);
        return Outdoors;
    }

    /// <summary>The outdoor sky of the frame: its colour from the clock, and when a colour or percent changed, the fade colour, the palettes' colour and the light's fade.</summary>
    // orig: SkyUpdate_ (d6spoke.c) from its SetSkyColor_ call to the end of the outdoor branch; the fill patterns and the band's palette are drawing
    public void UpdateOutdoors(uint clock)
    {
        _outdoorsThisFrame = true;
        SetSkyColor(clock);
        if (Last == (SkyColor, SkyPercent, SkyColorPercent, FogColor, FogPercent))
        {
            if (DimBright != LastDimBright)
            {
                if (DimBright > 0)
                {
                    DimBright = 0;
                }
                LastDimBright = DimBright;
            }
            return;
        }
        Remember();
        CreateFadeColor(SkyColor);
        SetPaletteColor(FadeColor, SkyColorPercent);
        SetSkyFade(false);
    }

    /// <summary>The frame's palette step: the palettes take the queued colour. A frame whose sky step was not outdoors forgets the sky's clock, as SkyUpdate_ does.</summary>
    // orig: RPal__Update_ (rpal.c); on the 3D card path with a count of 1024 as SkyUpdate_ calls it
    // orig: SkyUpdate_ (d6spoke.c); its gLastSkyClock = -1
    public void UpdatePalettes()
    {
        if (!_outdoorsThisFrame)
        {
            LastSkyClock = uint.MaxValue;
        }
        _outdoorsThisFrame = false;
        _ = UpdatePalettes(cardPath: true, PaletteBatch);
    }

    /// <summary>
    /// The palettes' fading: on a 3D card the card takes the queued colour and percent each frame while the queue is open; in software each listed palette is
    /// remapped once, up to <paramref name="count"/> a call (this port lists none: the renderer fades by itself), until all 1,024 slots are passed. Returns whether
    /// the card took the queue (the original's Card_RPal_Update_ call).
    /// </summary>
    // orig: RPal__Update_ (rpal.c); menubar_remap is drawing
    public bool UpdatePalettes(bool cardPath, int count)
    {
        if (PaletteWorking >= PaletteSlots)
        {
            return false;
        }
        if (cardPath)
        {
            PaletteFade = (PaletteColor, PalettePercent);
            return true;
        }
        if (count != 0)
        {
            PaletteWorking = PaletteSlots;              // no palette is listed: the loop passes every slot without spending the count (unsigned: any count but 0)
            PaletteFade = (PaletteColor, PalettePercent);
        }
        return false;
    }

    /// <summary>Queues a colour and percent for the palettes and opens the queue.</summary>
    // orig: RPal__SetColor_ (rpal.c); the fade pixel (Color__24to16_) is drawing
    public void SetPaletteColor(int color, int percent)
    {
        PaletteColor = color;
        PaletteWorking = 0;
        PalettePercent = percent % 256;
    }

    /// <summary>
    /// The sky's colour, darkness and the band's dimming from the clock (hhmm): blue by day (9:00 to 17:00), to sunset red by 18:00, to night by 20:00, night from 20:00
    /// to 6:00 (the band dimmed to the sky's colour, by steps from 20:00 to 21:00 and back from 5:00 to 6:00), to dawn by 7:00 and back to day by 9:00. The daylight
    /// (0 to 198) rises from 6:00 to 7:59 and falls from 17:00 to 19:59. Nothing changes when the clock is the one last made and no fog is set.
    /// </summary>
    // orig: SetSkyColor_ (d6spoke.c); the clock's comparisons are unsigned
    public void SetSkyColor(uint clock)
    {
        if (clock == LastSkyClock && FogPercent == 0)
        {
            return;
        }
        LastSkyClock = clock;
        DimBright = 0;
        int daylight;                                   // 0 by night to 198 by day
        if (clock is >= 600 and < 700)
        {
            AmbientSound = 0;
            var minutes = Minutes(clock, 6);
            daylight = minutes > FullDay ? FullDay : minutes;
            CreateSkyColor(Night, Dawn, minutes, 60);
        }
        else if (clock is >= 700 and < 900)
        {
            AmbientSound = 1;
            var minutes = Minutes(clock, 7);
            daylight = minutes + 60 > FullDay ? FullDay : minutes + 60;
            CreateSkyColor(Dawn, Day, minutes, 120);
        }
        else if (clock is >= 900 and < 1700)
        {
            AmbientSound = 2;
            daylight = FullDay;
            CreateSkyColor(Day, Day, 0, 600);
        }
        else if (clock is >= 1700 and < 1800)
        {
            AmbientSound = 3;
            var minutes = Minutes(clock, 17);
            daylight = FullDay - minutes < 0 ? 0 : FullDay - minutes;
            CreateSkyColor(Day, Sunset, minutes, 60);
        }
        else if (clock is >= 1800 and < 2000)
        {
            AmbientSound = 4;
            var minutes = Minutes(clock, 18);
            daylight = FullDay - minutes - 60 < 0 ? 0 : FullDay - minutes - 60;
            CreateSkyColor(Sunset, Night, minutes, 120);
        }
        else
        {
            AmbientSound = 5;
            CreateSkyColor(Night, Night, 0, 600);
            daylight = 0;
            if (clock is >= 500 and < 600)
            {
                var minutes = Minutes(clock, 5);
                DimBright = 1;
                DimBrightColor = ((int)(FullRed - (minutes * RedStep)), 240 - (4 * minutes), 240 - (4 * minutes));
            }
            else if (clock is >= 2000 and < 2100)
            {
                var minutes = Minutes(clock, 20);
                DimBright = 1;
                DimBrightColor = ((int)(minutes * RedStep), 4 * minutes, 4 * minutes);
            }
            else if (DimBright != -1)
            {
                DimBrightColor = (255, 240, 240);
                DimBright = -1;
            }
        }
        SkyPercent = Math.Clamp(PercentCeiling - daylight, PercentFloor, PercentCeiling);
        SkyColorPercent = Math.Clamp(FogPercent + SkyPercent, PercentFloor, PercentCeiling);
        StarBrightness = daylight == FullDay ? 0f : (float)(1.0 - ((PercentCeiling - SkyPercent) * StarFade * OneOver127));
        if (StarBrightness < 0)
        {
            StarBrightness = 0f;
        }
    }

    /// <summary>
    /// The sky's colour <paramref name="step"/> of <paramref name="steps"/> of the way from colour <paramref name="from"/> to <paramref name="to"/> of the four; a fog mixes its
    /// colour in by the sky's brightness. The colour keeps the top six bits of each channel.
    /// </summary>
    // orig: CreateSkyColor_ (d6spoke.c); eax its red and green (no caller reads it)
    public void CreateSkyColor(int from, int to, int step, int steps)
    {
        var (r0, g0, b0) = SkyColors(from);
        var (r1, g1, b1) = SkyColors(to);
        var r = r0 + (step * (r1 - r0) / steps);
        var g = (step * (g1 - g0) / steps) + g0;
        var b = (step * (b1 - b0) / steps) + b0;
        if (FogPercent != 0)
        {
            var weight = 384 * (SkyPercent - 128) / 127;
            var total = weight + 128;
            r = ((((FogColor >> 16) & 0xFF) << 7) + (weight * r)) / total;
            g = ((((FogColor >> 8) & 0xFF) << 7) + (weight * g)) / total;
            b = (((FogColor & 0xFF) << 7) + (weight * b)) / total;
        }
        SkyColor = ((r << 16) + (g << 8) + b) & 0xFCFCFC;
    }

    /// <summary>
    /// The fade colour from a sky colour: by day (<see cref="SkyColorPercent"/> 128) at half its saturation and its whole value, by night (255) at its whole saturation and
    /// half its value; a colour left without saturation becomes a grey.
    /// </summary>
    // orig: CreateFadeColor_ (d6spoke.c)
    public void CreateFadeColor(int color)
    {
        var dim = (float)(HalfD - ((PercentCeiling - SkyColorPercent) * OneOver255));
        if (0 > dim)
        {
            dim = 0f;
        }
        else if (dim > Half)
        {
            dim = Half;
        }
        var saturate = (float)(dim + HalfD);
        if (saturate < Half)
        {
            saturate = Half;
        }
        else if (saturate >= 1f)                       // the original compares the float's bits as integers: the same for a positive float
        {
            saturate = 1f;
        }
        var hsv = Hsv.FromRgb((byte)(color >> 16), (byte)(color >> 8), (byte)color);
        var s = (float)(hsv.S * (double)saturate);
        var h = 0 < s ? hsv.H : Hsv.Undefined;
        var v = (float)((1.0 - dim) * hsv.V);
        var (r, g, b) = Hsv.ToRgb(new HsvColor(h, s, v));
        FadeColor = (r << 16) + (g << 8) + b;
    }

    /// <summary>
    /// The distances over which the world's light fades and the far plane: under water from nothing to the view distance; outdoors from 8,136 by day (1,024 by night)
    /// to nearly all of the view distance by day (80 % of it by night), a fog pulling both in. Sets the terrain's light adjustment to 0.
    /// </summary>
    // orig: SetSkyFade_ (d6spoke.c); StarsSetColors_ (the stars' colours) and SetWorldFadeOff_ (the light tables from these two distances) are drawing
    public void SetSkyFade(bool underwater)
    {
        LightAdjust = 0;
        var view = ViewDistance << 10;
        if (underwater)
        {
            LightFullOff = 0f;
            LightFadeOff = view;
            YonDistance = view;
            return;
        }
        var day = (PercentCeiling - SkyPercent) * (PercentCeiling - FogPercent) / PercentCeiling;
        var full = (7 * 1024 * day / 128) + 1024;
        var fogShare = FogPercent * (full / 2) / PercentCeiling;
        var near = view * NearShare;
        var fade = ((view - near) * day * OneOver128) + near;
        LightFadeOff = (float)fade;
        var faded = LightFadeOff - (fade * Half * FogPercent * OneOver255F);
        LightFadeOff = (float)faded;
        var limit = (float)(faded * Half);
        full -= fogShare;
        LightFullOff = (double)full > limit ? limit : full;
        YonDistance = view;
    }

    // the minutes since `hour` o'clock of a clock hhmm, in the unsigned arithmetic of the original
    private static int Minutes(uint clock, int hour) => (int)(((clock / 100) - (uint)hour) * 60 + (clock % 100));

    // the colours and percents the palettes were faded with
    private void Remember() => Last = (SkyColor, SkyPercent, SkyColorPercent, FogColor, FogPercent);
}
