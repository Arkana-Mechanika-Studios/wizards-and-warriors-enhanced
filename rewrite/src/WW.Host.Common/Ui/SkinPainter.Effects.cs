using WW.HostApi;

namespace WW.Host.Common.Ui;

// The original's screen changes, drawn by our renderer and timed as the original's code times them (menu.c). Each runs only with Effects on (the host's
// window); the screen tour's and the tests' pictures show the screens at rest.
// - A building's entry from the hub (WipeUp_, called by every building's Init*_ with gWipeX, gWipeY: the pointer at the hub's click): the building's
//   backdrop and keeper show in a rectangle that grows from 18 x 18 at the click to the town's view part, (100, 0) to (540, 374), in 48 steps, the hub
//   around it; then the whole new screen.
// - Leaving the main menu by START THE GAME (FadeOut_ in Deep6Main_): 32 steps, each a presented picture, taking one level off each 5-6-5 colour (two off
//   green's six bits), so the menu goes to black.
// - The hub's first picture after it (TownBuild_ calls FadeIn_ while gFadeInFlag is set): 8 steps, each a presented picture, of 0/8 to 7/8 of its colours,
//   then the whole picture.
// The fades' steps are paced by time (FadePassMs), not one a painting: a painting comes each refresh of the display, so a 144 Hz display faded 2.4 times as
// fast as 60 Hz (original-register.md 8.20).
// orig: WipeUp_, FadeOut_, FadeIn_ (menu.c)
internal sealed partial class SkinPainter
{
    // WipeUp_(gWipeX, gWipeY, 18, 18) inside gMyClip (100, 540, 0, 374): 48 passes, each widening the rectangle by 1/48 (a float of the EXE's data) of the
    // distance from its first place to each side of the clip
    private const int WipeSteps = 48, WipeFirstSize = 18;
    private const int WipeLeft = TownViewLeft, WipeTop = TownViewTop, WipeRight = TownViewLeft + TownViewWidth, WipeBottom = TownViewTop + TownViewHeight;
    private const float WipeShare = 1f / WipeSteps;

    // UNCERTAIN: a pass is Screen_UpdateArea_ and delay_(1) (Sleep(1)); with the card's timer at the system's finest period (D3DTimer_Create_ asks for it)
    // Windows ends a Sleep(1) on the next 1 ms tick after at least 1 ms, so a pass takes about 2 ms: the wipe lasts about 0.1 s. Not measured on the original.
    private const float WipeStepMs = 2f;

    // FadeOut_: 32 passes of Card_InitScene_ ... Card_CompleteScene_ (a presented picture each) and delay_(1); FadeIn_: 8 passes, a presented picture each
    private const int FadeOutSteps = 32, FadeInSteps = 8;

    // UNCERTAIN: a fade's pass is one presented picture and the original paces nothing more (delay_(1)); a pass is taken as one refresh of a 60 Hz display,
    // the look the fades had on such a display before they were paced (0.53 s to black, 0.13 s from black). Not measured on the original.
    private const double FadePassMs = 1000.0 / 60;

    private double _wipeStart;                                         // the effects' clock at the wipe's first painting (new: Tools 1, was a stopwatch of its own)
    private Shown? _wipeFrom;                                          // the hub the building grows over while the wipe runs
    private (int Left, int Top, int Right, int Bottom)[] _wipeRects = [];
    private int _fadeOutStep = -1, _fadeInStep = -1;                   // the step painted last; -1 none
    private double _fadeFrom = double.NaN;                             // the wall's milliseconds at the fade's first painting; NaN before it

    /// <summary>
    /// The wall's milliseconds the wipe and the fades are paced by (the painter's own stopwatch; the tests give their own, so that a slow painting under a
    /// loaded machine does not run the wipe out before its first picture is checked).
    /// </summary>
    public Func<double>? EffectsClockMs { get; init; }

    // the effects' clock now
    // new: Tools 1 (2026-12-04): one clock for the wipe and the fades
    private double EffectsNow() => EffectsClockMs?.Invoke() ?? _clock.Elapsed.TotalMilliseconds;

    /// <summary>The original's screen changes are drawn (a building's wipe, the main menu's fade to black, the hub's fade from black): the host's window only.</summary>
    public bool Effects { get; set; }

