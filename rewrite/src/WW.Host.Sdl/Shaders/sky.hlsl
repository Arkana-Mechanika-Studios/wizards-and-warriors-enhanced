// The sky: one triangle over the whole picture, behind everything, laid out as the original's software renderer lays its backdrop (
// "Sky 1"): in rows of a 374-row view, the sky's colour above the band's top (the star clip: D6ReadyCanvas_ fills it), the level's panorama band (skydrop.m2k,
// 1,024 x 90, a column per 1,024th of a turn) from there down (D6DrawHorizonSKY_), the horizon trees over it (D6DrawHorizonTREES_) and the trees' fill pattern
// below. Then the stars (StarsDraw_, by night), the sun and the moon. Its columns hung on the world, not on the view (Sky 2). Bindings as world.hlsl says.

#include "bindings.hlsli"

cbuffer Sky : register(b0, space3)
{
    float4 Forward;      // the camera's forward in world space
    float4 Right;        // its right, times the tangent of half the view's width
    float4 Up;           // its up, times the tangent of half the view's height
    float4 Zenith;       // rgb the colour above the band, w 1 / the picture's gamma
    float4 Horizon;      // rgb the colour below the band and the trees
    float4 Band;         // x the band's place at the compass's 0 (north), y its columns a 1,024th of a turn; z the day's light; w 1 when the band is shown (Sky 2)
    float4 BandShift;    // rgb what the band's colours move by (the game's sky colour less the day's blue)
    float4 BandDim;      // rgb how far the band is mixed toward the sky's colour at dawn, dusk and night; w 1 when it is
    float4 SkyColour;    // rgb the game's sky colour
    float4 Sun;          // xy the sun's middle as the camera's right and up tangents, z its half size in tangents, w 1 when it is drawn
    float4 Moon;         // the same for the moon
    float4 Rows;         // x the horizon's up tangent, y the original's rows (of a 374-row view) per tangent, z the star clip in those rows above the horizon
    float4 Trees;        // x the picture's place at the compass's 0, y its columns a 1,024th of a turn, z the top's rows, w the rows in all (0: no trees)
    float4 TreeLook;     // rgb the fade colour, w its percent (the palette's fade toward it)
    float4 Stars;        // x 1 when the stars are drawn, y the frame's twinkle (a number that changes every frame)
    float4 StarTop;      // rgb the brightest star's colour (the stars' gradient's last entry)
};

// The band's colour as the game's sky palette makes it (MakeSkyPal2K565_, SkyBand.Colour): the texel's 5-6-5 bits (red and blue times 8, green times 4) moved by
// the sky's colour less the day's blue, mixed toward the sky's colour by the dim weights in 256ths, in whole numbers held to 0 to 255 only at the end, then cut
// to 5-6-5 and widened as our textures are (the high bits repeated)
float3 BandColour(float3 texel)
{
    int3 bits = int3(round(texel * 255)) >> int3(3, 2, 3);
    int3 v = (bits << int3(3, 2, 3)) + int3(round(BandShift.rgb * 255));
    if (BandDim.w > 0.5)
    {
        int3 w = int3(round(BandDim.rgb * 256));
        v = ((w * int3(round(SkyColour.rgb * 255))) >> 8) + (((256 - w) * v) >> 8);
    }
    int3 q = clamp(v, 0, 255) >> int3(3, 2, 3);
    return float3((q << int3(3, 2, 3)) | (q >> int3(2, 4, 2))) / 255;
}

TEXTURE_BINDING(0) Texture2D Panorama : register(t0, space2);
TEXTURE_BINDING(0) SamplerState PanoramaSampler : register(s0, space2);
TEXTURE_BINDING(1) Texture2D SunMap : register(t1, space2);
TEXTURE_BINDING(1) SamplerState SunSampler : register(s1, space2);
TEXTURE_BINDING(2) Texture2D MoonMap : register(t2, space2);
TEXTURE_BINDING(2) SamplerState MoonSampler : register(s2, space2);
TEXTURE_BINDING(3) Texture2D TreeMap : register(t3, space2);
TEXTURE_BINDING(3) SamplerState TreeSampler : register(s3, space2);
TEXTURE_BINDING(4) Texture2D StarMap : register(t4, space2);
TEXTURE_BINDING(4) SamplerState StarSampler : register(s4, space2);

static const float Tau = 6.28318531;

