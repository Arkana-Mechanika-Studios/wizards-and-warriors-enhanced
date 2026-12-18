using System.Numerics;
using SDL;
using WW.HostApi;

namespace WW.Host.Sdl.Gpu;

// new: the part of the renderer that draws the spell effects' sprites
internal sealed unsafe partial class GpuRenderer
{
    // The translucent draws, the effects' sprites among them, far to near.
    // new: the renderer's own blend pass
    private (int Draws, long Triangles) SubmitBlended(SDL_GPUCommandBuffer* commands, SDL_GPURenderPass* pass, in Cull all) =>
        Submit(commands, pass, _translucent, _gpu.Translucent, all, pick: false);

    // The far objects (the game never drew these: they pick nothing and hide nothing from the pick), then the sprites.
    // new: the last of the frame's draws
    private void AddFarObjectsAndSprites(in SceneFrame scene, StrategicFocus? focus)
    {
        foreach (ref readonly var o in scene.FarObjectSpan)
        {
            if (focus.HasValue && (o.Kind is SceneObjectKind.Creature or SceneObjectKind.Item || !o.Parent.IsNone))
            {
                continue;
            }
            AddObject(o, pickId: null, show: false);
        }
        AddSprites(scene);
        AddGlows(scene, focus?.Room);
    }

    // The spell effects' sprites of the frame: each a camera-facing square (or a strip, or a turned square, drawn flat by the placing) of its picture at its place, lit
    // fully, with the translucent draws: a mode-4 sprite weighed by its texels' colour indices and darkened to nothing with distance, a translucent or blended one fogged as the rest.
    // orig: drawSprite_, drawSpriteRotated_, Lightning_DrawSegment_ (spelleff.c); Alpha_DisplaySprite_ (alpha.c)
    // the renderer's own drawing; mode 4's weight is asm_TriChunkAlphaFade_'s (SceneSpriteBlend.IndexWeighted)
    private void AddSprites(in SceneFrame scene)
    {
        var view = ViewPoint.Of(scene.Camera);
        foreach (ref readonly var sprite in scene.SpriteSpan)
        {
            var alpha = sprite.Blend == SceneSpriteBlend.Opaque ? 1f : Math.Clamp(sprite.Alpha, 0f, 1f);
            if (sprite.Shape == SceneSpriteShape.Square && sprite.Turn == 0f)
            {
                var offset = new Vector3(sprite.Position.X, sprite.Position.Y, sprite.Position.Z);
                foreach (var part in SceneSprite.BitmapOf(sprite.Item) is { } n ? ChangingSprite(sprite, n, scene) : _poses.Sprite(sprite))
                {
                    AddSprite(sprite, part, new SceneMatrix(1, 0, 0, 0, 1, 0, 0, 0, 1), offset, alpha);
                }
            }
            else if (FlatPlacing(sprite, view) is { } placing)
            {
                foreach (var part in _poses.FlatSprite(sprite))
                {
                    AddSprite(sprite, part, placing.Turn, placing.At, alpha);
                }
            }
        }
    }

    // the part of a sprite whose picture is the frame's changing picture n (a plasma's): its texture (one for each n) filled with this frame's pixels
    // orig: Plasma_Draw_ (spelleff.c); Plasma_Animate_ copies the bitmap to the card's texture each frame (CC_CopyBMP2VTEX_)
    private GpuPart[] ChangingSprite(in SceneSprite sprite, int n, in SceneFrame scene) =>
        n < scene.BitmapCount && _assets.SpriteBitmap(scene.BitmapSpan[n]) is { } picture ? _poses.Sprite(sprite, (nint)_textures.Changing(picture, n + 1)) : [];

    // one part of a sprite through Add (its own alpha kept: unlit, not halved), a mode-4 one shaded as weighed by its indices, a glow picture added to what is behind
    private void AddSprite(in SceneSprite sprite, GpuPart part, SceneMatrix r, Vector3 o, float alpha) =>
        Add(_arena.Mesh, part, r, o, 1f, alpha, ScenePick.None, unlit: true, pickable: false, shading: sprite.Blend switch
        {
            SceneSpriteBlend.IndexWeighted => WeightedShading,
            SceneSpriteBlend.Blended => GlowShading,
            _ => 1f,
        });

    // world.hlsl's Mode.z for a mode-4 sprite and for a glow picture
    private const float WeightedShading = 3f, GlowShading = 4f;

    // The placing of a flat sprite's unit square: a strip's rows run across it (its width, facing the eye) and along it (from its end to its start, so the picture's
    // top row is at the start), centred between its ends; a turned square's rows are the sprite axes turned by its angle, at its size. Null when the eye is on a strip's line.
    // orig: Lightning_DrawSegment_, drawSpriteRotated_ (spelleff.c); the renderer's own facing
    private static (SceneMatrix Turn, Vector3 At)? FlatPlacing(in SceneSprite sprite, in ViewPoint view)
    {
        var start = new Vector3(sprite.Position.X, sprite.Position.Y, sprite.Position.Z);
        if (sprite.Shape == SceneSpriteShape.Strip)
        {
            var end = new Vector3(sprite.To.X, sprite.To.Y, sprite.To.Z);
            var middle = (start + end) * 0.5f;
            var across = Vector3.Cross(end - start, view.Eye - middle);
            if (across.LengthSquared() < 1e-6f)
            {
                return null;
            }
            var right = Vector3.Normalize(across) * sprite.Width;
            var up = start - end;
            var normal = Vector3.Normalize(Vector3.Cross(right, up));
            return (Rows(right, up, normal), middle);
        }
        var (sin, cos) = MathF.SinCos(sprite.Turn);
        var turnedRight = ((view.SpriteRight * cos) + (view.SpriteUp * sin)) * sprite.Width;
        var turnedUp = ((view.SpriteUp * cos) - (view.SpriteRight * sin)) * sprite.Height;
        return (Rows(turnedRight, turnedUp, view.Forward), start);
    }

    private static SceneMatrix Rows(Vector3 x, Vector3 y, Vector3 z) => new(x.X, x.Y, x.Z, y.X, y.Y, y.Z, z.X, z.Y, z.Z);
}
