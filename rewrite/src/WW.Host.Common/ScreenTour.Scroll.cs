using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Host.Common;

// new: the tour's stops of the skill page's lists past their page (ours, original-register 8.8)
internal static partial class ScreenTour
{
    private const int LearnedSkills = 25, LearnedTraits = 15;

    /// <summary>
    /// The skill page past the original's limits, the first member given 25 skills and 15 traits: in <paramref name="newGame"/>'s world the skill book as
    /// it opens (the first 18 skills, 9 traits and the arrows), then scrolled (the skills a column down by the arrow, the traits to their end by the wheel and
    /// the arrow); in <paramref name="rising"/>'s (the level-up's fixture) the level-up's pick, then scrolled to its end by the wheel.
    /// </summary>
    public static IEnumerable<TourStop> Scrolled(Func<WalkGame> newGame, Func<WalkGame> rising)
    {
        WalkGame Learned(Func<WalkGame> open)
        {
            var game = open();
            game.LearnForTour(0, LearnedSkills, LearnedTraits);
            return game;
        }
        WorldClick[] Book(params WorldClick[] more) => [new(3, 590, 45, Right), new(9, 108 + (34 * 3) + 14, 102, Left), .. more];
        yield return Walked("sheet-skills-many", Learned(newGame), 14, Book());
        // the skills' down arrow (180, 336), the wheel on the first trait (400, 182) and the traits' down arrow (395, 336), each until its end
        WorldClick Wheel(uint frame) => new(frame, 450, 185, PointerButtons.WheelDown);
        WorldClick TraitsDown(uint frame) => new(frame, 450, 340, Left);
        yield return Walked("sheet-skills-scrolled", Learned(newGame), 40,
            Book(new(14, 240, 340, Left), Wheel(16), Wheel(18), Wheel(20), TraitsDown(24), TraitsDown(26), TraitsDown(28), TraitsDown(30), new(36, 300, 450, PointerButtons.None)));
        // the level-up as LevelUp's (two points on Strength, the continue ball), then the wheel down on the pick's list
        WorldClick[] Rise(params WorldClick[] more) =>
            [new(3, 590, 45, Right), new(9, 21, 222, Left), new(104, 180, 292, Left), new(107, 180, 292, Left), new(110, 81, 266, Left), .. more];
        yield return Walked("levelup-skills-many", Learned(rising), 130, Rise());
        yield return Walked("levelup-skills-scrolled", Learned(rising), 140,
            Rise(new WorldClick(132, 240, 250, PointerButtons.WheelDown), new WorldClick(134, 240, 250, PointerButtons.None)));
    }
}
