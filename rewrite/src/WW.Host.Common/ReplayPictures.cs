using WW.HostApi;
using WW.Recording;
using WW.Runner.Assets;
using WW.Runner.Menus;

namespace WW.Host.Common;

/// <summary>
/// <c>--walk --replay SESSION_DIR --save FILE --game DIR --png FRAME OUT.png</c>: a recorded session's replay (<c>SessionReplay</c>, through <c>SessionFrame</c>) played to a frame and
/// the world drawn there by our renderer (the GPU's without a window, as <c>--png</c>), for a picture pair with the original's capture of the same frame
/// (<c>D6PLAT_TRACE_SHOT</c>): the same camera, the same creatures, the same moment.
/// </summary>
// new: no original counterpart; a viewing aid
internal static class ReplayPictures
{
    /// <summary>Plays the replay to each asked frame (a replay of its own each) and saves the picture.</summary>
    public static void Run(IHostBackend backend, Func<string, string?> option, string[] arguments, int width, int height)
    {
        var folder = option("--replay") ?? throw new ArgumentException("--replay SESSION_DIR is required");
        var save = File.ReadAllBytes(option("--save") ?? throw new ArgumentException("--save FILE is required (the session's fixture)"));
        var gameFolder = new DirectoryGameFiles(option("--game") ?? throw new ArgumentException("--game DIR is required"));
        // the look mods the settings file ticks (--packs DIR's, else those installed): drawn, no hash changes with them (v14c)
        var settingsPath = SettingsFile.PathOf(option);
        var files = Packs.ModPacks.LookFiles(gameFolder, SettingsFile.Read(settingsPath).Packs, settingsPath, option("--packs"), gameExists: true);
        var settings = SettingsFile.WithFlags(new GameSettings(), option, arguments);
        if (option("--size") is not null)
        {
            (width, height) = (settings.Display.Width, settings.Display.Height);
        }
        var pngs = arguments.Select((a, i) => (a, i)).Where(t => t.a == "--png").Select(t => (Frame: int.Parse(arguments[t.i + 1]), Path: arguments[t.i + 2]));
        foreach (var (frame, path) in pngs)
        {
            var (game, output, played) = SessionFrame.Play(folder, save, files, frame);
            using var drawing = InterfaceSkin.Attach(backend.PictureDrawing(settings.Display, option, game, new SceneAssets(files), width, height), files, option("--skin"),
                settings.Display);
            drawing.World(output.Scene, game.LastOverlay, ViewPoint.Of(output.Scene.Camera), "", cursor: null);
            var (w, h, rgba) = drawing.Picture;
            File.WriteAllBytes(path, PngWriter.Encode(w, h, rgba));
            Console.WriteLine($"replay frame {played} -> {path}");
        }
    }
}
