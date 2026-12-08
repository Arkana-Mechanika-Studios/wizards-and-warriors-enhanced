using WW.Core.Events;

namespace WW.Content.ExeTables;

/// <summary>Reader of the event code's sound records, compiled into the EXE: for each record the sound a moving entity starts with and the one it ends with.</summary>
// orig: _gSfxControl (events.c): 540 bytes of 6-byte records; read by DoEventEntitySFX_ and LoadSFXRecord_ (events.c)
public static class EventSoundTableReader
{
    private const uint Table = 0x5DB0FC;
    private const int Words = 270;

    /// <summary>The records.</summary>
    public static EventSoundRecords Read(ExeImage exe)
    {
        var r = exe.ReaderAt(Table, Words * 2);
        var words = new short[Words];
        for (var i = 0; i < Words; i++)
        {
            words[i] = r.ReadInt16();
        }
        return new EventSoundRecords(words);
    }
}
