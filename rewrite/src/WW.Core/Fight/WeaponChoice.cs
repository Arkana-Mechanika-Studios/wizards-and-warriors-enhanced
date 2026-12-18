using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.PartyMovement;
using WW.Core.World;

namespace WW.Core.Fight;

/// <summary>
/// Which weapon reaches a target, and readying it: a member's hand slots or a creature's carried kinds are tested (a weapon in play, close weapons by their reach,
/// thrown and shot ones by their least distance and the water, a bow by its ammunition), the second weapon is swapped in when only it fits, and after a fight a
/// member's quiver or thrown weapons are readied again.
/// </summary>
// orig: EvaluateWeaponInSlot_ (combat.c), SwapWeaponEquip_ (combat.c), EquipWeaponInRange_ (combat.c); as the original behaves
// orig: MONEvaluateWeaponInSlot_ (combat.c), MONSwapWeaponEquip_ (combat.c), MONEquipWeaponInRange_ (combat.c); as the original behaves
// orig: NextQuiverSlot_ (combat.c), NextHurlSlot_ (combat.c), PCReQuiver_ (combat.c), CombatWeaponRange_ (trange.c)
// as the original behaves; tests: WW.FunctionTests WeaponAdapters
public sealed class WeaponChoice(CreatureTable table, ObjectWorld world, Party party, IReadOnlyList<ItemKind> items, IFightDeedSeams seams)
{
    /// <summary>What the tests answer: the weapon fits, or it does not.</summary>
    public const int Fits = 0, Unfit = -1;

    /// <summary>The member's ready slots (<see cref="PartyMember.Ready"/>) of its hand's weapon and of its second weapon.</summary>
    public const int HandSlot = Hand, SecondHandSlot = SecondHand;

    private const int NoSlot = -1;
    private const int Hand = 0, SecondHand = 2, AmmunitionSlot = 4, OffHand = 1, Belt = 3;
    private const int Fists = 56, WornWeapon = 66, WornBow = 67, FirstPouch = 68, LastPouch = 70;
    private const int UnderwaterCrossbow = 155, UnderwaterSpear = 559;
    private const int SmallestRadius = 512;
    private const double ReachMargin = 64.0;

    /// <summary>Whether the member's weapon in a slot can be used on the target: <see cref="Fits"/> or <see cref="Unfit"/>.</summary>
    // orig: EvaluateWeaponInSlot_ (combat.c); as the original behaves
    public int MemberWeapon(int member, int target, int slot)
    {
        if (slot == NoSlot)
        {
            return Unfit;
        }
        var pc = party[member]!;
        var item = pc.Items[slot].Id;
        if (item == 0)
        {
            return Unfit;
        }
        if (!Usable(member, target, item))
        {
            return Unfit;
        }
        if (items[item].WeaponKind != ItemKind.Bow)
        {
            return Fits;
        }
        var quiver = pc.Ready[AmmunitionSlot];
        if (quiver == NoSlot)
        {
            return Unfit;
        }
        var arrow = pc.Items[quiver].Id;
        return arrow != 0 && items[item].AmmunitionKind == items[arrow].WeaponKind ? Fits : Unfit;
    }

    /// <summary>Whether the creature's weapon of a kind can be used on the target: <see cref="Fits"/> or <see cref="Unfit"/>.</summary>
    // orig: MONEvaluateWeaponInSlot_ (combat.c); as the original behaves
    public int CreatureWeapon(int mon, int target, int item)
    {
        if (item <= 0 || !Usable(mon, target, item))
        {
            return Unfit;
        }
        if (items[item].WeaponKind != ItemKind.Bow)
        {
            return Fits;
        }
        var arrow = table[mon].Equipment[AmmunitionSlot];
        return arrow > 0 && items[item].AmmunitionKind == items[arrow].WeaponKind ? Fits : Unfit;
    }

    // orig: EvaluateWeaponInSlot_, MONEvaluateWeaponInSlot_ (combat.c)
    // their shared middle: a target in play, a weapon, its reach or its least distance
    // C: fild least; fcomp distance; jbe: a least distance above the distance is unfit, unordered is not
    private bool Usable(int mon, int target, int item)
    {
        if (table[target].InUse == 0)
        {
            return false;
        }
        var kind = items[item];
        if (kind.Category != ItemKind.Weapon)
        {
            return false;
        }
        if (kind.WeaponKind == ItemKind.CloseWeapon)
        {
            return Reaches(mon, target, item);
        }
        var distance = PartyOrders.Distance(world.CreatureObjects[mon].CollisionBase, world.CreatureObjects[target].CollisionBase);
        if (X87.Above(kind.MinimumReach, distance))
        {
            return false;
        }
        return (table[mon].Flags & MoveFlags.HeadUnder) == 0 || item == UnderwaterCrossbow || item == UnderwaterSpear;
    }

