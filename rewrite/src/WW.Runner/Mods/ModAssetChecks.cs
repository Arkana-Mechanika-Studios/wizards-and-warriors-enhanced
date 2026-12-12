using WW.Content;
using WW.Content.Models;
using WW.Content.Mods;
using WW.Runner.Assets;

namespace WW.Runner.Mods;

/// <summary>
/// The checker's look at a mod's pictures and models, each read whole: a picture that does not read as a PNG
/// this version takes, or a model that does not read, whose animations name frames it lacks, or (with the game folder) that lacks a table the rules read of
/// the game's model it replaces, refuses the mod; a picture or a model of a name the game has not (nothing would show or read it) is a warning.
/// </summary>
// new: not in the original
internal static class ModAssetChecks
{
    // the endings of the game's pictures a mod's picture of a file replaces (ModPictures.OfFile's callers)
    private static IEnumerable<string> PictureEndings => [".bmp", ".mip", ".m2k", ".alf"];

    /// <summary>The problems of the assets (each its file in the pack and how to read it), with the game folder when there is one.</summary>
    public static IReadOnlyList<(bool Refuses, string Text)> Of(IReadOnlyList<(string File, Func<byte[]> Read)> assets, IGameFiles? game)
    {
        var problems = new List<(bool, string)>();
        foreach (var (file, read) in assets)
        {
            byte[] bytes;
            try
            {
                bytes = read();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                problems.Add((true, $"{file} cannot be read ({e.Message})"));
                continue;
            }
            if (ModAssets.PictureName(file) is { } name)
            {
                if (ModAssets.PictureProblem(file, bytes) is { } problem)
                {
                    problems.Add((true, problem));
                }
                else if (game is not null && !GameHas(game, name))
                {
                    problems.Add((false, $"{file}: the game has no picture named {name}: nothing shows it"));
                }
                continue;
            }
            var original = game is not null && game.Exists(file) ? Model(game, file) : null;
            problems.AddRange(ModAssets.ModelProblems(file, bytes, original).Select(p => (true, p)));
            if (game is not null && !game.Exists(file))
            {
                problems.Add((false, $"{file}: the game has no model of that path: nothing reads it"));
            }
        }
        return problems;
    }

    // whether the game has a picture of a name: a file's (any of the pictures' endings), a model's texture (the model, its part and texture); a level's
    // texture (wad/) is taken as there (its name is inside a building's .twd, which no list names)
    private static bool GameHas(IGameFiles game, string name)
    {
        if (name.StartsWith(ModAssets.WadFolder, StringComparison.Ordinal))
        {
            return true;
        }
        if (ModelTexture(name) is var (path, part, texture))
        {
            return game.Exists(path) && Model(game, path) is { } model && part < model.Parts.Count && texture < model.Parts[part].Textures.Count;
        }
        return PictureEndings.Any(e => game.Exists(name + e));
    }

    // a model's texture's name (models/PATH/P-T): the model's file, its part and texture; null for another name
    private static (string Path, int Part, int Texture)? ModelTexture(string name)
    {
        var slash = name.LastIndexOf('/');
        var dash = name.IndexOf('-', slash + 1);
        return name.StartsWith(ModAssets.ModelFolder, StringComparison.Ordinal) && slash > ModAssets.ModelFolder.Length && dash > slash + 1
            && int.TryParse(name.AsSpan(slash + 1, dash - slash - 1), System.Globalization.NumberStyles.None, null, out var part)
            && int.TryParse(name.AsSpan(dash + 1), System.Globalization.NumberStyles.None, null, out var texture)
            ? (name[..slash] + ".mdl", part, texture) : null;
    }

    /// <summary>The game's model of a path, or null when it does not read.</summary>
    public static Model? Model(IGameFiles game, string path)
    {
        try
        {
            return ModelReader.Parse(game.Read(path));
        }
        catch (ContentFormatException)
        {
            return null;
        }
    }
}
