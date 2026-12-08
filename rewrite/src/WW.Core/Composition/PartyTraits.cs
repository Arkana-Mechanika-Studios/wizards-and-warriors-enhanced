using WW.Core.Characters;

namespace WW.Core.Composition;

/// <summary>A member's traits: one bit each in three words of its record (+0x190), trait t in word t / 32, bit t % 32.</summary>
// orig: GivePCTrait_ (pcskill.c); as the original behaves; tests: WW.FunctionTests Window11Adapters
public static class PartyTraits
{
    /// <summary>A member gains a trait: its bit is set.</summary>
    // orig: GivePCTrait_ (pcskill.c); as the original behaves
    // C: the word is the trait shifted right as unsigned (shr), the bit the trait's low 5 bits
    public static void Give(PartyMember member, int trait) => member.TraitWords[(uint)trait >> 5] |= 1u << (trait & 31);
}
