using WW.Host.Common.Ui;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Host.Common.Tests;

/// <summary>
/// A member's second bar in the world (the fixture save100-game00): its help line names what it shows ("Stamina now/most", or "Mana (school) now/most" while a
/// spell is readied, the school's name the game's text); with the enhanced look's amber the stamina's bar is drawn amber and the mana's keeps the original's
/// blue; without it (the original's look) the picture is the same as the original's drawing, pixel for pixel. With <c>WW_BAR_PICTURES=DIR</c> the world's
/// pictures are written there (Enhanced and Original, stamina and mana). Without the game folder or the fixtures the tests report NOT RUN.
/// </summary>
// new: tests SkinPainter's second bar (GitHub issue #3, the user's choice of 2026-12-12)
public sealed class StaminaBarTests
{
    private const uint FrameMs = 33;
    private const int SpellMode = 0x10;

    [Fact]
    public void TheSecondBarsHelpLineNamesWhatItShows()
    {
        if (World() is not { } world)
        {
            return;
        }
        var (game, painter) = world;
        var overlay = game.LastOverlay;
        Paint(painter, overlay, null);
        var steered = overlay.Members.First(m => m.Steered);
        var tips = painter.BarTips;
        Assert.Contains(tips, t => t.Text == $"Stamina {steered.SecondBar}/{steered.SecondBarMost}");
        var (spot, text) = tips[0];
        Paint(painter, overlay, Middle(spot));
        Assert.Equal(text, painter.TooltipShown?.Text);
        Assert.StartsWith("Stamina ", text, StringComparison.Ordinal);
        var (caster, school) = ReadySpell(game);
        var mana = game.LastOverlay.Members.First(m => m.Slot == caster);
        Paint(painter, game.LastOverlay, null);
        Assert.Contains(painter.BarTips, t => t.Text == $"Mana ({game.Start.Texts!.Strings.Text(2000 + school)}) {mana.SecondBar}/{mana.SecondBarMost}");
    }

    [Fact]
    public void TheStaminasBarIsAmberInTheEnhancedLookAndTheOriginalsBlueElse()
    {
        if (World() is not { } world)
        {
            return;
        }
        var (game, painter) = world;
        var overlay = game.LastOverlay;
        var original = Paint(painter, overlay, null);
        var spots = painter.BarTips.Select(t => t.Spot).ToList();
        painter.AmberStamina = true;
        var enhanced = Paint(painter, overlay, null);
        foreach (var spot in spots)
        {
            var (r, g, b) = Brightest(original, spot);
            Assert.True(b > r, $"the original's stamina bar at {spot.Box} is not blue: {(r, g, b)}");
            (r, g, b) = Brightest(enhanced, spot);
            Assert.True(r > g && g > b, $"the enhanced stamina bar at {spot.Box} is not amber: {(r, g, b)}");
        }
        // outside the bars the two pictures are the same
        Assert.Equal(Without(original, spots), Without(enhanced, spots));
        var (caster, _) = ReadySpell(game);
        var picture = Paint(painter, game.LastOverlay, null);
        var manaSpot = painter.BarTips.First(t => t.Text.StartsWith("Mana", StringComparison.Ordinal)).Spot;
        var (mr, _, mb) = Brightest(picture, manaSpot);
        Assert.True(mb > mr, $"member {caster}'s mana bar is not the original's blue in the enhanced look");
        if (Environment.GetEnvironmentVariable("WW_BAR_PICTURES") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, "world-mana-Enhanced.png"), PngWriter.Encode(picture));
            painter.AmberStamina = false;
            File.WriteAllBytes(Path.Combine(folder, "world-mana-Original.png"), PngWriter.Encode(Paint(painter, game.LastOverlay, null)));
            File.WriteAllBytes(Path.Combine(folder, "world-stamina-Enhanced.png"), PngWriter.Encode(enhanced));
            File.WriteAllBytes(Path.Combine(folder, "world-stamina-Original.png"), PngWriter.Encode(original));
        }
    }

    // the save's world after a frame, and a painter of the classic skin (tooltips at once)
    private static (WalkGame Game, SkinPainter Painter)? World()
    {
        if (TourFixture.Folders(out var why) is not { } folders)
        {
            TestSettings.NotRun($"NOT RUN: the second bar's checks need {why}");
            return null;
        }
        var game = new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(Path.Combine(folders.Fixtures, "save100-game00.sav")), folders.Files));
        game.Frame(new FrameInput(0, FrameMs, 0, 320, 200, -1));
        var painter = new SkinPainter(new SkinPictures(Skin.Classic, new InterfaceAssets(folders.Files)) { Report = false }) { TooltipDelayMs = 0 };
        return (game, painter);
    }

    // a member with sorcery readies a spell of a school it has mana in (the ready mode and its data, as the magic ball leaves them); the member and the school
    private static (int Member, int School) ReadySpell(WalkGame game)
    {
        var world = game.World;
        var caster = world.World.Party.First(m => world.Inventory.Members[m]!.MaxMana.Any(x => x > 0));
        var pc = world.Inventory.Members[caster]!;
        var school = Enumerable.Range(0, pc.MaxMana.Length).First(s => pc.MaxMana[s] > 0);
        var row = Enumerable.Range(0, game.Start.Spells.Count).First(r => game.Start.Spells[r].School == school);
        world.Controls.SetReadyMode(caster, SpellMode, row, game.Start.Spells[row].Targeting);
        game.Frame(new FrameInput(1, FrameMs, 0, 320, 200, -1));
        return (caster, school);
    }

    private static Framebuffer Paint(SkinPainter painter, WalkOverlay overlay, (float X, float Y)? pointer)
    {
        var picture = new Framebuffer(640, 480);
        painter.World(overlay, new FramebufferCanvas(picture), 1, pointer);
        return picture;
    }

    private static (float X, float Y) Middle(SkinElement spot) => ((spot.Left + spot.Right) / 2f, (spot.Top + spot.Bottom) / 2f);

    // the brightest pixel of a spot (the bar's full rows)
    private static (int R, int G, int B) Brightest(Framebuffer picture, SkinElement spot)
    {
        var best = (R: 0, G: 0, B: 0);
        for (var y = spot.Top; y <= spot.Bottom; y++)
        {
            for (var x = spot.Left; x <= spot.Right; x++)
            {
                var i = ((y * picture.Width) + x) * 4;
                var (r, g, b) = (picture.Rgba[i], picture.Rgba[i + 1], picture.Rgba[i + 2]);
                if (r + g + b > best.R + best.G + best.B)
                {
                    best = (r, g, b);
                }
            }
        }
        return best;
    }

    // the picture's bytes with the spots blacked out
    private static byte[] Without(Framebuffer picture, IReadOnlyList<SkinElement> spots)
    {
        var bytes = picture.Rgba.ToArray();
        foreach (var spot in spots)
        {
            for (var y = spot.Top; y <= spot.Bottom; y++)
            {
                Array.Clear(bytes, ((y * picture.Width) + spot.Left) * 4, (spot.Right - spot.Left + 1) * 4);
            }
        }
        return bytes;
    }
}
