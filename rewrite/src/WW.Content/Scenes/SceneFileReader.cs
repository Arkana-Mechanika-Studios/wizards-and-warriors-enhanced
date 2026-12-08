using System.Text;

namespace WW.Content.Scenes;

/// <summary>
/// Reads the scene files of the port scene tap: "WWSC", version 2, then chunks. Tag 1 is a model name,
/// tag 3 the table of BSP models (valid until the next table), tag 2 a frame with its camera, sky and objects.
/// </summary>
// new: no original counterpart; the format is described in the project's design notes
public static class SceneFileReader
{
    private const uint Magic = 0x43535757;          // "WWSC"
    private const uint Version = 2;
    private const int ObjectBytes = 82;
    private const int TranslucencyShift = 4;          // GRAPHOBJ.translucency_byte bits 4..7 (GOBJ_TL_SHIFT)
    private const int FullBrightBit = 0x02;           // GRAPHOBJ.translucency_byte bit 1 (GOBJ_TLX_FULLBRIGHT): Part_Draw_ draws the object at row 31
    private const int EffectIdBase = 0x10000;         // tap id ranges: monster slot, effect slots, then terrain objects (props, items);
    private const int TerrainObjectIdBase = 0x20000;  // attached objects (id >= 0x100000) are classified by their own tag

    /// <summary>Parses a whole scene file.</summary>
    /// <exception cref="ContentFormatException">The file is not a version 1 scene file, or is cut short.</exception>
    public static SceneFile Parse(ReadOnlyMemory<byte> file)
    {
        var reader = new ByteReader(file, "scene file");
        if (reader.ReadUInt32() != Magic || reader.ReadUInt32() != Version)
        {
            throw reader.Fail("not a WWSC version 2 scene file");
        }
        var models = new List<string>();
        var frames = new List<SceneFileFrame>();
        var world = new List<SceneFileBsp>();
        while (reader.Remaining > 0)
        {
            switch (reader.ReadByte())
            {
                case 1:
                    if (reader.ReadUInt32() != models.Count)
                    {
                        throw reader.Fail("model names out of order");
                    }
                    models.Add(Encoding.ASCII.GetString(reader.Take(reader.ReadUInt16())));
                    break;
                case 3:
                    world = ReadWorldTable(reader);
                    break;
                case 2:
                    frames.Add(ReadFrame(reader, world));
                    break;
                default:
                    throw reader.Fail("unknown chunk");
            }
        }
        return new SceneFile(models, frames);
    }

    private static List<SceneFileBsp> ReadWorldTable(ByteReader reader)
    {
        reader.ReadUInt32();                        // the spoke; every frame carries it too
        var count = reader.ReadInt32();
        var table = new List<SceneFileBsp>(count);
        for (var i = 0; i < count; i++)
        {
            var name = Encoding.ASCII.GetString(reader.Take(reader.ReadByte()));
            table.Add(new SceneFileBsp(name, Floats(reader, 3), Floats(reader, 4)));
            reader.ReadInt32();                     // BSPFILE "loaded": 0 for complete dungeon levels too, so it is not a completeness flag; dropped
        }
        return table;
    }

    private static SceneFileFrame ReadFrame(ByteReader reader, List<SceneFileBsp> world)
    {
        var number = reader.ReadUInt32();
        var time = reader.ReadUInt32();
        var spoke = reader.ReadInt32();
        var level = reader.ReadInt32();
        reader.ReadUInt32();                        // gBspSkyColor: 0 in every recorded frame, dropped
        var fade = reader.ReadUInt32();
        var percent = reader.ReadInt32();
        var clock = reader.ReadInt32();
        var position = Floats(reader, 3);
        var view = Floats(reader, 9);
        reader.Take(9 * 4);                         // CAMERA.orient: the view matrix is the one projection uses; dropped
        var zoom = reader.ReadSingle();
        var count = reader.ReadInt32();
        if (count < 0 || count > reader.Remaining / ObjectBytes)
        {
            throw reader.Fail("object count past the end of the file");
        }
        var objects = new List<SceneFileObject>(count);
        for (var i = 0; i < count; i++)
        {
            var id = reader.ReadInt32();
            var model = reader.ReadInt32();
            var at = Floats(reader, 3);
            var matrix = Floats(reader, 9);
            var animation = reader.ReadInt32();
            var tag = reader.ReadUInt32();
            reader.ReadByte();                      // flags: bit meanings partly unproven
            var translucency = reader.ReadByte();
            reader.ReadByte();                      // physics state: simulation only
            var visible = reader.ReadByte();
            var light = reader.ReadSByte();
            var pointLight = reader.ReadSByte();
            reader.ReadInt16();                     // leaf: its light is already in "light"
            reader.ReadInt16();                     // BSP index of the leaf
            objects.Add(new SceneFileObject(
                id, KindOf(id, tag), model, at, matrix, animation, translucency >> TranslucencyShift, visible != 0, light, pointLight,
                reader.ReadInt32(), reader.ReadInt32(), (translucency & FullBrightBit) != 0));
        }
        var unpacked = ((byte)(fade >> 16), (byte)(fade >> 8), (byte)fade);      // 0x00RRGGBB, as Color__24to16_ reads it
        return new SceneFileFrame(number, time, spoke, level, unpacked, percent, clock, position, view, zoom, [.. world], objects);
    }

    // new: decodes the kind byte of the object tag (rewrite/semantics/graphobj.flags.csv): high byte = kind; effect objects have no tag, the tap gives them the 0x10000 id range
    private static SceneFileObjectKind KindOf(int id, uint tag) =>
        id is >= EffectIdBase and < TerrainObjectIdBase ? SceneFileObjectKind.Effect : (tag >> 24) switch
        {
            0x20 => SceneFileObjectKind.Creature,
            0x08 => SceneFileObjectKind.Prop,
            0x40 or 0x10 or 0x04 => SceneFileObjectKind.Item,
            _ => SceneFileObjectKind.Other,
        };

    private static float[] Floats(ByteReader reader, int count)
    {
        var values = new float[count];
        for (var i = 0; i < count; i++)
        {
            values[i] = reader.ReadSingle();
        }
        return values;
    }
}
