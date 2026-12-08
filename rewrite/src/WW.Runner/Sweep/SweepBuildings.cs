using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Screens;

namespace WW.Runner.Sweep;

/// <summary>
/// The town buildings' sweep: in each of the three towns every building (hall, shipyard, armory, temple, magic shop, dojo, tavern, pawn shop) opened over
/// the creation tour's roster (four members, rich, a sword in the pack), and its screens paged by clicking every element of each frame, two clicks deep
/// (the buy and sell lists are among them). Exceptions and the town's own "asked" list are the rows.
/// </summary>
// new: the headless host's sweep; mirrors the tests' BuildingTests.Press over a host's turns
internal static class SweepBuildings
{
    private const uint FrameMs = 45;
    private const int Towns = 3, Depth = 2, Widest = 14, HoldTurns = 14, Gold = 50_000, SwordKind = 24;
    private static readonly IReadOnlyList<GameStage> Buildings =
        [GameStage.TownHall, GameStage.Shipyard, GameStage.Armory, GameStage.Temple, GameStage.MagicShop, GameStage.Dojo, GameStage.Tavern, GameStage.PawnShop];

    /// <summary>Sweeps every building of every town.</summary>
    public static void Run(SweepContext sweep)
    {
        if (sweep.Roster is not { } bytes)
        {
            sweep.Log.Add("building", "roster", "NOTE", "the host gave no roster: the buildings were not swept");
            return;
        }
        for (var town = 0; town < Towns; town++)
        {
            foreach (var stage in Buildings)
            {
                var (t, s) = (town, stage);
                sweep.Guard("building", $"town {t} {s}", () => Visit(sweep, bytes, t, s));
            }
        }
    }

    // opens the building, then every path of Depth clicks over its elements (each path from a fresh visit)
    private static void Visit(SweepContext sweep, byte[] roster, int town, GameStage stage)
    {
        var first = Open(sweep, roster, town, stage);
        var elements = Elements(first.Frame);
        sweep.Log.Add("building", $"town {town} {stage}", "NOTE", $"{elements.Count} elements on the first screen, picture set {first.Frame.PictureSet}");
        var (moved, paths) = (0, 0);
        foreach (var path in Paths(sweep, roster, town, stage, new List<(int Command, int Argument)>(), first.Frame, Depth))
        {
            paths++;
            var game = Open(sweep, roster, town, stage);
            var frame = game.Frame;
            var purse = Purse(game.Game);
            try
            {
                foreach (var (command, argument) in path)
                {
                    frame = Press(game.Game, frame, command, argument);
                }
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                sweep.Log.Add("building", $"town {town} {stage} click {string.Join(">", path.Select(p => $"{p.Command}:{p.Argument}"))}", "EXCEPTION", SweepContext.Describe(e));
            }
            if (Purse(game.Game) != purse)
            {
                moved++;
            }
            foreach (var asked in game.Game.Asked)
            {
                sweep.Log.Add("building", $"town {town} {stage}", "NOTE", $"asked: {asked}");
            }
        }
        sweep.Log.Add("building", $"town {town} {stage}", "NOTE", $"{moved} of {paths} click paths changed the steered member's purse (a buy, a sell, a fee)");
    }

    // every path of clicks to the depth: the frame's distinct elements, then (replaying the path) those of the frame it leads to
    private static List<List<(int Command, int Argument)>> Paths(SweepContext sweep, byte[] roster, int town, GameStage stage, List<(int Command, int Argument)> before, ScreenFrame frame,
        int depth)
    {
        var paths = new List<List<(int Command, int Argument)>>();
        if (depth == 0)
        {
            return paths;
        }
        foreach (var (command, argument) in Elements(frame).Take(Widest))
        {
            var path = new List<(int Command, int Argument)>(before) { (command, argument) };
            paths.Add(path);
            ScreenFrame? next = null;
            try
            {
                var game = Open(sweep, roster, town, stage);
                var f = game.Frame;
                foreach (var (c, a) in path)
                {
                    f = Press(game.Game, f, c, a);
                }
                next = f;
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                // the path's own row reports it
            }
            if (next is { } n && depth > 1)
            {
                paths.AddRange(Paths(sweep, roster, town, stage, path, n, depth - 1));
            }
        }
        return paths;
    }

    private static List<(int Command, int Argument)> Elements(ScreenFrame frame) =>
        [.. frame.ElementSpan.ToArray().Where(e => e.Command != 0).Select(e => (e.Command, e.Argument)).Distinct()];

    private static (TownGame Game, ScreenFrame Frame) Open(SweepContext sweep, byte[] roster, int town, GameStage stage)
    {
        var game = TownGame.Open(sweep.Files, roster, _ => { }, 1);
        game.SpeechOff = true;
        game.HubWithMembers(4);
        game.OpenHub(town);
        var member = game.Party.Records[game.Party.Steered]!;
        member.Items[0].Charges = Gold;
        member.Gold = Gold;
        if (member.Items.FirstOrDefault(i => i.Id == 0 && !ReferenceEquals(i, member.Items[0])) is { } free)
        {
            (free.Id, free.Condition) = (SwordKind, 5);
        }
        game.OpenBuilding(stage);
        return (game, Quiet(game, Turn(game)));
    }

    private static int Purse(TownGame town) => town.Party.Records[town.Party.Steered]!.Gold;

    private static ScreenFrame Turn(TownGame town, short x = 0, short y = 0, PointerButtons buttons = PointerButtons.None) => town.Turn(x, y, buttons, FrameMs, []);

    private static ScreenFrame Quiet(TownGame town, ScreenFrame frame)
    {
        for (var n = 0; n < 1000 && town.Building is { } b && (b.Talk.Queued || b.Talk.Blocked > 0); n++)
        {
            frame = Turn(town);
        }
        return Turn(town);
    }

    private static ScreenFrame Press(TownGame town, ScreenFrame frame, int command, int argument)
    {
        var e = frame.ElementSpan.ToArray().FirstOrDefault(e => e.Command == command && e.Argument == argument);
        var (x, y) = ((short)((e.Left + e.Right) / 2), (short)((e.Top + e.Bottom) / 2));
        Turn(town, x, y, PointerButtons.LeftPressed | PointerButtons.LeftHeld);
        for (var n = 0; n < HoldTurns; n++)
        {
            frame = Turn(town, x, y);
        }
        return Quiet(town, frame);
    }
}
