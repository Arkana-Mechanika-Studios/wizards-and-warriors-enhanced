using WW.Core.Sound;
using WW.HostApi;

namespace WW.Runner;

/// <summary>
/// Turns a frame's <see cref="SoundCue"/>s into the plain <see cref="SoundFrame"/> a host plays: the requests and the speech files' paths in pinned arrays, valid
/// until the next frame. A sound of the sound list travels by its number (<see cref="Assets.SoundAssets"/> finds its file).
/// </summary>
// new: the runner's half of the sound interface
public sealed unsafe class SoundFrameBuffer
{
    private const int MostRequests = 256, MostPathText = 16384;
    private readonly SoundRequest[] _requests = GC.AllocateArray<SoundRequest>(MostRequests, pinned: true);
    private readonly char[] _paths = GC.AllocateArray<char>(MostPathText, pinned: true);

    /// <summary>The frame of these cues (the arrays are pinned for this object's life; the addresses stay valid after the call). Cues past the buffer's room are dropped.</summary>
    public SoundFrame Frame(IReadOnlyList<SoundCue> cues)
    {
        var count = 0;
        var used = 0;
        foreach (var cue in cues)
        {
            if (count == _requests.Length)
            {
                break;
            }
            var path = cue.Action == CueAction.Play ? cue.SpeechFile ?? "" : "";
            var length = path.Length <= _paths.Length - used ? path.Length : 0;
            path.AsSpan(0, length).CopyTo(_paths.AsSpan(used));
            _requests[count++] = new SoundRequest((SoundAction)(byte)cue.Action, cue.Voice, cue.Sound, (SoundKind)(byte)cue.Heard, cue.Volume, cue.Pan, cue.Looping,
                used, length);
            used += length;
        }
        if (count == 0)
        {
            return default;
        }
        fixed (SoundRequest* first = _requests)
        fixed (char* chars = _paths)
        {
            return new SoundFrame(first, count, chars, used);
        }
    }
}
