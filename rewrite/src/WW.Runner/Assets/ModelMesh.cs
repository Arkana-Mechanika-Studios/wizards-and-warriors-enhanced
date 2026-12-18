using System.Runtime.InteropServices;
using WW.Content.Models;
using WW.Content.Textures;

namespace WW.Runner.Assets;

/// <summary>One animated texture of a model: the texture slot of its first part that the set's frames replace.</summary>
/// <param name="Slot">The slot (index into the first part's textures).</param>
/// <param name="Set">The animated set.</param>
// orig: Model_AddAnimTex_ (model.c)
public readonly record struct AnimatedSlot(int Slot, AnimatedTextureSet Set);

/// <summary>
/// A model turned into drawable triangles: the textures are converted to RGBA once, and <see cref="Pose(int, bool)"/> builds the mesh batches of
/// one animation frame (vertices in model space, y up). Polygons are fans over their corners; one-corner polygons are sprites (<see cref="Sprites"/>), drawn facing the camera.
/// </summary>
// orig: Part_Draw_ (model.c) draws the polygons of a part from its decoded vertex paths
// this is the same walk, producing triangles instead of pixels
public sealed class ModelMesh
{
    private readonly Model _model;
    private readonly TextureImage?[][] _textures;       // per part, per texture
    private readonly Dictionary<(int Frame, ulong Phases, uint Hidden), IReadOnlyList<MeshBatch>> _poses = [];
    private readonly int[]? _geometryFrames;
    private readonly Dictionary<(int Animation, int Frame), TextureImage> _animationImages = [];
    private IReadOnlyList<AnimatedSlot> _animated = [];
    private readonly Dictionary<(int Frame, ulong Phases, uint Hidden, bool Apart), IReadOnlyList<MeshSprite>> _sprites = [];
    private readonly int[] _widest;                     // per part, its widest sprite polygon (Part_FindSprites_), -1 for none
    private readonly bool _tree;                        // read as a tree's (PropModels.IsTree)
    private readonly bool _floats;                      // its first part floats (PropModels.Floats)
    private readonly bool _yLocked;                     // its first part's sprites are y-locked (PropModels.YLocks)

    /// <summary>
    /// Builds the textures of a parsed model, its first part's dressed in <paramref name="overlays"/> in order (<see cref="ModelCostume.Dress"/>); <paramref name="tree"/>
    /// when the game reads it as a tree's (<see cref="PropModels.IsTree"/>), <paramref name="floats"/> when its first part floats (<see cref="PropModels.Floats"/>),
    /// <paramref name="yLocked"/> when its first part's sprites turn about the vertical only (<see cref="PropModels.YLocks"/>); <paramref name="picture"/> gives a
    /// texture's picture (by part and texture) in place of the one made from the model (a mod's, <see cref="ModPictures"/>), except the dressed part's: an overlay
    /// is laid on the model's own texture.
    /// </summary>
    public ModelMesh(Model model, IReadOnlyList<int>? overlays = null, bool tree = false, bool floats = false, bool yLocked = false,
        Func<int, int, TextureImage, TextureImage>? picture = null)
    {
        _model = model;
        if (model.StoredFrames is { } stored)
        {
            _geometryFrames = new int[stored.Count];
            for (var i = 1; i < stored.Count; i++)
            {
                _geometryFrames[i] = stored[i] ? i : _geometryFrames[i - 1];
            }
        }
        _tree = tree;
        _floats = floats;
        _yLocked = yLocked;
        _widest = [.. model.Parts.Select(p => p.Levels.Count > 0 ? Widest(p.Levels[0]) : -1)];
        _textures = new TextureImage?[model.Parts.Count][];
        for (var p = 0; p < _textures.Length; p++)
        {
            var part = model.Parts[p];
            _textures[p] = p == 0 && overlays is { Count: > 0 } ? ModelCostume.Dress(model, overlays, (t, colours) => ToImage(t, model.Palette, colours))
                : [.. part.Textures.Select((t, n) => picture is null ? ToImage(t, model.Palette, null) : picture(p, n, ToImage(t, model.Palette, null)))];
            // KFrobe has four polygons pointing to an 8 by 0 texture. Keep the slot
            // numbers intact and treat empty pictures like other missing textures.
            var pictures = _textures[p];
            for (var i = 0; i < pictures.Length; i++)
            {
                if (pictures[i] is { Width: 0 } or { Height: 0 })
                {
                    pictures[i] = null;
                }
            }
        }
    }