// Where the backdrop's pictures lie, in rows and columns of the original's 374-row view. The original draws them on its
// own pixels: the horizon's row projected from the software camera's middle row 187.5 (InitFrustum_: h x 0.5 + 0.5) and cut toward 0 (D6GetHorizon_, _CHP),
// the band's first column the heading cut (D6DrawHorizonSKY_), the sun's top left corner cut (SunMoonDraw_), each picture then copied texel by texel. Ours
// keeps the places whole (not cut) and takes the texel a pixel lies in: at the original's size every pixel takes the texel the original's pixel shows (the
// floor of a place half a row past the pixel's middle is the cut place's row), and at a larger picture, turning or walking, the band, the trees and the sun
// glide with the world instead of stepping a 374th of the view at a time (play test 6: they stepped against the smoothly drawn trees).

// The rows a pixel lies below the band's top (gD6StarHorizonClip: the horizon's row less the star clip's rows), as a place: its floor is the band's row
float BandRow(float tangentUp)
{
    return (Rows.x - tangentUp) * Rows.y + Rows.z;
}

// Sky 2 (play test 9): the backdrop's columns hang on the world, not on the view: a ray's compass direction in 1,024ths of a turn (0 up to 1,024, the
// heading's way: the forward (sin, 0, cos) of it). Turning the view moves the band and the trees exactly as it moves the hills; the original laid them from
// the view's edge, a column a row across, so they slid along with the view at about half the world's pace. Their rows still hang flat from the horizon.
float Compass(float3 ray)
{
    float compass = atan2(ray.x, ray.z) * (1024 / 6.28318530718);
    return compass < 0 ? compass + 1024 : compass;
}

// The column of a picture repeating every width columns that a place across shows (its floor, kept within the picture when the place is below 0)
uint ColumnOf(float across, uint width)
{
    int column = int(floor(across)) % int(width);
    return uint(column < 0 ? column + int(width) : column);
}

// The two texels a pixel's place lies between and the second one's weight: the share of the pixel (perPixel texels wide, the place its middle) that
// lies past the boundary between them (Turn 2, play test 7). The original copies its backdrop's pictures a texel to a pixel; at that size the pixel's
// middle is a texel's middle and the weight is 0 or 1, the texel itself. Drawn larger (1280 x 720: 1.9 pixels a texel), a texel's own pixels stay its
// colour and only the pixel a boundary crosses mixes the two, so edges are as sharp as the picture's own but do not stand in 1- and 2-pixel stairs, and
// a picture gliding with the turn does not flicker between them.
int Between(float place, float perPixel, out float weight)
{
    float x = place - 0.5;
    float first = floor(x);
    weight = saturate((x - first - 0.5) / max(perPixel, 1e-4) + 0.5);
    return int(first);
}

// A star's pixel in the original's view: its tangents right and up in rows of a 374-row view, cut (Camera_ProjectVert_, _CHP)
int2 OriginalPixel(float2 at)
{
    return int2(floor(at.x * Rows.y), floor(-at.y * Rows.y));
}

// The stars over the sky's colour above the star clip (StarsDraw_: the canvas's bottom clip moved up to gD6StarHorizonClip): the star map's texels around
// the ray's (StarField.Map: longitude across, latitude down, a star's place inside its texel in red and green, its light in blue); a star in front of the
// camera whose pixel of the original's view is this pixel's takes it, in the colour starRGB[light + twinkle] of the gradient from the sky's colour to the
// brightest star's (Color__Gradient16_: the last entry the brightest itself)
float3 StarsOver(float3 colour, float3 ray, float2 at, float below)
{
    if (Stars.x < 0.5 || (below >= 0 && Rows.z >= -1e5))
    {
        return colour;
    }
    uint width, height;
    StarMap.GetDimensions(width, height);
    float longitude = atan2(ray.z, ray.x);
    longitude += longitude < 0 ? Tau : 0;
    int2 texel = int2(longitude / Tau * width, (0.25 - asin(clamp(ray.y, -1, 1)) / Tau) * 2 * height);
    int2 pixel = OriginalPixel(at);
    float3 forward = normalize(Forward.xyz), right = normalize(Right.xyz), up = normalize(Up.xyz);
    for (int dy = -1; dy <= 1; dy++)
    {
        for (int dx = -1; dx <= 1; dx++)
        {
            int2 q = int2((texel.x + dx + width) % width, clamp(texel.y + dy, 0, int(height) - 1));
            float4 star = StarMap.Load(int3(q, 0));
            if (star.a < 0.5)
            {
                continue;
            }
            float starLongitude = (q.x + (star.r * 255 + 0.5) / 256) / width * Tau;
            float starLatitude = Tau / 4 - (q.y + (star.g * 255 + 0.5) / 256) / height * Tau / 2;
            float3 d = float3(cos(starLatitude) * cos(starLongitude), sin(starLatitude), cos(starLatitude) * sin(starLongitude));
            float facing = dot(d, forward);
            if (facing <= 0 || any(OriginalPixel(float2(dot(d, right), dot(d, up)) / facing) != pixel))
            {
                continue;
            }
            // Random_(starNumRGB / 8) a star and a frame: a hash of the star's texel and the frame
            uint twinkle = ((uint(q.x) * 73856093u) ^ (uint(q.y) * 19349663u) ^ (uint(Stars.y) * 83492791u)) >> 7 & 3u;
            uint index = min(uint(round(star.b * 255)) + twinkle, 31u);
            return index >= 31u ? StarTop.rgb : SkyColour.rgb + (StarTop.rgb - SkyColour.rgb) * index / 32;
        }
    }
    return colour;
}

