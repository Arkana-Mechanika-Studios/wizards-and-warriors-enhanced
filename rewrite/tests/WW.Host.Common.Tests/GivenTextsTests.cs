using WW.Host.Common.Languages;
using WW.Host.Common.Packs;
using WW.Host.Common.Ui;
using WW.Localization;
using WW.Runner.Assets;
using WW.Runner.Menus;

namespace WW.Host.Common.Tests;

/// <summary>
/// With a language pack, our own texts and what players typed are never as the original behaves against the game's texts (v18a): a line of ours the pack does not translate
/// is drawn in English whole, not with a piece of it read as a game's pattern ("the host plays ..." as the game's "%s plays %s"); a session's name, a
/// player's name and a chat line on the multiplayer screens are drawn as typed ("Bo's Game" is not the game's "%s's Game"). A text of ours that reads as a
/// game's whole text keeps that text's translation. No game file is read: the pack and its game strings are made up.
/// </summary>
// new: v18a (two drawing bugs the converted pack showed on the multiplayer screens)
public sealed class GivenTextsTests
{
    // made-up game strings of the shape of the bugs' and their made-up translation
    private const string Plays = "%s plays %s";
    private const string Game = "%s's Game";

    [Fact]
    public void AnUntranslatedLineOfOursIsNeverReadAsTheGamesPattern()
    {
        var language = Pack();
        var ours = MenuTexts.English.Over(language.OwnWords, language.Said, language.Ours);
        var line = ours.Of("mp.refused.ruleMods", "pouches 1.0", "none");
        Assert.Equal("the host plays the rule mods [pouches 1.0], this program [none]", line);
        // the game's pattern would read it: the overlay alone translates a piece of it
        Assert.NotNull(language.Overlay.Try("the host plays the rule mods [a], this program [b]"));
        // given by our keys, it is drawn as it is
        Assert.Null(language.Overlay.Translate(line));
        // a text of ours that reads as a game's whole text ("OK") keeps the game's translation, wherever it shows
        Assert.Equal("OK", ours["mp.notice.ok"]);
        Assert.Equal("ДА", language.Overlay.Translate("OK"));
    }

    [Fact]
    public void ASessionsNameAPlayersNameAndChatAreDrawnAsTyped()
    {
        var language = Pack();
        const string Session = "Bo's Game", Chat = "Gwen> Cy plays well";
        Assert.NotNull(language.Overlay.Try(Session));          // the game's pattern would read the name
        var painter = new SkinPainter(new SkinPictures(Skin.Classic, new InterfaceAssets(new NoFiles())) { Report = false })
        {
            Written = [], TooltipDelayMs = 0, Language = language,
        };
        var frames = new MenuFrames(new MenuScreens(new MenuLayout()));
        // a multiplayer screen's frame (the notice's set) holding a session's name and a chat line as its lines
        var frame = SessionNotice.Over(frames, [Session, Chat], MultiplayerWords.English);
        painter.MenuOver(frame, new FramebufferCanvas(new Framebuffer(640, 480)), (0, 0));
        var written = painter.Written!.Where(l => !l.Outline).Select(l => l.Text.Trim(' ')).ToList();
        Assert.Contains(Session, written);
        Assert.Contains(Chat, written);
        Assert.DoesNotContain(written, t => t.Any(c => c > '~'));
    }

    // a pack translating the made-up game strings (str:9001 "%s plays %s", str:9002 "%s's Game", str:9003 "OK"), none of our own texts
    private static LanguageOverlay Pack()
    {
        var pack = LanguagePack.Load("xx", "Test",
            [("text/xx/test.ftl", () => "str-9001 = { $arg0 } ИГРАЕТ { $arg1 }\nstr-9002 = ИГРА { $arg0 }\nstr-9003 = ДА\n")]);
        Assert.Empty(pack.Problems);
        return new LanguageOverlay(new Pack("test", PackKind.Language, null, []), pack,
            new TextOverlay([("str:9001", Plays), ("str:9002", Game), ("str:9003", "OK")], pack.Localizer, "xx"), TypedWords.None);
    }

    private sealed class NoFiles : IGameFiles
    {
        public bool Exists(string path) => false;

        public byte[] Read(string path) => throw new FileNotFoundException(path);
    }
}
