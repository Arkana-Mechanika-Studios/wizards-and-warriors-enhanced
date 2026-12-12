using WW.Host.Common.Languages;
using WW.Localization;

namespace WW.Host.Common.Tests;

/// <summary>
/// The lines the game joins from parts: each drawn in a pack's own sentence for its <c>ww:join.</c>
/// key with its parts in the pack's words, or in the English order where the pack has no sentence; a member's name kept as typed inside them; the
/// pseudo-language's marks; the player's places. The texts are made up, in the game's shapes, under the keys the game keeps them by.
/// </summary>
// new: no original counterpart
public sealed class JoinedLinesTests
{
    private static readonly (string Key, string English)[] English =
    [
        ("str:1300", "Human"), ("str:1304", "Pixie"), ("str:1500", "Male"), ("str:1501", "Female"), ("str:1601", "Neutral"),
        ("str:2739", "%d'%d%c %dlbs "), ("str:2740", "%dyrs"), ("str:5112", "Intricate"),
        ("str:3100", "swings"), ("str:3200", "parries!"), ("str:3950", "a"), ("str:3951", "an"),
        ("item:1.name", "swings at $"), ("item:71.name", "tries to sting $"), ("mon:5.name", "Giant Tree Spider"), ("item:9.name", "Arrow"),
        ("str:3438", "%s casts %s"), ("str:3566", " which fizzles!"),
        ("str:2700", "*Restricted*"), ("str:2701", "*Cursed*"), ("str:2705", "%d Quantity"),
        ("str:8584", "%s Needs To Improve "), ("str:1200", "STR"), ("str:1201", "INT"),
        ("str:1302", "Elf"), ("str:2600", "No Adjustments To Abilities"), ("str:2602", "Intelligence+2 Agility+1"), ("str:2603", "Strength-1 Fortitude-1"),
        ("str:2500", "Strength+1 Fortitude+1"),
        ("str:9401", "Weapon"), ("str:9403", "Armor"), ("str:9500", "Hand"), ("str:9603", "Hand"), ("str:9602", "Head"),
        ("str:2797", "Special"), ("str:9907", "Poison"), ("str:9909", "Death Strike"), ("str:2798", "Protect"), ("str:9951", "Fire"),
        ("ww:item.wornShare", "(worn {0}%)"), ("str:2710", "Enchant%c%d"), ("str:2801", "Hit%c%d"),
        ("str:1100", "Strength"), ("str:2423", "DoubleStrike"), ("str:2791", "Increased"), ("str:2792", "Acquired"), ("str:2719", "%s Spell"), ("str:2003", "Moon"), ("str:9011", "Burn"),
        ("str:5077", "%s %d, %d  %d:%02d AM"), ("str:6910", "November"), ("npcname:3", "Gareth"),
    ];

    private static string Id(string key) => KeyMangling.ToFluentId(key);

    private static LanguagePack Pack(params (string Key, string Value)[] messages) =>
        LanguagePack.Load("ru", "Test", [("text/ru/test.ftl", () => string.Concat(messages.Select(m => $"{Id(m.Key)} = {m.Value}\n")))]);

    private static (TextOverlay Overlay, LanguagePack Pack) Overlay(params (string Key, string Value)[] messages)
    {
        var pack = Pack(messages);
        Assert.Empty(pack.Problems);
        return (new TextOverlay(English, pack.Localizer, "ru", JoinedLines.All), pack);
    }

    [Fact]
    public void TheSheetsJoinedLinesTakeThePacksWordOrder()
    {
        var (overlay, pack) = Overlay(
            ("str:1300", "Человек"), ("str:1500", "мужчина"), ("str:1601", "нейтрален"),
            ("ww:join.raceSexAlignment", "{ $arg2 } { $arg1 }, { $arg0 }"),
            ("str:2739", "{ $arg3 } фунтов, рост { $arg0 }'{ $arg1 }{ $arg2 }{\" \"}"), ("str:2740", "{ $arg0 } лет"),
            ("ww:join.sizeAge", "{ $arg1 }, { $arg0 }"),
            ("str:5112", "Замысловатая"), ("ww:join.trapDifficulty", "{ $arg0 } (ловушка)"));
        Assert.Equal("нейтрален мужчина, Человек", overlay.Translate("Human Male - Neutral"));
        // a join the pack has no sentence for: the English order, the parts in its words (the line's own space kept), and the key logged as missing
        Assert.Equal("Человек мужчина ", overlay.Translate("Human Male "));
        Assert.Contains(pack.Localizer.Missing.Snapshot(), m => m.Key == "ww:join.raceSex");
        Assert.Equal("18 лет, 165 фунтов, рост 5'10\" ", overlay.Translate("5'10\" 165lbs 18yrs"));
        Assert.Equal("Замысловатая (ловушка)", overlay.Translate("* Intricate *"));
        Assert.Equal("ww:join.raceSexAlignment", overlay.Recognise("Human Male - Neutral")?.Key);
        Assert.Empty(overlay.Unrecognised);
    }

