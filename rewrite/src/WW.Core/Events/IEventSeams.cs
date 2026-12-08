namespace WW.Core.Events;

/// <summary>What a BSP entity's move came to: its end bits, where it stands, and whether something in its way stopped it.</summary>
/// <param name="Flags">0, or <see cref="DoorMover.ReachedFar"/> (the sign bit: the end the open direction leads to) or <see cref="DoorMover.ReachedNear"/>; -1 for an unknown entity.</param>
/// <param name="Position">Where its track stands: how far it has slid, or the angle it has turned to.</param>
/// <param name="Stopped">Something in its way stopped it (<c>g_EntityStopFlag</c>, which the move clears first).</param>
// new: MoveEntity_'s return value, its out parameter and the global it leaves, as one value
// orig: _g_EntityStopFlag (entity.c); the global
public readonly record struct EntityMove(int Flags, float Position, bool Stopped);

/// <summary>The work of the event code that lies outside the walk's rules, each named after the original callee or instruction it stands for.</summary>
// orig: ExecuteEventCode_, ProcessEventQueue_, CheckEvents_, CheckBounds_, CheckSpecials_
// orig: HitLinkSwitch_, CheckHoldTrigger_
// their callees (events.c, monster.c)
public interface IEventSeams
{
    // ---- callees the walk has: ported elsewhere or here, bound by the walk ----

    /// <summary>Moves entity <paramref name="entity"/> of BSP slot <paramref name="bsp"/> along its track; mode 1 toward its far end, 0 back.</summary>
    // orig: MoveEntity_ (entity.c); ported as DoorMover
    EntityMove MoveEntity(int bsp, int entity, float step, int hull, int mode);

    /// <summary>Whether BSP slot <paramref name="bsp"/> is loaded (<c>bspListBSP[n] != 0</c>).</summary>
    // orig: _bspListBSP (bspfile.c)
    bool BspLoaded(int bsp);

    /// <summary>The index of nav point <paramref name="id"/> of a BSP.</summary>
    // orig: GetNavPntIdx_ (nav_sys.c)
    int NavPointIndex(int bsp, int id);

    /// <summary>Sets or clears bit 0 of a BSP nav point's flags (+0x1C): a closed door blocks the way through it.</summary>
    // orig: ProcessEventQueue_ (events.c): its stores to the nav table (BSPFILE +0x7C94)
    void MarkNavPoint(int bsp, int index, bool blocked);

    /// <summary>A target for a creature that rises: a member of the party.</summary>
    // orig: FindATarget_ (genenc.c); ported as PartyTargets
    int FindATarget(int fallback);

    /// <summary>Sets a creature's target.</summary>
    // orig: Monster_SetTarget_ (monster.c)
    void SetTarget(int creature, int target, int flag);

    /// <summary>The player a party member belongs to, -1 none.</summary>
    // orig: PlayerIndex_ (deep6.c) on the member's record's first word
    int PlayerOf(int member);

    /// <summary>Whether member <paramref name="member"/> carries item <paramref name="item"/> (<c>PCHaveItem_</c> answers its slot, or below 0).</summary>
    // orig: PCHaveItem_ (townsmit.c)
    int MemberHasItem(int member, int item);

    // ---- drawing, sound, network: nothing the rules read back ----

    /// <summary>Starts and stops the props' sounds by the listener's distance.</summary>
    // orig: DoPropSFX_ (events.c)
    void PropSounds(int listener);

    /// <summary>Steps the props' animations.</summary>
    // orig: DoPropAnimation_ (events.c)
    void PropAnimation();

    /// <summary>The obelisk level's own events (spoke 10).</summary>
    // orig: HandleObelisks_ (events.c)
    void Obelisks();

    /// <summary>Starts (mode 0) or stops (mode 1) a moving entity's sound.</summary>
    // orig: DoEventEntitySFX_ (events.c)
    void EntitySound(int bsp, int entity, int sound, int mode, int slot);

    /// <summary>Tells the other players where an entity is.</summary>
    // orig: NetMsg_MOVENT_ (network.c)
    void TellEntityMove(int bsp, int entity, float position, int navPoint, int blocked);

    /// <summary>Level 2's crusher reached its end: the props of kind 118 in bound area 23 are crushed.</summary>
    // orig: BACheckCrushItem_ (events.c)
    void CrushProps();

    /// <summary>Runs a switch prop's animation forward (0) or back (1).</summary>
    // orig: ATQAnimSet_ (atqlist.c)
    void AnimateSwitchProp(int objectSlot, int backward);

    /// <summary>Whether a switch prop's animation set is loaded.</summary>
    // orig: ASetLoaded_ (asets.c)
    bool SwitchPropAnimationLoaded(int objectSlot);

    /// <summary>A switch prop shows the last frame of one of its model's sequences at once (its object's frame +0x20).</summary>
    // orig: SetLinkSwitch_ (events.c); gTerrObj[slot]->frame from the model's sequence table (+0x82, six bytes each: +0x84, +0x8A)
    void ShowSwitchPropEnd(int objectSlot, int sequence);

    /// <summary>Hides or shows a group of a prop's polygons.</summary>
    // orig: GraphObj_HidePolys_ (graphobj.c)
    void HidePolygons(int objectSlot, int group, int hide);

    // ---- the instructions not ported: each named, called with its operands' values ----

    /// <summary>An instruction of the event code that is not ported: its opcode and its operands' values. A conditional one answers whether to jump.</summary>
    // orig: ExecuteEventCode_ (events.c)
    // the cases of CREATEITEM, PCBLESSING, SETWEATHER, GENMONSTER, TEXTMSG, IFHASITEM, GOTOBSP, GOTOBSPTERR, EFXATOBJ, MAGICPOOL,
    // MAGICFIRE, TWIDDLEPROP, LOADSEGMENT, IFUSINGITEM, DAMAGEPC, SHOWTEXT, the used item, the occupied slots, the effects, MOVETONAV, COMBO4, TELEPORT, IFOBJINBOUND, ROTATETONAV,
    // the switch-state copies, ANIMOBJ, SWAPOBJPOS, IFSWITCHON, PLAYSFX, HIDEPOLYS, CHANGEITEMS, LADDER, SPAWNMONSTER, SETNAVFLAG, ENTERTOWN, ITEMTOITEM, IFEQUIPPED, MOVEPROP,
    // SETQFLAGIF, ENDGAME, IFMONALIVE, PROPWALK
    bool Instruction(EventInstruction instruction);
}

/// <summary>An instruction handed to <see cref="IEventSeams.Instruction"/>.</summary>
/// <param name="Opcode">Its opcode.</param>
/// <param name="Operands">Its operands' values, read from the trigger's data.</param>
/// <param name="Who">Whom the routine runs for: a creature slot, or -1 the world.</param>
/// <param name="Jumps">It has a jump target: a conditional instruction.</param>
// new: one value for every instruction not ported
public sealed record EventInstruction(int Opcode, IReadOnlyList<int> Operands, int Who, bool Jumps);
