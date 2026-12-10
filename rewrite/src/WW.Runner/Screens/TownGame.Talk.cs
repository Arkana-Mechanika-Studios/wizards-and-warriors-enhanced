using WW.Core.Screens;

namespace WW.Runner.Screens;

/// <summary>A building's turn with the keys typed: Space or Enter fast-forwards the guildmaster's lines (both modes; BuildingTalk.FastForward).</summary>
// orig: Deep6Tavern_ (towntvrn.c) and the other buildings' loops read no key
// new: the fast-forward
public sealed partial class TownGame
{
    private const byte Space = 0x20, Enter = 0x0D;

    // the keys first (the fast-forward), then the building's turn
    private static void BuildingTurn(TownBuilding building, ScreenPointer pointer, int elapsed, IReadOnlyList<byte> typed)
    {
        if (typed.Any(k => k is Space or Enter))
        {
            building.Talk.FastForward();
        }
        building.Turn(pointer, elapsed);
    }
}
