using WW.Core.Events;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>A prop loaded while the walk runs (a smashed prop's replacement): the object the scene draws in place of the one that went.</summary>
/// <param name="Slot">Its terrain object slot.</param>
/// <param name="ModelName">Its model's file.</param>
/// <param name="Body">Its object in the world.</param>
/// <param name="Angles">Its turn.</param>
// orig: LoadPropObject_ (scenload.c)
public sealed record MadeProp(int Slot, string ModelName, WorldObject Body, Vec3 Angles);

/// <summary>
/// What smashing a crate or a barrel does in the walk besides the crash and its line: the effect plays, the prop goes, its replacement is loaded in the same
/// slot at the same place, and the crate's treasure falls. The prop records are the level's (<see cref="StartingGame.Props"/>).
/// </summary>
// orig: ExecSmash_ (combat.c); its callees EventSpell_, NetMsg_DELTERROBJ_, LoadPropObject_, SetCrateTreasure_
// new: the walk's answers to the prop half of IFightDeedSeams
public sealed class WalkCrates(StartingGame start, WalkItemObjects objects, Func<StartingObject, WorldObject> place, Func<EventEffects?> effects, Func<BoxTreasure?> boxes)
{
    private const int NoReplacement = -1, NoEffect = 0;
    private const byte SmashableBit = 0x40;
    private readonly Dictionary<int, (Vec3 Place, Vec3 Turn)> _gone = [];

    /// <summary>The props loaded while the walk runs, oldest first (the scene draws them in place of the ones they replaced).</summary>
    public List<MadeProp> Made { get; } = [];

    /// <summary>The smash's facts of the prop in a slot: its record, whether it can be smashed, its replacement and its crate effect.</summary>
    // orig: _gTerrObjData, _Prop (scenload.c); byte +0x21 bit 0x40, words +0x2C and +0x2E
    public SmashProp PropAt(int slot) => start.Props.TryGetValue(slot, out var prop) && objects.Exists(slot)
        ? new SmashProp(prop.Record, (prop.Kind2 & SmashableBit) != 0, prop.Replacement, prop.Effect)
        : new SmashProp(slot, false, NoReplacement, 0);

    /// <summary>The crate's effect and its sound play from the prop to the raised place; nothing plays for an effect past the table.</summary>
    // orig: EventSpell_ (events.c) with the pair of _gCrateEfx; the spell is -1, no creature, flag 1
    public void Effect(int effect, Vec3 from, Vec3 at)
    {
        if (effect <= NoEffect || effect >= start.CrateEffects.Count || effects() is not { } plays)
        {
            return;
        }
        var (shown, sound) = start.CrateEffects[effect];
        plays.Spell(shown, sound, -1, from, EventEffects.Nobody, at, true);
    }

    /// <summary>The smashed prop leaves the world; where it stood is kept for its replacement.</summary>
    // orig: NetMsg_DELTERROBJ_ (network.c); C# (WalkItemObjects.Remove)
    public void Remove(int slot)
    {
        if (objects.Body(slot) is { } body && objects.Objects[slot] is { } o)
        {
            _gone[slot] = (body.Position, o.Turn);
        }
        objects.Remove(slot);
    }

    /// <summary>The replacement prop is loaded in the same slot at the same place and turn: -1 when the record has no model.</summary>
    // orig: LoadPropObject_ (scenload.c)
    public int Load(int slot, int replacement)
    {
        if (!_gone.Remove(slot, out var was) || start.PropMaker?.Invoke(replacement, was.Place, was.Turn) is not { } made)
        {
            return NoReplacement;
        }
        start.Props[slot] = made.Kind;
        var body = place(made.Placed with { Tag = ObjectRef.Prop(slot).Value });
        Made.Add(new MadeProp(slot, made.ModelName, body, made.Placed.Angles));
        return slot;
    }

    /// <summary>The crate's treasure falls, by the record the spell sets (74, or 75 for props 13 and 14).</summary>
    // orig: SetCrateTreasure_ (traps.c); C# (BoxTreasure.FillCrate)
    public void Treasure(int member, int tag, int record) => boxes()?.FillCrate(member, tag, record);
}
