using System.Buffers.Binary;
using System.Numerics;

namespace WW.Content.Movies;

/// <summary>
/// The Bink 1 audio decoder for one sound track, in the format's RDFT variant (the only one the game's movies use): a packet is blocks of spectrum
/// coefficients, quantised per band of hearing; each block's inverse transform gives samples whose start is cross-faded with the block before. A stereo
/// track is coded as one stream of its two channels' samples in turn, so the samples come out interleaved. Packets must be decoded in the movie's order.
/// The samples are the player's: rounded to 16 bits before the cross-fade, which is in whole numbers; a track marked 8-bit is cut to its high 8 bits.
/// </summary>
// orig: BinkVid_Play_ (BinkVid.c); the C: lets RAD's player decode and play the track chosen by BinkSetSoundTrack; the coding is the public
// C: Bink audio description's (bands from 25 critical frequencies, 29-bit floats, run lengths); the transform's sign and scale are the player's samples'
public sealed class BinkAudio
{
    private const int QuantiserCount = 96;
    private const double QuantiserStep = 0.0664;        // a quantiser index is a power of ten in these steps
    private const int OverlapShare = 16;
    private readonly string _what;
    private readonly int _length;
    private readonly int _overlap;
    private readonly int _overlapBits;
    private readonly int[] _bandEdges;
    private readonly double[] _quantisers = new double[QuantiserCount];
    private readonly double _scale;
    private readonly double[] _real, _imaginary, _cos, _sin;
    private readonly short[] _block, _tail;
    private readonly int _keptBits;
    private bool _first = true;

    /// <summary>A decoder for the track <paramref name="track"/> of the movie called <paramref name="what"/> in messages.</summary>
    public BinkAudio(BinkTrack track, string what)
    {
        _what = what;
        Channels = track.Channels;
        SampleRate = track.SampleRate;
        _keptBits = track.SixteenBit ? ~0 : ~0xFF;
        // the stream of interleaved samples has the channels' rate together, and a transform as many times longer
        var codedRate = track.SampleRate * Channels;
        _length = (track.SampleRate < 22050 ? 512 : track.SampleRate < 44100 ? 1024 : 2048) * Channels;
        _overlap = _length / OverlapShare;
        _overlapBits = BitOperations.Log2((uint)_overlap);
        var half = (codedRate + 1) / 2;
        var bands = 1 + CriticalFrequencies.ToArray().Count(f => f < half);
        _bandEdges = new int[bands + 1];
        _bandEdges[0] = 2;
        for (var i = 1; i < bands; i++)
        {
            _bandEdges[i] = (CriticalFrequencies[i - 1] * _length / half) & ~1;
        }
        _bandEdges[bands] = _length;
        _scale = 1 / Math.Sqrt(_length);
        for (var i = 0; i < QuantiserCount; i++)
        {
            _quantisers[i] = Math.Pow(10, i * QuantiserStep) * _scale;
        }
        (_real, _imaginary, _block, _tail) = (new double[_length], new double[_length], new short[_length], new short[_overlap]);
        (_cos, _sin) = (new double[_length / 2], new double[_length / 2]);
        for (var i = 0; i < _length / 2; i++)
        {
            (_sin[i], _cos[i]) = Math.SinCos(-2 * Math.PI * i / _length);
        }
    }

    /// <summary>How many channels the samples interleave.</summary>
    public int Channels { get; }

    /// <summary>Samples a second, per channel.</summary>
    public int SampleRate { get; }

    /// <summary>
    /// Decodes one frame's sound packet (empty: no sound in that frame) into 16-bit samples, the channels in turn: as many as the packet says it holds.
    /// </summary>
    /// <exception cref="ContentFormatException">The packet is damaged or cut short.</exception>
    public short[] Decode(ReadOnlySpan<byte> packet)
    {
        if (packet.Length < 4)
        {
            return [];
        }
        var samples = new short[BinaryPrimitives.ReadInt32LittleEndian(packet) / 2];
        var bits = new BinkBits(packet[4..], _what);
        var block = _length - _overlap;
        for (var at = 0; at < samples.Length; at += block)
        {
            ReadBlock(ref bits);
            Transform();
            for (var i = 0; i < _length; i++)
            {
                _block[i] = (short)Math.Clamp(Math.Round(_real[i], MidpointRounding.AwayFromZero), short.MinValue, short.MaxValue);
            }
            if (!_first)
            {
                for (var i = 0; i < _overlap; i++)
                {
                    _block[i] = (short)(((_tail[i] * (_overlap - i)) >> _overlapBits) + ((_block[i] * i) >> _overlapBits));
                }
            }
            _first = false;
            Array.Copy(_block, block, _tail, 0, _overlap);
            for (var i = 0; i < Math.Min(block, samples.Length - at); i++)
            {
                samples[at + i] = (short)(_block[i] & _keptBits);
            }
        }
        return samples;
    }

