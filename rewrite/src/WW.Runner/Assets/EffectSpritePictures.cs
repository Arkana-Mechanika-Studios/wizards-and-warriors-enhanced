using WW.Content;
using WW.Content.ExeTables;
using WW.Content.Models;
using WW.Content.Textures;
using WW.HostApi;

namespace WW.Runner.Assets;

/// <summary>
/// The pictures of the spell effects' sprites (<see cref="SceneSprite"/>): a frame of an effect-cache set (the animated texture set the item's file holds), the
/// water bubble or the twisted master's picture, as RGBA at the shade table's full brightness with colour index 0 see-through, or a glow picture with its own alpha.
/// Read on first use and kept; a missing file or an item with no file gives no picture (the host draws nothing). A frame's changing picture (a plasma's) is
/// coloured each time it is asked for (<see cref="Bitmap"/>).
/// </summary>
// orig: FXC_GetItemData_ (efxcache.c), Bubbles_Load_, TMaster_Load_, InitPlasma_ (spelleff.c)
// new: the load half of those for a host that draws the sprites its own way
public sealed class EffectSpritePictures(IGameFiles files)
{
    private const string ExeName = "deep6.exe", BubblePicture = "efxgfx/bubble.bmp", BubbleShades = "efxgfx/bubble.p16";
    private const string MasterPicture = "efxgfx/tmaster.bmp", MasterShades = "efxgfx/tmaster.p16";

    // orig: InitPlasma_ (spelleff.c); g_plasma_palettes[0] and [1]
    private static readonly IReadOnlyList<string> BitmapShadeFiles = ["efxgfx/smoke.p16", "efxgfx/blood.p16"];

    private IReadOnlyList<string>? _names;
    private readonly Dictionary<int, AnimatedTextureSet?> _sets = [];
    private readonly Dictionary<(int Item, int Frame, bool Weighted), TextureImage?> _pictures = [];
    private readonly Dictionary<string, TextureImage?> _indexed = [];
    private readonly Dictionary<SceneBitmapShades, ShadeTable?> _bitmapShades = [];
    private readonly Dictionary<SceneGlow, TextureImage?> _glows = [];

    // orig: Alpha_Load_ (alpha.c); as the draw halves' Load_ functions and InitEmitters_ (particle.c) call it: the glows' files
    private static readonly IReadOnlyList<string> GlowFiles =
    [
        "efxgfx/fireglow.alf", "efxgfx/mmgo.alf", "efxgfx/dragflare.alf", "efxgfx/lightglow1.alf", "efxgfx/lightglow2.alf", "efxgfx/lightglow3.alf", "efxgfx/lightglow4.alf",
        "efxgfx/fistFlare.alf", "efxgfx/skullglow.alf", "efxgfx/discflare.alf", "efxgfx/sparkflare.alf", "efxgfx/eyeglow.alf", "efxgfx/nukeglow.alf",
        "efxgfx/zapglow.alf", "efxgfx/lightnglow.alf", "efxgfx/lightray.alf", "efxgfx/fireglow2.alf", "efxgfx/blueglow.alf", "efxgfx/greenglow.alf",
    ];

    /// <summary>
    /// The picture of an item's frame (taken modulo the set's frame count), or the water bubble for <see cref="SceneSprite.WaterBubble"/>; null when there is none.
    /// <paramref name="weighted"/>: an effect-cache frame whose alpha is each texel's colour index (<see cref="SceneSpriteBlend.IndexWeighted"/>), not 0 or 255.
    /// </summary>
    // orig: FXC_GetItemData_ (efxcache.c), FXC_GetFilename_ (efxcache.c), Anim_Load_ (animtex.c)
    public TextureImage? Picture(int item, int frame, bool weighted = false)
    {
        if (item == SceneSprite.WaterBubble)
        {
            return Indexed(BubblePicture, BubbleShades);
        }
        if (item == SceneSprite.TwistedMaster)
        {
            return Indexed(MasterPicture, MasterShades);
        }
        if (SceneSprite.GlowOf(item) is { } glow)
        {
            return Glow(glow);
        }
        if (item is SceneSprite.RainStreak or SceneSprite.SnowFlake)
        {
            return Weather(item, frame);
        }
        if (Set(item) is not { Frames.Count: > 0 } set)
        {
            return null;
        }
        var at = Math.Abs(frame % set.Frames.Count);
        if (!_pictures.TryGetValue((item, at, weighted), out var picture))
        {
            picture = _pictures[(item, at, weighted)] = weighted ? Weighted(set, at) : ModelMesh.AnimationImage(set, at);
        }
        return picture;
    }

