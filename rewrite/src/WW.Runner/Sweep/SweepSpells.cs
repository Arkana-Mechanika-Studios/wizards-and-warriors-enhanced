using WW.Core.Composition;
using WW.Core.Screens;
using WW.Runner.Walk;

namespace WW.Runner.Sweep;

/// <summary>
/// The spells' sweep: each row of the spell table readied for the steered member with all its mana (the spell book is a stand-in), cast with a click at a
/// creature 800 units ahead and then at the member itself (its portrait); frames run so the effect flies and lands. Exceptions and faults are the rows.
/// </summary>
// new: the headless host's sweep; the cast is the walk's own (WalkGame.ReadySpell, then a click)
internal static class SweepSpells
{
    private const int Mana = 500, CastFrames = 120, TestKind = 1;

    /// <summary>Sweeps every spell row.</summary>
    public static void Run(SweepContext sweep)
    {
        var rows = sweep.Start(0).Game.Spells.Count;
        sweep.Log.Add("spell", "table", "NOTE", $"{rows} rows");
        for (var row = 0; row < rows; row++)
        {
            var spell = row;
            sweep.Guard("spell", $"row {spell} at a creature", () => Cast(sweep, spell, atMember: false));
            sweep.Guard("spell", $"row {spell} at the party", () => Cast(sweep, spell, atMember: true));
        }
    }

    private static void Cast(SweepContext sweep, int row, bool atMember)
    {
        var arena = new SweepArena(sweep, TestKind);
        var (game, play) = (arena.Game, arena.Play);
        var member = game.World.Inventory.Members[arena.Member]!;
        for (var school = 0; school < member.MaxMana.Length; school++)
        {
            member.MaxMana[school] = Mana;
            member.Mana[school] = Mana;
        }
        if (!game.ReadySpell(row))
        {
            throw new InvalidOperationException($"row {row} is outside the spell table");
        }
        var place = game.World.World.Party.IndexOf(arena.Member);
        var before = Footprint(game, member);
        if (atMember)
        {
            play.Click(ClassicInterface.Portrait(place));
        }
        else if (arena.Creature < 0)
        {
            throw new InvalidOperationException("no creature was made to cast at");
        }
        else if (arena.CreaturePick() is var pick and >= 0)
        {
            play.Use(pick);
        }
        else
        {
            sweep.Log.Add("spell", $"row {row} at a creature", "NOTE", "the creature was not in the picture");
        }
        play.Frames(CastFrames);
        if (Footprint(game, member) == before)
        {
            sweep.Log.Add("spell", $"row {row} {(atMember ? "at the party" : "at a creature")}", "NOTE", "the cast changed nothing: no effect made, no mana spent, no line written");
        }
    }

    // what a cast leaves: the effects made, the mana left, the fight's and the messages' lines
    private static (int Effects, int Mana, int Reports, int Sent) Footprint(WalkGame game, WW.Core.Characters.PartyMember member) =>
        (game.World.Effects.Made, Enumerable.Range(0, member.Mana.Length).Sum(school => (int)member.Mana[school]), game.World.Log.Reports.Count, game.World.Messages?.Sent.Count ?? 0);
}
