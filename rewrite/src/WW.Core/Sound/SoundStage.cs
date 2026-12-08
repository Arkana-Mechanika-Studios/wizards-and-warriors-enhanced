namespace WW.Core.Sound;

/// <summary>What a sound's place is (<c>Audio__WavePlay_Ex_</c>'s type): it chooses the place, the near and far radii and which player's volume applies.</summary>
// orig: Audio__WavePlay_Ex_ (audioc.c), Audio__Wave2DStart_Ex_ (audioc.c); their jump tables by type
public enum SoundPlace : byte
{
    /// <summary>No place: heard centred at full volume.</summary>
    None = 0,
    /// <summary>A creature or a member, with an offset from it; followed while it sounds.</summary>
    Creature = 1,
    /// <summary>A spell effect, with an offset; followed.</summary>
    Effect = 2,
    /// <summary>A missile, with an offset; placed once.</summary>
    Missile = 3,
    /// <summary>A point of the world.</summary>
    Point = 4,
    /// <summary>A point of the world heard with no fall-off (its far radius is 0).</summary>
    FlatPoint = 5,
    /// <summary>The bell: a point heard far (7,168 to 262,144), at the ambient volume.</summary>
    Bell = 6,
    /// <summary>A creature's speech, from its head; a big creature's is heard at any distance.</summary>
    CreatureSpeech = 7,
    /// <summary>Speech of no place (the narrator, a guildmaster).</summary>
    Speech = 8,
    /// <summary>An ambient sound at a point (2,048 to 65,536).</summary>
    Ambient = 9,
    /// <summary>A prop of the land, followed; its far radius is the prop's.</summary>
    Prop = 10,
    /// <summary>A point of an event's entity (a door, a lift), followed at that point.</summary>
    Entity = 11,
}

/// <summary>
/// The sounds with a place: each start is levelled for the listener (<see cref="SoundPlacement"/>) and cued; a followed sound (a creature's, an effect's, a
/// creature's speech, a prop's, an entity's) is levelled again every frame while it sounds, from its object's place then. The listener is the camera, set each
/// frame. A start whose creature or prop is gone plays nothing.
/// </summary>
// orig: Audio__WavePlay_Ex_, Audio__Wave2DStart_Ex_, Audio__Update_ (audioc.c); as the original behaves
// C: the original asks the device whether a followed sound still plays (SFXCache_GetStatus_); here it sounds for its file's length (or until stopped, when looping)
public sealed class SoundStage(SoundCues cues, Func<SoundPlace, int, Vec3?> placeOf, Func<int, int> lengthMs)
{
    // orig: Audio__Wave2DStart_Ex_ (audioc.c); the radii it stores (floats 2048, 32768, 65536, 7168, 262144, 1024)
    private const float Near = 2048f, Far = 32768f, AmbientFar = 65536f, BellNear = 7168f, BellFar = 262144f, PropNear = 1024f;
    // the voices this stage gives its followed sounds, above any a caller names
    private const int FirstVoice = 1 << 20;

    private readonly List<Followed> _followed = [];
    private SoundListener _listener;
    private uint _nowMs;
    private int _nextVoice = FirstVoice;

    /// <summary>The followed sounds now (for the tests).</summary>
    public int FollowedCount => _followed.Count;

    /// <summary>
    /// Starts a sound of the sound list at a place: the object's (with <paramref name="offset"/> from it) or the point <paramref name="offset"/>; for a prop,
    /// <paramref name="extra"/> is its far radius, for a creature's speech -1 when it is heard at any distance. Returns the voice it sounds on (0: one not followed,
    /// -1: none started).
    /// </summary>
    // orig: Audio__WavePlay_Ex_ (audioc.c); a start of a creature or a prop that is not there returns at once (0)
    // C: a prop's offset is the prop's height only (x and z 0)
    public int Play(int sound, SoundPlace place, int obj, Vec3 offset, bool looping = false, float extra = 0f, int voice = 0)
    {
        if (sound < 0)
        {
            return -1;
        }
        if (place == SoundPlace.Prop)
        {
            offset = new Vec3(0f, offset.Y, 0f);
        }
        if (Where(place, obj, offset) is not { } at)
        {
            return -1;
        }
        var (near, far) = Radii(place, extra);
        var (pan, volume) = SoundPlacement.Levels(_listener, at, near, far);
        var follows = place is SoundPlace.Creature or SoundPlace.Effect or SoundPlace.CreatureSpeech or SoundPlace.Prop or SoundPlace.Entity;
        if (follows && voice == 0)
        {
            voice = _nextVoice++;
        }
        cues.Start(voice, sound, volume, pan, looping, Heard(place));
        if (follows)
        {
            var length = lengthMs(sound);
            var ends = looping ? uint.MaxValue : _nowMs + (uint)(length > 0 ? length : 0);
            _followed.Add(new Followed(voice, place, obj, place == SoundPlace.Entity ? at : offset, near, far, ends));
        }
        return voice;
    }

