using WW.Core.Creatures;
using WW.Core.PartyMovement;
using WW.Core.World;

namespace WW.Core.Interface;

/// <summary>The game's mouse pointers, in the order the game loads them (<c>mousePtr[]</c>); a host draws each from its own pointer file.</summary>
// orig: LoadPointers_ (lmouse.c), _mousePtr; the files hourglas.ptr, vxpoint.ptr ... vxfly.ptr in this order
public enum GamePointer
{
    /// <summary>The hourglass (a load).</summary>
    Hourglass,
    /// <summary>The plain pointer.</summary>
    Point,
    /// <summary>The fight's.</summary>
    Fight,
    /// <summary>The sorcery's.</summary>
    Sorcery,
    /// <summary>The use of an item.</summary>
    Use,
    /// <summary>The drag (the guard mode).</summary>
    Drag,
    /// <summary>The thief's (the steal and the inspect modes).</summary>
    Thief,
    /// <summary>The talk's.</summary>
    Talk,
    /// <summary>The give's.</summary>
    Give,
    /// <summary>An item held.</summary>
    Item,
    /// <summary>A target the action may be done on.</summary>
    Target,
    /// <summary>A target a kind action (a friendly spell, a talk, a give) may be done on.</summary>
    BlueTarget,
    /// <summary>A target the action may not be done on.</summary>
    NoTarget,
    /// <summary>A target a kind action may not be done on.</summary>
    NoBlueTarget,
    /// <summary>The look holds the cursor.</summary>
    Look,
    /// <summary>The walk holds the cursor.</summary>
    Walk,
    /// <summary>The wing (not chosen by the world's rules).</summary>
    Wing,
    /// <summary>The breath special operation.</summary>
    Breath,
    /// <summary>The gaze special operation.</summary>
    Gaze,
    /// <summary>The vampire special operation.</summary>
    Vampire,
    /// <summary>The hide special operation.</summary>
    Hide,
    /// <summary>The curse special operation.</summary>
    Curse,
    /// <summary>The fly (not chosen by the world's rules).</summary>
    Fly,
}

/// <summary>What the target rule reads of a creature: its type's two movement kind bytes, its death state and its NPC record.</summary>
/// <param name="KindFlags">The type's byte +0x131 (0x40 a ship, 0x80 a wreck, 2 a mount).</param>
/// <param name="KindFlags2">The type's byte +0x132 (1 a raft).</param>
/// <param name="DeathState">Its death state (+0x20A): 3 and above dead.</param>
/// <param name="NpcAtPeace">It has an NPC record, the party has not fought it (its number's mind bit 31 clear) and it talks to nobody (record +0x65 is -1).</param>
// new: the facts TargetPointerType_ reads of gMonster[] and its NPC record, as the walk holds them
public readonly record struct TargetCreature(byte KindFlags, byte KindFlags2, short DeathState, bool NpcAtPeace);

/// <summary>The help line under a member's name on the party panel (<c>DrawRosterTargetName_</c>'s third line).</summary>
// orig: DrawRosterTargetName_ (d6spoke.c); spokestr 159 to 161
public enum RosterHint
{
    /// <summary>No line.</summary>
    None,
    /// <summary>"CTRL TO TARGET" (spokestr 159): the override's key does the readied action on the member.</summary>
    OverrideKey,
    /// <summary>"RMOUSE TO REVIEW" (spokestr 161): the steered member's sheet.</summary>
    Review,
    /// <summary>"LMOUSE TO SELECT" (spokestr 160): the member is steered.</summary>
    Select,
}

/// <summary>The game's state the pointer rules read, as the walk holds it.</summary>
// new: the globals SetActionCursor_ and TargetPointerType_ (d6spoke.c) read
public interface IPointerFacts
{
    /// <summary>The member's ready mode (<c>gPCReadyMode</c>).</summary>
    int ReadyMode(int member);

    /// <summary>The member's special operation (<c>gPCSpecOpMode</c>): 0 breath, 1 gaze, 2 curse, 3 vampire, 4 hide.</summary>
    int SpecialOperation(int member);

    /// <summary>The member's ready target (<c>gPCReadyTarg</c>).</summary>
    int ReadyTarget(int member);

    /// <summary><c>gSafeMode</c>.</summary>
    int SafeMode { get; }

