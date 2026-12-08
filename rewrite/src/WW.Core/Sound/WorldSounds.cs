namespace WW.Core.Sound;

/// <summary>
/// The world's sounds in one place: the rules' requests (a creature's, a point's, an object's, an interface sound in the world), the placed sounds followed from
/// frame to frame (<see cref="SoundStage"/>) and the ambient sounds (<see cref="AmbientSounds"/>, on a generator of their own). The world's seams call it; it only
/// leaves cues. A sound plays for its file's length (the constructor's length of a sound, 0 for a sound the game folder does not have: it ends at once).
/// </summary>
// orig: NetMsg_SFX_, NetMsg_SFX_Ex_, ProcMsgSFX_ (network.c); as the original behaves
// C: a request is played where it is made (one player), once (loop 0), with no place for type 0; numbers outside 0 to 1023 are dropped
public sealed class WorldSounds : IAmbientSeams
{
    /// <summary>The ambient generator's seed: the second generator the original's oracle forks the ambient draws to (oracle.c's seed2).</summary>
    public const uint AmbientSeed = 0x2545F491;

    /// <summary>The first of the ambient slots' voices (a cue on a voice from here on is an ambient slot's sound).</summary>
    public const int AmbientVoices = 1 << 24;

    private const int MostSounds = 0x400, Knell = 15;
    private const uint TollGapMs = 1500;
    /// <summary>The bell's place: the tower's top.</summary>
    public static readonly Vec3 BellTower = new(210944f, 32f, 83968f);
    private readonly SoundCues _cues;
    private readonly Func<int, int> _lengthMs;
    private readonly Dictionary<int, uint> _endsMs = [];
    private uint _nowMs;
    private int _nextVoice = AmbientVoices;

    /// <summary>The world's sounds over the frame's cues; <paramref name="placeOf"/> finds a creature's, an effect's, a missile's or a prop's place (null: gone).</summary>
    public WorldSounds(SoundCues cues, Func<SoundPlace, int, Vec3?> placeOf, Func<int, int> lengthMs)
    {
        _cues = cues;
        _lengthMs = lengthMs;
        Stage = new SoundStage(cues, placeOf, lengthMs);
        Ambient = new AmbientSounds(Forked, this);
    }

    /// <summary>The second generator: the draws the original's oracle forks off the game's, the
    /// ambient sounds' and the particle emitters'.</summary>
    // orig: PlayAmbients_ (d6spoke.c), jp_HandleEmitter_ (jhp_part.c); their Random_ calls, which the oracle build forks onto seed2
    public GameRandom Forked { get; } = new(AmbientSeed);

    /// <summary>The placed sounds.</summary>
    public SoundStage Stage { get; }

    /// <summary>The ambient sounds.</summary>
    public AmbientSounds Ambient { get; }

    /// <summary>A sound of the sound list with no place (an interface sound made in the world).</summary>
    // orig: NetMsg_SFX_ (network.c)
    public void Play(int sound)
    {
        if (sound is >= 0 and < MostSounds)
        {
            _cues.Play(sound);
        }
    }

    /// <summary>A sound at a place: a creature's (<paramref name="obj"/> its slot), an effect's, a point's (<paramref name="offset"/> the point).</summary>
    // orig: NetMsg_SFX_Ex_ (network.c)
    public void Play(int sound, SoundPlace place, int obj, Vec3 offset)
    {
        if (sound is >= 0 and < MostSounds)
        {
            Stage.Play(sound, place, obj, offset, extra: place == SoundPlace.Prop ? offset.Z : 0f);
        }
    }

    /// <summary>A creature's sound, from the creature.</summary>
    public void Creature(int sound, int creature) => Play(sound, SoundPlace.Creature, creature, default);

    /// <summary>A sound at a point of the world.</summary>
    public void Point(int sound, Vec3 at) => Play(sound, SoundPlace.Point, -1, at);

    /// <summary>
    /// The frame's listener (the camera's position and orientation) and clock: the followed sounds are levelled again, and a bell still tolling strikes when 1,500
    /// ms have passed since its last stroke (more than 1,500: at exactly 1,500 it waits).
    /// </summary>
    // orig: Audio__Update_ (audioc.c), D6ProcessSpoke_ (d6spoke.c); the listener is the camera
    public void Listen(Vec3 camera, Mat3 orientation, int frameMs)
    {
        _nowMs += (uint)(frameMs > 0 ? frameMs : 0);
        Stage.Update(camera, orientation, _nowMs);
    }

    /// <summary>The frame's ambient sounds, when the player has them on (the original's option is on) and the party is not under water.</summary>
    // orig: PlayAmbients_ (d6spoke.c), D6ProcessSpoke_ (d6spoke.c)
    public void Ambients(in AmbientFrame frame, bool underwater, bool on = true) => Ambient.Step(frame, on, underwater);

    /// <summary>The bell's clock in ms: the game's own time (the frames' milliseconds) plus 1,501, so that a bell that begins at the first frame is as late as the original's clock (the machine's uptime) makes it.</summary>
    // orig: MMClockTicks_ (menu.c) read by TollTheBell_; C: the frames' time stands in for the real-time clock
    public int BellClock => (int)(_nowMs + TollGapMs + 1);

    /// <summary>
    /// One turn of the bell: when more than 1,500 ms have passed since its last stroke, it strikes once from its tower, and one stroke fewer is left. Returns
    /// the strokes still to sound.
    /// </summary>
    /// <param name="strokes">The strokes still to sound.</param>
    /// <param name="lastToll">The time of the last stroke, as the clock counts it (cleared at each new hour); set when a stroke sounds.</param>
    /// <param name="now">The clock's time in ms (<c>MMClockTicks_</c>); the walk's is <see cref="BellClock"/>.</param>
    // orig: TollTheBell_ (d6spoke.c); as the original behaves: MMClockTicks_ against gLastTollTime, 1,500 ms, then NetMsg_SFX_Ex_(15, 6, -1, (210944, 32, 83968))
    public int Toll(int strokes, ref int lastToll, int now)
    {
        if ((uint)(now - lastToll) <= TollGapMs)
        {
            return strokes;
        }
        lastToll = now;
        Play(Knell, SoundPlace.Bell, -1, BellTower);
        return strokes - 1;
    }

    /// <summary>Every sound of the world stops (the level is left).</summary>
    public void StopAll()
    {
        Stage.Clear();
        _endsMs.Clear();
        _cues.StopAll();
    }

    /// <inheritdoc/>
    int IAmbientSeams.Play(int sound, Vec3 at)
    {
        if (sound is < 0 or >= MostSounds)
        {
            return -1;
        }
        var voice = _nextVoice++;
        Stage.Play(sound, SoundPlace.Ambient, -1, at, voice: voice);
        var length = _lengthMs(sound);
        _endsMs[voice] = _nowMs + (uint)(length > 0 ? length : 0);
        return voice;
    }

    /// <inheritdoc/>
    bool IAmbientSeams.Ended(int sound, int voice)
    {
        if (_endsMs.TryGetValue(voice, out var ends) && ends > _nowMs)
        {
            return false;
        }
        _endsMs.Remove(voice);
        return true;
    }
}
