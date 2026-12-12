using WW.Fonts;
using SDL;
using WW.Runner.Assets;
using WW.Runner.Screens;

namespace WW.Host.Sdl.Gpu;

/// <summary>
/// The 2D canvas on the GPU: the painters' rectangles and letters become coloured quads, drawn over the picture in one draw after the world (the overlay) or
/// alone (a screen). Its pixels are the picture's divided by <see cref="Scale"/> (one canvas pixel is 2 x 2 at 1080p, 4 x 4 at 4K), so the stand-in font keeps its
/// size on screen; the letters stay sharp (nearest sampling of the font's texture).
/// </summary>
// new: no original counterpart; the canvas of the project's design notes by our own renderer
internal sealed unsafe class GpuCanvas : ICanvas, IDisposable
{
    private const int Cell = 8;                       // a letter's cell in the font's texture
    private const int CellsAcross = 16;
    private const int FirstLetter = ' ';
    private const int LetterCount = 95;               // ' ' to '~'
    private const int WhiteCell = LetterCount;        // the cell after the letters is white: plain fills sample it
    private const float ShadeAlpha = 0.75f;           // the software canvas mixes three parts of the shade to one of the picture

    private readonly GpuDevice _gpu;
    private readonly GpuTextures _textures;
    private readonly List<CanvasVertex> _vertices = [];
    private readonly List<Batch> _batches = [];         // the quads in order, a run of them a texture, sampler and pipeline
    private SDL_GPUBuffer* _buffer;
    private int _capacity;

    /// <summary>A canvas on <paramref name="gpu"/>, its letters made through <paramref name="textures"/>.</summary>
    public GpuCanvas(GpuDevice gpu, GpuTextures textures)
    {
        _gpu = gpu;
        _textures = textures;
        Letters = textures.Make(CellsAcross * Cell, (LetterCount + CellsAcross) / CellsAcross * Cell, FontPicture(), mipmaps: false);
    }

    /// <summary>The font's texture.</summary>
    public SDL_GPUTexture* Letters { get; }

    /// <summary>Picture pixels per canvas pixel.</summary>
    public int Scale { get; private set; } = 1;

    /// <inheritdoc />
    public int Width { get; private set; }

    /// <inheritdoc />
    public int Height { get; private set; }

    /// <summary>Starts a new frame's canvas for a picture of this size; what was drawn before is dropped.</summary>
    public void Begin(int pictureWidth, int pictureHeight)
    {
        Scale = Math.Max(1, pictureHeight / 480);
        (Width, Height) = (pictureWidth / Scale, pictureHeight / Scale);
        _vertices.Clear();
        _batches.Clear();
        foreach (var picture in _offscreen.Values)
        {
            picture.Asked = false;
        }
    }

    /// <summary>The name of the left box's body picture (the steered member drawn from the world's scene).</summary>
    public const string BodyPicture = "body";

    /// <summary>The name of the world's small view (the sheet's).</summary>
    public const string ViewPicture = "view";

    // the pictures our renderer draws offscreen and this canvas samples where the skin placed them, by name: the body, the view, and a screen's 3D
    // pictures (PanelValues.Models' names: a keeper, a member's model)
    private readonly Dictionary<string, Offscreen> _offscreen = [];

    // one offscreen picture: its texture (kept while its size holds), and whether this frame asked for it
    // new: no original counterpart
    private sealed class Offscreen
    {
        public SDL_GPUTexture* Texture;
        public (int Width, int Height) Size;
        public bool Asked;
        public ScreenModel? Model;
    }

    /// <summary>The picture the renderer draws the world's small view into this frame, or null.</summary>
    public SDL_GPUTexture* ViewTarget => Target(ViewPicture);

    /// <summary>The view picture's size in pixels.</summary>
    public (int Width, int Height) ViewSize => SizeOf(ViewPicture);

