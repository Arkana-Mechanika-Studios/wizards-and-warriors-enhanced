using System.Numerics;

namespace WW.Content.Bsp;

/// <summary>Decodes the lump table and the fixed-size records of a level BSP. All offsets and sizes of the format live here.</summary>
// orig: CopyLump_ (bspfile.c) and LoadBSPFile_ (bspfile.c)
internal static class BspLevelReader
{
    private const int ExpectedVersion = 28;
    private const int LumpCount = 15;

    // Lump numbers (Quake order).
    private const int Entities = 0, Planes = 1, Vertices = 3, Visibility = 4, Nodes = 5, TexInfo = 6, Faces = 7, Lighting = 8,
        ClipNodes = 9, Leafs = 10, MarkSurfaces = 11, Edges = 12, SurfEdges = 13, Models = 14;

    // Record sizes in bytes.
    private const int PlaneSize = 20, VertexSize = 12, NodeSize = 24, TexInfoSize = 52, FaceSize = 20, ClipNodeSize = 8,
        LeafSize = 28, MarkSurfaceSize = 2, EdgeSize = 4, SurfEdgeSize = 4, ModelSize = 68, LightingSize = 2;

    /// <summary>Reads every lump of <paramref name="file"/>.</summary>
    public static BspLevel Read(ReadOnlyMemory<byte> file)
    {
        var header = new ByteReader(file, "BSP header");
        var version = header.ReadInt32();
        if (version != ExpectedVersion)
        {
            throw header.Fail($"version {version}, expected {ExpectedVersion}");
        }
        var lumps = new ReadOnlyMemory<byte>[LumpCount];
        for (var i = 0; i < LumpCount; i++)
        {
            var offset = header.ReadInt32();
            var length = header.ReadInt32();
            if (offset < 0 || length < 0 || (long)offset + length > file.Length)
            {
                throw header.Fail($"lump {i} (offset {offset}, length {length}) lies outside the {file.Length}-byte file");
            }
            lumps[i] = file.Slice(offset, length);
        }

        var entityText = ReadEntityText(lumps[Entities]);
        var (entities, lights, doors) = BspEntityParser.Parse(entityText);
        return new BspLevel(
            version, entityText, entities, lights, doors,
            ReadLump(lumps, Planes, PlaneSize, ReadPlane),
            ReadLump(lumps, Vertices, VertexSize, ReadVector3),
            lumps[Visibility].ToArray(),
            ReadLump(lumps, Nodes, NodeSize, ReadNode),
            ReadLump(lumps, TexInfo, TexInfoSize, ReadTexInfo),
            ReadLump(lumps, Faces, FaceSize, ReadFace),
            ReadLump(lumps, Lighting, LightingSize, r => r.ReadUInt16()),
            ReadLump(lumps, ClipNodes, ClipNodeSize, ReadClipNode),
            ReadLump(lumps, Leafs, LeafSize, ReadLeaf),
            ReadLump(lumps, MarkSurfaces, MarkSurfaceSize, r => r.ReadUInt16()),
            ReadLump(lumps, Edges, EdgeSize, r => new BspEdge(r.ReadUInt16(), r.ReadUInt16())),
            ReadLump(lumps, SurfEdges, SurfEdgeSize, r => r.ReadInt32()),
            ReadLump(lumps, Models, ModelSize, ReadModel));
    }

    /// <summary>The entity lump is ASCII text ending in a NUL byte; the NUL is not part of the text.</summary>
    private static string ReadEntityText(ReadOnlyMemory<byte> lump)
    {
        var span = lump.Span;
        var end = span.IndexOf((byte)0);
        return System.Text.Encoding.ASCII.GetString(end < 0 ? span : span[..end]);
    }

    /// <summary>Reads all records of one lump; the length must be a whole number of records.</summary>
    private static T[] ReadLump<T>(ReadOnlyMemory<byte>[] lumps, int lump, int recordSize, Func<ByteReader, T> read)
    {
        var data = lumps[lump];
        if (data.Length % recordSize != 0)
        {
            throw new ContentFormatException($"BSP: lump {lump} has {data.Length} bytes, not a multiple of {recordSize}");
        }
        var reader = new ByteReader(data, $"BSP lump {lump}");
        var items = new T[data.Length / recordSize];
        for (var i = 0; i < items.Length; i++)
        {
            items[i] = read(reader);
        }
        return items;
    }

    private static Vector3 ReadVector3(ByteReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

    private static BspBox16 ReadBox16(ByteReader r)
    {
        // The file stores mins[3] then maxs[3].
        var minX = r.ReadInt16();
        var minY = r.ReadInt16();
        var minZ = r.ReadInt16();
        return new BspBox16(minX, minY, minZ, r.ReadInt16(), r.ReadInt16(), r.ReadInt16());
    }

    private static BspPlane ReadPlane(ByteReader r) => new(ReadVector3(r), r.ReadSingle(), r.ReadInt32());

    private static BspNode ReadNode(ByteReader r) =>
        new(r.ReadInt32(), r.ReadInt16(), r.ReadInt16(), ReadBox16(r), r.ReadUInt16(), r.ReadUInt16());

    private static BspClipNode ReadClipNode(ByteReader r) => new(r.ReadInt32(), r.ReadInt16(), r.ReadInt16());

    private static BspTexInfo ReadTexInfo(ByteReader r)
    {
        var s = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        var t = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        return new BspTexInfo(s, t, ReadVector3(r), r.ReadInt32(), r.ReadInt32());
    }

    private static BspFace ReadFace(ByteReader r) =>
        new(r.ReadInt16(), r.ReadInt16(), r.ReadInt32(), r.ReadInt16(), r.ReadInt16(), r.ReadBytes(4), r.ReadInt32());

    private static BspLeaf ReadLeaf(ByteReader r) =>
        new((BspContents)r.ReadInt32(), r.ReadInt32(), ReadBox16(r), r.ReadUInt16(), r.ReadUInt16(),
            r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());

    private static BspModel ReadModel(ByteReader r) =>
        new(ReadVector3(r), ReadVector3(r), ReadVector3(r),
            new[] { r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32() },
            r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
}
