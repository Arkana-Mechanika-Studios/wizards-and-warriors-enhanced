using WW.Content.Models;
using WW.Core;
using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Runner.Walk;

/// <summary>
/// A body model's attach points (hands, back, the places arrows stick), as <see cref="ModelAttachments"/> reads them: the walk fills
/// <see cref="WorldObject.Attachments"/> with them.
/// </summary>
// new: the attach half of the walk's model load; each step cites the original
public static class BodyAttachments
{
    /// <summary>
    /// The model's attach points; null without a model. A body is read with the attach filter on (<c>LoadMonsterModel_</c> and <c>PCMLoadModel_</c> pass 1 in ebx),
    /// so only the points its data sets keep (<paramref name="kept"/>: <see cref="ModelDataSets.Points"/>) keep their frames; the others count as missing. An item
    /// or a prop is read with it off (<c>LoadItemObject_</c>, <c>LoadAttachItemObject_</c> and <c>LoadPropObject_</c> pass 0, <paramref name="kept"/> null): every point is kept.
    /// </summary>
    // orig: Model_Read_ (model.c); as the original behaves: model +0x690 the count, +0x694 the 12-byte entries, +0x698 the frame map
    // orig: LoadMonsterModel_ (monster.c), PCMLoadModel_ (pcmodel.c); LoadItemObject_, LoadAttachItemObject_ (scenload.c) with ebx 0
    // their Model_Read_ calls with ebx 1
    // C: the original loads only the frames the caller's animations name (_gFrameBit), keeps each point's places and turns for those, and maps an object's frame
    // C: to its loaded index (the map is as long as the first kept point's frames); here every frame is loaded, so the map is the identity over those frames
    // C: an object frame beyond the map, or a point with fewer frames than the first, reads past the original's tables (the heap's); here the last frame is taken
    public static ModelAttachments? Of(Model? model, IReadOnlyList<byte>? kept)
    {
        if (model is null)
        {
            return null;
        }
        // C: a point past the 28 the filter has reads the bytes after _gAttachSetFlag; here it is not kept
        var frames = Enumerable.Range(0, model.Attachments.Count).Select(i => kept is null || (i < kept.Count && kept[i] != 0) ? model.Attachments[i].Frames : []).ToArray();
        var mapLength = frames.FirstOrDefault(f => f.Count > 0)?.Count ?? 0;
        var points = frames.Select(point => point.Count == 0
            ? new AttachPoint(0, [], [])
            : new AttachPoint((ushort)point.Count, [.. Frames(mapLength, point, f => f.Translation)], [.. Frames(mapLength, point, f => Turn(f.Rotation))])).ToArray();
        var last = (short)Math.Max(0, mapLength - 1);
        var map = Enumerable.Range(0, Math.Max(model.FrameCount, mapLength)).Select(f => f < mapLength ? (short)f : last).ToArray();
        return new ModelAttachments(points, map);
    }

    // new: a point's values over the map's frames, its last repeated where it has fewer
    private static IEnumerable<T> Frames<T>(int count, IReadOnlyList<AttachmentFrame> frames, Func<AttachmentFrame, T> value) =>
        Enumerable.Range(0, Math.Max(count, frames.Count)).Select(f => value(frames[Math.Min(f, frames.Count - 1)]));

    // new: the reader's row-major matrix as the core's (the same nine floats in the same order)
    private static Mat3 Turn(Matrix3 m) => new(m.M11, m.M12, m.M13, m.M21, m.M22, m.M23, m.M31, m.M32, m.M33);
}