    /// <inheritdoc />
    public void View(float x0, float y0, float x1, float y1) => Ask(ViewPicture, null, x0, y0, x1, y1);

    /// <summary>A picture of the world is asked for (the body or the view): the renderer collects the scene even for a 2D screen.</summary>
    public bool WantsScene => Target(BodyPicture) != null || Target(ViewPicture) != null;

    /// <summary>The picture the renderer draws the steered member's body into this frame (sampled by the canvas where the skin placed it), or null.</summary>
    public SDL_GPUTexture* BodyTarget => Target(BodyPicture);

    /// <summary>The body picture's size in pixels.</summary>
    public (int Width, int Height) BodySize => SizeOf(BodyPicture);

    /// <inheritdoc />
    public void Body(float x0, float y0, float x1, float y1) => Ask(BodyPicture, null, x0, y0, x1, y1);

    /// <summary>The 3D pictures this frame asked for with their models (a screen's: a keeper, a member's model), by name.</summary>
    public IEnumerable<(string Name, ScreenModel Model)> AskedModels =>
        _offscreen.Where(p => p.Value.Asked && p.Value.Model is not null).Select(p => (p.Key, p.Value.Model!));

    /// <summary>The texture a named picture is drawn into this frame, or null when the frame did not ask for it.</summary>
    public SDL_GPUTexture* Target(string name) => _offscreen.TryGetValue(name, out var p) && p.Asked ? p.Texture : null;

    /// <summary>A named picture's size in pixels.</summary>
    public (int Width, int Height) SizeOf(string name) => _offscreen.TryGetValue(name, out var p) ? p.Size : (0, 0);

    /// <inheritdoc />
    /// <remarks>The picture is a texture of the box's size in the picture's pixels, made again when that size changes; this frame's quad samples it.</remarks>
    public void Model(string name, ScreenModel model, float x0, float y0, float x1, float y1) => Ask(name, model, x0, y0, x1, y1);

    // a named offscreen picture of the box's size this frame, drawn by the renderer: the world's (the body, the view: no model) or a screen's model
    private void Ask(string name, ScreenModel? model, float x0, float y0, float x1, float y1)
    {
        var (width, height) = ((int)MathF.Round((x1 - x0) * Scale), (int)MathF.Round((y1 - y0) * Scale));
        if (width <= 0 || height <= 0)
        {
            return;
        }
        if (!_offscreen.TryGetValue(name, out var picture))
        {
            picture = new Offscreen();
            _offscreen[name] = picture;
        }
        if (picture.Size != (width, height))
        {
            Release(picture);
            picture.Texture = _gpu.Texture(_gpu.ColorFormat,
                SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER, (uint)width, (uint)height);
            picture.Size = (width, height);
        }
        picture.Asked = true;
        picture.Model = model;
        Use(picture.Texture, _gpu.Clamp);
        Add(x0, y0, x1, y1, 0, 0, 1, 1, Pack((255, 255, 255), 1f));
    }

    private void Release(Offscreen picture)
    {
        if (picture.Texture != null)
        {
            SDL3.SDL_ReleaseGPUTexture(_gpu.Device, picture.Texture);
            picture.Texture = null;
        }
        picture.Size = (0, 0);
    }

    /// <summary>Whether anything was drawn.</summary>
    public bool IsEmpty => _vertices.Count == 0;

    /// <inheritdoc />
    public void Clear((byte R, byte G, byte B) colour)
    {
        _vertices.Clear();
        _batches.Clear();
        Fill(0, 0, Width - 1, Height - 1, colour);
    }

    /// <inheritdoc />
    public void Fill(int x0, int y0, int x1, int y1, (byte R, byte G, byte B) colour) => Quad(x0, y0, x1 + 1, y1 + 1, WhiteCell, Pack(colour, 1f));

    /// <inheritdoc />
    public void Shade(int x, int y, int width, int height, (byte R, byte G, byte B) colour) => Quad(x, y, x + width, y + height, WhiteCell, Pack(colour, ShadeAlpha));

