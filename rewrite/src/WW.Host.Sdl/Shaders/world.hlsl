// The world's shaders: terrain, buildings, models and their sprites, the outdoor water, and the pick pass. Our own drawing,
// compiled to DXIL by the host's project (WW.Host.Sdl.csproj, target WWCompileShaders). SDL_GPU's D3D12 binding rules: a vertex shader's uniforms in space1,
// a fragment shader's textures and samplers in space2 and its uniforms in space3; a vertex attribute's semantic is TEXCOORD and its location.
//
// A vertex is the runner's mesh vertex (MeshBatch): position, texture u v, brightness, lightmap u v.
// The unlit party atlas flags indoor rings in lightmap U. Two other draws reuse the last three attributes.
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
                                         // 2 an upright sprite, 3 seen from its front only. z 1 draws an object whole, 2 keeps the controlled body intact,
                                         // 3 opens a canopy around the party, 4 filters a tree's floated sprite without cutting it.
};

// ---- per frame (the fragment shader's slot 0): fog, day light and the dynamic lights
#define MostLights 16
cbuffer Frame : register(b0, space3)
{
    float4 FogColor;                     // rgb the fog's colour, a how much of it at most
    float4 Fog;                          // x where it starts, y where it is whole (depths from the eye), z the day's light, w the number of lights
    float4 EyeAt;                        // xyz the eye, w the strategic camera's extra distance
    float4 WaterDeep;                    // rgb the water's own colour, a its opacity
    float4 Output;                       // x 1 / the picture's gamma (the original lifts its palettes at load: Pal16_SetRGBGamma_)
    float4 ViewAxis;                     // xyz the camera's forward (a pixel's depth is along it), w the far distance from the eye (0: none)
    float4 LightPlace[MostLights];       // xyz a light's place, w its reach
    float4 LightColour[MostLights];      // rgb its colour (1 = as bright as full day on a white surface)
    float4 FogTable[16];                 // each fog table's colour (rgb) and percent / 255 (a), as last built (FogTables)
    float4 FogBuild;                     // what the table being built is built with
    float4 FogBuilt;                     // x the table being built (-1: none), y how many of its 5-6-5 colours (from 0) are built
    float4 Edge;                         // rgb the colour the world fades into at the far distance (the backdrop's fill), w where that fade starts
    float4 RoomEye;                      // original eye and grid spacing, zero outside a cutaway
    float4 WallRanges[64];               // 256 directions around the player at local torso height
    float4 Indirect[64];                 // ambient reach around a corner, never used for picking
};

// ---- per draw (the fragment shader's slot 1): how the surface is drawn, and what it is for the pick
cbuffer Surface : register(b1, space3)
{
    float4 Mode;                         // x 1 = masked (texels of alpha 0 are holes), y the alpha it is drawn with, z 1 = unlit (its own colour, effects), 2 = a shadow,
                                         // 3 = an effect's mode-4 sprite, 4 = a glow picture; w 1 = alpha to coverage
    uint4 Pick;                          // x the pick code (ScenePick) written by the pick pass
};

TEXTURE_BINDING(0) Texture2D RoomColumns : register(t0, space2);
TEXTURE_BINDING(0) SamplerState RoomSampler : register(s0, space2);
TEXTURE_BINDING(1) Texture2D Albedo : register(t1, space2);
TEXTURE_BINDING(1) SamplerState AlbedoSampler : register(s1, space2);
TEXTURE_BINDING(2) Texture2D Lightmap : register(t2, space2);
TEXTURE_BINDING(2) SamplerState LightmapSampler : register(s2, space2);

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

// Squared distance from the optical axis in units of focal length.
float RadiusSquared(float3 delta, float depth)
{
    return dot(delta, delta) / (depth * depth) - 1;
}

