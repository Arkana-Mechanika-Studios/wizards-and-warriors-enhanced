using System.Collections.Immutable;
using System.Numerics;

namespace WW.Host.Common;

// new: Only rasterized walls and level treads can close a cut at a bend.
internal enum RoomSurface { Other, Building, Wall, Tread }

// new: A snapshot of the visible storey. Both renderers keep the same floors,
// ceilings and wall distances for drawing and picking, including moving doors.
internal sealed class StrategicRoom
{
    // Keep the original viewing distance while resolving the short treads on a turn.
    public const int Size = 144;
    public const float Spacing = 128;
    public const float Radius = 12000;
    public const int Samples = 256;
    private const float Band = 512;
    private static readonly StrategicColumns Empty = new(0);
    private int _lowest = int.MaxValue;
    private int _highest = int.MinValue;
    private static readonly ImmutableArray<Vector2> Directions = Enumerable.Range(0, Samples)
        .Select(i => new Vector2(MathF.Cos(MathF.Tau * i / Samples), MathF.Sin(MathF.Tau * i / Samples))).ToImmutableArray();

    public Vector3 Eye { get; }
    public float Ceiling { get; }
    public bool HasBuildingFloor { get; private set; } = true;
    public float[] Ranges { get; } = new float[Samples];
    public float[] Indirect { get; } = new float[Samples];
    public StrategicColumns Columns { get; private set; } = Empty;

    public StrategicRoom(Vector3 eye, float ceiling)
    {
        Eye = eye;
        Ceiling = ceiling;
        Array.Fill(Ranges, Radius);
    }

    // A height pair fits in one texel. Zero is disconnected. Reverse
    // the pair where a lower passage must stay hidden at a crossing.
    public static int Ground(uint column) => (int)Math.Min(column & 65535, column >> 16) - 32768;
    private static int Roof(uint column) => (int)Math.Max(column & 65535, column >> 16) - 32768;
    private static bool Stacked(uint column) => (column & 65535) > (column >> 16);

    public static uint MarkStacked(uint column) => BitOperations.RotateLeft(column, 16);

    public uint EncodeColumn(float ground, float roof)
    {
        static uint Encode(float height) => (uint)Math.Clamp((int)MathF.Round(height) + 32768, 1, 65535);
        var column = Encode(ground) | (Encode(roof) << 16);
        var band = WallBand(column);
        _lowest = Math.Min(_lowest, band);
        _highest = Math.Max(_highest, band);
        return column;
    }

    public void SetColumns(StrategicColumns columns) => Columns = columns;

    public void Flat()
    {
        HasBuildingFloor = false;
        Columns = new StrategicColumns(EncodeColumn(-1536, Ceiling));
    }

    private static int Cell(float offset) => (int)MathF.Floor(offset / Spacing + 0.5f) + Size / 2;

    // Only the renderer may see a low ledge. Leave it out of the
    // character's wall rays, ground selection and light visibility.
    private uint Column(Vector2 offset)
    {
        var column = Column(Cell(offset.X), Cell(offset.Y));
        return Roof(column) - Ground(column) < StrategicTreads.Headroom ? 0 : column;
    }

    private uint Column(int x, int z)
    {
        return (uint)x < Size && (uint)z < Size ? Columns[z * Size + x] : 0;
    }

    public float? FloorAt(Vector2 point)
    {
        var column = Column(point - new Vector2(Eye.X, Eye.Z));
        return column == 0 ? null : Eye.Y + Ground(column);
    }

    // Test walls at torso height on each landing. A single level slice cuts
    // across uphill stairs and passes over the tops of downhill walls.
    private static int WallBand(uint column) => (int)MathF.Round((Ground(column) + 1280) / Band);

    public void Wall(ShadowFace face)
    {
        var bounds = face.Bounds;
        var first = Math.Max(_lowest, (int)MathF.Ceiling(bounds.Min.Y / Band));
        var last = Math.Min(_highest, (int)MathF.Floor(bounds.Max.Y / Band));
        for (var band = first; band <= last; band++)
        {
            if (face.Slice(band * Band) is { } wall) Block(wall.A, wall.B, band);
        }
    }

    private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

