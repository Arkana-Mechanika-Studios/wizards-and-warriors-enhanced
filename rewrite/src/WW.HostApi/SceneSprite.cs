namespace WW.HostApi;

/// <summary>How a sprite is blended with what is behind it.</summary>
// orig: drawSprite_ (spelleff.c); Alpha_DisplaySprite_ (alpha.c), the glow pictures' own alpha
// C: drawSprite_'s mode: 0 opaque with index 0 see-through, 1 to 3 the 75, 50 and 25 % see-through levels, 4 weighted by the index and its alpha (s_TransFlag 9)
public enum SceneSpriteBlend
{
    /// <summary>The picture's own colours; its index 0 is see-through.</summary>
    Opaque = 0,

    /// <summary>
    /// The effects' mode 4 (<c>drawSprite_</c> with the draw half's alpha; 255 is 1): each texel is blended over what is behind by its own colour index, less the part of
    /// 255 the alpha leaves out, over 256: a low index (the sets' smoke) is faint, a high one (the flame's core) nearly solid, and as the alpha falls only the high
    /// indices still show. The picture's alpha holds the index.
    /// </summary>
    // orig: asm_TriChunkAlpha_, asm_TriChunkAlphaFade_ (_mpoly.ASM)
    // C: weight = index - _a_fadeValue (255 - alpha), nothing drawn at 0 or less; out = (src w + dst (256 - w)) / 256 per 5- or 6-bit channel
    IndexWeighted = 1,

    /// <summary>Blended with what is behind by <see cref="SceneSprite.Alpha"/>.</summary>
    Translucent = 2,

    /// <summary>Blended with what is behind by the picture's own alpha (a glow picture, <see cref="SceneGlow"/>) times <see cref="SceneSprite.Alpha"/>.</summary>
    Blended = 3,
}

/// <summary>The shape a sprite's picture is drawn as.</summary>
// orig: drawSprite_, drawSpriteRotated_, Lightning_DrawSegment_ (spelleff.c)
public enum SceneSpriteShape
{
    /// <summary>A square facing the camera, upright on the screen, turned by <see cref="SceneSprite.Turn"/> about its centre.</summary>
    Square = 0,

    /// <summary>
    /// A strip from <see cref="SceneSprite.Position"/> to <see cref="SceneSprite.To"/>, <see cref="SceneSprite.Width"/> wide, turned about its length to face the
    /// camera (a beam's segment): the picture's top row at the start, its columns across.
    /// </summary>
    Strip = 1,
}

/// <summary>The glow pictures (<c>.alf</c>: colours and an alpha of their own) the effects draw with <c>Alpha_DrawSprite_</c>, by the global that holds each.</summary>
// orig: Alpha_Load_ (alpha.c); the loads of spelleff.c's draw halves' Load_ functions and of InitEmitters_ (particle.c)
public enum SceneGlow
{
    /// <summary><c>fireAlpha</c>, efxgfx/fireglow.alf.</summary>
    Fire,
    /// <summary><c>mmglow</c>, efxgfx/mmgo.alf.</summary>
    MagicMissile,
    /// <summary><c>fbirdFlare</c>, efxgfx/dragflare.alf.</summary>
    Dragon,
    /// <summary><c>lightbeamGlow[0]</c>, efxgfx/lightglow1.alf (the next three follow it).</summary>
    LightBeam1,
    /// <summary><c>lightbeamGlow[1]</c>, efxgfx/lightglow2.alf.</summary>
    LightBeam2,
    /// <summary><c>lightbeamGlow[2]</c>, efxgfx/lightglow3.alf.</summary>
    LightBeam3,
    /// <summary><c>lightbeamGlow[3]</c>, efxgfx/lightglow4.alf.</summary>
    LightBeam4,
    /// <summary><c>fistAlpha</c>, efxgfx/fistFlare.alf.</summary>
    Fist,
    /// <summary><c>skullAlpha</c>, efxgfx/skullglow.alf.</summary>
    Skull,
    /// <summary><c>discGlow</c>, efxgfx/discflare.alf.</summary>
    Disc,
    /// <summary><c>sparkFlare</c>, efxgfx/sparkflare.alf.</summary>
    Spark,
    /// <summary><c>eyeGlow</c>, efxgfx/eyeglow.alf.</summary>
    Eye,
    /// <summary><c>nukeGlow</c>, efxgfx/nukeglow.alf.</summary>
    Nuke,
    /// <summary><c>g_particleAlpha[7]</c>, efxgfx/zapglow.alf.</summary>
    Zap,
    /// <summary><c>g_particleAlpha[10]</c>, efxgfx/lightnglow.alf.</summary>
    Lightning,
    /// <summary><c>g_particleAlpha[11]</c>, efxgfx/lightray.alf.</summary>
    LightRay,
    /// <summary><c>g_particleAlpha[13]</c>, efxgfx/fireglow2.alf.</summary>
    SecondFire,
    /// <summary><c>g_particleAlpha[14]</c>, efxgfx/blueglow.alf.</summary>
    Blue,
    /// <summary><c>g_particleAlpha[15]</c>, efxgfx/greenglow.alf.</summary>
    Green,
}

