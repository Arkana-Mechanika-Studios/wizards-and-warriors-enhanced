using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Physics;
using WW.Core.Composition;

namespace WW.Core.Screens;

/// <summary>What the mode balls' rules read of the game: the members' records and creatures, the use list, the spell table and the traits.</summary>
// orig: ProcessModeOp_ (d6spoke.c) and its callees; pc, gMonster, gSpellData and HasTrait_
public interface IModeFacts
{
    /// <summary>A member's record.</summary>
    PartyMember Record(int member);

    /// <summary>A member's creature.</summary>
    Creature Creature(int member);

    /// <summary>The slots a member can use, in the use menu's order (<c>MakeUseItemList_</c>): list 0 the usable items, 1 every pack item.</summary>
    IReadOnlyList<int> UseList(PartyMember record, int list);

    /// <summary>The spell row of an item's spell id (<c>ItemSpell_</c>); 1000 and above are creatures' spells; -1 none.</summary>
    int ItemSpell(int id);

    /// <summary>A spell row's targeting byte (gSpellData +0x2A).</summary>
    int Targeting(int spell);

    /// <summary>A spell row's school (gSpellData +0x22).</summary>
    int School(int spell);

    /// <summary>The member has the trait (<c>HasTrait_</c>).</summary>
    bool HasTrait(int member, int trait);
}

/// <summary>What the mode balls' rules hand on: the member's sheet, and the ball's glow and the pointer, which are the host's.</summary>
// orig: ProcessModeOp_ (d6spoke.c); its calls out of the rules
public interface IModeSeams
{
    /// <summary>Opens a member's sheet at a book (2 the inventory, 3 the spell book, 6 the map); <paramref name="closed"/> runs when the sheet is closed.</summary>
    // orig: PCStatusSwitchBox_ (pcstatus.c): modal in the original; what ProcessModeOp_ does after it returns is the continuation
    void Sheet(int member, int book, Action? closed);

    /// <summary>The mode balls show the member's mode, and the pointer its action (presentation).</summary>
    // orig: SetBallGlow_, SetActionCursor_ (d6spoke.c)
    void ShowMode(int member);

    /// <summary>The member's map mode can open the map (<c>g_pJHPMap</c> is loaded).</summary>
    bool MapLoaded { get; }

    /// <summary>The member lets go of its target: a ball's first deed.</summary>
    // orig: Monster_SetTarget_ (monster.c); with -1 and 0
    void LetGoTarget(int member);
}

/// <summary>
/// The mode balls' rules: a click on a ball sets the steered member's ready mode (fight, spell, steal, use, talk, guard, special, map), or, on the ball of the
/// mode it is already in, opens the list to pick from (the sheet's inventory for the fight and the use, the spell book, the map). The scroll buttons step
/// through the use list or the remembered spells; the repeat buttons choose the use list. The members' kept spell, remembered spells and special operation
/// are this class's state.
/// </summary>
// orig: ProcessModeOp_, GetUseOption_, ScrollUseOption_, GetSpellOption_, AddSpellMemory_ (d6spoke.c)
// orig: CondenseSpellMemory_, AdvanceSpellMemory_, GetSpecOpOption_, PCHasSpecOp_
// orig: SetDefaultSpecOpMode_ (d6spoke.c)
// orig: MovementLoop_ (d6spoke.c); its scroll and repeat branches; from the original
// tests: SessionReplayTests (the session's ready modes), ModeBallsTests, WW.FunctionTests Screens2Adapters
public sealed class ModeBalls(PartyControls controls, bool[] panelDirty, IModeFacts facts, IModeSeams seams)
{
    // a ready mode set, and the member's panel marked to be drawn again (gPartyU): the original pairs the two in every rule here
    private void SetMode(int member, int mode, int data, int target)
    {
        controls.SetReadyMode(member, mode, data, target);
        panelDirty[member] = true;
    }

    /// <summary>The ready modes the balls set.</summary>
    public const int SpellMode = 16, UseMode = 17, FightMode = 21, UseAllMode = 31, TalkMode = 33, StealMode = 34, ShopMode = 35, GuardMode = 30, SpecialMode = 70, MapMode = 71;

    private const int Remembered = 5, NoSpell = -1, CreatureSpells = 1000, SpellScroll = 1044, Sheet = 2, SpellBook = 3, MapBook = 6;

    // the traits that give the special operations 0 to 4
    private static ReadOnlySpan<int> SpecialTraits => [60, 62, 63, 43, 61];

    /// <summary>Each member's kept spell, the spell ball's choice (<c>gPCKeepSpell</c>), -1 none.</summary>
    public int[] KeptSpell => controls.KeptSpell;

