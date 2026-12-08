using WW.Core.Screens;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// The layouts place their texts by the game's font widths (Font_StrWidth_ over the panel font D6FNT47.FNT): a spell's name centred on its page sits where
/// the original's spell book registered it in the sixth recorded session.
/// </summary>
// new: tests ClassicSheetLayout.Spells (orig: SpellRequest_, pcspell.c) with the font LevelLoader reads (orig: Font_StrWidth_, font.c)
public sealed class FontWidthLayoutTests
{
    // the original's field of spell row 52 (Pixie's first-level spell) in session6-fight-20261127's screen trace (baseline-screen-v3.tsv, hook 5, frame 239):
    // 356,233,416,243: centred on 386 (left 386 - width / 2 - 1, right left + width + 2), so the name is 58 pixels wide in the panel font
    private const int Row = 52, Level = 0, Left = 356, Top = 233, Right = 416, Bottom = 243;
    private const int SpellNames = 9000;        // LoadStrings_: string 9000 + id - 1 names a spell

    /// <summary>The spell's name, measured in the panel font, gives the original's field; five pixels a character would not.</summary>
    [Fact]
    public void ASpellsNameIsCentredWhereTheOriginalsSpellBookPutsIt()
    {
        var game = WalkGameTests.GameFolder();
        var fixture = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (fixture is null || !File.Exists(fixture))
        {
            TestSettings.NotRun("NOT RUN: the font's widths need WW_GAME_DIR and the fixture save100-game00");
            return;
        }
        var start = LevelLoader.LoadSave(File.ReadAllBytes(fixture), new FolderGameFiles(game!));
        var texts = start.Game.Texts!;
        var name = texts.Strings.Text(SpellNames + start.Game.Spells[Row].Id - 1);
        var e = new List<ScreenElement>();
        new ClassicSheetLayout(null, texts.PanelFont!).Spells(e, [(Level, Row, name)], -1);
        var area = Assert.Single(e).Area;
        Assert.Equal((Left, Top, Right, Bottom), (area.Left, area.Top, area.Right, area.Bottom));
        Assert.Equal(Right - Left - 2, texts.PanelFont!.StrWidth(name));
        Assert.NotEqual(Right - Left - 2, 5 * name.Length);
    }
}