/// <summary>
/// A picture the scene draws facing the camera: a spell effect's sprite (a trail's glow, a bubble, an explosion, a beam's segment, a particle). The picture is a frame of
/// an effect-cache set (<see cref="Item"/>), the water bubble, the twisted master's picture or a glow picture (<see cref="Glow"/>), whose file the host finds itself, or
/// one of the frame's changing pictures (<see cref="Bitmap"/>). Presentation only: not part of the frame the game's rules know.
/// </summary>
/// <param name="Position">Its centre (a strip's start), in world units.</param>
/// <param name="Item">The effect cache's item (the set of <c>FXC_GetItemData_</c>), <see cref="WaterBubble"/> or a glow's (<see cref="Glow"/>).</param>
/// <param name="Frame">The frame of the set (already taken modulo the set's frame count by the maker of the sprite; a host takes it modulo again).</param>
/// <param name="Width">How wide the square or strip is, in world units (twice the half-width the original passes to <c>drawSprite_</c>).</param>
/// <param name="Height">How high the square is, in world units (a strip's length is from its start to <see cref="To"/>).</param>
/// <param name="Blend">How it is blended.</param>
/// <param name="Alpha">Its opacity, 0 to 1 (every blend but <see cref="SceneSpriteBlend.Opaque"/>).</param>
/// <param name="Shape">A square or a strip.</param>
/// <param name="To">A strip's end, in world units.</param>
/// <param name="Turn">A square's turn on the screen, in radians, counter-clockwise (<c>drawSpriteRotated_</c>).</param>
// orig: drawSprite_ (spelleff.c)
// new: carries what drawSprite_ is given by the effects' draw halves (a picture, a place, a size, a blend) to a host, with no game types
public readonly record struct SceneSprite(SceneVec3 Position, int Item, int Frame, float Width, float Height, SceneSpriteBlend Blend, float Alpha,
    SceneSpriteShape Shape = SceneSpriteShape.Square, SceneVec3 To = default, float Turn = 0f)
{
    /// <summary>The item number of the water bubble's picture (<c>g_WaterBubbles</c>, efxgfx/bubble.bmp), which is no effect-cache set.</summary>
    // orig: Bubbles_Load_ (spelleff.c)
    public const int WaterBubble = -1;

    /// <summary>The item number of a rain drop's streak: a grey line the host makes itself, <see cref="Frame"/> its shade on a ramp of 64 (0 black, 63 white).</summary>
    // orig: RainDraw_ (rain.c): Canvas_LineTranslucent_ in rainRGB[shade]
    public const int RainStreak = -40;

    /// <summary>The item number of a snow flake: a black square the host makes itself (the original's colour).</summary>
    // orig: FlakeDraw_ (rain.c): FillParticleNoTrans_ in gDefaultPal16's colour 255
    public const int SnowFlake = -41;

    /// <summary>The rain streak's shades (<see cref="RainStreak"/>'s frames).</summary>
    public const int RainShades = 64;

    /// <summary>The item number of the twisted master's picture (<c>g_TMaster</c>, efxgfx/tmaster.bmp through efxgfx/tmaster.p16), which is no effect-cache set.</summary>
    // orig: TMaster_Load_ (spelleff.c)
    public const int TwistedMaster = -42;

    // the changing pictures' items run down from here
    private const int FirstBitmap = -64;

    /// <summary>The item number of the frame's changing picture <paramref name="index"/> (<see cref="SceneFrame.Bitmaps"/>).</summary>
    public static int Bitmap(int index) => FirstBitmap - index;

    /// <summary>The changing picture an item number names (its index in <see cref="SceneFrame.Bitmaps"/>), or null for any other item.</summary>
    public static int? BitmapOf(int item) => item <= FirstBitmap && FirstBitmap - item < MostBitmaps ? FirstBitmap - item : null;

    /// <summary>How many changing pictures a frame may name.</summary>
    public const int MostBitmaps = 32;

    // the glows' items run down from here
    private const int FirstGlow = -2;

    /// <summary>The item number of a glow picture.</summary>
    public static int Glow(SceneGlow glow) => FirstGlow - (int)glow;

    /// <summary>The glow picture an item number names, or null for any other item.</summary>
    public static SceneGlow? GlowOf(int item) => item <= FirstGlow && FirstGlow - item <= (int)SceneGlow.Green ? (SceneGlow)(FirstGlow - item) : null;
}