    /// <summary>
    /// Starts a speech file at a place on <paramref name="voice"/>, as <see cref="Play"/> does a sound of the list: levelled for the listener, followed while it
    /// sounds (<paramref name="lengthMs"/>). Returns the voice, or -1 when its creature is gone.
    /// </summary>
    // orig: Audio__WavePlay_Ex_ (audioc.c); the speech queue's start (type 7 from the speaker's head; type 8 is Cues.Speak)
    public int Speak(string path, SoundPlace place, int obj, Vec3 offset, float extra, int voice, int lengthMs)
    {
        if (Where(place, obj, offset) is not { } at)
        {
            return -1;
        }
        var (near, far) = Radii(place, extra);
        var (pan, volume) = SoundPlacement.Levels(_listener, at, near, far);
        cues.Speak(voice, path, volume, pan);
        _followed.Add(new Followed(voice, place, obj, offset, near, far, _nowMs + (uint)(lengthMs > 0 ? lengthMs : 0)));
        return voice;
    }

    /// <summary>The far radius a creature's speech is given by its model: -1 (heard at any distance, panned only) for the big ones, else 0 (the default far radius).</summary>
    // orig: Audio__WavePlay_Ex_ (audioc.c); type 7
    // C: the creature's model word (+0x114) against the list the original holds: 0x13, 0x21 to 0x25, 0x35, 0x37, 0x39, 0x3B, 0x3E, 0x47, 0x49, 0x4B, 0x5D, 0x82
    public static float SpeechFar(short species) => species is 0x13 or (>= 0x21 and <= 0x25) or 0x35 or 0x37 or 0x39 or 0x3B or 0x3E or 0x47 or 0x49 or 0x4B or 0x5D or 0x82 ? -1f : 0f;

    /// <summary>Stops a voice this stage or a caller started.</summary>
    // orig: Audio__WaveStopDup_ (audioc.c)
    public void Stop(int voice)
    {
        _followed.RemoveAll(f => f.Voice == voice);
        cues.Stop(voice);
    }

    /// <summary>
    /// The frame's listener: the camera's position and orientation (its third row is the front). The followed sounds that still sound are levelled again for
    /// it, from their objects' places now; those that ended are forgotten.
    /// </summary>
    // orig: Audio__Update_ (audioc.c); as the original behaves
    // aud_Base the camera's position, aud_Front the orientation's floats 6 to 8, aud_Right 0 to 2 (unused)
    // C: a followed sound whose creature or prop is gone keeps its last levels
    public void Update(Vec3 camera, Mat3 orientation, uint nowMs)
    {
        _listener = new SoundListener(camera, new Vec3(orientation.M20, orientation.M21, orientation.M22));
        _nowMs = nowMs;
        _followed.RemoveAll(f => f.EndsMs <= nowMs);
        foreach (var f in _followed)
        {
            if (Where(f.Place, f.Obj, f.Offset) is { } at)
            {
                var (pan, volume) = SoundPlacement.Levels(_listener, at, f.Near, f.Far);
                cues.Level(f.Voice, volume, pan);
            }
        }
    }

    /// <summary>Forgets every followed sound (a level or the world left).</summary>
    public void Clear() => _followed.Clear();

    // the place of a sound: its object's plus the offset, or the point itself
    private Vec3? Where(SoundPlace place, int obj, Vec3 offset) => place switch
    {
        SoundPlace.None or SoundPlace.Speech => new Vec3(0f, 0f, 0f),
        SoundPlace.Creature or SoundPlace.Effect or SoundPlace.Missile or SoundPlace.CreatureSpeech or SoundPlace.Prop =>
            placeOf(place, obj) is { } o ? new Vec3((float)((double)o.X + offset.X), (float)((double)o.Y + offset.Y), (float)((double)o.Z + offset.Z)) : null,
        _ => offset,
    };

    // orig: Audio__Wave2DStart_Ex_ (audioc.c); its radii by type: none, a flat point and placeless speech have no far radius
    private static (float Near, float Far) Radii(SoundPlace place, float extra) => place switch
    {
        SoundPlace.None or SoundPlace.FlatPoint or SoundPlace.Speech => (Near, 0f),
        SoundPlace.Bell => (BellNear, BellFar),
        SoundPlace.Ambient => (Near, AmbientFar),
        SoundPlace.Prop => (PropNear, extra),
        SoundPlace.CreatureSpeech => (Near, extra != 0f ? extra : Far),
        _ => (Near, Far),
    };

    /// <summary>Which of the player's volumes a sound of a place is heard at (the original adds that slider's level to the sound's).</summary>
    // orig: Audio__SetPanANDVolume_ (audioc.c); its category table by type
    public static CueVolume Heard(SoundPlace place) => place switch
    {
        SoundPlace.None => CueVolume.Interface,
        SoundPlace.Bell or SoundPlace.Ambient => CueVolume.Ambient,
        SoundPlace.CreatureSpeech or SoundPlace.Speech => CueVolume.Speech,
        _ => CueVolume.Effect,
    };

    // new: one followed sound
    private sealed record Followed(int Voice, SoundPlace Place, int Obj, Vec3 Offset, float Near, float Far, uint EndsMs);
}
