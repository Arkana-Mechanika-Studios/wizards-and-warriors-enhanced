using WW.Content.Models;
using WW.Content.Mods;
using WW.Content.Tests.Models;

namespace WW.Content.Tests.Mods;

/// <summary>
/// A mod's pictures and models: the names a pack's files replace; every model of the game passes the model
/// checks against itself; a model whose animation names frames it lacks, or that lacks an animation or an attachment point the game's model has, is refused
/// with a sentence that says which; a picture is refused by its head or its pixels.
/// </summary>
// new: tests ModAssets; replaces nothing in the original
public sealed class ModAssetsTests
{
    [Fact]
    public void APacksFilesNameWhatTheyReplace()
    {
        Assert.Equal("itemicon/i_2hand", ModAssets.PictureName("textures/itemicon/I_2hand.PNG"));
        Assert.Equal("portrait/pchead00", ModAssets.PictureName("textures/portrait/PCHEAD00.BMP"));
        Assert.Equal("textures/portrait/pchead00.png", ModAssets.AssetKey("textures/portrait/PCHEAD00.BMP"));
        Assert.Equal(ModAssets.AssetKey("textures/portrait/pchead00.png"), ModAssets.AssetKey("textures/portrait/PCHEAD00.BMP"));
        Assert.Null(ModAssets.PictureName("textures/itemicon/i_2hand.jpg"));
        Assert.Null(ModAssets.PictureName("models/item/axe.png"));
        Assert.True(ModAssets.IsModel("models/monster/Viper.mdl"));
        Assert.Equal("models/monster/viper.mdl", ModAssets.ModelKey("models\\MONSTER\\viper.MDL"));
        Assert.Equal("itemicon/i_2hand", ModAssets.FileName("itemicon/I_2HAND.BMP"));
        Assert.Equal("tiles/801/1111", ModAssets.FileName("tiles/801/1111.mip"));
        Assert.Equal("wad/020522wall-top", ModAssets.WadName("020522wall-top"));
        Assert.Equal("models/monster/viper/0-3", ModAssets.ModelTextureName("models/monster/VIPER.MDL", 0, 3));
        Assert.Equal("textures/wad/020522wall-top.png", ModAssets.PictureKey("wad/020522wall-top"));
    }