    private void Block(Vector2 a, Vector2 b, int band)
    {
        var edge = b - a;
        var numerator = Cross(a, edge);
        // Only rays between the endpoints can touch the wall. Count past the
        // last direction when the arc wraps around, then wrap each array index.
        const float scale = Samples / MathF.Tau;
        var start = MathF.Atan2(a.Y, a.X) * scale;
        var end = start + MathF.Atan2(numerator, Vector2.Dot(a, b)) * scale;
        var first = (int)MathF.Floor(Math.Min(start, end));
        var last = (int)MathF.Ceiling(Math.Max(start, end));
        for (var index = first; index <= last; index++)
        {
            var i = index & (Samples - 1);
            var ray = Directions[i];
            var denominator = Cross(ray, edge);
            if (Math.Abs(denominator) < 0.0001f)
            {
                continue;
            }
            var along = Cross(a, ray) / denominator;
            var distance = numerator / denominator;
            if (along is >= -0.0001f and <= 1.0001f && distance > 0 && distance < Ranges[i] &&
                WallBand(Column(ray * distance)) == band)
            {
                Ranges[i] = distance;
            }
        }
    }

    // Let light from either side of a post reach the floor behind it.
    // Limit the spread to a nearby corner, even for rays that miss all walls.
    public void ShadeCorners()
    {
        if (!HasBuildingFloor) return;
        const float reach = 8192;
        const float loss = 160;
        for (var i = 0; i < Samples; i++)
        {
            var best = Math.Min(reach, Ranges[i]);
            for (var step = 1; best + step * loss < reach; step++)
            {
                var left = Ranges[(i - step) & (Samples - 1)];
                var right = Ranges[(i + step) & (Samples - 1)];
                best = Math.Max(best, Math.Min(reach, Math.Max(left, right)) - step * loss);
            }
            Indirect[i] = best;
        }
    }

    // A riser and the wall at its foot can round to the higher cell. Only
    // join the two surfaces if there is open air beside the higher tread.
    private bool BesideStep(int x, int z, float y, int ground)
    {
        // Look past the edge cells on each flight, within one footstep.
        if (ground - y > StrategicTreads.MaxWallDrop) return false;
        return Near(1) || Near(3);

        bool Near(int span) => Joins(Column(x - span, z)) || Joins(Column(x + span, z)) ||
            Joins(Column(x, z - span)) || Joins(Column(x, z + span));

        bool Joins(uint adjacent) => adjacent != 0 && Ground(adjacent) >= ground - StrategicTreads.MaxWallDrop &&
            Ground(adjacent) <= y + StrategicTreads.Step && Roof(adjacent) > ground + 24;
    }

    // At a bend the nearest grid point can lie outside the wall or
    // under the next flight. Look for an open side within two cells.
    private uint OpenSide(int x, int z, float y, bool wall)
    {
        for (var span = 1; span <= 2; span++)
        {
            var side = Column(x - span, z);
            if (Open(side)) return side;
            side = Column(x + span, z);
            if (Open(side)) return side;
            side = Column(x, z - span);
            if (Open(side)) return side;
            side = Column(x, z + span);
            if (Open(side)) return side;
        }
        return 0;

        bool Open(uint c) => c != 0 && (wall
            ? y >= Ground(c) - StrategicTreads.Step && y < Roof(c) - 24 && y < Ground(c) + 4096
            : Math.Abs(y - Ground(c)) <= 1 && Roof(c) - Ground(c) >= StrategicTreads.Headroom);
    }

    // At a cut, the surface may belong to the flight beside this cell.
    // Keep the original column for shading and the borrowed one for coverage.
    private uint BorrowedColumn(int x, int z, float y, uint local, bool wall, bool tread)
    {
        if (!wall && !tread) return 0;
        var rim = local != 0 && (Math.Abs(y - Roof(local)) <= 24 ||
            (Stacked(local) && y < Ground(local) - StrategicTreads.Step));
        if (rim || (wall && (local == 0 || y > Roof(local) || y > Ground(local) + 4096)))
            return OpenSide(x, z, y, wall);
        return 0;
    }

    // Interpolate along oblique walls, but limit the spread at the edge of a doorway.
    private float WallEdge(Vector3 p, float distance, out float indirect)
    {
        var angle = MathF.Atan2(p.Z, p.X) * (Samples / MathF.Tau);
        var lower = (int)MathF.Floor(angle);
        var a = lower & (Samples - 1);
        var b = (lower + 1) & (Samples - 1);
        var range = float.Lerp(Ranges[a], Ranges[b], angle - lower);
        var edge = Math.Min(range, Math.Min(Ranges[a], Ranges[b]) * 1.3f) - distance;
        indirect = edge < -96 ? float.Lerp(Indirect[a], Indirect[b], angle - lower) : 0;
        return edge;
    }

    // Actors and lights belong to a floor only where the view is fully open.
    public bool Hides(Vector3 point) => Coverage(point) < 1;

