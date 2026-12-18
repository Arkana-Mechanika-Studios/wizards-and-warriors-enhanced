using WW.Content.Bsp;
using WW.Content.Models;
using WW.Content.Mods;
using WW.Content.Terrain;
using WW.Content.Textures;
using WW.HostApi;

namespace WW.Runner.Assets;

/// <summary>The horizon trees' picture (the top over the drop) and how many of its rows are the top.</summary>
// new: no original counterpart; the two bitmaps of D6DrawHorizonTREES_ made one
public sealed record TreeDropPicture(TextureImage Image, int TopRows);

/// <summary>
/// Turns the files of the player's game folder into the plain meshes and pictures a host draws: terrain chunks, buildings and posed models.
/// Hosts see only this class and <see cref="MeshBatch"/>, never the content readers. Everything is built on first use and kept.
/// </summary>
// new: no original counterpart; stands in for the load half of Terrain_Load_, CompleteBSPFile_ and Model_Read_ for the scene viewer
public sealed class SceneAssets(IGameFiles files)
{
    private PartyMotion? Party { get; set; }

    /// <summary>Enable local party motion for a window drawing live multiplayer frames.</summary>
    public static SceneAssets ForMultiplayer(IGameFiles files) => new(files) { Party = new PartyMotion(files) };
    private readonly ModelTextureAnimations _animations = new(files);
    private readonly EffectSpritePictures _effectSprites = new(files);
    private readonly PropModels _props = new(files);
    private readonly ModelGlows _glows = new(files);
    private readonly Lazy<WaterSurface> _water = new(() => WaterSurface.Load(files));

    /// <summary>The level's shared water picture, used by terrain tiles and building faces alike.</summary>
    public TextureImage Water => _water.Value.Picture;

    /// <summary>Updates the shared water picture and returns its animation step for hosts caching it on the GPU.</summary>
    public int AdvanceWater(uint timeMs) => _water.Value.Advance(timeMs);

    /// <summary>The glows a model named by a scene file carries (<see cref="ModelGlows"/>): none for most.</summary>
    // orig: Model_Draw_ (model.c); its list at model +0x6F4 (Model_AlphaAttach_)
    internal IReadOnlyList<ModelGlow> Glows(string name) => _glows.Of(ModelCostume.Split(name).File);

    /// <summary>The flame's location on a prop, before the screen glow is pulled towards the viewer.</summary>
    public System.Numerics.Vector3? FlamePosition(string name, in SceneObject prop)
    {
        foreach (var glow in Glows(name))
        {
            if (glow.Picture is SceneGlow.Fire or SceneGlow.SecondFire)
            {
                return GlowSprite.Place(glow.Position, prop.Orientation, prop.Position);
            }
        }
        return null;
    }

    private readonly BuildingSight _sight = new(files);

    /// <summary>
    /// The glows of the frame's drawn models as sprites to draw with the effects' (<see cref="SceneSpriteBlend.Blended"/>, facing the screen; <see cref="GlowSprite"/>),
    /// added to <paramref name="into"/>: each at its place moved towards the eye, as large as its size makes it, left out behind the eye or behind a wall.
    /// </summary>
    /// <param name="scene">The frame.</param>
    /// <param name="modelNames">The model files by model id.</param>
    /// <param name="bspNames">The buildings' files by BSP id.</param>
    /// <param name="eye">The eye.</param>
    /// <param name="forward">The view's forward.</param>
    /// <param name="into">Where the sprites go.</param>
    /// <param name="hidden">Hides a light at its original position before it moves toward the camera.</param>
    public void GlowSprites(SceneFrame scene, IReadOnlyList<string> modelNames, IReadOnlyList<string> bspNames, System.Numerics.Vector3 eye,
        System.Numerics.Vector3 forward, List<SceneSprite> into, Predicate<System.Numerics.Vector3>? hidden = null) =>
        GlowSprite.Add(scene, eye, forward, id => (uint)id < (uint)modelNames.Count ? Glows(modelNames[id]) : [],
            place => hidden?.Invoke(place) == true || _sight.Blocked(scene, bspNames, eye, place), into);

