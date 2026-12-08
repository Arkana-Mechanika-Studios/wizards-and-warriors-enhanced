using WW.TestSupport;
using WW.Content.Saves;
using WW.Core.Composition;
using WW.Core.Text;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The walk's messages and hit point panel on the scripted spider fight: the party set down by the Giant Tree Spider, the fight key,
/// a click on the spider every 30 frames. Every frame the overlay is checked against the C# state (each member's hit points and fight mode, the dialog window's
/// shown lines); the lines sent name the fighters, and the spider's death sends the game's death line. No game text is written here: the expected lines are
/// formatted from the game's own strings.
/// </summary>
// new: replaces nothing in the original; the walk's check of WalkMessages and WalkGame.Overlay
public sealed class WalkMessagesTests
{
    // 12,000 frames (was 7,000): the NPCs' stock rolls at the start (LoadNPC_) draw from the game's random first, and the spider dies later
    private const int FrameMs = 33, Spider = 62, Frames = 12000;
    private const float SpiderX = 91970f, SpiderZ = 35391f;
    private const short DeadState = 3;
    private const uint CreatureTag = 0x20000000;
    private const int DeathOfACreature = 1;     // combatstr[1]: a creature's death line (FightText's DeathLine)

    private static WalkStart? Load()
    {
        var game = WalkGameTests.GameFolder();
        var save = string.IsNullOrEmpty(game) ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (string.IsNullOrEmpty(game) || save is null || !File.Exists(save))
        {
            if (Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1")
            {
                Assert.Fail("NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            }
            return null;
        }
        return LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(save)), new FolderGameFiles(game!)).WithoutSavedReadyModes();
    }

    [Trait("Speed", "Slow")]
    [Fact]
    public void TheFightsLinesAndHitPointsShowTheCSharpState()
    {
        if (Load() is not { } start)
        {
            return;
        }
        var texts = start.Game.Texts;
        Assert.NotNull(texts);
        var game = new WalkGame(LevelLoader.Placed(start, [SpiderX, 2200f, SpiderZ + 909f, 512f]));
        var messages = game.World.Messages!;
        var pick = Enumerable.Range(0, 5000).First(p => game.Scene.TagOf(p) == (CreatureTag | Spider));
        var died = -1;
        for (var n = 0; n < Frames && died < 0; n++)
        {
            // the fight's mode ball at frame 10 (was the fight key)
            var buttons = n > 10 && n % 30 == 0 ? WalkButtons.Use : WalkButtons.None;
            game.Frame(n == 10 ? InterfaceClicks.Ball((uint)n, FrameMs, InterfaceClicks.Fight)
                : InterfaceClicks.Keeping(game, start.Game.Steered, new FrameInput((uint)n, FrameMs, (ushort)buttons, 0, 0, buttons == WalkButtons.Use ? pick : -1)));
            var overlay = game.LastOverlay;
            // the panel is the table's: every member's hit points and its fight mode, the steered one marked
            Assert.Equal(game.World.World.Party.Count, overlay.Members.Count);
            for (var i = 0; i < overlay.Members.Count; i++)
            {
                var slot = game.World.World.Party[i];
                Assert.Equal(game.World.Creatures[slot].HitPoints, overlay.Members[i].HitPoints);
                Assert.Equal(game.World.ReadyModes[slot] == WalkClicks.FightReadyMode, overlay.Members[i].FightMode);
                Assert.Equal(slot == game.World.Steered, overlay.Members[i].Steered);
                Assert.Equal(texts!.MemberNames[slot], overlay.Members[i].Name);
            }
            // the window shows the ring's newest four lines, each a piece of a line the walk sent
            Assert.Equal(messages.Shown, overlay.Lines);
            Assert.All(overlay.Lines.Where(l => l.Length > 0), l => Assert.Contains(messages.Sent, s => s.Contains(l, StringComparison.Ordinal)));
            died = game.World.Creatures[Spider].DeathState == DeadState ? n : -1;
        }
        Assert.True(died > 0, "the spider did not die");
        var spiderName = texts!.TemplateNames[game.World.Creatures[Spider].Kind];
        var steeredName = texts.MemberNames[start.Game.Steered];
        Assert.Contains(messages.Sent, s => s.Contains(steeredName, StringComparison.Ordinal) && s.Contains(spiderName, StringComparison.Ordinal));
        Assert.Contains(CFormat.Sprintf(texts.Strings.Combat(DeathOfACreature), spiderName), messages.Sent);
        // the dialog queue drains: a fight line is shown for one frame
        for (var n = 0; n < 200; n++)
        {
            game.Frame(new FrameInput((uint)(Frames + n), FrameMs, 0, 0, 0, -1));
        }
        // the fight's lines are gone; an NPC's message (kind 3, the talk: Mekdawa stands near) may still be in the window
        Assert.DoesNotContain(DialogQueue.KindLine, messages.Queue.Kinds.Take(messages.Queue.Count));
    }
}
