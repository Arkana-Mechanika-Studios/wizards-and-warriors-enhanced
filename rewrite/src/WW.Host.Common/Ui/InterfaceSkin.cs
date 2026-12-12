using WW.Runner.Assets;

namespace WW.Host.Common.Ui;

/// <summary>
/// Gives a drawing its skin: the classic skin, a replacement skin's file laid over it (<c>--skin FILE</c>), or none (<c>--skin plain</c>: the plain
/// drawing), resolved against a game folder, scaled as the display settings say.
/// </summary>
// new: no original counterpart
internal static class InterfaceSkin
{
    /// <summary>The <c>--skin</c> value that keeps the plain drawing.</summary>
    public const string Plain = "plain";

    /// <summary>
    /// Sets <paramref name="drawing"/>'s skin from <paramref name="skinFile"/> (null: the classic one) over the game folder <paramref name="files"/>, scaled and
    /// lettered as <paramref name="display"/> says, its screen changes paced by <paramref name="effectsClockMs"/> where given (a scripted run's), else by
    /// its own stopwatch; returns the drawing. <paramref name="translation"/>, when given, is the player's translation, whose tooltip names it takes
    /// (<see cref="Skin.WithTranslatedNames"/>; its problems go to the console, as the settings file's do); <paramref name="language"/>, the language pack the
    /// texts are drawn in (its tooltip names over the translation's).
    /// </summary>
    public static IWalkDrawing Attach(IWalkDrawing drawing, IGameFiles files, string? skinFile, Runner.Menus.DisplaySettings display, Func<double>? effectsClockMs = null,
        Translation? translation = null, Languages.LanguageOverlay? language = null)
    {
        if (skinFile == Plain)
        {
            drawing.Skin = null;
            return drawing;
        }
        var skin = skinFile is null ? Skin.Classic : Skin.Load(skinFile, Skin.Classic);
        skin = translation is null ? skin : skin.WithTranslatedNames(translation.Tooltips, Translation.FileName, Console.WriteLine);
        skin = language is null ? skin : skin.WithTranslatedNames(language.Tooltips, language.Pack.Path, Console.WriteLine);    // the pack's names win
        drawing.Skin = new SkinPainter(new SkinPictures(skin, new InterfaceAssets(files) { AddedGlyphs = language?.Glyphs }))
        {
            Scaling = ScalingOf(display.UiScaling), TextMode = TextModeOf(display.Text), EffectsClockMs = effectsClockMs, Language = language,
            AmberStamina = AmberStaminaOf(display),
        };
        return drawing;
    }

    /// <summary>
    /// The settings a skin's drawing follows, live: the scaling, the text's lettering, the town's view, the side bands, the tooltips and their delay, the help
    /// cursors, the stamina bar's colour.
    /// </summary>
    public static void Apply(SkinPainter? painter, Runner.Menus.GameSettings settings)
    {
        if (painter is null)
        {
            return;
        }
        painter.Scaling = ScalingOf(settings.Display.UiScaling);
        painter.TextMode = TextModeOf(settings.Display.Text);
        painter.WideTown = settings.Display.TownView == "edges";
        painter.BlurredBands = settings.Display.SideBands == "blurred";
        painter.Tooltips = settings.Interface.Tooltips;
        painter.TooltipDelayMs = settings.Interface.TooltipDelay;
        painter.HelpCursors = settings.Gameplay.HelpCursors;
        painter.AmberStamina = AmberStaminaOf(settings.Display);
    }

    /// <summary>The stamina's bar is amber in the enhanced look only: the original's look and a custom one (the original's, changed) keep its blue.</summary>
    public static bool AmberStaminaOf(Runner.Menus.DisplaySettings display) => display.InterfaceLook == Runner.Menus.InterfaceLooks.Enhanced;

    /// <summary>The text mode a settings value names (<c>hd</c>, <c>hdOriginal</c> or <c>original</c>; anything else: HD, the default).</summary>
    public static TextMode TextModeOf(string value) => value switch
    {
        "original" => TextMode.Original,
        "hdOriginal" => TextMode.HdOriginal,
        _ => TextMode.Hd,
    };

    /// <summary>The scaling a settings value names (<c>sharp</c>, <c>smooth</c>, <c>integer</c> or <c>fsr</c>; anything else: sharp, the default).</summary>
    public static UiScaling ScalingOf(string value) => value switch
    {
        "smooth" => UiScaling.Smooth,
        "integer" => UiScaling.Integer,
        "fsr" => UiScaling.Fsr,
        _ => UiScaling.Sharp,
    };
}