    /// <summary>Each member's remembered spells, the latest first (<c>gPCSpellMemory</c>, five each), -1 none.</summary>
    public int[][] SpellMemory => controls.SpellMemory;

    /// <summary>Each member's special operation (<c>gPCSpecOpMode</c>): the party's controls' (one state with the click on a creature).</summary>
    public int[] SpecialOperation => controls.SpecialOperations;

    /// <summary>The rules the game plays (<see cref="RuleSets.RuleSwitches.SpellMemoryStepEnds"/>); Classic by default, as the function tests build it.</summary>
    public RuleSets.GameRules GameRules { get; init; } = RuleSets.GameRules.Classic;

    /// <summary>The use list's current entry (<c>gUseItemIDX</c>).</summary>
    public int UseIndex { get; internal set; }

    /// <summary>The use list was opened from the inventory (<c>gUseItemListFlag</c>): a ball does not open it again. Set by the sheet.</summary>
    public bool UseListOpen { get; set; }

    /// <summary>A ball was clicked for a member.</summary>
    // orig: ProcessModeOp_ (d6spoke.c); as the original behaves. Monster_SetTarget_(member, -1, 0) starts every case: the member's target is let go (the seam's)
    public void Press(int member, int ball)
    {
        Action? tail = () => seams.ShowMode(member);
        if (ball is >= 0 and <= 8)
        {
            seams.LetGoTarget(member);
        }
        switch (ball)
        {
            case 0:
                if (controls.Modes[member] != FightMode || UseListOpen)
                {
                    SetMode(member, FightMode, 0, 1);
                }
                else
                {
                    seams.Sheet(member, Sheet, tail);
                    return;
                }
                break;
            case 1:
                if (!SpellOption(member) || controls.Modes[member] != SpellMode)
                {
                    tail = null;
                }
                break;
            case 2:
                SetMode(member, StealMode, 0, 1);
                break;
            case 3:
            case 8:
                UseOption(member);
                if (controls.Modes[member] is not (UseMode or UseAllMode))
                {
                    tail = null;
                }
                break;
            case 4:
                SetMode(member, TalkMode, 0, 1);
                seams.ShowMode(member);
                tail = null;
                break;
            case 5:
                SetMode(member, GuardMode, 0, 0);
                break;
            case 6:
                SpecialOption(member);
                if (controls.Modes[member] != SpecialMode)
                {
                    tail = null;
                }
                break;
            case 7:
                if (controls.Modes[member] != MapMode || UseListOpen)
                {
                    SetMode(member, MapMode, 0, 1);
                }
                else if (seams.MapLoaded)
                {
                    seams.Sheet(member, MapBook, tail);
                    return;
                }
                break;
            default:
                tail = null;
                break;
        }
        tail?.Invoke();
    }

    /// <summary>The use ball: the use list's first entry is readied, or, already in a use mode, the inventory is opened to pick one.</summary>
    // orig: GetUseOption_ (d6spoke.c); as the original behaves
    public void UseOption(int member)
    {
        UseIndex = 0;
        var record = facts.Record(member);
        var all = record.UseListKind != 0;
        var list = facts.UseList(record, all ? 1 : 0);
        var creature = facts.Creature(member);
        var mode = controls.Modes[member];
        creature.CurrentItem = -1;
        if (mode is UseMode or UseAllMode)
        {
            seams.Sheet(member, Sheet, () => seams.ShowMode(member));
            return;
        }
        if (list.Count == 0)
        {
            SetMode(member, all ? UseAllMode : UseMode, -1, 0);
            seams.ShowMode(member);
            return;
        }
        var slot = list[UseIndex];
        creature.CurrentItem = slot;
        SetMode(member, all ? UseAllMode : UseMode, slot, all ? 1 : UseTarget(record, slot, scrollRules: false));
        seams.ShowMode(member);
    }

    /// <summary>A scroll button in the use mode: the use list's next (+1) or previous (-1) entry, from the one readied; 0 readies the current one again.</summary>
    // orig: ScrollUseOption_ (d6spoke.c); as the original behaves
    public void ScrollUse(int member, int step)
    {
        var record = facts.Record(member);
        var all = record.UseListKind != 0;
        var list = facts.UseList(record, all ? 1 : 0);
        var creature = facts.Creature(member);
        if (creature.CurrentItem != -1)
        {
            var at = 0;
            while (at < list.Count && list[at] != creature.CurrentItem)
            {
                at++;
            }
            UseIndex = at < list.Count ? at : 0;
        }
        creature.CurrentItem = -1;
        if (list.Count <= 0)
        {
            UseIndex = 0;
            SetMode(member, all ? UseAllMode : UseMode, -1, 0);
            return;
        }
        UseIndex = (list.Count + step + UseIndex) % list.Count;
        var slot = list[UseIndex];
        creature.CurrentItem = slot;
        SetMode(member, all ? UseAllMode : UseMode, slot, all ? 1 : UseTarget(record, slot));
    }

