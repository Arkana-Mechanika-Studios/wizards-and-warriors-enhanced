using System.Text;
using WW.Host.Common.Packs;
using WW.Localization;

namespace WW.Host.Common.Tests;

/// <summary>
/// The language packs' pieces without the game's files: the English written as Fluent and read back, the overlay's
/// recognition of a drawn text (formats, a message's segments, a speaker, capitals), the typed words' folding, the pack check, a Darklands Restoration
/// manifest. The texts here are made up, in the game's shapes.
/// </summary>
// new: no original counterpart
public sealed class LanguagePackTests
{
    private static readonly (string Key, string English)[] English =
    [
        ("str:1", "You found %d gold pieces."),
        ("str:2", "%s hits %s for %d damage!"),
        ("str:3", "Cost: $%4d"),
        ("str:4", "BUY~SELL~LEAVE"),
        ("msg:5", "The door is locked.@You hear a sound behind it.]Turn the page."),
        ("talk:1/2", "I am $, and I will not go {there} <now>."),
        ("npc:3/4", "Ask me about the ~Sword~ if you dare."),
        ("kw:3/1", "SWORD"),
        ("lex:7", "TRADE"),
        ("item:1.name", "Short Sword"),
        ("npcname:3", "Valeia"),
    ];

    // a pack of the given messages (Fluent id = value), read as the game reads it
    private static LanguagePack Pack(string ftl) => LanguagePack.Load("xx", "Test", [("text/xx/test.ftl", () => ftl)]);

    [Fact]
    public void EveryEnglishTextComesBackFromItsFluent()
    {
        foreach (var (key, english) in English)
        {
            var pack = Pack(FtlSource.Write(KeyMangling.ToFluentId(key), GameTextFormat.ToFluent(key, english)));
            Assert.Empty(pack.Problems);
            var arguments = GameTextFormat.Arguments(key, english);
            var back = pack.Localizer.Get(key, arguments.ToDictionary(a => a.Name, a => (object?)$"«{a.Name}»")).Replace("⁨", "").Replace("⁩", "");
            // the English with each argument's code (in order) as its sample, its line and page marks as the tags
            var expected = new StringBuilder();
            var at = 0;
            foreach (var argument in arguments)
            {
                var found = english.IndexOf(argument.Code, at, StringComparison.Ordinal);
                expected.Append(english, at, found - at).Append($"«{argument.Name}»");
                at = found + argument.Code.Length;
            }
            expected.Append(english, at, english.Length - at);
            Assert.Equal(expected.ToString(), GameTextFormat.FromFluent(back));
        }
    }

    [Fact]
    public void ATextOfOnlyArgumentsAndSignsHasNothingToTranslate()
    {
        Assert.False(GameTextFormat.HasWords("str:9", "%s%s"));
        Assert.False(GameTextFormat.HasWords("str:9", "%d. %s@%2d%%]"));
        Assert.False(GameTextFormat.HasWords("talk:1/2", "$!"));
        Assert.False(GameTextFormat.HasWords("ww:x", "{0} - {1}"));
        Assert.True(GameTextFormat.HasWords("str:9", "%s hits"));
        Assert.True(GameTextFormat.HasWords("str:3", "Cost: $%4d"));
        // not translated, it is not logged as missing: the English is the same in every language
        var localizer = new FluentLocalizer("xx", new OriginalTable([new("str:9", "%s%s"), new("str:1", "%d gold")]));
        localizer.Get("str:9", new Dictionary<string, object?> { ["arg0"] = "a", ["arg1"] = "b" });
        localizer.Get("str:1", new Dictionary<string, object?> { ["arg0"] = 3 });
        Assert.Equal(["str:1"], localizer.Missing.Snapshot().Select(m => m.Key));
    }

    [Fact]
    public void TheKeysMakeNoCollidingFluentIds() =>
        Assert.Empty(KeyMangling.Collisions(English.Select(e => e.Key).Concat(["str:10", "str:100", "npc:1/10", "npc:11/0", "item:12.name", "item:12.unid", "gm:1/1"])));