    [Fact]
    public void EveryModelOfTheGamePassesAgainstItself()
    {
        var bad = new List<string>();
        foreach (var path in GameFiles.Find("*.mdl", recursive: true))
        {
            var bytes = File.ReadAllBytes(path);
            bad.AddRange(ModAssets.ModelProblems(Path.GetFileName(path), bytes, ModelReader.Parse(bytes)));
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(20)));
    }

    [Fact]
    public void AModelThatLacksWhatTheGamesHasIsRefusedSayingWhich()
    {
        if (Monster() is not { } path)
        {
            return;
        }
        var original = ModelReader.Parse(File.ReadAllBytes(path));
        var used = Enumerable.Range(0, original.Animations.Count).Where(s => original.Animations[s] is not { First: 0, Last: 0 }).ToList();
        var placed = Enumerable.Range(0, original.Attachments.Count).Where(p => original.Attachments[p].Frames.Count > 0).ToList();
        Assert.True(used.Count >= 2 && placed.Count >= 1, "the monster is to have two animations and an attachment point");
        // an animation and an attachment point taken away
        var animations = original.Animations.ToArray();
        animations[used[1]] = new AnimationRange(0, 0, 0);
        var attachments = original.Attachments.ToArray();
        attachments[placed[0]] = new Attachment([]);
        var lacking = ModelWriter.Write(original with { Animations = animations, Attachments = attachments });
        Assert.Equal(
            [$"m.mdl lacks 1 animation the game's model has: {used[1]}", $"m.mdl lacks 1 attachment point the game's model places in every frame: {placed[0]}"],
            ModAssets.ModelProblems("m.mdl", lacking, original));
        Assert.Empty(ModAssets.ModelProblems("m.mdl", lacking, null));     // on its own it is a model
        // its animations' frames are its own (another range, another action frame), as the game's own models play theirs
        animations = original.Animations.ToArray();
        animations[used[0]] = new AnimationRange(0, (ushort)(original.FrameCount + 5), (ushort)(original.FrameCount + 9));
        Assert.Empty(ModAssets.ModelProblems("m.mdl", ModelWriter.Write(original with { Animations = animations }), original));
        // a member's model with fewer polygon groups (its eyes) than the game's
        var member = GameFiles.Find("*.mdl", recursive: true).Where(p => p.Replace('\\', '/').Contains("/pc/", StringComparison.OrdinalIgnoreCase))
            .Select(p => ModelReader.Parse(File.ReadAllBytes(p))).First(m => m.Parts[0].GroupCount > 1);
        var fewer = member with { Parts = [member.Parts[0] with { GroupCount = 1 }, .. member.Parts.Skip(1)] };
        Assert.Equal($"m.mdl's first part has 1 polygon groups, the game's model {member.Parts[0].GroupCount}",
            Assert.Single(ModAssets.ModelProblems("m.mdl", ModelWriter.Write(fewer), member)));
        Assert.StartsWith("m.mdl is not a model the game reads", Assert.Single(ModAssets.ModelProblems("m.mdl", new byte[] { 1, 2, 3 }, null)));
    }

    [Fact]
    public void APictureIsRefusedByItsHeadOrItsPixels()
    {
        var good = WW.TestSupport.TestPng.Make(1, 1, 6, 8, [0, 1, 2, 3, 4]);
        Assert.Null(ModAssets.HeadProblem("textures/a.png", good.AsSpan(0, WW.Content.Textures.PngReader.HeadBytes)));
        Assert.Null(ModAssets.PictureProblem("textures/a.png", good));
        Assert.Equal("textures/a.png: it is not a PNG file", ModAssets.HeadProblem("textures/a.png", new byte[40]));
        Assert.StartsWith("textures/a.png: its pixels cannot be read", ModAssets.PictureProblem("textures/a.png", WW.TestSupport.TestPng.Make(4, 4, 6, 8, [0])));
    }

    /// <summary>
    /// A BMP is taken as the game reads its own (24 or 8 bits a pixel, uncompressed); another kind is refused by its head, saying why, and one whose rows run
    /// past its end by its pixels. A PNG and a BMP of one name: the PNG is kept.
    /// </summary>
    [Fact]
    public void ABmpPictureIsReadAsTheGameReadsItsOwn()
    {
        var bmp = WW.TestSupport.TestBmp.Rgb(2, 1, [10, 20, 30, 40, 50, 60]);
        Assert.Null(ModAssets.HeadProblem("textures/a.bmp", bmp.AsSpan(0, ModAssets.HeadBytes)));
        Assert.Null(ModAssets.PictureProblem("textures/a.bmp", bmp));
        var (width, height, rgba) = ModAssets.ReadPicture(bmp);
        Assert.Equal((2, 1), (width, height));
        Assert.Equal(new byte[] { 10, 20, 30, 255, 40, 50, 60, 255 }, rgba);
        Assert.Equal("textures/a.bmp: it is a BMP of 32 bits a pixel: the game reads uncompressed BMPs of 24 or 8 bits (save it so, or as a PNG)",
            ModAssets.HeadProblem("textures/a.bmp", WW.TestSupport.TestBmp.Rgb(2, 1, new byte[6], bits: 32)));
        Assert.StartsWith("textures/a.bmp: it is a BMP of 24 bits a pixel, compressed", ModAssets.HeadProblem("textures/a.bmp", WW.TestSupport.TestBmp.Rgb(2, 1, new byte[6], compression: 1)));
        Assert.Equal("textures/a.bmp: it is not a BMP file", ModAssets.HeadProblem("textures/a.bmp", WW.TestSupport.TestPng.Rgba(1, 1, [0, 0, 0, 255])));
        Assert.Equal("textures/a.png: it is not a PNG file", ModAssets.HeadProblem("textures/a.png", bmp));
        Assert.Equal("textures/a.bmp: the BMP: the pixels run past the file's end", ModAssets.PictureProblem("textures/a.bmp", bmp[..^4]));
        // a PNG and a BMP of one picture: the PNG is kept, the BMP said to be shadowed
        string[] files = ["textures/portrait/PCHEAD00.BMP", "textures/portrait/pchead00.png", "textures/portrait/pchead01.bmp"];
        Assert.Equal(["textures/portrait/pchead00.png", "textures/portrait/pchead01.bmp"], ModAssets.OnePerKey(files, f => f));
        Assert.Equal([("textures/portrait/PCHEAD00.BMP", "textures/portrait/pchead00.png")], ModAssets.Shadowed(files));
    }

    // a monster's model of the game (one with animations and attachment points), or null without the game
    private static string? Monster() => GameFiles.Find("*.mdl", recursive: true)
        .FirstOrDefault(p => p.Replace('\\', '/').Contains("/monster/", StringComparison.OrdinalIgnoreCase) && Path.GetFileName(p).Equals("skeleton.mdl", StringComparison.OrdinalIgnoreCase));
}
