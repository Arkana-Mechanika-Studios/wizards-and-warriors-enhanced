using WW.Core.Physics;

namespace WW.Core.Scripts;

// new: a player who lost a connection during a quest gift can continue with the same NPC.
public sealed partial class NpcMachine
{
    // new: a party slot can change between visits. A reserved player can choose a different character.
    private readonly record struct GiftKey(int Player, int RosterSlot, string Name, int Spoke, int Speaker, int Species);

    // new: keep only script positions. The dialog window, lock and character slot expire on leaving.
    private sealed record GiftStep(int Item, int Start, int? AnswerAt, bool Paused);

    private Dictionary<GiftKey, GiftStep> _giftSteps = [];

    // Paused hand-ins belong to this session even when the giver is away or on another map.
    internal bool HasSavedGifts => _giftSteps.Count != 0;

    internal void KeepGiftProgress(NpcMachine before) => _giftSteps = before._giftSteps;

    private GiftKey GiftOf(int member, int slot)
    {
        var record = _npc.Record(member);
        return new GiftKey(record.Player, record.RosterSlot, record.NameText, Dialogue.States.Spoke, slot, _npc.Creatures[slot].Species);
    }

    private void RememberGiftQuestion(int prompt)
    {
        if (_linesLeft > 0 && Dialogue.ReplyCount > 0)
        {
            _giftSteps[GiftOf(Member, _npc.Npc)] = new GiftStep(Dialogue.ActItem, prompt, Cursor.Pc, Paused: false);
        }
    }

    internal void PauseGift(int member, int slot, NpcMind mind)
    {
        var wait = mind.Waits.FirstOrDefault(w => w.Member == member && w.Gift != 0);
        if (wait is not null)
        {
            // Restart the remaining WAIT (opcode and one word) when the giver speaks again.
            const int WaitBytes = 3;
            _giftSteps[GiftOf(member, slot)] = new GiftStep(wait.Gift, wait.Resume - WaitBytes, null, Paused: true);
        }
        else if (_giftSteps.Count != 0 && _giftSteps.TryGetValue(GiftOf(member, slot), out var question))
        {
            _giftSteps[GiftOf(member, slot)] = question with { Paused = true };
        }
    }

    // Restart at REPLY or WAIT. Replaying the whole handler could grant a previous reward twice.
    private bool ReturnToGift()
    {
        if (_giftSteps.Count == 0 || !_giftSteps.TryGetValue(GiftOf(Member, _npc.Npc), out var step) || !step.Paused)
        {
            return false;
        }
        if (!_npc.Linked(Member))
        {
            _seams.Link(Member);
        }
        _giftSteps.Remove(GiftOf(Member, _npc.Npc));
        Dialogue.ActItem = step.Item;
        RunGift(() => RunAt(step.Start));
        return true;
    }

    // orig: NPCCodeLoop_ (npc.c)
    private void RunAnswer(NpcAction act)
    {
        _seams.ReplyChosen(Member, act.Argument + act.Extra);
        Cursor.Pc = act.Resume;
        Dialogue.Reply = act.Argument;
        if (_giftSteps.Count == 0 || !_giftSteps.TryGetValue(GiftOf(Member, _npc.Npc), out var step) ||
            step.Paused || step.AnswerAt != Cursor.Pc)
        {
            Run();
            return;
        }
        _giftSteps.Remove(GiftOf(Member, _npc.Npc));
        Dialogue.ActItem = step.Item;
        RunGift(Run);
    }
}