    /// <summary><c>gSafeModeOverride</c>: the Ctrl keys' override is held.</summary>
    bool SafeModeOverride { get; }

    /// <summary>The spell row the member is about to cast (its creature's +0xF4).</summary>
    int ReadySpellRow(int member);

    /// <summary>The pack slot of the item the member is about to use (its creature's +0xF8).</summary>
    int ReadyItemSlot(int member);

    /// <summary>The kind (+0) and spell id (+0x20) of an item the member carries; (0, 0) for none.</summary>
    (int Kind, int Spell) Item(int member, int slot);

    /// <summary>The spell row of an item's spell id (<c>ItemSpell_</c>).</summary>
    int ItemSpellRow(int spellId);

    /// <summary>A spell row's targeting byte (<c>gSpellData</c> +0x2C).</summary>
    int Targeting(int row);

    /// <summary>What the rule reads of a creature slot.</summary>
    TargetCreature Creature(int slot);

    /// <summary>The prop type of a terrain object (its <c>Prop</c> bytes +0x20 and +0x21), or null.</summary>
    PropKind? Prop(int objectSlot);

    /// <summary>Whether a BSP entity target has a name (<c>GetBspEntityName_</c> gives a non-empty one); an unnamed one is no target.</summary>
    // orig: DrawTargetName_ (d6spoke.c); a host that reads no names counts every entity
    bool EntityNamed(uint target) => true;
}

/// <summary>
/// The pointer's picture by what a click does (help cursors): over a target, red or blue by whether the readied action is hostile or kind, crossed when it may not
/// be done; while the look holds the cursor, the look's or the walk's; over the interface, the plain pointer; else the ready mode's own (the fight's sword,
/// the sorcery's, the talk's ...).
/// </summary>
// orig: SetActionCursor_, TargetPointerType_, DrawTargetName_ (d6spoke.c); the three are stubs in the C, ported as the original behaves
public static class PointerRules
{
    private const int SpellMode = 0x10, UseMode = 0x11, FightMode = 0x15, GuardMode = 0x1E, UseAllMode = 0x1F, TalkMode = 0x21, StealMode = 0x22,
        ShopMode = 0x23, InspectMode = 0x24, SpecialMode = 0x46, MapMode = 0x47;
    private const int NoRow = -1, SummonedRows = 1000, Resurrect = 5, TrapSpell = 9, MindSpell = 6;

    /// <summary>The pointer of a ready mode: the cursor in the view, on nothing.</summary>
    // orig: SetActionCursor_ (d6spoke.c); the switch on gPCReadyMode and the special operations' table
    // C: modes 35 and 71 also set gSpecialPointer 1 (a later frame keeps the pointer): the pointer is the plain one either way
    public static GamePointer Action(int readyMode, int specialOperation) => readyMode switch
    {
        SpellMode => GamePointer.Sorcery,
        UseMode => GamePointer.Use,
        GuardMode => GamePointer.Drag,
        UseAllMode => GamePointer.Give,
        TalkMode => GamePointer.Talk,
        StealMode or InspectMode => GamePointer.Thief,
        ShopMode or MapMode => GamePointer.Point,
        SpecialMode => specialOperation switch
        {
            0 => GamePointer.Breath,
            1 => GamePointer.Gaze,
            2 => GamePointer.Curse,
            3 => GamePointer.Vampire,
            4 => GamePointer.Hide,
            _ => GamePointer.Fight,          // C: the jump table's range check skips the call: the last pointer stays (the fight's at the start)
        },
        _ => GamePointer.Fight,
    };

