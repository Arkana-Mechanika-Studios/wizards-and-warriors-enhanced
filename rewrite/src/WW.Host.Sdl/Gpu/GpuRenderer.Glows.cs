using System.Numerics;
using WW.Host.Common.Gpu;
using WW.HostApi;

namespace WW.Host.Sdl.Gpu;

// The part of the renderer that draws the glows the models carry: a dungeon sconce's flame glow.
// orig: Model_Draw_ (model.c); its glows, through Alpha_DrawSpriteFixedSize_ (alpha.c) into the post-process list drawn after the world
internal sealed unsafe partial class GpuRenderer
{
    private readonly List<SceneSprite> _glows = [];

    // Each drawn model's glows (SceneAssets.GlowSprites): a square of its glow picture facing the screen at its moved place, as large as GlowSprite made it, depth-tested,
    // drawn with the translucent draws (far to near) and added to what is behind (world.hlsl's glow branch).
    private void AddGlows(in SceneFrame scene, StrategicRoom? room)
    {
        var view = ViewPoint.Of(scene.Camera);
        _glows.Clear();
        // A sconce on the landing can pull its glow into the shaft after the landing disappears.
        _assets.GlowSprites(scene, _modelNames, _bspNames, view.Eye, view.Forward, _glows,
            room is null ? null : room.Hides);
        foreach (var glow in _glows)
        {
            var placing = Rows(view.Right * glow.Width, view.Up * glow.Height, view.Forward);
            foreach (var part in _poses.FlatSprite(glow))
            {
                AddSprite(glow, part, placing, new Vector3(glow.Position.X, glow.Position.Y, glow.Position.Z), 1f);
            }
        }
    }
}
