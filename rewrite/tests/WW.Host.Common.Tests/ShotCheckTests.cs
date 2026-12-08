using WW.Host.Common.Shots;

namespace WW.Host.Common.Tests;

/// <summary>
/// The shots' check without a GPU or the game: the measure by bands of block means, the verdict against the
/// baseline and the original, the manifest's reading, and the repository's own manifest. The pictures themselves are drawn by rewrite/shots.ps1, outside the gate.
/// </summary>
public sealed class ShotCheckTests
{
    private static readonly ShotTolerance Tolerance = new(Moved: 2.0, Worse: 1.0);

    /// <summary>Equal pictures score 0; black against white scores 255 in every band.</summary>
    [Fact]
    public void EqualPicturesScoreNothingAndBlackAgainstWhiteScoresAll()
    {
        var grey = ShotPicture.Filled(40, 30, 90, 90, 90);
        Assert.Equal(new ShotScore(0, 0, 0, 0), ShotMeasure.Compare(grey, grey));
        var score = ShotMeasure.Compare(ShotPicture.Filled(40, 30, 0, 0, 0), ShotPicture.Filled(40, 30, 255, 255, 255));
        Assert.Equal(new ShotScore(255, 255, 255, 255), score);
    }

    /// <summary>A change in the top third (another sky) shows in the top band only; the whole takes its share.</summary>
    [Fact]
    public void AChangedSkyShowsInTheTopBand()
    {
        var a = ShotPicture.Filled(48, 48, 100, 100, 100);   // 6 x 6 blocks: two rows a band
        var b = ShotPicture.Filled(48, 48, 100, 100, 100);
        for (var y = 0; y < 16; y++)
        {
            for (var x = 0; x < 48; x++)
            {
                b.Rgb[((y * 48) + x) * 3] = 160;   // the top 16 rows redder by 60: 60 / 3 channels = 20 a block
            }
        }
        var score = ShotMeasure.Compare(a, b);
        Assert.Equal(20, score.Top, 6);
        Assert.Equal(0, score.Middle, 6);
        Assert.Equal(0, score.Bottom, 6);
        Assert.Equal(20.0 / 3, score.Overall, 6);
    }

    /// <summary>Block means make the measure robust: a fine dither of two colours equals its mean colour; a pixel's change moves its block only a little.</summary>
    [Fact]
    public void ADitherIsItsMeanAndOnePixelBarelyCounts()
    {
        var dither = ShotPicture.Filled(16, 16, 0, 0, 0);
        for (var i = 0; i < 16 * 16; i++)
        {
            if (((i % 16) + (i / 16)) % 2 == 0)
            {
                (dither.Rgb[i * 3], dither.Rgb[(i * 3) + 1], dither.Rgb[(i * 3) + 2]) = (200, 200, 200);
            }
        }
        Assert.Equal(0, ShotMeasure.Compare(dither, ShotPicture.Filled(16, 16, 100, 100, 100)).Overall, 6);
        var spot = ShotPicture.Filled(16, 16, 0, 0, 0);
        (spot.Rgb[0], spot.Rgb[1], spot.Rgb[2]) = (255, 255, 255);
        Assert.True(ShotMeasure.Compare(ShotPicture.Filled(16, 16, 0, 0, 0), spot).Max < 2);
    }

    /// <summary>Pictures of different sizes are refused, and a crop outside the picture too.</summary>
    [Fact]
    public void DifferentSizesAndFramesOutsideAreRefused()
    {
        Assert.Throws<ArgumentException>(() => ShotMeasure.Compare(ShotPicture.Filled(8, 8, 0, 0, 0), ShotPicture.Filled(9, 8, 0, 0, 0)));
        Assert.Throws<ArgumentException>(() => ShotPicture.Filled(640, 480, 0, 0, 0).Crop(300, 0, 440, 378));
        Assert.Equal((440, 378), (ShotPicture.Filled(640, 480, 0, 0, 0).Crop(100, 0, 440, 378) is var c ? (c.Width, c.Height) : default));
    }

    /// <summary>The crop takes the frame's own pixels.</summary>
    [Fact]
    public void TheCropTakesTheFramesPixels()
    {
        var picture = ShotPicture.Filled(4, 3, 0, 0, 0);
        picture.Rgb[((2 * 4) + 3) * 3] = 77;   // red of (3, 2)
        var part = picture.Crop(2, 1, 2, 2);
        Assert.Equal(77, part.At(1, 1, 0));
        Assert.Equal(0, part.At(0, 0, 0));
    }

