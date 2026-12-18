using WW.Runner.Menus;

namespace WW.Host.Common;

/// <summary>
/// The words and letters the tour's pictures are drawn in: a language pack (its letters and pictures) and our own menus' words in it over the player's
/// translation (<c>--menu-pictures</c> with a pack chosen).
/// </summary>
/// <param name="Language">The language pack.</param>
/// <param name="Texts">Our own words in it.</param>
// new: v14e (the sweep of a pack's menus)
internal sealed record TourWords(Languages.LanguageOverlay Language, MenuTexts Texts);