    // Match CutRoom in world.hlsl. Leave a small margin to keep the wall itself visible.
    public float Coverage(Vector3 point) => Coverage(point, false, out _);

    // Let connected masonry continue into shade around a corner. The
    // normal cut remains authoritative for picks, creatures and lights.
    internal float Coverage(Vector3 point, bool building, out float light) =>
        Coverage(point - Eye, building ? RoomSurface.Building : RoomSurface.Other, out light, out _, out _);

    private float Coverage(Vector3 p, RoomSurface surface, out float light, out bool selectable, out bool backdrop)
    {
        light = 1;
        selectable = false;
        var x = Cell(p.X);
        var z = Cell(p.Z);
        var local = Column(x, z);
        var building = surface != RoomSurface.Other;
        var wall = HasBuildingFloor && surface == RoomSurface.Wall;
        var tread = HasBuildingFloor && surface == RoomSurface.Tread;
        var side = BorrowedColumn(x, z, p.Y, local, wall, tread);
        backdrop = side != 0;
        var column = backdrop ? side : local;
        if (column == 0) return 0;
        var ground = Ground(column);
        var roof = Roof(column);
        if (roof - ground < StrategicTreads.Headroom)
            return building && p.Y >= ground - 64 && p.Y < roof - 24 ? 1 : 0;
        var below = p.Y < ground - StrategicTreads.Step;
        if (below)
        {
            if (!building || !HasBuildingFloor || !BesideStep(x, z, p.Y, ground)) return 0;
            if (Stacked(column))
            {
                if (!wall) return 0;
                backdrop = true;
            }
        }
        // A flight can turn back across the height cut. Keep the actual
        // wall behind the playable scene, never the floor above or below.
        if (wall && p.Y > ground + 2352 && p.Y < roof - 24)
        {
            backdrop = true;
            // End the fade at the real ceiling even in a low corridor.
            var top = Math.Min(ground + 4096, roof - 24);
            light = Smooth((top - p.Y) / (top - ground - 2352));
            if (light <= 0) return 0;
        }
        var distance = new Vector2(p.X, p.Z).Length();
        var edge = WallEdge(p, distance, out var indirect);
        if (edge < -96)
        {
            if (!building || !HasBuildingFloor || p.Y >= roof - 24) return 0;
            light *= Math.Max(Smooth((edge + 2144) / 2048), 0.72f * Smooth((indirect - distance + 2048) / 4096));
            if (light <= 0) return 0;
        }
        // Only a whole storey below the eye may yield to the cut wall.
        // Closer walls still block clicks through the bend.
        if ((wall || tread) && edge < -2144 && roof < 0 && ground + 4096 < 0) backdrop = true;
        if (wall && local != 0 && (backdrop || edge < -96))
            light = Math.Min(light, WallShade(p, x, z, local, backdrop));
        if (tread && roof < 0)
            light *= TreadShade(p, x, z);
        if (backdrop) return 1;
        if (p.Y <= Math.Min(ground + 2352, roof - 24))
        {
            selectable = !below && edge >= -96;
            return 1;
        }
        if (Math.Abs(p.Y - roof) > 24) return 0;
        var cover = 0.65f * Math.Clamp(1 - edge / 600, 0, 1) * Math.Clamp((distance - 700) / 550, 0, 1);
        // Shade the cut edge behind the room. A ceiling pattern over
        // the floor used to break up distant stairs and companion rings.
        if (HasBuildingFloor && building)
        {
            backdrop = true;
            cover *= Smooth((edge + 96) / 192);
        }
        return cover;
    }

    // A wall closing a gap can borrow a column on a higher flight.
    // Keep its depth, but shade the part above the local cut.
    private float WallShade(Vector3 p, int x, int z, uint local, bool backdrop)
    {
        var shade = backdrop ? InterpolateShade(p, x, z, local) : 1;
        // A thin wall can inherit an upper landing. Check the floor
        // one cell towards the room as well.
        var inner = Column(x - Math.Sign(x - Size / 2), z - Math.Sign(z - Size / 2));
        if (inner != 0 && Ground(local) - Ground(inner) > StrategicTreads.MaxWallDrop)
            shade = Math.Min(shade, WallLight(inner, p.Y));
        return shade;
    }

