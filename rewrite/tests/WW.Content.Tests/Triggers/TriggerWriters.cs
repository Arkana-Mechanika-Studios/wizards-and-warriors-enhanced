using WW.Content.Tests.Records;
using WW.Content.Triggers;

namespace WW.Content.Tests.Triggers;

/// <summary>Test-side serialisers for the per-spoke table records.</summary>
// new: replaces nothing in the original; test support for the reader round trips
internal static class TriggerWriters
{
    public static byte[] Trigger(TriggerRecord m)
    {
        var w = new FieldWriter(0xB8).Text(0, 40, m.EventName).I16(0x2E, m.State).U8(0x30, m.Enabled).U8(0x31, m.LastState)
            .U8(0x32, m.OneShot).U8(0x34, (byte)m.Mode);
        for (var i = 0; i < m.Parameters.Count; i++)
        {
            w.I32(0x38 + 4 * i, m.Parameters[i]);
        }
        return w.Finish(m.RecordBytes);
    }

    public static byte[] BoundArea(BoundAreaRecord m) =>
        new FieldWriter(0x28).I16(0, m.State).I16(2, m.Bsp).I16(4, m.Trigger).U8(6, m.Enabled).U8(7, m.HandledMask).U8(8, m.OneShot)
            .U8(9, (byte)m.Actors).F32(0x0C, m.Min.X).F32(0x10, m.Min.Y).F32(0x14, m.Min.Z).F32(0x18, m.Max.X).F32(0x1C, m.Max.Y)
            .F32(0x20, m.Max.Z).I32(0x24, m.ObjectId).Finish(m.RecordBytes);

    public static byte[] Special(SpecialRecord m)
    {
        var w = new FieldWriter(0x1C).I16(0, m.State).I16(2, m.Reserved02).I16(4, m.Trigger).U8(6, (byte)m.Condition).U8(7, m.Enabled)
            .U8(8, m.Reserved08).U8(9, m.OneShot);
        for (var i = 0; i < m.Arguments.Count; i++)
        {
            w.I32(0x0C + 4 * i, m.Arguments[i]);
        }
        return w.Finish(m.RecordBytes);
    }

    public static byte[] Switch(SwitchRecord m) =>
        new FieldWriter(0x14).I32(0, m.ObjectId).I32(4, m.LinkedSwitch).I16(8, m.Target).I16(0x0A, m.Sound).I16(0x0C, m.KeyItem)
            .U8(0x0E, m.IsBspEntity ? 1 : 0).U8(0x0F, m.Flags).U8(0x10, m.Enabled ? 1 : 0).U8(0x11, m.On ? 1 : 0)
            .U8(0x12, m.OneShot ? 1 : 0).U8(0x13, m.UnlockedRuntime).Finish(m.RecordBytes);

    public static byte[] Trap(TrapRecord m) =>
        new FieldWriter(0x24).I32(0, m.ObjectId).U32(4, m.AllowedTrapTypes).I32(8, m.ArmedTrapType).I16(0x0C, m.LockState)
            .I16(0x0E, m.Treasure).I16(0x10, m.Difficulty).I16(0x12, m.AttemptsRuntime).U8(0x14, m.Power).U8(0x15, m.NoRandomSuccess)
            .U8(0x1C, m.ResetPercent).U8(0x1D, m.MonsterPercent).I16(0x1E, m.MonsterRecord).Finish(m.RecordBytes);
}