    // the frame's colours at full brightness (the shade table's last row), each texel's alpha its colour index: the weight mode 4 blends it by
    // orig: asm_TriChunkAlphaFade_ (_mpoly.ASM); the source byte is both the colour's index (into _lightTable's row) and the weight
    private static TextureImage Weighted(AnimatedTextureSet set, int frame)
    {
        var rgba = new byte[set.Width * set.Height * 4];
        var indices = set.Frames[frame];
        for (var i = 0; i < indices.Length; i++)
        {
            Rgb565.Write(set.Shades[((ModelPalette.ShadeRows - 1) * ModelPalette.ColorCount) + indices[i]], indices[i], rgba, i * 4);
        }
        return new TextureImage(set.Width, set.Height, rgba);
    }

    // the set of an item's file (plain or compressed), or null
    private AnimatedTextureSet? Set(int item)
    {
        if (!_sets.TryGetValue(item, out var set))
        {
            var name = Names() is { } names && (uint)item < (uint)names.Count ? names[item] : "";
            set = _sets[item] = name.Length > 0 && files.Exists(name) ? AnimatedTextureSet.Read(files.Read(name)) : null;
        }
        return set;
    }

    // the items' file names, read from the EXE once; null when the game folder has no readable EXE
    private IReadOnlyList<string>? Names()
    {
        if (_names is null && files.Exists(ExeName))
        {
            try
            {
                _names = EffectCacheTables.FileNames(ExeImage.Open(files.Read(ExeName)));
            }
            catch (ContentFormatException)
            {
                _names = null;
            }
        }
        return _names;
    }

    // an 8-bit picture coloured by its shade table's last row, index 0 see-through (the bubble's, the twisted master's), read once
    // orig: Bubbles_Load_, TMaster_Load_ (spelleff.c), Bitmap_LoadFromBMP_, Pal16_Load_ (pal16.c)
    private TextureImage? Indexed(string picture, string shadeFile)
    {
        if (!_indexed.TryGetValue(picture, out var image))
        {
            image = _indexed[picture] = files.Exists(picture) && files.Exists(shadeFile)
                ? ModPictures.OfFile(files, picture, Coloured(IndexedBitmapReader.Parse(files.Read(picture)), ShadeTableReader.Parse(files.Read(shadeFile))))
                : null;
        }
        return image;
    }

    private static TextureImage Coloured(IndexedBitmap bitmap, ShadeTable shades) => Coloured(bitmap.Width, bitmap.Height, bitmap.Indices.Span, shades);

    // indices coloured by a shade table's last row (drawSprite_'s light 31), index 0 see-through
    private static TextureImage Coloured(int width, int height, ReadOnlySpan<byte> indices, ShadeTable shades)
    {
        var rgba = new byte[width * height * 4];
        for (var i = 0; i < width * height; i++)
        {
            var index = indices[i];
            Rgb565.Write(shades.Color(ShadeTable.Rows - 1, index), (byte)(index == 0 ? 0 : 255), rgba, i * 4);
        }
        return new TextureImage(width, height, rgba);
    }

    /// <summary>
    /// The picture of a frame's changing picture (a plasma's bitmap), coloured through its shade table's last row with index 0 see-through: made anew at each call,
    /// as its pixels change from frame to frame; null when the game folder has not the shade table.
    /// </summary>
    // orig: Plasma_Draw_ (spelleff.c): drawSprite_ of the bitmap (&bm->w: its width, height and pixels) through its palette (+0x10)
    // orig: InitPlasma_ (spelleff.c): the palettes efxgfx/smoke.p16 and efxgfx/blood.p16
    public unsafe TextureImage? Bitmap(in SceneBitmap bitmap)
    {
        if (!_bitmapShades.TryGetValue(bitmap.Shades, out var shades))
        {
            var name = (uint)bitmap.Shades < (uint)BitmapShadeFiles.Count ? BitmapShadeFiles[(int)bitmap.Shades] : "";
            shades = _bitmapShades[bitmap.Shades] = name.Length > 0 && files.Exists(name) ? ShadeTableReader.Parse(files.Read(name)) : null;
        }
        if (shades is null)
        {
            return null;
        }
        fixed (byte* pixels = bitmap.Pixels)
        {
            return Coloured(SceneBitmap.Side, SceneBitmap.Side, new ReadOnlySpan<byte>(pixels, SceneBitmap.Side * SceneBitmap.Side), shades);
        }
    }

