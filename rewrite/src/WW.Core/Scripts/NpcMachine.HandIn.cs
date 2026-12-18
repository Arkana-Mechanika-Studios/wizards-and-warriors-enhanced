namespace WW.Core.Scripts;

// new: complete the automatic part of a multiplayer quest gift while its giver is present.
public sealed partial class NpcMachine
{
    internal const int ItemGivenAct = 4;
    private const int MaxSpokenLines = 32;
    private int _linesLeft;

    private void RunReaction(int type, bool handIn)
    {
        if (handIn && type == ItemGivenAct)
        {
            RunGift(() => RunLinked(type));
        }
        else
        {
            RunLinked(type);
        }
    }

    private ScriptWait Timer(int ms) => new()
    {
        Member = (short)Member, Resume = (short)Cursor.Pc, MsLeft = ms,
        Gift = _linesLeft > 0 ? Dialogue.ActItem : 0,
    };

    internal void ResumeTimer(ScriptWait wait)
    {
        if (wait.Gift == 0)
        {
            RunAt(wait.Resume);
            return;
        }
        Dialogue.Member = wait.Member;
        Dialogue.ActItem = wait.Gift;
        RunGift(() => RunAt(wait.Resume));
    }

    // SAY queues the spoken lines. REPLY and WAIT still yield to the game.
    private void RunGift(Action run)
    {
        // A script that loops back to SAY must eventually yield to the game.
        _linesLeft = MaxSpokenLines;
        try
        {
            run();
        }
        finally
        {
            _linesLeft = 0;
        }
    }

    private bool HandInLine()
    {
        if (_linesLeft == 0)
        {
            return false;
        }
        _linesLeft--;
        return true;
    }
}
