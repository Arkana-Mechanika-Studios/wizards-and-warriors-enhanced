using WW.Core.Characters;

namespace WW.Core.Composition;

/// <summary>
/// The party's controls that the interface sets and the network's handlers write: each member's ready mode, its data and target, the mode kept aside while a trap is
/// inspected or a member talks, the trap a member inspects, and the disarming lock; and the two flags that redraw the status panel. The action lock
/// (<c>gActionLock</c>) is the party motion's (<see cref="PartyMovement.PartyMotion.ActionLock"/>).
/// </summary>
// orig: _gPCReadyMode, _gPCReadyData, _gPCReadyTarg, _gPCDisarmLock (d6glob.c)
// orig: _gPCInspectBits, _gPCInspectTrap, _gPCInspectID (d6glob.c)
// orig: _gTalkReadyMode, _gTalkReadyData, _gTalkReadyTarg, _gLexiRefresh
// orig: _gLexiClear (d6spoke.c)
public sealed class PartyControls
{
    /// <summary>The inspect ready mode: a member stands over a trap it has examined.</summary>
    public const int InspectMode = 0x24;
    /// <summary>The steal mode (<c>gPCReadyMode</c> 34): its panel shows a theft for a while.</summary>
    public const int StealMode = 0x22;
    /// <summary>The talk ready mode.</summary>
    public const int TalkMode = 0x21;
    /// <summary>The use-item ready mode: the ready data is the pack slot readied.</summary>
    public const int UseItemMode = 0x11;
    /// <summary>The fight ready mode.</summary>
    public const int FightMode = 0x15;
    /// <summary>The ready data of no slot.</summary>
    public const int NoData = -1;

    private const int RefreshBoth = 2, ShownMs = 5000;

    /// <summary>Each member's ready mode (<c>gPCReadyMode</c>).</summary>
    public int[] Modes { get; } = new int[Party.Size];
    /// <summary>Each member's ready data (<c>gPCReadyData</c>): in the use-item mode, the pack slot readied; in the inspect mode, the trap's kind.</summary>
    public int[] Data { get; } = [.. Enumerable.Repeat(NoData, Party.Size)];
    /// <summary>Each member's ready target (<c>gPCReadyTarg</c>).</summary>
    public int[] Targets { get; } = new int[Party.Size];
    /// <summary>Each member's special operation (<c>gPCSpecOpMode</c>), 0 to 4: what the special ready mode does.</summary>
    // orig: _gPCSpecOpMode (d6glob.c)
    public int[] SpecialOperations { get; } = new int[Party.Size];
    /// <summary>Each member's remembered spells, the latest first (<c>gPCSpellMemory</c>, five each), -1 none.</summary>
    // orig: _gPCSpellMemory (d6glob.c); InitSpoke_ (d6spoke.c) sets each to -1, RestoreCurrentGame_ (segwrite.c) reads them
    public int[][] SpellMemory { get; } = [.. Enumerable.Range(0, Party.Size).Select(_ => Enumerable.Repeat(-1, 5).ToArray())];
    /// <summary>Each member's kept spell, the spell ball's choice (<c>gPCKeepSpell</c>), -1 none: no save holds it; a segment change keeps it.</summary>
    // orig: _gPCKeepSpell (d6glob.c); InitSpoke_ (d6spoke.c) sets each to -1; NewSpokeSegment_ does not run it
    public int[] KeptSpell { get; } = [.. Enumerable.Repeat(-1, Party.Size)];
    /// <summary>The mode kept aside while a member inspects or talks (<c>gTalkReadyMode</c>).</summary>
    public int[] KeptModes { get; } = new int[Party.Size];
    /// <summary>The data kept aside (<c>gTalkReadyData</c>).</summary>
    public int[] KeptData { get; } = new int[Party.Size];
    /// <summary>The target kept aside (<c>gTalkReadyTarg</c>).</summary>
    public int[] KeptTargets { get; } = new int[Party.Size];
    /// <summary>The level of the trap a member inspects (<c>gPCInspectBits</c>, the examination's level).</summary>
    public int[] InspectLevel { get; } = new int[Party.Size];
    /// <summary>The kind of the trap a member inspects (<c>gPCInspectTrap</c>).</summary>
    public int[] InspectTrap { get; } = new int[Party.Size];
    /// <summary>The tag of the box a member inspects (<c>gPCInspectID</c>).</summary>
    public int[] InspectTag { get; } = new int[Party.Size];
    /// <summary>A disarming of the member's is under way (<c>gPCDisarmLock</c>): cleared when the box opened.</summary>
    public int[] DisarmLock { get; } = new int[Party.Size];
    /// <summary>Where a member's last theft put the item (<c>gPCStealSlot</c>): 0 gold, above 0 a pack slot, below 0 an item that is no longer there.</summary>
    // orig: _gPCStealSlot (d6spoke.c)
    public int[] StealSlot { get; } = new int[Party.Size];
    /// <summary>What a member's last theft took (<c>gPCStealData</c>): the item's kind, or the gold's amount.</summary>
    // orig: _gPCStealData (d6spoke.c)
    public int[] StealData { get; } = new int[Party.Size];
    /// <summary>The milliseconds left that the steal mode's panel shows the theft (<c>gPCStealTime</c>).</summary>
    // orig: _gPCStealTime (d6spoke.c)
    public int[] StealTime { get; } = new int[Party.Size];
    /// <summary>The status panel is cleared before its next draw (<c>gLexiClear</c>).</summary>
    public int PanelClear;
    /// <summary>The status panel is redrawn (<c>gLexiRefresh</c>).</summary>
    public int PanelRefresh;
    /// <summary>The safe mode's override key is held (<c>gSafeModeOverride</c>: the Ctrl keys' <c>+safemode_override</c>).</summary>
    // orig: _gSafeModeOverride (d6glob.c); Cmd_SafeModeOverride_ sets it, Cmd_NoSafeModeOverride_ clears it (cmd.c)
    public bool SafeModeOverride;