    // a glow picture's colours with its alpha (0 to 31) spread over 0 to 255
    // orig: Alpha_Load_ (alpha.c)
    private TextureImage? Glow(SceneGlow glow)
    {
        if (!_glows.TryGetValue(glow, out var image))
        {
            var name = GlowFiles[(int)glow];
            image = _glows[glow] = files.Exists(name) && GlowPicture.Read(files.Read(name)) is { } picture ? ModPictures.OfFile(files, name, GlowImage(picture)) : null;
        }
        return image;
    }

    // the weather's plain pictures, made here (no file): a streak one pixel wide of its grey (the 565 ramp: each channel the shade's share), a black flake
    // orig: RainInit_ (rain.c): rainRGB[i] has i / 64 of each channel; FlakeDraw_ (rain.c): gDefaultPal16's colour 255 is black (the
    // original's capture with D6PLAT_TEST_WEATHER=2,80 shows black squares)
    private TextureImage Weather(int item, int frame)
    {
        var shade = item == SceneSprite.SnowFlake ? 0 : Math.Clamp(frame, 0, SceneSprite.RainShades - 1);
        if (!_pictures.TryGetValue((item, shade, false), out var picture) || picture is null)
        {
            var grey = (byte)(shade * 255 / (SceneSprite.RainShades - 1));
            var (w, h) = item == SceneSprite.SnowFlake ? (FlakePixels, FlakePixels) : (1, StreakPixels);
            var rgba = new byte[w * h * 4];
            for (var i = 0; i < w * h; i++)
            {
                (rgba[i * 4], rgba[(i * 4) + 1], rgba[(i * 4) + 2], rgba[(i * 4) + 3]) = (grey, grey, grey, 255);
            }
            picture = _pictures[(item, shade, false)] = new TextureImage(w, h, rgba); // plain, not index-weighted
        }
        return picture;
    }

    // new: the weather pictures' sizes (a strip's picture is stretched along it)
    private const int FlakePixels = 4, StreakPixels = 8;

    // A glow picture for an ordinary blend (colour times alpha plus what is behind times 1 - alpha): the original adds the picture's colour to what is behind kept
    // at (a + 1) / 32, its alpha byte a the part that stays, and leaves a pixel of a = 31 alone. So the alpha here is the part covered, (31 - a) / 32, and the
    // colour the file's divided by it (at most white): the blend then gives the original's colour plus kept background.
    // orig: asm_ScaleAlphaLine_ (_alpha.ASM); a byte of 31 skips the pixel, else dst = table[a][dst] + src per channel (Alpha_Init_'s tables:
    // a channel c to c (a + 1) / 32)
    // UNCERTAIN: a colour brighter than its cover (a few percent at the soft rim) is cut to white
    internal static TextureImage GlowImage(GlowPicture picture)
    {
        var rgba = new byte[picture.Width * picture.Height * 4];
        for (var i = 0; i < picture.Colours.Length; i++)
        {
            var covered = GlowPicture.Solid - Math.Min((int)picture.Alpha[i], GlowPicture.Solid);
            if (covered == 0)
            {
                continue;   // left alone: transparent black
            }
            Rgb565.Write(picture.Colours[i], (byte)(covered * 255 / (GlowPicture.Solid + 1)), rgba, i * 4);
            for (var c = 0; c < 3; c++)
            {
                rgba[(i * 4) + c] = (byte)Math.Min(255, rgba[(i * 4) + c] * (GlowPicture.Solid + 1) / covered);
            }
        }
        return new TextureImage(picture.Width, picture.Height, rgba);
    }
}
