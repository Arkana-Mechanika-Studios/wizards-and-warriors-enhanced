using WW.TestSupport;
using WW.Content.Saves;
using WW.HostApi;
using WW.Runner.Screens;
using Xunit;

namespace WW.Host.Common.Tests;

/// <summary>
/// The save's picture of the view and the software canvas's 3D pictures. The host's picture is packed as the original
/// writes its canvas (5-6-5 words, rows from the top), laid into a save by the host's save folder without changing another byte, and read back by the
/// slot reader; without a picture the save is written as the game made it (the headless host's and the tests' defined picture). The software canvas has no
/// 3D renderer behind it: a screen's model draws nothing there, the screen's backdrop shows (the original's game run of the restore screen showing a
/// picture packed this way is in the report).
/// </summary>
public sealed class SavePictureTests
{
    /// <summary>Pure colours pack to their 5-6-5 words, little-endian, row by row from the top; a picture of another size is refused.</summary>
    [Fact]
    public void ThePictureIsPackedAsTheOriginalsCanvas()
    {
        var rgba = new byte[SaveFile.PictureWidth * SaveFile.PictureHeight * 4];
        (rgba[0], rgba[1], rgba[2]) = (255, 0, 0);                        // the top left pixel red
        var last = rgba.Length - 4;
        (rgba[last], rgba[last + 1], rgba[last + 2]) = (0, 255, 255);    // the bottom right cyan
        var row1 = SaveFile.PictureWidth * 4;
        (rgba[row1], rgba[row1 + 1], rgba[row1 + 2]) = (0, 255, 0);       // the second row's first green
        var picture = SaveFile.PictureOf(rgba);
        Assert.Equal(SaveFile.PictureBytes, picture.Length);
        Assert.Equal(0xF800, picture[0] | (picture[1] << 8));
        Assert.Equal(0x07E0, picture[2 * SaveFile.PictureWidth] | (picture[(2 * SaveFile.PictureWidth) + 1] << 8));
        Assert.Equal(0x07FF, picture[^2] | (picture[^1] << 8));
        Assert.Throws<ArgumentException>(() => SaveFile.PictureOf(new byte[16]));
    }

    /// <summary>
    /// A fixture save written through the host's folder with a picture: the slot reader reads that picture back, and the file is the save but for it; with
    /// no picture the file is written unchanged.
    /// </summary>
    [Fact]
    public void TheHostsPictureIsLaidIntoTheSaveAndReadBack()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        var fixture = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (fixture is null || !File.Exists(fixture))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the fixture save save100-game00");
            return;
        }
        var bytes = File.ReadAllBytes(fixture);
        var rgba = new byte[SaveFile.PictureWidth * SaveFile.PictureHeight * 4];
        for (var i = 0; i < rgba.Length / 4; i++)
        {
            (rgba[4 * i], rgba[(4 * i) + 1], rgba[(4 * i) + 2]) = ((byte)(i % SaveFile.PictureWidth * 2), (byte)(i / SaveFile.PictureWidth * 2), 128);
        }
        var picture = SaveFile.PictureOf(rgba);
        var folder = Path.Combine(Path.GetTempPath(), "ww-ui3-save-" + Guid.NewGuid().ToString("N"));
        try
        {
            var saves = new DirectorySaveFolder(folder) { ViewPicture = rgba };
            saves.Write(1, bytes);
            var written = saves.Read(1)!;
            var slot = SaveSlotReader.Read(written)!;
            Assert.Equal(picture.Length / 2, slot.Picture.Count);
            for (var i = 0; i < slot.Picture.Count; i++)
            {
                Assert.Equal(picture[2 * i] | (picture[(2 * i) + 1] << 8), slot.Picture[i]);
            }
            var back = SaveFile.Parse(written);
            back.Picture = SaveFile.Parse(bytes).Picture;
            Assert.Equal(bytes, back.Bytes());
            new DirectorySaveFolder(folder).Write(2, bytes);
            Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(folder, "game02.sav")));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>The software canvas draws nothing for a screen's 3D picture: the pixels under its box stay as the backdrop left them.</summary>
    [Fact]
    public void TheSoftwareCanvasLeavesAModelsBoxToTheBackdrop()
    {
        var picture = new Framebuffer(640, 480);
        ICanvas canvas = new FramebufferCanvas(picture);
        canvas.Fill(100, 0, 539, 373, (90, 60, 30));
        var before = picture.Rgba.ToArray();
        var keeper = new ScreenModel("models/shopkeep/townhall01.mdl", 0, new SceneVec3(512, 256, 1792), default, new SceneVec3(810, 1499, -3922), default, 0.15f, 0.5f);
        canvas.Model(ScreenModels.Keeper, keeper, 100, 0, 540, 374);
        canvas.Body(0, 18, 100, 159);
        Assert.Equal(before, picture.Rgba);
    }
}
