using WW.Core;

namespace WW.Content.Records;

/// <summary>How a helmet sits on one model's head: placement and the hair style used with it.</summary>
/// <param name="Position">Attachment translation (medium confidence).</param>
/// <param name="Rotation">Rotation vector.</param>
/// <param name="Scale">Scale.</param>
/// <param name="HairStyle">Hair style shown with this helmet.</param>
// orig: GetHelmData_ (scenload.c)
public sealed record HelmAttachment(Vec3 Position, Vec3 Rotation, Vec3 Scale, short HairStyle);

/// <summary>D6HELM.DAT: which models can wear helmets, and a 16-helm attachment table for each.</summary>
/// <param name="ModelNumbers">The model numbers (monster model table indices) that have helmet data, in slot order.</param>
/// <param name="Attachments">Slot-major table: entry <c>slot * HelmsPerModel + helm</c>.</param>
// orig: InitHelmData_ (scenload.c), GetHelmData_ (scenload.c)
public sealed record HelmTable(IReadOnlyList<short> ModelNumbers, IReadOnlyList<HelmAttachment> Attachments)
{
    /// <summary>Number of helm types per model; the game refuses any other value.</summary>
    public const int HelmsPerModel = 16;

    /// <summary>The attachment for a model and helm index (the helm item's range field), or null when the model shows no helmet.</summary>
    public HelmAttachment? Find(int modelNumber, int helm)
    {
        var slot = ModelNumbers.ToList().IndexOf((short)modelNumber);
        return slot < 0 || helm < 0 || helm >= HelmsPerModel ? null : Attachments[slot * HelmsPerModel + helm];
    }
}

/// <summary>Reader for D6HELM.DAT.</summary>
// orig: InitHelmData_ (scenload.c)
public static class HelmDatabase
{
    private const int ModelSlotCapacity = 128;
    private const int RecordsStart = 0x108;
    private const int RecordSize = 0x26;

    /// <summary>Parses the file: model count, helm count (must be 16), 128 model numbers, then the attachment records.</summary>
    public static HelmTable Parse(ReadOnlyMemory<byte> file)
    {
        var r = new ByteReader(file, "D6HELM.DAT");
        var modelCount = r.ReadInt32();
        var helmCount = r.ReadInt32();
        if (helmCount != HelmTable.HelmsPerModel || modelCount < 0 || modelCount > ModelSlotCapacity)
        {
            throw r.Fail($"{modelCount} models and {helmCount} helms per model is not a valid header");
        }
        var models = FixedRecordFile.ReadInt16s(r, ModelSlotCapacity);
        var expected = RecordsStart + modelCount * HelmTable.HelmsPerModel * RecordSize;
        if (file.Length != expected)
        {
            throw r.Fail($"size {file.Length} does not match {modelCount} models ({expected})");
        }
        var attachments = new HelmAttachment[modelCount * HelmTable.HelmsPerModel];
        for (var i = 0; i < attachments.Length; i++)
        {
            attachments[i] = new HelmAttachment(ReadVec3(r), ReadVec3(r), ReadVec3(r), r.ReadInt16());
        }
        return new HelmTable(models[..modelCount], attachments);
    }

    private static Vec3 ReadVec3(ByteReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
}
