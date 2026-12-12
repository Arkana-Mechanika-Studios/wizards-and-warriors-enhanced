using WW.Host.Common.Ui;
using WW.Runner.Assets;
using WW.TestSupport;

namespace WW.Host.Common.Tests;

/// <summary>
/// A translated tooltip in letters the game's own font has no glyph for (Cyrillic "Настройки", GitHub issue #1) must not stop the program in any
/// text mode: the game's letters draw what the font has, HD draws the characters.
/// </summary>
// new: no original counterpart
[Collection("tours")]
public sealed class CyrillicTooltipTests
{
    [Fact]
    public void ATooltipInLettersTheGameFontLacksDrawsInEveryTextMode()
    {
        if (TourFixture.Folders(out var why) is not { } folders)
        {
            TestSettings.NotRun($"NOT RUN: the tooltips' tour needs {why}");
            return;
        }
        var translated = new Dictionary<string, Dictionary<string, string>> { ["TownHub"] = new() { ["GameOptions"] = "Настройки" } };
        var skin = Skin.Classic.WithTranslatedNames(translated, "translation.json", _ => { });
        var canvas = new FramebufferCanvas(new Framebuffer(1280, 720));
        var shown = 0;
        foreach (var mode in new[] { TextMode.Hd, TextMode.HdOriginal, TextMode.Original })
        {
            var painter = new SkinPainter(new SkinPictures(skin, new InterfaceAssets(folders.Files)) { Report = false })
            {
                Report = [], Written = [], TooltipDelayMs = 0, KeepsElements = true, TextMode = mode,
            };
            foreach (var stop in TourFixture.Stops(folders.Files, folders.Fixtures).Where(s => s.World is null))
            {
                painter.Report!.Clear();
                painter.Screen(stop.Frame, canvas, 1, null, stop.Members, stop.Values);
                foreach (var e in painter.Report!.ToList().Where(e => e.Command == "GameOptions"))
                {
                    var at = painter.Placement!.ToCanvas((e.Left + e.Right) / 2f, (e.Top + e.Bottom) / 2f);
                    painter.Screen(stop.Frame, canvas, 1, at, stop.Members, stop.Values);
                    if (painter.TooltipShown is { Text: "Настройки" })
                    {
                        shown++;
                    }
                }
            }
        }
        Assert.True(shown >= 3, $"the translated tooltip was shown {shown} times");
    }
}
