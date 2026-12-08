using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Screens;
using WW.TestSupport;

namespace WW.Host.Common.Tests;

/// <summary>
/// Play test 5's mark 1 (marks 1, 2026-12-04): after a second member is made, the name request over the creation screen shows only the member being made in
/// the left box. The original's request draws only its window (GetNewPCName_: MsgReqWindow_, DrawMsgReq_), so the creation screen's box keeps its model; ours
/// asked the request skin's own left box too, the party's steered member's picture, and the GPU showed the hub's snapshot left in that picture under the new one.
/// </summary>
// new: a test of SkinPainter.Paint's left box under a request; replaces nothing in the original
public sealed class CreationModelTests
{
    private const uint TurnMs = 45;
    private const short Ok = 210, OkRow = 314;

    /// <summary>Two warriors made one after the other: the second's name request asks the creation's model only, of the second member, and no body.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheSecondMembersNameRequestShowsOnlyTheSecondMembersFigure()
    {
        var folder = TestSettings.GameFolder();
        if (folder is null || !Directory.Exists(folder))
        {
            TestSettings.NotRun("NOT RUN: the creation's left box needs WW_GAME_DIR");
            return;
        }
        var files = new DirectoryGameFiles(folder);
        var game = NewGame.Begin(files, null, _ => { }, 1);
        var models = new ScreenModels(game.Town.Files);
        var painter = new SkinPainter(new SkinPictures(Skin.Classic, new InterfaceAssets(files)) { Report = false }) { TooltipDelayMs = 0 };
        var canvas = new ModelCanvas();
        ScreenFrame frame = default;
        // each turn painted as the window paints it (MenuHost.NewGameTurn): the party's panels, the town's values and 3D pictures
        void Turn(short x, short y, PointerButtons buttons, params byte[] typed)
        {
            frame = game.Turn(x, y, buttons, TurnMs, typed);
            canvas.Asked.Clear();
            painter.Screen(frame, canvas, 1, null, TownPanels.Of(game.Town.PartyFrame()), ScreenValues.Town(game.Town) with { Models = models.Of(game.Town, TurnMs) });
        }
        void Click(short x, short y)
        {
            Turn(x, y, PointerButtons.LeftPressed | PointerButtons.LeftHeld);
            for (var turn = 0; turn < 45; turn++)
            {
                Turn(x, y, PointerButtons.None);
            }
        }
        // a human male warrior as the creation tour makes its first (ScreenTour.Creation), up to the name request
        void Warrior(bool first)
        {
            if (!first)
            {
                Click(27, 228);                         // the inn's create ball
            }
            foreach (var (x, y) in new (short, short)[] { (161, 192), (280, 244), (161, 192), (201, 244) })
            {
                Click(x, y);
            }
            // three clicks on each ability, as the creation tour spends a second member's points (a click without points left beeps)
            foreach (var row in new short[] { 293, 199, 217, 235, 311, 329, 347, 253 })
            {
                for (var click = 0; click < 3; click++)
                {
                    Click(180, row);
                }
            }
            Click(81, 266);
            foreach (var row in new short[] { 189, 206, 223 })
            {
                Click(175, row);
            }
            Click(81, 266);
        }
        Turn(0, 0, PointerButtons.None);
        Warrior(first: true);
        foreach (var letter in "aldo"u8.ToArray())
        {
            Turn(0, 0, PointerButtons.None, letter);
        }
        Click(Ok, OkRow);
        Assert.Equal(ScreenKind.Inn, frame.Kind);
        Assert.Null(game.Town.Creation);
        // the made member joins the party from the inn's roster list (Deep6TownInn_'s roster pick)
        var listed = frame.ElementSpan.ToArray().First(e => e.Command == (int)InnCommand.Roster);
        Click((short)((listed.Left + listed.Right) / 2), (short)((listed.Top + listed.Bottom) / 2));
        Assert.Equal(1, game.Town.Party.Count);
        // the inn with the first member: its left box shows the member's snapshot (the "body" picture the GPU kept)
        Assert.Contains(ScreenModels.Body, canvas.Asked);
        Warrior(first: false);
        Assert.Equal(ScreenKind.Request, frame.Kind);
        var made = Assert.IsType<PartyCreation>(game.Town.Creation, exactMatch: false);
        Assert.NotSame(game.Town.Party.Records[0], made.Member);
        Assert.Equal([ScreenModels.Creation], models.Of(game.Town, TurnMs).Keys);
        Assert.Equal([ScreenModels.Creation], canvas.Asked);
    }

    // a canvas that only lists the 3D pictures and bodies asked of it in a painting
    private sealed class ModelCanvas : ICanvas
    {
        public List<string> Asked { get; } = [];

        public int Width => 640;

        public int Height => 480;

        public void Clear((byte R, byte G, byte B) colour)
        {
        }

        public void Fill(int x0, int y0, int x1, int y1, (byte R, byte G, byte B) colour)
        {
        }

        public void Shade(int x, int y, int width, int height, (byte R, byte G, byte B) colour)
        {
        }

        public void Subtract(int x0, int y0, int x1, int y1, (byte R, byte G, byte B) amount)
        {
        }

        public void Dim(int x0, int y0, int x1, int y1, float keep)
        {
        }

        public void Write(string text, int x, int y, (byte R, byte G, byte B) colour)
        {
        }

        public void Image(TextureImage image, int sx, int sy, int sw, int sh, float x0, float y0, float x1, float y1, (byte R, byte G, byte B) tint, Sampling sampling)
        {
        }

        public void Body(float x0, float y0, float x1, float y1) => Asked.Add(ScreenModels.Body);

        public void Model(string name, ScreenModel model, float x0, float y0, float x1, float y1) => Asked.Add(name);
    }
}
