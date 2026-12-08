using WW.Core;
using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.PartyMovement;
using WW.Core.Screens;
using WW.Runner.Walk;

namespace WW.Runner.Sweep;

/// <summary>
/// The NPCs' sweep: in each level every NPC that runs a script is walked up to (the party 1,200 units from it, facing it), greeted by its reach, its replies
/// answered one by one (each answer index in turn), its keywords said, and its trade opened where it has one. Exceptions and the NPC's script faults are rows.
/// </summary>
// new: the headless host's sweep; the talk entry is the walk's own (greeting by reach, answers by the reply buttons, keywords by the talk ball)
internal static class SweepNpcs
{
    private const int GreetFrames = 900, AnswerFrames = 300, MostPages = 10, MostKeywords = 6;

    /// <summary>Sweeps the NPCs of every level.</summary>
    public static void Run(SweepContext sweep)
    {
        for (var spoke = 0; spoke < 13; spoke++)
        {
            int[] npcs;
            Vec3[] where;
            try
            {
                var first = new WalkGame(sweep.Start(spoke)).World;
                npcs = [.. first.Npcs.Active];
                where = [.. npcs.Select(n => first.Creatures[n].Position)];
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                sweep.Log.Add("npc", $"level {spoke}", "EXCEPTION", SweepContext.Describe(e));
                continue;
            }
            sweep.Log.Add("npc", $"level {spoke}", "NOTE", $"{npcs.Length} NPCs with a script");
            for (var i = 0; i < npcs.Length; i++)
            {
                var (slot, at) = (npcs[i], where[i]);
                sweep.Guard("npc", $"level {spoke} creature {slot}", () => Talk(sweep, spoke, slot, at));
            }
            GC.Collect();
        }
    }

    private static void Talk(SweepContext sweep, int spoke, int slot, Vec3 at)
    {
        var z = at.Z - 1200f;
        var placed = LevelLoader.Placed(sweep.Start(spoke), [at.X, at.Y + 1000f, z, CreatureMotion.Heading((int)at.X, (int)z, (int)at.X, (int)at.Z)]);
        var game = new WalkGame(placed);
        var play = new SweepInput(game);
        var npcs = game.World.Npcs;
        var item = $"level {spoke} creature {slot}";
        // the greeting: the NPC's script runs when the party is in its reach
        for (var i = 0; i < GreetFrames && npcs.Replies is null; i += 30)
        {
            play.Frames(30);
        }
        var greeted = game.World.Creatures[slot].NpcGreeted.Any(g => g != 0);   // read now: a script that lets the party go clears it later
        // the replies: each page's answers, the index cycling so every answer of a short question is tried across the pages
        for (var page = 0; page < MostPages && npcs.Replies is { } replies; page++)
        {
            play.Answer(page % Math.Max(1, replies.Answers.Count));
            play.Frames(AnswerFrames);
        }
        // the keywords the talk lists
        play.Ball(SweepInput.TalkBall);
        play.Frames(1);
        var lexicon = game.World.Lexicon;
        var words = (game.Interface.Screen.Talk?.Lines ?? []).Select(w => System.Text.Encoding.Latin1.GetString(lexicon.Text(w))).Take(MostKeywords).ToList();
        for (var w = 0; w < words.Count; w++)
        {
            play.Answer(w);
            play.Type("");
            play.Frames(AnswerFrames);
            for (var page = 0; page < MostPages && npcs.Replies is { } more; page++)
            {
                play.Answer(0);
                play.Frames(AnswerFrames);
            }
        }
        foreach (var fault in npcs.Faults)
        {
            sweep.Log.Add("npc", item, "FAULT", $"npc {fault.Npc}: {fault.Fault}");
        }
        if (npcs.Said == 0)
        {
            var holds = game.World.Events?.World.Holds;
            var hold = holds is null ? -1 : Array.IndexOf(holds.Creatures, slot, 0, holds.Count);
            sweep.Log.Add("npc", item, "NOTE", "said nothing in the sweep's talk: " +
                Silence(game.World.Creatures[slot], game.World.Creatures[game.World.Steered], greeted, hold < 0 ? null : holds!.Radii[hold]));
        }
    }

    // why an NPC said nothing, as far as the sweep sees it: held (the reach skips it), never greeted (out of its greeting reach or view), or greeted while its
    // script's start (where NPCGreet_'s waiting run resumes) ended without a line
    private static string Silence(Creature npc, Creature steered, bool greeted, float? holdRadius)
    {
        var d = VectorMath.Delta(npc.Position, steered.Position);
        var distance = (int)Math.Sqrt(VectorMath.Dot(d, d));
        return npc.Action == CreatureAction.Held
            ? $"held, {distance} units away (NpcRadiusMove_ greets no held creature; " +
              (holdRadius is { } r ? $"it rises when a member comes within {r} units, CheckHoldTrigger_)" : "a level trigger lets it go)")
            : greeted ? $"greeted; the greeting resumes the script at its start, which ended without a line (flag 0 is {npc.Mind?.Flags[0]}: " +
                "a script whose start is its set-up, guarded by flag 0, ends there once set up)"
            : $"never greeted ({distance} units away at the end, greeting reach {npc.NpcGreetRange}, action {npc.Action})";
    }
}
