using WW.Host.Common.Ui;
using WW.Runner.Menus;

namespace WW.Host.Common.Tests;

/// <summary>
/// The player's translation file (<c>translation.json</c>): its words replace ours as written (Latin codes a modded game font draws as other letters), a
/// key it leaves out keeps its English, an unknown key and an unreadable file are reported and ignored; the shipped example lists every key with its
/// English; and a translation changes only what is drawn, never the settings file written.
/// </summary>
// new: tests of Translation, MenuTexts and Skin.WithTranslatedNames; replaces nothing in the original
public sealed class TranslationTests
{
    /// <summary>The words a translation gives are drawn as written, in the tooltips, the settings menu and the menus; the rest stays English.</summary>
    [Fact]
    public void ATranslationReplacesTheWordsItGivesAndKeepsTheEnglishElsewhere()
    {
        var reports = new List<string>();
        var translation = WithFile("""
            {
              // a comment, as the example has
              "tooltips": { "World": { "Mode:1": "Rjkljdcndj" } },
              "settings": { "row.windowSize.name": "Hfpvth jryf", "value.on": "\u00e2\u00ea\u00eb", "page.display": "\u042d\u043a\u0440\u0430\u043d", "notice.look": "Dbl: {0}" },
              "keys": { "Forward.name": "Dgthtl", "key.Keypad 8": "Wbahf 8" },
              "menus": { "main.continue": "Ghjljk;bnm" },
              "book": { "row.fullScreen": "Gjkysq" },
            }
            """, reports);
        Assert.Empty(reports);
        var t = translation.Texts;
        Assert.Equal("Rjkljdcndj", Skin.Classic.WithTranslatedNames(translation.Tooltips, "test", reports.Add).NameOf("World", "Mode", 1));
        Assert.Equal("Ghjljk;bnm", ListMenu.Main(true, true, true, t).Items[0].Label);
        Assert.Equal("New game", ListMenu.Main(true, true, true, t).Items[1].Label);             // left out: English
        Assert.Equal("Dbl: Enhanced", t.Of("settings.notice.look", new GameSettings().LookName(t)));

        var menu = new SettingsMenu(new GameSettings() with { Display = new DisplaySettings { Fullscreen = true } }, null, t);
        var shown = Texts(menu);
        Assert.Contains("\u042d\u043a\u0440\u0430\u043d", shown);                               // real Unicode passes as it is (HD text draws it)
        Assert.Contains("Hfpvth jryf", shown);
        Assert.Contains("\u00e2\u00ea\u00eb", shown);                                            // codes above 127 kept as written (a modded font's glyphs)
        Assert.Contains("Interface look", shown);
        Assert.Equal("Window size", SettingRows.All.Single(r => r.Id == "windowSize").Label);    // the launcher's and the file's names stay English
        menu.Do(MenuCommand.Tab, SettingRows.Pages.ToList().IndexOf("Keys"));
        Assert.Contains("Dgthtl", Texts(menu));
        Assert.Contains("Wbahf 8, Up", Texts(menu));
    }

    /// <summary>An unknown key, a value that is not a text and a section that holds no keys are reported and ignored; the rest is used.</summary>
    [Fact]
    public void UnknownKeysAreReportedAndIgnored()
    {
        var reports = new List<string>();
        var translation = WithFile("""
            { "settings": { "row.nothing.name": "x", "value.on": 5, "value.off": "dsrk" }, "menus": "not a section", "tooltips": { "Nowhere": { "Exit": "x" } } }
            """, reports);
        Assert.Equal("dsrk", translation.Texts["settings.value.off"]);
        Assert.Equal("on", translation.Texts["settings.value.on"]);
        Skin.Classic.WithTranslatedNames(translation.Tooltips, Translation.FileName, reports.Add);
        Assert.Equal(4, reports.Count);
        Assert.Contains(reports, r => r.Contains("\"settings.row.nothing.name\"", StringComparison.Ordinal));
        Assert.Contains(reports, r => r.Contains("\"settings.value.on\" is not a text", StringComparison.Ordinal));
        Assert.Contains(reports, r => r.Contains("\"menus\" is not a section", StringComparison.Ordinal));
        Assert.Contains(reports, r => r.Contains("\"Exit\" under \"Nowhere\"", StringComparison.Ordinal));
    }

    /// <summary>No file is no translation; a file that is not JSON is reported and the English is used.</summary>
    [Fact]
    public void NoFileOrABadFileGivesTheEnglish()
    {
        var reports = new List<string>();
        Assert.Same(Translation.None, Translation.Read(Path.Combine(Path.GetTempPath(), "ww-no-such-folder", Translation.FileName), reports.Add));
        Assert.Same(Translation.None, WithFile("{ not json", reports));
        Assert.Contains("is not readable", Assert.Single(reports));
        Assert.Same(Translation.None, WithFile("""{ "tooltips": "not names" }""", reports));
        Assert.Equal(2, reports.Count);
        Assert.Same(Skin.Classic, Skin.Classic.WithTranslatedNames(Translation.None.Tooltips, "none", reports.Add));
    }

