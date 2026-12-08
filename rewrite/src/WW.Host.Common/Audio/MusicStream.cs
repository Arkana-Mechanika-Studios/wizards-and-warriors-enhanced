using NLayer;

namespace WW.Host.Common.Audio;

/// <summary>
/// One music track playing once: an MP3 file decoded a piece at a time as the mixer asks for it (never the whole file up front), resampled from the file's rate to
/// the output's by linear interpolation, mono or stereo to stereo, at a gain. The compressed file is held in memory; the decoder keeps only the piece in hand.
/// <see cref="Ended"/> once the last sample has been mixed. A file that is not MPEG audio ends at once (<see cref="Open"/> gives null).
/// </summary>
// new: the original streams the file through the Miles Sound System (AIL_open_stream_, AIL_set_stream_loop_count_ 1: once); the decoding is NLayer's
// orig: MP3Play_NewStream_ (MP3Play.c)
public sealed class MusicStream : IDisposable
{
    /// <summary>Sample frames decoded at a time.</summary>
    public const int PieceFrames = 4096;

    private readonly MpegFile _file;
    private readonly int _channels;
    private readonly float[] _piece;
    private float[] _frames = new float[(PieceFrames + 1) * 2];     // stereo frames in hand; frame 0 is the last of the piece before
    private int _count;                                             // frames in hand
    private double _position;                                       // where the next output frame falls, in frames in hand

    private MusicStream(MpegFile file)
    {
        _file = file;
        _channels = Math.Clamp(file.Channels, 1, 2);
        _piece = new float[PieceFrames * file.Channels];
        SampleRate = file.SampleRate;
    }

    /// <summary>The file's samples a second.</summary>
    public int SampleRate { get; }

    /// <summary>Every sample has been mixed (or the file had none).</summary>
    public bool Ended { get; private set; }

    /// <summary>A stream of an MP3 file's bytes, or null when they are not MPEG audio the decoder takes.</summary>
    public static MusicStream? Open(byte[] mp3)
    {
        try
        {
            var file = new MpegFile(new MemoryStream(mp3, writable: false));
            if (file.SampleRate <= 0 || file.Channels <= 0)
            {
                file.Dispose();
                return null;
            }
            return new MusicStream(file);
        }
        catch (Exception e) when (e is not OutOfMemoryException)        // the decoder refuses the bytes
        {
            return null;
        }
    }

    /// <summary>Adds the next <c>stereo.Length / 2</c> frames at <paramref name="outputRate"/>, times <paramref name="gain"/>, into <paramref name="stereo"/>.</summary>
    public void MixInto(Span<float> stereo, int outputRate, float gain)
    {
        var step = (double)SampleRate / outputRate;
        for (var i = 0; i + 1 < stereo.Length && !Ended; i += 2)
        {
            while (_position + 1 >= _count && !Ended)
            {
                Refill();
            }
            if (Ended)
            {
                return;
            }
            var at = (int)_position;
            var t = (float)(_position - at);
            stereo[i] += ((_frames[at * 2] * (1 - t)) + (_frames[(at + 1) * 2] * t)) * gain;
            stereo[i + 1] += ((_frames[(at * 2) + 1] * (1 - t)) + (_frames[((at + 1) * 2) + 1] * t)) * gain;
            _position += step;
        }
    }

    // the next piece after the last frame in hand (kept as frame 0, the interpolation's left side); the end of the file ends the stream
    private void Refill()
    {
        var keep = _count > 0 ? 1 : 0;
        if (keep == 1)
        {
            var last = Math.Min((int)_position, _count - 1);
            (_frames[0], _frames[1]) = (_frames[last * 2], _frames[(last * 2) + 1]);
            _position -= last;
        }
        int read;
        try
        {
            read = _file.ReadSamples(_piece, 0, _piece.Length) / _file.Channels;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            read = 0;                                               // a damaged file ends where it breaks
        }
        if (read <= 0)
        {
            Ended = true;
            return;
        }
        if (_frames.Length < (keep + read) * 2)
        {
            Array.Resize(ref _frames, (keep + read) * 2);
        }
        for (var f = 0; f < read; f++)
        {
            var left = _piece[f * _file.Channels];
            var right = _channels == 2 ? _piece[(f * _file.Channels) + 1] : left;
            (_frames[(keep + f) * 2], _frames[((keep + f) * 2) + 1]) = (left, right);
        }
        _count = keep + read;
    }

    /// <summary>Closes the decoder.</summary>
    public void Dispose() => _file.Dispose();
}