    /// <summary>
    /// The kind of a target under the cursor for the member's readied action: 0 it may be done (red), 1 a kind action may be done (blue), 2 it may not, 3 a kind
    /// one may not. <paramref name="peace"/> is set when safe mode is what forbids it (the original's name line then says so).
    /// </summary>
    // orig: TargetPointerType_ (d6spoke.c); as the original behaves. Its third argument is peace; the target's slot is the tag's low word
    public static int TargetType(IPointerFacts facts, int member, uint target, out bool peace)
    {
        var slot = new ObjectRef(target).Index;
        peace = false;
        if ((target & ObjectRef.ShipPartTag) != 0)
        {
            return (facts.Creature(slot).KindFlags & 0x40) != 0 ? 1 : 3;
        }
        var mode = facts.ReadyMode(member);
        var (magic, row) = Magic(facts, member, mode);
        var kind = magic != 0;
        var allowed = true;
        if (new ObjectRef(target).IsCreature)
        {
            if (magic == TrapSpell || mode == InspectMode)
            {
                allowed = false;
            }
            else if (mode == GuardMode)
            {
                var state = facts.Creature(slot).DeathState;
                allowed = state != 0 && state != 2;
            }
            else if (slot == member)
            {
                allowed = facts.ReadyTarget(member) != 1;
            }
            else if (slot < CreatureTable.PartySlots)
            {
                allowed = facts.ReadyTarget(member) != 2;
                if (facts.SafeMode > 0 && magic is 0 or -1 && (facts.SafeMode > 1 || !facts.SafeModeOverride))
                {
                    peace = true;
                    allowed = false;
                }
            }
            else
            {
                var c = facts.Creature(slot);
                if ((c.KindFlags & 0x40) != 0 || (c.KindFlags2 & 1) != 0)
                {
                    return 1;                       // a ship, a raft: always a kind target
                }
                if ((c.KindFlags & 0x80) != 0)
                {
                    return 3;                       // a wreck
                }
                if ((c.KindFlags & 2) != 0)
                {
                    return 1;                       // a mount
                }
                if (facts.SafeMode > 0)
                {
                    if (c.NpcAtPeace && magic == 0 && !facts.SafeModeOverride)
                    {
                        peace = true;
                        allowed = false;
                    }
                    if (magic is not (0 or 1 or MindSpell) && !facts.SafeModeOverride)
                    {
                        peace = true;
                        allowed = false;
                    }
                }
                if (facts.ReadyTarget(member) == 2)
                {
                    peace = false;
                    allowed = false;
                }
            }
            // a dead creature: only the guard, the steal and a resurrection reach it
            if (facts.Creature(slot).DeathState >= DeathStates.Dead && mode != GuardMode && mode != StealMode && (row == NoRow || facts.Targeting(row) != Resurrect))
            {
                peace = false;
                allowed = false;
            }
        }
        else if (new ObjectRef(target).IsItem)
        {
            return (target & ObjectRef.HeldItemBit) != 0 ? 3 : 1;
        }
        else if (new ObjectRef(target).IsProp)
        {
            if (mode == GuardMode)
            {
                return 1;
            }
            var prop = facts.Prop(slot);
            var (flags, flags2) = prop is { } p ? (p.Kind, p.Kind2) : ((byte)0, (byte)0);
            if ((flags & 0x10) != 0 || (flags & 1) != 0)
            {
                return 1;
            }
            if ((flags2 & 0x40) != 0)
            {
                return 0;
            }
            if ((flags2 & 0x80) != 0)
            {
                return 1;
            }
            kind = true;
            allowed = false;
        }
        else if ((target & ObjectRef.EntityTag) != 0)
        {
            return 1;
        }
        return allowed ? (kind ? 1 : 0) : (kind ? 3 : 2);
    }

    /// <summary>
    /// The pointer in the world screen: a target under a free cursor gives the target's kind; a look that holds the cursor its own; the cursor outside the view
    /// (<paramref name="outsideView"/>: on the side columns, the dialog window, under the tall dialog window) the plain one; else the ready mode's.
    /// </summary>
    /// <param name="facts">The game's state.</param>
    /// <param name="member">The steered member (<c>gPCaop</c>).</param>
    /// <param name="target">The target under the cursor (<c>gTargetId</c>), 0 none; always 0 outside the view.</param>
    /// <param name="holdMode">The look's hold of the cursor (<c>gMouseFreezeMode</c> while <c>gMouseFreeze</c>): 1 the look, 2 the walk, 0 none.</param>
    /// <param name="outsideView">The cursor is not over the view (MovementLoop_'s <c>off</c>).</param>
    // orig: DrawTargetName_ (d6spoke.c); its pointer half, table; the name drawn at
    // the cursor is the host's
    public static GamePointer World(IPointerFacts facts, int member, uint target, int holdMode, bool outsideView)
    {
        target = NamedTarget(target, slot => facts.Creature(slot).KindFlags, facts.Prop, facts.EntityNamed);
        if (target != 0 && holdMode == 0)
        {
            return TargetType(facts, member, target, out _) switch
            {
                0 => GamePointer.Target,
                1 => GamePointer.BlueTarget,
                2 => GamePointer.NoTarget,
                _ => GamePointer.NoBlueTarget,
            };
        }
        if (holdMode != 0)
        {
            return holdMode switch
            {
                1 => GamePointer.Look,
                2 => GamePointer.Walk,
                _ => GamePointer.Point,             // C: another hold mode leaves the pointer: no third mode is set in the game
            };
        }
        return outsideView ? GamePointer.Point : Action(facts.ReadyMode(member), facts.SpecialOperation(member));
    }