    /// <summary>
    /// A translation changes only what is drawn: the settings stepped and applied through a translated menu are the same settings, and the file written the
    /// same bytes, as through the English menu (the rows' names given to the host are the English ones).
    /// </summary>
    [Fact]
    public void TheSettingsFileWrittenIsTheSameWithATranslation()
    {
        var all = string.Join(",", MenuTexts.EnglishTable.Keys.GroupBy(k => k[..k.IndexOf('.')]).Select(g =>
            $"\"{g.Key}\": {{" + string.Join(",", g.Select(k => $"{System.Text.Json.JsonSerializer.Serialize(k[(g.Key.Length + 1)..])}: \"\\u00e9{k.Length}\"")) + "}"));
        var translated = WithFile("{" + all + "}", []).Texts;
        Assert.Equal("\u00e9" + "settings.value.on".Length, translated["settings.value.on"]);
        var folder = Directory.CreateTempSubdirectory("ww-translation-file-").FullName;
        string Written(MenuTexts texts)
        {
            var (settings, restart) = (new GameSettings(), (IReadOnlyList<string>)[]);
            var menu = new SettingsMenu(new GameSettings(), null, texts) { Applied = (s, r) => (settings, restart) = (s, r) };
            for (var page = 0; page < SettingRows.Pages.Count; page++)
            {
                menu.Do(MenuCommand.Tab, page);
                for (var row = 0; row < menu.Rows.Count; row++)
                {
                    menu.Do(MenuCommand.Decrease, row);
                }
            }
            menu.Do(MenuCommand.Apply, 0);
            var path = Path.Combine(folder, "settings.json");
            SettingsFile.Write(path, settings);
            return File.ReadAllText(path) + "|" + string.Join(",", restart);
        }
        var english = Written(MenuTexts.English);
        Assert.Contains("Vertical sync", english);                                               // a restart row was stepped: its English name
        Assert.Equal(english, Written(translated));
        Directory.Delete(folder, recursive: true);
    }

    /// <summary>
    /// The shipped example (packaging/docs/translation.example.json) lists every key of ours with its English text and nothing else: the tooltips' names of
    /// the classic skin and <see cref="MenuTexts.EnglishTable"/>, so a new text cannot be left out of it.
    /// </summary>
    [Fact]
    public void TheShippedExampleListsEveryEnglishText() => ExampleListsEveryEnglishText();

    // the example beside this source file's checkout (rewrite/packaging/docs), found from this file's own path
    private static void ExampleListsEveryEnglishText([System.Runtime.CompilerServices.CallerFilePath] string source = "")
    {
        var rewrite = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "..", ".."));
        var reports = new List<string>();
        var path = Path.Combine(rewrite, "packaging", "docs", "translation.example.json");
        if (Environment.GetEnvironmentVariable("WW_WRITE_TRANSLATION_EXAMPLE") == "1")
        {
            AddMissingTexts(path);
        }
        var example = Translation.Read(path, reports.Add);
        Assert.Empty(reports);                                                                   // every key known
        Assert.Equal(Skin.Classic.NameTable.Keys.Order(), example.Tooltips.Keys.Order());
        foreach (var (screen, keys) in Skin.Classic.NameTable)
        {
            Assert.Equal(keys.OrderBy(k => k.Key), example.Tooltips[screen].OrderBy(k => k.Key));
        }
        foreach (var (key, english) in MenuTexts.EnglishTable)
        {
            Assert.True(example.Texts[key] == english, $"the example's \"{key}\" is \"{example.Texts[key]}\", the English \"{english}\"");
        }
        Assert.Equal(MenuTexts.EnglishTable.Keys.Order(), example.Texts.Given.Order());       // each given, not fallen back to
    }

    // WW_WRITE_TRANSLATION_EXAMPLE=1: the keys of the table the example lacks added at the end of their sections (a new section at the end), the rest kept
    private static void AddMissingTexts(string path)
    {
        var lines = File.ReadAllLines(path).ToList();
        var given = Translation.Read(path, _ => { }).Texts.Given.ToHashSet(StringComparer.Ordinal);
        foreach (var section in MenuTexts.EnglishTable.Keys.Select(k => k[..k.IndexOf('.')]).Distinct())
        {
            var missing = MenuTexts.EnglishTable.Where(p => p.Key.StartsWith(section + ".", StringComparison.Ordinal) && !given.Contains(p.Key))
                .Select(p => $"    {Json(p.Key[(section.Length + 1)..])}: {Json(p.Value)}").ToList();
            if (missing.Count == 0)
            {
                continue;
            }
            var start = lines.IndexOf($"  \"{section}\": {{");
            if (start < 0)
            {
                var last = lines.FindLastIndex(l => l.StartsWith("  }", StringComparison.Ordinal));
                lines[last] = "  },";
                lines.InsertRange(last + 1, [$"  \"{section}\": {{", .. missing.Select((m, i) => i < missing.Count - 1 ? m + "," : m), "  }"]);
                continue;
            }
            var end = lines.FindIndex(start, l => l.StartsWith("  }", StringComparison.Ordinal));
            lines[end - 1] += ",";
            lines.InsertRange(end, missing.Select((m, i) => i < missing.Count - 1 ? m + "," : m));
        }
        File.WriteAllLines(path, lines);
    }

    // a JSON string as a person writes it (apostrophes and dashes as they are)
    private static string Json(string text) =>
        System.Text.Json.JsonSerializer.Serialize(text, new System.Text.Json.JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

    // a translation read from a file of that text in a folder of its own
    private static Translation WithFile(string json, List<string> reports)
    {
        var folder = Directory.CreateTempSubdirectory("ww-translation-").FullName;
        var path = Path.Combine(folder, Translation.FileName);
        File.WriteAllText(path, json);
        var read = Translation.Read(path, reports.Add);
        Directory.Delete(folder, recursive: true);
        return read;
    }

    // every text of the settings menu's frame
    private static List<string> Texts(SettingsMenu menu)
    {
        var frame = new MenuFrames(MenuScreens.Default).Frame(menu);
        var texts = new List<string>();
        foreach (ref readonly var e in frame.ElementSpan)
        {
            texts.Add(frame.TextOf(e).ToString());
        }
        return texts;
    }
}