    /// <summary>The picture of a spell effect's sprite (<see cref="SceneSprite"/>), or null when the game folder has none.</summary>
    // new: the sprites' pictures for a host (EffectSpritePictures)
    public TextureImage? EffectSprite(SceneSprite sprite) => _effectSprites.Picture(sprite.Item, sprite.Frame, sprite.Blend == SceneSpriteBlend.IndexWeighted);

    /// <summary>The picture of a frame's changing picture (a plasma's: <see cref="SceneSprite.Bitmap"/>), made anew each call; null when the game folder has not its shades.</summary>
    // new: the plasmas' pictures for a host (EffectSpritePictures.Bitmap)
    public TextureImage? SpriteBitmap(in SceneBitmap bitmap) => _effectSprites.Bitmap(bitmap);

    /// <summary>
    /// The picture of a sprite of a frame: a changing picture's from the frame's (<see cref="SceneFrame.Bitmaps"/>), any other's as <see cref="EffectSprite(SceneSprite)"/>; null
    /// when there is none.
    /// </summary>
    public TextureImage? EffectSprite(SceneSprite sprite, in SceneFrame scene) =>
        SceneSprite.BitmapOf(sprite.Item) is { } n ? (n < scene.BitmapCount ? SpriteBitmap(scene.BitmapSpan[n]) : null) : EffectSprite(sprite);
    private readonly Dictionary<string, ModelMesh?> _models = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, BspMesh?> _buildings = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, TerrainMesh?> _terrains = [];
    private readonly Dictionary<int, HorizonGround?> _horizons = [];
    private readonly Dictionary<(int Spoke, string Name, SceneVec3 Origin), IReadOnlyList<MeshBatch>> _floors = [];

    /// <summary>
    /// The model file named by a scene file (e.g. <c>models/monster/SKELETON.MDL</c>), dressed in the overlays its name carries (<see cref="ModelCostume"/>), or
    /// null if it is not in the game folder.
    /// </summary>
    public ModelMesh? Model(string name)
    {
        if (!_models.TryGetValue(name, out var mesh))
        {
            var (file, overlays) = ModelCostume.Split(name);
            mesh = files.Exists(file) ? new ModelMesh(ModelReader.Parse(files.Read(file)), overlays, _props.IsTree(file), _props.Floats(file), _props.YLocks(file),
                (part, texture, image) => ModPictures.Over(files, ModAssets.ModelTextureName(file, part, texture), image)) : null;
            mesh?.Animate(_animations.Of(file));
            _models[name] = mesh;
        }
        return mesh;
    }

    /// <summary>The local movement of a party pose, or null when the normal model lookup applies.</summary>
    public SceneVec3? MemberMotion(in SceneObject obj, int partyCount, IReadOnlyList<string> names, bool following = false)
    {
        if (following)
        {
            Party ??= new PartyMotion(files);
        }
        if (Party is null || !obj.Visible || obj.Kind != SceneObjectKind.Creature || !obj.Parent.IsNone ||
            obj.Id.Value < 0 || obj.Id.Value >= partyCount || obj.Frame <= 0 || (uint)obj.ModelId >= (uint)names.Count)
        {
            return null;
        }
        return PartyPose(names[obj.ModelId], obj.Frame)?.Offset;
    }

    private MemberPose? PartyPose(string name, int frame) =>
        Party is not null && Model(name) is { } mesh && mesh.GeometryFrame(frame) != frame
            ? Party.Find(name, mesh.Model, frame) : null;

    /// <summary>Party poses use their own frame as a cache key. Attachments always use the requested frame.</summary>
    public int GeometryFrame(string name, int frame, bool member = false) =>
        member && PartyPose(name, frame) is not null ? frame : Model(name)?.GeometryFrame(frame) ?? frame;

    /// <summary>The mesh batches of a model at an animation frame.</summary>
    public IReadOnlyList<MeshBatch> PosedModel(string name, int frame, bool keep = true) => PosedModel(name, frame, 0, 0, keep);