    /// <summary>
    /// The target as the pointer and the look's hold count it: none (0) for a target that shows no name, which is a ship (a creature whose type's byte
    /// +0x131 has 0x40), a prop whose type lacks the name bit (+0x20, 4) or a BSP entity whose name is empty (GetBspEntityName_).
    /// </summary>
    /// <param name="target">The target under the cursor (<c>gTargetId</c>).</param>
    /// <param name="creatureKindFlags">A creature slot's type's byte +0x131 (0 for a creature with no type).</param>
    /// <param name="prop">The prop type of a terrain object, or null.</param>
    /// <param name="entityNamed">Whether a BSP entity has a name; null counts every entity.</param>
    // orig: DrawTargetName_ (d6spoke.c); as the original behaves: its three jumps back to the path of no target
    // STAND-IN(-): a prop the walk keeps no type for is one of the foliage file's (a tree), whose types show no name: none
    public static uint NamedTarget(uint target, Func<int, byte> creatureKindFlags, Func<int, PartyMovement.PropKind?> prop, Func<uint, bool>? entityNamed = null)
    {
        var slot = new ObjectRef(target).Index;
        if ((target & ObjectRef.ShipPartTag) == 0 && (target & ObjectRef.CreatureTag) != 0)
        {
            return (creatureKindFlags(slot) & ShipKind) != 0 ? 0 : target;
        }
        if ((target & ObjectRef.EntityTag) != 0 && entityNamed is not null && !entityNamed(target))
        {
            return 0;
        }
        var plainProp = (target & (ObjectRef.ShipPartTag | ObjectRef.CreatureTag | ObjectRef.ItemTag)) == 0 && (target & ObjectRef.PropTag) != 0;
        return plainProp && (prop(slot) is not { } kind || (kind.Kind & NamedProp) == 0) ? 0 : target;
    }

    private const byte ShipKind = 0x40;

    /// <summary>The prop type byte +0x20 bit (4) that lets the pointer name a prop (the type collides).</summary>
    // orig: DrawTargetName_ (d6spoke.c)
    // the test is byte [prop + 0x20] against the bit 4
    public const byte NamedProp = 0x04;

    /// <summary>Whether the cursor is outside the world's view, as MovementLoop_ tests it: the side columns, the dialog window, or under the tall dialog window.</summary>
    // orig: MovementLoop_ (d6spoke.c); its off: MOUSEPOS outside 100..539 x 0..373, or gDialogYSizeIndex 1 and row 289 or below
    public static bool OutsideView(int x, int y, int dialogSize) => x < 100 || y < 0 || x >= 540 || y >= 374 || (dialogSize == 1 && y >= 289);

    // the readied action's kind (GoodBadMagic_ of its spell, the talk's and give's kind, the guard's -1) and the spell row it uses, -1 for none
    // orig: TargetPointerType_ (d6spoke.c); the switch on gPCReadyMode, the special operations' table
    private static (int Magic, int Row) Magic(IPointerFacts facts, int member, int mode)
    {
        switch (mode)
        {
            case SpellMode:
            {
                var row = facts.ReadySpellRow(member);
                return (GoodBadMagic(facts, row), row);
            }
            case UseMode:
            {
                var (kind, spell) = facts.Item(member, facts.ReadyItemSlot(member));
                if (kind == 0 || spell <= 0)
                {
                    return (0, NoRow);
                }
                var row = facts.ItemSpellRow(spell);
                return (GoodBadMagic(facts, row), row);
            }
            case GuardMode:
                return (-1, NoRow);
            case UseAllMode or TalkMode or ShopMode:
                return (1, NoRow);
            case SpecialMode:
                return (facts.SpecialOperation(member) == 4 ? 1 : 0, NoRow);
            default:
                return (0, NoRow);
        }
    }

