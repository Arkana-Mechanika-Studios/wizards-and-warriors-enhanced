using WW.HostApi;
using WW.Runner.Assets;

namespace WW.Host.Sdl.Gpu;

/// <summary>
/// The GPU's copy of each model pose drawn so far (a model at an animation frame: its batches and its sprites), placed in the pose arena on first use and kept.
/// A sprite becomes a square of four vertices around its centre, its corners' offsets in the lightmap u v (the vertex shader turns them to face the camera).
/// When the arena is full every pose is forgotten and made again as it is drawn (the renderer has waited for the last frame, so nothing reads the old ones).
/// </summary>
// new: no original counterpart; the original decodes a pose's vertex paths every time it draws (Part_Draw_)
internal sealed class PoseCache(GpuUploads uploads, GpuTextures textures, SceneAssets assets, GpuArena arena)
{
    private readonly Dictionary<(string Model, int Frame, ulong Phases, uint Hidden), GpuPart[]> _poses = [];
    private readonly int[] _square = [0, 1, 2, 0, 2, 3];
    private readonly float[] _corners = new float[4 * MeshBatch.Stride];

    /// <summary>Poses made since the start, and times the arena was emptied.</summary>
    public (int Made, int Resets) Counts { get; private set; }

    /// <summary>The parts of a model at a frame, without its hidden groups (empty for a model not in the game folder).</summary>
    public GpuPart[] Pose(string model, int frame, ulong phases = 0, uint hidden = 0, bool member = false)
    {
        frame = assets.GeometryFrame(model, frame, member);
        return Cached((model, frame, phases, hidden), () => Build(model, frame, phases, hidden, member));
    }

    /// <summary>
    /// The part of a spell effect's sprite (<see cref="SceneSprite"/>): its picture's square, as wide and high as the sprite is, around the origin (the vertex shader turns
    /// it to face the camera); empty when the game folder has no picture. Made once for each picture and size.
    /// </summary>
    // orig: drawSprite_ (spelleff.c)
    // new: the pose arena also holds the sprites of the spell effects
    public unsafe GpuPart[] Sprite(SceneSprite sprite) =>
        Cached(($"sprite {sprite.Item} {sprite.Width} {sprite.Height}", sprite.Frame, 0, 0),
            () => assets.EffectSprite(sprite) is { } picture ? SpriteBuilder(sprite, (nint)textures.Of(picture)) : new MeshBuilder());

    /// <summary>
    /// The part of a sprite whose picture changes from frame to frame (a plasma's: <see cref="SceneSprite.Bitmap"/>), drawn with a texture the caller keeps filled:
    /// made once for each item and size, as <see cref="Sprite(SceneSprite)"/>.
    /// </summary>
    // orig: Plasma_Draw_ (spelleff.c)
    public GpuPart[] Sprite(SceneSprite sprite, nint texture) =>
        Cached(($"changing sprite {sprite.Item} {sprite.Width} {sprite.Height}", 0, 0, 0), () => SpriteBuilder(sprite, texture));

    /// <summary>
    /// The part of a sprite drawn flat (a strip, a turned square): its picture's square of side 1 in the x y plane around the origin, the picture's top row at +y;
    /// the placing's rows give it its size and its facing. Made once for each picture.
    /// </summary>
    // orig: drawSpriteRotated_, Lightning_DrawSegment_ (spelleff.c)
    public GpuPart[] FlatSprite(SceneSprite sprite) =>
        Cached(($"flat sprite {sprite.Item} {sprite.Blend == SceneSpriteBlend.Opaque}", sprite.Frame, 0, 0), () => FlatBuilder(sprite));

