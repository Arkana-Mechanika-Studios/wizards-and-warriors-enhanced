using WW.Host.Common.Audio;
using WW.HostApi;
using WW.Runner.Menus;

namespace WW.Host.Common;

/// <summary>The game's sound as the loops use it: a frame's sound requests and the music request played, a movie's sound track streamed, everything stopped, the volumes changed.</summary>
// new: no original counterpart; the seam between the host-neutral loops and a host's sound device
internal interface IGameSound : IDisposable
{
    /// <summary>Plays a frame's sounds and the music request; between frames (a menu) it keeps the device fed.</summary>
    void Play(in SoundFrame frame, in MusicRequest music = default);

    /// <summary>The volumes of the settings, live.</summary>
    void Use(SoundSettings settings);

    /// <summary>A movie's sound track starts to play from its queue (null: it ends, whatever is still queued).</summary>
    void Stream(StreamedSound? sound);

    /// <summary>Stops every sound (the walk ended); the device stays open.</summary>
    void Silence();
}