    /// <inheritdoc />
    public void Subtract(int x0, int y0, int x1, int y1, (byte R, byte G, byte B) amount)
    {
        Quad(x0, y0, x1 + 1, y1 + 1, WhiteCell, Pack(amount, 1f), subtract: true);
    }

    /// <inheritdoc />
    public void Dim(int x0, int y0, int x1, int y1, float keep) => Quad(x0, y0, x1 + 1, y1 + 1, WhiteCell, Pack((0, 0, 0), 1f - keep));

    /// <inheritdoc />
    public void Write(string text, int x, int y, (byte R, byte G, byte B) colour)
    {
        var packed = Pack(colour, 1f);
        foreach (var c in text)
        {
            var letter = c < FirstLetter || c >= FirstLetter + LetterCount ? '?' : c;
            if (letter != ' ' && x < Width)
            {
                Quad(x, y, x + Cell, y + Cell, letter - FirstLetter, packed);
            }
            x += PixelFont.Advance;
        }
    }

    /// <inheritdoc />
    public void Image(TextureImage image, int sx, int sy, int sw, int sh, float x0, float y0, float x1, float y1, (byte R, byte G, byte B) tint, Sampling sampling)
    {
        if (sw <= 0 || sh <= 0)
        {
            return;
        }
        var texture = _textures.Flat(image);
        var (u0, v0) = ((float)sx / image.Width, (float)sy / image.Height);
        var (u1, v1) = ((float)(sx + sw) / image.Width, (float)(sy + sh) / image.Height);
        Use(texture, sampling);
        // the part's edges in the uploaded texture's texels: a mod's finer picture (TextureImage.Detail) has more of them than the picture's own
        var (fx, fy) = ((float)image.Sampled.Width / image.Width, (float)image.Sampled.Height / image.Height);
        Add(x0, y0, x1, y1, u0, v0, u1, v1, Pack(tint, 1f), (sx * fx, sy * fy, (sx + sw) * fx, (sy + sh) * fy));
    }

    /// <inheritdoc />
    public void Frame(TextureImage picture, float x0, float y0, float x1, float y1, Sampling sampling)
    {
        Use(_textures.Changing(picture), sampling);
        Add(x0, y0, x1, y1, 0, 0, 1, 1, Pack((255, 255, 255), 1f), (0, 0, picture.Width, picture.Height));
    }

    /// <inheritdoc />
    public float Density => Scale;

    // the glyph atlas's pages on the GPU, with the page's version each copy holds
    private readonly Dictionary<GlyphPage, (nint Texture, int Version)> _glyphPages = new(ReferenceEqualityComparer.Instance);

    /// <inheritdoc />
    /// <remarks>The atlas's quads at the picture's pixels (each glyph 1:1, the nearest texel); a page that gained glyphs is copied again before the frame's passes.</remarks>
    public void Text(TextRun run)
    {
        foreach (var q in GlyphAtlas.Shared.Quads(run, Scale))
        {
            var page = q.Page.Image;
            if (!_glyphPages.TryGetValue(q.Page, out var copy))
            {
                copy = ((nint)_textures.Make(page.Width, page.Height, page.Rgba, mipmaps: false), q.Page.Version);
                _glyphPages[q.Page] = copy;
            }
            Use((SDL_GPUTexture*)copy.Texture, _gpu.Nearest, _gpu.Canvas);
            Add(q.X0, q.Y0, q.X1, q.Y1, (float)q.SX / page.Width, (float)q.SY / page.Height, (float)(q.SX + q.SW) / page.Width, (float)(q.SY + q.SH) / page.Height,
                Pack(q.Colour, 1f));
        }
    }

