namespace WW.Host.Common.Audio;

/// <summary>
/// A sound that arrives in pieces while it plays (a movie's sound track): 16-bit samples, mono or two channels in turn, queued as they are decoded and
/// mixed from the queue's front, resampled from their rate to the output's by linear interpolation. While the queue is empty it is silent and picks up
/// where it was when samples come.
/// </summary>
// new: the original's movie sound goes from RAD's player straight to its own DirectSound buffer (BinkOpenDirectSound); the queue and the mixing are ours
public sealed class StreamedSound(int sampleRate, int channels)
{
    private short[] _samples = new short[16384];
    private int _first;             // the queue's front, in samples
    private int _end;               // one past its last sample
    private double _fraction;       // where the next output frame falls between the front frame and the one after

    /// <summary>Frames waiting to be mixed.</summary>
    public int QueuedFrames => (_end - _first) / channels;

    /// <summary>Queues samples after those waiting.</summary>
    public void Add(ReadOnlySpan<short> samples)
    {
        if (_end + samples.Length > _samples.Length)
        {
            var waiting = _end - _first;
            var room = _samples.Length < waiting + samples.Length ? new short[Math.Max(_samples.Length * 2, waiting + samples.Length)] : _samples;
            Array.Copy(_samples, _first, room, 0, waiting);
            (_samples, _first, _end) = (room, 0, waiting);
        }
        samples.CopyTo(_samples.AsSpan(_end));
        _end += samples.Length;
    }

    /// <summary>
    /// Adds the next <c>stereo.Length / 2</c> frames at <paramref name="outputRate"/>, times <paramref name="gain"/>, into <paramref name="stereo"/>; where
    /// the queue runs out the rest is left as it is.
    /// </summary>
    public void MixInto(Span<float> stereo, int outputRate, float gain)
    {
        const float Scale = 1f / 32768f;
        var step = (double)sampleRate / outputRate;
        var right = channels - 1;
        for (var i = 0; i + 1 < stereo.Length; i += 2)
        {
            var whole = (int)_fraction;
            (_first, _fraction) = (_first + (whole * channels), _fraction - whole);
            if (_first + (2 * channels) > _end)
            {
                return;         // a frame and the one after it are needed
            }
            var t = (float)_fraction;
            stereo[i] += ((_samples[_first] * (1 - t)) + (_samples[_first + channels] * t)) * Scale * gain;
            stereo[i + 1] += ((_samples[_first + right] * (1 - t)) + (_samples[_first + channels + right] * t)) * Scale * gain;
            _fraction += step;
        }
    }
}