    /// <summary>The next paintings fade the screen to black (START THE GAME in the main menu), one step a painting.</summary>
    public void FadeOut() => (_fadeOutStep, _fadeFrom) = (Effects ? 0 : -1, double.NaN);

    /// <summary>A fade to black has steps left to paint.</summary>
    public bool FadingOut => _fadeOutStep is >= 0 and < FadeOutSteps;

    /// <summary>The next screen painted fades in from black (the hub after the main menu), one step a painting.</summary>
    public void FadeInNext() => (_fadeOutStep, _fadeInStep, _fadeFrom) = (-1, Effects ? 0 : -1, double.NaN);

    // the building's entry from the hub: true while the wipe runs and this painting drew the hub with the building's backdrop growing over it
    private bool Wipe(ICanvas canvas, UiPlacement place, ScreenKind kind, Shown shown, (int X, int Y) at)
    {
        if (Effects && _wipeFrom is null && kind is ScreenKind.Building or ScreenKind.Inn && _under is { Name: nameof(ScreenKind.TownHub) } hub)
        {
            (_wipeFrom, _wipeRects, _wipeStart) = (hub, WipeRects(at.X, at.Y), EffectsNow());
        }
        var step = (int)((EffectsNow() - _wipeStart) / WipeStepMs);
        if (_wipeFrom is not { } from || step >= WipeSteps)
        {
            _wipeFrom = null;
            return false;
        }
        Paint(canvas, place, from, (-1, -1));
        _clip = _wipeRects[step];
        Back(canvas, place, shown);
        _clip = null;
        return true;
    }

    // the rectangles WipeUp_ shows in turn (Screen_UpdateArea_ before each widening), from 18 x 18 at the click; its single floats and chopped corners
    internal static (int Left, int Top, int Right, int Bottom)[] WipeRects(int clickX, int clickY)
    {
        float x = clickX, y = clickY, width = WipeFirstSize, height = WipeFirstSize;
        var left = (clickX - WipeLeft) * WipeShare;
        var wider = left + ((WipeRight - (clickX + WipeFirstSize)) * WipeShare);
        var up = (clickY - WipeTop) * WipeShare;
        var taller = up + ((WipeBottom - (clickY + WipeFirstSize)) * WipeShare);
        var rects = new (int, int, int, int)[WipeSteps];
        for (var i = 0; i < WipeSteps; i++)
        {
            rects[i] = ((int)x, (int)y, (int)x + (int)width, (int)y + (int)height);
            (x, width, y, height) = (x - left, width + wider, y - up, height + taller);
            x = (int)x < WipeLeft ? WipeLeft : x;
            width = (int)x + (int)width > WipeRight ? WipeRight - x : width;
            y = (int)y < WipeTop ? WipeTop : y;
            height = (int)y + (int)height > WipeBottom ? WipeBottom - y : height;
        }
        return rects;
    }

    // the fades' step over everything painted (the pointer is drawn over it after, as the original's MouseDrawToScreen_ draws it on the screen)
    private void Fade(ICanvas canvas)
    {
        if (FadingOut)
        {
            // FadeOut_: each pass takes 1 off the red and blue levels (of 31) and 2 off green's (of 63), down to 0; the first painting shows the first pass
            var step = _fadeOutStep = Math.Min(FadeOutSteps, 1 + FadePasses());
            var (red, green) = ((byte)Math.Min(255, step * 255 / 31), (byte)Math.Min(255, 2 * step * 255 / 63));
            canvas.Subtract(0, 0, canvas.Width - 1, canvas.Height - 1, (red, green, red));
        }
        else if (_fadeInStep >= 0)
        {
            // FadeIn_: pass s shows (level * s) >> 3 of each colour, s from 0 to 7, then the picture itself
            _fadeInStep = FadePasses();
            if (_fadeInStep >= FadeInSteps)
            {
                _fadeInStep = -1;
                return;
            }
            canvas.Dim(0, 0, canvas.Width - 1, canvas.Height - 1, _fadeInStep / (float)FadeInSteps);
        }
    }

    // the fade's passes due since its first painting (0 at that painting), one each FadePassMs of the wall's time
    private int FadePasses()
    {
        var now = EffectsNow();
        _fadeFrom = double.IsNaN(_fadeFrom) ? now : _fadeFrom;
        return (int)(((now - _fadeFrom) / FadePassMs) + 1e-6);           // a painting a refresh after the last is its pass, not a rounding short
    }
}
