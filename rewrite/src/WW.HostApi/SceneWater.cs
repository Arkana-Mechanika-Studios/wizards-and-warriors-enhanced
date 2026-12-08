namespace WW.HostApi;

/// <summary>How one kind of outdoor water lies and waves; a host draws its surface as the rules see it.</summary>
/// <param name="Rest">The surface's height at rest, in world units.</param>
/// <param name="Amplitude">What the sum of a sine and a cosine is multiplied by where a corner waves.</param>
/// <param name="SpeedX">How fast the wave's phase runs along x, in steps of a 1,024-step turn per unit of <see cref="SceneAtmosphere.WavePhase"/>.</param>
/// <param name="SpeedZ">How fast it runs along z.</param>
// new: replaces what Terrain_IsUnderwater_ reads of _gWaterTables for a host that draws the water (the original's software path draws it in its terrain spans)
public readonly record struct SceneWave(float Rest, float Amplitude, float SpeedX, float SpeedZ);

/// <summary>One tile of the outdoor map, as its water is drawn.</summary>
/// <param name="Wave">Which <see cref="SceneWave"/> the tile's water follows; 0 is a dry tile.</param>
/// <param name="CornerWaves">The tile's first corner (its smallest x and z) waves: only where the four tiles meeting there all hold water.</param>
// new: decoded from the map's water byte as Terrain_IsUnderwater_ reads it (the kinds past the sixth share the first table; a corner waves only between four wet tiles)
public readonly record struct SceneWaterTile(byte Wave, bool CornerWaves);

/// <summary>
/// The outdoor map's water, static for a level: tile (x, z) spans x*1024 to (x+1)*1024 and z*1024 to (z+1)*1024. A corner's height is its wave's rest, plus, where it
/// waves, <c>Amplitude * (sin(a) + cos(b))</c> with a = x/16 + phase*SpeedX and b = z/16 + phase*SpeedZ in steps of a 1,024-step turn. The arrays are owned by the runner.
/// </summary>
/// <param name="width">Tiles along x.</param>
/// <param name="height">Tiles along z.</param>
/// <param name="tiles">First of width x height tiles, row by row (z rows of x tiles).</param>
/// <param name="waves">First of <paramref name="waveCount"/> kinds of water.</param>
/// <param name="waveCount">Number of kinds of water.</param>
// new: replaces the water half of the original's terrain drawing (Terrain_Draw_), as data for a host
public readonly unsafe struct SceneWater(int width, int height, SceneWaterTile* tiles, SceneWave* waves, int waveCount)
{
    /// <summary>Tiles along x; 0 where the level has no outdoor map.</summary>
    public int Width { get; } = width;

    /// <summary>Tiles along z.</summary>
    public int Height { get; } = height;

    /// <summary>First tile.</summary>
    public SceneWaterTile* Tiles { get; } = tiles;

    /// <summary>First kind of water.</summary>
    public SceneWave* Waves { get; } = waves;

    /// <summary>Number of kinds of water.</summary>
    public int WaveCount { get; } = waveCount;

    /// <summary>The tiles as a span (the level's life).</summary>
    public ReadOnlySpan<SceneWaterTile> TileSpan => Tiles == null ? default : new ReadOnlySpan<SceneWaterTile>(Tiles, Width * Height);

    /// <summary>The kinds of water as a span.</summary>
    public ReadOnlySpan<SceneWave> WaveSpan => Waves == null ? default : new ReadOnlySpan<SceneWave>(Waves, WaveCount);
}
