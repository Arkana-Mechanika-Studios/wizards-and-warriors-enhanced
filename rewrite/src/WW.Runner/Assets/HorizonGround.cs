using WW.Content.ExeTables;
using WW.Content.Terrain;
using WW.Core;
using WW.Core.Composition;
using WW.Core.Physics;
using WW.HostApi;

namespace WW.Runner.Assets;

/// <summary>
/// The ground the original sets its horizon by: the point 16,384 units ahead of the camera along its heading, at the height of the ground (or of the still water)
/// there. Projected, it gives the row the horizon trees and the sky band hang from. Read-only, for a host's sky.
/// </summary>
// orig: D6GetHorizon_ (d6spoke.c); the point's height from the water, else the ground (forced); the host projects the point with its own view
// orig: Terrain_IsWaterTile_, Terrain_AdjustBase_ (terrain.c)
public sealed class HorizonGround
{
    /// <summary>How far ahead the horizon's point lies (D6GetHorizon_'s 16384.0).</summary>
    public const float Ahead = 16384f;

    private const int TileShift = 10;
    private readonly TerrainTiles _tiles;
    private readonly TerrainWater _water;

    private HorizonGround(TerrainTiles tiles, TerrainWater water) => (_tiles, _water) = (tiles, water);

    /// <summary>The ground of world segment <paramref name="spoke"/> (<c>SPOKEnn.TMR</c> and the game's wave tables), or null without the map or the program.</summary>
    public static HorizonGround? Load(IGameFiles files, int spoke)
    {
        var path = $"SPOKE{spoke:00}.TMR";
        const string program = "deep6.exe";
        if (!files.Exists(path) || !files.Exists(program))
        {
            return null;
        }
        var map = TerrainMapReader.Parse(files.Read(path));
        var waves = WaterTableReader.Read(ExeImage.Open(files.Read(program)));
        return new HorizonGround(TerrainCollisionBuilder.Tiles(map), TerrainCollisionBuilder.Water(map, waves, TrigTables.Game));
    }

    /// <summary>
    /// The horizon's point for an eye at <paramref name="eye"/> facing <paramref name="heading"/> (1,024ths of a turn): x and z 16,384 ahead, y the ground's height
    /// (or the water's) at that place kept on the map.
    /// </summary>
    // orig: D6GetHorizon_ (d6spoke.c)
    // C: x = sin * 16384 + eye x, z = cos * 16384 + eye z (the game's tables); the place whose height is read is kept within 0 and the map's width times 1,024 less 1,
    // x and z alike by the width; the projected point keeps the x and z not kept on the map
    public SceneVec3 Point(SceneVec3 eye, int heading)
    {
        var angle = heading & (TrigTables.Steps - 1);
        var x = (float)((TrigTables.Game.Sine(angle) * (double)Ahead) + eye.X);
        var z = (float)((TrigTables.Game.Cosine(angle) * (double)Ahead) + eye.Z);
        var at = new Vec3(OnMap(x), 0f, OnMap(z));
        if (!TerrainWaterTile.Test(_water, at, out var height))
        {
            _ = _tiles.AdjustBase(ref at, force: true);
            height = at.Y;
        }
        return new SceneVec3(x, height, z);
    }

    /// <summary>
    /// DEVIATION (Sky 2, play test 9): the horizon's point as <see cref="Point"/> finds it, but at the mean height of the ground
    /// <see cref="Ahead"/> all round the eye (<see cref="Around"/> places, every direction alike). The original takes the ground straight ahead each frame, so
    /// the band and the trees jumped up and down as the view turned over the hills (the original's captures jump the same, to the row); this height does not
    /// change while the view turns and changes little as the eye moves.
    /// </summary>
    // orig: D6GetHorizon_ (d6spoke.c); its point straight ahead (ours: the height all round)
    public SceneVec3 Steady(SceneVec3 eye, int heading)
    {
        var sum = 0f;
        for (var i = 0; i < Around; i++)
        {
            sum += Point(eye, i * (TrigTables.Steps / Around)).Y;
        }
        return Point(eye, heading) with { Y = sum / Around };
    }

    /// <summary>The places all round the eye whose heights <see cref="Steady"/> averages: one every sixteenth of a turn's 1,024 steps.</summary>
    public const int Around = 64;

    /// <summary>
    /// The wall flags of the tile at a place (tile byte +26: bits 0 to 3 its flagged halves, 4 to 7 its side walls), 0 off the map. A host's <c>--place</c> warns
    /// with it: a party set down on a flagged half stands inside a forest's (or a castle's) walls, which are drawn from outside only, so the view sees through
    /// them and the canopies about the eye's height show as thin dark slivers in the air.
    /// </summary>
    // new: a viewing aid for a host; the flags RenderTile_ builds the walls and the canopy from (TerrainMesh.AddWalls)
    public int WallsAt(float x, float z)
    {
        var (column, row) = ((int)MathF.Floor(x) >> TileShift, (int)MathF.Floor(z) >> TileShift);
        return column < 0 || row < 0 || column >= _tiles.Width || row >= _tiles.Height ? 0 : _tiles.WallFlags[(row * _tiles.Width) + column];
    }

    // C: below 0 it is 0; at or past the width times 1,024 it is that less 1
    private float OnMap(float v) => v < 0f ? 0f : v >= _tiles.Width << TileShift ? (_tiles.Width << TileShift) - 1 : v;
}
