using WW.Core;
using WW.Core.Events;

namespace WW.Content.ExeTables;

/// <summary>Reader of the obelisk level's fixed places, compiled into the EXE: its light beams' points, its obelisks' boxes and its altar's boxes.</summary>
// orig: _gBeamFixed, _ObeliskFixed, _AltarFixed, _AltarProxFixed (events.c); InitObelisks_
public static class ObeliskTablesReader
{
    private const uint Beams = 0x5DAF40, Obelisks = 0x5DAFDC, Altar = 0x5DB0CC, AltarProximity = 0x5DB0E4;

    /// <summary>The places, relative to the second BSP space's origin.</summary>
    public static ObeliskPlaces Read(ExeImage exe)
    {
        var beams = exe.ReaderAt(Beams, Core.Events.Obelisks.BeamCount * 12);
        var points = new Vec3[Core.Events.Obelisks.BeamCount];
        for (var i = 0; i < points.Length; i++)
        {
            points[i] = Point(beams);
        }
        var obelisks = exe.ReaderAt(Obelisks, Core.Events.Obelisks.ObeliskCount * 24);
        var boxes = new PlaceBox[Core.Events.Obelisks.ObeliskCount];
        for (var i = 0; i < boxes.Length; i++)
        {
            boxes[i] = Box(obelisks);
        }
        return new ObeliskPlaces(points, boxes, Box(exe.ReaderAt(Altar, 24)), Box(exe.ReaderAt(AltarProximity, 24)));
    }

    private static Vec3 Point(ByteReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

    private static PlaceBox Box(ByteReader r) => new(Point(r), Point(r));
}