    /// <summary>
    /// The part of a tree's crown (<see cref="SceneAssets.TreeCrown"/>): its picture's square, as wide and high as the sprite is, around the origin (the vertex shader
    /// turns it to face the camera); empty for a model without one. Made once for each model, frame and phases.
    /// </summary>
    // orig: AddTreeSprite_ (tnew.c); its square of the sprite's half sizes around the moved centre, in camera space
    public GpuPart[] Crown(string model, int frame, ulong phases) =>
        Cached(($"crown {model}", frame, phases, 0), () => SquareBuilder(assets.TreeCrown(model, frame, phases)));

    /// <summary>
    /// The part of a floating model's sprite (<see cref="SceneAssets.FloatedSprite"/>), made as <see cref="Crown"/> is: placed apart by the renderer.
    /// </summary>
    // orig: Part_DrawSpriteLocY_ (model.c); its square of the sprite's half sizes around the moved centre
    public GpuPart[] Floated(string model, int frame, ulong phases, uint hidden) =>
        Cached(($"floated {model}", frame, phases, hidden), () => SquareBuilder(assets.FloatedSprite(model, frame, phases, hidden)));

    // a sprite's square around the origin, facing the camera (none for no sprite)
    private unsafe MeshBuilder SquareBuilder(MeshSprite? sprite)
    {
        var builder = new MeshBuilder();
        if (sprite is not null)
        {
            float halfWidth = sprite.Width / 2f, halfHeight = sprite.Height / 2f;
            Corner(0, 0f, 0f, 0f, -halfWidth, halfHeight, 0f, 0f);
            Corner(1, 0f, 0f, 0f, halfWidth, halfHeight, 1f, 0f);
            Corner(2, 0f, 0f, 0f, halfWidth, -halfHeight, 1f, 1f);
            Corner(3, 0f, 0f, 0f, -halfWidth, -halfHeight, 0f, 1f);
            builder.Add(_corners, _square, (nint)textures.Of(sprite.Texture), (nint)textures.White, MeshStyle.Masked, FacingOf(sprite));
        }
        return builder;
    }

    // a model's sprite faces the camera, or turns about the vertical only (its first part y-locked)
    private static Facing FacingOf(MeshSprite sprite) => sprite.YLocked ? Facing.Upright : Facing.Camera;

    /// <summary>
    /// The part of a polygon given in world places (a shadow's): drawn translucent with its picture, not kept (the next frame gives its own); it goes into the
    /// arena as a pose does and is forgotten when the arena is emptied.
    /// </summary>
    // new: the pose arena also holds the frame's shadow polygons
    public unsafe GpuPart[] Polygon((ReadOnlyMemory<float> Vertices, ReadOnlyMemory<int> Indices) polygon, TextureImage picture, int? changingKey = null)
    {
        var builder = new MeshBuilder();
        var texture = changingKey is int key ? textures.Changing(picture, key) : textures.Of(picture);
        builder.Add(polygon.Vertices.Span, polygon.Indices.Span, (nint)texture, (nint)textures.White, MeshStyle.Masked | MeshStyle.Translucent);
        return builder.BuildInto(arena, uploads) ?? Again(builder);
    }

    // the unit square of the sprite's picture, not turned by the shader
    private unsafe MeshBuilder FlatBuilder(SceneSprite sprite)
    {
        var builder = new MeshBuilder();
        if (assets.EffectSprite(sprite) is { } picture)
        {
            var style = sprite.Blend == SceneSpriteBlend.Opaque ? MeshStyle.Masked : MeshStyle.Masked | MeshStyle.Translucent;
            Corner(0, -0.5f, 0.5f, 0f, 0f, 0f, 0f, 0f);
            Corner(1, 0.5f, 0.5f, 0f, 0f, 0f, 1f, 0f);
            Corner(2, 0.5f, -0.5f, 0f, 0f, 0f, 1f, 1f);
            Corner(3, -0.5f, -0.5f, 0f, 0f, 0f, 0f, 1f);
            builder.Add(_corners, _square, (nint)textures.Of(picture), (nint)textures.White, style);
        }
        return builder;
    }