    /// <summary>The mesh batches of a model at an animation frame, its animated textures at their phases, its hidden groups left out (<see cref="ModelMesh.Pose(int, ulong, uint, bool)"/>).</summary>
    public IReadOnlyList<MeshBatch> PosedModel(string name, int frame, ulong texturePhases, uint hiddenGroups, bool keep, bool member = false) =>
        Model(name)?.Pose(frame, texturePhases, hiddenGroups, keep, member ? PartyPose(name, frame) : null) ?? [];

    /// <summary>
    /// The camera-facing sprites of a model at an animation frame (tree crowns, bushes); with <paramref name="apart"/> a tree's model leaves out the crowns and a
    /// floating model its floating sprite, which a host draws apart (<see cref="TreeCrown(string, int, ulong)"/>, <see cref="FloatedSprite"/>).
    /// </summary>
    public IReadOnlyList<MeshSprite> PosedSprites(string name, int frame, ulong texturePhases = 0, uint hiddenGroups = 0, bool apart = false) =>
        Model(name)?.Sprites(frame, texturePhases, hiddenGroups, apart) ?? [];

    /// <summary>The crown a tree standing on a drawn tile adds, in the model's space (<see cref="ModelMesh.Crown"/>, placed by <see cref="Assets.TreeCrown"/>); null for none.</summary>
    public MeshSprite? TreeCrown(string name, int frame, ulong texturePhases = 0) => Model(name)?.Crown(frame, texturePhases);

    /// <summary>
    /// The sprite a floating model draws nearer the eye, in the model's space (<see cref="ModelMesh.Floated"/>, placed by <see cref="FloatSprite"/>); null for none.
    /// </summary>
    public MeshSprite? FloatedSprite(string name, int frame, ulong texturePhases = 0, uint hiddenGroups = 0) => Model(name)?.Floated(frame, texturePhases, hiddenGroups);

    /// <summary>
    /// Where an attachment slot of a model is at an animation frame (a hand, the head ...), in the model's own space; null if the model or slot has none.
    /// An attached object is drawn with its own matrix turned by this rotation and moved by this offset.
    /// </summary>
    // orig: Attachment_Draw_ (model.c) places the attached object at the slot's per-frame position and orientation
    public (SceneVec3 Offset, SceneMatrix Rotation)? AttachPoint(string name, int slot, int frame)
    {
        var attachments = Model(name)?.Model.Attachments;
        if (attachments is null || slot < 0 || slot >= attachments.Count || attachments[slot].Frames.Count == 0)
        {
            return null;
        }
        var placement = attachments[slot].Frames[Math.Min(Math.Max(frame, 0), attachments[slot].Frames.Count - 1)];
        var r = placement.Rotation;
        return (new SceneVec3(placement.Translation.X, placement.Translation.Y, placement.Translation.Z),
            new SceneMatrix(r.M11, r.M12, r.M13, r.M21, r.M22, r.M23, r.M31, r.M32, r.M33));
    }

    /// <summary>The ground the horizon of world segment <paramref name="spoke"/> is set by (<see cref="HorizonGround"/>), or null without its map.</summary>
    public HorizonGround? Horizon(int spoke)
    {
        if (!_horizons.TryGetValue(spoke, out var ground))
        {
            ground = HorizonGround.Load(files, spoke);
            _horizons[spoke] = ground;
        }
        return ground;
    }

    /// <summary>The terrain of a world segment (<c>SPOKEnn.TMR</c>), or null if the file is missing.</summary>
    public TerrainMesh? Terrain(int spoke)
    {
        if (!_terrains.TryGetValue(spoke, out var terrain))
        {
            var path = $"SPOKE{spoke:00}.TMR";
            terrain = files.Exists(path) ? new TerrainMesh(TerrainMapReader.Parse(files.Read(path)), files, spoke) : null;
            _terrains[spoke] = terrain;
        }
        return terrain;
    }

    /// <summary>
    /// The shadow picture laid under the creatures (<c>shadow00.bmp</c>): black where its index is not 0, see-through where it is; null if the game folder has none.
    /// </summary>
    // orig: Set_ShadowTexture_ (mshadow.c); the one name Init_ShadowTexture_ gives (Bitmap_LoadFromBMP_); the drawing masks index 0
    public TextureImage? ShadowPicture()
    {
        const string path = "shadow00.bmp";
        if (!files.Exists(path))
        {
            return null;
        }
        var picture = Content.Screens.IndexedPictureReader.Read(files.Read(path), path);
        var rgba = new byte[picture.Width * picture.Height * 4];
        for (var i = 0; i < picture.Pixels.Length; i++)
        {
            rgba[(i * 4) + 3] = picture.Pixels[i] == 0 ? (byte)0 : (byte)255;
        }
        return ModPictures.OfFile(files, path, new TextureImage(picture.Width, picture.Height, rgba));
    }

