using WW.Content.Models;
using WW.Content.Saves;
using WW.Core.RuleSets;
using WW.Runner.Assets;
using WW.Runner.Mods;
using WW.Runner.Walk;
using WW.TestSupport;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// A mod's pictures and models: a PNG of any size takes a picture's place by its name, its pixels brought to the
/// original's size and a larger one kept as the picture's detail; a model replaces the game's file of its path for every reader; the files of a game that does
/// not play the mod stay the game's; two mods that bring one asset clash unless its bytes are the same; a mod whose model lacks a table the game's model has is
/// refused at start; and a saved game plays a mod's member model and picture in Classic and in Fixed alike.
/// </summary>
// new: tests ModPictures, ModdedGameFiles' assets, ModShelf.Checked and ModContent's asset clashes; replaces nothing in the original
public sealed class ModAssetTests
{
    private const string LongPlay = "lastparty-game00.sav";

    [Fact]
    public void APictureOfAnySizeTakesThePlaceOfTheOriginalsByName()
    {
        var original = new TextureImage(2, 1, [1, 1, 1, 255, 2, 2, 2, 255]);
        // twice as large: the original's size averaged from it, the whole kept as the detail
        var larger = TestPng.Rgba(4, 2, [
            100, 0, 0, 255, 200, 0, 0, 255, 0, 10, 0, 255, 0, 30, 0, 255,
            100, 0, 0, 255, 200, 0, 0, 255, 0, 10, 0, 0, 0, 30, 0, 0,
        ]);
        var made = ModPictures.Over(new Pictures(("wad/wall", larger)), "wad/wall", original);
        Assert.Equal((2, 1), (made.Width, made.Height));
        Assert.Equal(new byte[] { 150, 0, 0, 255, 0, 20, 0, 127 }, made.Rgba);
        Assert.Equal((4, 2), (made.Detail!.Width, made.Detail.Height));
        Assert.Same(made.Detail, made.Sampled);
        // the same size: the mod's pixels; smaller: brought up, no detail; a name no mod has, or a damaged PNG: the original
        Assert.Equal(new byte[] { 9, 9, 9, 255, 8, 8, 8, 0 }, ModPictures.Over(new Pictures(("a", TestPng.Rgba(2, 1, [9, 9, 9, 255, 8, 8, 8, 0]))), "a", original).Rgba);
        var smaller = ModPictures.Over(new Pictures(("a", TestPng.Rgba(1, 1, [5, 6, 7, 255]))), "a", original);
        Assert.Equal(new byte[] { 5, 6, 7, 255, 5, 6, 7, 255 }, smaller.Rgba);
        Assert.Null(smaller.Detail);
        Assert.Same(original, ModPictures.Over(new Pictures(("a", larger)), "b", original));
        Assert.Same(original, ModPictures.Over(new Pictures(("a", larger[..40])), "a", original));
        // a file's picture by its path less its ending
        Assert.NotSame(original, ModPictures.OfFile(new Pictures(("itemicon/i_2hand", larger)), "itemicon/I_2HAND.BMP", original));
    }

