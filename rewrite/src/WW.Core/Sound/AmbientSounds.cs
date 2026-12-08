namespace WW.Core.Sound;

/// <summary>What the ambient sounds ask outside themselves: to play a sound at a point (the voice it plays on, or a negative value for none), and whether it ended.</summary>
// new: the boundary of the ambient rules towards the sound output
public interface IAmbientSeams
{
    /// <summary>Plays a sound of the sound list once at a point of the world (an ambient sound's radii and volume): the voice, or a negative value.</summary>
    // orig: Audio__WavePlay_Ex_ (audioc.c) seam; type 9, no object, loop 0
    int Play(int sound, Vec3 at);

    /// <summary>Whether the sound last played on a voice has ended (a voice below 0, which never started, has).</summary>
    // orig: CheckAmbient_ (d6spoke.c) seam; the status STOP or LOST, or one that cannot be read, is "ended"
    bool Ended(int sound, int voice);
}

/// <summary>What the ambient sounds read of the world in a frame.</summary>
/// <param name="FrameMs">The frame's length (<c>g_frameMS</c>).</param>
/// <param name="Phase">The time of day's sound phase, 0 dawn to 5 night (<c>ambSound</c>, set with the sky's colour).</param>
/// <param name="Spoke">The world's spoke (<c>gSpokeNumber</c>).</param>
/// <param name="InDungeon">The party is in a dungeon level (<c>gBspLevelNum</c> is not -1).</param>
/// <param name="Camera">The camera's position.</param>
// new: the inputs of PlayAmbients_ as plain data
public readonly record struct AmbientFrame(int FrameMs, int Phase, int Spoke, bool InDungeon, Vec3 Camera);

/// <summary>
/// The ambient sounds: two slots, each with a clock that, when the frame runs it out, is set again to 3 to 6 seconds; then, if the slot's last sound has ended, a
/// new one is picked (by the time of day outdoors, by the spoke in a dungeon) and played at a point some way off the camera (each axis 6,144 to 11,520 further;
/// a cave's drips 3,072 to 5,376). Nothing plays with the sounds off or under water. Its draws are its own generator's: the original's oracle forks them off the
/// game's, so they never touch the game's sequence.
/// </summary>
// orig: PlayAmbients_, PlayAmbientsBSP_, CheckAmbient_ (d6spoke.c); as the original behaves
public sealed class AmbientSounds(GameRandom random, IAmbientSeams seams)
{
    // orig: _ambD1Sfx, _ambD2Sfx, _ambC1Sfx, _ambT1Sfx, _ambN1Sfx (d6spoke.c); the image's values
    private static ReadOnlySpan<int> DungeonA => [37, 38, 617, 618, 41, 628];
    private static ReadOnlySpan<int> DungeonB => [39, 40, 619, 620, 621, 629];
    private static ReadOnlySpan<int> Cave => [41, 626, 627, 628, 629];
    private static ReadOnlySpan<int> Tomb => [622, 623, 624, 625];
    private static ReadOnlySpan<int> Night => [34, 34, 35, 35, 626, 36, 615];
    // orig: _ambTime (d6spoke.c), _gLastAmbient (d6spoke.c); the slots' first clocks 0, sounds -1, voices 0
    // the offsets' steps 768, bases 6144 (3072 near)
    private const int Waits = 3000, NoSound = -1, Grass = 30, Birds = 27, NightBird = 32, Rook = 31, Crow = 612, Fly = 613, Bird = 29, OtherBird = 616, Drip = 628;
    private const double Spacing = 768.0, Far = 6144.0, Near = 3072.0;

    /// <summary>Slot A's clock (<c>ambTime</c>), its last sound (<c>gLastAmbient</c>) and voice (<c>gLastAmbDup</c>).</summary>
    public int ClockA { get; set; }

    /// <summary>Slot A's last sound, -1 none.</summary>
    public int LastA { get; set; } = NoSound;

    /// <summary>Slot A's last voice.</summary>
    public int VoiceA { get; set; }

    /// <summary>Slot B's clock (<c>ambTimeTwo</c>).</summary>
    public int ClockB { get; set; }

    /// <summary>Slot B's last sound (<c>gLastAmbientTwo</c>), -1 none.</summary>
    public int LastB { get; set; } = NoSound;