    /// <summary>
    /// The kind of a member under the cursor on the party panel for the actor's readied action, as <see cref="TargetType"/> gives it (0 to 3) while the safe
    /// mode's override is held; without it -1 for a hostile action and -2 for a kind one, <paramref name="allowed"/> saying whether it may be done.
    /// </summary>
    // orig: RosterPointerType_ (d6spoke.c); as the original behaves: the magic as TargetPointerType_'s, the modes that forbid (fight, steal, guard, shop, inspect,
    // a special operation below the hide, the map), the actor itself, another member past the party or by the ready target, the safe mode, the dead
    public static int RosterType(IPointerFacts facts, int actor, int target, out bool allowed)
    {
        var mode = facts.ReadyMode(actor);
        var (magic, row) = Magic(facts, actor, mode);
        allowed = mode switch
        {
            FightMode or StealMode or GuardMode or ShopMode or InspectMode or MapMode => false,
            SpecialMode => (uint)facts.SpecialOperation(actor) > 3,      // C: cmp 3 and jbe, unsigned
            _ => true,
        };
        if (magic == TrapSpell || mode == InspectMode || mode == GuardMode)
        {
            allowed = false;
        }
        else if (actor == target)
        {
            allowed &= facts.ReadyTarget(actor) != 1;
        }
        else
        {
            allowed &= target < CreatureTable.PartySlots && facts.ReadyTarget(actor) != 2;
            if (facts.SafeMode > 0 && magic is 0 or -1 && (facts.SafeMode > 1 || !facts.SafeModeOverride))
            {
                allowed = false;
            }
        }
        // a dead member: only a resurrection reaches it
        if (facts.Creature(target).DeathState >= DeathStates.Dead && (row == NoRow || facts.Targeting(row) != Resurrect))
        {
            allowed = false;
        }
        var kind = magic != 0;
        if (facts.SafeModeOverride)
        {
            return allowed ? (kind ? 1 : 0) : (kind ? 3 : 2);
        }
        return kind ? -2 : -1;
    }

    /// <summary>
    /// The help line under a member's name on the party panel: with an action that may be done and a member that may be steered, the override's key; on the
    /// steered member the review's; on a standing or walking member the steering's.
    /// </summary>
    /// <param name="type">The member's kind (<see cref="RosterType"/>).</param>
    /// <param name="allowed">The readied action may be done on it.</param>
    /// <param name="selectable">The member may be steered (or is the steered one), without the override.</param>
    /// <param name="actor">The steered member.</param>
    /// <param name="target">The member under the cursor.</param>
    /// <param name="targetAction">The member's action (+0x108): 0 standing, 1 walking.</param>
    // orig: DrawRosterTargetName_ (d6spoke.c);: spokestr 159, 161, 160
    public static RosterHint RosterHintOf(int type, bool allowed, bool selectable, int actor, int target, int targetAction) =>
        type >= 0 ? RosterHint.None
        : selectable && allowed ? RosterHint.OverrideKey
        : target == actor ? RosterHint.Review
        : targetAction is 0 or 1 ? RosterHint.Select
        : RosterHint.None;

    /// <summary>The pointer over a member on the party panel: the target's kind under the override, else the plain pointer (the panel is outside the view).</summary>
    // orig: DrawRosterTargetName_ (d6spoke.c);: mousePtr[10 + type] for a type 0 to 3, else mousePtr[1] (the cursor off the view)
    public static GamePointer RosterPointer(int type) => type switch
    {
        0 => GamePointer.Target,
        1 => GamePointer.BlueTarget,
        2 => GamePointer.NoTarget,
        3 => GamePointer.NoBlueTarget,
        _ => GamePointer.Point,
    };

    /// <summary>A spell's kind for the pointer: its targeting byte, or 1 (kind) for a creature's own spell row (1000 and above).</summary>
    // orig: GoodBadMagic_ (combat.c)
    public static int GoodBadMagic(IPointerFacts facts, int row) => row >= SummonedRows ? 1 : facts.Targeting(row);
}
