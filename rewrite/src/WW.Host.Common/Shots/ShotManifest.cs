using System.Text.Json;
using System.Text.Json.Serialization;

namespace WW.Host.Common.Shots;

/// <summary>
/// One spot of the shots' check (rewrite/a study tool): what the original showed there (its stored capture, under the references folder, and the
/// frame of it to compare) and how our build draws the same view. <see cref="Draw"/> is <c>scene</c> (a scene file of the original's run, drawn by our GPU
/// renderer at <see cref="Frame"/>: the same camera and objects) or <c>tour</c> (a stop of the screen tour, <c>--menu-pictures --gpu-pictures</c>).
/// <see cref="Fixture"/>, <see cref="Clock"/> and <see cref="Heading"/> say how the original's run was made; no pixels live in the repository.
/// </summary>
// new: no original counterpart; the shots' check
internal sealed record ShotSpot
{
    public required string Name { get; init; }

    /// <summary>The sheet the spot is drawn on (spots of one group share a sheet).</summary>
    public required string Group { get; init; }

    /// <summary>What the spot shows, for the summary.</summary>
    public string What { get; init; } = "";

    /// <summary><c>scene</c> or <c>tour</c>.</summary>
    public required string Draw { get; init; }

    /// <summary>The original's capture, a PNG under the references folder.</summary>
    public required string Original { get; init; }

    /// <summary>The part of the capture compared: x, y, width, height (the 3D view is 440 x 378 at 100, 0 of the 640 x 480 screen). Our picture is drawn at its size.</summary>
    public required int[] Crop { get; init; }

    /// <summary>For <c>scene</c>: the scene file under the references folder and its frame.</summary>
    public string? Scene { get; init; }

    public int Frame { get; init; }

    /// <summary>For <c>scene</c>: the original's view distance in tiles when it was recorded (its graphics options; 12 the medium options).</summary>
    public int ViewDistance { get; init; } = 12;

    /// <summary>For <c>tour</c>: the tour's group (<c>town</c>, ...), the stop's picture name and the save folder (a roster) under the references folder.</summary>
    public string? Tour { get; init; }

    public string? Stop { get; init; }

    public string? Saves { get; init; }

    /// <summary>The original's run: the fixture it loaded, the game clock and the heading (quarter turns from the start), for the reader.</summary>
    public string Fixture { get; init; } = "";

    public string Clock { get; init; } = "";

    public int Heading { get; init; }

    /// <summary>
    /// A part of the picture measured on its own (x, y, width, height inside the crop: a creature's face, say), named by <see cref="RegionWhat"/>; the summary
    /// gives its mean colour in ours and in the original and their block difference. Null: none. It does not take part in the verdict.
    /// </summary>
    public int[]? Region { get; init; }

    public string RegionWhat { get; init; } = "";

    /// <summary>
    /// The original's mouse pointer in its capture (x, y, width, height inside the crop): the blocks it touches are left out of every measure against the
    /// original (ours, the baseline's, the region's), so the pointer the capture shows and ours does not (or draws in another shape) is not counted. Null: the
    /// capture shows none there.
    /// </summary>
    // new: Tools 1 (2026-12-04)
    public int[]? Pointer { get; init; }
}

/// <summary>
/// The tolerances: a spot fails when our picture lies more than <see cref="Moved"/> from its accepted baseline in any band, or more than <see cref="Worse"/>
/// farther from the original than the baseline did in any band (<see cref="ShotScore"/> units, 0 to 255).
/// </summary>
// new: no original counterpart; the shots' check
internal sealed record ShotTolerance(double Moved = 2.0, double Worse = 1.0);

/// <summary>The spots and the tolerances, read from the manifest's JSON.</summary>
// new: no original counterpart; the shots' check
internal sealed record ShotManifest(IReadOnlyList<ShotSpot> Spots, ShotTolerance Tolerance)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    // the file's shape: the "about" lines, the tolerances, the spots
    // new: the manifest file's JSON shape
    private sealed record Shape(string[]? About, ShotTolerance? Tolerance, List<ShotSpot> Spots);

    /// <summary>Reads the manifest; a spot without what its kind needs, a frame outside the capture or a name twice is refused (<see cref="FormatException"/>).</summary>
    public static ShotManifest Parse(string json)
    {
        Shape file;
        try
        {
            file = JsonSerializer.Deserialize<Shape>(json, Options) ?? throw new FormatException("the manifest is empty");
        }
        catch (JsonException e)
        {
            throw new FormatException("the manifest cannot be read: " + e.Message, e);
        }
        var names = new HashSet<string>();
        foreach (var spot in file.Spots ?? [])
        {
            string Fail(string why) => throw new FormatException($"spot {spot.Name}: {why}");
            if (!names.Add(spot.Name))
            {
                Fail("the name is used twice");
            }
            if (spot.Name.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-'))
            {
                Fail("a name has only letters, digits and '-' (it names files)");
            }
            if (spot.Crop is not { Length: 4 } || spot.Crop[0] < 0 || spot.Crop[1] < 0 || spot.Crop[2] <= 0 || spot.Crop[3] <= 0)
            {
                Fail("crop is x, y, width, height");
            }
            if (spot.Region is { } r && (r.Length != 4 || r[0] < 0 || r[1] < 0 || r[2] <= 0 || r[3] <= 0 || r[0] + r[2] > spot.Crop[2] || r[1] + r[3] > spot.Crop[3]))
            {
                Fail("region is x, y, width, height inside the crop");
            }
            if (spot.Pointer is { } m && (m.Length != 4 || m[0] < 0 || m[1] < 0 || m[2] <= 0 || m[3] <= 0 || m[0] + m[2] > spot.Crop[2] || m[1] + m[3] > spot.Crop[3]))
            {
                Fail("pointer is x, y, width, height inside the crop");
            }
            _ = spot.Draw switch
            {
                "scene" when spot.Scene is null => Fail("a scene spot names its scene file"),
                "tour" when spot.Tour is null || spot.Stop is null || spot.Saves is null => Fail("a tour spot names its tour, stop and saves"),
                "scene" or "tour" => "",
                _ => Fail($"draw is scene or tour, not '{spot.Draw}'"),
            };
        }
        return new ShotManifest(file.Spots ?? [], file.Tolerance ?? new ShotTolerance());
    }

    /// <summary>The spots named in <paramref name="only"/> (all when it is empty); a name not in the manifest is refused.</summary>
    public IReadOnlyList<ShotSpot> Select(IReadOnlyCollection<string> only)
    {
        var unknown = only.Where(n => Spots.All(s => s.Name != n && s.Group != n)).ToList();
        if (unknown.Count > 0)
        {
            throw new ArgumentException("no spot or group named " + string.Join(", ", unknown));
        }
        return only.Count == 0 ? Spots : Spots.Where(s => only.Contains(s.Name) || only.Contains(s.Group)).ToList();
    }
}