    /// <summary>
    /// A BMP in a mod's <c>textures/</c> takes the place of the game's picture of its name as a PNG does (a game file's, by its path less its ending); of the
    /// original's size its see-through is the original's colour key as the BMP has it; a PNG of the same name in the pack wins.
    /// </summary>
    [Fact]
    public void ABmpPictureReplacesTheGamesAsAPngDoes()
    {
        // the original: its first pixel see-through (a masked load's key), the others opaque
        var original = new TextureImage(3, 1, [0, 0, 0, 0, 1, 1, 1, 255, 2, 2, 2, 255]);
        // the game's file touched up: the key colour (pure green) kept at the first pixel and painted at the third
        var bmp = TestBmp.Rgb(3, 1, [0, 255, 0, 200, 100, 50, 0, 255, 0]);
        var mod = Mod("portraits", ("textures/portrait/PCHEAD00.BMP", bmp));
        var playing = ModdedGameFiles.Over(new Pictures(), new ModShelf([mod], new Dictionary<string, string>())).Playing([mod]);
        var made = ModPictures.OfFile(playing, "portrait/PCHEAD00.BMP", original);
        Assert.Equal(new byte[] { 0, 0, 0, 0, 200, 100, 50, 255, 0, 0, 0, 0 }, made.Rgba);
        // an original with nothing see-through: the BMP opaque; another size: opaque, brought to the original's
        Assert.Equal(new byte[] { 0, 255, 0, 255, 200, 100, 50, 255, 0, 255, 0, 255 },
            ModPictures.OfFile(playing, "portrait/pchead00.bmp", new TextureImage(3, 1, new byte[12].Select(_ => (byte)255).ToArray())).Rgba);
        Assert.Equal(new byte[] { 9, 9, 9, 255, 9, 9, 9, 255 },
            ModPictures.Over(new Pictures(("a", TestBmp.Rgb(1, 1, [9, 9, 9]))), "a", new TextureImage(2, 1, new byte[8])).Rgba);
        // a PNG of the same name in the pack is the picture
        var both = Mod("both", ("textures/portrait/pchead00.bmp", bmp), ("textures/portrait/pchead00.png", TestPng.Rgba(1, 1, [7, 7, 7, 255])));
        Assert.Equal(new byte[] { 7, 7, 7, 255, 7, 7, 7, 255, 7, 7, 7, 255 },
            ModPictures.OfFile(ModdedGameFiles.Over(new Pictures(), new ModShelf([both], new Dictionary<string, string>())).Playing([both]), "portrait/PCHEAD00.BMP", original).Rgba);
        // two mods bringing the picture with different files still clash, a BMP and a PNG alike
        Assert.Equal("Mod portraits and Mod both both change textures/portrait/pchead00.png", Assert.Single(ModShelf.Clashes([mod, both])));
    }

    [Fact]
    public void AModsModelAndPicturesAreReadOnlyByAGameThatPlaysIt()
    {
        var folder = new Pictures();
        var mod = Mod("hd", ("models/monster/viper.mdl", [1, 2, 3]), ("textures/itemicon/i_2hand.png", [4, 5]));
        var shelf = new ModShelf([mod], new Dictionary<string, string>());
        var plain = ModdedGameFiles.Over(folder, shelf);
        Assert.False(plain.Exists("models/monster/viper.mdl"));
        Assert.Null(plain.Picture("itemicon/i_2hand"));
        var playing = plain.Playing([mod]);
        Assert.True(playing.Exists("models\\MONSTER\\Viper.MDL"));
        Assert.Equal(new byte[] { 1, 2, 3 }, playing.Read("models/monster/VIPER.mdl"));
        Assert.Equal(new byte[] { 4, 5 }, playing.Picture("itemicon/i_2hand"));
        Assert.Throws<FileNotFoundException>(() => playing.Read("models/monster/bat.mdl"));
    }

    [Fact]
    public void TwoModsBringingOneAssetClashUnlessItsBytesAreTheSame()
    {
        var a = Mod("a", ("textures/itemicon/i_2hand.png", [1]));
        var b = Mod("b", ("textures/itemicon/I_2hand.png", [2]));
        var same = Mod("c", ("textures/itemicon/i_2hand.png", [1]));
        Assert.Equal("Mod a and Mod b both change textures/itemicon/i_2hand.png", Assert.Single(ModShelf.Clashes([a, b])));
        Assert.Empty(ModShelf.Clashes([a, same]));
        Assert.Equal("Mod a and Mod c both set textures/itemicon/i_2hand.png to the same value", Assert.Single(ModShelf.Overlaps([a, same])));
    }

    [Fact]
    public void AModWhoseModelLacksWhatTheGamesHasIsRefusedAtStart()
    {
        if (WalkGameTests.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: ModAssetTests needs the game folder");
            return;
        }
        var files = new FolderGameFiles(game);
        const string Skeleton = "models/monster/skeleton.mdl", Bat = "models/monster/bat.mdl";
        var bat = files.Read(Bat);
        // the bat's model in the skeleton's place lacks the skeleton's animations; the skeleton's own model in its place passes
        var shelf = new ModShelf([Mod("wrong", (Skeleton, bat)), Mod("right", (Skeleton, files.Read(Skeleton)))], new Dictionary<string, string>()).Checked(files);
        Assert.Equal(["right"], shelf.Mods.Select(m => m.Id));
        Assert.StartsWith("models/monster/skeleton.mdl lacks ", shelf.Refused["wrong"]);
        Assert.Contains("animation", shelf.Refused["wrong"]);
        // without the game folder only the model itself is checked
        Assert.Equal(2, new ModShelf([Mod("wrong", (Skeleton, bat)), Mod("right", (Skeleton, bat))], new Dictionary<string, string>()).Checked(null).Mods.Count);
    }

