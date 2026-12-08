using System.Buffers.Binary;
using WW.Core;

namespace WW.Content.Models;

/// <summary>
/// Reads a <c>.mdl</c> model file into a <see cref="Model"/>. Follows the original loader's order: header, palette, frame
/// table, animation table, attachments, then each part at the offset the part table gives (corners and polygons per level of
/// detail, vertex paths and frames, textures, the texture-extra list). Unlike the original it decodes every frame the file
/// stores (the original loads only the frames of the animations a caller asks for) and expands the vertex paths.
/// </summary>
// orig: Model_Read_ (model.c) readable-unproven; Model_ResetTextures_ (model.c) texture records (SDK layout); tests: ModelReaderTests
// Layout adapted from OpenDeep6SDK formats/d6model.py (MIT, see THIRD-PARTY-NOTICES.md), corrected against our loader and the files
public static class ModelReader
{
    /// <summary>The id tag, bytes " LDM" in the file.</summary>
    private const uint Magic = 0x4D444C20;

    /// <summary>Version-word bit: a per-frame "stored" byte table follows the frame count.</summary>
    private const uint FrameTableFlag = 0x1000000;

    /// <summary>The loader's frame limit (MAX_MODEL_FRAMES, the size of its frame tables).</summary>
    private const int MaxFrames = 4096;

    /// <summary>Entries of the animation table.</summary>
    private const int AnimationSlots = 256;

    /// <summary>Size of the shaded palette block: 32 rows x 256 RGB565 colours.</summary>
    private const int ShadedColors = ModelPalette.ShadeRows * ModelPalette.ColorCount;

    /// <summary>Size of the shared-palette name.</summary>
    private const int SharedNameSize = 64;

    /// <summary>Low five bits of a polygon's flag byte: its mesh group.</summary>
    private const int MeshGroupMask = 0x1F;

    /// <summary>Bytes of one stored path: s16 x, y, z start, then 3 signed bytes per further vertex.</summary>
    private static int PathBytes(int length) => 6 + 3 * (length - 1);

    /// <summary>Parses one model file.</summary>
    /// <exception cref="ContentFormatException">The file is not a version 9/10 model or its counts and offsets do not fit.</exception>
    public static Model Parse(ReadOnlyMemory<byte> file)
    {
        var r = new ByteReader(file, "MDL");
        if (r.ReadUInt32() != Magic)
        {
            throw r.Fail("bad id tag");
        }
        var versionWord = r.ReadUInt32();
        var hasFrameTable = (versionWord & FrameTableFlag) != 0;
        var version = (int)(versionWord & ~FrameTableFlag);
        if (version is not (9 or 10))
        {
            throw r.Fail($"version {version} is not 9 or 10");
        }
        var partTable = r.ReadInt32();
        var palette = ReadPalette(r);

        // C: the loader reads this count as a u16 header word and uses it as the length of the frame table
        var frameCount = r.ReadUInt16();
        bool[]? storedFrames = null;
        if (hasFrameTable)
        {
            if (frameCount > MaxFrames)
            {
                throw r.Fail($"frame table of {frameCount} entries exceeds {MaxFrames}");
            }
            storedFrames = r.Take(frameCount).ToArray().Select(b => b != 0).ToArray();
        }

        var animations = new AnimationRange[AnimationSlots];
        for (var i = 0; i < animations.Length; i++)
        {
            animations[i] = new AnimationRange(r.ReadUInt16(), r.ReadUInt16(), r.ReadUInt16());
        }

        var attachments = new Attachment[r.ReadByte()];
        for (var i = 0; i < attachments.Length; i++)
        {
            attachments[i] = ReadAttachment(r);
        }

        // The parts are read at the offsets of the part table, whose position the header gives (the loader seeks there too).
        var partOffsets = new int[r.ReadByte()];
        r.Seek(partTable);
        for (var k = 0; k < partOffsets.Length; k++)
        {
            partOffsets[k] = r.ReadInt32();
        }
        var parts = new ModelPart[partOffsets.Length];
        for (var k = 0; k < parts.Length; k++)
        {
            var end = k + 1 < partOffsets.Length ? partOffsets[k + 1] : r.Length;
            r.Seek(partOffsets[k]);
            parts[k] = ReadPart(r, version, storedFrames, end);
        }
        return new Model(version, palette, frameCount, storedFrames, animations, attachments, parts);
    }

