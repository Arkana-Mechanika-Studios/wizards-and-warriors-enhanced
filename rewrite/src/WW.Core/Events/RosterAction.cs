using WW.Core.Interface;
using WW.Core.World;

namespace WW.Core.Events;

/// <summary>What a click on a member's portrait with the override held reaches outside its rules.</summary>
// new: the outside calls of ProcessRosterAction_ (d6spoke.c)
public interface IRosterActionSeams
{
    /// <summary>A member's group (pc +0x2758): one player's members share one (<c>PCPartyGroup_</c>).</summary>
    int Group(int member);

    /// <summary>
    /// How far apart two members stand (<c>DeltaVec_</c> of their places: its length) and whether the straight line between their objects meets the level
    /// (<c>CameraHit_</c>'s flags 4 or 8).
    /// </summary>
    // orig: DeltaVec_ (deep6.c), CameraHit_ (collide.c)
    // the line with gTerrain between the objects' places (+0x50): no sliding and hull 0
    (float Distance, bool Blocked) Apart(int from, int to);

    /// <summary>The member clicks the creature as in the view (<c>ProcessAction_</c> with the creature's tag and 1).</summary>
    // orig: ProcessAction_ (d6spoke.c)
    void Click(int member, uint target);

    /// <summary>The refusal sound (<c>sfxHandle[22]</c>).</summary>
    // orig: Audio__WavePlay_ (audio.c)
    void Refuse();
}

/// <summary>
/// With the safe mode's override held, a click on a member's portrait does the steered member's readied kind spell, its item's kind spell, its give or its
/// hide on that member as a click on it in the view would; a member of another group must be near and in sight. Anything else is refused with a sound.
/// </summary>
// orig: ProcessRosterAction_ (d6spoke.c); as the original behaves
// tests: RosterActionTests, fq_cs_specs_worldframe1
public static class RosterAction
{
    private const int SpellMode = 0x10, UseMode = 0x11, UseAllMode = 0x1F, SpecialMode = 0x46, Hide = 4;
    // orig: ProcessRosterAction_ (d6spoke.c); the floats (2048.0, the give's reach) and (6144.0, the spells')
    private const float GiveReach = 2048f, SpellReach = 6144f;

    /// <summary>The actor's readied action on the member clicked on the party panel.</summary>
    /// <param name="facts">The game's state as the pointer rules read it (the ready mode, the spell, the item, the special operation).</param>
    /// <param name="seams">The groups, the distance, the click and the sound.</param>
    /// <param name="actor">The steered member (<c>gPCaop</c>).</param>
    /// <param name="target">The member clicked (<c>gPartyI</c> of the field's value).</param>
    public static void Act(IPointerFacts facts, IRosterActionSeams seams, int actor, int target)
    {
        var distance = 0f;
        if (seams.Group(actor) != seams.Group(target))
        {
            (distance, var blocked) = seams.Apart(actor, target);
            if (blocked)
            {
                seams.Refuse();
                return;
            }
        }
        // C: fcomp and jae: a distance not below the reach refuses
        bool Near(float reach) => !X87.AboveOrEqual(distance, reach);
        var tag = ObjectRef.Creature(target).Value;
        switch (facts.ReadyMode(actor))
        {
            case SpellMode when Near(SpellReach) && Kind(PointerRules.GoodBadMagic(facts, facts.ReadySpellRow(actor))):
            case UseMode when Near(SpellReach) && facts.Item(actor, facts.ReadyItemSlot(actor)).Spell is > 0 and var spell
                && Kind(PointerRules.GoodBadMagic(facts, facts.ItemSpellRow(spell))):
            case UseAllMode when Near(GiveReach):
                seams.Click(actor, tag);
                return;
            case SpecialMode when facts.SpecialOperation(actor) == Hide && actor == target:
                seams.Click(target, tag);
                return;
        }
        seams.Refuse();
    }

    // a kind spell's class: 1 to 5 or 7 (GoodBadMagic_)
    private static bool Kind(int magic) => magic is 1 or 2 or 3 or 4 or 5 or 7;
}