    /// <summary>The verdict: no baseline is New; within the tolerance Same; a move past it Changed (Closer when no band got farther); farther from the original Worse.</summary>
    [Fact]
    public void TheVerdictFollowsTheTolerances()
    {
        var before = new ShotScore(10, 6, 4, 6.7);
        Assert.Equal(ShotStatus.New, ShotVerdict.Judge(before, null, null, Tolerance).Status);
        Assert.False(ShotVerdict.Judge(before, null, null, Tolerance).Fails);
        var same = ShotVerdict.Judge(new ShotScore(10.5, 6, 4, 6.8), before, new ShotScore(1.9, 0.2, 0, 0.7), Tolerance);
        Assert.Equal(ShotStatus.Same, same.Status);
        Assert.False(same.Fails);
        var closer = ShotVerdict.Judge(new ShotScore(4, 6, 4, 4.7), before, new ShotScore(8, 0.3, 0, 2.8), Tolerance);
        Assert.Equal(ShotStatus.Changed, closer.Status);
        Assert.True(closer.Fails);
        Assert.True(closer.Closer);
        var worse = ShotVerdict.Judge(new ShotScore(10, 6, 5.5, 7.2), before, new ShotScore(0.5, 0.5, 1.5, 0.8), Tolerance);
        Assert.Equal(ShotStatus.Worse, worse.Status);
        Assert.True(worse.Fails);
        Assert.False(worse.Closer);
    }

    private const string Manifest = """
        {
          "about": ["two spots"],
          "tolerance": {"moved": 3.0, "worse": 0.5},
          "spots": [
            {"name": "outdoor-0714-h2", "group": "outdoor-0714", "draw": "scene", "scene": "scenes/outdoor-0714.wwsc", "frame": 1674,
             "fixture": "save100-game00", "clock": "07:14", "heading": 2, "original": "original/outdoor-0714-h2.png", "crop": [100, 0, 440, 378]},
            {"name": "town-brimloch-hub", "group": "town", "draw": "tour", "tour": "town", "stop": "brimloch-hub", "saves": "saves/town",
             "original": "original/town-brimloch-hub.png", "crop": [0, 0, 640, 480]}
          ]
        }
        """;

    /// <summary>The manifest's spots and tolerances are read; selecting by name or group picks those, an unknown name is refused.</summary>
    [Fact]
    public void TheManifestIsRead()
    {
        var manifest = ShotManifest.Parse(Manifest);
        Assert.Equal(new ShotTolerance(3.0, 0.5), manifest.Tolerance);
        Assert.Equal(2, manifest.Spots.Count);
        var scene = manifest.Spots[0];
        Assert.Equal(("scene", "scenes/outdoor-0714.wwsc", 1674, 2, "07:14", 12), (scene.Draw, scene.Scene, scene.Frame, scene.Heading, scene.Clock, scene.ViewDistance));
        Assert.Equal([100, 0, 440, 378], scene.Crop);
        Assert.Equal(("town", "brimloch-hub"), (manifest.Spots[1].Tour, manifest.Spots[1].Stop));
        Assert.Equal(["town-brimloch-hub"], manifest.Select(["town"]).Select(s => s.Name));
        Assert.Equal(2, manifest.Select([]).Count);
        Assert.Throws<ArgumentException>(() => manifest.Select(["nowhere"]));
    }

    /// <summary>A spot missing what its kind needs, a name twice, a bad crop, an unknown field or kind is refused.</summary>
    [Theory]
    [InlineData("""{"spots": [{"name": "a", "group": "g", "draw": "scene", "original": "o.png", "crop": [0, 0, 1, 1]}]}""")]
    [InlineData("""{"spots": [{"name": "a", "group": "g", "draw": "tour", "tour": "town", "original": "o.png", "crop": [0, 0, 1, 1]}]}""")]
    [InlineData("""{"spots": [{"name": "a", "group": "g", "draw": "movie", "original": "o.png", "crop": [0, 0, 1, 1]}]}""")]
    [InlineData("""{"spots": [{"name": "a", "group": "g", "draw": "scene", "scene": "s", "original": "o.png", "crop": [0, 0, 1]}]}""")]
    [InlineData("""{"spots": [{"name": "a b", "group": "g", "draw": "scene", "scene": "s", "original": "o.png", "crop": [0, 0, 1, 1]}]}""")]
    [InlineData("""{"spots": [{"name": "a", "group": "g", "draw": "scene", "scene": "s", "original": "o.png", "crop": [0, 0, 1, 1], "colour": 1}]}""")]
    public void ABadManifestIsRefused(string json) => Assert.Throws<FormatException>(() => ShotManifest.Parse(json));

