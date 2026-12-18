using WW.Runner;
using WW.Runner.Assets;

namespace WW.Host.Common;

// new: create the window drawing and keep its settings across level changes.
internal sealed partial class MenuHost
{
    // Draw the language pack over the game's own pictures and any active mods.
    private IWalkDrawing Drawing(IGameFiles files, IReadOnlyList<string> modelNames, IReadOnlyList<string> bspNames, int? clock, GameMain? host = null)
    {
        files = _language?.Over(files) ?? files;
        // Only the session controller supplies a game loop. Menus and single play keep the original poses.
        var assets = host is null ? new SceneAssets(files) : SceneAssets.ForMultiplayer(files);
        var drawing = _backend.WindowDrawing(_window, assets, modelNames, bspNames, _picture, _settings.Display.Gamma, clock);
        // the interface drawn with the skin, the game's pointer instead of the system's when the skin has one
        InterfaceSkin.Attach(drawing, files, _skinFile, _settings.Display, _scripted ? ScriptedEffectsMs : null, _translation, _language);   // the player's tooltip names
        InterfaceSkin.Apply(drawing.Skin, _settings);              // the tooltips and the help cursors
        if (drawing.Skin is { } skin)
        {
            (skin.Effects, skin.Texts) = (true, _texts);            // the original's wipes and fades in the window; our words (the bars' help lines)
        }
        _window.SystemCursor(drawing.Skin is not { DrawsPointer: true });
        return drawing;
    }

    // the pointer on the 640 x 480 screen, through the drawing's placement of it
    private (int X, int Y) Pointer(IWalkDrawing drawing) => drawing.ToScreen(_window.MousePixel.X, _window.MousePixel.Y, _window.Pixels);
}