    /// <summary>The parsed model.</summary>
    public Model Model => _model;

    /// <summary>
    /// The frame supplying this pose's vertices. Several animation frames can share one mesh.
    /// Keep the original frame for movement and attachments, which have their own data.
    /// </summary>
    internal int GeometryFrame(int frame) =>
        _geometryFrames is { } frames && (uint)frame < (uint)frames.Length ? frames[frame] : frame;

    /// <summary>
    /// The mesh batches of one animation frame (a frame past the part's last stored frame shows its last stored one); built on first use and kept, or with
    /// <paramref name="keep"/> false built and not kept (a drawing that keeps its own copy: the GPU's, whose poses would otherwise stay twice in memory and be
    /// copied by every garbage collection that promotes them).
    /// </summary>
    public IReadOnlyList<MeshBatch> Pose(int frame, bool keep = true) => Pose(frame, 0, 0, keep);

    /// <summary>
    /// Names the model's animated textures, in the order the original adds them to the model's first part; the first <see cref="MaxAnimated"/> take a phase each
    /// in <see cref="Pose(int, ulong, uint, bool)"/>.
    /// </summary>
    // orig: Model_AddAnimTex_ (model.c); a texture slot of part 0 shows the set's frame instead of its own picture
    public void Animate(IReadOnlyList<AnimatedSlot> slots) => _animated = [.. slots.Where(a => (uint)a.Slot < (uint)_textures[0].Length).Take(MaxAnimated)];

    /// <summary>How many animated textures one model takes a phase for (a phase is 16 bits of a 64-bit number).</summary>
    public const int MaxAnimated = 4;

    /// <summary>
    /// The pose of a frame with each animated texture at its phase (animated texture <c>i</c>'s phase is bits 16 i to 16 i + 15 of <paramref name="phases"/>), without the
    /// polygons of the groups <paramref name="hidden"/> names (a bit a group).
    /// </summary>
    // orig: Model_ApplyAnimatedTextures_ (model.c): the slot's picture is the set's frame the object's phase names
    // orig: Part_Draw_ (model.c);: a polygon whose group (its flag byte & 0x1F) the object's table (+0x64) holds 0 for is not drawn
    public IReadOnlyList<MeshBatch> Pose(int frame, ulong phases, uint hidden, bool keep = true) => Pose(frame, phases, hidden, keep, null);

    internal IReadOnlyList<MeshBatch> Pose(int frame, ulong phases, uint hidden, bool keep, MemberPose? member)
    {
        if (member is null)
        {
            frame = GeometryFrame(frame);
        }
        if (_animated.Count == 0)
        {
            phases = 0;
        }
        if (!_poses.TryGetValue((frame, phases, hidden), out var pose))
        {
            pose = BuildPose(frame, phases, hidden, member);
            if (keep)
            {
                _poses[(frame, phases, hidden)] = pose;
            }
        }
        return pose;
    }

    // a polygon of a group the object does not show
    private static bool Hidden(Polygon polygon, uint hidden) => ((hidden >> polygon.MeshGroup) & 1) != 0;

    // the picture of a part's texture: the animated set's frame at the phase when the slot is animated (part 0 only), else the texture's own
    private TextureImage? PictureOf(int part, int texture, ulong phases)
    {
        if (part == 0)
        {
            for (var a = 0; a < _animated.Count; a++)
            {
                if (_animated[a].Slot == texture)
                {
                    var frames = _animated[a].Set.Frames.Count;
                    var frame = (int)((phases >> (16 * a)) & 0xFFFF) % frames;
                    if (!_animationImages.TryGetValue((a, frame), out var image))
                    {
                        image = _animationImages[(a, frame)] = AnimationImage(_animated[a].Set, frame);
                    }
                    return image;
                }
            }
        }
        return _textures[part][texture];
    }

