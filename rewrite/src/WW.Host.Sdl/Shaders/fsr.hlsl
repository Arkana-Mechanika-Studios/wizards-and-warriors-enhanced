// The interface's FSR 1 upscaling (the display's "fsr" interface scaling): AMD FidelityFX Super Resolution 1,
// its edge-adaptive upscaler (EASU: a 12-texel Lanczos-like kernel stretched along the local edge, clamped to its four nearest texels) and its sharpener
// (RCAS: a cross of the upscaled picture's neighbours sharpened as far as it can without clipping). Runs on the player's GPU over the game's own pictures.
//
// Ported to HLSL from AMD's ffx_fsr1.h (FidelityFX-FSR v1.20210629, the 32-bit paths FsrEasuF and FsrRcasF; rewrite/PROVENANCE.md, THIRD-PARTY-NOTICES.md).
// Changes: both passes run in the one quad's shader: RCAS's four neighbours are EASU's at the window pixels beside (a quad is a part of a picture, drawn
// once; the result is the two passes' inside the quad); the texels are read by whole position inside the drawn part (the part's edge texel beyond it), the
// colours premultiplied with alpha carried through EASU's weights; ffx_a.h's approximate reciprocals are exact ones (guarded against 0); under 1:1 the
// picture is sampled bilinearly. RCAS's sharpness is 0.2 stops (AMD's sample's default), no denoise. Its notice:
//
// Copyright (c) 2021 Advanced Micro Devices, Inc. All rights reserved.
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files(the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and / or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions :
// The above copyright notice and this permission notice shall be included in
// all copies or substantial portions of the Software.
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT.IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
// THE SOFTWARE.

#include "canvas.hlsli"

#define FSR_RCAS_LIMIT (0.25 - (1.0 / 16.0))
#define FSR_RCAS_SHARPNESS 0.2          // stops below the most (0)

// a reciprocal that stays finite at 0 (ffx_a.h's approximations do)
float SafeRcp(float x)
{
    return 1.0 / max(x, 1e-8);
}

// Filtering for a given tap for the scalar.
void FsrEasuTapF(inout float4 aC, inout float aW, float2 off, float2 dir, float2 len, float lob, float clp, float4 c)
{
    // Rotate offset by direction.
    float2 v;
    v.x = (off.x * (dir.x)) + (off.y * dir.y);
    v.y = (off.x * (-dir.y)) + (off.y * dir.x);
    // Anisotropy.
    v *= len;
    // Compute distance^2.
    float d2 = v.x * v.x + v.y * v.y;
    // Limit to the window as at corner, 2 taps can easily be outside.
    d2 = min(d2, clp);
    // Approximation of lancos2 without sin or rcp, or sqrt to get x.
    //  (25/16 * (2/5 * x^2 - 1)^2 - (25/16 - 1)) * (1/4 * x^2 - 1)^2
    float wB = (2.0 / 5.0) * d2 - 1.0;
    float wA = lob * d2 - 1.0;
    wB *= wB;
    wA *= wA;
    wB = (25.0 / 16.0) * wB - (25.0 / 16.0 - 1.0);
    float w = wB * wA;
    // Do weighted average.
    aC += c * w;
    aW += w;
}

// Accumulate direction and length; w the bilinear weight of this 'c' (s t u v).
void FsrEasuSetF(inout float2 dir, inout float len, float w, float lA, float lB, float lC, float lD, float lE)
{
    // Direction is the '+' diff.
    //    a
    //  b c d
    //    e
    // Then takes magnitude from abs average of both sides of 'c'.
    // Length converts gradient reversal to 0, smoothly to non-reversal at 1, shaped, then adding horz and vert terms.
    float dc = lD - lC;
    float cb = lC - lB;
    float lenX = SafeRcp(max(abs(dc), abs(cb)));
    float dirX = lD - lB;
    dir.x += dirX * w;
    lenX = saturate(abs(dirX) * lenX);
    lenX *= lenX;
    len += lenX * w;
    // Repeat for the y axis.
    float ec = lE - lC;
    float ca = lC - lA;
    float lenY = SafeRcp(max(abs(ec), abs(ca)));
    float dirY = lE - lA;
    dir.y += dirY * w;
    lenY = saturate(abs(dirY) * lenY);
    lenY *= lenY;
    len += lenY * w;
}

// luma times 2
float Luma(float4 c)
{
    return c.b * 0.5 + (c.r * 0.5 + c.g);
}

// EASU at a texel position (centres at n + 0.5): the premultiplied colour
float4 FsrEasuF(float2 texel, float4 rect)
{
    // Get position of 'f'.
    float2 pp = texel - 0.5;
    float2 fp = floor(pp);
    pp -= fp;
    int2 f0 = int2(fp);
    // 12-tap kernel.
    //    b c
    //  e f g h
    //  i j k l
    //    n o
    float4 b = TexelOf(f0 + int2(0, -1), rect);
    float4 c = TexelOf(f0 + int2(1, -1), rect);
    float4 e = TexelOf(f0 + int2(-1, 0), rect);
    float4 f = TexelOf(f0 + int2(0, 0), rect);
    float4 g = TexelOf(f0 + int2(1, 0), rect);
    float4 h = TexelOf(f0 + int2(2, 0), rect);
    float4 i = TexelOf(f0 + int2(-1, 1), rect);
    float4 j = TexelOf(f0 + int2(0, 1), rect);
    float4 k = TexelOf(f0 + int2(1, 1), rect);
    float4 l = TexelOf(f0 + int2(2, 1), rect);
    float4 n = TexelOf(f0 + int2(0, 2), rect);
    float4 o = TexelOf(f0 + int2(1, 2), rect);
    float bL = Luma(b), cL = Luma(c), eL = Luma(e), fL = Luma(f), gL = Luma(g), hL = Luma(h);
    float iL = Luma(i), jL = Luma(j), kL = Luma(k), lL = Luma(l), nL = Luma(n), oL = Luma(o);
    // Accumulate for bilinear interpolation.
    float2 dir = 0.0;
    float len = 0.0;
    FsrEasuSetF(dir, len, (1.0 - pp.x) * (1.0 - pp.y), bL, eL, fL, gL, jL);
    FsrEasuSetF(dir, len, pp.x * (1.0 - pp.y), cL, fL, gL, hL, kL);
    FsrEasuSetF(dir, len, (1.0 - pp.x) * pp.y, fL, iL, jL, kL, nL);
    FsrEasuSetF(dir, len, pp.x * pp.y, gL, jL, kL, lL, oL);
    // Normalize with approximation, and cleanup close to zero.
    float2 dir2 = dir * dir;
    float dirR = dir2.x + dir2.y;
    bool zro = dirR < (1.0 / 32768.0);
    dirR = zro ? 1.0 : rsqrt(dirR);
    dir.x = zro ? 1.0 : dir.x;
    dir *= dirR;
    // Transform from {0 to 2} to {0 to 1} range, and shape with square.
    len = len * 0.5;
    len *= len;
    // Stretch kernel {1.0 vert|horz, to sqrt(2.0) on diagonal}.
    float stretch = (dir.x * dir.x + dir.y * dir.y) * SafeRcp(max(abs(dir.x), abs(dir.y)));
    // Anisotropic length after rotation,
    //  x := 1.0 lerp to 'stretch' on edges
    //  y := 1.0 lerp to 2x on edges
    float2 len2 = float2(1.0 + (stretch - 1.0) * len, 1.0 - 0.5 * len);
    // Based on the amount of 'edge',
    // the window shifts from +/-{sqrt(2.0) to slightly beyond 2.0}.
    float lob = 0.5 + ((1.0 / 4.0 - 0.04) - 0.5) * len;
    // Set distance^2 clipping point to the end of the adjustable window.
    float clp = SafeRcp(lob);
    // Accumulation mixed with min/max of 4 nearest.
    float4 min4 = min(min(f, g), min(j, k));
    float4 max4 = max(max(f, g), max(j, k));
    float4 aC = 0.0;
    float aW = 0.0;
    FsrEasuTapF(aC, aW, float2(0.0, -1.0) - pp, dir, len2, lob, clp, b);
    FsrEasuTapF(aC, aW, float2(1.0, -1.0) - pp, dir, len2, lob, clp, c);
    FsrEasuTapF(aC, aW, float2(-1.0, 1.0) - pp, dir, len2, lob, clp, i);
    FsrEasuTapF(aC, aW, float2(0.0, 1.0) - pp, dir, len2, lob, clp, j);
    FsrEasuTapF(aC, aW, float2(0.0, 0.0) - pp, dir, len2, lob, clp, f);
    FsrEasuTapF(aC, aW, float2(-1.0, 0.0) - pp, dir, len2, lob, clp, e);
    FsrEasuTapF(aC, aW, float2(1.0, 1.0) - pp, dir, len2, lob, clp, k);
    FsrEasuTapF(aC, aW, float2(2.0, 1.0) - pp, dir, len2, lob, clp, l);
    FsrEasuTapF(aC, aW, float2(2.0, 0.0) - pp, dir, len2, lob, clp, h);
    FsrEasuTapF(aC, aW, float2(1.0, 0.0) - pp, dir, len2, lob, clp, g);
    FsrEasuTapF(aC, aW, float2(1.0, 2.0) - pp, dir, len2, lob, clp, o);
    FsrEasuTapF(aC, aW, float2(0.0, 2.0) - pp, dir, len2, lob, clp, n);
    // Normalize and dering.
    return min(max4, max(min4, aC * SafeRcp(aW)));
}

// RCAS over the cross b (above), d (left), e (the pixel), f (right), h (below): the sharpened premultiplied colour, e's alpha passed through
float4 FsrRcasF(float4 b, float4 d, float4 e, float4 f, float4 h)
{
    // Min and max of ring.
    float3 mn4 = min(min(b.rgb, d.rgb), min(f.rgb, h.rgb));
    float3 mx4 = max(max(b.rgb, d.rgb), max(f.rgb, h.rgb));
    // Immediate constants for peak range.
    float2 peakC = float2(1.0, -1.0 * 4.0);
    // Limiters, these need to be high precision RCPs.
    float3 hitMin = min(mn4, e.rgb) / max(4.0 * mx4, 1e-8);
    float3 hitMax = (peakC.x - max(mx4, e.rgb)) / min(4.0 * mn4 + peakC.y, -1e-8);
    float3 lobeRGB = max(-hitMin, hitMax);
    float lobe = max(-FSR_RCAS_LIMIT, min(max(lobeRGB.r, max(lobeRGB.g, lobeRGB.b)), 0.0)) * exp2(-FSR_RCAS_SHARPNESS);
    // Resolve.
    float rcpL = 1.0 / (4.0 * lobe + 1.0);
    float3 pix = (lobe * b.rgb + lobe * d.rgb + lobe * h.rgb + lobe * f.rgb + e.rgb) * rcpL;
    return float4(clamp(pix, 0.0, e.a), e.a);
}

float4 PSFsr(CanvasOut i) : SV_Target
{
    float2 size = TextureSize();
    float2 texel = i.Uv * size;
    float2 scale = PixelsPerTexel(texel);
    if (max(scale.x, scale.y) <= 1.01)
    {
        // not enlarged: bilinear (sharp-bilinear's k is 1), the texel itself at 1:1
        return BilinearIn(SharpTexel(texel, scale), i.Rect, size) * i.Colour;
    }
    // EASU at the pixel and at the window pixels beside it, then RCAS over them
    float2 across = float2(1.0 / scale.x, 0.0);
    float2 down = float2(0.0, 1.0 / scale.y);
    float4 e = FsrEasuF(texel, i.Rect);
    float4 b = FsrEasuF(texel - down, i.Rect);
    float4 d = FsrEasuF(texel - across, i.Rect);
    float4 f = FsrEasuF(texel + across, i.Rect);
    float4 h = FsrEasuF(texel + down, i.Rect);
    return Straight(FsrRcasF(b, d, e, f, h), i.Colour);
}
