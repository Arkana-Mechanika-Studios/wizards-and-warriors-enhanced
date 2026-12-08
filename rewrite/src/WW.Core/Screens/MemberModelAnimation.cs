using WW.Core.Characters;

namespace WW.Core.Screens;

/// <summary>
/// A party member's model as the sheet's left box and the creation screen animate it: its idle set, and now and then a gesture by its role and hand; 16 frames
/// a second. While the idle set plays, each check draws one number of 50 from the generator it is given (the game's in the sheet). The original checks once a
/// redraw; here a check is due each <see cref="RedrawPace.RedrawMs"/> of the frames' time, at most one a call, so the gestures do not follow the display's refresh.
/// </summary>
/// <param name="sets">The model's animation sets (its sequence table: each set's first and last frame).</param>
/// <param name="random">The generator the idle check draws from.</param>
// orig: PCMLoadModel_, PCMAnimCheck_, PCMAnimate_ (pcmodel.c); as the original behaves
// C: PCMLoadModel_ starts the idle set 47 (gPCModelASET) at its first frame (the object's +0x20), no next set (gPCModelNSET -1) and the time 0 (gPCModelATime)
public sealed class MemberModelAnimation(IReadOnlyList<(int First, int Last)> sets, GameRandom random)
{
    /// <summary>The idle set.</summary>
    public const int IdleSet = 47;

    private const int MsPerFrame = 62, GestureDraw = 50, GestureHit = 21, NoSet = -1, BareHand = 56;
    private const int ArmedGesture = 110, BareGesture = 91, PlainGesture = 50;

    private int _set = IdleSet, _nextSet = NoSet, _time, _frame = FirstOf(sets, IdleSet);
    private readonly RedrawPace _checks = new();          // the idle check's pace: due at the first call, then each RedrawMs

    /// <summary>The model's frame now.</summary>
    public int Frame => _frame;

    /// <summary>A set's first frame (0 for a set the table does not have).</summary>
    public static int FirstOf(IReadOnlyList<(int First, int Last)> sets, int set) => set < sets.Count ? sets[set].First : 0;

    /// <summary>
    /// Moves the animation on by <paramref name="ms"/>; while idle and a check is due, one draw in 50 picks a gesture by the member's role and hand. True when a
    /// frame was stepped.
    /// </summary>
    /// <param name="member">The member shown (<c>PCPtr</c>): its role (+0x1C) and its readied hand (+0x1CCC).</param>
    /// <param name="ms">The frame's time (<c>g_frameMS</c>).</param>
    // orig: PCMAnimCheck_ (pcmodel.c); called with 1: Random_(50) == 21 while set 47 plays picks 110 for roles 1, 2 and 11 with something in hand,
    // 91 for roles 10, 9 and 13 bare handed, else 50; the time is the frame's ms, a frame each 62 ms; the check paced by time (original-register.md 8.20)
    public bool Advance(PartyMember member, int ms)
    {
        _checks.Pass(ms);
        if (_checks.Take(most: 1) > 0 && _set == IdleSet && random.Next(GestureDraw) == GestureHit)
        {
            var armed = member.Ready[0] != BareHand;
            _nextSet = member.ClassCode is 1 or 2 or 11 && armed ? ArmedGesture : member.ClassCode is 10 or 9 or 13 && !armed ? BareGesture : PlainGesture;
        }
        _time += ms;
        var steps = _time / MsPerFrame;
        _time -= steps * MsPerFrame;
        for (var i = 0; i < steps; i++)
        {
            Step();
        }
        return steps > 0;
    }

    // a frame on; past the set's last the next set (a gesture, then the idle set again) from its first
    // orig: PCMAnimate_ (pcmodel.c); as the original behaves
    private void Step()
    {
        _frame++;
        if (_set < sets.Count && sets[_set].Last < _frame)
        {
            if (_nextSet != NoSet)
            {
                _set = _nextSet;
                _nextSet = _nextSet == IdleSet ? NoSet : IdleSet;
            }
            _frame = FirstOf(sets, _set);
        }
    }
}
