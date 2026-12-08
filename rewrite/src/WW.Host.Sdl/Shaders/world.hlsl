// The world's shaders: terrain, buildings, models and their sprites, the outdoor water, and the pick pass. Our own drawing,
// compiled to DXIL by the host's project (WW.Host.Sdl.csproj, target WWCompileShaders). SDL_GPU's D3D12 binding rules: a vertex shader's uniforms in space1,
// a fragment shader's textures and samplers in space2 and its uniforms in space3; a vertex attribute's semantic is TEXCOORD and its location.
//
// A vertex is the runner's mesh vertex (MeshBatch): position, texture u v, brightness, lightmap u v. Two kinds of draw read the last three otherwise:
//   a sprite (a camera-facing square, a tree's crown; or an upright one, turned about the vertical only): the position is the square's centre in model space,
//   the lightmap u v its corner's offset in world units;
//   the water: the position is the corner at rest, the brightness its wave's amplitude (0 where it does not wave), the lightmap u v the wave's two speeds.

#include "bindings.hlsli"

// ---- per pass (the vertex shader's slot 0): where the camera is and how it projects
cbuffer Pass : register(b0, space1)
{
    row_major float4x4 ViewProjection;   // world (row vector) to clip space; reverse depth: the near plane is 1, infinity 0
    float4 Eye;                          // xyz the eye; w the water's wave phase
    float4 CameraRight;                  // the camera's right in world space (a sprite's x)
    float4 CameraUp;                     // the camera's up in world space (a sprite's y)
};

// ---- per draw (the vertex shader's slot 1): where the mesh stands
cbuffer Placement : register(b1, space1)
{
    float4 Row0;                         // world.x = dot(Row0, float4(p, 1)): the model's turn and place
    float4 Row1;
    float4 Row2;
    float4 Shade;                        // x the object's brightness, y how it turns to the eye (GpuMesh.cs, Facing): 0 as placed, 1 a camera-facing sprite,
                                         // 2 an upright sprite, 3 seen from its front only; z 1 = an object's, drawn whole (not cut at the far distance)
};

// ---- per frame (the fragment shader's slot 0): fog, day light and the dynamic lights
#define MostLights 16
cbuffer Frame : register(b0, space3)
{
    float4 FogColor;                     // rgb the fog's colour, a how much of it at most
    float4 Fog;                          // x where it starts, y where it is whole (depths from the eye), z the day's light, w the number of lights
    float4 EyeAt;                        // xyz the eye
    float4 WaterDeep;                    // rgb the water's own colour, a its opacity
    float4 Output;                       // x 1 / the picture's gamma (the original lifts its palettes at load: Pal16_SetRGBGamma_)
    float4 ViewAxis;                     // xyz the camera's forward (a pixel's depth is along it), w the far distance from the eye (0: none)
    float4 LightPlace[MostLights];       // xyz a light's place, w its reach
    float4 LightColour[MostLights];      // rgb its colour (1 = as bright as full day on a white surface)
    float4 FogTable[16];                 // each fog table's colour (rgb) and percent / 255 (a), as last built (FogTables)
    float4 FogBuild;                     // what the table being built is built with
    float4 FogBuilt;                     // x the table being built (-1: none), y how many of its 5-6-5 colours (from 0) are built
    float4 Edge;                         // rgb the colour the world fades into at the far distance (the backdrop's fill), w where that fade starts
};

// ---- per draw (the fragment shader's slot 1): how the surface is drawn, and what it is for the pick
cbuffer Surface : register(b1, space3)
{
    float4 Mode;                         // x 1 = masked (texels of alpha 0 are holes), y the alpha it is drawn with, z 1 = unlit (its own colour, effects), 2 = a shadow,
                                         // 3 = an effect's mode-4 sprite, 4 = a glow picture; w 1 = alpha to coverage
    uint4 Pick;                          // x the pick code (ScenePick) written by the pick pass
};

TEXTURE_BINDING(0) Texture2D Albedo : register(t0, space2);
TEXTURE_BINDING(0) SamplerState AlbedoSampler : register(s0, space2);
TEXTURE_BINDING(1) Texture2D Lightmap : register(t1, space2);
TEXTURE_BINDING(1) SamplerState LightmapSampler : register(s1, space2);

struct VertexIn
{
    float3 Position : TEXCOORD0;
    float2 Uv : TEXCOORD1;
    float Brightness : TEXCOORD2;
    float2 LightUv : TEXCOORD3;
};

struct VertexOut
{
    float4 Clip : SV_Position;
    float2 Uv : TEXCOORD0;
    float2 LightUv : TEXCOORD1;
    float Brightness : TEXCOORD2;
    float3 World : TEXCOORD3;
    nointerpolation float Facing : TEXCOORD4;
    nointerpolation float Whole : TEXCOORD5;
    nointerpolation float3 Place : TEXCOORD6;
};

float3 Place(float3 p)
{
    float4 q = float4(p, 1);
    return float3(dot(Row0, q), dot(Row1, q), dot(Row2, q));
}

