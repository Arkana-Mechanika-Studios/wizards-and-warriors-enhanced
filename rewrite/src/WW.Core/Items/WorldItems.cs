using WW.Core.Physics;
using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.PartyMovement;
using WW.Core.World;

namespace WW.Core.Items;

/// <summary>What placing items in the world calls that is not the item rules': the objects, their geometry and the network.</summary>
// new: the seams of WorldItems, by the original callee each stands for
public interface IWorldItemSeams
{
    /// <summary>The level's areas: which interior holds a point, and whose map rectangle.</summary>
    // new: the one service in place of the per-caller InBSPArea_ and InBSPBounds_ seams
    ILevelAreas Areas { get; }

    /// <summary>Whether this machine may place items: not a network game, or its controller.</summary>
    // orig: _gMultiPlayer, _gController seam: the network
    bool MayPlace();

    /// <summary>A place moved from a start toward it until it meets the world (radius 256): where it ends.</summary>
    // orig: collide_seg2world_ (wcoll.c) seam: collision (called with 0, 1, 256.0)
    Vec3 Collide(Vec3 from, Vec3 to);

    /// <summary>Whether a place in a BSP area floats on lava (or water).</summary>
    // orig: bsp_floatlava_ (bsp.c) seam: the level's geometry
    bool FloatsOnLava(int bsp, ref Vec3 at);

    /// <summary>The ground's height under a place on the open terrain, raised by the supplied lift.</summary>
    // orig: D6_AdjustBase_ (deep6.c) seam: the terrain (only the place's height is used)
    float GroundHeight(Vec3 at, float lift);

    /// <summary>An item object of a kind is made at a place with a turn (the mode: 0 a box's, 2 dropped); its slot.</summary>
    // orig: CreateItemObject_ (scenload.c) seam: the objects
    int CreateItemObject(int kind, Vec3 place, Vec3 turn, int mode);

    /// <summary>A boxed item's object is set at its place and turn and put back in the world's lists (it falls out of the box).</summary>
    // orig: RemOList_, GraphObj_SetCenterRot_, Terrain_MoveObject_, AddOList_
    // orig: GraphObj_CalcCollBase_ seam: the objects
    void SettleBoxed(int slot, Vec3 place, Vec3 turn);

    /// <summary>A dropped object is marked: 196's object loses bit 1 of +0x74 (meaning UNCERTAIN), one on lava gains bit 0x10 of +0x7C.</summary>
    // orig: PutItemInTheWorld_ (treasure.c); its writes into the new GRAPHOBJ seam: the objects
    void MarkDropped(int slot, bool notSolid, bool onLava);

    /// <summary>The object keeps an instance (an extension of kind 2 with the 86 bytes).</summary>
    // orig: ObjExt_Create_ (objext.c), _gTerrObjExt seam: the object extensions
    void KeepInstance(int slot, InventoryItem instance);

    /// <summary>The network is told of a new item object.</summary>
    // orig: NetMsg_NEWITEM_ (network.c) seam: the network
    void NewItem(int slot);

    /// <summary>A terrain object is removed (the world list's purge).</summary>
    // orig: NetMsg_DELTERROBJ_ (network.c) seam: the objects
    void RemoveObject(int slot);

    /// <summary>How many places a creature's model has for attached objects.</summary>
    // orig: AddMonTreasure_ (treasure.c) seam; the creature's object +0x68 (model) byte +0x690: the model
    int AttachPlaces(int mon);

    /// <summary>Whether something is attached at a place (the attachments array's entry is not null).</summary>
    // orig: AddMonTreasure_ (treasure.c) seam; the creature's object +0x5C (attachments): the objects
    bool Attached(int mon, int place);

    /// <summary>The object attached at a place falls to the ground with a turn of its own (the draw given); the item object it became.</summary>
    // orig: AddMonTreasure_ (treasure.c) seam
    // its first loop: GraphObj_UnAttachObject_, AttachToItemObject_, GraphObj_UpdateMatrix_, InBSPArea_, collide_seg2world_,
    // D6_AdjustBase_, bsp_floatlava_, Terrain_MoveObject_, AddOList_, GraphObj_CalcCollBase_: the objects and their geometry
    int DropAttached(int mon, int place, int turn);

