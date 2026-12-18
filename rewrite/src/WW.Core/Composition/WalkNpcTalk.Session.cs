using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.Scripts;

namespace WW.Core.Composition;

// new: a session frees party slots while the level and its NPCs remain in play.
public sealed partial class WalkNpcTalk
{
    private readonly WalkTradeList?[] _shops = new WalkTradeList?[Party.Size];

    // A trade can open for a guest during the controller's turn. Single play shares one list.
    internal WalkTradeList TradeListFor(int member) =>
        _shops[Npc.MultiPlayer ? member : 0] ??= new WalkTradeList(_table, Npc, _kinds);

    // A session can lose the giver between the inventory change and the next NPC turn.
    // Reserve room for the reaction, then settle the gift before the host can save a departure.
    internal bool Give(int slot, int member, int packSlot)
    {
        var speaker = _table[slot];
        if (!Npc.MultiPlayer || speaker.Mind is not { } mind || mind.Handlers[NpcMachine.ItemGivenAct] < 0 ||
            Trade.QuestItems?.Is(Npc.Record(member).Items[packSlot].Id) != true)
        {
            return Trade.Give(slot, member, packSlot);
        }
        if (!Npc.Controller || speaker.InUse == 0 || speaker.NpcActionCount >= speaker.NpcActions.Length)
        {
            return false;
        }
        if (!Trade.Give(slot, member, packSlot))
        {
            return false;
        }
        SettleGift(slot, null);
        return true;
    }

    /// <summary>Ending the session can discard a question or a script waiting for its next step.</summary>
    public bool HasUnfinishedGifts => Machine.HasSavedGifts ||
        _active.Any(slot => _table[slot].Mind?.Waits.Any(wait => wait.Gift != 0) == true);

    /// <summary>Finish each giver's current timer while all listeners can still receive shared credit.</summary>
    public void FinishGifts(IEnumerable<int> members)
    {
        foreach (var member in members.ToArray())
        {
            FinishGiftsFor(member);
        }
    }

    private void FinishGiftsFor(int member)
    {
        foreach (var slot in _active.ToArray())
        {
            var speaker = _table[slot];
            if (speaker.InUse == 0 || speaker.DeathState is not (0 or 2) || speaker.Mind is not { } mind)
            {
                continue;
            }
            // Resume once. A second wait may be a loop waiting for the NPC to walk somewhere.
            var wait = mind.Waits.FirstOrDefault(w => w.Member == member && w.Gift != 0);
            if (wait is not null)
            {
                SettleGift(slot, wait);
            }
        }
    }

    private void SettleGift(int slot, ScriptWait? wait)
    {
        try
        {
            Conversation.SettleGift(slot, wait);
        }
        catch (ScriptFault fault)
        {
            Faults.Add((slot, fault.Message));
            _active.Remove(slot);
        }
    }

    internal void ForgetMember(int member)
    {
        Messages.Replies[member].Waiting = 0;
        Asked[member] = null;
        _shops[member] = null;
        if (Trading?.Member == member)
        {
            Trading = null;
        }
        foreach (var slot in _active)
        {
            var speaker = _table[slot];
            speaker.NpcGreeted[member] = 0;
            speaker.NpcBusyFor[member] = 0;
            speaker.NpcWait[member] = 0;
            if (speaker.Npc is { } facts && facts.TalkingTo == member)
            {
                speaker.Npc = facts with { TalkingTo = Nobody };
                speaker.AiFlags &= ~CreatureFlags.NpcBusy;
            }
            DropActions(speaker, member);
            if (speaker.Mind is { } mind)
            {
                Machine.PauseGift(member, slot, mind);
                mind.Leaving.RemoveAll(m => m == member);
                // A delayed reward belongs to the player who started the conversation.
                for (var i = mind.Waits.Count - 1; i >= 0; i--)
                {
                    if (mind.Waits[i].Member == member)
                    {
                        mind.Waits.RemoveAt(i);
                    }
                }
            }
        }
    }

    private static void DropActions(Creature speaker, int member)
    {
        // The NPC's own "all gone" action uses zero even when nobody occupies slot zero.
        var kept = 0;
        for (var i = 0; i < speaker.NpcActionCount; i++)
        {
            var action = speaker.NpcActions[i];
            if (action.By != member || action.Act == NpcActs.AllGoneAct)
            {
                speaker.NpcActions[kept++] = action;
            }
        }
        Array.Clear(speaker.NpcActions, kept, speaker.NpcActionCount - kept);
        speaker.NpcActionCount = kept;
    }
}
