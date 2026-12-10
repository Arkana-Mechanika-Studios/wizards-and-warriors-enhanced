using WW.Content.Saves;
using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.RuleSets;
using WW.HostApi;
using WW.Runner.Walk;
using WW.TestSupport;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// A member who died stays dead across a change of level, in both presets (register 8.N2): the walk carries its save in memory into the next level, and the
/// member's life state (pc +0x19C) came from the fight sheet of the last load, so a member killed since came back alive at 0 hit points; no blow could hurt
/// it (<c>DamageMonster_</c> skips a creature at 0) and the party could never be wiped out (the playthrough over Ludmeister's data stalled in a Bone Lord's fight).
/// </summary>
// new: tests WalkSave.Member's records through WalkGame.LoadSegment (the chamber's lever of firstvisit-game01 into the crypt and back)
public sealed class DeadMemberSegmentTests
{
    private const int Member = 1, Dead = 3;
    private const int LifeStateAt = 0x19C;

    // the chamber's lever (trigger 8 of level 0): segment 1, BSP 1, switch 21 with status 1, bound area 4; and the crypt's lever back
    private static readonly SegmentRequest IntoTheCrypt = new(1, 1, 21, 1, 4), BackOut = new(0, 0, 1, 0, 1);

    [Theory]
    [InlineData(RulePreset.Classic)]
    [InlineData(RulePreset.Fixed)]
    public void AMemberKilledBeforeALevelChangeStaysDead(RulePreset preset)
    {
        var folder = WalkGameTests.GameFolder();
        var path = folder is null ? null : Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", "firstvisit-game01.sav"));
        if (folder is null || path is null || !File.Exists(path))
        {
            TestSettings.NotRun("NOT RUN: DeadMemberSegmentTests needs the game folder and fixtures/firstvisit-game01.sav");
            return;
        }
        var file = SaveFile.Parse(File.ReadAllBytes(path));
        file.Gap = RulesRecord.Write(preset);
        var game = new WalkGame(LevelLoader.LoadSave(file.Bytes(), new FolderGameFiles(folder)));
        var world = game.World;
        world.Fight.Damage.Hurt(Member, world.Creatures[Member].HitPoints, -1, -1, -1);
        game.Frame(new FrameInput(1, 45, 0, 320, 200, 0));
        Assert.Equal(Dead, world.Inventory.Members[Member]!.Petrified);
        foreach (var (request, frame) in new[] { (IntoTheCrypt, 2u), (BackOut, 3u) })
        {
            game.World.Events!.DeedState.Segment = request;
            game.Frame(new FrameInput(frame, 45, 0, 320, 200, 0));
            var now = game.World;
            Assert.Equal(DeathStates.Dead, now.Creatures[Member].DeathState);
            Assert.Equal(Dead, now.Inventory.Members[Member]!.Petrified);
            // the record a save writes holds the death too
            var record = game.PartyRecords()[now.World.Party.ToList().IndexOf(Member)];
            Assert.Equal(Dead, BitConverter.ToInt16(record, LifeStateAt));
        }
        Assert.NotSame(world, game.World);
    }
}