    /// <summary>
    /// Whether a close weapon reaches from one creature to another: neither stands too far above the other (a third of the reach above the attacker's top, a quarter above the
    /// defender's), and on the ground the distance is below the reach widened by both models' radii past 512, plus 64.
    /// </summary>
    // orig: CombatWeaponRange_ (trange.c); as the original behaves
    // C: y + height + reach/3 is summed in the register (a double); each radius is chopped (__CHP) and stored, at least 512; the reach plus 64 is chopped too;
    // the distance is DeltaVec_'s from the attacker to the defender's place at the attacker's height; jae and seta are false when unordered
    public bool Reaches(int attacker, int defender, int item)
    {
        if (defender == NoSlot)
        {
            return false;
        }
        var reach = items[item].Reach;
        var a = table[attacker];
        var b = table[defender];
        if (!((double)a.Position.Y + a.Height + reach / 3 >= b.Position.Y))
        {
            return false;
        }
        if (!((double)b.Position.Y + b.Height + reach / 4 >= a.Position.Y))
        {
            return false;
        }
        var limit = HorizontalReach(attacker, defender, reach);
        var distance = PartyOrders.Distance(a.Position, b.Position with { Y = a.Position.Y });
        return (double)limit > distance;
    }

    /// <summary>How close to walk if neither hand can strike yet. A ranged weapon has no melee approach.</summary>
    public int MeleeReach(int member, int target)
    {
        var pc = party[member]!;
        return Math.Max(Reach(pc.Ready[Hand]), Reach(pc.Ready[SecondHand]));

        int Reach(int slot)
        {
            if (slot == NoSlot || pc.Items[slot].Id == 0) return 0;
            var item = items[pc.Items[slot].Id];
            return item.Category == ItemKind.Weapon && item.WeaponKind == ItemKind.CloseWeapon
                ? HorizontalReach(member, target, item.Reach) : 0;
        }
    }

    private int HorizontalReach(int attacker, int defender, int reach)
    {
        var ra = AtLeastSmallest(X87.Chop(world.CreatureObjects[attacker].ModelRadius));
        var rb = AtLeastSmallest(X87.Chop(world.CreatureObjects[defender].ModelRadius));
        reach += rb - SmallestRadius + (ra - SmallestRadius);
        return X87.Chop(reach + ReachMargin);
    }

    // a model's radius as the reach counts it (cmp 0x200; jge)
    private static int AtLeastSmallest(int radius) => radius < SmallestRadius ? SmallestRadius : radius;

    /// <summary>The member readies whichever of its two weapons reaches the target; <see cref="Unfit"/> when neither does, the first kept unless only the thrown one is first.</summary>
    // orig: EquipWeaponInRange_ (combat.c); checked against the original
    public int ReadyMember(int member, int target)
    {
        var pc = party[member]!;
        var first = pc.Ready[Hand];
        var second = pc.Ready[SecondHand];
        if (MemberWeapon(member, target, second) != Fits)
        {
            if (MemberWeapon(member, target, first) == Fits)
            {
                return Fits;
            }
            if (ThrownBeforeClose(pc.ItemIdAt(first), pc.ItemIdAt(second)))
            {
                SwapMember(member);
            }
            return Unfit;
        }
        if (MemberWeapon(member, target, first) != Fits || ThrownBeforeClose(pc.ItemIdAt(first), pc.ItemIdAt(second)))
        {
            SwapMember(member);
        }
        return Fits;
    }

    /// <summary>The creature readies whichever of its two weapons reaches the target; <see cref="Unfit"/> when neither does.</summary>
    // orig: MONEquipWeaponInRange_ (combat.c); checked against the original
    // C: b is the first hand's kind, a the second's; both are tested again where the original does
    public int ReadyCreature(int mon, int target)
    {
        var c = table[mon];
        var first = c.Equipment[Hand];
        var second = c.Equipment[SecondHand];
        if (CreatureWeapon(mon, target, second) != Fits)
        {
            if (CreatureWeapon(mon, target, first) != Fits)
            {
                if (ThrownBeforeClose(first, second))
                {
                    SwapCreature(mon);
                }
                return Unfit;
            }
            return Fits;
        }
        if (CreatureWeapon(mon, target, first) != Fits || ThrownBeforeClose(first, second))
        {
            SwapCreature(mon);
        }
        return Fits;
    }

    // the first weapon thrown or shot, the second a close one: the close one goes to hand
    private bool ThrownBeforeClose(int first, int second) => items[first].WeaponKind != ItemKind.CloseWeapon && items[second].WeaponKind == ItemKind.CloseWeapon;

    /// <summary>The player's request to swap a member's hands (single play: the message's local half runs at once): done when the member's creature is in use.</summary>
    // orig: NetMsg_REQSWAPWEAP_ (network.c); the gMonster word at +8 tested, then SwapWeaponEquip_
    public void RequestSwap(int member)
    {
        if (table[member].InUse != 0)
        {
            SwapMember(member);
        }
    }

