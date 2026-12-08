using WW.Core.PartyMovement;
using WW.Core.Sound;

namespace WW.Core.Composition;

/// <summary>The walk's answers to a member's request to get on or off a mount (<see cref="MountRequest"/>).</summary>
// new: the composition of OpMount_ (combat.c) over the walk
public sealed class WalkMountRequestSeams(WalkWorld w, WalkDeedSeams deeds) : IMountRequestSeams
{
    /// <summary>The riders' lines said, oldest first: the member, the line, the text for its <c>%s</c>.</summary>
    public List<(int Member, int Line, string Text)> Lines { get; } = [];

    /// <inheritdoc/>
    // orig: DismountRider_ (combat.c); C# (KillBookkeeping.Dismount), with 1 and 0: the walk ended, not forced
    public void Dismount(int rider, int mount) => w.Deeds.Bookkeeping.Dismount(rider, mount, endWalk: true, forced: false);

    /// <inheritdoc/>
    // orig: AddPCToMount_ (pcmounts.c); C# (WalkDeedSeams.AddToMount)
    public int AddToMount(int rider, int mount) => deeds.AddToMount(rider, mount);

    /// <inheritdoc/>
    // orig: MountRiderAdjust_ (combat.c); C# (WalkDeedSeams.AdjustRider)
    public void AdjustRider(int rider, int mount) => deeds.AdjustRider(rider, mount);

    /// <inheritdoc/>
    // orig: EndWalk_ (monster.c); C# (WalkDeedSeams.EndWalk)
    public void EndWalk(int creature) => deeds.EndWalk(creature);

    /// <inheritdoc/>
    // orig: NetMsg_SFX_Ex_ (network.c); at the creature (type 1), no offset
    public void Sound(int sound, int mount) => w.Sounds.Play(sound, SoundPlace.Creature, mount, default);

    /// <inheritdoc/>
    /// <remarks>The line is noted in <see cref="Lines"/> and said.</remarks>
    // orig: NetMsg_PCTALK_ (network.c); C# (WalkWorld.MemberTalk)
    public void Talk(int member, int line, string text)
    {
        Lines.Add((member, line, text));
        w.MemberTalk(member, line, text);
    }

    /// <inheritdoc/>
    // orig: MyName_ (combat.c); C# (WalkMessages' text)
    public string Name(int creature) => w.Messages?.Text.MyName(creature) ?? string.Empty;
}