    [Fact]
    public void TheOverlayRecognisesFormatsSegmentsSpeakersAndCapitals()
    {
        var pack = Pack("""
            str-1 = Du hast { $arg0 } Goldstücke gefunden.
            str-2 = { $arg0 } trifft { $arg1 } für { $arg2 } Schaden!
            msg-5 = Die Tür ist verschlossen.<br>Du hörst ein Geräusch dahinter.<page>Blättere um.
            item-1-name = Kurzschwert
            npcname-3 = Valeja
            lex-7 = HANDEL
            """);
        Assert.Empty(pack.Problems);
        var overlay = new TextOverlay(English, pack.Localizer, "xx");
        Assert.Equal("Du hast 12 Goldstücke gefunden.", overlay.Translate("You found 12 gold pieces."));
        Assert.Equal("Valeja trifft Kurzschwert für 3 Schaden!", overlay.Translate("Valeia hits Short Sword for 3 damage!"));
        Assert.Equal("Du hörst ein Geräusch dahinter.", overlay.Translate("You hear a sound behind it."));
        Assert.Equal("KURZSCHWERT", overlay.Translate("SHORT SWORD"));
        Assert.Equal("Valeja: HANDEL", overlay.Translate("Valeia: TRADE"));
        Assert.Null(overlay.Translate("Nothing the game says."));
        Assert.Null(overlay.Translate("Cost: $  12"));                   // no words for it: drawn as it is
        var translated = overlay.Translate("You found 7 gold pieces.")!;
        overlay.Drawn(translated);
        Assert.Null(overlay.Translate(translated));                          // the pack's words are never looked up again
    }