    /// <summary>The outdoor sky's panorama band (<c>skydrop.m2k</c>: the whole turn around the horizon, top row first), or null if the game folder has none.</summary>
    // orig: LoadSkyAndTree_ (d6spoke.c) loads it; the colours at full brightness, as MakeSkyPal2K565_ (d6spoke.c) starts from
    public TextureImage? SkyBand()
    {
        const string path = "skydrop.m2k";
        if (!files.Exists(path))
        {
            return null;
        }
        var sky = SkyDropReader.Parse(files.Read(path));
        var rgba = new byte[sky.Width * sky.Height * 4];
        for (var y = 0; y < sky.Height; y++)
        {
            for (var x = 0; x < sky.Width; x++)
            {
                Rgb565.Write(sky.Color(x, y), 255, rgba, ((y * sky.Width) + x) * 4);
            }
        }
        return ModPictures.OfFile(files, path, new TextureImage(sky.Width, sky.Height, rgba));
    }

    /// <summary>
    /// The sky's sun and moon pictures (outdoor spokes 0, 3 and 11), or null if a file is missing: the sun's colours with SUNALPHA's bytes as its alpha, the
    /// moon see-through where it is pure red or black.
    /// </summary>
    // orig: LoadSkyAndTree_ (d6spoke.c); SUNMAP.BMP, SUNALPHA.BMP and MOONMAP.BMP masked by 0xFF0000 (Bmp16_MaskLoadFromBMP_). SunMoonDraw_
    // draws the sun by D6_Bitmap_AlphaXDraw565_ (alpha 0 none, 255 the picture), the moon by D6_Bitmap_XDraw16_ (a 0 word, black, draws nothing)
    public (TextureImage Sun, TextureImage Moon)? SunAndMoon()
    {
        if (!files.Exists("sunmap.bmp") || !files.Exists("sunalpha.bmp") || !files.Exists("moonmap.bmp"))
        {
            return null;
        }
        var sun = Content.Screens.RgbPictureReader.Read(files.Read("sunmap.bmp"), "sunmap.bmp");
        var alpha = Content.Screens.IndexedPictureReader.Read(files.Read("sunalpha.bmp"), "sunalpha.bmp");
        var moon = Content.Screens.RgbPictureReader.Read(files.Read("moonmap.bmp"), "moonmap.bmp", mask: 0xFF0000);
        if (alpha.Width != sun.Width || alpha.Height != sun.Height)
        {
            return null;
        }
        for (var i = 0; i < alpha.Pixels.Length; i++)
        {
            sun.Rgba[(i * 4) + 3] = alpha.Pixels[i];
        }
        for (var i = 0; i < moon.Rgba.Length; i += 4)
        {
            moon.Rgba[i + 3] = moon.Rgba[i] == 0 && moon.Rgba[i + 1] == 0 && moon.Rgba[i + 2] == 0 ? (byte)0 : moon.Rgba[i + 3];
        }
        return (ModPictures.OfFile(files, "sunmap.bmp", new TextureImage(sun.Width, sun.Height, sun.Rgba)),
            ModPictures.OfFile(files, "moonmap.bmp", new TextureImage(moon.Width, moon.Height, moon.Rgba)));
    }

