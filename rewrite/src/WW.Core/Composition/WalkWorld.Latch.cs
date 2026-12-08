namespace WW.Core.Composition;

// new: WalkWorld's grabbing of props and bodies (PropLatch): the members' requests from their orders, and the let-go the member's turn, the fight, the
// marching order and the drag ask for
public sealed partial class WalkWorld
{
    /// <summary>The members' grabbing of props and bodies and their letting go (<c>gPCLatchProp</c>).</summary>
    public PropLatch Latches { get; private set; } = null!;

    // the latch over the walk's world (the members' lines name the prop by its type record, a creature by MyName_); the member seams, now letting go
    private WalkMemberSeams WithLatches(WalkMemberSeams memberSeams)
    {
        Latches = new PropLatch(_roster, World, Motion, Controls, new LatchSeams(this));
        memberSeams.LatchLetGo = FightSeams.LatchLetGo = _partySeams.LatchLetGo = Latches.LetGo;
        if (Clicks is { } clicks)
        {
            clicks.Latch = (member, target) => Latches.Request(member, (int)target);
        }
        return memberSeams;
    }

    // orig: OpLatchProp_ (combat.c); its strcpy_ of Prop[gTerrObjData[n]] or MyName_, and NetMsg_PCTALK_
    private sealed class LatchSeams(WalkWorld w) : IPropLatchSeams
    {
        public string PropName(int slot) => w._start.Props.TryGetValue(slot, out var prop) ? prop.Name : string.Empty;

        public string CreatureName(int mon) => w.MyName(mon);

        public void Talk(int member, int line, string text) => w.MemberTalk(member, line, text);
    }
}
