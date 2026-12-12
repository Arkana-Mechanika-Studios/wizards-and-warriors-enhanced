using System.Buffers.Binary;
using WW.Content.Models;
using WW.Content.Screens;
using WW.Content.Textures;

namespace WW.Content.Mods;

/// <summary>
/// A mod's pictures and models: how a file of the pack names what it replaces, and the checks each must pass.
/// A picture is <c>textures/NAME.png</c>, a PNG of any size, or <c>textures/NAME.bmp</c>, a BMP the game itself reads (24 or 8 bits a pixel, uncompressed:
/// the game's own files, as they are or touched up), and replaces the picture of that name (<see cref="PictureKey"/>, one key for either); a model is
/// <c>models/PATH.mdl</c>, in the original's format, and replaces the game's file <c>models/PATH.mdl</c> (<see cref="ModelKey"/>). Keys are the pack's paths
/// in lower case with '/'.
/// </summary>
// new: not in the original
public static class ModAssets
{
    /// <summary>The pack's folder of pictures.</summary>
    public const string TextureFolder = "textures/";

    /// <summary>The pack's folder of models: the game's own <c>models/</c>, path for path.</summary>
    public const string ModelFolder = "models/";

    /// <summary>The name of a level's texture (a building's <c>.twd</c>, by the texture's own name): <c>wad/NAME</c>.</summary>
    public const string WadFolder = "wad/";

    /// <summary>The bytes of a picture's head the start reads (<see cref="HeadProblem"/>): a PNG's signature and header chunk, a BMP's headers to its compression.</summary>
    public const int HeadBytes = 34;

    // a BMP's fields: the pixels' offset, the width and height, the bits a pixel, the compression (RgbPictureReader's)
    private const int BmpWidthAt = 18, BmpHeightAt = 22, BmpBitsAt = 28, BmpCompressionAt = 30;

    /// <summary>Whether a pack's file (its path from the top) is a picture or a model of a mod.</summary>
    public static bool IsAsset(string file) => PictureName(file) is not null || IsModel(file);

    /// <summary>The name a pack's <c>textures/NAME.png</c> or <c>textures/NAME.bmp</c> replaces (<c>itemicon/i_2hand</c>), or null when the file is not one.</summary>
    public static string? PictureName(string file) =>
        file.StartsWith(TextureFolder, StringComparison.OrdinalIgnoreCase) && (IsPng(file) || IsBmp(file))
            && file.Length > TextureFolder.Length + 4 ? file[TextureFolder.Length..^4].Replace('\\', '/').ToLowerInvariant() : null;

