namespace WW.Runner.Flow;

/// <summary>
/// What the program flow tells whoever records the session when it makes a walk: from which save, or from somewhere a replay cannot start from. The
/// input recording of a problem report (<c>WW.Recording</c>) listens; the flow never depends on it.
/// </summary>
// new: not in the original; the program flow's note to the input recording
public interface IWalkStartNote
{
    /// <summary>The next walk is made from this save's bytes (a load, a continue).</summary>
    void FromSave(byte[] save);

    /// <summary>The next walk is made some other way; <paramref name="where"/> says how (a new game's gate, the command line).</summary>
    void FromElsewhere(string where);
}