    [Fact]
    public void TheFightsJoinedLinesKeepAMembersNameAsTyped()
    {
        var (overlay, _) = Overlay(
            ("str:1304", "Фея"), ("item:1.name", "бьёт $"), ("item:71.name", "жалит $"), ("mon:5.name", "Паук"),
            ("ww:join.fight.atCreature", "{ $arg0 } { $arg1 }{ $arg3 }"),
            ("str:3438", "{ $arg0 } колдует { $arg1 }"), ("str:3566", "{\" \"}— не вышло!"));
        // the article is the pack's to drop; a name no key gives stays
        Assert.Equal("Drago бьёт Паук", overlay.Translate("Drago swings at a Giant Tree Spider"));
        Assert.Equal("Паук жалит Фея", overlay.Translate("Giant Tree Spider tries to sting Pixie"));
        Assert.Equal("Drago колдует Sleep — не вышло!", overlay.Translate("Drago casts Sleep which fizzles!"));
        // a member named Pixie: kept as typed inside the line (any case), while the race drawn alone is the pack's
        overlay.PlayerWord("PIXIE");
        Assert.Equal("Паук жалит Pixie", overlay.Translate("Giant Tree Spider tries to sting Pixie"));
        Assert.Equal("Фея", overlay.Translate("Pixie"));
        Assert.Null(overlay.Translate("Pixie: Hello"));
        Assert.Null(overlay.Translate("Pixie..."));                        // a word typed in talk, said back as typed
        Assert.DoesNotContain("Pixie: Hello", overlay.Unrecognised);
    }

    [Fact]
    public void TheItemAndGuildLinesJoinTheirParts()
    {
        var (overlay, _) = Overlay(
            ("item:9.name", "Стрела"), ("str:2701", "*Проклято*"), ("str:2705", "{ $arg0 } шт."),
            ("str:8584", "{ $arg0 } должен улучшить:{\" \"}"), ("str:1200", "СИЛ"), ("str:1201", "ИНТ"));
        Assert.Equal("Стрела *Проклято* - 20 шт.", overlay.Translate("Arrow *Cursed* - 20 Quantity"));
        Assert.Equal("Aldo должен улучшить: СИЛ+2 ИНТ+1", overlay.Translate("Aldo Needs To Improve STR+2 INT+1"));
    }

    [Fact]
    public void CreationsHelpForARaceAndASexTakesThePacksWordOrder()
    {
        var (overlay, pack) = Overlay(
            ("str:1300", "Человек"), ("str:1302", "Эльф"), ("str:1500", "Мужчина"), ("str:2600", "Без поправок"), ("str:2602", "Интеллект+2 Ловкость+1"),
            ("str:2603", "Сила-1 Стойкость-1"), ("str:2500", "Сила+1 Стойкость+1"),
            ("ww:join.raceHelp", "{ $arg0 }~{ $arg2 }~{ $arg1 }"), ("ww:join.sexHelp", "{ $arg0 }~{ $arg1 }"));
        Assert.Equal("Эльф~Сила-1 Стойкость-1~Интеллект+2 Ловкость+1", overlay.Translate("Elf~Intelligence+2 Agility+1~Strength-1 Fortitude-1"));
        // the human's second line is empty in the game's files
        Assert.Equal("Человек~~Без поправок", overlay.Translate("Human~No Adjustments To Abilities~"));
        Assert.Equal("Мужчина~Сила+1 Стойкость+1", overlay.Translate("Male~Strength+1 Fortitude+1"));
        Assert.Equal("ww:join.raceHelp", overlay.Recognise("Human~No Adjustments To Abilities~")?.Key);
        Assert.Empty(overlay.Unrecognised);
        Assert.DoesNotContain(pack.Localizer.Missing.Snapshot(), m => m.Key.StartsWith("str:26", StringComparison.Ordinal));
    }

