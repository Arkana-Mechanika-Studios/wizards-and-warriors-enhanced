using WW.Content.Saves;
using WW.Core;
using WW.Core.Creatures;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// Scripted fights against a Rogue Leader (kind 178: D6MONS.DAT's record 179, a human with sword and shield) on the open land of the fixture save100-game00: the leader is
/// called up beside the party, every member in turn is steered, readied to fight and clicks the leader, in real time and in time-phase; each fight runs on the
/// game thread under the host's time limit, so a frame that never ends fails the test with the runner's TimeoutException instead of hanging it. Without the
/// game folder or the fixture the test reports NOT RUN.
/// </summary>
// new: the scripted fights of issue #3 (a fight against a Rogue Leader that stopped finishing its frames)
public sealed class RogueLeaderFightTests
{
    private const uint FrameMs = 33;
    private const int RogueLeader = 178, Frames = 6000, Cycle = 40;
    private const uint CreatureTag = 0x20000000;
    private const string OnLevel0 = "save100-game00.sav";

    [Trait("Speed", "Slow")]
    [Theory]
    [InlineData(1, false)]
    [InlineData(37, true)]
    [InlineData(101, false)]
    [InlineData(263, true)]
    public void AFightAgainstARogueLeaderFinishesEveryFrame(int idle, bool timePhase)
    {
        if (Loaded() is not { } game)
        {
            return;
        }
        var world = game.World;
        var party = world.World.Party;
        using var runner = new GameRunner(game.Main);
        uint n = 0;
        // the idle frames before the leaders come vary the game's draws
        for (; n < idle; n++)
        {
            runner.Advance(new FrameInput(n, FrameMs, 0, 0, 0, -1));
        }
        var at = world.World.CreatureObjects[party[0]].CollisionBase;
        var summons = world.Deeds.Summons ?? throw new InvalidOperationException("no summoning in the walk");
        var probe = at;
        var probeHeading = 0;
        var diag = $"free slot {summons.FreeSlot()}, place {summons.FindPlace(-1, ref probe, ref probeHeading)} at {probe}";
        var came = summons.Summon(-1, RogueLeader, 3, ref at, 0, 1);
        Assert.True(came > 0, $"no Rogue Leader came near {at}: {diag}");
        var seen = 0u;
        for (; n < idle + Frames; n++)
        {
            var input = new FrameInput(n, FrameMs, 0, 0, 0, -1);
            var member = party[(int)(n / Cycle) % party.Count];
            var step = n % Cycle;
            var target = Target(game);
            seen += target is null ? 0u : 1u;
            if (timePhase && n == idle + 5)
            {
                input = input with { PressedButtons = (ushort)WalkButtons.FightClock };
            }
            else if (step == 0)
            {
                input = InterfaceClicks.Portrait(n, FrameMs, party.IndexOf(member));
            }
            else if (step == 2)
            {
                input = InterfaceClicks.Ball(n, FrameMs, InterfaceClicks.Fight);
            }
            else if (step % 6 == 4 && target is { } pick)
            {
                input = new FrameInput(n, FrameMs, (ushort)WalkButtons.Use, 0, 0, pick);
            }
            runner.Advance(input);
            if (Standing(game) == 0 || party.All(m => world.Creatures[m].DeathState != 0))
            {
                break;  // the fight is over
            }
        }
        var leaders = Enumerable.Range(CreatureTable.PartySlots, world.Creatures.Count - CreatureTable.PartySlots)
            .Where(m => world.Creatures[m].InUse != 0 && world.Creatures[m].Kind == RogueLeader)
            .Select(m => $"{m}: hp {world.Creatures[m].HitPoints} death {world.Creatures[m].DeathState} at {world.World.CreatureObjects[m].CollisionBase} charm {world.Creatures[m].Afflictions[Affliction.Charmed]}");
        var lines = world.Messages!.Sent.Count(l => l.Contains("Rogue Leader", StringComparison.Ordinal));
        Assert.True(lines > 0, "no fight line names a Rogue Leader");
        Assert.True(seen > 0, $"{came} Rogue Leaders came, none was ever in view; frames {n}; party at {world.World.CreatureObjects[party[0]].CollisionBase}, hp {string.Join(",", party.Select(m => world.Creatures[m].HitPoints))}; {string.Join(" | ", leaders)}");
    }

    // the Rogue Leaders still standing
    private static int Standing(WalkGame game)
    {
        var table = game.World.Creatures;
        var count = 0;
        for (var slot = CreatureTable.PartySlots; slot < table.Count; slot++)
        {
            count += table[slot].InUse != 0 && table[slot].DeathState == 0 && table[slot].Kind == RogueLeader ? 1 : 0;
        }
        return count;
    }

    // the pick code of a Rogue Leader still standing, or null: a made creature picks itself at its own code (WalkScene.TagOf)
    private int? Target(WalkGame game)
    {
        var table = game.World.Creatures;
        if (_picks is null)
        {
            _picks = [];
            for (var p = 0; p < 1 << 20; p++)
            {
                var tag = game.Scene.TagOf(p);
                if ((tag & 0xF0000000) == CreatureTag && (int)(tag & 0xFFFF) is var slot && slot < table.Count && table[slot].Kind == RogueLeader)
                {
                    _picks.TryAdd(slot, p);
                }
            }
        }
        foreach (var (slot, pick) in _picks)
        {
            if (table[slot].InUse != 0 && table[slot].DeathState == 0)
            {
                return pick;
            }
        }
        return null;
    }

    private Dictionary<int, int>? _picks;

    private static WalkGame? Loaded()
    {
        var folder = WalkGameTests.GameFolder();
        var path = folder is null ? null : Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", OnLevel0));
        if (folder is null || path is null || !File.Exists(path))
        {
            TestSettings.NotRun($"NOT RUN: RogueLeaderFightTests needs the game folder and fixtures/{OnLevel0}");
            return null;
        }
        var start = LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(path)), new FolderGameFiles(folder)).WithoutSavedReadyModes();
        return new WalkGame(start);
    }
}
