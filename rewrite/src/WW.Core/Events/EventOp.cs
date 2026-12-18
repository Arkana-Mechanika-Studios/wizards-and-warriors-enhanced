namespace WW.Core.Events;

/// <summary>The instructions of the event code. Names follow the SDK's disassembler (docs/formats/data.md section 5.2); the semantics are the original's handlers.</summary>
// orig: ExecuteEventCode_ (events.c): its jump table of 86 cases; ProcessEventQueue_ (events.c) for the queued ones
public static class EventOp
{
    // new: a delayed script may still operate the level after its actor has left.
    // Stop at the first instruction that would need that actor, including branch tests.
    internal static bool NeedsActor(int op) => op is
        PcBlessing or TextMessage or IfHasItem or GotoBsp or GotoBspTerrain or EnterTown or
        MagicPool or MagicFire or IfUsingItem or DamageMember or UsedItemGone or UsedItemCharge or
        MoveToNavTerrain or Teleport or RotateToNav or EffectAtMember or MoveToNav or Ladder or
        SpawnMonster or ItemToItem or IfEquipped or SetQuestFlagIf;

    internal const int MagicPool = 0x27;
    internal const int MagicFire = 0x28;
    internal const int IfUsingItem = 0x2C;
    internal const int DamageMember = 0x2D;
    internal const int UsedItemGone = 0x30;
    internal const int UsedItemCharge = 0x31;
    internal const int MoveToNavTerrain = 0x39;
    internal const int Teleport = 0x3B;
    internal const int RotateToNav = 0x3D;
    internal const int EffectAtMember = 0x42;
    internal const int MoveToNav = 0x45;
    internal const int Ladder = 0x4A;
    internal const int SpawnMonster = 0x4C;
    internal const int ItemToItem = 0x50;
    internal const int IfEquipped = 0x51;
    internal const int SetQuestFlagIf = 0x53;

    /// <summary>Stops the routine.</summary>
    public const int End = 0x01;
    /// <summary>Stops the routine (the editor's second ending).</summary>
    public const int End2 = 0x02;
    /// <summary>Jumps.</summary>
    public const int Goto = 0x03;
    /// <summary>Jumps when a world state is set.</summary>
    public const int IfState = 0x04;
    /// <summary>Queued: opens a door (moves its entity toward the end of its track).</summary>
    public const int OpenDoor = 0x05;
    /// <summary>Queued: closes a door.</summary>
    public const int CloseDoor = 0x06;
    /// <summary>Queued: waits.</summary>
    public const int Delay = 0x07;
    /// <summary>Sets a world state.</summary>
    public const int SetState = 0x08;
    /// <summary>Flips a world state's bit 0.</summary>
    public const int ToggleState = 0x09;
    /// <summary>Sets a switch and its ring.</summary>
    public const int SetSwitch = 0x0A;
    /// <summary>Flips a switch and its ring.</summary>
    public const int ToggleSwitch = 0x0B;
    /// <summary>Arms a trigger.</summary>
    public const int EnableTrigger = 0x0C;
    /// <summary>Disarms a trigger.</summary>
    public const int DisableTrigger = 0x0D;
    /// <summary>Arms a bound area.</summary>
    public const int EnableBound = 0x0E;
    /// <summary>Disarms a bound area.</summary>
    public const int DisableBound = 0x0F;
    /// <summary>Enables a switch.</summary>
    public const int EnableSwitch = 0x10;
    /// <summary>Disables a switch.</summary>
    public const int DisableSwitch = 0x11;
    /// <summary>Puts an item in the world.</summary>
    public const int CreateItem = 0x12;
    /// <summary>A shrine's or pool's gift to a member.</summary>
    public const int PcBlessing = 0x17;
    /// <summary>Changes the weather.</summary>
    public const int SetWeather = 0x19;
    /// <summary>Starts an encounter group.</summary>
    public const int GenMonster = 0x1B;
    /// <summary>Shows a message.</summary>
    public const int TextMessage = 0x1C;
    /// <summary>Jumps when the party has an item.</summary>
    public const int IfHasItem = 0x1E;
    /// <summary>Takes the party to a nav point of another BSP.</summary>
    public const int GotoBsp = 0x21;
    /// <summary>Takes the party to a nav point of another BSP, on the terrain.</summary>
    public const int GotoBspTerrain = 0x22;
    /// <summary>Queued: opens a double door.</summary>
    public const int OpenDouble = 0x23;
    /// <summary>Queued: closes a double door.</summary>
    public const int CloseDouble = 0x24;
    /// <summary>Held creatures rise.</summary>
    public const int ReleaseMonsters = 0x25;
    /// <summary>Loads a segment of another spoke.</summary>
    public const int LoadSegment = 0x2A;
    /// <summary>Jumps when every member is inside a bound area.</summary>
    public const int IfAllInBound = 0x2B;
    /// <summary>Queued: moves an entity a distance.</summary>
    public const int MoveEntity = 0x2F;
    /// <summary>Runs a trigger's routine.</summary>
    public const int CallEvent = 0x37;
    /// <summary>Sets a world state to the operand's "not".</summary>
    public const int SetNotState = 0x38;
    /// <summary>Takes the party to a town.</summary>
    public const int EnterTown = 0x4F;
    /// <summary>The highest opcode the handler table holds.</summary>
    public const int Last = 0x56;
}