    // the frame's colours at full brightness (the shade table's last row), index 0 see-through
    internal static TextureImage AnimationImage(AnimatedTextureSet set, int frame)
    {
        var rgba = new byte[set.Width * set.Height * 4];
        var indices = set.Frames[frame];
        for (var i = 0; i < indices.Length; i++)
        {
            Rgb565.Write(set.Shades[((ModelPalette.ShadeRows - 1) * ModelPalette.ColorCount) + indices[i]], (byte)(indices[i] == 0 ? 0 : 255), rgba, i * 4);
        }
        return new TextureImage(set.Width, set.Height, rgba);
    }

    private List<MeshBatch> BuildPose(int frame, ulong phases, uint hidden, MemberPose? member)
    {
        var batches = new List<MeshBatch>();
        for (var p = 0; p < _model.Parts.Count; p++)
        {
            var part = _model.Parts[p];
            var vertices = member?.Vertices ?? VerticesOf(part, frame);
            if (vertices is null || part.Levels.Count == 0)
            {
                continue;
            }
            var level = part.Levels[0];
            var byTexture = new Dictionary<(int Texture, PolygonStyle Style), (List<float> Vertices, List<int> Indices)>();
            foreach (var polygon in level.Polygons)
            {
                if (polygon.CornerCount < 3 || Hidden(polygon, hidden) || polygon.Texture >= _textures[p].Length || _textures[p][polygon.Texture] is not { } image)
                {
                    continue;
                }
                var key = (polygon.Texture, polygon.Style & (PolygonStyle.Masked | PolygonStyle.Translucent));
                if (!byTexture.TryGetValue(key, out var target))
                {
                    target = ([], []);
                    byTexture[key] = target;
                }
                AddFan(level, polygon, vertices, image, target);
            }
            foreach (var ((texture, style), (vertexList, indexList)) in byTexture)
            {
                var meshStyle = (style.HasFlag(PolygonStyle.Masked) ? MeshStyle.Masked : MeshStyle.None)
                    | (style.HasFlag(PolygonStyle.Translucent) ? MeshStyle.Translucent : MeshStyle.None);
                batches.Add(new MeshBatch([.. vertexList], [.. indexList], PictureOf(p, texture, phases)!, null, meshStyle));
            }
        }
        return batches;
    }

    /// <summary>
    /// The sprites of one animation frame: every one-corner polygon, at its vertex in model space, as wide and high as its corner's U and V say (world units), with its whole
    /// texture. Tree crowns and bushes are sprites. Built on first use and kept.
    /// </summary>
    // orig: Part_Draw_ (model.c), Part_DrawSprite_ (model.c)
    // the first hands a one-vertex polygon to the second, which centres a square of U/2 by V/2 half-sizes on the vertex
    // (as the original behaves: corner U and V >> 17 of the 16.16 expanded values, << g_modtexmip, 0 here) and draws the texture's full width and height masked (drawMasked)
    // orig: Part_Draw_, Part_DrawPerspec_ (model.c); with the part's flag 8 (a tree's model) its sprite +0xBC is not drawn
    // (AddTreeSprite_ draws it: Crown); with the part's flag 0x80 (a floating model's first part) it is drawn nearer the eye (Floated)
    // new: apart asks for both to be left out; a host that does not draw them apart keeps them here, where they are
    public IReadOnlyList<MeshSprite> Sprites(int frame, ulong phases = 0, uint hidden = 0, bool apart = false)
    {
        frame = GeometryFrame(frame);
        if (_animated.Count == 0)
        {
            phases = 0;
        }
        apart &= _tree || _floats;
        if (!_sprites.TryGetValue((frame, phases, hidden, apart), out var sprites))
        {
            sprites = BuildSprites(frame, phases, hidden, apart);
            _sprites[(frame, phases, hidden, apart)] = sprites;
        }
        return sprites;
    }

