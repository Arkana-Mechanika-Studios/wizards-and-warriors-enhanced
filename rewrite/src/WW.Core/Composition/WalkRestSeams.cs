using WW.Core.Items;
using WW.Core.Characters;
using WW.Core.Fight;

namespace WW.Core.Composition;

/// <summary>
/// The walk's answers to the party's rest (<see cref="PartyRest"/>): a vampire bleeds out through the fight's C# damage; the fountains run their minute; the torches spend their charges; the
/// worn items' curses are the item rules'; the vampire's lines are a labelled stand-in; single play tells no one.
/// </summary>
// new: the composition of IPartyRestSeams over the started world
public sealed class WalkRestSeams(Func<Damage> damage, WalkInventory items, TorchLights torches, Func<ItemUse> itemUse, Func<uint> worldSeconds) : IPartyRestSeams
{
    private const int BleedOutDamage = 1000, NoOne = -1;

    /// <summary>The fountains' minute (FountainDrinking.Minute), set by the walk; null none.</summary>
    public Action? FountainMinute { get; set; }

    /// <inheritdoc/>
    // orig: FountainUpdate_ (fountain.c); C# (FountainDrinking.Minute)
    public void Fountains() => FountainMinute?.Invoke();

    /// <inheritdoc/>
    // orig: DrainTorches_ (d6spoke.c); the slot, charge change and removal use the walk's live inventory
    public void DrainTorches(int member)
    {
        const int slot = 67;
        var carrier = items.Members[member]!;
        var held = carrier.Items[slot];
        var category = held.Id == 0 ? (short)0 : items.Kinds[held.Id].Category;
        torches.Drain(member, held, category, () => items.Inventory.Remove(member, slot), () => carrier.Carried = (short)items.Inventory.Load(carrier));
    }

    /// <inheritdoc/>
    // orig: CheckPCItemCurses_ (d6spoke.c); C# (ItemUse.WornTick) at the world clock's seconds
    public int WornItems(int member, int minute) => itemUse().WornTick(member, minute, worldSeconds());

    /// <inheritdoc/>
    // orig: DamageMonster_ (combat.c); C# (Damage.Hurt) with no attacker, no sound, no kind
    public void BleedOut(int member) => damage().Hurt(member, BleedOutDamage, NoOne, NoOne, NoOne);

    /// <summary>The dialog window's lines, set by the walk; null writes nothing.</summary>
    public WalkMessages? Messages { get; set; }

    /// <inheritdoc/>
    // orig: RestUp_ (d6spoke.c): spokestr 88 or 89 with MyName_, CombatMessage_; C# (GameLines.Vampire)
    public void VampireLine(int member, bool dead) => Messages?.Send([Messages.Say.Vampire(member, dead)]);

    /// <inheritdoc/>
    /// <remarks>Single play: no other player to tell; the screen's redraw flag is presentation's.</remarks>
    public void Told(int member, bool localPlayers)
    {
    }
}
