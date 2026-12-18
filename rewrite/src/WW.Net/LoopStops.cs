using WW.HostApi;

namespace WW.Net;

// new: a skipped picture can contain the only stop for a looping voice. Keep only the
// loops the listener heard, so a late stop cannot silence a newer use of the same voice.
internal sealed class LoopStops
{
    private readonly Dictionary<int, uint> _loops = [];
    private uint? _music;
    private readonly List<SoundRequest> _stops = [];
    private bool _stopMusic;

    internal void Played(in FrameOutput output, uint sequence)
    {
        foreach (var request in output.Sounds.RequestSpan)
        {
            switch (request.Action)
            {
                case SoundAction.Play when request.Looping && request.Voice != 0:
                    _loops[request.Voice] = sequence;
                    break;
                case SoundAction.Play or SoundAction.Stop:
                    _loops.Remove(request.Voice);
                    break;
                case SoundAction.StopAll:
                    _loops.Clear();
                    break;
            }
        }
        if (output.Music.Action != MusicAction.None)
        {
            _music = output.Music.Action == MusicAction.Play ? sequence : null;
        }
    }

    // A replacement also ends the old sound. Never replay a missed start or a one-shot effect.
    internal void Missed(in FrameOutput output, uint sequence)
    {
        foreach (var request in output.Sounds.RequestSpan)
        {
            if (request.Action == SoundAction.StopAll)
            {
                foreach (var voice in _loops.Keys.ToArray())
                {
                    Stop(voice, sequence);
                }
            }
            else if (request.Action is SoundAction.Stop or SoundAction.Play)
            {
                Stop(request.Voice, sequence);
            }
        }
        if (output.Music.Action != MusicAction.None && _music < sequence)
        {
            _music = null;
            _stopMusic = true;
        }
    }

    private void Stop(int voice, uint sequence)
    {
        if (_loops.TryGetValue(voice, out var start) && start < sequence)
        {
            _loops.Remove(voice);
            _stops.Add(new SoundRequest(SoundAction.Stop, voice, 0, default, 0, 0, false, 0, 0));
        }
    }

    // Stops precede the next picture's commands. Its own music command already replaces the track.
    internal MusicRequest TakeMusic(MusicRequest current = default)
    {
        var stop = _stopMusic && current.Action == MusicAction.None;
        _stopMusic = false;
        return stop ? new MusicRequest(MusicAction.Stop, 0) : current;
    }

    internal SoundRequest[] TakeStops()
    {
        var stops = _stops.ToArray();
        _stops.Clear();
        return stops;
    }

    internal unsafe void PlayLate(NetGuest.PlayAudio play)
    {
        if (_stops.Count == 0 && !_stopMusic)
        {
            return;
        }
        var stops = TakeStops();
        fixed (SoundRequest* requests = stops)
        {
            play(new SoundFrame(requests, stops.Length, null, 0), TakeMusic());
        }
    }
}