    // the target kind of a use: the item's spell's (a creature's spell or the scroll's own), 0 without a spell
    // orig: GetUseOption_, ScrollUseOption_ (d6spoke.c)
    // C: GetUseOption_ gives 2 for spell 1044 and 0 for 1040 to 1042, ScrollUseOption_ 1 for every creature's spell
    private int UseTarget(PartyMember record, int slot, bool scrollRules = true)
    {
        var item = record.Items[slot];
        var spell = item.Spell > 0 ? facts.ItemSpell(item.Spell) : NoSpell;
        if (spell == NoSpell)
        {
            return 0;
        }
        if (spell < CreatureSpells)
        {
            return facts.Targeting(spell);
        }
        return scrollRules ? 1 : spell == SpellScroll ? 2 : spell is 1040 or 1041 or 1042 ? 0 : 1;
    }

    /// <summary>A repeat button in a use mode: which use list the member steps through (0 the usable items, 1 every pack item), from its first entry.</summary>
    // orig: MovementLoop_ (d6spoke.c)
    // the repeat group's branch: PCCH(pcn, 10079) = n, gMonster.unk_00f8 = -1, gUseItemIDX = 0, ScrollUseOption_(pcn, 0)
    // C: in shop mode the list byte is 10081.
    public void PickList(int member, int list)
    {
        if (controls.Modes[member] is UseMode or UseAllMode)
        {
            facts.Record(member).UseListKind = (byte)list;
            facts.Creature(member).CurrentItem = -1;
            UseIndex = 0;
            ScrollUse(member, 0);
        }
        controls.PanelClear = 1;
    }

    /// <summary>The spell ball: the kept spell is readied, or, without one or already in the spell mode, the spell book is opened to pick one.</summary>
    /// <returns>False when the book was opened: the rest runs when it closes.</returns>
    // orig: GetSpellOption_ (d6spoke.c); as the original behaves
    public bool SpellOption(int member)
    {
        var creature = facts.Creature(member);
        if (controls.Modes[member] == SpellMode && !UseListOpen || KeptSpell[member] == NoSpell)
        {
            creature.CurrentSpell = NoSpell;
            seams.Sheet(member, SpellBook, () =>
            {
                if (creature.CurrentSpell != NoSpell)
                {
                    ReadyChosenSpell(member, creature.CurrentSpell);
                    return;
                }
                SpellTail(member, creature);
                if (controls.Modes[member] == SpellMode)
                {
                    seams.ShowMode(member);
                }
            });
            return false;
        }
        creature.CurrentSpell = KeptSpell[member];
        SetMode(member, SpellMode, KeptSpell[member], facts.Targeting(KeptSpell[member]));
        SpellTail(member, creature);
        return true;
    }

    /// <summary>Remember the spell chosen in the book and prepare its targeting mode.</summary>
    public void ReadyChosenSpell(int member, int spell)
    {
        AddSpellMemory(member, spell);
        KeptSpell[member] = spell;
        SetMode(member, SpellMode, spell, facts.Targeting(spell));
        seams.ShowMode(member);
    }

    // a spell mode with no spell picked takes the kept spell, or the readied one
    private void SpellTail(int member, Creature creature)
    {
        if (controls.Modes[member] != SpellMode || creature.CurrentSpell != NoSpell)
        {
            return;
        }
        var spell = KeptSpell[member] == NoSpell ? controls.Data[member] : KeptSpell[member];
        creature.CurrentSpell = spell;
        KeptSpell[member] = spell;
        SetMode(member, SpellMode, spell, facts.Targeting(spell));
    }

    /// <summary>The spell becomes the member's latest remembered spell (once in the list).</summary>
    // orig: AddSpellMemory_ (d6spoke.c); as the original behaves
    public void AddSpellMemory(int member, int spell)
    {
        var memory = SpellMemory[member];
        for (var i = 0; i < Remembered; i++)
        {
            if (memory[i] == spell)
            {
                memory[i] = NoSpell;
            }
        }
        CondenseSpellMemory(member);
        for (var i = Remembered - 1; i > 0; i--)
        {
            memory[i] = memory[i - 1];
            memory[i - 1] = NoSpell;
        }
        memory[0] = spell;
        CondenseSpellMemory(member);
    }