    /// <summary>A theft is shown for 5 seconds on the steal mode's panel; the steered member's panel is cleared.</summary>
    // orig: ProcMsgGIVEITEMTOPC_ (network.c)
    // C: it sets the slot, the data and the time (5000), and gLexiClear when the member is gPCaop
    public void ShowStolen(int member, int slot, int what, int steered)
    {
        (StealSlot[member], StealData[member], StealTime[member]) = (slot, what, ShownMs);
        if (member == steered)
        {
            PanelClear = 1;
        }
    }

    /// <summary>The steered member's theft display runs down while it is in the steal mode (and is gone in any other); at its end the panel is cleared.</summary>
    // orig: MovementLoop_ (d6spoke.c)
    // C: at its start: gPCStealTime of gPCaop runs down by the frame's milliseconds in the steal mode (34), else it is 0
    public void TickStolen(int steered, int frameMs)
    {
        if (Modes[steered] != StealMode)
        {
            StealTime[steered] = 0;
        }
        else if (StealTime[steered] > frameMs)
        {
            StealTime[steered] -= frameMs;
        }
        else
        {
            (StealTime[steered], PanelClear) = (0, 1);
        }
    }

    /// <summary>
    /// A member's ready mode is set with its data and target. Entering or leaving the inspect or talk mode keeps the mode left aside (unless it is one of the two) and
    /// redraws the panel; the panel is cleared.
    /// </summary>
    // orig: SetPCReadyMode_ (d6spoke.c); tests: WW.FunctionTests Window8Adapters
    // C: clear is 1 on every path, as the original has it
    public void SetReadyMode(int member, int mode, int data, int target)
    {
        var current = Modes[member];
        if (current == InspectMode || mode == InspectMode)
        {
            if (mode == InspectMode && current != InspectMode && current != TalkMode)
            {
                KeepAside(member);
            }
            PanelRefresh = RefreshBoth;
        }
        if (Modes[member] == TalkMode || mode == TalkMode)
        {
            if (mode == TalkMode && Modes[member] != TalkMode && Modes[member] != InspectMode)
            {
                KeepAside(member);
            }
            PanelRefresh = RefreshBoth;
        }
        Modes[member] = mode;
        Data[member] = data;
        Targets[member] = target;
        PanelClear = 1;
    }

    /// <summary>
    /// The mode kept aside comes back when the talk or the trap screen ends: a kept use, spell, guard, steal, special or map mode as it was, any other as the
    /// fight mode (data 0, target 1).
    /// </summary>
    // orig: InputKeyStr_ (d6spoke.c), DisarmTrapLoop_ (d6spoke.c); the same test at their ends, then SetPCReadyMode_
    public void GiveBackKeptMode(int member)
    {
        if (!KeptModesGivenBack.Contains(KeptModes[member]))
        {
            KeptData[member] = 0;
            KeptTargets[member] = FallbackTarget;
            KeptModes[member] = FallbackMode;
        }
        SetReadyMode(member, KeptModes[member], KeptData[member], KeptTargets[member]);
    }

    // the modes given back as they were kept; any other gives back the fight mode
    private static ReadOnlySpan<int> KeptModesGivenBack => [0x10, 0x11, 0x1F, 0x1E, 0x46, 0x22, 0x47];
    private const int FallbackMode = 0x15, FallbackTarget = 1;

    private void KeepAside(int member)
    {
        KeptModes[member] = Modes[member];
        KeptData[member] = Data[member];
        KeptTargets[member] = Targets[member];
    }
}
