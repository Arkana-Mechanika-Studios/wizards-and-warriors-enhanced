// The 2D canvas's fragment input and texture, shared by its shaders (canvas.hlsl, fsr.hlsl).
// Bindings as world.hlsl says.
#ifndef CANVAS_HLSLI
#define CANVAS_HLSLI

#include "bindings.hlsli"

TEXTURE_BINDING(0) Texture2D Letters : register(t0, space2);
TEXTURE_BINDING(0) SamplerState LettersSampler : register(s0, space2);

struct CanvasOut
{
    float4 Clip : SV_Position;
    float2 Uv : TEXCOORD0;
    float4 Colour : TEXCOORD1;
    nointerpolation float4 Rect : TEXCOORD2;    // the drawn part of the texture in texels: left, top, right, bottom (the filters read inside it only)
};

// the texture's size in texels
float2 TextureSize()
{
    uint width, height;
    Letters.GetDimensions(width, height);
    return float2(width, height);
}

// window pixels a texel across and down (the quads are upright: u follows x, v follows y)
float2 PixelsPerTexel(float2 texel)
{
    return 1.0 / max(abs(float2(ddx(texel.x), ddy(texel.y))), 1e-6);
}

// a texel of the drawn part by its whole position, the part's edge texel beyond it, colour times alpha (premultiplied)
float4 TexelOf(int2 at, float4 rect)
{
    int2 lo = int2(rect.xy);
    int2 hi = int2(rect.zw) - 1;
    float4 c = Letters.Load(int3(clamp(at, lo, hi), 0));
    return float4(c.rgb * c.a, c.a);
}

// bilinear at a texel position (centres at n + 0.5), kept inside the drawn part, through the bound (linear) sampler
float4 BilinearIn(float2 texel, float4 rect, float2 size)
{
    float2 at = clamp(texel, rect.xy + 0.5, rect.zw - 0.5);
    return Letters.SampleLevel(LettersSampler, at / size, 0);
}

// sharp-bilinear (the C# twin, with why k is the scale itself: WW.Host.Common SharpBilinear.Remap): bilinear sampling at a moved position: the texel's
// middle stays flat, only within 0.5 / k of its edge does the position cross the edge, k times as fast, so the step between two texels is blended over one
// window pixel. Written from the definition of libretro's sharp-bilinear (Themaister, public domain), k the scale itself, not its whole part.
float2 SharpTexel(float2 texel, float2 pixelsPerTexel)
{
    float2 k = max(1.0, pixelsPerTexel);
    float2 centre = floor(texel) + 0.5;
    float2 offset = texel - centre;
    float2 region = 0.5 - 0.5 / k;
    return centre + (offset - clamp(offset, -region, region)) * k;
}

// straight colour from premultiplied, times the quad's colour
float4 Straight(float4 premultiplied, float4 colour)
{
    float a = saturate(premultiplied.a);
    float3 rgb = a > 0.0 ? saturate(premultiplied.rgb / a) : 0.0;
    return float4(rgb, a) * colour;
}

#endif