    // the parts of a key, made on first use
    private GpuPart[] Cached((string Name, int Frame, ulong Phases, uint Hidden) key, Func<MeshBuilder> make)
    {
        if (_poses.TryGetValue(key, out var parts))
        {
            return parts;
        }
        var builder = make();
        parts = builder.IsEmpty ? [] : builder.BuildInto(arena, uploads) ?? Again(builder);
        _poses[key] = parts;
        Counts = (Counts.Made + 1, Counts.Resets);
        return parts;
    }

    // one square of the sprite's picture (its texture), centred on the origin: translucent for a blend other than the picture's own colours
    private unsafe MeshBuilder SpriteBuilder(SceneSprite sprite, nint texture)
    {
        var builder = new MeshBuilder();
        var style = sprite.Blend == SceneSpriteBlend.Opaque ? MeshStyle.Masked : MeshStyle.Masked | MeshStyle.Translucent;
        Corner(0, 0f, 0f, 0f, -sprite.Width / 2f, sprite.Height / 2f, 0f, 0f);
        Corner(1, 0f, 0f, 0f, sprite.Width / 2f, sprite.Height / 2f, 1f, 0f);
        Corner(2, 0f, 0f, 0f, sprite.Width / 2f, -sprite.Height / 2f, 1f, 1f);
        Corner(3, 0f, 0f, 0f, -sprite.Width / 2f, -sprite.Height / 2f, 0f, 1f);
        builder.Add(_corners, _square, texture, (nint)textures.White, style, Facing.Camera);
        return builder;
    }

    // the arena is full: forget every pose and start it again with this one
    private GpuPart[] Again(MeshBuilder builder)
    {
        _poses.Clear();
        arena.Reset();
        Counts = (Counts.Made, Counts.Resets + 1);
        return builder.BuildInto(arena, uploads) ?? throw new InvalidOperationException("a pose larger than the whole pose arena");
    }

    private unsafe MeshBuilder Build(string model, int frame, ulong phases, uint hidden, bool member)
    {
        var builder = new MeshBuilder();
        foreach (var batch in assets.PosedModel(model, frame, phases, hidden, keep: false, member))      // the arena keeps the pose: the CPU's copy is not kept
        {
            builder.Add(batch.Vertices, batch.Indices, (nint)textures.Of(batch.Texture), (nint)textures.White, batch.Style);
        }
        foreach (var sprite in assets.PosedSprites(model, frame, phases, hidden, apart: true))      // a crown or a floating sprite is drawn apart (GpuRenderer.Crowns)
        {
            // corners: top left, top right, bottom right, bottom left; u left to right, v top to bottom (as SceneRenderer.DrawSprite)
            float halfWidth = sprite.Width / 2f, halfHeight = sprite.Height / 2f;
            Corner(0, sprite, -halfWidth, halfHeight, 0f, 0f);
            Corner(1, sprite, halfWidth, halfHeight, 1f, 0f);
            Corner(2, sprite, halfWidth, -halfHeight, 1f, 1f);
            Corner(3, sprite, -halfWidth, -halfHeight, 0f, 1f);
            builder.Add(_corners, _square, (nint)textures.Of(sprite.Texture), (nint)textures.White, MeshStyle.Masked, FacingOf(sprite));
        }
        return builder;
    }

    private void Corner(int k, MeshSprite sprite, float right, float up, float u, float v) => Corner(k, sprite.X, sprite.Y, sprite.Z, right, up, u, v);

    // corner k: the square's centre (x, y, z), its offset right and up in world units, its texture u v
    private void Corner(int k, float x, float y, float z, float right, float up, float u, float v)
    {
        var at = k * MeshBatch.Stride;
        (_corners[at], _corners[at + 1], _corners[at + 2], _corners[at + 3]) = (x, y, z, u);
        (_corners[at + 4], _corners[at + 5], _corners[at + 6], _corners[at + 7]) = (v, 1f, right, up);
    }
}
