using WW.Runner.Menus;

namespace WW.Runner.Tests;

/// <summary>
/// The settings' window size ("1280 x 720") and smoothing ("4x") are texts of the translation (settings.value.size, settings.value.times), not
/// written by the code: a translation whose font draws the Latin "x" as another letter can give its own sign (GitHub issue #1).
/// </summary>
// new: tests MenuTexts' settings.value.size and settings.value.times as SettingRows and OptionsScreen use them
public sealed class SettingsValueTextTests
{
    [Fact]
    public void TheSizeAndTimesSignsComeFromTheTranslation()
    {
        var english = MenuTexts.English;
        Assert.Equal("1280 x 720", english.Of("settings.value.size", "1280", "720"));
        Assert.Equal("4x", english.Of("settings.value.times", "4"));
        var translated = MenuTexts.Translated(new Dictionary<string, string> { ["settings.value.size"] = "{0} * {1}", ["settings.value.times"] = "{0}*" }, "test", _ => { });
        Assert.Equal("1280 * 720", translated.Of("settings.value.size", "1280", "720"));
        Assert.Equal("4*", translated.Of("settings.value.times", "4"));
    }
}