VertexOut VSMain(VertexIn v)
{
    VertexOut o;
    float3 world = Place(v.Position);
    float2 lightUv = v.LightUv;
    if (Shade.y > 1.5 && Shade.y < 2.5)
    {
        // an upright sprite (Part_DrawSpriteLocY_): its right across the level line from the object's place to the eye, its up the world's; the camera's right
        // when the eye stands over the place
        float2 across = Eye.xz - float2(Row0.w, Row2.w);
        float3 right = dot(across, across) > 1e-6 ? normalize(float3(-across.y, 0, across.x)) : CameraRight.xyz;
        world += right * v.LightUv.x + float3(0, v.LightUv.y, 0);
        lightUv = float2(0, 0);
    }
    else if (Shade.y > 0.5 && Shade.y < 1.5)
    {
        // a sprite: the square is built around its centre in the camera's own right and up, as the original builds it in camera space
        world += CameraRight.xyz * v.LightUv.x + CameraUp.xyz * v.LightUv.y;
        lightUv = float2(0, 0);
    }
    o.Clip = mul(float4(world, 1), ViewProjection);
    o.Uv = v.Uv;
    o.LightUv = lightUv;
    o.Brightness = v.Brightness * Shade.x;
    o.World = world;
    o.Facing = Shade.y;
    o.Whole = Shade.z;
    o.Place = float3(Row0.w, Row1.w, Row2.w);
    return o;
}

// The water's corner: its rest height, waving where it waves as the rules' surface test makes it (TerrainWater.IsUnderwater), with the GPU's own sine.
VertexOut VSWater(VertexIn v)
{
    VertexOut o;
    float3 world = v.Position;
    if (v.Brightness != 0)
    {
        const float step = 6.28318530718 / 1024.0;
        float along = floor(world.x / 16.0) + floor(Eye.w * v.LightUv.x);
        float across = floor(world.z / 16.0) + floor(Eye.w * v.LightUv.y);
        world.y += v.Brightness * (sin(fmod(along, 1024.0) * step) + cos(fmod(across, 1024.0) * step));
    }
    o.Clip = mul(float4(world, 1), ViewProjection);
    o.Uv = v.Uv;
    o.LightUv = float2(0, 0);
    o.Brightness = 1;
    o.World = world;
    o.Facing = 0;
    o.Whole = 0;
    o.Place = world;
    return o;
}

// The texel: a masked surface's holes are cut (the edge smoothed by alpha to coverage where the target has samples); an unmasked one shows a hole's texel black,
// as the original's colour index 0.
float4 Texel(VertexOut i)
{
    float4 t = Albedo.Sample(AlbedoSampler, i.Uv);
    if (Mode.x > 0.5)
    {
        if (Mode.w > 0.5)
        {
            clip(t.a - 0.02);
            t.a = saturate((t.a - 0.5) / max(fwidth(t.a), 0.0001) + 0.5);
        }
        else
        {
            clip(t.a - 0.5);
            t.a = 1;
        }
    }
    else
    {
        t.rgb *= t.a;
        t.a = 1;
    }
    return t;
}

// Farther from the eye than the far distance nothing of the world is drawn: the original's frustum stops at the plane gYonDist ahead; ours at that distance
// all round, the terrain and the buildings pixel by pixel, an object whole or not at all by its place (the renderer leaves out the draws of an object past it)
// (DEVIATION
// went while turning and looking up and down; a sphere about the eye is the same whichever way the view looks, and a crown is never cut across).
void CutFar(VertexOut i)
{
    clip(ViewAxis.w > 0 && i.Whole < 0.5 ? ViewAxis.w - length(i.World - EyeAt.xyz) : 1);
}

// Between the game's far plane distance and the far distance the world fades into the backdrop's fill, a pixel by its own distance, an object by its place's,
// so that it ends in the distance and not on a line (ours: the project's design notes; the original's world ends at its plane, at most fogged by the percent).
float3 Edged(float3 colour, VertexOut i)
{
    if (ViewAxis.w <= Edge.w)
    {
        return colour;
    }
    float distance = length((i.Whole > 0.5 ? i.Place : i.World) - EyeAt.xyz);
    return lerp(colour, Edge.rgb, saturate((distance - Edge.w) / (ViewAxis.w - Edge.w)));
}

// The original's fog (PixelFog, Pix_MixRGB_): a pixel's depth picks one of 16 tables between the fog's start and end (-1: none before the start).
int FogTableAt(float3 world)
{
    float depth = dot(world - EyeAt.xyz, ViewAxis.xyz);
    if (depth <= Fog.x)
    {
        return -1;
    }
    return depth >= Fog.y ? 15 : (int)min(floor((depth - Fog.x) / (Fog.y - Fog.x) * 16), 15);
}