    /// <summary>The 25 edges of the bands of hearing, in Hz (the format's table).</summary>
    private static ReadOnlySpan<int> CriticalFrequencies =>
        [100, 200, 300, 400, 510, 630, 770, 920, 1080, 1270, 1480, 1720, 2000, 2320, 2700, 3150, 3700, 4400, 5300, 6400, 7700, 9500, 12000, 15500, 24500];

    /// <summary>The lengths, in eights of coefficients, a group of one bit width can have (the format's table).</summary>
    private static ReadOnlySpan<byte> GroupLengths => [2, 3, 4, 5, 6, 8, 9, 10, 11, 12, 13, 14, 15, 16, 32, 64];

    // a block's spectrum into _real (the real part at frequency k) and _imaginary: two floats (frequency 0 and the highest), each band's quantiser, then
    // groups of coefficients of one bit width (real and imaginary parts in turn), each not 0 followed by its sign
    private void ReadBlock(ref BinkBits bits)
    {
        Span<double> coefficients = stackalloc double[_length];
        coefficients[0] = ReadFloat(ref bits) * _scale;
        coefficients[1] = ReadFloat(ref bits) * _scale;
        Span<double> quantisers = stackalloc double[_bandEdges.Length - 1];
        for (var band = 0; band < quantisers.Length; band++)
        {
            quantisers[band] = _quantisers[Math.Min((int)bits.Read(8), QuantiserCount - 1)];
        }
        var (next, quantiser) = (0, quantisers[0]);
        for (var i = 2; i < _length;)
        {
            var end = Math.Min(i + (8 * (bits.ReadBit() ? GroupLengths[(int)bits.Read(4)] : 1)), _length);
            var width = (int)bits.Read(4);
            for (; i < end; i++)
            {
                while (_bandEdges[next] <= i)
                {
                    quantiser = quantisers[next++];
                }
                var value = width == 0 ? 0 : (int)bits.Read(width);
                coefficients[i] = value != 0 && bits.ReadBit() ? -quantiser * value : quantiser * value;
            }
        }
        bits.AlignToWord();
        // the whole spectrum of a real signal: frequency N - k mirrors k
        var half = _length / 2;
        (_real[0], _imaginary[0], _real[half], _imaginary[half]) = (coefficients[0], 0, coefficients[1], 0);
        for (var k = 1; k < half; k++)
        {
            (_real[k], _imaginary[k]) = (coefficients[2 * k], coefficients[(2 * k) + 1]);
            (_real[_length - k], _imaginary[_length - k]) = (_real[k], -_imaginary[k]);
        }
    }

    // a 29-bit float: 5 bits of exponent, 23 of mantissa, a sign
    private static double ReadFloat(ref BinkBits bits)
    {
        var exponent = (int)bits.Read(5);
        var value = Math.ScaleB(bits.Read(23), exponent - 23);
        return bits.ReadBit() ? -value : value;
    }

    // the spectrum to samples, in place (the samples in _real): a radix-2 transform, sample n = the sum over k of spectrum[k] * e^(-2 pi i k n / N)
    private void Transform()
    {
        for (int i = 1, j = 0; i < _length; i++)
        {
            var bit = _length >> 1;
            for (; (j & bit) != 0; bit >>= 1)
            {
                j ^= bit;
            }
            j ^= bit;
            if (i < j)
            {
                (_real[i], _real[j], _imaginary[i], _imaginary[j]) = (_real[j], _real[i], _imaginary[j], _imaginary[i]);
            }
        }
        for (var size = 2; size <= _length; size *= 2)
        {
            var (half, stride) = (size / 2, _length / size);
            for (var start = 0; start < _length; start += size)
            {
                for (var k = 0; k < half; k++)
                {
                    var (a, b) = (start + k, start + k + half);
                    var (c, s) = (_cos[k * stride], _sin[k * stride]);
                    var (re, im) = ((_real[b] * c) - (_imaginary[b] * s), (_real[b] * s) + (_imaginary[b] * c));
                    (_real[b], _imaginary[b]) = (_real[a] - re, _imaginary[a] - im);
                    (_real[a], _imaginary[a]) = (_real[a] + re, _imaginary[a] + im);
                }
            }
        }
    }
}