// The horizon trees over the sky (D6DrawHorizonTREES_): the tree drop's top and the drop as a strip across the view, in rows of a 374-row view, its top
// 24 rows below the horizon less the strip's height, each pixel's column the heading's start plus its place across, the picture repeating; the picture is
// read pixel by pixel (the original scales by whole pixels; drawn larger, a boundary's pixel mixes its two texels: Between). The palette's light 0 is its darkest shade, which the game's fade has taken from the brightest toward
// the fade colour by the percent (RPal__SetColor_, asm_PalRemap565_).
float3 TreesOver(float3 colour, float2 at, float compass, float perPixel)
{
    float rows = Trees.w;
    float below = (Rows.x - at.y) * Rows.y - 24 + rows;   // rows down the strip from its top, a place (Turn 1)
    if (rows < 1 || Rows.z < -1e5 || below < -1 || below >= rows + 1)
    {
        return colour;
    }
    uint width, height;
    TreeMap.GetDimensions(width, height);
    // the four texels around the place, each by its share (Between), mixed by their alpha: rows outside the strip are clear
    float across, down;
    int column = Between(Trees.x + compass * Trees.y, perPixel * Trees.y * 162.974661 / Rows.y, across);
    int row = Between(below, perPixel, down);
    float4 sum = 0;
    for (int dy = 0; dy < 2; dy++)
    {
        for (int dx = 0; dx < 2; dx++)
        {
            float share = (dx == 0 ? 1 - across : across) * (dy == 0 ? 1 - down : down);
            int y = row + dy;
            if (share <= 0 || y < 0 || y >= int(rows))
            {
                continue;
            }
            float4 texel = TreeMap.Load(int3(ColumnOf(column + dx, width), y, 0));
            sum += share * float4(lerp(texel.rgb, TreeLook.rgb, TreeLook.w) * Band.z * texel.a, texel.a);
        }
    }
    return colour * (1 - sum.a) + sum.rgb;
}

// The sun or the moon over the sky where this ray meets its picture (SunMoonDraw_: the picture's top left at the body's projected place less half its size,
// then copied pixel by pixel at its own size in the original's 374-row view: no filtering; the place kept whole, Turn 1), mixed by its alpha byte as
// D6_Bitmap_AlphaXDraw565_ mixes (a x picture + (255 - a) x behind) / 256 (255 the picture alone, 0 nothing); full above the star clip, and below it its weight
// falls by 16 of 256 a row (D6_Bitmap_FadeAlphaXDraw565_, D6_Bitmap_StencilSunMoon565_), so 16 rows fade it out; below that (the trees) nothing
float3 Body(float3 colour, float2 at, float4 body, Texture2D map, float perPixel)
{
    uint width, height;
    map.GetDimensions(width, height);
    // the texel our pixel lies in, from the top left corner at the body's place less half the picture (in the 374-row view, from the software camera's
    // middle 219.5 across and 187.5 down, InitFrustum_); half a pixel past the pixel's middle (the + 1 across, the 187.5 down), so that at the original's
    // size each pixel takes the texel the original's cut corner gives it
    // (the four texels around it, each by its share of the pixel: Between)
    float2 place = float2(1 + (at.x - body.x) * Rows.y + width / 2, (body.y - at.y) * Rows.y + height / 2);
    if (body.w < 0.5 || any(place < -1) || place.x >= width + 1 || place.y >= height + 1)
    {
        return colour;
    }
    float across, down;
    int2 texel = int2(Between(place.x, perPixel, across), Between(place.y, perPixel, down));
    float4 sum = 0;
    for (int dy = 0; dy < 2; dy++)
    {
        for (int dx = 0; dx < 2; dx++)
        {
            float share = (dx == 0 ? 1 - across : across) * (dy == 0 ? 1 - down : down);
            int2 q = texel + int2(dx, dy);
            if (share > 0 && all(q >= 0) && q.x < int(width) && q.y < int(height))
            {
                float4 t = map.Load(int3(q, 0));
                sum += share * float4(t.rgb * t.a, t.a);
            }
        }
    }
    if (sum.a <= 0)
    {
        return colour;
    }
    float3 picture = sum.rgb / sum.a;
    float a = round(sum.a * 255 * saturate(1 - floor(BandRow(at.y)) * 16 / 256));
    return a <= 0 ? colour : a >= 255 ? picture : (a * picture + (255 - a) * colour) / 256;
}

