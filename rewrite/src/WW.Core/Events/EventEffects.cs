using WW.Core.Missiles;
using WW.Core.PartyMovement;
using WW.Core.Physics;

namespace WW.Core.Events;

/// <summary>
/// What an event shows and sets going besides the tables: a spell's effect between two places, a member's touch of a ladder, a prop set walking.
/// </summary>
// orig: EventSpell_, LadderClimb_, SetPropMove_ (events.c); as the original behaves; tests: WW.FunctionTests Scripts2AdaptersE
public sealed class EventEffects(EventWorld w, EventDeedState state, IEventDeedSeams seams)
{
    /// <summary>No creature.</summary>
    public const int Nobody = -1;

    /// <summary>The rules in play (<see cref="RuleSets.GameRules.Classic"/> unless the events' set them).</summary>
    public RuleSets.GameRules GameRules { get; set; } = RuleSets.GameRules.Classic;

    // orig: EventSpell_ (events.c); the floats (3.0) and (0.25)
    private const float HeightThirds = 3f, Quarter = 0.25f;
    private const int EffectSoundKind = 4;
    // orig: LadderClimb_ (events.c); the double (128.0)
    private const double LadderReach = 128.0;
    private const int FacingLimit = 0x60;

    /// <summary>
    /// An effect from <paramref name="from"/> to <paramref name="to"/> with its sound and its spell. For a creature the effect goes to it instead: three
    /// quarters of its height up, and the creature's own place is what is raised when <paramref name="to"/> is that place.
    /// </summary>
    // orig: EventSpell_ (events.c); as the original behaves
    // C: with a creature, the goal vector is overwritten with the creature's place and its y raised by height * 3.0 * 0.25 (two float multiplies). EFXATPC
    // passes the creature's own position as the goal, so the member itself is lifted: the caller stores the answer back
    public Vec3 Spell(int effect, int sound, int spell, Vec3 from, int who, Vec3 to, bool flag)
    {
        if (who != Nobody)
        {
            var c = w.Creatures[who];
            to = c.Position with { Y = (float)((double)c.Height * HeightThirds * Quarter + c.Position.Y) };
        }
        var facing = MissileGeometry.Facing(from, to);
        seams.SoundAt(sound, EffectSoundKind, Nobody, to);
        seams.StartEffect(effect, from, facing, to, who, seams.ItemSpells.ItemSpell(spell), flag ? 1 : 0);
        return to;
    }

    /// <summary>
    /// A member at a ladder: when it stands within reach of one of up to four ladder objects and faces one of them (within 96 steps), it takes hold: it
    /// floats, touches a ladder, and its object's fall is over.
    /// </summary>
    // orig: LadderClimb_ (events.c); as the original behaves
    // C: reach is the two models' radii plus 128, measured at the member's own height; the two tests may be passed by different ladders
    public void LadderClimb(int who, ReadOnlySpan<int> ladders)
    {
        // the original reads no mount: a rider takes hold and carries its mount up; with switch 8.19a a rider does not
        if (who == Nobody || (w.Creatures[who].Riding >= 0 && GameRules.IsOn(RuleSets.RuleSwitches.HorsesStayOffLadders)))
        {
            return;
        }
        var present = new List<int>(ladders.Length);
        foreach (var slot in ladders)
        {
            if (slot != 0 && w.Objects.TerrainObjects.ContainsKey(slot))
            {
                present.Add(slot);
            }
        }
        if (present.Count == 0)
        {
            return;
        }
        var c = w.Creatures[who];
        var body = w.Objects.CreatureObjects[who];
        if (!present.Exists(slot => Near(c, body, w.Objects.TerrainObjects[slot])) || !present.Exists(slot => Faces(c, w.Objects.TerrainObjects[slot])))
        {
            return;
        }
        c.Flags |= Physics.MoveFlags.Levitate;
        c.Flags2 |= MoveFlags2.Ladder;
        body.FallTime = 0f;
    }

    // orig: LadderClimb_ (events.c): fabs of the length against the radii's sum plus 128.0 (a double); `ja` fails, so an unordered
    // compare passes
    private static bool Near(Creature c, WorldObject body, WorldObject ladder)
    {
        var length = PartyOrders.Distance(c.Position, ladder.Position with { Y = c.Position.Y });
        return !X87.Above(X87.Abs(length), (double)body.ModelRadius + ladder.ModelRadius + LadderReach);
    }

    // orig: LadderClimb_ (events.c): VecAngle_ of the chopped places, VecAngleDif_ with the chopped heading
    private static bool Faces(Creature c, WorldObject ladder)
    {
        var heading = CreatureMotion.Heading(X87.Chop(c.Position.X), X87.Chop(c.Position.Z), X87.Chop(ladder.Position.X), X87.Chop(ladder.Position.Z));
        var off = CreatureMotion.AngleDifference(X87.Chop(c.Angle), heading);
        return (off < 0 ? -off : off) <= FacingLimit;
    }

    /// <summary>A prop is set walking to a place at a speed: a new entry of the walking props.</summary>
    // orig: SetPropMove_ (events.c); as the original behaves
    // C: the entry is written at the count before the count is tested and the count never reaches 1,024: with 1,023 in use the last entry is written and
    // stays outside the list
    public void SetPropMove(int objectSlot, int speed, Vec3 goal)
    {
        state.PropMoves[state.PropMoveCount] = new PropMove { ObjectSlot = objectSlot, Speed = unchecked((short)speed), Progress = 0, Goal = goal, Kind = EventDeedState.WalkKind };
        if (state.PropMoveCount + 1 < EventDeedState.PropMoveCapacity)
        {
            state.PropMoveCount++;
        }
    }
}
