using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using WW.Host.Common.Languages;
using WW.Host.Common.Packs;
using WW.Host.Common.Ui;
using WW.Localization;
using WW.Runner.Menus;

namespace WW.Host.Common.Tests;

/// <summary>
/// Our own words as a language pack's <c>ww:</c> keys: every one a valid key of its own, written as Fluent and
/// read back as it was; the repository's English <c>ww.ftl</c> equal to the table; a pack's words laid over a <c>translation.json</c>'s (the pack wins) and
/// over the English, key names and arguments included; the template, the check and the pseudo-language over every one of them; the draw side recognising
/// an English text of ours but not a lone letter; and the log of what still showed English.
/// </summary>
// new: tests of OwnTexts, MenuTexts.Over and LanguageOverlay.Untranslated; replaces nothing in the original
public sealed partial class OwnTextsTests
{
    [GeneratedRegex(@"\{([0-9])\}")]
    private static partial Regex Hole();

    /// <summary>Every text of ours is a key of its own (a valid Fluent id, none shared with another key or a tooltip's), its arguments {0}, {1} ... in order.</summary>
    [Fact]
    public void EveryTextOfOursHasAKeyOfItsOwn()
    {
        var keys = OwnTexts.English().Select(t => t.Key).ToList();
        Assert.Equal(MenuTexts.EnglishTable.Count, keys.Count);
        Assert.All(keys, k => Assert.StartsWith("ww:", k, StringComparison.Ordinal));
        Assert.Empty(KeyMangling.Collisions(keys.Concat(TooltipKeys.English().Select(t => t.Key))));
        Assert.Contains("ww:keys.key.left-shift", keys);
        Assert.Contains("ww:keys.key.semicolon", keys);
        Assert.Contains("ww:keys.key.f12", keys);
        Assert.Contains("ww:keys.key.keypad-plus", keys);
        foreach (var (key, english) in OwnTexts.English())
        {
            var holes = Hole().Matches(english).Select(m => int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).ToList();
            Assert.True(holes.SequenceEqual(Enumerable.Range(0, holes.Count)), $"{key}: its arguments are not {{0}}, {{1}} ... in order: {english}");
        }
    }

    /// <summary>Every text of ours written as Fluent (as the template writes it) is read back as its English, its arguments where they were.</summary>
    [Fact]
    public void EveryTextOfOursComesBackFromItsFluent()
    {
        var ftl = string.Concat(OwnTexts.English().Select(t => FtlSource.Write(KeyMangling.ToFluentId(t.Key), GameTextFormat.ToFluent(t.Key, t.English)) + "\n"));
        var pack = LanguagePack.Load("en", "English", [("text/en/ww.ftl", () => ftl)]);
        Assert.Empty(pack.Problems);
        var words = OwnTexts.Translated(pack.Localizer);
        Assert.Equal(MenuTexts.EnglishTable.Count, words.Count);
        Assert.All(MenuTexts.EnglishTable, p => Assert.Equal(p.Value, words[p.Key]));
    }

    /// <summary>
    /// The repository's English of our texts (<c>src/WW.Host.Common/Languages/ww.ftl</c>) is the table's, as the template writes it: what a translator starts
    /// from. <c>WW_WRITE_OWN_TEXTS=1</c> writes it anew.
    /// </summary>
    [Fact]
    public void TheRepositorysEnglishFtlIsTheTable() => RepositoryFtl();