    /// <summary>Whether a pack's file is a BMP (<c>.bmp</c>, any case): a picture read as the game reads its own.</summary>
    public static bool IsBmp(string file) => file.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether a pack's file is a model (<c>models/PATH.mdl</c>).</summary>
    public static bool IsModel(string file) =>
        file.StartsWith(ModelFolder, StringComparison.OrdinalIgnoreCase) && file.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase);

    // whether a pack's file is a PNG
    private static bool IsPng(string file) => file.EndsWith(".png", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The key of a pack's asset: a picture's is <see cref="PictureKey"/> of its name (a PNG and a BMP of one name are one picture), a model's its path
    /// (<see cref="Key"/>).
    /// </summary>
    public static string AssetKey(string file) => PictureName(file) is { } name ? PictureKey(name) : Key(file);

    /// <summary>
    /// The BMPs of a pack's files that a PNG of the same picture's name shadows: the PNG is used (it may carry see-through and any size), each BMP left out with
    /// the PNG it yields to.
    /// </summary>
    public static IReadOnlyList<(string Bmp, string Png)> Shadowed(IEnumerable<string> files)
    {
        var pictures = files.Where(f => PictureName(f) is not null).ToList();
        return [.. pictures.Where(IsBmp).SelectMany(b => pictures.Where(p => IsPng(p) && PictureName(p) == PictureName(b)).Take(1).Select(p => (b, p)))];
    }

    /// <summary>The pack's assets with one file a key (<see cref="AssetKey"/>): a PNG before a BMP of its name, else the first.</summary>
    public static IEnumerable<T> OnePerKey<T>(IEnumerable<T> assets, Func<T, string> file) =>
        assets.Where(a => IsAsset(file(a))).OrderBy(a => IsBmp(file(a))).DistinctBy(a => AssetKey(file(a)));

    /// <summary>The key of a picture by its name: the pack's file, <c>textures/NAME.png</c>.</summary>
    public static string PictureKey(string name) => TextureFolder + name.ToLowerInvariant() + ".png";

    /// <summary>The key of a game file's model, <c>models/monster/viper.mdl</c>: the game's path in lower case, which is the pack's file too.</summary>
    public static string ModelKey(string path) => Key(path);

    /// <summary>The key of a pack's file or a game's path: in lower case, with '/'.</summary>
    public static string Key(string file) => file.Replace('\\', '/').ToLowerInvariant();

    /// <summary>
    /// The name of a picture made from a game file: its path in lower case without its ending (<c>itemicon/I_2HAND.BMP</c> is <c>itemicon/i_2hand</c>).
    /// </summary>
    public static string FileName(string path)
    {
        var name = path.Replace('\\', '/');
        var dot = name.LastIndexOf('.');
        return (dot > name.LastIndexOf('/') ? name[..dot] : name).ToLowerInvariant();
    }

    /// <summary>The name of a building's texture by its name in the <c>.twd</c>: <c>wad/020522wall-top</c>.</summary>
    public static string WadName(string texture) => WadFolder + texture.ToLowerInvariant();

    /// <summary>The name of a model's texture: the model's path without its ending, the part and the texture (<c>models/monster/viper/0-3</c>).</summary>
    public static string ModelTextureName(string modelPath, int part, int texture) => $"{FileName(modelPath)}/{part}-{texture}";

    /// <summary>
    /// What refuses a picture from its first bytes (<see cref="HeadBytes"/>), by its file's ending: a <c>.png</c> that is not a PNG, is interlaced, or past
    /// <see cref="PngReader.MostSide"/> pixels a side; a <c>.bmp</c> that is not an uncompressed BMP of 24 or 8 bits a pixel (what the game reads), or past
    /// that size (the start's check, which reads no more of a picture); null when the head is right.
    /// </summary>
    public static string? HeadProblem(string file, ReadOnlySpan<byte> head)
    {
        try
        {
            if (IsBmp(file))
            {
                BmpHeader(head);
            }
            else
            {
                _ = PngReader.Header(head);
            }
            return null;
        }
        catch (ContentFormatException e)
        {
            return $"{file}: {e.Message}";
        }
    }

    /// <summary>What refuses a picture read whole (the checker's): the head's problems, or its pixels that cannot be read; null when it reads.</summary>
    public static string? PictureProblem(string file, ReadOnlyMemory<byte> bytes)
    {
        if (HeadProblem(file, bytes.Span) is { } problem)
        {
            return problem;
        }
        try
        {
            _ = ReadPicture(bytes);
            return null;
        }
        catch (ContentFormatException e)
        {
            return $"{file}: {e.Message}";
        }
    }

    /// <summary>Whether a picture's bytes are a BMP's (they start "BM"); else they are taken for a PNG.</summary>
    public static bool IsBmpBytes(ReadOnlySpan<byte> bytes) => bytes.Length >= 2 && bytes[0] == (byte)'B' && bytes[1] == (byte)'M';

    /// <summary>
    /// A mod's picture read whole: a BMP (<see cref="IsBmpBytes"/>) as the game reads its own (<see cref="RgbPictureReader"/>: every pixel opaque), else a PNG
    /// (<see cref="PngReader"/>); its width, height and RGBA rows from the top.
    /// </summary>
    /// <exception cref="ContentFormatException">Not a picture this version takes, or damaged (with why).</exception>
    public static (int Width, int Height, byte[] Rgba) ReadPicture(ReadOnlyMemory<byte> bytes)
    {
        if (!IsBmpBytes(bytes.Span))
        {
            return PngReader.Read(bytes.Span);
        }
        BmpHeader(bytes.Span);
        var picture = RgbPictureReader.Read(bytes, "the BMP");
        return (picture.Width, picture.Height, picture.Rgba);
    }

    // a BMP's head as the game reads its pictures: "BM", uncompressed, 24 or 8 bits a pixel, a size within PngReader.MostSide a side
    private static void BmpHeader(ReadOnlySpan<byte> head)
    {
        if (head.Length < HeadBytes || !IsBmpBytes(head))
        {
            throw new ContentFormatException("it is not a BMP file");
        }
        var bits = BinaryPrimitives.ReadUInt16LittleEndian(head[BmpBitsAt..]);
        if (bits is not (24 or 8) || BinaryPrimitives.ReadUInt32LittleEndian(head[BmpCompressionAt..]) != 0)
        {
            throw new ContentFormatException($"it is a BMP of {bits} bits a pixel{(bits is 24 or 8 ? ", compressed" : "")}: the game reads uncompressed BMPs of 24 or 8 bits"
                + " (save it so, or as a PNG)");
        }
        var (width, height) = (BinaryPrimitives.ReadInt32LittleEndian(head[BmpWidthAt..]), Math.Abs(BinaryPrimitives.ReadInt32LittleEndian(head[BmpHeightAt..])));
        if (width <= 0 || height <= 0 || width > PngReader.MostSide || height > PngReader.MostSide)
        {
            throw new ContentFormatException($"it is {width} x {height} pixels: at most {PngReader.MostSide} a side");
        }
    }

    /// <summary>
    /// What refuses a mod's model: it does not read as an <c>.mdl</c>, or a part lacks frame 0 (every object's height is its frame 0's: the original stops
    /// with "Frame# Not Loaded"); and, against the game's model it replaces (<paramref name="original"/>, when the game folder is known), each table the rules
    /// read of that model that it lacks: an animation the original has (its frames and action frame are the mod's own, as the game's models play theirs:
    /// a frame past the last shows the last, a reduced model's dropped frames are never asked for), an attachment point the original places in every frame
    /// (the hands, the shield, the helm, a rider's seat: 28 at most), the original's polygon groups (a member's eyes) and its overlays (a member's costume
    /// and face). Each problem is a sentence; none: the model is used.
    /// </summary>
    public static IReadOnlyList<string> ModelProblems(string file, ReadOnlyMemory<byte> bytes, Model? original)
    {
        Model model;
        try
        {
            model = ModelReader.Parse(bytes);
        }
        catch (ContentFormatException e)
        {
            return [$"{file} is not a model the game reads ({e.Message})"];
        }
        var problems = new List<string>();
        if (!Stored(model, 0))
        {
            problems.Add($"{file}: a part does not store frame 0, which every object's height is taken from");
        }
        if (original is not null)
        {
            problems.AddRange(Against(file, model, original));
        }
        return problems;
    }

    // the tables the rules read of the model it replaces, which the mod's model must have too
    private static List<string> Against(string file, Model model, Model original)
    {
        var problems = new List<string>();
        var lacked = Enumerable.Range(0, original.Animations.Count)
            .Where(s => original.Animations[s] is not { First: 0, Last: 0 } && (s >= model.Animations.Count || model.Animations[s] is { First: 0, Last: 0 })).ToList();
        if (lacked.Count > 0)
        {
            problems.Add($"{file} lacks {Count(lacked.Count, "animation")} the game's model has: {Listed(lacked)}");
        }
        var points = Enumerable.Range(0, original.Attachments.Count)
            .Where(p => original.Attachments[p].Frames.Count > 0 && (p >= model.Attachments.Count || model.Attachments[p].Frames.Count < Math.Min(model.FrameCount, original.Attachments[p].Frames.Count)))
            .ToList();
        if (points.Count > 0)
        {
            problems.Add($"{file} lacks {Count(points.Count, "attachment point")} the game's model places in every frame: {Listed(points)}");
        }
        if (original.Parts.Count > 0 && (model.Parts.Count == 0 || model.Parts[0].GroupCount < original.Parts[0].GroupCount))
        {
            problems.Add($"{file}'s first part has {(model.Parts.Count == 0 ? 0 : model.Parts[0].GroupCount)} polygon groups, the game's model {original.Parts[0].GroupCount}");
        }
        if (original.Parts.Count > 0 && original.Parts[0].TextureExtras.Count > (model.Parts.Count == 0 ? 0 : model.Parts[0].TextureExtras.Count))
        {
            problems.Add($"{file}'s first part has fewer overlays (a costume, a face) than the game's model's {original.Parts[0].TextureExtras.Count}");
        }
        return problems;
    }

    // whether every part stores a frame's vertices
    private static bool Stored(Model model, int frame) =>
        model.Parts.All(p => frame < p.Frames.Count && p.Frames[frame].Vertices is not null);

    private static string Count(int n, string what) => $"{n} {what}{(n == 1 ? "" : "s")}";

    // numbers as the player reads them, the first few
    private static string Listed(IReadOnlyList<int> numbers)
    {
        const int Shown = 8;
        var named = string.Join(", ", numbers.Take(Shown));
        return numbers.Count > Shown ? $"{named} and {numbers.Count - Shown} more" : named;
    }
}