    // orig: SwapWeaponEquip_ (combat.c); as the original behaves: the hand's slot and the second's change places when the second is set
    private void SwapMember(int member)
    {
        var pc = party[member]!;
        var second = pc.Ready[SecondHand];
        if (second == NoSlot)
        {
            return;
        }
        pc.Ready[SecondHand] = pc.Ready[Hand];
        pc.Ready[Hand] = second;
        seams.WeaponSwapped(member, pc.ItemIdAt(second));
    }

    /// <summary>A creature's hand and second hand change places, when the second holds a kind; the reach the decisions read is the new hand's.</summary>
    // orig: MONSwapWeaponEquip_ (combat.c); as the original behaves: the hand's kind and the second's change places when the second is a kind
    // C: the original has no cached reach: its turn reads the hand's kind's reach (+0x9C) each time; the C# Creature.WeaponReach is that value, kept here where the
    // C: hand changes (found by the recording, the swap wired; the reach stayed the old weapon's and an archer did not shoot)
    public void SwapCreature(int mon)
    {
        var c = table[mon];
        var second = c.Equipment[SecondHand];
        if (second <= 0)
        {
            return;
        }
        c.Equipment[SecondHand] = c.Equipment[Hand];
        c.Equipment[Hand] = second;
        c.WeaponReach = items[second].Reach;
        seams.WeaponSwapped(mon, second);
    }

    /// <summary>
    /// After a fight the member readies its ammunition again: a bow worn ready takes the first pouch of its arrows; with no bow, the hands go back to fists (the worn
    /// weapon's slot when one is worn) and the first thrown weapon in a pouch is readied second. The network is told when anything changed.
    /// </summary>
    // orig: PCReQuiver_ (combat.c); checked against the original
    public void ReQuiver(int member)
    {
        var pc = party[member]!;
        var bow = pc.Items[WornBow].Id;
        if (bow != 0)
        {
            if (items[bow].Category == ItemKind.Weapon && items[bow].WeaponKind == ItemKind.Bow && pc.Ready[AmmunitionSlot] == NoSlot)
            {
                var slot = Pouch(pc, k => k.Category == ItemKind.Ammunition && k.WeaponKind == items[bow].AmmunitionKind);
                if (slot != NoSlot)
                {
                    pc.Ready[AmmunitionSlot] = (short)slot;
                    seams.QuiverTold(member);
                }
            }
            return;
        }
        var hand = pc.Ready[Hand];
        if (pc.Ready[SecondHand] != NoSlot)
        {
            return;
        }
        pc.Ready[Hand] = Fists;
        pc.Ready[OffHand] = NoSlot;
        pc.Ready[SecondHand] = NoSlot;
        if (!BiteUnderWay(member, pc))
        {
            pc.Ready[Belt] = NoSlot;
        }
        if (pc.Items[WornWeapon].Id != 0)
        {
            pc.Ready[Hand] = WornWeapon;
        }
        var thrown = Pouch(pc, k => k.Category == ItemKind.Weapon && k.WeaponKind == ItemKind.ThrownWeapon);
        if (thrown != NoSlot)
        {
            pc.Ready[SecondHand] = (short)thrown;
            seams.QuiverTold(member);
            return;
        }
        if (pc.Ready[Hand] != hand)
        {
            seams.QuiverTold(member);
        }
    }

    /// <summary>The rules the game plays with: switch G40 (Classic, the original's, unless set).</summary>
    public RuleSets.GameRules GameRules { get; set; } = RuleSets.GameRules.Classic;

    // the bite's hand (OpBite_ sets Ready[3] to slot 59 and attacks with hand 3): PCReQuiver_ clears it each frame for a member with no thrown weapon, so
    // the blow lands with no weapon and stops "out of reach" (G40). Fixed: a bite under way keeps its hand until the blow
    private bool BiteUnderWay(int member, PartyMember pc) =>
        GameRules.IsOn(RuleSets.RuleSwitches.BiteKeepsItsHand) && pc.Ready[Belt] == BiteSlot && table[member] is { Action: CreatureAction.Attacking, AttackHand: Belt };

    private const int BiteSlot = 59;

    // orig: NextQuiverSlot_, NextHurlSlot_ (combat.c); as the original behaves: the first of the pouches 68 to 70 with an item that matches, or -1
    internal int Pouch(PartyMember pc, Func<ItemKind, bool> matches)
    {
        for (var slot = FirstPouch; slot <= LastPouch; slot++)
        {
            var id = pc.Items[slot].Id;
            if (id != 0 && matches(items[id]))
            {
                return slot;
            }
        }
        return NoSlot;
    }
}
