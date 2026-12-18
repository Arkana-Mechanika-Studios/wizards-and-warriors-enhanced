using System.Numerics;

namespace WW.Host.Sdl.Gpu;

/// <summary>The vertex shader's per-pass constants (world.hlsl, cbuffer Pass).</summary>
/// <param name="ViewProjection">World to clip space (row vectors).</param>
/// <param name="Eye">The eye; w the water's wave phase.</param>
/// <param name="Right">The camera's right in world space.</param>
/// <param name="Up">The camera's up in world space.</param>
// new: no original counterpart
internal readonly record struct PassUniforms(Matrix4x4 ViewProjection, Vector4 Eye, Vector4 Right, Vector4 Up);

/// <summary>The vertex shader's per-draw constants (world.hlsl, cbuffer Placement).</summary>
/// <param name="Row0">world.x = dot(Row0, (p, 1)).</param>
/// <param name="Row1">world.y.</param>
/// <param name="Row2">world.z.</param>
/// <param name="Shade">x the brightness, y how the part turns to the eye (<see cref="Facing"/>), z 1 for an object's part drawn whole (not cut at the far distance).</param>
// new: no original counterpart
internal readonly record struct PlacementUniforms(Vector4 Row0, Vector4 Row1, Vector4 Row2, Vector4 Shade);

/// <summary>The fragment shader's per-draw constants (world.hlsl, cbuffer Surface).</summary>
/// <param name="Mode">x masked, y alpha, z unlit, w alpha to coverage.</param>
/// <param name="Pick">The pick code plus one (0 is nothing).</param>
// new: no original counterpart
internal readonly record struct SurfaceUniforms(Vector4 Mode, uint Pick)
{
    // the cbuffer's uint4: three words of padding after the code
    private readonly uint _pad0;
    private readonly uint _pad1;
    private readonly uint _pad2;
}

/// <summary>The sky's constants (sky.hlsl, cbuffer Sky).</summary>
/// <param name="Forward">The camera's forward.</param>
/// <param name="Right">Its right times the half view's width tangent.</param>
/// <param name="Up">Its up times the half view's height tangent.</param>
/// <param name="Zenith">The colour straight up; w 1 / the picture's gamma.</param>
/// <param name="Horizon">The colour at and below the horizon; w how much of it is mixed into the band.</param>
/// <param name="Band">The band's bottom and top as sines of the elevation, the day's light, 1 to show the band.</param>
/// <param name="BandShift">What the band's colours move by (the game's sky colour less the day's blue).</param>
/// <param name="BandDim">How far the band is mixed toward the sky's colour (rgb), 1 when it is (w).</param>
/// <param name="SkyColour">The game's sky colour.</param>
/// <param name="Sun">The sun's place and half size in tangents, 1 when drawn (<see cref="SkyPass.Place"/>).</param>
/// <param name="Moon">The moon's, the same way.</param>
/// <param name="Rows">The horizon and the star clip for the bodies' fade (<see cref="SkyPass.Rows"/>).</param>
/// <param name="Trees">The horizon trees' place in the picture (zero: none drawn).</param>
/// <param name="TreeLook">The trees' fade: rgb the fade colour, w its percent.</param>
/// <param name="Stars">x 1 when the stars are drawn, y the twinkle's frame.</param>
/// <param name="StarTop">The brightest star's colour (StarField.Brightest).</param>
// new: no original counterpart
internal readonly record struct SkyUniforms(Vector4 Forward, Vector4 Right, Vector4 Up, Vector4 Zenith, Vector4 Horizon, Vector4 Band, Vector4 BandShift, Vector4 BandDim, Vector4 SkyColour,
    Vector4 Sun, Vector4 Moon, Vector4 Rows, Vector4 Trees, Vector4 TreeLook, Vector4 Stars, Vector4 StarTop);

/// <summary>The fragment shader's per-frame constants (world.hlsl, cbuffer Frame): fog, day light, the water's colour and the dynamic lights.</summary>
// new: no original counterpart
internal unsafe struct FrameUniforms
{
    /// <summary>rgb the fog's colour, a how much at most.</summary>
    public Vector4 FogColour;

    /// <summary>x fog start, y fog end, z day light, w the number of lights.</summary>
    public Vector4 Fog;

    /// <summary>The eye.</summary>
    public Vector4 Eye;

    /// <summary>The water's own colour and opacity.</summary>
    public Vector4 WaterDeep;

    /// <summary>x 1 / the picture's gamma.</summary>
    public Vector4 Output;

    /// <summary>xyz the camera's forward (the fog's depth is along it), w the far distance from the eye, all round (0: none).</summary>
    public Vector4 ViewAxis;

    /// <summary>Each light's place and reach, four floats a light.</summary>
    public fixed float LightPlace[LightSources.Most * 4];

    /// <summary>Each light's colour, four floats a light.</summary>
    public fixed float LightColour[LightSources.Most * 4];

    /// <summary>Each fog table's colour (rgb) and percent / 255 (a), four floats a table (FogTables).</summary>
    public fixed float FogTable[PixelFog.Tables * 4];

    /// <summary>The fog table being built: rgb and a what it is built with.</summary>
    public Vector4 FogBuild;

    /// <summary>x the table being built (-1: none), y how many of its 5-6-5 colours (from 0) are built.</summary>
    public Vector4 FogBuilt;

    /// <summary>rgb the colour the world fades into at its far edge (the backdrop's fill below the horizon), w where the fade starts (the game's far plane).</summary>
    public Vector4 Edge;

    /// <summary>The observer's eye and grid spacing. Zero spacing disables the cutaway.</summary>
    public Vector4 RoomEye;

    /// <summary>First wall distance around the observer, starting at positive X.</summary>
    public fixed float Ranges[StrategicRoom.Samples];

    /// <summary>Range of indirect light around corners, used only to shade connected scenery.</summary>
    public fixed float Indirect[StrategicRoom.Samples];

    public void SetRoom(StrategicRoom? room)
    {
        if (room is not null)
        {
            // Negative spacing marks a fallback slice without a connected floor.
            RoomEye = new Vector4(room.Eye, room.HasBuildingFloor ? StrategicRoom.Spacing : -StrategicRoom.Spacing);
            fixed (float* ranges = Ranges)
            fixed (float* indirect = Indirect)
            {
                room.Ranges.CopyTo(new Span<float>(ranges, StrategicRoom.Samples));
                room.Indirect.CopyTo(new Span<float>(indirect, StrategicRoom.Samples));
            }
        }
    }
}
