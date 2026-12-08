using System.Numerics;

namespace WW.Host.Common.Gpu;

/// <summary>
/// The fog's 16 colour tables as the original keeps them from frame to frame (<see cref="PixelFog"/>): a new fade colour or percent is not taken at once. Each frame
/// of the original (45 ms) one quarter of one table is built anew, the tables in order from the nearest, so a change reaches the farthest table in 64 frames
/// (about 3 seconds); a change that comes while the tables are being built waits until they are done, then they are built again for it. The quarter of a table is
/// a quarter of the 65,536 5-6-5 colours (by value: the reds 0 to 7 first, then 8 to 15, and so on), so for four frames a table is new for the dark reds and old for
/// the rest. A table's fog is the fade colour (rgb) and the percent / 255 (a), as <see cref="Atmosphere.Look.FogColour"/>. The world shader (world.hlsl, Fogged)
/// reads <see cref="Table"/> and <see cref="Building"/>.
/// </summary>
// orig: Pix_ChangePixTables_ (pixcolor.c); a change of colour or percent starts the build at table 0 (s_pixCalc_ACTIVE 1), or, while one runs,
// is kept for after it (s_pixCalc_nextFC, s_pixCalc_nextP; ACTIVE 2)
// orig: Pix_NormalChanges_ (pixcolor.c); each frame the colours startVal .. endVal (0x4000 a step) of table curTable, then the next table; when
// the last is done the colour becomes the last one, and a kept change starts
// C: the forced changes (into or out of the water: Pix_ForcedChanges_, four whole tables a frame) are taken at once here
internal sealed class FogTables
{
    /// <summary>The 5-6-5 colours of one table.</summary>
    public const int Colours = 0x10000;

    // a frame of the original, and the most frames one call makes up (two whole builds: a change and the one kept after it)
    private const uint FrameMs = 45;
    private const int MostSteps = 2 * PixelFog.Tables * 4;
    private const int Quarter = 0x4000;

    private readonly Vector4[] _tables = new Vector4[PixelFog.Tables];
    private Vector4 _last;                                       // s_lastFadeColor, s_lastPerc: what the tables were last finished with
    private Vector4 _building;                                   // s_pixCalc_curFC, s_pixCalc_curP
    private Vector4? _next;                                      // s_pixCalc_nextFC, s_pixCalc_nextP (ACTIVE 2)
    private bool _active;
    private int _table, _built;                                  // s_pixCalc_curTable; the colours of it already built (startVal)
    private uint? _timeMs;

    /// <summary>Table <paramref name="t"/>'s fog as last built (for the table being built, that of its colours from <see cref="Building"/>'s Built on).</summary>
    public Vector4 Table(int t) => _tables[t];

    /// <summary>The table being built (-1 for none), the fog it is being built with, and how many of its colours (from 0) are built.</summary>
    public (int Table, Vector4 Fog, int Built) Building => _active ? (_table, _building, _built) : (-1, default, 0);

    /// <summary>
    /// Brings the tables to the scene's time <paramref name="timeMs"/> with the frame's fog <paramref name="fog"/>: one step a 45 ms frame since the last call
    /// (none for the same time); the first call, a time going back, or <paramref name="atOnce"/> sets every table at once.
    /// </summary>
    public void Advance(uint timeMs, Vector4 fog, bool atOnce = false)
    {
        if (_timeMs is not { } last || timeMs < last || atOnce)
        {
            Array.Fill(_tables, fog);
            (_last, _active, _next, _timeMs) = (fog, false, null, timeMs);
            return;
        }
        var steps = (int)Math.Min((timeMs - last) / FrameMs, MostSteps);
        _timeMs = last + ((uint)steps * FrameMs);
        for (var s = 0; s < steps; s++)
        {
            Change(fog);
            Step();
        }
    }

    // Pix_ChangePixTables_ (not forced): a new colour or percent starts a build, or waits for the running one
    private void Change(Vector4 wanted)
    {
        if (wanted == _last)
        {
            return;
        }
        if (_active)
        {
            _next = wanted;
            return;
        }
        (_building, _active, _table, _built) = (wanted, true, 0, 0);
    }

    // Pix_NormalChanges_: a quarter of the current table; a finished build becomes the last, and a kept change starts
    private void Step()
    {
        if (!_active)
        {
            return;
        }
        _built += Quarter;
        if (_built < Colours)
        {
            return;
        }
        _tables[_table] = _building;
        (_table, _built) = (_table + 1, 0);
        if (_table < PixelFog.Tables)
        {
            return;
        }
        (_last, _active) = (_building, false);
        if (_next is { } next)
        {
            _next = null;
            Change(next);
        }
    }
}
