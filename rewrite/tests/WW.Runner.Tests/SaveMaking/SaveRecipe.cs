using System.Globalization;
using WW.Core;
using WW.Core.Events;

namespace WW.Runner.Tests.SaveMaking;

/// <summary>
/// What a made save is: the fixture it starts from, the segment changes that take the party to its level (the LOADSEGMENT words of the level's own exits),
/// the place the party is teleported to, the states and flags set there, the frames run before the save, the file it is written to.
/// </summary>
/// <remarks>
/// A recipe is a text file, one save per block; a block starts with <c>save NAME</c>, the other lines are read until the next <c>save</c>; <c>#</c> starts a
/// comment. Lines:
/// <code>
/// save NAME                       the made save's name (its file NAME.sav in the output folder)
/// from FIXTURE                    the fixture save it starts from
/// segment S,BSP,SWITCH,STATUS,BOUNDS   a segment change as a level's LOADSEGMENT asks it
/// gate TOWN,GATE                  the party leaves the level for a town (as an event's ENTERTOWN) and leaves the town's hub by a gate (SetSpokeEntry_)
///                                 (segment and gate lines: one move each, in order)
/// before N                       frames run after the states and flags and before the place (the level plays on: a script reaches a later step)
/// place X,Y,Z [BSP]               the party teleported to this world place (BSP the interior's slot, -1 outdoors; none: the interior the place is in)
/// state SPOKE,N=V                 a world state set (the events' 256 a level)
/// quest MEMBER,FLAG=V             a member's quest flag set (MEMBER the party slot, 0 to 5; * every member)
/// npc NUMBER,FLAG=V               an NPC's script flag set (the NPC of that number in the level)
/// hp NUMBER=V                      an NPC's hit points set after the 'before' frames (a long fight ended in a short run)
/// face X,Z                        after the place, each member and its view turned to face that point, as AssignPartyCamera_ sets a member down
/// shownpc NUMBER[,NUMBER...]      the report lists the NPCs of these numbers at the save
/// show KIND[,KIND...]            the report lists the creatures of these kinds at the save (slot, place, hit points)
/// frames N                        frames run after the place and before the save (default 120, at 45 ms)
/// </code>
/// </remarks>
// new: test-side tool
internal sealed record SaveRecipe(string Name, string From)
{
    /// <summary>The moves to the level, in order: a segment change, or a town's gate (the segment null).</summary>
    public List<(SegmentRequest? Segment, int Town, int Gate)> Moves { get; } = [];

    /// <summary>The place the party is teleported to, and the interior it is in (-1 outdoors); null: the party stays where the changes leave it.</summary>
    public (Vec3 At, int? Bsp)? Place { get; set; }

    /// <summary>World states to set: spoke, state, value.</summary>
    public List<(int Spoke, int State, byte Value)> States { get; } = [];

    /// <summary>Quest flags to set: member (-1 every member), flag, value.</summary>
    public List<(int Member, int Flag, byte Value)> Quests { get; } = [];

    /// <summary>NPC script flags to set: NPC number, flag, value.</summary>
    public List<(int Npc, int Flag, short Value)> NpcFlags { get; } = [];

    /// <summary>The NPCs' hit points to set, by NPC number.</summary>
    public List<(int Npc, int HitPoints)> NpcHitPoints { get; } = [];

    /// <summary>The point the party faces after the place, or null.</summary>
    public (float X, float Z)? Face { get; set; }

    /// <summary>NPC numbers the report lists at the save.</summary>
    public List<int> ShownNpcs { get; } = [];

    /// <summary>Creature kinds the report lists at the save.</summary>
    public List<int> Shown { get; } = [];

    /// <summary>Frames run after the states and flags and before the place.</summary>
    public int Before { get; set; }

    /// <summary>Frames run after the place and before the save.</summary>
    public int Frames { get; set; } = 120;

    /// <summary>The recipes of a recipe file.</summary>
    public static List<SaveRecipe> Parse(string text)
    {
        var recipes = new List<SaveRecipe>();
        SaveRecipe? r = null;
        string? name = null;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Split('#')[0].Trim();
            if (line.Length == 0)
            {
                continue;
            }
            var space = line.IndexOf(' ');
            var (word, rest) = space < 0 ? (line, "") : (line[..space], line[(space + 1)..].Trim());
            if (word == "save")
            {
                name = rest;
                r = null;
                continue;
            }
            if (word == "from")
            {
                r = new SaveRecipe(name ?? throw new FormatException("'from' before 'save'"), rest);
                recipes.Add(r);
                continue;
            }
            if (r is null)
            {
                throw new FormatException($"'{word}' before 'from'");
            }
            r.Read(word, rest);
        }
        return recipes;
    }

    // one line of a block
    private void Read(string word, string rest)
    {
        switch (word)
        {
            case "segment":
                var w = Numbers(rest);
                Moves.Add((new SegmentRequest(w[0], w[1], w[2], w[3], w[4]), 0, 0));
                break;
            case "gate":
                var g = Numbers(rest);
                Moves.Add((null, g[0], g[1]));
                break;
            case "place":
                var parts = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                var p = parts[0].Split(',').Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray();
                Place = (new Vec3(p[0], p[1], p[2]), parts.Length > 1 ? int.Parse(parts[1], CultureInfo.InvariantCulture) : null);
                break;
            case "state":
                var (sk, sv) = Assignment(rest);
                States.Add((sk[0], sk[1], (byte)sv));
                break;
            case "quest":
                var (qk, qv) = Assignment(rest.Replace("*,", "-1,"));
                Quests.Add((qk[0], qk[1], (byte)qv));
                break;
            case "npc":
                var (nk, nv) = Assignment(rest);
                NpcFlags.Add((nk[0], nk[1], (short)nv));
                break;
            case "hp":
                var (hk, hv) = Assignment(rest);
                NpcHitPoints.Add((hk[0], hv));
                break;
            case "face":
                var f = rest.Split(',').Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray();
                Face = (f[0], f[1]);
                break;
            case "shownpc":
                ShownNpcs.AddRange(Numbers(rest));
                break;
            case "show":
                Shown.AddRange(Numbers(rest));
                break;
            case "before":
                Before = int.Parse(rest, CultureInfo.InvariantCulture);
                break;
            case "frames":
                Frames = int.Parse(rest, CultureInfo.InvariantCulture);
                break;
            default:
                throw new FormatException($"unknown line '{word} {rest}'");
        }
    }

    private static int[] Numbers(string text) => [.. text.Split(',').Select(t => int.Parse(t.Trim(), CultureInfo.InvariantCulture))];

    // "A,B=V": the key's numbers and the value
    private static (int[] Key, int Value) Assignment(string text)
    {
        var eq = text.Split('=');
        return (Numbers(eq[0]), int.Parse(eq[1].Trim(), CultureInfo.InvariantCulture));
    }
}