// Table t takes (t + 1) / 16 of its percent toward its colour; while a table is built anew (FogTables, after the fog changed), its colours below the built count
// (the pixel's own colour as 5-6-5) have the new fog, the rest the old
// UNCERTAIN: the pixel's 5-6-5 value from our colour before the picture's gamma (the original's pixels carry the palettes' gamma)
float4 FogOf(int table, float3 colour)
{
    uint3 bits = (uint3)round(saturate(colour) * 255) >> uint3(3, 2, 3);
    uint pixel = (bits.r << 11) | (bits.g << 5) | bits.b;
    return table == (int)FogBuilt.x && pixel < (uint)FogBuilt.y ? FogBuild : FogTable[table];
}

float FogAmount(float3 world)
{
    int table = FogTableAt(world);
    return table < 0 ? 0 : (table + 1) / 16.0 * FogTable[table].a;
}

float3 Fogged(float3 colour, float3 world)
{
    int table = FogTableAt(world);
    if (table < 0)
    {
        return colour;
    }
    float4 fog = FogOf(table, colour);
    return lerp(colour, fog.rgb, (table + 1) / 16.0 * fog.a);
}

// The dynamic lights' sum at a place: each fades to nothing at its reach.
float3 Lights(float3 world)
{
    float3 sum = 0;
    int count = (int)Fog.w;
    for (int k = 0; k < count; k++)
    {
        float reach = LightPlace[k].w;
        float fade = saturate(1 - distance(LightPlace[k].xyz, world) / reach);
        sum += LightColour[k].rgb * fade * fade;
    }
    return sum;
}

// A one-sided surface (MeshStyle.OneSided: the terrain's ground, walls and canopy) is cut where it is seen from behind: its front's corners run clockwise on the
// screen, which the pipeline (front face counter-clockwise, PipelineBuilder) calls the back. RenderTile_ draws such a polygon only from its outer side.
void CutBehind(VertexOut i, bool front)
{
    clip(i.Facing > 2.5 && front ? -1 : 1);
}

float4 PSMain(VertexOut i, bool front : SV_IsFrontFace) : SV_Target
{
    CutBehind(i, front);
    CutFar(i);
    if (Mode.z > 3.5)
    {
        // a glow picture (asm_ScaleAlphaLine_): its colour plus what is behind kept at 1 - its alpha (the picture's colour is stored divided by its alpha:
        // EffectSpritePictures.GlowImage); not lit, not fogged (drawn after the world), times the draw's alpha
        float4 g = Albedo.Sample(AlbedoSampler, i.Uv);
        return float4(pow(max(g.rgb, 0), Output.x), g.a * Mode.y);
    }
    if (Mode.z > 2.5)
    {
        // an effect's mode-4 sprite (asm_TriChunkAlphaFade_): the texel's alpha is its colour index, weighed less the part of 255 the alpha leaves out, over 256;
        // its own colour, darkened by the fog's share with depth
        float4 w = Albedo.Sample(AlbedoSampler, i.Uv);
        float weight = (w.a * 255 - (1 - Mode.y) * 255) / 256;
        clip(weight - 0.0001);
        float faded = FogAmount(i.World);
        return float4(pow(max(w.rgb * (1 - faded), 0), Output.x), weight);
    }
    if (Mode.z > 1.5)
    {
        // a shadow: black, as see-through as its texel, gone into the fog with distance
        float fogged = FogAmount(i.World);
        return float4(0, 0, 0, Albedo.Sample(AlbedoSampler, i.Uv).a * Mode.y * (1 - fogged));
    }
    float4 t = Texel(i);
    float3 colour;
    if (Mode.z > 0.5)
    {
        colour = t.rgb;
    }
    else
    {
        // the original's light: the vertex's or the object's brightness, times the face's lightmap (white where there is none), at the day's light; plus the lights near
        // (the palette's shade row: RefPal16_Calculate_ makes row L the colour times (L + 1) / 32; the palettes are not faded while per-pixel colouring is on)
        float3 baked = i.Brightness * Lightmap.Sample(LightmapSampler, i.LightUv).rgb * Fog.z;
        colour = t.rgb * (baked + Lights(i.World));
    }
    return float4(pow(max(Edged(Fogged(colour, i.World), i), 0), Output.x), t.a * Mode.y);
}

// The water's surface: its own colour, more of the fog's (the sky's) colour the flatter it is seen, lit by the day.
float4 PSWater(VertexOut i) : SV_Target
{
    CutFar(i);
    float3 toEye = normalize(EyeAt.xyz - i.World);
    float grazing = pow(1 - saturate(toEye.y), 3);
    float3 colour = lerp(WaterDeep.rgb * Fog.z, FogColor.rgb, grazing * 0.6) + Lights(i.World) * 0.25;
    return float4(pow(max(Edged(Fogged(colour, i.World), i), 0), Output.x), lerp(WaterDeep.a, 0.95, grazing));
}

// The pick pass: the code of the nearest surface drawn under the cursor, a masked surface's holes cut as in the picture.
uint PSPick(VertexOut i, bool front : SV_IsFrontFace) : SV_Target
{
    CutBehind(i, front);
    if (Mode.x > 0.5)
    {
        clip(Albedo.Sample(AlbedoSampler, i.Uv).a - 0.5);
    }
    return Pick.x;
}