    /// <summary>
    /// A spoke's horizon trees as one picture: the tree drop's top (see-through where its index is 0) over the tree drop, at the palettes' brightest shade; null without
    /// them (spokes other than 0, 3 and 11, or a file missing). Its height is the rows the original draws below the horizon's rows, as a 374-row view draws them.
    /// </summary>
    // orig: LoadSkyAndTree_ (d6spoke.c); D6DrawHorizonTREES_ (d6spoke.c)
    // TREEDROP.BMP and TTOPDROP.BMP (or PALMDROP.BMP and PTOPDROP.BMP), each with its .P16; the top is drawn by D6_Bitmap_XDrawArea8PalLight_ (index 0 not drawn) and the
    // drop by D6_Bitmap_DrawArea8PalLight_, both at light 0; the darkest shade of a palette, which RPal__SetColor_ fades from its brightest toward the fade colour
    // (asm_PalRemap565_), is mixed by our sky shader
    public TreeDropPicture? TreeDrop(int spoke)
    {
        var (drop, top) = spoke switch { 0 or 3 => ("treedrop", "ttopdrop"), 11 => ("palmdrop", "ptopdrop"), _ => ("", "") };
        if (drop.Length == 0 || new[] { drop, top }.Any(n => !files.Exists(n + ".bmp") || !files.Exists(n + ".p16")))
        {
            return null;
        }
        var (topBitmap, dropBitmap) = (IndexedBitmapReader.Parse(files.Read(top + ".bmp")), IndexedBitmapReader.Parse(files.Read(drop + ".bmp")));
        if (topBitmap.Width != dropBitmap.Width)
        {
            return null;
        }
        var (topColours, dropColours) = (ShadeTableReader.Parse(files.Read(top + ".p16")), ShadeTableReader.Parse(files.Read(drop + ".p16")));
        var width = dropBitmap.Width;
        var height = topBitmap.Height + dropBitmap.Height;
        var rgba = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var inTop = y < topBitmap.Height;
                var index = inTop ? topBitmap[x, y] : dropBitmap[x, y - topBitmap.Height];
                Rgb565.Write((inTop ? topColours : dropColours).Color(ShadeTable.Rows - 1, index), inTop && index == 0 ? (byte)0 : (byte)255, rgba, ((y * width) + x) * 4);
            }
        }
        return new TreeDropPicture(ModPictures.Over(files, drop, new TextureImage(width, height, rgba)), topBitmap.Height);   // a mod's: the top over the drop
    }

    /// <summary>The rows of a spoke's tree drop and its top, as the 374-row view draws them; 0 without them.</summary>
    // orig: D6GetHorizon_ (d6spoke.c) reads the two bitmaps' heights
    public int TreeDropRows(int spoke) => TreeDrop(spoke)?.Image.Height ?? 0;

    /// <summary>A building by name (no folder, no extension), or null if one of its files is missing.</summary>
    public BspMesh? Building(string name)
    {
        if (!_buildings.TryGetValue(name, out var mesh))
        {
            mesh = BuildBuilding(name);
            _buildings[name] = mesh;
        }
        return mesh;
    }

    /// <summary>
    /// The faces of a building standing at <paramref name="origin"/> that the original draws as terrain, laid with the tiles of world segment
    /// <paramref name="spoke"/> under them (world units, drawn unmoved); none without the building or the terrain.
    /// </summary>
    // orig: BSP_D3DTerPolyDraw_ (bsp.c), TerBSP_DrawBSPPolyAsTerrain_ (terbsp.c); C# (TerrainMesh.Floor)
    public IReadOnlyList<MeshBatch> Floor(int spoke, string name, SceneVec3 origin)
    {
        if (!_floors.TryGetValue((spoke, name, origin), out var floor))
        {
            var at = new System.Numerics.Vector3(origin.X, origin.Y, origin.Z);
            floor = Building(name) is { TerrainFaces.Count: > 0 } building && Terrain(spoke) is { } terrain
                ? terrain.Floor(building.TerrainFaces.Select(face => face.Select(c => c + at).ToArray()))
                : [];
            _floors[(spoke, name, origin)] = floor;
        }
        return floor;
    }

    private BspMesh? BuildBuilding(string name)
    {
        string[] extensions = [".bsp", ".twd"];
        if (extensions.Any(e => !files.Exists(name + e)))
        {
            return null;
        }
        return new BspMesh(
            BspLevel.Parse(files.Read(name + ".bsp")),
            TextureWadReader.Parse(files.Read(name + ".twd")),
            (texture, image) => ModPictures.Over(files, ModAssets.WadName(texture.Name), image), Water);
    }
}
