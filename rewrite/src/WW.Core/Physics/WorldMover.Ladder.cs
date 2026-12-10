using WW.Core.Collision;

namespace WW.Core.Physics;

// The ladder's climb under the game's rules: switch G17
// new: the rules' half of WorldMover's ladder; the climb itself is Calc_LadderVelocity_'s (WorldMover.LadderVelocity)
public sealed partial class WorldMover
{
    /// <summary>The rules the game plays with: switch G17 (Classic, the original's, unless set).</summary>
    public RuleSets.GameRules GameRules { get; set; } = RuleSets.GameRules.Classic;

    // a quarter turn in heading steps: a step more than this off the member's facing goes backwards
    private const int BackwardsBeyond = 256;
    private const float LadderDownSpeed = -4000f;

    // G17: Calc_LadderVelocity_ answers no speed below 0, so a member on a ladder can only climb up, or let go and fall. Fixed: a step backwards (more than a
    // quarter turn off the facing) on a ladder climbs down
    /// <summary>
    /// The speed up (or, in Fixed, down) a ladder of a member that stepped from <paramref name="old"/> to its place: <c>Calc_LadderVelocity_</c>'s, or with switch
    /// G17 a step backwards climbs down (the step undone).
    /// </summary>
    public static float LadderSpeed(Creature c, Vec3 old, RuleSets.GameRules rules) => Backing(c, old, rules) ? DownTheLadder(c, old) : LadderVelocity(c, old);

    private static bool Backing(Creature c, Vec3 old, RuleSets.GameRules rules) => rules.IsOn(RuleSets.RuleSwitches.LadderClimbsDown) && !VectorMath.IsAboutZero(VectorMath.Delta(old, c.Position))
        && Math.Abs(PartyMovement.CreatureMotion.AngleDifference(X87.Chop(c.Angle),
            PartyMovement.CreatureMotion.Heading(X87.Chop(old.X), X87.Chop(old.Z), X87.Chop(c.Position.X), X87.Chop(c.Position.Z)))) > BackwardsBeyond;

    // new: switch G17 (Fixed): down the ladder at the climb's top speed, staying at the rungs (the step back is undone), so the member keeps its hold; turning
    // away lets go as before
    private static float DownTheLadder(Creature c, Vec3 old)
    {
        c.Position = c.Position with { X = old.X, Z = old.Z };
        return LadderDownSpeed;
    }
}