    /// <summary>A saved game marked with a mod reads the mod's member model (the loader's rules tables) and shows its pictures, in Classic and in Fixed.</summary>
    [Theory]
    [InlineData(RulePreset.Classic)]
    [InlineData(RulePreset.Fixed)]
    public void ASavedGamePlaysTheModsModelAndPictureInEitherPreset(RulePreset preset)
    {
        var game = WalkGameTests.GameFolder();
        var path = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", LongPlay));
        if (game is null || path is null || !File.Exists(path))
        {
            TestSettings.NotRun($"NOT RUN: ModAssetTests needs the game folder and fixtures/{LongPlay}");
            return;
        }
        var plain = new FolderGameFiles(game);
        var first = LevelLoader.LoadSave(Marked(File.ReadAllBytes(path), preset), plain);
        var member = ModelCostume.Split(first.MemberModels[0]).File;
        // the mod: the first member's model (its own bytes: a model that passes), read through a counter; the creatures' shadow twice as large
        var reads = 0;
        var model = plain.Read(member);
        var shadow = InterfacePicture(plain, "shadow00.bmp");
        var mod = ModShelf.Read("hd", "1", "HD", [], [],
            [(member, () => { reads++; return model; }), ("textures/shadow00.png", () => TestPng.Rgba(shadow.Width * 2, shadow.Height * 2, new byte[shadow.Width * shadow.Height * 16]))])!;
        var shelf = new ModShelf([mod], new Dictionary<string, string>()).Checked(plain);
        Assert.Single(shelf.Mods);
        var start = LevelLoader.LoadSave(Marked(File.ReadAllBytes(path), preset, new ModMark("hd", "1")), ModdedGameFiles.Over(plain, shelf));
        var walk = new WalkGame(start);
        Assert.Equal($"{preset} + HD", walk.RulesLine);
        Assert.True(reads > 0, "the loader read the member's model from the mod");
        Assert.Same(start.Files, walk.Files);
        var picture = new SceneAssets(walk.Files!).ShadowPicture()!;
        Assert.Equal((shadow.Width * 2, shadow.Height * 2), (picture.Detail!.Width, picture.Detail.Height));
        Assert.Null(new SceneAssets(plain).ShadowPicture()!.Detail);
    }

    // the shadow's size as the game's file has it
    private static (int Width, int Height) InterfacePicture(IGameFiles files, string path)
    {
        var picture = Content.Screens.IndexedPictureReader.Read(files.Read(path), path);
        return (picture.Width, picture.Height);
    }

    // the save with a rules record of the preset and an extras record naming the mods
    private static byte[] Marked(byte[] save, RulePreset preset, params ModMark[] marks)
    {
        var file = SaveFile.Parse(save);
        file.Gap = SaveGap.Join(RulesRecord.Write(preset), marks.Length == 0 ? [] : ExtrasRecord.Write(null, marks));
        return file.Bytes();
    }

    // a mod of these assets (each its file in the pack and its bytes)
    private static InstalledMod Mod(string id, params (string File, byte[] Bytes)[] assets) =>
        ModShelf.Read(id, "1", $"Mod {id}", [], [], assets.Select(a => (a.File, (Func<byte[]>)(() => a.Bytes))))!;

    // a game folder of no file but the pictures a played mod brings, by name
    private sealed class Pictures(params (string Name, byte[] Png)[] pictures) : IGameFiles
    {
        public bool Exists(string path) => false;

        public byte[] Read(string path) => throw new FileNotFoundException(path);

        public byte[]? Picture(string name) => pictures.FirstOrDefault(p => p.Name == name).Png;
    }
}
