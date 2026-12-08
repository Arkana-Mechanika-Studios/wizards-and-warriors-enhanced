using WW.Core;
using WW.Core.Collision;

namespace WW.Content.ExeTables;

/// <summary>Reader of the hull size tables. The EXE holds three identical copies (entity, bsp_phys and newcam modules).</summary>
// orig: cliphull_size (bsp_phys.c), nc_cliphull_size (newcam.c)
public static class ClipHullSizesReader
{
    private const int HullCount = 3;
    private const int BoxBytes = 24;
    private const uint EntityCopy = 0x5E8E8C;
    private const uint EntityPadding = 0x5E8ED8;
    private const uint BspPhysicsCopy = 0x5EC36C;
    private const uint BspPhysicsPadding = 0x5EC3B4;
    private const uint CameraCopy = 0x5F0B84;
    private const uint CameraPadding = 0x5F0BCC;

    /// <summary>Reads the three copies and returns them; they must be equal or the file is refused.</summary>
    public static ClipHullSizes Read(ExeImage exe)
    {
        var copy = ReadCopy(exe, BspPhysicsCopy, BspPhysicsPadding);
        if (copy != ReadCopy(exe, EntityCopy, EntityPadding) || copy != ReadCopy(exe, CameraCopy, CameraPadding))
        {
            throw new ContentFormatException("deep6.exe: the three copies of the hull size table differ");
        }
        return copy;
    }

    private static ClipHullSizes ReadCopy(ExeImage exe, uint sizes, uint padding)
    {
        var r = exe.ReaderAt(sizes, HullCount * BoxBytes);
        var hulls = new HullBox[HullCount];
        for (var i = 0; i < HullCount; i++)
        {
            hulls[i] = ReadBox(r);
        }
        return new ClipHullSizes(hulls[0], hulls[1], hulls[2], ReadBox(exe.ReaderAt(padding, BoxBytes)));
    }

    private static HullBox ReadBox(ByteReader r)
    {
        var mins = new Vec3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        return new HullBox(mins, new Vec3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()));
    }
}