    /// <summary>The network is told the object at a place came off.</summary>
    // orig: NetMsg_DETACHITEM_ (network.c) seam: the network
    void Detached(int mon, int place, int slot);

    /// <summary>A creature's weapon object is reset after its loot fell.</summary>
    // orig: ResetMonsterWeapon_ (monster.c) seam: the objects
    void ResetWeapon(int mon);

    /// <summary>The collision lift of a creature's model (its object +0x68, +0x6A0: half the model's height), what its loot is dropped above its feet by.</summary>
    // orig: gMonster[mon].gobj->model +0x6A0 seam: the model
    float ModelHeight(int mon);

    /// <summary>The gold an NPC carries (its NPC record +0x20).</summary>
    // orig: gMonster[mon] +0x118 (the NPC record) +0x20 seam: NPCs
    int NpcGold(int mon);

    /// <summary>The NPC's gold is set.</summary>
    // orig: gMonster[mon] +0x118 (the NPC record) +0x20 seam: NPCs
    void SetNpcGold(int mon, int gold);
}

/// <summary>
/// Items lying in the world: dropping one near a place (or boxing one out of a chest), the list of dropped items that is purged when nobody stands near,
/// a dead creature's loot and an NPC's gold falling where it stood, the items a quest needs, and whether a kind exists anywhere.
/// </summary>
// orig: PutItemInTheWorld_, BoxItemInTheWorld_, DropItemInTheWorld_, InitWorldItemList_
// orig: AddWorldItemList_ (treasure.c)
// orig: DelWorldItemList_, PurgeWorldItemList_, NPCGoldToBag_, AddMonTreasure_
// orig: DropMonReqItems_ (treasure.c)
// orig: WorldItemExists_ (monster.c); as the original behaves; tests: WW.FunctionTests WorldItemAdapters
public sealed class WorldItems(IReadOnlyList<ItemKind> kinds, LevelObjects objects, CreatureTable table, Party party, ObjectWorld world, TrigTables trig, GameRandom random,
    IWorldItemSeams seams)
{
    /// <summary>How many entries the world item list has.</summary>
    public const int ListSize = 512;

    /// <summary>A failed box placement (<c>BoxItemInTheWorld_</c>).</summary>
    public const int NotBoxed = -1;

    private const int FreeEntry = -1, Angles = 1024, AngleMask = 0x3FF;
    private const int DropMode = 2, DropRadius = 512, NotSolidKind = 0xC4, StatueKind = 850, SpokeTwoKind = 118, SpokeTwo = 2;
    private const float DropLift = 256f, GroundLift = 128f, LeaveDistance = 18432f;

    /// <summary>The dropped items' slots, -1 free (<c>WorldItemList</c>).</summary>
    // orig: _WorldItemList (treasure.c; helper W found the base by InitWorldItemList_'s writes)
    public int[] List { get; } = Enumerable.Repeat(FreeEntry, ListSize).ToArray();

    /// <summary>The last entry the purge looked at (<c>gWorldItemIdx</c>).</summary>
    // orig: _gWorldItemIdx (treasure.c)
    public int PurgeIndex;

    /// <summary>The level's spoke (<c>gSpokeNumber</c>): in spoke 2, kind 118 is not listed.</summary>
    public int Spoke;

    /// <summary>The list is emptied.</summary>
    // orig: InitWorldItemList_ (treasure.c); as the original behaves
    public void ClearList()
    {
        Array.Fill(List, FreeEntry);
        PurgeIndex = 0;
    }

    /// <summary>A dropped object is listed in the first free entry, unless its kind is bound (it never goes) or it is kind 118 in spoke 2.</summary>
    // orig: AddWorldItemList_ (treasure.c); as the original behaves; C: the data word is read whether or not the object exists
    public void AddToList(int slot)
    {
        var kind = objects.Data[slot];
        if ((kinds[kind].Flags & ItemKind.Bound) != 0 || (kind == SpokeTwoKind && Spoke == SpokeTwo))
        {
            return;
        }
        var free = Array.IndexOf(List, FreeEntry);
        if (free >= 0)
        {
            List[free] = slot;
        }
    }

    /// <summary>Every entry of a slot is freed.</summary>
    // orig: DelWorldItemList_ (treasure.c); as the original behaves
    public void RemoveFromList(int slot)
    {
        for (var i = 0; i < ListSize; i++)
        {
            if (List[i] == slot)
            {
                List[i] = FreeEntry;
            }
        }
    }

    /// <summary>
    /// The purge looks at the next entries in turn: a listed object that still exists is removed from the world unless it is bound or kind 850 (those leave
    /// the list instead), or a party member in play (the active one, or one not dying) stands within 18,432.
    /// </summary>
    // orig: PurgeWorldItemList_ (treasure.c); as the original behaves; C: the distance is DeltaVec_'s length, compared as the float's bits (signed int)
    public void Purge(int count, int activeMember)
    {
        while (--count != -1)
        {
            PurgeIndex = (PurgeIndex + 1) % ListSize;
            var slot = List[PurgeIndex];
            if (slot == FreeEntry || objects[slot] is not { } o)
            {
                continue;
            }
            var remove = true;
            var kind = objects.Data[slot];
            if ((kinds[kind].Flags & ItemKind.Bound) != 0 || kind == StatueKind)
            {
                RemoveFromList(slot);
                remove = false;
            }
            for (var m = 0; m < Party.Size && remove; m++)
            {
                var c = table[m];
                if (c.InUse != 0 && (m == activeMember || c.DeathState == 0)
                    && X87.BitsBelow(PartyOrders.Distance(c.Position, o.Place), LeaveDistance))
                {
                    remove = false;
                }
            }
            if (remove)
            {
                seams.RemoveObject(slot);
            }
        }
    }

    /// <summary>
    /// An item of a kind is dropped near a place: a random way and a distance from half the radius to all of it, lifted, then put on the ground (the BSP's
    /// floor or the terrain's); the object is made with a random turn, marked, given the instance it keeps, and told. Its slot, or 0 when this machine may not
    /// place items or the kind has no model.
    /// </summary>
    // orig: PutItemInTheWorld_ (treasure.c); as the original behaves
    // C: the distance is radius/2 (toward 0) plus a draw below it; x and z are the int times sin/cos (a double) plus the place, stored as floats;
    // on the terrain the height is raised to the ground's when below it (fcomp; jae)
    public int Put(int kind, Vec3 at, float lift, int radius, int mode, InventoryItem? instance)
    {
        if (!seams.MayPlace() || kinds[kind].Model <= 0)
        {
            return 0;
        }
        var angle = random.Next(Angles) & AngleMask;
        var half = radius / 2;
        var distance = random.Next(half) + half;
        var place = new Vec3((float)((double)distance * trig.Sine(angle) + at.X), (float)((double)at.Y + lift), (float)((double)distance * trig.Cosine(angle) + at.Z));
        var onLava = false;
        var bsp = seams.Areas.AreaAt(at);
        if (bsp != -1)
        {
            place = seams.Collide(at, place);
            onLava = seams.FloatsOnLava(bsp, ref place);
        }
        else
        {
            var ground = seams.GroundHeight(place, GroundLift);
            if (!(place.Y >= ground))
            {
                place = place with { Y = ground };
            }
        }
        var turn = new Vec3(0f, random.Next(Angles), 0f);
        var slot = seams.CreateItemObject(kind, place, turn, mode);
        if (kind == NotSolidKind || onLava)
        {
            seams.MarkDropped(slot, kind == NotSolidKind, onLava);
        }
        if (instance is not null)
        {
            seams.KeepInstance(slot, instance);
        }
        seams.NewItem(slot);
        return slot;
    }

    /// <summary>The rules the game plays with: switch KD-1 (Classic, the original's, unless set).</summary>
    public RuleSets.GameRules GameRules { get; init; } = RuleSets.GameRules.Classic;

    /// <summary>An item dropped near a place (radius as given, lifted 256, the dropped mode) and listed for the purge; its slot or 0.</summary>
    // orig: DropItemInTheWorld_ (treasure.c); as the original behaves
    public int Drop(int kind, Vec3 at, int radius, InventoryItem? instance)
    {
        var slot = Put(kind, at, DropLift, radius, DropMode, instance);
        if (slot != 0)
        {
            if (GameRules.IsOn(RuleSets.RuleSwitches.DroppedItemsSlideOff) && world.TerrainObjects.TryGetValue(slot, out var body))
            {
                body.SlidesOffTops = true;    // Fixed (KD-1): a member's drop or a creature's loot slides off a low object's top
            }
            AddToList(slot);
        }
        return slot;
    }

    /// <summary>
    /// An item of a kind falls out of a box: a random way and a distance below the radius at the box's height (1 when it is 0), a turn of -128 to 127, a
    /// tilt from the box's (256 or 768 added, then 0 to 127 less 64) and -64 to 63; the object is made, settled and told. Its slot, or -1.
    /// </summary>
    // orig: BoxItemInTheWorld_ (treasure.c)
    // as the original behaves; C: a height whose bits but the sign are 0 becomes 1.0f; the tilt's sum is a double, stored as a float
    public int Box(int kind, Vec3 at, Vec3 boxTurn, int radius)
    {
        if (!seams.MayPlace() || kinds[kind].Model <= 0)
        {
            return NotBoxed;
        }
        var angle = random.Next(Angles) & AngleMask;
        var distance = random.Next(radius);
        var y = at.Y == 0f ? 1f : at.Y;
        var place = new Vec3((float)((double)distance * trig.Sine(angle) + at.X), y, (float)((double)distance * trig.Cosine(angle) + at.Z));
        var turnX = (float)(random.Next(256) - 128);
        var tiltBase = random.Next(2) != 0 ? boxTurn.Y + 256.0 : boxTurn.Y + 768.0;
        var turnY = (float)(random.Next(128) + tiltBase + -64.0);
        var turnZ = (float)(random.Next(128) - 64);
        var turn = new Vec3(turnX, turnY, turnZ);
        var slot = seams.CreateItemObject(kind, place, turn, 0);
        seams.SettleBoxed(slot, place, turn);
        seams.NewItem(slot);
        return slot;
    }

    /// <summary>An NPC's gold falls as bags (kinds 50 to 59, the largest that its gold passes, each taking 15 up to 10,000), each dropped where it stands at its model's height and listed.</summary>
    // orig: NPCGoldToBag_ (treasure.c); as the original behaves; C: the gold left is clamped at 0 and written back before each drop
    public void NpcGold(int mon)
    {
        var gold = seams.NpcGold(mon);
        if (gold <= 0)
        {
            return;
        }
        do
        {
            var bag = LastFloorPassed(gold);
            var (kind, take) = bag < 0 ? (FirstBag, BagTakes[0]) : (FirstBag + bag + 1, BagTakes[bag + 1]);
            gold -= take;
            if (gold < 0)
            {
                gold = 0;
            }
            seams.SetNpcGold(mon, gold);
            Drop(kind, FeetAndHeight(mon), DropRadius, null);
        }
        while (gold > 0);
    }

    private const int FirstBag = 50;

    // the index of the last bag floor the gold passes, -1 none
    private static int LastFloorPassed(int gold)
    {
        var found = -1;
        for (var i = 0; i < BagFloors.Length; i++)
        {
            if (gold > BagFloors[i])
            {
                found = i;
            }
        }
        return found;
    }
    // the bag chosen is the first whose floor the gold does not pass: 15, 25, 50, 100, 250, 500, 1000, 2500, 5000, else the tenth (59) taking 10,000
    private static ReadOnlySpan<int> BagFloors => [15, 25, 50, 100, 250, 500, 1000, 2500, 5000];
    private static ReadOnlySpan<int> BagTakes => [15, 25, 50, 100, 250, 500, 1000, 2500, 5000, 10000];

    // the creature's place lifted by its model's height (a float sum, stored)
    private Vec3 FeetAndHeight(int mon)
    {
        var p = table[mon].Position;
        return p with { Y = p.Y + seams.ModelHeight(mon) };
    }

    /// <summary>
    /// A dead creature's treasure falls (when this machine may place items): what is attached to its model drops first, then an NPC's gold and stock, or a
    /// creature's loot, each kind dropped where it stood and cleared; its weapon object is reset.
    /// </summary>
    // orig: AddMonTreasure_ (treasure.c); as the original behaves; C: an NPC is a creature with a species (+0x114); its stock's prices are cleared with it
    public void CreatureTreasure(int mon)
    {
        if (!seams.MayPlace())
        {
            return;
        }
        for (var place = 0; place < seams.AttachPlaces(mon); place++)
        {
            DropAttached(mon, place);
        }
        var at = FeetAndHeight(mon);
        var c = table[mon];
        if (c.Species != 0)
        {
            NpcGold(mon);
            for (var i = 0; i < c.NpcStock.Length; i++)
            {
                if (c.NpcStock[i] > 0)
                {
                    Drop(c.NpcStock[i], at, DropRadius, null);
                    c.NpcStock[i] = 0;
                    c.NpcPrices[i] = 0;
                }
            }
        }
        else
        {
            for (var i = 0; i < c.Loot.Length; i++)
            {
                if (c.Loot[i] > 0)
                {
                    Drop(c.Loot[i], at, DropRadius, null);
                    c.Loot[i] = 0;
                }
            }
        }
        seams.ResetWeapon(mon);
    }

    // what hangs on a place of the creature's model falls with a turn drawn, is listed and told; nothing where the place is empty
    private void DropAttached(int mon, int place)
    {
        if (seams.Attached(mon, place))
        {
            var slot = seams.DropAttached(mon, place, random.Next(Angles));
            AddToList(slot);
            seams.Detached(mon, place, slot);
        }
    }

    /// <summary>The arrows stuck in a creature (what hangs on its model's places 0 to 6) fall to the ground as items, each turned by a draw, and are listed.</summary>
    // orig: DropArrowAttachments_ (treasure.c); as the original behaves: AddMonTreasure_'s first loop over the places 0 to 6 only
    // C: it does not ask whether this machine may place items
    public void DropArrows(int mon)
    {
        for (var place = 0; place < seams.AttachPlaces(mon) && place <= LastArrowPlace; place++)
        {
            DropAttached(mon, place);
        }
    }

    private const int LastArrowPlace = 6;

    /// <summary>A creature's bound items (what a quest needs) fall where it stands, from an NPC's stock or a creature's loot, and are cleared.</summary>
    // orig: DropMonReqItems_ (treasure.c); as the original behaves
    public void DropRequired(int mon)
    {
        if (!seams.MayPlace())
        {
            return;
        }
        var at = FeetAndHeight(mon);
        var c = table[mon];
        var npc = c.Species != 0;
        var carried = npc ? c.NpcStock : c.Loot;
        for (var i = 0; i < carried.Length; i++)
        {
            var kind = carried[i];
            if (kind > 0 && (kinds[kind].Flags & ItemKind.Bound) != 0)
            {
                Drop(kind, at, DropRadius, null);
                carried[i] = 0;
                if (npc)
                {
                    c.NpcPrices[i] = 0;
                }
            }
        }
    }

    /// <summary>Whether an item of a kind exists: carried by a party member in play, or lying in the world among the level's objects.</summary>
    // orig: WorldItemExists_ (monster.c); as the original behaves; the party is gPartyI's order, the members' items searched by PCHaveItem_
    public bool Exists(int kind)
    {
        foreach (var m in world.Party)
        {
            if (table[m].InUse != 0 && Inventory.Find(party[m]!, kind) >= 0)
            {
                return true;
            }
        }
        for (var slot = objects.First; slot < objects.End; slot++)
        {
            if (objects[slot] is { IsItem: true } && objects.Data[slot] == kind)
            {
                return true;
            }
        }
        return false;
    }
}