    /// <summary>Reads the palette type byte and its palette block.</summary>
    private static ModelPalette ReadPalette(ByteReader r)
    {
        var kind = (ModelPaletteKind)r.ReadByte();
        switch (kind)
        {
            case ModelPaletteKind.Shaded16:
            case ModelPaletteKind.Shaded16Alternate:
                var shades = new ushort[ShadedColors];
                for (var i = 0; i < shades.Length; i++)
                {
                    shades[i] = r.ReadUInt16();
                }
                return new ModelPalette(kind, shades, [], "");
            case ModelPaletteKind.Rgb24:
                return new ModelPalette(kind, [], r.ReadBytes(3 * ModelPalette.ColorCount), "");
            case ModelPaletteKind.Shared:
                return new ModelPalette(kind, [], [], r.ReadFixedString(SharedNameSize));
            default:
                throw r.Fail($"invalid palette type {(int)kind}");
        }
    }

    /// <summary>Reads one attachment slot: a frame count, the translations, then the rotations.</summary>
    private static Attachment ReadAttachment(ByteReader r)
    {
        var count = r.ReadUInt16();
        var translations = new Vec3[count];
        for (var f = 0; f < count; f++)
        {
            translations[f] = ReadVec3(r);
        }
        var frames = new AttachmentFrame[count];
        for (var f = 0; f < count; f++)
        {
            var m = new Matrix3(
                r.ReadSingle(), r.ReadSingle(), r.ReadSingle(),
                r.ReadSingle(), r.ReadSingle(), r.ReadSingle(),
                r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            frames[f] = new AttachmentFrame(translations[f], m);
        }
        return new Attachment(frames);
    }

    /// <summary>
    /// Reads one part starting at its record. <paramref name="end"/> is where the next part starts (or the end of the file):
    /// the last texture-extra record runs up to it.
    /// </summary>
    private static ModelPart ReadPart(ByteReader r, int version, bool[]? storedFrames, int end)
    {
        // Part header: two words the loader ignores (offsets of the path block and of the texture list in the files written
        // by the developers' tool; stale in the 15 effect-like models with a one-byte slip), then the texture-extra list
        // offset, the flags and the vertex count.
        r.Skip(8);
        var extrasOffset = r.ReadInt32();
        var flags = r.ReadUInt32();
        var vertexCount = r.ReadInt32();

        var levels = new DetailLevel[version == 9 ? 1 : 4];
        for (var l = 0; l < levels.Length; l++)
        {
            levels[l] = ReadLevel(r, vertexCount);
        }

        var groupCount = r.ReadByte();
        var frameCount = r.ReadUInt16();
        if (frameCount > MaxFrames)
        {
            throw r.Fail($"part has {frameCount} frames, more than {MaxFrames}");
        }
        var pathLengths = new int[ReadCount(r, 2)];
        var frameSize = 0;
        for (var i = 0; i < pathLengths.Length; i++)
        {
            pathLengths[i] = r.ReadUInt16();
            if (pathLengths[i] == 0)
            {
                throw r.Fail("vertex path of length 0");
            }
            frameSize += PathBytes(pathLengths[i]);
        }
        if (pathLengths.Sum() != vertexCount)
        {
            throw r.Fail($"path lengths sum to {pathLengths.Sum()}, the part header says {vertexCount} vertices");
        }
        if (r.ReadInt32() != frameSize)
        {
            throw r.Fail($"stored frame size does not match the paths ({frameSize})");
        }

        var frames = new PartFrame[frameCount];
        for (var f = 0; f < frames.Length; f++)
        {
            // C: the loader's frame mask defaults to "stored" beyond the table (memset 1), so f past it counts as stored
            var stored = storedFrames is null || f >= storedFrames.Length || storedFrames[f];
            var vertices = stored ? DecodePaths(r.Take(frameSize), pathLengths, vertexCount) : null;
            frames[f] = new PartFrame(vertices, ReadVec3(r), ReadVec3(r));
        }

        var textures = ReadTextures(r);
        r.Seek(extrasOffset);
        var extras = ReadTextureExtras(r, end);
        return new ModelPart(flags, levels, groupCount, pathLengths, frames, textures, extras);
    }

    /// <summary>Reads one level of detail: the corners, the polygon records and their flag bytes.</summary>
    private static DetailLevel ReadLevel(ByteReader r, int vertexCount)
    {
        var corners = new PolygonCorner[ReadCount(r, 6)];
        for (var i = 0; i < corners.Length; i++)
        {
            corners[i] = new PolygonCorner(r.ReadInt16(), r.ReadInt16(), r.ReadInt16());
            if (corners[i].Vertex < 0 || corners[i].Vertex >= vertexCount)
            {
                throw r.Fail($"corner {i} names vertex {corners[i].Vertex} of {vertexCount}");
            }
        }
        var records = r.Take(4 * ReadCount(r, 5));
        var flagBytes = r.Take(records.Length / 4);
        var polygons = new Polygon[flagBytes.Length];
        for (var i = 0; i < polygons.Length; i++)
        {
            var first = BinaryPrimitives.ReadUInt16LittleEndian(records[(4 * i)..]);
            int count = records[4 * i + 2];
            if (count == 0 || first + count > corners.Length)
            {
                throw r.Fail($"polygon {i} uses corners {first}..{first + count - 1} of {corners.Length}");
            }
            polygons[i] = new Polygon(first, count, records[4 * i + 3], flagBytes[i] & MeshGroupMask,
                (PolygonStyle)(flagBytes[i] & ~MeshGroupMask));
        }
        return new DetailLevel(corners, polygons);
    }

    /// <summary>Expands one stored frame: per path a 16-bit start vertex, then a signed-byte step to each next vertex.</summary>
    private static ModelVertex[] DecodePaths(ReadOnlySpan<byte> frame, int[] pathLengths, int vertexCount)
    {
        var vertices = new ModelVertex[vertexCount];
        var at = 0;
        var k = 0;
        foreach (var length in pathLengths)
        {
            int x = BinaryPrimitives.ReadInt16LittleEndian(frame[at..]);
            int y = BinaryPrimitives.ReadInt16LittleEndian(frame[(at + 2)..]);
            int z = BinaryPrimitives.ReadInt16LittleEndian(frame[(at + 4)..]);
            at += 6;
            vertices[k++] = new ModelVertex(x, y, z);
            for (var i = 1; i < length; i++, at += 3)
            {
                x += unchecked((sbyte)frame[at]);
                y += unchecked((sbyte)frame[at + 1]);
                z += unchecked((sbyte)frame[at + 2]);
                vertices[k++] = new ModelVertex(x, y, z);
            }
        }
        return vertices;
    }

    /// <summary>Reads the texture count, the texture offsets and each texture (u32 width, u32 height, width x height indices).</summary>
    private static ModelTexture[] ReadTextures(ByteReader r)
    {
        var offsets = new int[r.ReadByte()];
        for (var i = 0; i < offsets.Length; i++)
        {
            offsets[i] = r.ReadInt32();
        }
        var textures = new ModelTexture[offsets.Length];
        for (var i = 0; i < textures.Length; i++)
        {
            r.Seek(offsets[i]);
            var width = r.ReadUInt32();
            var height = r.ReadUInt32();
            if ((ulong)width * height > (ulong)r.Remaining)
            {
                throw r.Fail($"texture {i} of {width} x {height} runs past the end");
            }
            textures[i] = new ModelTexture((int)width, (int)height, r.ReadBytes((int)(width * height)));
        }
        return textures;
    }

    /// <summary>
    /// Reads the texture-extra list (u8 count, u32 offsets) and cuts the bytes after it into one record per entry; the
    /// records follow the list in order and the last runs up to <paramref name="end"/>.
    /// UNCERTAIN: the record layout; the SDK calls this a sprite list and believed it empty everywhere.
    /// </summary>
    private static IReadOnlyList<byte>[] ReadTextureExtras(ByteReader r, int end)
    {
        var offsets = new int[r.ReadByte()];
        for (var i = 0; i < offsets.Length; i++)
        {
            offsets[i] = r.ReadInt32();
        }
        var records = new IReadOnlyList<byte>[offsets.Length];
        for (var i = 0; i < records.Length; i++)
        {
            var next = i + 1 < offsets.Length ? offsets[i + 1] : end;
            if (offsets[i] != r.Position || next <= offsets[i] || next > r.Length)
            {
                throw r.Fail($"texture-extra record {i} at {offsets[i]}..{next} is not contiguous");
            }
            records[i] = r.ReadBytes(next - offsets[i]);
        }
        return records;
    }

    /// <summary>Reads a u32 element count and checks that that many elements of <paramref name="size"/> bytes can still follow.</summary>
    private static int ReadCount(ByteReader r, int size)
    {
        var count = r.ReadUInt32();
        if ((ulong)count * (ulong)size > (ulong)r.Remaining)
        {
            throw r.Fail($"count {count} of {size}-byte elements runs past the end");
        }
        return (int)count;
    }

    /// <summary>Reads three floats.</summary>
    private static Vec3 ReadVec3(ByteReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
}
