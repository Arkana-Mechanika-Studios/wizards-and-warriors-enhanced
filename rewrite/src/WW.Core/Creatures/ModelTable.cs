namespace WW.Core.Creatures;

/// <summary>
/// The models in memory: one handle for each of the 134 model slots (a monster kind's body, 128 and above a party member's own), 0 where none is loaded, and
/// the count of monster type records the level loaded. The handle is the drawing's; the rules read only whether a slot is empty.
/// </summary>
// orig: _gModelPtr, _gMonRecN (monster.c), InitModels_ (monster.c); as the original behaves
public sealed class ModelTable
{
    /// <summary>The slots: 128 monster kinds and the six members' (<see cref="MemberSlot"/>), 134 in all.</summary>
    public const int Slots = 134;

    /// <summary>The first slot of a party member's own model: 128 plus the member.</summary>
    public const int MemberFirstSlot = 128;

    /// <summary>The kinds' slots a level's unload frees (the members' stay).</summary>
    public const int KindSlots = 128;

    private readonly uint[] _handles = new uint[Slots];

    /// <summary>The three rotated-object trees (<c>g_RotObjBSP</c>): a handle each, 0 where none is loaded.</summary>
    // orig: _g_RotObjBSP (bspfile.c)
    public uint[] RotationTrees { get; } = new uint[3];

    /// <summary>How many monster type records the level loaded (<c>gMonRecN</c>).</summary>
    public int RecordCount { get; set; }

    /// <summary>The handle at a slot: 0 when no model is loaded there.</summary>
    public uint this[int slot]
    {
        get => _handles[slot];
        set => _handles[slot] = value;
    }

    /// <summary>The slot of a party member's own model.</summary>
    public static int MemberSlot(int member) => MemberFirstSlot + member;

    /// <summary>The table is empty and no records are loaded.</summary>
    // orig: InitModels_ (monster.c); as the original behaves: gMonRecN 0 and every slot's pointer 0
    public void Init()
    {
        RecordCount = 0;
        Array.Clear(_handles);
    }
}