    [Fact]
    public void TheItemBoxsLinesJoinTheirParts()
    {
        var (overlay, _) = Overlay(
            ("str:9401", "оружие"), ("str:9403", "доспех"), ("str:9500", "Ручное"), ("str:9603", "Перчатки:"), ("str:2797", "Особое:"), ("str:9907", "яд"),
            ("str:9909", "смертельный удар"), ("str:2798", "Защита"), ("str:9951", "огонь"), ("ww:item.wornShare", "(надето { $arg0 }%)"),
            ("str:2710", "Чары{ $arg0 }{ $arg1 }"), ("str:2801", "Попадание{ $arg0 }{ $arg1 }"), ("str:2701", "*Проклято*"),
            ("ww:join.item.armourKind", "{ $arg0 } { $arg1 }"), ("ww:join.item.protection", "{ $arg0 } от: { $arg1 } { $arg2 }%"),
            ("str:1100", "Сила"), ("str:2423", "Двойной удар"), ("str:2791", "Улучшено"), ("str:2792", "Получено"), ("str:2719", "Заклинание { $arg0 }"),
            ("str:2003", "Луны"), ("ww:join.item.taughtName", "«{ $arg0 }»"));
        // the same English word of two keys: each join takes its own key's words
        Assert.Equal("Ручное оружие", overlay.Translate("Hand Weapon"));
        Assert.Equal("Перчатки: доспех", overlay.Translate("Hand Armor"));
        Assert.Equal("Особое: смертельный удар яд", overlay.Translate("Special Death Strike Poison"));
        Assert.Equal("Защита от: огонь 25%", overlay.Translate("Protect Fire:25%"));
        Assert.Equal("Защита огонь:25% (надето 3%)", overlay.Translate("Protect Fire:25% (worn 3%)"));
        Assert.Equal("Чары+2 Попадание+1 *Проклято*", overlay.Translate("Enchant+2 Hit+1 *Cursed*"));
        // the notice's two lines, each its own; a trait's name in the case the game draws it
        Assert.Equal("«Сила»\nУлучшено", overlay.Translate("*Strength*\nIncreased"));
        Assert.Equal("«Двойной удар»\nПолучено", overlay.Translate("*Doublestrike*\nAcquired"));
        Assert.Equal("«Burn»\nЗаклинание Луны Получено", overlay.Translate("*Burn*\nMoon Spell Acquired"));
        Assert.Empty(overlay.Unrecognised);
    }

    [Fact]
    public void ASavesSlotKeepsItsDescriptionAsTypedAndDatesInThePacksWords()
    {
        var (overlay, _) = Overlay(("str:5077", "{ $arg1 } { $arg0 } { $arg2 }, { $arg3 }:{ $arg4 }"), ("str:6910", "ноября"), ("npcname:3", "Гарет"),
            ("ww:join.saveSlot", "{ $arg0 }~{ $arg1 }"), ("item:9.name", "Стрела"), ("str:2701", "*Проклято*"));
        Assert.Equal("Gareth~15 ноября 2026, 3:16", overlay.Translate("Gareth~November 15, 2026  3:16 AM"));
        Assert.Equal("~15 ноября 2026, 3:16", overlay.Translate("~November 15, 2026  3:16 AM"));
        // an item's name with two tags: each tag a join of its own around the name
        Assert.Equal("Стрела *Проклято* *Restricted*", overlay.Translate("Arrow *Cursed* *Restricted*"));
        Assert.Empty(overlay.Unrecognised);
    }

    [Fact]
    public void EveryJoinIsAKeyOfOursWithItsPartsDescribed()
    {
        foreach (var join in JoinedLines.All)
        {
            Assert.StartsWith(TranslatorTemplate.JoinPrefix, join.Key, StringComparison.Ordinal);
            Assert.Equal("joins.ftl", TranslatorTemplate.FileOf(join.Key));
            Assert.Equal(join.Parts.Count, GameTextFormat.Arguments(join.Key, join.English).Count);
            Assert.Contains("$arg0: ", JoinedLines.Note(join.Key), StringComparison.Ordinal);
        }
        Assert.Equal(JoinedLines.All.Count, JoinedLines.All.Select(j => KeyMangling.ToFluentId(j.Key)).Distinct().Count());
    }

    [Fact]
    public void ThePseudoLanguagesMarksAreNoneOfTheGamesBreaks()
    {
        var pseudo = PseudoLocale.Transform("The book is empty.<page>Turn the page.");
        Assert.Equal(PseudoLocale.Open, pseudo[0]);
        Assert.Equal(PseudoLocale.Close, pseudo[^1]);
        Assert.Equal(GameTextFormat.Breaks("a]b"), GameTextFormat.Breaks(GameTextFormat.FromFluent(pseudo)));
    }

    [Fact]
    public void ThePlayersOwnTextsAreToldByTheirPlaces()
    {
        Assert.True(PlayerTexts.IsName("journal.name"));
        Assert.True(PlayerTexts.IsName("save.roster.name.2"));
        Assert.True(PlayerTexts.IsName("Roster@120,44.name"));
        Assert.True(PlayerTexts.IsName("Grave@115,276.name.above"));
        Assert.False(PlayerTexts.IsName("Roster@120,44.line1"));
        Assert.True(PlayerTexts.IsTyped("map.note.0"));
        Assert.True(PlayerTexts.IsTyped("talk.input"));
        Assert.False(PlayerTexts.IsTyped("sheet.line2"));
        Assert.True(PlayerTexts.IsTyped("Request", "Text", WW.Core.Screens.ClassicRequestLayout.InputLine));
        Assert.False(PlayerTexts.IsTyped("Request", "Text", WW.Core.Screens.ClassicRequestLayout.PromptLine));
        Assert.False(PlayerTexts.IsTyped("Building", "Text", WW.Core.Screens.ClassicRequestLayout.InputLine));
    }
}