    // Interpolate the shade, never the floor itself. An interpolated
    // floor could give the player a path between unrelated storeys.
    private float InterpolateShade(Vector3 p, int x, int z, uint column)
    {
        var dx = p.X / Spacing + Size / 2 - x;
        var dz = p.Z / Spacing + Size / 2 - z;
        var nextX = dx < 0 ? x - 1 : x + 1;
        var nextZ = dz < 0 ? z - 1 : z + 1;
        var a = float.Lerp(WallLight(column, p.Y), WallLight(Column(nextX, z), p.Y), Math.Abs(dx));
        var b = float.Lerp(WallLight(Column(x, nextZ), p.Y), WallLight(Column(nextX, nextZ), p.Y), Math.Abs(dx));
        return float.Lerp(a, b, Math.Abs(dz));
    }

    // At a diagonal overlap the edge of a lower flight used to kink at
    // every cell. Quadratic weights keep its shade and slope continuous.
    private float TreadShade(Vector3 p, int x, int z)
    {
        var across = Weights(p.X / Spacing + Size / 2 - x);
        var along = Weights(p.Z / Spacing + Size / 2 - z);
        var support = Vector3.Dot(along, new Vector3(Row(z - 1), Row(z), Row(z + 1)));
        // Keep a little light at the join even where the two flights
        // share the cell equally. A hard threshold left a black seam.
        return support * support * support;

        float Row(int row) => Vector3.Dot(across, new Vector3(At(x - 1, row), At(x, row), At(x + 1, row)));
        float At(int i, int j) => Ground(Column(i, j)) > p.Y + StrategicTreads.MaxWallDrop ? 0 : 1;

        static Vector3 Weights(float t)
        {
            var left = 0.5f - t;
            var right = 0.5f + t;
            return new Vector3(0.5f * left * left, 0.75f - t * t, 0.5f * right * right);
        }
    }

    private static float WallLight(uint cell, float y) => cell == 0 ? 0 : Smooth((Ground(cell) + 4096 - y) / (4096 - 2352));

    private static float Smooth(float value)
    {
        var t = Math.Clamp(value, 0, 1);
        return t * t * (3 - 2 * t);
    }

    // Keep an opening around the member on the camera side of the room.
    // An upper flight close to the lens can cover the entire view.
    public float Foreground(Vector3 camera, Vector3 point, float radiusSquared)
    {
        var p = point - Eye;
        if (!HasBuildingFloor || p.Y <= -1050) return 1;
        var side = camera - Eye;
        // A high landing across the room is still a valid destination.
        var lens = Smooth((Vector3.Distance(camera, point) - 1600) / 960);
        // Fade across the plane through the member. A binary side
        // test flips an entire wall at once during a slow turn.
        var along = p.X * side.X + p.Z * side.Z;
        var span = 512 * MathF.Sqrt(side.X * side.X + side.Z * side.Z);
        if (along <= -span) return lens;
        var away = along >= 0 ? 0 : Smooth(-along / span);
        var rim = Smooth((radiusSquared - 0.035f) / 0.09f);
        return lens * Math.Max(away, Math.Max(rim, Smooth((-p.Y - 400) / 650)));
    }

    public float Pixel(in ViewTransform view, int x, int y, float depth, RoomSurface surface,
        out float light, out bool selectable, out bool backdrop)
    {
        var dx = (x + 0.5f - view.CenterX) / view.FocalLength;
        var dy = (view.CenterY - y - 0.5f) / view.FocalLength;
        var r = view.Axes;
        var ray = new Vector3(dx * r.M11 + dy * r.M12 + r.M13,
            dx * r.M21 + dy * r.M22 + r.M23, dx * r.M31 + dy * r.M32 + r.M33);
        var camera = new Vector3(view.Eye.X, view.Eye.Y, view.Eye.Z);
        var point = camera + ray * depth;
        var cover = Coverage(point - Eye, surface, out light, out selectable, out backdrop);
        var radiusSquared = dx * dx + dy * dy;
        // A ceiling near the raised eye can project right across the rider.
        if (cover is > 0 and < 1)
        {
            cover *= Smooth((radiusSquared - 0.06f) / 0.12f);
            if (backdrop && cover > 0)
            {
                light *= cover * Smooth((depth - 1536) / 1024);
                cover = 1;
            }
        }
        else if (surface != RoomSurface.Other && cover == 1 && !backdrop)
        {
            var front = Foreground(camera, point, radiusSquared);
            selectable &= front == 1;
            backdrop = Dither(x, y, front) == 0;
            light *= 0.2f + 0.8f * front;
        }
        if (backdrop) light *= Smooth(depth / 1600);
        return Dither(x, y, cover);
    }

    public static float Dither(int x, int y, float cover)
    {
        var bits = x ^ y;
        var rank = 8 * (bits & 1) + 4 * (y & 1) + (bits & 2) + ((y & 2) >> 1);
        return cover * 16 >= rank + 0.5f ? cover : 0;
    }
}