    /// <summary>The remembered spells close up over the empty places.</summary>
    // orig: CondenseSpellMemory_ (d6spoke.c)
    public void CondenseSpellMemory(int member)
    {
        var memory = SpellMemory[member];
        for (var j = 0; j < Remembered - 1; j++)
        {
            if (memory[j] != NoSpell)
            {
                continue;
            }
            for (var k = j; k < Remembered - 1; k++)
            {
                memory[k] = memory[k + 1];
                memory[k + 1] = NoSpell;
            }
        }
    }

    /// <summary>
    /// A scroll button in the spell mode: the remembered spells turn by one (forward or back) until one whose school has mana comes first, which is readied.
    /// BUG 1.2.5 (<see cref="RuleSets.RuleSwitches.SpellMemoryStepEnds"/>, on in both modes): the original stops only when the first entry comes round again; a
    /// memory whose first entry is empty, with spells behind it and no mana for any, never gives it back (the condense fills the slot), and the game hangs. The
    /// fix stops after five turns, one round of the memory.
    /// </summary>
    // orig: AdvanceSpellMemory_ (d6spoke.c); the hang: its step loop, in the original
    public void AdvanceSpellMemory(int member, int step)
    {
        var memory = SpellMemory[member];
        var record = facts.Record(member);
        var first = memory[0];
        var stepEnds = GameRules.IsOn(RuleSets.RuleSwitches.SpellMemoryStepEnds);
        var turns = 0;
        if (step != 0)
        {
            int spell;
            bool skip;
            do
            {
                CondenseSpellMemory(member);
                if (step > 0)
                {
                    spell = memory[0];
                    memory[0] = NoSpell;
                    for (var j = 0; j < Remembered - 1; j++)
                    {
                        memory[j] = memory[j + 1];
                        memory[j + 1] = NoSpell;
                    }
                    memory[Remembered - 1] = spell;
                }
                else
                {
                    var last = Remembered - 1;
                    while (last > 0 && memory[last] == NoSpell)
                    {
                        last--;
                    }
                    spell = memory[last];
                    memory[last] = NoSpell;
                    for (var j = Remembered - 1; j > 0; j--)
                    {
                        memory[j] = memory[j - 1];
                        memory[j - 1] = NoSpell;
                    }
                    memory[0] = spell;
                }
                CondenseSpellMemory(member);
                spell = memory[0];
                skip = spell == NoSpell || record.Mana[facts.School(spell)] <= 0;
            }
            while (skip && spell != first && (!stepEnds || ++turns < Remembered));
        }
        controls.PanelClear = 1;
        panelDirty[member] = true;
        facts.Creature(member).CurrentSpell = memory[0];
        KeptSpell[member] = memory[0];
        controls.Data[member] = memory[0];
        controls.Targets[member] = memory[0] == NoSpell ? 0 : facts.Targeting(memory[0]);
    }

    /// <summary>The member has a special operation (0 to 4) by its trait.</summary>
    // orig: PCHasSpecOp_ (d6spoke.c)
    public bool HasSpecialOperation(int member, int operation) => operation is >= 0 and < 5 && facts.HasTrait(member, SpecialTraits[operation]);

    /// <summary>The member's special operation is its first by the order 3, 0, 1, 2, 4 (0 when it has none).</summary>
    // orig: SetDefaultSpecOpMode_ (d6spoke.c)
    public void DefaultSpecialOperation(int member)
    {
        SpecialOperation[member] = 0;
        foreach (var operation in (ReadOnlySpan<int>)[3, 0, 1, 2, 4])
        {
            if (HasSpecialOperation(member, operation))
            {
                SpecialOperation[member] = operation;
                return;
            }
        }
    }

    /// <summary>The special ball: the member's special operation is readied, or, already in the special mode, the next one it has.</summary>
    // orig: GetSpecOpOption_ (d6spoke.c); as the original behaves
    public void SpecialOption(int member)
    {
        if (!HasSpecialOperation(member, SpecialOperation[member]))
        {
            DefaultSpecialOperation(member);
            if (!HasSpecialOperation(member, SpecialOperation[member]))
            {
                return;
            }
        }
        if (controls.Modes[member] == SpecialMode)
        {
            var operation = SpecialOperation[member];
            do
            {
                operation = (operation + 1) % 5;
                if (HasSpecialOperation(member, operation))
                {
                    SpecialOperation[member] = operation;
                }
            }
            while (operation != SpecialOperation[member]);
        }
        SetMode(member, SpecialMode, SpecialOperation[member], SpecialOperation[member] == 4 ? 0 : 1);
        seams.ShowMode(member);
    }
}