    /// <summary>
    /// The crown a tree standing on a drawn tile adds (<see cref="TreeCrown"/>): its first part's widest sprite (the first of the widest), at its vertex in model space
    /// for a model read as a tree's, else at the model's origin; null when the part has no sprite or no picture for it.
    /// </summary>
    // orig: AddTreeSprite_ (tnew.c); the first part (model +0x68C), its sprite +0xBC and that sprite's place +0xC0, +0xC4, +0xC8
    // (and the sprite's texture and half sizes)
    // orig: Part_FindSprites_ (model.c); the place is the sprite's vertex for a part of flag 8, else 0
    // UNCERTAIN: Part_FindSprites_ takes the vertex once, at load, from the stored paths; here at the frame drawn (a tree has one frame)
    public MeshSprite? Crown(int frame, ulong phases = 0) => FirstWidest(frame, phases, 0, _tree);

    /// <summary>
    /// The sprite a floating model draws nearer the eye (<see cref="FloatSprite"/>): its first part's widest sprite at its vertex in model space; null for a model that
    /// does not float or is read as a tree's (that sprite is its crown then), or when the part has no sprite, no picture for it, or hides it.
    /// </summary>
    // orig: Part_Draw_ (model.c); the sprite +0xBC of a part with flag 0x80 (set on part 0 only: Part_FloatFlag_), at its own vertex
    public MeshSprite? Floated(int frame, ulong phases = 0, uint hidden = 0) => _floats && !_tree ? FirstWidest(frame, phases, hidden, atVertex: true) : null;

    // the first part's widest sprite, at its vertex or at the origin
    private MeshSprite? FirstWidest(int frame, ulong phases, uint hidden, bool atVertex)
    {
        if (_model.Parts.Count == 0 || _widest[0] < 0 || VerticesOf(_model.Parts[0], frame) is not { } vertices)
        {
            return null;
        }
        var level = _model.Parts[0].Levels[0];
        var polygon = level.Polygons[_widest[0]];
        var corner = level.Corners[polygon.FirstCorner];
        if (Hidden(polygon, hidden) || polygon.Texture >= _textures[0].Length || _textures[0][polygon.Texture] is null
            || PictureOf(0, polygon.Texture, _animated.Count == 0 ? 0 : phases) is not { } image)
        {
            return null;
        }
        var v = atVertex ? vertices[corner.Vertex] : default;
        return new MeshSprite(v.X, v.Y, v.Z, corner.U, corner.V, image, YLocked: atVertex && !_tree && _yLocked);
    }

    // a level's widest sprite polygon (the greatest corner U; the first of equals), -1 for none
    // orig: Part_FindSprites_ (model.c); polygons of one corner, compared by their corner's width word, the first above 0 and above every earlier one
    private static int Widest(DetailLevel level)
    {
        var (widest, width) = (-1, 0);
        for (var i = 0; i < level.Polygons.Count; i++)
        {
            if (level.Polygons[i].IsSprite && level.Corners[level.Polygons[i].FirstCorner].U > width)
            {
                (widest, width) = (i, level.Corners[level.Polygons[i].FirstCorner].U);
            }
        }
        return widest;
    }

