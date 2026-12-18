namespace WW.Host.Common.Ui;

// A request over the running world leaves the world's view showing under it (v19c).
// orig: MsgReqWindow_ (msgreq.c): the request window saves and draws only its own area
internal sealed partial class SkinPainter
{
    // integer scaling leaves rows above and below the panels: a border in the screen's background, the 3D view between
    private static void Borders(ICanvas canvas, UiPlacement place, (byte R, byte G, byte B) background)
    {
        if (place.Border >= 1)
        {
            var border = (int)MathF.Ceiling(place.Border);
            canvas.Fill(0, 0, canvas.Width - 1, border - 1, background);
            canvas.Fill(0, canvas.Height - border, canvas.Width - 1, canvas.Height - 1, background);
        }
    }

    /// <summary>
    /// The drawing draws the world's view under a request opened over the world (its frame's scene is the world's: v19c, the play test's host saw its view black
    /// under its wipe-out notice). The original's request window leaves the screen around it as it was (MsgReqWindow_ saves only its own area), and in a
    /// network game its turn runs the world frame behind it (YNReqSpoke_, D6WarnSpoke_: ProcessLoopCycle_ with the player's own view).
    /// </summary>
    // orig: D6WarnSpoke_, YNReqSpoke_, MsgReqWindow_ (msgreq.c)
    public bool WorldUnder { get; set; }

    /// <summary>The last screen painted was a request over the world with the world's view left to show under it (<see cref="WorldUnder"/>).</summary>
    public bool OverTheWorld { get; private set; }

    // a screen's background: a request over the world with the world's view drawn under it (WorldUnder) leaves the canvas clear where the world shows,
    // as the world's interface leaves it (World), so the view shows through; else the screen's background under everything
    private void Background(ICanvas canvas, UiPlacement place, HostApi.ScreenKind kind, (byte R, byte G, byte B) background)
    {
        OverTheWorld = WorldUnder && kind == HostApi.ScreenKind.Request && _under is null && _lastWorld is not null;
        if (OverTheWorld)
        {
            Borders(canvas, place, background);
        }
        else
        {
            canvas.Clear(background);
        }
    }
}