// The texel: a masked surface's holes are cut (the edge smoothed by alpha to coverage where the target has samples); an unmasked one shows a hole's texel black,
// as the original's colour index 0.
float4 Texel(VertexOut i)
{
    // Sample a slightly wider footprint on stone and terrain in the
    // raised view. Keep actors and the pick pass sharp.
    bool scenery = EyeAt.w > 0 && i.Whole < 0.5 && Mode.x == 0 && Mode.z == 0;
    bool leaves = i.Whole > 2.5 && EyeAt.w > 0;
    float4 t;
    if (scenery)
    {
        // Only increase filtering where one screen pixel spans several texels.
        uint width, height;
        Albedo.GetDimensions(width, height);
        float2 pixels = i.Uv * float2(width, height);
        float2 dx = ddx(pixels), dy = ddy(pixels);
        float area = abs(dx.x * dy.y - dx.y * dy.x);
        float bias = 0.375 + 0.3 * smoothstep(1, 6, area);
        t = Albedo.SampleBias(AlbedoSampler, i.Uv, bias);
    }
    else if (leaves && EyeAt.w > 8600)
    {
        // Orbit and zoom move leaves faster near the edge of the view.
        float3 delta = i.World - EyeAt.xyz;
        float depth = dot(delta, ViewAxis.xyz);
        float radius2 = saturate(RadiusSquared(delta, depth));
        float distanceFilter = smoothstep(8600, 20000, EyeAt.w);
        float bias = distanceFilter + 0.5 * log2(1 + 0.5 * distanceFilter * radius2);
        t = Albedo.SampleBias(AlbedoSampler, i.Uv, bias);
    }
    else t = Albedo.Sample(AlbedoSampler, i.Uv);
    if (Mode.x > 0.5)
    {
        if (Mode.w > 0.5)
        {
            clip(t.a - 0.02);
            // At a distance alpha measures how much of a pixel is leaf.
            // Sharpening it back into a hard outline makes twigs flash.
            float width = leaves ? lerp(0.35, 1, smoothstep(6000, 18000, EyeAt.w)) : 0.0001;
            t.a = saturate((t.a - 0.5) / max(fwidth(t.a), width) + 0.5);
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
    float depth = dot(world - EyeAt.xyz, ViewAxis.xyz) - EyeAt.w;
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

bool Dithered(float cover, uint2 xy)
{
    uint a = xy.x ^ xy.y;
    uint rank = 8 * (a & 1) + 4 * (xy.y & 1) + (a & 2) + ((xy.y & 2) >> 1);
    return cover * 16 >= rank + 0.5;
}

// Match TriangleRasterizer.FilterTree. Use the actual world ray so the
// one-pixel pick uses the same opening as the full-size view.
float CutCanopy(VertexOut i, bool picking)
{
    if (i.Whole != 3 || EyeAt.w <= 0) return 1;
    float3 delta = i.World - EyeAt.xyz;
    float depth = dot(delta, ViewAxis.xyz);
    float radius2 = RadiusSquared(delta, depth);
    float edge = (radius2 - 0.12) / 0.34;
    float behind = (depth / EyeAt.w - 0.88) * 5;
    float cover = smoothstep(0, 1, max(edge, behind));
    if (picking && cover < 1) discard;
    // On multisampled leaves the masked pipeline can blend the rim
    // within each pixel instead of dropping entire pixels.
    if (!picking && Mode.w > 0) return cover;
    if (!Dithered(cover, (uint2)i.Clip.xy)) discard;
    return 1;
}

float2 FloorAndRoof(int2 cell, int2 size)
{
    if (any(cell < 0) || any(cell >= size)) return -32768;
    float4 pair = round(RoomColumns.SampleLevel(RoomSampler, (cell + 0.5) / size, 0) * 255);
    return pair.rb + 256 * pair.ga - 32768;
}

// Match StrategicRoom.BesideStep. A second storey with its own
// ceiling cannot fill the foot of the current wall.
bool JoinsStep(float2 adjacent, float y, float ground)
{
    float lower = min(adjacent.x, adjacent.y);
    return lower >= ground - 2560 && lower <= y + 544 && max(adjacent.x, adjacent.y) > ground + 24;
}

bool BesideStep(int2 cell, int2 size, float y, float ground, int span)
{
    return JoinsStep(FloorAndRoof(cell + int2(-span, 0), size), y, ground) ||
        JoinsStep(FloorAndRoof(cell + int2(span, 0), size), y, ground) ||
        JoinsStep(FloorAndRoof(cell + int2(0, -span), size), y, ground) ||
        JoinsStep(FloorAndRoof(cell + int2(0, span), size), y, ground);
}

// Match StrategicRoom.OpenSide. A wall needs air beside it. A tread
// needs the same level resting on the other side of the join.
float2 OpenSide(int2 cell, int2 size, float y, bool wall)
{
    const int2 offsets[4] = { int2(-1, 0), int2(1, 0), int2(0, -1), int2(0, 1) };
    for (int span = 1; span <= 2; span++)
    {
        for (int k = 0; k < 4; k++)
        {
            float2 c = FloorAndRoof(cell + offsets[k] * span, size);
            float ground = min(c.x, c.y), roof = max(c.x, c.y);
            if (ground == -32768) continue;
            if (wall ? y >= ground - 544 && y < roof - 24 && y < ground + 4096 :
                abs(y - ground) <= 1 && roof - ground >= 1050) return c;
        }
    }
    return -32768;
}

// Match StrategicRoom.InterpolateShade. Only shade is shared across a step.
float InterpolateShade(int2 cell, int2 size, float3 p, float ground)
{
    float2 offset = p.xz / RoomEye.w + size / 2 - cell;
    int2 direction = int2(sign(offset));
    float2 x = FloorAndRoof(cell + int2(direction.x, 0), size);
    float2 z = FloorAndRoof(cell + int2(0, direction.y), size);
    float2 corner = FloorAndRoof(cell + direction, size);
    float4 levels = float4(ground, min(x.x, x.y), min(z.x, z.y), min(corner.x, corner.y));
    float4 shade = smoothstep(0, 4096 - 2352, levels + 4096 - p.y);
    float2 rows = lerp(shade.xz, shade.yw, abs(offset.x));
    return lerp(rows.x, rows.y, abs(offset.y));
}

// Match StrategicRoom.TreadShade. Smooth only the shadow where floors overlap.
float3 TreadWeights(float t)
{
    float left = 0.5 - t, right = 0.5 + t;
    return float3(0.5 * left * left, 0.75 - t * t, 0.5 * right * right);
}

float TreadShade(int2 cell, int2 size, float3 p)
{
    float2 offset = p.xz / RoomEye.w + size / 2 - cell;
    float3 across = TreadWeights(offset.x);
    float3 rows;
    [unroll] for (int j = 0; j < 3; j++)
    {
        int2 centre = cell + int2(0, j - 1);
        float2 a = FloorAndRoof(centre - int2(1, 0), size);
        float2 b = FloorAndRoof(centre, size);
        float2 c = FloorAndRoof(centre + int2(1, 0), size);
        float3 levels = float3(min(a.x, a.y), min(b.x, b.y), min(c.x, c.y));
        rows[j] = dot(across, step(levels, p.y + 2560));
    }
    float support = dot(TreadWeights(offset.y), rows);
    return support * support * support;
}

// Match StrategicRoom. Only the room below the ceiling participates in picking.
float CutRoom(VertexOut i, bool picking, bool wall, bool tread, out bool backdrop)
{
    backdrop = false;
    if (RoomEye.w == 0 || i.Whole > 1.5) return 1;
    // The party atlas uses lightmap U to identify a ring already
    // clipped to the floor before it was pulled towards the camera.
    if (Mode.z == 2.5 && i.LightUv.x > 0.5) return 1;
    float3 p = i.World - RoomEye.xyz;
    uint width, height;
    RoomColumns.GetDimensions(width, height);
    int2 size = int2(width, height);
    int2 cell = (int2)floor(p.xz / abs(RoomEye.w) + 0.5) + size / 2;
    float2 column = FloorAndRoof(cell, size);
    // Reversed heights mark a real lower floor beneath this deck.
    bool stacked = column.x > column.y;
    float ground = min(column.x, column.y), roof = max(column.x, column.y);
    bool rim = ground != -32768 && (abs(p.y - roof) <= 24 || (stacked && p.y < ground - 544));
    if (((wall || tread) && rim) || (wall && (ground == -32768 || p.y > roof || p.y > ground + 4096)))
    {
        float2 side = OpenSide(cell, size, p.y, wall);
        if (side.x != -32768)
        {
            ground = min(side.x, side.y);
            roof = max(side.x, side.y);
            backdrop = true;
        }
    }
    if (ground == -32768) discard;
    bool scenery = !picking && i.Whole < 0.5 && RoomEye.w > 0;
    if (roof - ground < 1050)
    {
        if (!scenery || p.y < ground - 64 || p.y >= roof - 24) discard;
        return 1;
    }
    if (p.y < ground - 544)
    {
        if (!scenery || (stacked && !wall) || p.y < ground - 2560) discard;
        if (!BesideStep(cell, size, p.y, ground, 1) && !BesideStep(cell, size, p.y, ground, 3)) discard;
        backdrop = stacked;
    }
    float light = 1;
    if (wall && p.y > ground + 2352 && p.y < roof - 24)
    {
        backdrop = true;
        float top = min(ground + 4096, roof - 24);
        light = 1 - smoothstep(ground + 2352, top, p.y);
        if (light <= 0) discard;
    }
    float angle = atan2(p.z, p.x) * (256.0 / 6.28318530718);
    int lo = (int)floor(angle) & 255;
    int hi = (lo + 1) & 255;
    float left = WallRanges[lo / 4][lo % 4];
    float right = WallRanges[hi / 4][hi % 4];
    float distance = length(p.xz);
    float edge = min(lerp(left, right, frac(angle)), 1.3 * min(left, right)) - distance;
    // Keep the connected structure in shade at doorways. Never extend
    // the pick pass, visible actors or an unsupported fallback slice.
    if (edge < -96)
    {
        if (!scenery || p.y >= roof - 24) discard;
        float reach = lerp(Indirect[lo / 4][lo % 4], Indirect[hi / 4][hi % 4], frac(angle));
        light *= max(smoothstep(-2144, -96, edge), 0.72 * smoothstep(-2048, 2048, reach - distance));
        if (light <= 0) discard;
    }
    float local = min(column.x, column.y);
    // Only indirectly lit surfaces a full storey down yield to the cut wall.
    if ((wall || tread) && edge < -2144 && roof < 0 && ground + 4096 < 0) backdrop = true;
    if (tread && roof < 0 && scenery)
        light *= TreadShade(cell, size, p);
    if (wall && backdrop && local != -32768)
        light = min(light, InterpolateShade(cell, size, p, local));
    if (wall && local != -32768 && (backdrop || edge < -96))
    {
        int2 inner = cell - int2(sign(cell - size / 2));
        float2 levels = FloorAndRoof(inner, size);
        float floorY = min(levels.x, levels.y);
        if (floorY != -32768 && local - floorY > 2560)
            light = min(light, smoothstep(0, 4096 - 2352, floorY + 4096 - p.y));
    }
    if (backdrop) return light;
    if (p.y <= min(ground + 2352, roof - 24)) return light;
    if (picking || abs(p.y - roof) > 24) discard;
    float cover = 0.65 * saturate(1 - edge / 600) * saturate((distance - 700) / 550);
    // Keep the rider clear even as the raised eye crosses the ceiling.
    float3 delta = i.World - EyeAt.xyz;
    float depth = dot(delta, ViewAxis.xyz);
    cover *= smoothstep(0.06, 0.18, RadiusSquared(delta, depth));
    if (scenery && Pick.x != 0)
    {
        // Put the cut edge behind the floor, including the other player's ring.
        backdrop = true;
        cover *= smoothstep(-96, 96, edge);
        if (cover <= 0) discard;
        return cover * smoothstep(1536, 2560, depth);
    }
    if (!Dithered(cover, (uint2)i.Clip.xy)) discard;
    return 1;
}

// Match StrategicRoom.Foreground. Measure angles from the real camera
// even in the one-pixel pick pass.
float Foreground(VertexOut i)
{
    float3 p = i.World - RoomEye.xyz;
    if (RoomEye.w <= 0 || i.Whole > 0.5 || p.y <= -1050) return 1;
    float3 delta = i.World - EyeAt.xyz;
    float lens = smoothstep(1600, 2560, length(delta));
    float2 side = EyeAt.xz - RoomEye.xz;
    float along = dot(p.xz, side);
    float span = 512 * length(side);
    if (along <= -span) return lens;
    float away = smoothstep(0, span, -along);
    float depth = dot(delta, ViewAxis.xyz);
    float radius2 = RadiusSquared(delta, depth);
    float rim = smoothstep(0.035, 0.125, radius2);
    return lens * max(away, max(rim, smoothstep(400, 1050, -p.y)));
}

float4 ShadeWorld(VertexOut i, bool front, float roomLight)
{
    float canopy = CutCanopy(i, false);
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
        // Party projections (2.5) carry coloured markers alongside black shadows.
        float4 patch = Albedo.Sample(AlbedoSampler, i.Uv);
        float fogged = FogAmount(i.World);
        return float4(Mode.z > 2.25 ? patch.rgb : float3(0, 0, 0), patch.a * Mode.y * (1 - fogged));
    }
    float4 t = Texel(i);
    t.a *= canopy;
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
    return float4(pow(max(Edged(Fogged(colour, i.World), i) * roomLight, 0), Output.x), t.a * Mode.y);
}

float4 PSMain(VertexOut i, bool front : SV_IsFrontFace) : SV_Target
{
    bool unused;
    float light = CutRoom(i, false, false, false, unused);
    return ShadeWorld(i, front, light);
}

// Only the indoor strategic pipeline adjusts depth. Give cut wall ends
// close to the lens the lowest priority, as in TriangleRasterizer.
float4 PSRoom(VertexOut i, bool front : SV_IsFrontFace, out float depth : SV_Depth) : SV_Target
{
    float3 normal = cross(ddx(i.World), ddy(i.World));
    bool building = i.Whole < 0.5 && Pick.x != 0;
    bool wall = building && normal.y * normal.y < 0.01 * dot(normal, normal);
    bool tread = building && normal.y * normal.y > 0.99 * dot(normal, normal);
    bool backdrop;
    float light = CutRoom(i, false, wall, tread, backdrop);
    if (building && !backdrop)
    {
        float cover = Foreground(i);
        backdrop = !Dithered(cover, (uint2)i.Clip.xy);
        light *= 0.2 + 0.8 * cover;
    }
    depth = i.Clip.z;
    if (backdrop)
    {
        float z = 1 / i.Clip.w;
        light *= smoothstep(0, 1600, z);
        // Match TriangleRasterizer. A black cut can be a whole room
        // diameter closer than the dimly lit wall behind it.
        float offset = 65536 + 24000 * (1 - sqrt(light));
        depth *= saturate(z / 1600) / (1 + offset * i.Clip.w);
    }
    return ShadeWorld(i, front, light);
}

// The terrain and buildings share the original animated water picture. Keep the sky reflection at grazing angles.
float4 PSWater(VertexOut i) : SV_Target
{
    bool unused;
    CutRoom(i, false, false, false, unused);
    CutFar(i);
    float3 toEye = normalize(EyeAt.xyz - i.World);
    float grazing = pow(1 - saturate(abs(toEye.y)), 3);
    float3 water = Albedo.Sample(AlbedoSampler, i.Uv).rgb * WaterDeep.rgb;
    float3 colour = lerp(water * Fog.z, FogColor.rgb, grazing * 0.6) + Lights(i.World) * 0.25;
    return float4(pow(max(Edged(Fogged(colour, i.World), i), 0), Output.x), lerp(WaterDeep.a, 0.95, grazing));
}

// The pick pass: the code of the nearest surface drawn under the cursor, a masked surface's holes cut as in the picture.
uint PSPick(VertexOut i, bool front : SV_IsFrontFace) : SV_Target
{
    CutCanopy(i, true);
    bool unused;
    CutRoom(i, true, false, false, unused);
    if (Foreground(i) < 1) discard;
    CutBehind(i, front);
    if (Mode.x > 0.5)
    {
        clip(Albedo.Sample(AlbedoSampler, i.Uv).a - 0.5);
    }
    return Pick.x;
}
