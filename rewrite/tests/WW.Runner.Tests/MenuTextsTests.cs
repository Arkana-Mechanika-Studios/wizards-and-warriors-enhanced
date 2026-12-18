using System.Text.RegularExpressions;
using WW.Core.RuleSets;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// Our own words in the game's window all come from <see cref="MenuTexts"/>: with a translation that marks every key, every word the menus, the settings
/// pages, their lines and the options book's page of ours draw is marked (only numbers are left: every key's name is a key too), so no text
/// of ours can be missed by a translation; and the English table has a text for every key.
/// </summary>
// new: a pseudo-translation check of MenuTexts; replaces nothing in the original
public sealed partial class MenuTextsTests
{
    // a translation that gives every key "<key>"
    private static readonly MenuTexts Marked = MenuTexts.Translated(MenuTexts.EnglishTable.Select(p => KeyValuePair.Create(p.Key, $"<{p.Key}>")), "marked",
        _ => Assert.Fail("a key of the table is unknown"));

    /// <summary>Every key has an English text, and every key is in a section (its first part).</summary>
    [Fact]
    public void EveryKeyHasItsEnglish()
    {
        Assert.All(MenuTexts.EnglishTable, p => Assert.False(string.IsNullOrWhiteSpace(p.Value), p.Key));
        Assert.All(MenuTexts.EnglishTable.Keys, k => Assert.Matches(@"^(settings|keys|menus|book|launcher|notice|pouch|rules|item|panel|mp)\.", k));
        Assert.Equal(MenuTexts.EnglishTable.Count, Marked.Given.Count);
    }

    /// <summary>The main and in-game menus, every settings page (with the game's rules row) and the menu's lines draw only translated words.</summary>
    [Fact]
    public void TheMenusAndSettingsDrawOnlyTranslatedWords()
    {
        var frames = new MenuFrames(MenuScreens.Default);
        AllMarked(frames.Frame(ListMenu.Main(true, true, true, Marked)));
        AllMarked(frames.Frame(ListMenu.InGame(true, Marked)));
        var menu = new SettingsMenu(new GameSettings(), new Game(), Marked);
        for (var page = 0; page < SettingRows.Pages.Count; page++)
        {
            menu.Do(MenuCommand.Tab, page);
            AllMarked(frames.Frame(menu));
            for (var row = 0; row < menu.Rows.Count; row++)
            {
                // every value a row steps through, and the line of each row
                for (var step = 0; step < 12 && menu.Rows[row].KeyAction is null && menu.Rows[row].Id != "rulesForThisGame"; step++)
                {
                    menu.Do(MenuCommand.Increase, row);
                    AllMarked(frames.Frame(menu));
                }
                menu.Hover(row);
                AllMarked(frames.Frame(menu));
            }
        }
        // the lines: a key row waiting for its key, the look switched, applied with a restart row changed, the rules asked and kept
        menu.Do(MenuCommand.Tab, SettingRows.Pages.ToList().IndexOf("Keys"));
        menu.Do(MenuCommand.Increase, 0);
        AllMarked(frames.Frame(menu));
        menu.Press(MenuKey.Back);
        menu.LookChanged(new GameSettings().LookToggled());
        Assert.StartsWith("<settings.notice.look>", menu.Line);
        menu.Do(MenuCommand.Tab, 0);
        menu.Do(MenuCommand.Increase, SettingRowIndex(menu, "verticalSync"));
        menu.Do(MenuCommand.Apply, 0);
        Assert.Equal("<settings.notice.appliedRestart>", menu.Line);
        menu.Do(MenuCommand.Tab, SettingRows.Pages.ToList().IndexOf("Gameplay"));
        menu.Do(MenuCommand.Increase, SettingRowIndex(menu, "rulesForThisGame"));
        Assert.Equal("<settings.notice.askRules>", menu.Line);
        menu.Press(MenuKey.Down);
        Assert.Equal("<settings.notice.rulesKept>", menu.Line);
    }

    /// <summary>The options book's page of ours draws its tab, labels and word choices from the table.</summary>
    [Fact]
    public void TheOptionsBooksPageOfOursDrawsTranslatedWords()
    {
        if (TestSettings.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: the options book needs WW_GAME_DIR");
            return;
        }
        var book = new OptionsScreen(new GameSettings(), new FolderGameFiles(game), page: ClassicOptionsBook.OurPage, keyScreen: 0, canReset: false, Marked);
        var frame = book.Turn(0, 0, PointerButtons.None, 45, null);
        var texts = frame.ElementSpan.ToArray().Select(e => frame.TextOf(e).ToString()).Where(t => t.Length > 0).ToList();
        Assert.Contains("<book.title>", texts);
        Assert.Contains("<book.row.windowSize>", texts);
        Assert.Contains("<book.row.mouseSpeed>", texts);
        Assert.Contains("<book.value.interface.sharp>", texts);
        Assert.DoesNotContain(texts, t => t is "Window size" or "Off" or "On" or "Sharp" or "display");
    }

    /// <summary>The options book's key list draws each key box's key names from the table (<c>book.key.*</c>), none in the original's English.</summary>
    [Fact]
    public void TheOptionsBooksKeyListDrawsTranslatedKeyNames()
    {
        if (TestSettings.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: the options book needs WW_GAME_DIR");
            return;
        }
        for (var screen = 0; screen <= ClassicOptionsBook.LastKeyScreen; screen++)
        {
            var book = new OptionsScreen(new GameSettings(), new FolderGameFiles(game), page: ClassicOptionsBook.KeyboardPage, keyScreen: screen, canReset: false, Marked);
            var frame = book.Turn(0, 0, PointerButtons.None, 45, null);
            var boxes = frame.ElementSpan.ToArray().Where(e => e.Command == (int)OptionsCommand.KeyBox).Select(e => frame.TextOf(e).ToString()).ToList();
            Assert.NotEmpty(boxes);
            Assert.DoesNotContain(boxes, b => b.Contains("NUMPAD", StringComparison.Ordinal) || b.Contains("CTRL", StringComparison.Ordinal));
            Assert.All(boxes.Where(b => b.Contains('<')), b => Assert.All(b.Split(", "), part => Assert.Matches(@"^<book\.key\.[^>]+>$", part)));
            if (screen == 0)
            {
                Assert.Contains("<book.key.Keypad 8>, <book.key.Up>", boxes);
            }
        }
    }

    // every text of a frame is a marked one (a chord's modifiers and key each marked: "<keys.modifier.alt>+<keys.key.T>"), or numbers, joined by ", "
    private static void AllMarked(ScreenFrame frame)
    {
        foreach (ref readonly var e in frame.ElementSpan)
        {
            var text = frame.TextOf(e).ToString();
            Assert.True(text.Length == 0 || text.Split(", ").All(part => Allowed().IsMatch(part)), $"\"{text}\" is not from the table");
        }
    }

    [GeneratedRegex(@"^(<[^>]+>( \*)?|<[^>]+>(\+<[^>]+>)*|[0-9 .x]+)$")]
    private static partial Regex Allowed();

    private static int SettingRowIndex(SettingsMenu menu, string id) => menu.Rows.ToList().FindIndex(r => r.Id == id);

    // a game whose rules can be switched
    private sealed class Game : IGameRules
    {
        public GameRules Rules => GameRules.Classic;

        public string? RulesRefusal(MenuTexts? texts = null) => null;

        public string SwitchRules(RulePreset preset, MenuTexts? texts = null) => (texts ?? MenuTexts.English).Of("settings.rules.switched", preset.ToString(), "1", "x");
    }
}
