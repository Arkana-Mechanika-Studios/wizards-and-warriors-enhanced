using WW.Content.Models;
using WW.Core;

namespace WW.Content.Tests.Models;

/// <summary>
/// Test-only writer: serialises a <see cref="Model"/> back to a .mdl in the layout the developers' tool used (header, part
/// table, then per part: header, levels, paths and frames, textures, texture extras), so a round trip can be compared byte
/// for byte with the original file.
/// </summary>
// new: test support for the round trip; the original never writes models
internal static class ModelWriter
{
    private const uint Magic = 0x4D444C20;
    private const uint FrameTableFlag = 0x1000000;

    /// <summary>Serialises <paramref name="model"/>.</summary>
    public static byte[] Write(Model model)
    {
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        w.Write(Magic);
        w.Write((uint)model.Version | (model.StoredFrames is null ? 0 : FrameTableFlag));
        w.Write(0); // part table offset, patched below
        WritePalette(w, model.Palette);
        w.Write((ushort)model.FrameCount);
        foreach (var stored in model.StoredFrames ?? [])
        {
            w.Write((byte)(stored ? 1 : 0));
        }
        foreach (var a in model.Animations)
        {
            w.Write(a.First);
            w.Write(a.Last);
            w.Write(a.ActionFrame);
        }
        w.Write((byte)model.Attachments.Count);
        foreach (var attachment in model.Attachments)
        {
            w.Write((ushort)attachment.Frames.Count);
            foreach (var f in attachment.Frames)
            {
                WriteVec3(w, f.Translation);
            }
            foreach (var f in attachment.Frames)
            {
                var m = f.Rotation;
                foreach (var x in new[] { m.M11, m.M12, m.M13, m.M21, m.M22, m.M23, m.M31, m.M32, m.M33 })
                {
                    w.Write(x);
                }
            }
        }
        w.Write((byte)model.Parts.Count);
        var table = (int)stream.Position;
        Patch(w, 8, table);
        w.Write(new byte[4 * model.Parts.Count]);
        for (var k = 0; k < model.Parts.Count; k++)
        {
            Patch(w, table + 4 * k, (int)stream.Position);
            WritePart(w, model.Parts[k]);
        }
        w.Flush();
        return stream.ToArray();
    }

    private static void WritePalette(BinaryWriter w, ModelPalette palette)
    {
        w.Write((byte)palette.Kind);
        foreach (var c in palette.Shades)
        {
            w.Write(c);
        }
        w.Write(palette.Colors.ToArray());
        if (palette.Kind == ModelPaletteKind.Shared)
        {
            var name = new byte[64];
            System.Text.Encoding.ASCII.GetBytes(palette.SharedName).CopyTo(name, 0);
            w.Write(name);
        }
    }

    private static void WritePart(BinaryWriter w, ModelPart part)
    {
        var header = (int)w.BaseStream.Position;
        w.Write(new byte[20]); // patched at the end
        foreach (var level in part.Levels)
        {
            w.Write((uint)level.Corners.Count);
            foreach (var c in level.Corners)
            {
                w.Write(c.Vertex);
                w.Write(c.U);
                w.Write(c.V);
            }
            w.Write((uint)level.Polygons.Count);
            foreach (var p in level.Polygons)
            {
                w.Write((ushort)p.FirstCorner);
                w.Write((byte)p.CornerCount);
                w.Write((byte)p.Texture);
            }
            foreach (var p in level.Polygons)
            {
                w.Write((byte)(p.MeshGroup | (int)p.Style));
            }
        }
        w.Write((byte)part.GroupCount);
        w.Write((ushort)part.Frames.Count);
        var paths = (int)w.BaseStream.Position;
        w.Write((uint)part.PathLengths.Count);
        foreach (var n in part.PathLengths)
        {
            w.Write((ushort)n);
        }
        w.Write(part.PathLengths.Sum(n => 6 + 3 * (n - 1)));
        foreach (var frame in part.Frames)
        {
            if (frame.Vertices is { } v)
            {
                WritePaths(w, v, part.PathLengths);
            }
            WriteVec3(w, frame.Rotation);
            WriteVec3(w, frame.RootMotion);
        }
        w.Write((byte)part.Textures.Count);
        var textureList = (int)w.BaseStream.Position;
        w.Write(new byte[4 * part.Textures.Count]);
        for (var i = 0; i < part.Textures.Count; i++)
        {
            Patch(w, textureList + 4 * i, (int)w.BaseStream.Position);
            var t = part.Textures[i];
            w.Write((uint)t.Width);
            w.Write((uint)t.Height);
            w.Write(t.Pixels.ToArray());
        }
        var extras = (int)w.BaseStream.Position;
        w.Write((byte)part.TextureExtras.Count);
        var extraList = (int)w.BaseStream.Position;
        w.Write(new byte[4 * part.TextureExtras.Count]);
        for (var i = 0; i < part.TextureExtras.Count; i++)
        {
            Patch(w, extraList + 4 * i, (int)w.BaseStream.Position);
            w.Write(part.TextureExtras[i].ToArray());
        }
        var end = w.BaseStream.Position;
        w.Seek(header, SeekOrigin.Begin);
        w.Write(paths);
        w.Write(textureList);
        w.Write(extras);
        w.Write(part.Flags);
        w.Write(part.VertexCount);
        w.Seek((int)end, SeekOrigin.Begin);
    }

    /// <summary>Encodes one frame back into paths: 16-bit start vertex, then signed-byte steps.</summary>
    private static void WritePaths(BinaryWriter w, IReadOnlyList<ModelVertex> v, IReadOnlyList<int> lengths)
    {
        var k = 0;
        foreach (var n in lengths)
        {
            w.Write((short)v[k].X);
            w.Write((short)v[k].Y);
            w.Write((short)v[k].Z);
            for (var i = 1; i < n; i++)
            {
                w.Write((sbyte)(v[k + i].X - v[k + i - 1].X));
                w.Write((sbyte)(v[k + i].Y - v[k + i - 1].Y));
                w.Write((sbyte)(v[k + i].Z - v[k + i - 1].Z));
            }
            k += n;
        }
    }

    private static void WriteVec3(BinaryWriter w, Vec3 v)
    {
        w.Write(v.X);
        w.Write(v.Y);
        w.Write(v.Z);
    }

    private static void Patch(BinaryWriter w, int at, int value)
    {
        var back = w.BaseStream.Position;
        w.Seek(at, SeekOrigin.Begin);
        w.Write(value);
        w.Seek((int)back, SeekOrigin.Begin);
    }
}