    private List<MeshSprite> BuildSprites(int frame, ulong phases, uint hidden, bool apart)
    {
        var sprites = new List<MeshSprite>();
        for (var p = 0; p < _model.Parts.Count; p++)
        {
            var part = _model.Parts[p];
            var vertices = VerticesOf(part, frame);
            if (vertices is null || part.Levels.Count == 0)
            {
                continue;
            }
            var level = part.Levels[0];
            for (var i = 0; i < level.Polygons.Count; i++)
            {
                var polygon = level.Polygons[i];
                // Part_Draw_ skips a polygon whose texture is past the part's (poly->tex >= nTex)
                if (!polygon.IsSprite || (apart && i == _widest[p] && (_tree || p == 0)) || Hidden(polygon, hidden) || polygon.Texture >= _textures[p].Length
                    || _textures[p][polygon.Texture] is null || PictureOf(p, polygon.Texture, phases) is not { } image)
                {
                    continue;
                }
                var corner = level.Corners[polygon.FirstCorner];
                if (corner.Vertex < 0 || corner.Vertex >= vertices.Count)
                {
                    continue;
                }
                var v = vertices[corner.Vertex];
                // orig: Part_Draw_ (model.c); a part of flag 0x20 hands its sprites to Part_DrawSpriteLocY_, the rest to Part_DrawSprite_
                sprites.Add(new MeshSprite(v.X, v.Y, v.Z, corner.U, corner.V, image, YLocked: p == 0 && _yLocked));
            }
        }
        return sprites;
    }

    // Vertices of the frame of one part; the last stored frame stands in for frames the part does not have or does not store.
    private static IReadOnlyList<ModelVertex>? VerticesOf(ModelPart part, int frame)
    {
        for (var f = Math.Min(Math.Max(frame, 0), part.Frames.Count - 1); f >= 0; f--)
        {
            if (part.Frames[f].Vertices is { } vertices)
            {
                return vertices;
            }
        }
        return null;
    }

    private static void AddFan(DetailLevel level, Polygon polygon, IReadOnlyList<ModelVertex> vertices, TextureImage image, (List<float> Vertices, List<int> Indices) target)
    {
        var first = target.Vertices.Count / MeshBatch.Stride;
        for (var k = 0; k < polygon.CornerCount; k++)
        {
            var corner = level.Corners[polygon.FirstCorner + k];
            if (corner.Vertex < 0 || corner.Vertex >= vertices.Count)
            {
                return;
            }
            var v = vertices[corner.Vertex];
            // corner U and V are in texels of the polygon's texture (checked against the original's pictures)
            var at = target.Vertices.Count;
            CollectionsMarshal.SetCount(target.Vertices, at + MeshBatch.Stride);
            var vertex = CollectionsMarshal.AsSpan(target.Vertices)[at..];
            (vertex[0], vertex[1], vertex[2], vertex[3]) = (v.X, v.Y, v.Z, corner.U / (float)image.Width);
            (vertex[4], vertex[5], vertex[6], vertex[7]) = (corner.V / (float)image.Height, 1f, 0f, 0f);
        }
        for (var k = 1; k + 1 < polygon.CornerCount; k++)
        {
            target.Indices.Add(first);
            target.Indices.Add(first + k);
            target.Indices.Add(first + k + 1);
        }
    }

    // Full-brightness colour of every index; index 0 gets alpha 0 (the key colour of masked polygons); a model of 24-bit colours in its own or in the
    // colours given (a likeness's base overlay)
    private static TextureImage ToImage(ModelTexture texture, ModelPalette palette, IReadOnlyList<byte>? colours)
    {
        var rgb = colours ?? palette.Colors;
        var rgba = new byte[texture.Width * texture.Height * 4];
        for (var i = 0; i < texture.Pixels.Count; i++)
        {
            var index = texture.Pixels[i];
            var alpha = (byte)(index == 0 ? 0 : 255);
            switch (palette.Kind)
            {
                case ModelPaletteKind.Rgb24:
                    rgba[i * 4] = rgb[index * 3];
                    rgba[(i * 4) + 1] = rgb[(index * 3) + 1];
                    rgba[(i * 4) + 2] = rgb[(index * 3) + 2];
                    rgba[(i * 4) + 3] = alpha;
                    break;
                case ModelPaletteKind.Shared:
                    rgba[(i * 4) + 3] = alpha;          // no retail model uses a shared palette: black
                    break;
                default:
                    Rgb565.Write(palette.Shades[((ModelPalette.ShadeRows - 1) * ModelPalette.ColorCount) + index], alpha, rgba, i * 4);
                    break;
            }
        }
        return new TextureImage(texture.Width, texture.Height, rgba);
    }
}
