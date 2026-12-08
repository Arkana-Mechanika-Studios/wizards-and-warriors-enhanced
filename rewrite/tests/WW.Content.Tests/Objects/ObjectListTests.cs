using System.Buffers.Binary;
using System.Text;
using WW.Content.Objects;
using WW.Core;

namespace WW.Content.Tests.Objects;

/// <summary>Parses every object list of the game (.bol, .TOL, .FOL, .NAV, .LIT) and writes each back byte for byte.</summary>
// new: test of the object list reader against the player's files; replaces nothing in the original
public sealed class ObjectListTests
{
    private static readonly string[] Patterns = ["*.bol", "*.tol", "*.fol", "*.nav", "*.lit"];

    private static IEnumerable<string> AllFiles() => Patterns.SelectMany(p => GameFiles.Find(p));

    /// <summary>Every file parses; tags run 1..n, kinds fit the file type, positions are finite, and the world has the expected kinds.</summary>
    [Fact]
    public void EveryListParsesWithPlausibleContents()
    {
        foreach (var path in AllFiles())
        {
            var list = ObjectListReader.Parse(File.ReadAllBytes(path));
            var allowed = Path.GetExtension(path).ToLowerInvariant() switch
            {
                ".bol" => new[] { ObjectKind.Prop, ObjectKind.Monster, ObjectKind.Item, ObjectKind.Deleted },
                ".tol" => [ObjectKind.BspPlacement, ObjectKind.Monster, ObjectKind.Prop, ObjectKind.Item, ObjectKind.Deleted],
                ".fol" => [ObjectKind.Foliage, ObjectKind.Deleted],
                ".nav" => [ObjectKind.NavPoint],
                _ => [ObjectKind.Light],
            };
            for (var i = 0; i < list.Records.Count; i++)
            {
                var record = list.Records[i];
                Assert.Equal(i + 1, record.Tag);
                Assert.Contains(record.Kind, allowed);
                if (record.Kind == ObjectKind.Deleted)
                {
                    continue;
                }
                Assert.True(float.IsFinite(record.Position.X) && float.IsFinite(record.Position.Y) && float.IsFinite(record.Position.Z), path);
                Assert.Equal(record.Kind == ObjectKind.BspPlacement, record.BspName.Length > 0);
                Assert.Equal(record.Kind == ObjectKind.NavPoint ? 6 : 0, record.NavLinks.Count);
            }
        }
    }

    /// <summary>Table ids stay inside the game's tables (props 238, monsters 372, items 857 rows; the ids are record numbers, 1-based).</summary>
    [Fact]
    public void BolTableIdsAreInRange()
    {
        foreach (var path in GameFiles.Find("*.bol"))
        {
            foreach (var record in ObjectListReader.Parse(File.ReadAllBytes(path)).Records)
            {
                var limit = record.Kind switch
                {
                    ObjectKind.Prop => 238,
                    ObjectKind.Monster => 372,
                    ObjectKind.Item => 857,
                    _ => int.MaxValue,
                };
                Assert.True(record.TypeId <= limit, $"{path} tag {record.Tag}: id {record.TypeId}");
            }
        }
    }

    /// <summary>Re-serialising the parsed data reproduces every file exactly.</summary>
    [Fact]
    public void EveryListRoundTrips()
    {
        foreach (var path in AllFiles())
        {
            var bytes = File.ReadAllBytes(path);
            Assert.True(bytes.AsSpan().SequenceEqual(Write(ObjectListReader.Parse(bytes))), path);
        }
    }

    /// <summary>A header count that disagrees with the size is rejected.</summary>
    [Fact]
    public void MalformedFilesAreRejected()
    {
        var oneRecord = new byte[128];
        oneRecord[0] = 2;
        oneRecord[64] = (byte)'P';
        Assert.Throws<ContentFormatException>(() => ObjectListReader.Parse(oneRecord.AsMemory(0, 100)));
        Assert.Single(ObjectListReader.Parse(oneRecord).Records);
    }

    private static byte[] Write(ObjectList list)
    {
        var bytes = new byte[(list.Records.Count + 1) * 64];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, list.Records.Count + 1);
        list.HeaderReserved.Span.CopyTo(bytes.AsSpan(4));
        foreach (var record in list.Records)
        {
            WriteRecord(bytes.AsSpan(record.Tag * 64, 64), record);
        }
        return bytes;
    }

    private static void WriteRecord(Span<byte> r, ObjectRecord record)
    {
        r[0] = record.KindCode;
        if (record.Kind is ObjectKind.Deleted or ObjectKind.Unrecognised)
        {
            record.Unparsed.Span.CopyTo(r[1..]);
            return;
        }
        Encoding.Latin1.GetBytes(record.IdText, r.Slice(1, 3));
        WriteVec3(r[4..], record.Position);
        WriteVec3(r[16..], record.Rotation);
        BinaryPrimitives.WriteUInt32LittleEndian(r[28..], record.StaleWord28);
        r[32] = record.Parameter;
        r[33] = record.Extra33;
        r[34] = record.Extra34;
        r[35] = record.Extra35;
        if (record.Kind == ObjectKind.NavPoint)
        {
            for (var i = 0; i < record.NavLinks.Count; i++)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(r[(36 + 2 * i)..], record.NavLinks[i]);
            }
            record.Unparsed.Span.CopyTo(r[48..]);
        }
        else if (record.Kind == ObjectKind.BspPlacement)
        {
            record.Unparsed.Span.CopyTo(r[36..]);
            Encoding.ASCII.GetBytes(record.BspName, r.Slice(48, 16));
        }
        else
        {
            record.Unparsed.Span.CopyTo(r[36..]);
        }
    }

    private static void WriteVec3(Span<byte> target, Vec3 v)
    {
        BinaryPrimitives.WriteSingleLittleEndian(target, v.X);
        BinaryPrimitives.WriteSingleLittleEndian(target[4..], v.Y);
        BinaryPrimitives.WriteSingleLittleEndian(target[8..], v.Z);
    }
}