    /// <summary>Asks for this frame's quads to be copied to the GPU (before the frame's passes).</summary>
    public void Upload(GpuUploads uploads)
    {
        foreach (var (page, copy) in _glyphPages.ToList())
        {
            if (copy.Version != page.Version)
            {
                uploads.Texture((SDL_GPUTexture*)copy.Texture, (uint)page.Image.Width, (uint)page.Image.Height, page.Image.Rgba, mipmaps: false);
                _glyphPages[page] = (copy.Texture, page.Version);
            }
        }
        if (_vertices.Count == 0)
        {
            return;
        }
        if (_vertices.Count > _capacity)
        {
            if (_buffer != null)
            {
                SDL3.SDL_ReleaseGPUBuffer(_gpu.Device, _buffer);
            }
            _capacity = Math.Max(_vertices.Count * 2, 6 * 1024);
            _buffer = _gpu.Buffer(SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_VERTEX, (uint)(_capacity * sizeof(CanvasVertex)));
        }
        var vertices = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_vertices);       // the list's own array: no copy a frame
        fixed (CanvasVertex* v = vertices)
        {
            uploads.Buffer(_buffer, 0, new ReadOnlySpan<byte>(v, vertices.Length * sizeof(CanvasVertex)));
        }
    }

    /// <summary>Draws the quads in a pass over a picture.</summary>
    public void Draw(SDL_GPUCommandBuffer* commands, SDL_GPURenderPass* pass)
    {
        if (_vertices.Count == 0)
        {
            return;
        }
        var size = stackalloc float[4] { Width, Height, 0, 0 };
        SDL3.SDL_PushGPUVertexUniformData(commands, 0, (nint)size, 16);
        var binding = new SDL_GPUBufferBinding { buffer = _buffer, offset = 0 };
        SDL3.SDL_BindGPUVertexBuffers(pass, 0, &binding, 1);
        for (var i = 0; i < _batches.Count; i++)
        {
            var batch = _batches[i];
            var end = i + 1 < _batches.Count ? _batches[i + 1].First : _vertices.Count;
            if (i == 0 || batch.Pipeline != _batches[i - 1].Pipeline)
            {
                SDL3.SDL_BindGPUGraphicsPipeline(pass, (SDL_GPUGraphicsPipeline*)batch.Pipeline);
            }
            var sampled = new SDL_GPUTextureSamplerBinding { texture = (SDL_GPUTexture*)batch.Texture, sampler = (SDL_GPUSampler*)batch.Sampler };
            SDL3.SDL_BindGPUFragmentSamplers(pass, 0, &sampled, 1);
            SDL3.SDL_DrawGPUPrimitives(pass, (uint)(end - batch.First), 1, (uint)batch.First, 0);
        }
    }

    /// <summary>How many draws the last frame's canvas took (a run of quads a texture).</summary>
    public int Draws => _batches.Count;

    // the next quads sample this texture with this sampler, blended by alpha or taken off the picture: a new run when one of them changes
    private void Use(SDL_GPUTexture* texture, SDL_GPUSampler* sampler, bool subtract = false) =>
        Use(texture, sampler, subtract ? _gpu.CanvasSubtract : _gpu.Canvas);

    // the next quads draw a picture filtered as the interface's scaling says: the nearest texel or bilinear by the sampler, sharp-bilinear and the upscalers by
    // their shaders (which read the texels themselves, bilinear only where the picture is not enlarged)
    private void Use(SDL_GPUTexture* texture, Sampling sampling)
    {
        var pipeline = sampling switch
        {
            Sampling.Sharp => _gpu.CanvasSharp,
            Sampling.Fsr => _gpu.CanvasFsr,
            _ => _gpu.Canvas,
        };
        Use(texture, sampling == Sampling.Nearest ? _gpu.Nearest : _gpu.Clamp, pipeline);
    }

    private void Use(SDL_GPUTexture* texture, SDL_GPUSampler* sampler, SDL_GPUGraphicsPipeline* pipeline)
    {
        if (_batches.Count == 0 || _batches[^1].Texture != (nint)texture || _batches[^1].Sampler != (nint)sampler || _batches[^1].Pipeline != (nint)pipeline)
        {
            _batches.Add(new Batch((nint)texture, (nint)sampler, _vertices.Count, (nint)pipeline));
        }
    }

    // a run of quads drawn with one texture, sampler and pipeline (blended, subtracted, or one of the interface's filters), from vertex First to the next run's
    // new: no original counterpart
    private readonly record struct Batch(nint Texture, nint Sampler, int First, nint Pipeline);

    // two triangles over canvas pixels [x0, x1) x [y0, y1) showing a whole cell of the font's texture
    private void Quad(float x0, float y0, float x1, float y1, int cell, uint colour, bool subtract = false)
    {
        float textureWidth = CellsAcross * Cell, textureHeight = (LetterCount + CellsAcross) / CellsAcross * Cell;
        var (u0, v0) = (cell % CellsAcross * Cell / textureWidth, cell / CellsAcross * Cell / textureHeight);
        var (u1, v1) = (u0 + (Cell / textureWidth), v0 + (Cell / textureHeight));
        if (cell == WhiteCell)
        {
            // a plain fill samples the white cell's middle only
            (u0, v0) = (u1, v1) = (u0 + (Cell / 2f / textureWidth), v0 + (Cell / 2f / textureHeight));
        }
        Use(Letters, _gpu.Nearest, subtract);
        Add(x0, y0, x1, y1, u0, v0, u1, v1, colour);
    }

    // two triangles over canvas pixels [x0, x1) x [y0, y1) showing the texture's [u0, u1) x [v0, v1), the part's texels (the filters' bounds) given
    private void Add(float x0, float y0, float x1, float y1, float u0, float v0, float u1, float v1, uint colour, (float L, float T, float R, float B) part = default)
    {
        _vertices.Add(new CanvasVertex(x0, y0, u0, v0, colour, part.L, part.T, part.R, part.B));
        _vertices.Add(new CanvasVertex(x1, y0, u1, v0, colour, part.L, part.T, part.R, part.B));
        _vertices.Add(new CanvasVertex(x1, y1, u1, v1, colour, part.L, part.T, part.R, part.B));
        _vertices.Add(new CanvasVertex(x0, y0, u0, v0, colour, part.L, part.T, part.R, part.B));
        _vertices.Add(new CanvasVertex(x1, y1, u1, v1, colour, part.L, part.T, part.R, part.B));
        _vertices.Add(new CanvasVertex(x0, y1, u0, v1, colour, part.L, part.T, part.R, part.B));
    }

    private static uint Pack((byte R, byte G, byte B) c, float alpha) => c.R | ((uint)c.G << 8) | ((uint)c.B << 16) | ((uint)(alpha * 255) << 24);

    // the stand-in font's letters, white where a letter has a dot, in 8 x 8 cells; the cell after the last letter all white
    private static byte[] FontPicture()
    {
        var width = CellsAcross * Cell;
        var height = (LetterCount + CellsAcross) / CellsAcross * Cell;
        var rgba = new byte[width * height * 4];
        for (var cell = 0; cell <= LetterCount; cell++)
        {
            var (left, top) = (cell % CellsAcross * Cell, cell / CellsAcross * Cell);
            for (var x = 0; x < Cell; x++)
            {
                for (var y = 0; y < Cell; y++)
                {
                    var on = cell == WhiteCell || (x < PixelFont.Width && y < PixelFont.Height && ((PixelFont.Glyph((char)(FirstLetter + cell))[x] >> y) & 1) != 0);
                    if (on)
                    {
                        var at = (((top + y) * width) + left + x) * 4;
                        (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]) = (255, 255, 255, 255);
                    }
                }
            }
        }
        return rgba;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var picture in _offscreen.Values)
        {
            Release(picture);
        }
        if (_buffer != null)
        {
            SDL3.SDL_ReleaseGPUBuffer(_gpu.Device, _buffer);
        }
    }
}
