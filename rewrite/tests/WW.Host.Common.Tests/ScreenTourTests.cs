using WW.TestSupport;
using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.Runner.Screens;
using WW.Runner.Walk;

namespace WW.Host.Common.Tests;

/// <summary>
/// The screens' check: every screen a player reaches (the tour: our menus, every section of creation, the town's hub, inn,
/// sheet, buildings, their lists, guild screens, pointed balls and entries, the world's interface, sheet, save screen and request) is painted through the
/// classic skin, and no element is left a gap: each gets a picture or a text unless its rule says the original leaves the place empty, a rule's needed
/// parts draw, and no picture the values name is missing. The info bar's, text window's and item box's values of the screens that show them are checked too.
/// </summary>
// new: no original counterpart; a check of the drawing over the game's files
[Collection("tours")]
public sealed class ScreenTourTests
{
    /// <summary>Every screen of the tour paints every element with what its rule says it must show.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void EveryElementOfEveryScreenAPlayerReachesShowsAPictureOrAText()
    {
        var game = TestSettings.GameFolder();
        if (game is null || !Directory.Exists(game))
        {
            TestSettings.NotRun("NOT RUN: the screens' check needs WW_GAME_DIR");
            return;
        }
        var fixtures = Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures"));
        var (roster, save) = (Path.Combine(fixtures, "creation-roster.dat"), Path.Combine(fixtures, "save100-game00.sav"));
        if (!File.Exists(roster) || !File.Exists(save))
        {
            TestSettings.NotRun($"NOT RUN: the screens' check needs the fixtures creation-roster and save100-game00 in {fixtures}");
            return;
        }
        var files = new DirectoryGameFiles(game);
        var report = new List<DrawnElement>();
        var painter = new SkinPainter(new SkinPictures(Skin.Classic, new InterfaceAssets(files)) { Report = false }) { Report = report, TooltipDelayMs = 0, KeepsElements = true };
        var canvas = new FramebufferCanvas(new Framebuffer(640, 480));
        var gaps = new List<string>();
        var screens = new Dictionary<string, PanelValues>();
        var texts = new Dictionary<string, HashSet<string>>();          // each 2D stop's elements' texts
        var stops = TourFixture.Stops(files, fixtures);
        foreach (var stop in stops)
        {
            report.Clear();
            if (stop.World is { } overlay)
            {
                painter.World(overlay, canvas, 1, stop.Pointer is { } p ? (p.X, p.Y) : null);
            }
            else
            {
                painter.Screen(stop.Frame, canvas, 1, stop.Pointer is { } p ? (p.X, p.Y) : null, stop.Members, stop.Values);
            }
            gaps.AddRange(report.Where(e => e.IsGap).Select(e => $"{stop.Name}: {e.Command} {e.Argument} at {e.Left},{e.Top}: {e.As} ({e.Detail})"));
            screens[stop.Name] = stop.Values;
            texts[stop.Name] = [.. stop.Frame.ElementSpan.ToArray().Select(e => stop.Frame.TextOf(e).ToString())];
            Assert.True(report.Count > 0 || ScreenTour.PictureOnly.Contains(stop.Name), $"{stop.Name}: nothing drawn");
            if (stop.Name == "save")
            {
                // the inspect box names a field the skin leaves to the backdrop (the save slots: the backdrop's picture holds their text)
                var slots = report.Where(e => e.As == DrawnAs.Empty).ToList();
                Assert.NotEmpty(slots);
                Assert.All(slots, e => Assert.NotNull(painter.ElementAt(((e.Left + e.Right) / 2, (e.Top + e.Bottom) / 2))));
            }
        }
        Assert.True(gaps.Count == 0, $"{gaps.Count} gaps:\n" + string.Join("\n", gaps.Take(40)));
        // every group of the tour was walked, and the texts a player reads on them are there
        Assert.Contains("main", screens.Keys);
        Assert.Contains("front-menu", screens.Keys);
        Assert.Contains("front-credits", screens.Keys);
        // the original's main menu and options book: their texts from the string table (spokestr, configstr, keyfigstr) and the settings' values
        Assert.Superset(new HashSet<string> { "START THE GAME", "PLAY INTRO", "CREDITS", "QUIT THE GAME" }, texts["front-menu"]);
        Assert.Superset(new HashSet<string> { "Normal", "Average", "Guarded", "Off", "On", "0", "Go To Game Options Screen" }, texts["options-game"]);
        Assert.Superset(new HashSet<string> { "100", "75" }, texts["options-sound"]);
        Assert.Superset(new HashSet<string> { "Medium", "High", "Software Driver", "Low" }, texts["options-graphics"]);
        Assert.Superset(new HashSet<string> { "X Axis Action:", "Look", "Forward:", "NUMPAD8, UP", "Safemode Override:", "LCTRL, RCTRL" }, texts["options-keyboard"]);
        Assert.DoesNotContain("X Axis Action:", texts["options-keyboard-2"]);
        Assert.Superset(new HashSet<string> { "Automap Hotkey:", "F6" }, texts["options-keyboard-3"]);
        Assert.Superset(new HashSet<string> { "display", "Window size", "1280 x 720", "Renderer", "Graphics card" }, texts["options-ours"]);
        Assert.Contains("This Option Destroys~All Current Game Data", texts["options-reset-warning"]);
        Assert.Contains("world", screens.Keys);
        Assert.True(screens.Keys.Count(k => k.StartsWith("creation-", StringComparison.Ordinal)) >= 19, string.Join(", ", screens.Keys));
        Assert.True(screens.Keys.Count(k => k.StartsWith("town-", StringComparison.Ordinal)) >= 30, string.Join(", ", screens.Keys));
        Assert.Equal("Choose Your Character's Clan", screens["creation-race"].Text("infobar"));
        // creation's name request: its prompt's two lines and the name typed in the field, apart (GetNewPCName_, MsgReqInputStrVerify_)
        Assert.Superset(new HashSet<string> { "Enter Character Name", "Leave Blank To Abort", "aldo" }, texts["creation-name-typed"]);
        Assert.Superset(new HashSet<string> { "Savegame Description", "tour" }, texts["request-description-typed"]);
        Assert.Contains(screens["creation-abilities"].Texts, t => t.Key.EndsWith(".help", StringComparison.Ordinal) && t.Value.Length > 0);
        Assert.Contains(screens["town-magicshop"].Texts, t => t.Key.EndsWith(".hover", StringComparison.Ordinal) && t.Value.StartsWith("Buy Items For", StringComparison.Ordinal));
        Assert.Contains(screens["town-magicshop-buy-item"].Texts, t => t.Key.EndsWith(".box.price", StringComparison.Ordinal) && t.Value.StartsWith("Price $", StringComparison.Ordinal));
        Assert.Equal("The Town Inn", screens["town-inn"].Text("help"));
        // a member's own item: the sell list's box has the dart's lines and the offer; the sheet's box (a right click) the bag of gold's
        Assert.Contains(screens["town-magicshop-sell-item"].Texts, t => t.Key.EndsWith(".box.lines", StringComparison.Ordinal) && t.Value.Contains("5 Quantity", StringComparison.Ordinal));
        Assert.Contains(screens["town-magicshop-sell-item"].Texts, t => t.Key.EndsWith(".box.price", StringComparison.Ordinal) && t.Value.StartsWith("Offer $", StringComparison.Ordinal));
        Assert.Equal("1200 Gold", screens["sheet-itembox"].Text("itembox.lines"));
        // the world sheet's open school: its mana and the header over its level's spells
        Assert.Equal("20/20", screens["sheet-spells-school"].Text("spell.mana"));
        Assert.Equal("Lvl 1 Spells", screens["sheet-spells-school"].Text("spell.level.0"));
        // the Port of Brimloch Roon's dojo: the katana's box with its toughness line, as the original's capture shows it
        Assert.Contains(screens["brimloch-dojo-buy-item"].Texts, t => t.Key.EndsWith(".box.lines", StringComparison.Ordinal) && t.Value.Contains("Hit+1~Tough:50%", StringComparison.Ordinal));
        // the journal's first view: the member's experience page
        Assert.Equal("1000", screens["sheet-tab4"].Text("journal.needed"));
        // a fight's panel: the creature under the pointer named over its health
        Assert.Equal("GIANT TREE SPIDER", screens["world-fight-target"].Text("target.name"));
        // the sheet's alignment word from the member's record (50: Neutral), as the original's captures show it
        Assert.EndsWith("- Neutral", screens["sheet-tab1"].Text("sheet.line2"), StringComparison.Ordinal);
        // the item's text page covers the pack: the bar keeps the item's name (InvItemText_), the pack's load line is gone
        var textPage = screens["sheet-text-page"];
        Assert.Equal(("Prophetic Scroll", ""), (textPage.Text("infobar"), textPage.Text("sheet.weight")));
        // the party's wipe: its warning card (D6WarnSpoke_)
        Assert.Contains(texts["world-party-wipe"], t => t.Contains("Wiped Out", StringComparison.Ordinal));
        // the statistics page's protections, in the world's sheet and the level-up's, as the original's capture of the level-up shows them (Magic, Fire, Cold,
        // Elements, Mind, Paralysis, Poison, Death): the record's resistances with PCSpecialResist_'s
        string[] protections = ["0%", "0%", "0%", "5%", "30%", "15%", "5%", "35%"];
        foreach (var stop in new[] { "sheet-tab2", "levelup-level" })
        {
            Assert.Equal(protections, Enumerable.Range(0, 8).Select(i => screens[stop].Text($"resist.{i}")));
        }
        // the statistics page's ratings as the save holds them (the original's capture of the same member: Hit +2, Parry +1, Speed +4)
        Assert.Equal(("+2", "+1", "+4"), (screens["sheet-tab2"].Text("stat.hit"), screens["sheet-tab2"].Text("stat.parry"), screens["sheet-tab2"].Text("stat.speed")));
        // the sheet's line on a party portrait (the original's capture of Quickmix's sheet: "Left Click To Select Quickmix")
        Assert.Contains(screens["sheet-inventory"].Texts, t => t.Value == "Left Click To Select Quickmix");
        // the map mode's small map in the parchment (D6ProcessAutomap_: jhpMap_DrawWizardEye_ in a frame of 76 x 68)
        Assert.Equal((76, 68), screens["world-map-mode"].Images.TryGetValue(WorldValues.ReadyMapValue, out var small) ? (small.Width, small.Height) : (0, 0));
        // the level-up's spell step (a caster's): the spell book's cover and its prompt, as the original's capture shows them; no inventory weight
        Assert.Equal("Choose A Spellbook To Open", screens["levelup-spells"].Text("infobar"));
        Assert.Equal("", screens["levelup-spells"].Text("sheet.weight"));
        // creation's spell cover: the line of the school under the pointer (ChooseSpell_ over SpellMaskField_)
        Assert.Equal("Choose Book Of The Sun Spells", screens["creation-spells-school"].Text("infobar"));
    }

    /// <summary>The trap stops on a level without the village's chest 2765 (the crypt's roach save) are skipped, not a crash (Tools 1, release.md).</summary>
    // new: Tools 1 (2026-12-04)
    [Fact]
    public void TheTrapStopsAreSkippedOnALevelWithoutTheVillageChest()
    {
        var game = TestSettings.GameFolder();
        var save = game is null ? "" : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "roach-game01.sav"));
        if (game is null || !Directory.Exists(game) || !File.Exists(save))
        {
            TestSettings.NotRun("NOT RUN: the trap stops' skip needs WW_GAME_DIR and the fixture roach-game01");
            return;
        }
        var files = new DirectoryGameFiles(game);
        Assert.Empty(ScreenTour.Trap(place => new WalkGame(LevelLoader.Placed(LevelLoader.LoadSave(File.ReadAllBytes(save), files), place))));
    }
}