    /// <summary>A region is read inside the crop (one past it is refused); a picture's mean colour is its pixels' mean a channel.</summary>
    [Fact]
    public void ARegionIsReadAndMeasured()
    {
        const string Spot = """{"name": "a", "group": "g", "draw": "scene", "scene": "s", "original": "o.png", "crop": [100, 0, 440, 378], "region": [180, 100, 80, 90], "regionWhat": "the face"}""";
        var spot = ShotManifest.Parse($$"""{"spots": [{{Spot}}]}""").Spots[0];
        Assert.Equal([180, 100, 80, 90], spot.Region!);
        Assert.Equal("the face", spot.RegionWhat);
        Assert.Throws<FormatException>(() => ShotManifest.Parse($$"""{"spots": [{{Spot.Replace("[180, 100, 80, 90]", "[400, 100, 80, 90]")}}]}"""));
        var half = new ShotPicture(2, 1, [10, 20, 30, 30, 40, 50]);
        Assert.Equal((20.0, 30.0, 40.0), ShotMeasure.Mean(half));
    }

    /// <summary>
    /// The original's pointer is read inside the crop (one past it is refused) and the blocks it touches are left out of the measure: a white pointer on
    /// the original's black picture counts nothing; without the skip it counts.
    /// </summary>
    // new: Tools 1 (2026-12-04)
    [Fact]
    public void TheOriginalsPointerIsLeftOutOfTheMeasure()
    {
        const string Spot = """{"name": "a", "group": "g", "draw": "scene", "scene": "s", "original": "o.png", "crop": [100, 0, 440, 378], "pointer": [243, 351, 34, 27]}""";
        Assert.Equal([243, 351, 34, 27], ShotManifest.Parse($$"""{"spots": [{{Spot}}]}""").Spots[0].Pointer!);
        Assert.Throws<FormatException>(() => ShotManifest.Parse($$"""{"spots": [{{Spot.Replace("[243, 351, 34, 27]", "[420, 351, 34, 27]")}}]}"""));
        var original = ShotPicture.Filled(48, 48, 0, 0, 0);
        for (var y = 30; y < 40; y++)
        {
            for (var x = 20; x < 30; x++)
            {
                (original.Rgb[((y * 48) + x) * 3], original.Rgb[(((y * 48) + x) * 3) + 1], original.Rgb[(((y * 48) + x) * 3) + 2]) = (255, 255, 255);
            }
        }
        var ours = ShotPicture.Filled(48, 48, 0, 0, 0);
        Assert.True(ShotMeasure.Compare(original, ours).Bottom > 10);
        Assert.Equal(new ShotScore(0, 0, 0, 0), ShotMeasure.Compare(original, ours, [20, 30, 10, 10]));
    }

    /// <summary>A name used twice is refused (the name names the spot's files).</summary>
    [Fact]
    public void ANameTwiceIsRefused()
    {
        const string Spot = """{"name": "a", "group": "g", "draw": "scene", "scene": "s", "original": "o.png", "crop": [0, 0, 1, 1]}""";
        Assert.Throws<FormatException>(() => ShotManifest.Parse($$"""{"spots": [{{Spot}}, {{Spot}}]}"""));
    }

    /// <summary>The repository's manifest reads, its spots are named after their groups and every scene spot compares the original's 3D view.</summary>
    [Fact]
    public void TheRepositorysManifestReads()
    {
        // new: the public repository has neither the shots' tool nor its manifest (they need the private references) nor rewrite/docs; a private
        // checkout keeps rewrite/docs, so a lost manifest there still fails
        if (!File.Exists(ManifestPath()) && !Directory.Exists(Path.Combine(RewriteDir(), "docs")))
        {
            Console.WriteLine("NOT RUN: the shots' manifest (rewrite/a study tool) is not part of the public repository");
            return;
        }
        var manifest = ShotManifest.Parse(File.ReadAllText(ManifestPath()));
        Assert.True(manifest.Spots.Count >= 20);
        Assert.All(manifest.Spots, s => Assert.StartsWith(s.Group, s.Name));
        Assert.All(manifest.Spots.Where(s => s.Draw == "scene"), s => Assert.Equal([100, 0, 440, 378], s.Crop));
    }

    // rewrite/a study tool beside this checkout's tests
    private static string ManifestPath() => Path.Combine(RewriteDir(), "tools", "shots", "spots.json");

    // this checkout's rewrite folder (the source file's place, known at build time)
    private static string RewriteDir([System.Runtime.CompilerServices.CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", ".."));

    /// <summary>The sheet lays a row's pictures side by side under a line of text, and a PNG written by it reads back the same.</summary>
    [Fact]
    public void TheSheetHoldsTheRowsAndReadsBack()
    {
        var red = ShotPicture.Filled(20, 10, 255, 0, 0);
        var sheet = ShotSheet.Compose([new ShotSheet.Row("a", [red, red, red, red]), new ShotSheet.Row("b", [red, red, red, red])]);
        Assert.Equal((4 * 20) + (3 * 4), sheet.Width);
        Assert.Equal(sheet.Rgb, ShotPicture.Read(sheet.Png()).Rgb);
    }
}