    /// <summary>
    /// The overlay reaches a shop strip's lower-cased name, a speaker's "NAME:" drawn alone, and a said word with the "..." the game adds; a text a speaker's
    /// line gives is not counted as no key's, nor a part only tried; a text no key gives is.
    /// </summary>
    [Fact]
    public void TheOverlayReachesLowerCaseSpeakersAloneAndSaidWords()
    {
        var pack = Pack("""
            item-1-name = Kurzschwert
            npcname-3 = Valeja
            lex-7 = HANDEL
            npc-3-4 = Frag mich nach dem ~Schwert~, wenn du dich traust.
            """);
        var overlay = new TextOverlay(English, pack.Localizer, "xx");
        Assert.Equal("kurzschwert", overlay.Translate("short sword"));
        Assert.Equal("Valeja:", overlay.Translate("Valeia:"));
        Assert.Equal("HANDEL...", overlay.Translate("TRADE..."));
        Assert.Equal("Valeja: Frag mich nach dem Schwert, wenn du dich traust.", overlay.Translate("Valeia: Ask me about the Sword if you dare."));
        Assert.Null(overlay.Try("Nobody says this"));
        Assert.Null(overlay.Translate("Quickmix:"));
        Assert.Null(overlay.Translate("Not a key at all"));
        Assert.Equal(["Not a key at all", "Quickmix:"], overlay.Unrecognised.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void TypedWordsFoldCaseAccentsAndTheMarks()
    {
        var pack = Pack("""
            kw-3-1 = Schwert
                .typed = klinge, SCHWERT
            lex-7 = Ἐμπόριο
            """);
        var words = new TypedWords(English, pack.Localizer);
        Assert.Equal("SWORD", words.English("schwert"));
        Assert.Equal("SWORD", words.English(" Klinge "));
        Assert.Equal("TRADE", words.English("ἐμπόριο"));
        Assert.Null(words.English("nothing"));
        Assert.Equal(TypedWords.Folded("ΣΊΣΥΦΟΣ"), TypedWords.Folded("σίσυφος"));
    }

    [Fact]
    public void ThePackCheckFindsLostArgumentsUnknownKeysBreaksAndLetters()
    {
        var pack = Pack("""
            str-1 = Du hast Goldstücke gefunden.
            str-2 = { $arg0 } trifft { $arg1 } für { $arg9 } Schaden!
            msg-5 = Die Tür ist verschlossen. Du hörst ein Geräusch.<page>Blättere um.
            npc-3-4 = Frag mich nach dem ~Schwert, wenn du dich traust.
            str-99999 = Kein Text.
            item-1-name = ☃
            """);
        var findings = LanguageCheck.Run(pack, English, c => c != '☃').Select(f => f.ToString()).ToList();
        Assert.Contains(findings, f => f.StartsWith("error:", StringComparison.Ordinal) && f.Contains("str:1: the argument { $arg0 } is missing", StringComparison.Ordinal));
        Assert.Contains(findings, f => f.Contains("{ $arg9 } is no argument", StringComparison.Ordinal));
        Assert.Contains(findings, f => f.Contains("str:2: the argument { $arg2 } is missing", StringComparison.Ordinal));
        Assert.Contains(findings, f => f.StartsWith("warning:", StringComparison.Ordinal) && f.Contains("msg:5: 0 <br>", StringComparison.Ordinal));
        Assert.Contains(findings, f => f.Contains("npc:3/4: 1 ~ where the English has 2", StringComparison.Ordinal));
        Assert.Contains(findings, f => f.Contains("str-99999 is no text", StringComparison.Ordinal));
        Assert.Contains(findings, f => f.Contains("no HD face has these letters: ☃", StringComparison.Ordinal));
    }

    [Fact]
    public void ThePackCheckMeasuresATextAgainstItsBox()
    {
        var pack = Pack("item-1-name = Ein sehr langes Kurzschwert");
        var boxes = new Dictionary<string, TextBox> { ["item:1.name"] = new("item:1.name", 60, 80, false, "Font8", null) };
        var findings = LanguageCheck.Run(pack, English, _ => true, boxes, (font, text) => text.Length * 6);
        Assert.Contains(findings, f => !f.Error && f.Text.Contains("162 px wide in a box of 80 px", StringComparison.Ordinal));
    }

    [Fact]
    public void TheTemplateGivesEachTextItsKeyBoxAndArguments()
    {
        var boxes = new Dictionary<string, TextBox> { ["str:2"] = new("str:2", 181, 220, false, "Font8", null) };
        var files = TranslatorTemplate.Files(English, "en", "English", "1.1", boxes);
        Assert.Contains("pack.json", files.Keys);
        var strings = files["text/en/strings.ftl"];
        Assert.Contains("# str:2 · box 220 px (English 181 px, Font8); $arg0: a text (%s), $arg1: a text (%s), $arg2: a number (%d)\nstr-2 = { $arg0 } hits { $arg1 } for { $arg2 } damage!", strings, StringComparison.Ordinal);
        Assert.Contains("# str:1 · box ?", strings, StringComparison.Ordinal);
        Assert.Contains("text/en/npc/003.ftl", files.Keys);
        Assert.Contains("kw-3-1 = SWORD", files["text/en/npc/003.ftl"], StringComparison.Ordinal);
        // the template read back as a pack: no problem, every text there, the check clean
        var pack = LanguagePack.Load("en", "English", files.Where(f => f.Key.EndsWith(".ftl", StringComparison.Ordinal)).Select(f => (f.Key, (Func<string>)(() => f.Value))));
        Assert.Empty(pack.Problems);
        Assert.Equal(English.Length, pack.Messages.Count);
        Assert.Empty(LanguageCheck.Run(pack, English, _ => true));
        // and its pseudo-language: every text changed, the arguments and marks kept
        var pseudo = TranslatorTemplate.Files(English, "qps", "Pseudo", "1.1", null, v => PseudoLocale.Transform(v));
        var qps = LanguagePack.Load("qps", "Pseudo", pseudo.Where(f => f.Key.EndsWith(".ftl", StringComparison.Ordinal)).Select(f => (f.Key, (Func<string>)(() => f.Value))));
        Assert.Empty(LanguageCheck.Run(qps, English, _ => true));
    }

    [Fact]
    public void ADarklandsRestorationManifestIsALanguagePack()
    {
        var folder = Path.Combine(Path.GetTempPath(), "ww-lang-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, "text", "ru"));
            File.WriteAllText(Path.Combine(folder, "pack.json"), """{ "language": "ru", "name": "Русский", "author": "", "base": "1.1", "workshop": "0.4" }""", Encoding.UTF8);
            File.WriteAllText(Path.Combine(folder, "text", "ru", "strings.ftl"), "str-1 = Вы нашли { $arg0 } золотых.\n", Encoding.UTF8);
            var pack = Packs.Pack.Read(folder, "1.1");
            Assert.True(pack.Usable, string.Join("; ", pack.Problems));
            Assert.Equal(PackKind.Language, pack.Kind);
            Assert.Equal("ru", pack.Manifest!.Language);
            Assert.Equal("Русский", pack.Manifest.Name);
            Assert.Equal("1.1", pack.Manifest.Game);
            Assert.Equal("0.4", pack.Manifest.Workshop);
            Assert.Contains("text", pack.Manifest.Capabilities);
            Assert.Empty(pack.Problems);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
