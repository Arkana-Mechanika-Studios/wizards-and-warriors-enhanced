// The 2D canvas: the overlay's and the screens' rectangles, letters and pictures, as coloured quads over the picture. One texture
// holds the stand-in font's letters and a white texel for plain fills; a picture's quad samples the picture. PSCanvas samples with the bound sampler (nearest
// or bilinear); PSSharp is the interface's sharp-bilinear scaling; the upscaler is fsr.hlsl. Bindings as world.hlsl says.

#include "canvas.hlsli"

cbuffer Canvas : register(b0, space1)
{
    float4 Size;         // xy the canvas's size in its own pixels
};

struct CanvasIn
{
    float2 Position : TEXCOORD0;
    float2 Uv : TEXCOORD1;
    float4 Colour : TEXCOORD2;
    float4 Rect : TEXCOORD3;
};

CanvasOut VSCanvas(CanvasIn v)
{
    CanvasOut o;
    o.Clip = float4(v.Position.x / Size.x * 2 - 1, 1 - v.Position.y / Size.y * 2, 0, 1);
    o.Uv = v.Uv;
    o.Colour = v.Colour;
    o.Rect = v.Rect;
    return o;
}

float4 PSCanvas(CanvasOut i) : SV_Target
{
    return Letters.Sample(LettersSampler, i.Uv) * i.Colour;
}

// sharp-bilinear (the display's "sharp" interface scaling), the bound sampler bilinear
float4 PSSharp(CanvasOut i) : SV_Target
{
    float2 size = TextureSize();
    float2 texel = i.Uv * size;
    return BilinearIn(SharpTexel(texel, PixelsPerTexel(texel)), i.Rect, size) * i.Colour;
}
