using WW.Content.Mods;
using WW.Content.Textures;

namespace WW.Runner.Assets;

/// <summary>One repeating water texture for the whole scene. Only the pixels change as the water ripples.</summary>
// orig: Build128WarpTable_, Warp128_, warp_advance_ (warp.c)
internal sealed class WaterSurface
{
    private const int Size = 128;
    private const int Mask = Size - 1;
    private const int StepsPerSecond = 16;
    private const int Steps = 64;
    private readonly int[] _offsets = Enumerable.Range(0, Size).Select(i => (int)(8 * Math.Sin(Math.Tau * i / Size))).ToArray();
    private readonly TextureImage _source;
    private int _step = -1;

    internal WaterSurface(TextureImage source)
    {
        _source = source;
        Picture = source is { Width: Size, Height: Size } ? new TextureImage(Size, Size, new byte[Size * Size * 4]) : source;
        Advance(0);
    }

    /// <summary>The current frame. The meshes keep this same picture for their lifetime.</summary>
    public TextureImage Picture { get; }

    // orig: LoadSpokeSegment_ (d6spoke.c), warp_start_ (warp.c)
    // The first texture is water and the second is lava.
    internal static WaterSurface Load(IGameFiles files)
    {
        const string path = "syswat.twd";
        if (files.Exists(path))
        {
            var wad = TextureWadReader.Parse(files.Read(path));
            if (wad.Textures.FirstOrDefault() is { Width: Size, Height: Size } texture)
            {
                return new WaterSurface(WadPicture.Of(wad, texture, (t, image) => ModPictures.Over(files, ModAssets.WadName(t.Name), image)));
            }
        }
        // STAND-IN(-): the old terrain colour for a partial game folder without the water picture.
        return new WaterSurface(new TextureImage(1, 1, [26, 56, 66, 255]));
    }

    /// <summary>Returns the current step. Derive it from scene time so a skipped frame or replay uses the same water.</summary>
    public int Advance(uint timeMs)
    {
        if (ReferenceEquals(Picture, _source))
        {
            return 0;
        }
        var step = (int)((timeMs * (long)StepsPerSecond / 1000) % Steps);
        if (step == _step)
        {
            return step;
        }
        var source = _source.Rgba.AsSpan();
        var target = Picture.Rgba.AsSpan();
        // Each step shifts the sine table two places. The row displaces x and the column displaces y.
        var phase = step * 2;
        for (var y = 0; y < Size; y++)
        {
            var dx = _offsets[(y + phase) & Mask];
            for (var x = 0; x < Size; x++)
            {
                var dy = _offsets[(x + phase) & Mask];
                var from = ((y + dy) & Mask) * Size + ((x + dx) & Mask);
                source.Slice(from * 4, 4).CopyTo(target[((y * Size + x) * 4)..]);
            }
        }
        _step = step;
        return step;
    }
}
