using WW.Content.Maps;
using WW.Content.Saves;
using WW.Core.Automap;

namespace WW.Content.Tests.Saves;

/// <summary>
/// The level maps' files: every map file of the game reads (its parts, their sizes in blocks and pictures); the explored masks' and markers' files the game
/// folder and the fixtures' archives hold, read into their level's map and written again, give back their bytes (the run-length code is the original's,
/// byte for byte); an archive's automap part split into its files and packed again gives back its bytes. Without the game folder the tests do nothing.
/// </summary>
// new: tests LevelMapFile (orig: jhpMap_Create_, jhpMap_InitBigView_), AutomapFiles (orig: jhpMap_SaveFogTempFile_, jhpMap_ReadFogTempFile_,
// jhpMap_SaveMarkerTempFile_, jhpMap_ReadMarkerTempFile_) and GameArchive.AutomapFiles (orig: jhpMap_ReadAllFogMasks_, jhpMap_ReadAllMarkers_)
public sealed class AutomapFilesTests
{
    // the parts of each level's map, levels 0 to 12
    private static readonly int[] PartsByLevel = [3, 5, 14, 4, 6, 8, 5, 9, 6, 2, 1, 1, 6];

    private static readonly string[] Fixtures = ["save100-game00.sav", "lastparty-game00.sav", "solobegin-game02.sav", "treeend-game03.sav", "product-tour-game00.sav"];

    [Fact]
    public void EveryLevelsMapFileReads()
    {
        if (GameFiles.Directory is not { } game)
        {
            return;
        }
        for (var level = 0; level < PartsByLevel.Length; level++)
        {
            var file = LevelMapFile.Parse(File.ReadAllBytes(Path.Combine(game, LevelMapFile.FileName(level))));
            Assert.Equal(PartsByLevel[level], file.PartCount);
            var parts = file.NewParts(_ => null);
            for (var p = 0; p < parts.Count; p++)
            {
                Assert.Equal(parts[p].Width * parts[p].Height, file.Pixels(p).Length);
                Assert.Equal(256, file.Palette(p).Length);
                Assert.All(parts[p].Ground, mask => Assert.Equal(AutomapPart.MaskBytes, mask.Length));
            }
        }
        // level 0's outdoor part: 10 x 10 blocks over the world box (0, 0) to (327,395.8, 294,912)
        var outdoor = LevelMapFile.Parse(File.ReadAllBytes(Path.Combine(game, LevelMapFile.FileName(0)))).NewParts(_ => null)[2];
        Assert.Equal((10, 10, 0f, 294912f), (outdoor.BlocksWide, outdoor.BlocksHigh, outdoor.Min.X, outdoor.Max.Z));
    }

    [Fact]
    public void TheGameFoldersAndTheFixturesMapFilesAreWrittenAgainAsTheyWere()
    {
        if (GameFiles.Directory is not { } game)
        {
            return;
        }
        var files = new List<(string Name, byte[] Bytes)>();
        foreach (var name in Directory.GetFiles(Path.Combine(game, "maps")).Where(f => f.EndsWith(".fog", StringComparison.Ordinal) || f.EndsWith(".mrk", StringComparison.Ordinal)))
        {
            files.Add((Path.GetFileName(name), File.ReadAllBytes(name)));
        }
        foreach (var fixture in Fixtures.Select(f => Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", f))).Where(File.Exists))
        {
            var save = SaveFile.Parse(File.ReadAllBytes(fixture));
            foreach (var archive in new[] { save.Archive, save.AdventureArchive }.OfType<byte[]>().Where(a => GameArchive.IsArchive(a)))
            {
                var block = GameArchive.Parse(archive).Automap;
                var (fog, markers) = GameArchive.AutomapFiles(block);
                Assert.Equal(block, GameArchive.AutomapOf(fog, markers));
                files.AddRange(fog.Concat(markers).Select(f => (f.Name, f.Bytes)));
            }
        }
        Assert.NotEmpty(files);
        foreach (var (name, bytes) in files)
        {
            var level = int.Parse(name[4..name.IndexOf('.')], System.Globalization.CultureInfo.InvariantCulture);
            var map = new LevelAutomap(level, LevelMapFile.Parse(File.ReadAllBytes(Path.Combine(game, LevelMapFile.FileName(level)))).NewParts(_ => null), FogRays.Game);
            if (name.EndsWith(".fog", StringComparison.Ordinal))
            {
                AutomapFiles.ReadFog(map, bytes);
                Assert.Equal(bytes, AutomapFiles.Fog(map));
            }
            else
            {
                AutomapFiles.ReadMarkers(map, bytes);
                Assert.Equal(bytes, AutomapFiles.Markers(map));
            }
        }
    }

    [Fact]
    public void AMarkerIsWrittenAndReadBack()
    {
        var part = new AutomapPart(default, new Core.Vec3(1, 1, 1), -1, 1, 1, [new byte[AutomapPart.MaskBytes]]);
        var map = new LevelAutomap(3, [part], FogRays.Game);
        Assert.Equal(-2, part.AddMarker(128, 0, 0, "outside"));
        Assert.Equal(0, part.AddMarker(10, 20, 2, "Gareth's hut"));
        var file = AutomapFiles.Markers(map);
        Assert.Equal(4 + 12 + 256, file.Length);
        var again = new LevelAutomap(3, [new AutomapPart(default, new Core.Vec3(1, 1, 1), -1, 1, 1, [new byte[AutomapPart.MaskBytes]])], FogRays.Game);
        AutomapFiles.ReadMarkers(again, file);
        Assert.Equal(new AutomapMarker(10, 20, 2, "Gareth's hut"), again.Parts[0].MarkerSlots[0]! with { TextField = null });
    }
}