struct SkyOut
{
    float4 Clip : SV_Position;
    float2 Ndc : TEXCOORD0;
};

SkyOut VSSky(uint id : SV_VertexID)
{
    // one triangle that covers the picture: (-1,-1), (3,-1), (-1,3)
    float2 p = float2((id == 1) ? 3.0 : -1.0, (id == 2) ? 3.0 : -1.0);
    SkyOut o;
    o.Clip = float4(p, 0, 1);
    o.Ndc = p;
    return o;
}

// The backdrop at a pixel (its tangents right and up, its compass direction): the sky's colour above the band's top, the band below it for its rows (its
// column the compass direction, a column a 1,024th of a turn: Sky 2; its rows in rows of a 374-row view as the original scales its bitmaps), the fill
// below the band
float3 Backdrop(float2 at, float compass, float perPixel)
{
    float below = BandRow(at.y);   // rows below the band's top
    uint width, height;
    Panorama.GetDimensions(width, height);
    if (below < 0 || Rows.z < -1e5)
    {
        return Zenith.rgb;
    }
    if (Band.w < 0.5 || below >= height)
    {
        return Horizon.rgb;
    }
    // the texels as D6_Bitmap_DrawAreaM2K_ copies them, each in the band's palette colour (BandColour: a texel filtered before it would cut to another
    // 5-6-5 colour), the four around the place each by its share of the pixel (Between: the texel itself at the original's size)
    float across, down;
    int column = Between(Band.x + compass * Band.y, perPixel * Band.y * 162.974661 / Rows.y, across);   // its texels a pixel across: 1,024 / 2 pi a radian
    int row = Between(below, perPixel, down);
    int2 rows = clamp(int2(row, row + 1), 0, int(height) - 1);
    float3 top = lerp(BandColour(Panorama.Load(int3(ColumnOf(column, width), rows.x, 0)).rgb),
        BandColour(Panorama.Load(int3(ColumnOf(column + 1, width), rows.x, 0)).rgb), across);
    float3 bottom = lerp(BandColour(Panorama.Load(int3(ColumnOf(column, width), rows.y, 0)).rgb),
        BandColour(Panorama.Load(int3(ColumnOf(column + 1, width), rows.y, 0)).rgb), across);
    return lerp(top, bottom, down);
}

float4 PSSky(SkyOut i) : SV_Target
{
    float3 ray = normalize(Forward.xyz + i.Ndc.x * Right.xyz + i.Ndc.y * Up.xyz);
    float facing = dot(ray, Forward.xyz);
    float2 at = float2(dot(ray, normalize(Right.xyz)), dot(ray, normalize(Up.xyz))) / facing;   // the ray's tangents right and up
    // the original's rows (and columns: square pixels) a pixel of ours spans, for the pictures' edges (Between)
    float perPixel = 187 * abs(ddy(i.Ndc.y));
    float compass = Compass(ray);
    float3 colour = Backdrop(at, compass, perPixel);
    // HandleSky_: the stars, then the sun and the moon over the backdrop
    colour = StarsOver(colour * Band.z, ray, at, BandRow(at.y));
    colour = Body(Body(colour, at, Sun, SunMap, perPixel), at, Moon, MoonMap, perPixel);
    colour = TreesOver(colour, at, compass, perPixel);
    return float4(pow(max(colour, 0), Zenith.w), 1);
}
