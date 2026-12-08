using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Physics;

namespace WW.Core.Tests;

/// <summary>A returned weapon is worn again (<c>ProcMsgEQITEM_</c>): the hand it left takes its slot and the slot is marked worn; a hand that holds something else keeps it.</summary>
public sealed class ReturnedWeaponTests
{
    private const int Dagger = 0, Sword = 1, Slot = 5;
    private static readonly ItemKind[] Kinds =
    [
        new() { Category = ItemKind.Weapon, Flags = 0x200 },          // held in the first hand, its object hangs
        new() { Category = ItemKind.Weapon, Flags = 0x20 },           // held in the second hand
        new() { Category = ItemKind.Armor },
    ];

    // a model-less creature: nothing hangs, and no object is made
    private sealed class NoBodies : IAttachedObjectSeams
    {
        public WorldObject? CreatureBody(int mon) => null;
        public WorldObject MakeObject(int model) => throw new InvalidOperationException("no object is made");

        public WorldObject MakeBareObject(int model) => throw new InvalidOperationException("no object is made");
        public void FreeObject(WorldObject freed) { }
    }

    private static PartyMember Member(short hand, short second)
    {
        var member = new PartyMember();
        member.Ready[Equipment.ReadyHand] = hand;
        member.Ready[Equipment.ReadySecond] = second;
        return member;
    }

    private static void Wear(PartyMember member, int kind, int slot) => ReturnedWeapon.Wear(member, 0, kind, slot, Kinds, new CreatureAttachments(Kinds, new NoBodies()));

    [Fact]
    public void AFirstHandWeaponTakesTheFistsPlaceAndLosesTheSecondFist()
    {
        var member = Member(Equipment.FirstNatural, Equipment.FirstNatural + 1);
        Wear(member, Dagger, Slot);
        Assert.Equal(Slot, member.Ready[Equipment.ReadyHand]);
        Assert.Equal(Equipment.NoSlot, member.Ready[Equipment.ReadySecond]);
        Assert.NotEqual(0, member.Items[Slot].Flags & InventoryItem.Equipped);
    }

    [Fact]
    public void ASecondHandWeaponTakesTheSecondHand()
    {
        var member = Member(7, Equipment.NoSlot);
        Wear(member, Sword, Slot);
        Assert.Equal(7, member.Ready[Equipment.ReadyHand]);
        Assert.Equal(Slot, member.Ready[Equipment.ReadySecond]);
    }

    [Fact]
    public void AHandHoldingSomethingElseKeepsItAndNothingIsMarked()
    {
        var member = Member(7, Equipment.NoSlot);
        Wear(member, Dagger, Slot);
        Assert.Equal(7, member.Ready[Equipment.ReadyHand]);
        Assert.Equal(0, member.Items[Slot].Flags & InventoryItem.Equipped);
    }

    [Fact]
    public void ANonWeaponAndNoSlotChangeNothingButTheFistTidyUp()
    {
        var member = Member(7, Equipment.FirstNatural + 1);
        Wear(member, 2, Slot);
        Assert.Equal(Equipment.NoSlot, member.Ready[Equipment.ReadySecond]);     // the end's tidy-up: the second fist goes with a weapon in the first hand
        var untouched = Member(Equipment.FirstNatural, Equipment.NoSlot);
        Wear(untouched, Dagger, Equipment.NoSlot);
        Assert.Equal(Equipment.FirstNatural, untouched.Ready[Equipment.ReadyHand]);
    }
}
