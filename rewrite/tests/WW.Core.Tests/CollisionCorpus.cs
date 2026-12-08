using WW.Core;

namespace WW.Core.Tests;

/// <summary>What the original returned for a segment, under one control word.</summary>
internal readonly record struct SegmentResult(bool Stopped, bool Hit, int Plane, int PieceCount, uint[] End, uint PiecesChecksum, uint[] PieceFloats, int[] PiecePlanes, uint Distance, bool DistanceHit);

/// <summary>A segment the original ran: 0 = the game's word (0x127F), 1 = 64-bit, 2 = 24-bit.</summary>
internal sealed record SegmentCase(bool Real, int Bsp, int Model, uint[] A, uint[] B, SegmentResult[] Words);

/// <summary>A split the original ran, per word. Source 0: a plane of a level; 2: a synthetic plane, with a side that straddles the 0.001 limits.</summary>
internal sealed record SplitCase(int Source, uint[] P1, uint[] P2, uint[] Plane, int[] Result, uint[][] Mid);

/// <summary>A point test the original ran, per word: ValidBSPPoint_ and collide_BSPvalidpoint_.</summary>
internal sealed record PointCase(bool Real, int Bsp, int Model, int Hull, uint[] P, bool[] Valid, short[] Contents, bool[] ValidInHull, short[] ContentsInHull);

/// <summary>A BSP file the corpus used, identified by its contents.</summary>
internal sealed record BspRecord(int Index, int Planes, int Nodes, int Models, uint Hash);

/// <summary>Reads the file <c>d6plat/colloracle.c</c> writes (the format is in its writers).</summary>
internal sealed class CollisionCorpus
{
    public List<BspRecord> Bsps { get; } = [];
    public List<SegmentCase> Segments { get; } = [];
    public List<SplitCase> Splits { get; } = [];
    public List<(uint[] P, uint[] Plane, bool InFront)> Classifies { get; } = [];
    public List<PointCase> Points { get; } = [];
    public List<(uint Before, int Range, int Result, uint After)> Randoms { get; } = [];

    /// <summary>The two factors of BuildTrigTables_'s angle, then its 1024 sines and 1024 cosines, as the game holds them.</summary>
    public (double First, double Second, uint[] Sines, uint[] Cosines)? Trig { get; private set; }

    public static CollisionCorpus Read(string path)
    {
        var corpus = new CollisionCorpus();
        using var r = new BinaryReader(new BufferedStream(File.OpenRead(path), 1 << 20));
        Assert.Equal("WWCO"u8.ToArray(), r.ReadBytes(4));
        Assert.Equal(1u, r.ReadUInt32());
        var end = r.BaseStream.Length;
        while (r.BaseStream.Position < end)
        {
            var kind = r.ReadByte();
            // a run stopped from outside can end in the middle of a record: what is before it counts
            if (!corpus.ReadRecord(kind, r, end))
            {
                break;
            }
        }
        return corpus;
    }

    private static uint[] Floats(BinaryReader r, int n)
    {
        var values = new uint[n];
        for (var i = 0; i < n; i++)
        {
            values[i] = r.ReadUInt32();
        }
        return values;
    }

    private bool ReadRecord(byte kind, BinaryReader r, long end)
    {
        try
        {
            switch (kind)
            {
                case 1: Bsps.Add(new BspRecord(r.ReadByte(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadUInt32())); break;
                case 2: Segments.Add(ReadSegment(r)); break;
                case 3: Splits.Add(ReadSplit(r)); break;
                case 4: Classifies.Add((Floats(r, 3), Floats(r, 4), r.ReadByte() != 0)); break;
                case 5: Points.Add(ReadPoint(r)); break;
                case 6: Randoms.Add((r.ReadUInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadUInt32())); break;
                case 7: Trig = (r.ReadDouble(), r.ReadDouble(), Floats(r, 1024), Floats(r, 1024)); break;
                default: throw new InvalidDataException($"unknown record {kind} at {r.BaseStream.Position} of {end}");
            }
            return true;
        }
        catch (EndOfStreamException)
        {
            return false;
        }
    }

    private static SegmentCase ReadSegment(BinaryReader r)
    {
        var real = r.ReadByte() == 1;
        var bsp = r.ReadByte();
        var model = r.ReadUInt16();
        var a = Floats(r, 3);
        var b = Floats(r, 3);
        var words = new SegmentResult[3];
        for (var w = 0; w < 3; w++)
        {
            var stopped = r.ReadByte() != 0;
            var hit = r.ReadByte() != 0;
            var plane = r.ReadInt32();
            var pieces = (int)r.ReadUInt16();
            var endPoint = Floats(r, 3);
            var stored = Math.Min(pieces, 1024);
            uint checksum = 0;
            var floats = Array.Empty<uint>();
            var planes = Array.Empty<int>();
            if (w == 0)
            {
                floats = Floats(r, stored * 6);
                planes = new int[stored * 2];
                for (var i = 0; i < planes.Length; i++)
                {
                    planes[i] = r.ReadInt32();
                }
            }
            else
            {
                checksum = r.ReadUInt32();
            }
            var distance = r.ReadUInt32();
            var distanceHit = r.ReadByte() != 0;
            words[w] = new SegmentResult(stopped, hit, plane, pieces, endPoint, checksum, floats, planes, distance, distanceHit);
        }
        return new SegmentCase(real, bsp, model, a, b, words);
    }

    private static SplitCase ReadSplit(BinaryReader r)
    {
        int source = r.ReadByte();
        var p1 = Floats(r, 3);
        var p2 = Floats(r, 3);
        var plane = Floats(r, 4);
        var result = new int[3];
        var mid = new uint[3][];
        for (var w = 0; w < 3; w++)
        {
            result[w] = r.ReadByte();
            mid[w] = Floats(r, 3);
        }
        return new SplitCase(source, p1, p2, plane, result, mid);
    }

    private static PointCase ReadPoint(BinaryReader r)
    {
        var real = r.ReadByte() == 1;
        var bsp = r.ReadByte();
        var model = r.ReadUInt16();
        var hull = r.ReadByte();
        var p = Floats(r, 3);
        var valid = new bool[3];
        var contents = new short[3];
        var validInHull = new bool[3];
        var contentsInHull = new short[3];
        for (var w = 0; w < 3; w++)
        {
            valid[w] = r.ReadByte() != 0;
            contents[w] = r.ReadInt16();
            validInHull[w] = r.ReadByte() != 0;
            contentsInHull[w] = r.ReadInt16();
        }
        return new PointCase(real, bsp, model, hull, p, valid, contents, validInHull, contentsInHull);
    }

    public static Vec3 Point(uint[] bits, int at = 0) =>
        new(BitConverter.UInt32BitsToSingle(bits[at]), BitConverter.UInt32BitsToSingle(bits[at + 1]), BitConverter.UInt32BitsToSingle(bits[at + 2]));

    public static uint[] Bits(Vec3 v) => [BitConverter.SingleToUInt32Bits(v.X), BitConverter.SingleToUInt32Bits(v.Y), BitConverter.SingleToUInt32Bits(v.Z)];
}
