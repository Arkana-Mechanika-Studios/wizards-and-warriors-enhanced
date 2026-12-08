using System.Text;

namespace WW.Runner.Tests;

/// <summary>
/// Builds scene files in memory in the format of the port scene tap, so the reader is tested without any
/// game file. Test support only.
/// </summary>
// new: replaces nothing in the original; test support for the scene file reader
internal sealed class SceneWriter
{
    private readonly MemoryStream _stream = new();
    private readonly BinaryWriter _out;

    public SceneWriter()
    {
        _out = new BinaryWriter(_stream);
        _out.Write(0x43535757u);        // "WWSC"
        _out.Write(2u);
    }

    /// <summary>Model name chunk.</summary>
    public SceneWriter Model(uint id, string name)
    {
        _out.Write((byte)1);
        _out.Write(id);
        _out.Write((ushort)name.Length);
        _out.Write(Encoding.ASCII.GetBytes(name));
        return this;
    }

    /// <summary>World table chunk with one BSP model per entry (name, origin x y z, box minx minz maxx maxz, loaded).</summary>
    public SceneWriter World(uint spoke, params (string Name, float X, float Y, float Z)[] bsps)
    {
        _out.Write((byte)3);
        _out.Write(spoke);
        _out.Write((uint)bsps.Length);
        foreach (var (name, x, y, z) in bsps)
        {
            _out.Write((byte)name.Length);
            _out.Write(Encoding.ASCII.GetBytes(name));
            _out.Write(x);
            _out.Write(y);
            _out.Write(z);
            Floats([x - 100f, z - 100f, x + 100f, z + 100f]);
            _out.Write(1u);
        }
        return this;
    }

    /// <summary>Frame chunk with a camera at x and the given objects (id, model, x, animation frame).</summary>
    public SceneWriter Frame(uint number, uint spoke, int bspLevel, float cameraX, params (uint Id, uint Model, float X, uint Frame)[] objects)
    {
        _out.Write((byte)2);
        _out.Write(number);
        _out.Write(number * 50);        // time
        _out.Write(spoke);
        _out.Write(bspLevel);
        _out.Write(0x112233u);          // sky
        _out.Write(0x445566u);          // fog colour
        _out.Write(25u);                // fog percent
        _out.Write(1200u);              // world clock
        Floats([cameraX, 10f, 20f]);
        Floats(new float[] { 1, 0, 0, 0, 1, 0, 0, 0, 1 });
        Floats(new float[] { 1, 0, 0, 0, 1, 0, 0, 0, 1 });
        _out.Write(2f);
        _out.Write((uint)objects.Length);
        foreach (var (id, model, x, frame) in objects)
        {
            _out.Write(id);
            _out.Write(model);
            Floats([x, 1f, 2f]);
            Floats(new float[] { 1, 0, 0, 0, 1, 0, 0, 0, 1 });
            _out.Write(frame);
            _out.Write(0x20000000u | id);   // tag
            _out.Write(new byte[] { 7, 0x30, 1, 1, 12, 3 });
            _out.Write((short)-1);
            _out.Write((short)-1);
            _out.Write(-1);                 // parent
            _out.Write(-1);                 // attach point
        }
        return this;
    }

    private void Floats(float[] values)
    {
        foreach (var value in values)
        {
            _out.Write(value);
        }
    }

    /// <summary>The file bytes.</summary>
    public byte[] ToArray() => _stream.ToArray();
}
