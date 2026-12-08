using WW.Core.PartyMovement;
using WW.Core.Sound;

namespace WW.Core.Events;

/// <summary>The sound records of the event code: for each, the sound a moving entity starts with and the one it ends with.</summary>
// orig: _gSfxControl (events.c): 6-byte records (start word +0, a word not read +2, end word +4)
public sealed class EventSoundRecords(IReadOnlyList<short> words)
{
    /// <summary>No records: every record names no sound.</summary>
    public static EventSoundRecords None { get; } = new([]);

    /// <summary>The sound a record starts with, 0 none (also for a record the table does not have).</summary>
    public short Start(int record) => Word(3 * record);

    /// <summary>The sound a record ends with, 0 none.</summary>
    public short End(int record) => Word(3 * record + 2);

    private short Word(int at) => at >= 0 && at < words.Count ? words[at] : (short)0;
}

/// <summary>The work of an entity's sound that lies outside the rules: where the entity is, and the sound itself.</summary>
// orig: GetEntityWorldPos_ (entity.c)
public interface IEntitySoundSeams : IPropSoundSeams
{
    /// <summary>Where a BSP entity is in the world.</summary>
    // orig: GetEntityWorldPos_ (entity.c)
    Vec3 EntityPlace(int bsp, int entity);
}

/// <summary>A moving entity's sound (a door's, a lift's): started with its move and ended with its end; the queued event keeps the sound and its voice.</summary>
// orig: DoEventEntitySFX_, EventEntitySFX_ (events.c); the queued event's data words 28 (sound), 29 (voice), 30 (started)
public sealed class EntitySounds(EventWorld w, EventSoundRecords records, IEntitySoundSeams seams)
{
    // the distance the camera creature may be at (0x46C00000 as the original compares the bits: false for a length that is a NaN)
    private const int SoundWord = 28, VoiceWord = 29, StartedWord = 30, KeysPerBsp = 100000, NoVoice = -1;
    private const float Far = 24576f;

    /// <summary>
    /// Mode 0 starts the entity's sound once (the data word 30 says it has begun), mode 1 stops it and plays the end sound; another mode does nothing.
    /// </summary>
    // orig: DoEventEntitySFX_ (events.c); the record's words are signed; a record of 0 has no sound
    public void Run(int bsp, int entity, int record, int mode, int slot)
    {
        var data = w.Queue.Events[slot].Data;
        switch (mode)
        {
            case 0 when data[StartedWord] == 0:
                data[VoiceWord] = NoVoice;
                if (record != 0 && records.Start(record) != 0)
                {
                    data[SoundWord] = records.Start(record);
                    data[VoiceWord] = Play(bsp, entity, records.Start(record));
                }
                data[StartedWord] = 1;
                break;
            case 1:
                if (record != 0 && records.End(record) != 0)
                {
                    if (data[VoiceWord] != NoVoice)
                    {
                        seams.Stop(data[SoundWord], data[VoiceWord]);
                    }
                    data[SoundWord] = records.End(record);
                    data[VoiceWord] = Play(bsp, entity, records.End(record));
                }
                data[StartedWord] = 0;
                break;
        }
    }

    /// <summary>Plays a sound at the entity when it is within 24,576 of the camera's creature; its voice, -1 when too far.</summary>
    // orig: EventEntitySFX_ (events.c)
    // C: the original's "100000" is the bits 0x46C00000; DeltaVec_ from the entity to the camera creature's collision base, compared against 24,576, a NaN counting as far
    public int Play(int bsp, int entity, int sound)
    {
        var at = seams.EntityPlace(bsp, entity);
        var distance = PartyOrders.Distance(at, w.Objects.CreatureObjects[w.CameraMan].CollisionBase);
        return !(distance <= Far) ? NoVoice : seams.Play(sound, 0, SoundPlace.Entity, KeysPerBsp * bsp + entity, at);
    }
}