    private static void RepositoryFtl([CallerFilePath] string source = "")
    {
        var path = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "..", "..", "src", "WW.Host.Common", "Languages", TranslatorTemplate.OwnFile));
        var text = OwnTexts.Ftl();
        if (Environment.GetEnvironmentVariable("WW_WRITE_OWN_TEXTS") == "1")
        {
            File.WriteAllText(path, text, new UTF8Encoding(false));
        }
        Assert.True(File.Exists(path), $"{path} is missing: write it with WW_WRITE_OWN_TEXTS=1");
        Assert.Equal(text, File.ReadAllText(path).ReplaceLineEndings("\n"));
    }

    /// <summary>
    /// A pack's words are laid over a <c>translation.json</c>'s and the English: a key both give shows the pack's, a key only the file gives the file's, a key
    /// neither gives its English; a key name and a chord in the pack's words; an argument filled where the pack put it; each translated text said.
    /// </summary>
    [Fact]
    public void APacksWordsWinOverTranslationJsonsAndTheEnglish()
    {
        var pack = LanguagePack.Load("ru", "Test", [("text/ru/ww.ftl", () => """
            ww-menus-main-continue = Продолжить
            ww-keys-key-f1 = Ф1
            ww-keys-key-left-shift = Левый Shift
            ww-keys-modifier-alt = Альт
            ww-settings-notice-presskey = Клавиша для «{ $arg0 }» (Escape: отмена)
            """)]);
        Assert.Empty(pack.Problems);
        var json = MenuTexts.Translated([new("menus.main.continue", "Ghjljk;bnm"), new("menus.main.newGame", "Yjdfz buhf")], "test", _ => Assert.Fail("unknown key"));
        var said = new List<string>();
        var texts = json.Over(OwnTexts.Translated(pack.Localizer), said.Add);
        Assert.Equal("Продолжить", texts["menus.main.continue"]);
        Assert.Equal("Yjdfz buhf", texts["menus.main.newGame"]);
        Assert.Equal("Load", texts["menus.main.load"]);
        Assert.Equal("Ф1", SettingRows.KeyName("F1", texts));
        Assert.Equal("Левый Shift", SettingRows.KeyName("Left Shift", texts));
        Assert.Equal("Альт+T", SettingRows.KeyName("Alt+T", texts));
        Assert.Equal(";", SettingRows.KeyName(";", texts));
        Assert.Equal("Клавиша для «Вперёд» (Escape: отмена)", texts.Of("settings.notice.pressKey", "Вперёд"));
        Assert.Contains("Продолжить", said);
        Assert.Contains("Клавиша для «Вперёд» (Escape: отмена)", said);
        Assert.DoesNotContain("Load", said);
    }

    /// <summary>
    /// The options book's key boxes name keys by keys of their own (<c>ww:book.key.ID</c>): in English the original's style as before (NUMPAD8, LSHIFT, a key
    /// SDL names otherwise in capitals), in a pack its words; the draw side does not take a drawn key name for one of ours.
    /// </summary>
    [Fact]
    public void TheOptionsBooksKeyNamesAreKeys()
    {
        var keys = OwnTexts.English().ToDictionary(t => t.Key, t => t.English);
        Assert.Equal("NUMPAD8", keys["ww:book.key.keypad-8"]);
        Assert.Equal("LSHIFT", keys["ww:book.key.left-shift"]);
        Assert.Equal("SUBTRACT", keys["ww:book.key.keypad-minus"]);
        Assert.Equal("UP", keys["ww:book.key.up"]);
        foreach (var (name, original) in new[] { ("Keypad 8", "NUMPAD8"), ("keypad 8", "NUMPAD8"), ("Left Shift", "LSHIFT"), ("Right Ctrl", "RCTRL"),
            ("Keypad Enter", "ENTER"), ("PageUp", "PGUP"), ("Up", "UP"), ("F1", "F1"), ("A", "A"), (";", ";"), ("Keypad ,", "KEYPAD ,"), ("Media Play", "MEDIA PLAY") })
        {
            Assert.Equal(original, OptionsScreen.BookKeyName(name, MenuTexts.English));
        }
        var pack = LanguagePack.Load("ru", "Test", [("text/ru/ww.ftl", () => """
            ww-book-key-keypad-8 = ЦИФР8
            ww-book-key-up = ВВЕРХ
            ww-book-key-f1 = Ф1
            """)]);
        Assert.Empty(pack.Problems);
        var said = new List<string>();
        var texts = MenuTexts.English.Over(OwnTexts.Translated(pack.Localizer), said.Add);
        Assert.Equal("ЦИФР8", OptionsScreen.BookKeyName("Keypad 8", texts));
        Assert.Equal("ВВЕРХ", OptionsScreen.BookKeyName("Up", texts));
        Assert.Equal("Ф1", OptionsScreen.BookKeyName("F1", texts));
        Assert.Equal("LSHIFT", OptionsScreen.BookKeyName("Left Shift", texts));
        Assert.Equal("Keypad 8", SettingRows.KeyName("Keypad 8", texts));                       // the Keys page's name is its own key
        Assert.Contains("ЦИФР8", said);
        var overlay = new TextOverlay(OwnTexts.Recognisable(), pack.Localizer, "ru");
        Assert.Null(overlay.Translate("NUMPAD8"));
        Assert.Null(overlay.Translate("LSHIFT"));
    }

    /// <summary>The template, the pack check and the pseudo-language cover every text of ours: the pseudo-language's pack is clean and changes every one.</summary>
    [Fact]
    public void TheTemplateTheCheckAndThePseudoLanguageCoverOurTexts()
    {
        var english = OwnTexts.English().ToList();
        var template = TranslatorTemplate.Files(english, "en", "English", "1.1");
        Assert.Equal(["pack.json", "text/en/ww.ftl"], template.Keys.Order(StringComparer.Ordinal));
        Assert.Contains("This program's own words", template["text/en/ww.ftl"], StringComparison.Ordinal);
        Assert.Contains("# ww:settings.notice.pressKey · $arg0: a text ({0})\nww-settings-notice-presskey = Press a key for { $arg0 } (Escape gives up)",
            template["text/en/ww.ftl"], StringComparison.Ordinal);
        var pseudo = TranslatorTemplate.Files(english, "qps", "Pseudo", "1.1", null, v => PseudoLocale.Transform(v));
        var qps = LanguagePack.Load("qps", "Pseudo", pseudo.Where(f => f.Key.EndsWith(".ftl", StringComparison.Ordinal)).Select(f => (f.Key, (Func<string>)(() => f.Value))));
        Assert.Empty(LanguageCheck.Run(qps, english, _ => true));
        var words = OwnTexts.Translated(qps.Localizer);
        Assert.Equal(MenuTexts.EnglishTable.Count, words.Count);
        Assert.All(MenuTexts.EnglishTable.Where(p => p.Value.Length > 1), p => Assert.NotEqual(p.Value, words[p.Key]));     // a lone letter stays (PseudoLocale)
        var texts = MenuTexts.English.Over(words);
        Assert.Contains("Escape", texts.Of("settings.notice.pressKey", "Escape"), StringComparison.Ordinal);
    }

    /// <summary>
    /// The draw side recognises a text of ours drawn in English (a notice made in English) and puts it in the pack's words; a lone letter or digit drawn is no
    /// key's name.
    /// </summary>
    [Fact]
    public void TheDrawSideRecognisesOurEnglishButNotALoneLetter()
    {
        var pack = LanguagePack.Load("ru", "Test", [("text/ru/ww.ftl", () => """
            ww-notice-modversion = Игра сохранена с модом { $arg0 }; установлена версия { $arg1 }.
            ww-keys-key-a = Ф
            ww-keys-key-1 = один
            """)]);
        var overlay = new TextOverlay(OwnTexts.Recognisable(), pack.Localizer, "ru");
        Assert.Equal("Игра сохранена с модом gems 1.0; установлена версия 1.1.", overlay.Translate(MenuTexts.English.Of("notice.modVersion", "gems 1.0", "1.1")));
        Assert.Null(overlay.Translate("A"));
        Assert.Null(overlay.Translate("1"));
    }

    /// <summary>
    /// The pouch's two lines (switch 2.2.4, Fixed) are keys of ours: said in English by the game (<see cref="WW.Core.Items.PouchLines.Say"/>), they are put in
    /// the pack's words where they are drawn, the names in them in turn (an item's name, a member's line).
    /// </summary>
    [Fact]
    public void ThePouchsLinesAreKeysTheDrawSideTranslates()
    {
        Assert.Equal(WW.Core.Items.PouchLines.NotEmpty, MenuTexts.English["pouch.notEmpty"]);
        Assert.Equal(WW.Core.Items.PouchLines.Holds, MenuTexts.English["pouch.holds"]);
        var pack = LanguagePack.Load("ru", "Test", [("text/ru/ww.ftl", () => """
            ww-pouch-notempty = { $arg0 } не берёт { $arg1 }: сначала опустошите
            ww-pouch-holds = { $arg0 } - внутри { $arg1 }
            """)]);
        var overlay = new TextOverlay(OwnTexts.Recognisable(), pack.Localizer, "ru");
        Assert.Equal("Gareth не берёт Pouch: сначала опустошите",
            overlay.Translate(WW.Core.Items.PouchLines.Say(WW.Core.Items.PouchLines.NotEmpty, "Gareth", "Pouch")));
        Assert.Equal("Pouch - внутри 3", overlay.Translate(WW.Core.Items.PouchLines.Say(WW.Core.Items.PouchLines.Holds, "Pouch", 3)));
    }

    /// <summary>The Warlock's help the Fixed rules give in place of the game's is a text of ours (<c>ww:rules.warlockClassText</c>), recognised where drawn.</summary>
    [Fact]
    public void TheFixedWarlockHelpIsAKeyOfOurs()
    {
        var english = MenuTexts.EnglishTable["rules.warlockClassText"];
        Assert.StartsWith("The Warlock is the mightiest sorcerer of all", english, StringComparison.Ordinal);
        var pack = LanguagePack.Load("ru", "Test", [("text/ru/ww.ftl", () => "ww-rules-warlockclasstext = Чернокнижник, школы Луны и Демонов")]);
        Assert.Empty(pack.Problems);
        var overlay = new TextOverlay(OwnTexts.Recognisable(), pack.Localizer, "ru");
        Assert.Equal("Чернокнижник, школы Луны и Демонов", overlay.Translate(english));
    }

    /// <summary>
    /// The log of what still showed English lists a drawn text no key reached and a key the pack does not translate, and leaves out what a translation gave
    /// (and a piece of it, as a wrapped line draws it).
    /// </summary>
    [Fact]
    public void TheUntranslatedLogListsWhatNoKeyReachedAndTheKeysThePackLacks()
    {
        var folder = Directory.CreateTempSubdirectory("ww-own-texts-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, "text", "ru"));
            File.WriteAllText(Path.Combine(folder, "pack.json"), """{ "language": "ru", "name": "Тест", "base": "1.1" }""", Encoding.UTF8);
            File.WriteAllText(Path.Combine(folder, "text", "ru", "ww.ftl"), "ww-menus-main-continue = Продолжить игру сейчас\nww-keys-key-up = Вверх\n"
                + "ww-keys-key-down = Вниз\nww-keys-modifier-alt = Альт\nww-keys-key-t = Т\nww-settings-row-verticalsync-name = Синхронизация\n", Encoding.UTF8);
            var read = Pack.Read(folder, "1.1");
            Assert.True(read.Usable, string.Join("; ", read.Problems));
            var texts = OwnTexts.Read(read, _ => { })!;
            var english = OwnTexts.Recognisable().ToList();
            var overlay = new LanguageOverlay(read, texts, new TextOverlay(english, texts.Localizer, "ru"), new TypedWords(english, texts.Localizer));
            var menu = MenuTexts.English.Over(OwnTexts.Translated(texts.Localizer), overlay.Said);
            Assert.Null(overlay.Untranslated());
            Assert.Equal("Продолжить игру сейчас", menu["menus.main.continue"]);
            Assert.Null(overlay.Overlay.Translate("Продолжить игру сейчас"));      // said: kept as it is
            Assert.Null(overlay.Overlay.Translate("игру сейчас"));                 // a piece of a said text (a wrapped line)
            Assert.Null(overlay.Overlay.Translate("A text of nobody's"));
            Assert.Null(overlay.Overlay.Translate("New game"));                    // ours, but not in the pack
            Assert.Null(overlay.Overlay.Translate("42"));
            // our words joined as the menus join them: a key list ("Up, Down"), a chord ("Alt+T"), a row's restart mark ("Vertical sync *")
            var joined = new[] { $"{SettingRows.KeyName("Up", menu)}, {SettingRows.KeyName("Down", menu)}", SettingRows.KeyName("Alt+T", menu),
                menu["settings.row.verticalSync.name"] + " *" };
            Assert.All(joined, j => Assert.Null(overlay.Overlay.Translate(j)));
            var log = overlay.Untranslated()!;
            Assert.All(joined, j => Assert.DoesNotContain(j, log, StringComparison.Ordinal));
            Assert.Contains("A text of nobody's", log, StringComparison.Ordinal);
            Assert.Contains("ww:menus.main.newGame\tww-menus-main-newgame", log, StringComparison.Ordinal);
            Assert.DoesNotContain("игру сейчас", log, StringComparison.Ordinal);
            Assert.DoesNotContain("\n42", log, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>The settings' Language row offers English and each pack installed, by its name; a pack the settings name that is gone is shown so.</summary>
    [Fact]
    public void TheLanguageRowOffersEnglishAndTheInstalledPacks()
    {
        var row = SettingRows.LanguageRow([("ru", "Русский"), ("qps", "Pseudo-language")]);
        var settings = new GameSettings();
        Assert.Equal("English", row.Value(settings));
        settings = row.Step(settings, 1);
        Assert.Equal(("ru", "Русский"), (settings.Packs.Language, row.Value(settings)));
        settings = row.Step(row.Step(settings, 1), 1);
        Assert.Equal("", settings.Packs.Language);
        Assert.Equal("de (not installed)", row.Value(settings with { Packs = new PackSettings { Language = "de" } }));
        var menu = new SettingsMenu(new GameSettings()) { LanguageRow = row };
        var rows = menu.Rows.Select(r => r.Id).ToList();
        Assert.Equal(rows.IndexOf("interfaceText") + 1, rows.IndexOf("language"));
        Assert.DoesNotContain("language", new SettingsMenu(new GameSettings()).Rows.Select(r => r.Id));
        menu.Do(MenuCommand.Increase, rows.IndexOf("language"));
        menu.Do(MenuCommand.Apply, 0);
        Assert.Equal("ru", menu.Current.Packs.Language);
        Assert.Equal("Applied; at the next start: Language", menu.Line);
    }

    /// <summary>The launcher's words for a language: the pack's over the player's translation.json beside the settings (the pack wins); English: the file's.</summary>
    [Fact]
    public void TheLaunchersWordsAreThePacksOverTheTranslation()
    {
        var folder = Directory.CreateTempSubdirectory("ww-launcher-texts-").FullName;
        try
        {
            var pack = Path.Combine(folder, "packs", "languages", "ru");
            Directory.CreateDirectory(Path.Combine(pack, "text", "ru"));
            File.WriteAllText(Path.Combine(pack, "pack.json"), """{ "language": "ru", "name": "Тест", "base": "1.1" }""", Encoding.UTF8);
            File.WriteAllText(Path.Combine(pack, "text", "ru", "ww.ftl"), "ww-launcher-button-play = Играть\n", Encoding.UTF8);
            File.WriteAllText(Path.Combine(folder, Translation.FileName), """{ "launcher": { "button.play": "Go", "button.quit": "Leave" } }""", Encoding.UTF8);
            var texts = LauncherHost.TextsIn(new PackCatalog([Pack.Read(pack, "1.1")]), Path.Combine(folder, "settings.json"));
            Assert.Equal(("Go", "Leave"), (texts("")["launcher.button.play"], texts("")["launcher.button.quit"]));
            Assert.Equal(("Играть", "Leave"), (texts("ru")["launcher.button.play"], texts("ru")["launcher.button.quit"]));
            Assert.Equal("Go", texts("de")["launcher.button.play"]);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