    /// <summary>Slot B's last voice (<c>gLastAmbTwoDup</c>).</summary>
    public int VoiceB { get; set; }

    /// <summary>A frame of the ambient sounds; <paramref name="on"/> the player's ambient option (<c>gAmbientSounds</c>), <paramref name="underwater"/> the party's.</summary>
    // orig: PlayAmbients_ (d6spoke.c); as the original behaves
    // C: an outdoor phase beyond 5 picks nothing and plays the slot's last sound again
    public void Step(in AmbientFrame frame, bool on, bool underwater)
    {
        if (!on || underwater)
        {
            return;
        }
        if (frame.InDungeon)
        {
            StepDungeon(frame);
            return;
        }
        if (DueA(frame.FrameMs) && Ended(LastA, VoiceA))
        {
            LastA = frame.Phase switch
            {
                0 or 1 or 4 => Grass,
                2 or 3 => Birds + random.Next(2),
                5 => NightBird + random.Next(2),
                _ => LastA,
            };
            VoiceA = seams.Play(LastA, Around(frame.Camera, Far));
        }
        if (DueB(frame.FrameMs) && Ended(LastB, VoiceB))
        {
            var swampy = frame.Spoke is 3 or 11;
            LastB = frame.Phase switch
            {
                0 or 1 or 4 => swampy && random.Next(5) == 0 ? Fly + (random.Next(3) == 0 ? 1 : 0) : random.Next(2) != 0 ? Rook : Crow,
                2 or 3 => swampy && random.Next(5) == 0 ? Fly + (random.Next(2) == 0 ? 1 : 0) : random.Next(2) != 0 ? Bird : OtherBird,
                5 => Night[random.Next(7)],
                _ => LastB,
            };
            VoiceB = seams.Play(LastB, Around(frame.Camera, Far));
        }
    }

    // orig: PlayAmbientsBSP_ (d6spoke.c); as the original behaves
    // C: slot B draws its three offsets before its pick; a cave's drip draws three nearer ones after it, in their place
    private void StepDungeon(in AmbientFrame frame)
    {
        var cave = frame.Spoke is 5 or 6 or 7;
        if (DueA(frame.FrameMs) && Ended(LastA, VoiceA))
        {
            LastA = cave ? Cave[random.Next(5)]
                : frame.Spoke is 2 or 8 or 12 && random.Next(10) == 0 ? Tomb[random.Next(4)]
                : DungeonA[random.Next(6)];
            VoiceA = seams.Play(LastA, Around(frame.Camera, Far));
        }
        if (DueB(frame.FrameMs) && Ended(LastB, VoiceB))
        {
            var offset = Offsets(8, Far);
            if (cave && random.Next(2) != 0)
            {
                LastB = Drip + random.Next(2);
                offset = Offsets(4, Near);
            }
            else
            {
                LastB = DungeonB[random.Next(6)];
            }
            VoiceB = seams.Play(LastB, Plus(frame.Camera, offset));
        }
    }

    // a slot's clock: run down by the frame, or (when the frame runs it out) set again to 3,000 to 5,999 and the slot due
    private bool DueA(int frameMs)
    {
        (var due, ClockA) = Run(ClockA, frameMs);
        return due;
    }

    private bool DueB(int frameMs)
    {
        (var due, ClockB) = Run(ClockB, frameMs);
        return due;
    }

    private (bool Due, int Clock) Run(int clock, int frameMs) => clock > frameMs ? (false, clock - frameMs) : (true, Waits + random.Next(Waits));

    private bool Ended(int sound, int voice) => sound == NoSound || seams.Ended(sound, voice);

    private Vec3 Around(Vec3 camera, double basis) => Plus(camera, Offsets(8, basis));

    // three offsets, x then y then z: a draw of steps of 768 from the basis, each rounded to a float
    private Vec3 Offsets(int steps, double basis)
    {
        var x = (float)(random.Next(steps) * Spacing + basis);
        var y = (float)(random.Next(steps) * Spacing + basis);
        var z = (float)(random.Next(steps) * Spacing + basis);
        return new Vec3(x, y, z);
    }

    // the camera plus the offsets, each sum rounded to a float
    private static Vec3 Plus(Vec3 a, Vec3 b) => new((float)((double)a.X + b.X), (float)((double)a.Y + b.Y), (float)((double)a.Z + b.Z));
}
