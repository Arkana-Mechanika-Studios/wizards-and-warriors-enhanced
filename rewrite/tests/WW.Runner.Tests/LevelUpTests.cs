using WW.Content.Saves;
using WW.Core.Characters;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// The level-up over the walk's sheet, from the fixture whose first member has its next level's experience (levelup-game00: save100-game00 with pc +0x110
/// at 1,000), played as the original's capture run played it: the sheet's level-up ball, the three lines, two points on Strength, the continue ball, the
/// sword skill, the continue ball. The member is then at level 2 with Strength 15, its sword raised by 100 points, one hit point more (the original's lines:
/// "You Made 2nd Level!", "You Gain 1 HitPoint!", "You Gain 2 Ability Points"), and the sheet is back on its book. Without the fixture: NOT RUN.
/// </summary>
// new: tests LevelUpScreen and the sheet's PCLevelUp_ call (orig: PCLevelUp_, ButtABReq_, ChooseSkill_)
public sealed class LevelUpTests
{
    [Fact]
    public void TheLevelUpRaisesTheMemberAsTheOriginals()
    {
        var game = WalkGameTests.GameFolder();
        var fixture = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "levelup-game00.sav"));
        if (fixture is null || !File.Exists(fixture))
        {
            TestSettings.NotRun("NOT RUN: the level-up needs WW_GAME_DIR and the fixture levelup-game00");
            return;
        }
        var walk = new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(fixture), new FolderGameFiles(game!)));
        var lines = new HashSet<string>();
        (uint Frame, short X, short Y, PointerButtons B)[] clicks =
            [(3, 590, 45, PointerButtons.RightPressed | PointerButtons.RightHeld), (9, 21, 222, Left), (104, 180, 292, Left), (107, 180, 292, Left), (110, 81, 266, Left),
             (132, 180, 189, Left), (142, 81, 266, Left)];
        var hitPoints = 0;
        for (uint f = 0; f < 170; f++)
        {
            var (x, y, b) = clicks.Where(c => c.Frame == f).Select(c => (c.X, c.Y, c.B)).DefaultIfEmpty(((short)320, (short)200, PointerButtons.None)).First();
            walk.Frame(new FrameInput(f, 45, 0, x, y, 0) { Pointer = b });
            if (f == 8)
            {
                hitPoints = walk.World.Creatures[0].MaxHitPoints;
            }
            if (walk.Sheet?.Rising is { } rise)
            {
                lines.UnionWith(rise.Lines.Where(l => l.Length > 0));
            }
        }
        var member = walk.World.Inventory.Members[0]!;
        Assert.Null(walk.Sheet!.Rising);
        Assert.Equal((2, 15, 1), (member.Level, (int)member.Abilities[0], walk.World.Creatures[0].MaxHitPoints - hitPoints));
        Assert.Superset(new HashSet<string> { "You Made 2nd Level!", "You Gain 1 HitPoint!", "You Gain 2 Ability Points" }, lines);
        Assert.Equal(SheetBook.Inventory, walk.Sheet.Sheet.Current.Book);
    }

    /// <summary>
    /// G23, fixed in both modes: with every skill at level 12 the original's skill pick refuses each click and has no back ball, so the
    /// level-up never ends. The pick is now skipped: after the ability points' continue ball the level-up goes on to its next step, the skills untouched. Before
    /// the fix the screen stayed on the skill book's pick.
    /// </summary>
    [Fact]
    public void TheLevelUpEndsWhenEverySkillIsAtLevel12()
    {
        var game = WalkGameTests.GameFolder();
        var fixture = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "levelup-game00.sav"));
        if (fixture is null || !File.Exists(fixture))
        {
            TestSettings.NotRun("NOT RUN: the level-up needs WW_GAME_DIR and the fixture levelup-game00");
            return;
        }
        // the fixture's first member with every skill at 30,000 points, level 12 (100 points, then half as many again for each level: 25,749 reach 12)
        var bytes = File.ReadAllBytes(fixture);
        var save = SaveGameReader.Parse(bytes);
        var record = save.Members[0].Record.ToArray();
        var whole = MemberRecordBytes.Read(record);
        for (var s = 1; s < PartyMember.SkillCount; s++)
        {
            whole.SkillPoints[s] = 30000;
        }
        MemberRecordBytes.WriteSkills(whole, record);
        save = save with { Members = [save.Members[0] with { Record = record }, .. save.Members.Skip(1)] };
        var walk = new WalkGame(LevelLoader.LoadSave(SaveGameWriter.Write(bytes, save), new FolderGameFiles(game!)));
        Assert.Equal(30000, walk.World.Inventory.Members[save.Members[0].Slot]!.SkillPoints[1]);
        // the level-up ball, two points on Strength, the continue ball; then nothing
        (uint Frame, short X, short Y, PointerButtons B)[] clicks =
            [(3, 590, 45, PointerButtons.RightPressed | PointerButtons.RightHeld), (9, 21, 222, Left), (104, 180, 292, Left), (107, 180, 292, Left), (110, 81, 266, Left)];
        var (rose, picked, after) = (false, false, false);
        PartyMember? risen = null;
        for (uint f = 0; f < 200; f++)
        {
            var (x, y, b) = clicks.Where(c => c.Frame == f).Select(c => (c.X, c.Y, c.B)).DefaultIfEmpty(((short)320, (short)200, PointerButtons.None)).First();
            walk.Frame(new FrameInput(f, 45, 0, x, y, 0) { Pointer = b });
            var rise = walk.Sheet?.Rising;
            rose |= rise is not null;
            risen = rise?.Record ?? risen;
            picked |= rise?.Skill is not null;
            // the step after the skills: the spells (the magic skills at 12 give this member spells to learn), or the end
            after |= rose && (rise is null || rise.Spell is not null);
        }
        Assert.True(rose, "the level-up did not start");
        Assert.False(picked, "a skill pick was asked with every skill at level 12");
        Assert.True(after, "the level-up did not go past the skills");
        Assert.Equal(2, risen!.Level);
        Assert.All(Enumerable.Range(1, PartyMember.SkillCount - 1), s => Assert.Equal(30000, risen.SkillPoints[s]));
        // the picks it could not spend wait for the member's next level-up, in the game's own record of the save (planned.md, G23)
        var waiting = walk.Folder.Extras.WaitingPicks[risen.RosterSlot];
        Assert.True(waiting > 0, "the unspent picks were not kept");
        var saved = walk.SaveFileNow("g23", "");
        Assert.Equal(waiting, ExtrasRecord.OfSave(saved).WaitingPicks[risen.RosterSlot]);
        Assert.Equal(waiting, new WalkGame(LevelLoader.LoadSave(saved, new FolderGameFiles(game!))).Folder.Extras.WaitingPicks[risen.RosterSlot]);
    }

    private const PointerButtons Left = PointerButtons.LeftPressed | PointerButtons.LeftHeld;

    /// <summary>
    /// Switch 8.11b: <c>PCLevelUpDelay_</c> shows the world view, which runs the world while a member rises; Classic keeps that, in Fixed
    /// the world's clock stands while the level-up is open. The fixture's level-up opened by the sheet's clicks, then 40 frames.
    /// </summary>
    [Fact]
    public void TheWorldWaitsWhileAMemberLevelsUpInFixed()
    {
        var game = WalkGameTests.GameFolder();
        var fixture = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "levelup-game00.sav"));
        if (fixture is null || !File.Exists(fixture))
        {
            TestSettings.NotRun("NOT RUN: the level-up needs WW_GAME_DIR and the fixture levelup-game00");
            return;
        }
        foreach (var (rules, runs) in new[] { (Core.RuleSets.GameRules.Classic, true), (Core.RuleSets.GameRules.Fixed, false) })
        {
            var walk = new WalkGame(LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(fixture)) with { GameRules = rules }, new FolderGameFiles(game!)));
            (uint Frame, short X, short Y, PointerButtons B)[] clicks = [(3, 590, 45, PointerButtons.RightPressed | PointerButtons.RightHeld), (9, 21, 222, Left)];
            var clock = 0f;
            for (uint f = 0; f < 60; f++)
            {
                var (x, y, b) = clicks.Where(c => c.Frame == f).Select(c => (c.X, c.Y, c.B)).DefaultIfEmpty(((short)320, (short)200, PointerButtons.None)).First();
                walk.Frame(new FrameInput(f, 45, 0, x, y, 0) { Pointer = b });
                if (f == 15)
                {
                    Assert.NotNull(walk.Sheet?.Rising);
                    clock = walk.World.Simulation.Clock.Seconds;
                }
            }
            Assert.NotNull(walk.Sheet?.Rising);
            Assert.Equal(runs, walk.World.Simulation.Clock.Seconds > clock);
        }
    }

    /// <summary>
    /// Switch 8.11a (Fixed): the level-up's dialogs have creation's back ball. Two points on Strength, then Back: Strength is back to its value and the two
    /// points are offered again (no new roll); then two points, continue, the sword picked, Back: the sword's points are undone and the pick is asked again.
    /// The end is the original's: Strength 15, the sword 100 points more, one hit point more (the hit points are not rolled again).
    /// </summary>
    [Fact]
    public void BackUndoesTheLevelsChoicesInFixed()
    {
        var game = WalkGameTests.GameFolder();
        var fixture = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "levelup-game00.sav"));
        if (fixture is null || !File.Exists(fixture))
        {
            TestSettings.NotRun("NOT RUN: the level-up needs WW_GAME_DIR and the fixture levelup-game00");
            return;
        }
        var walk = new WalkGame(LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(fixture)) with { GameRules = Core.RuleSets.GameRules.Fixed },
            new FolderGameFiles(game!)));
        const short StrengthX = 180, StrengthY = 292, SwordX = 180, SwordY = 189, BallX = 81, ContinueY = 266, BackY = 300;
        var strengthAfterBack = -1;
        var steps = new Queue<(Func<LevelUpScreen, bool> Ready, short X, short Y)>(
        [
            (r => r.Abilities is { Points: > 0 }, StrengthX, StrengthY),
            (r => r.Abilities is { Points: > 0 }, StrengthX, StrengthY),
            (r => r.Abilities is { Points: 0, Ball.Pressed: CreationCommand.None }, BallX, BackY),
            (r => r.Abilities is { Points: 2 } && (strengthAfterBack = r.Record.Abilities[0]) >= 0, StrengthX, StrengthY),
            (r => r.Abilities is { Points: > 0 }, StrengthX, StrengthY),
            (r => r.Abilities is { Points: 0, Ball.Pressed: CreationCommand.None }, BallX, ContinueY),
            (r => r.Skill is { Picked: false, Ball.Pressed: CreationCommand.None }, SwordX, SwordY),
            (r => r.Skill is { Picked: true, Ball.Pressed: CreationCommand.None }, BallX, BackY),
            (r => r.Skill is { Picked: false, Ball.Pressed: CreationCommand.None }, SwordX, SwordY),
            (r => r.Skill is { Picked: true, Ball.Pressed: CreationCommand.None }, BallX, ContinueY),
        ]);
        var (hitPoints, sword, strength) = (0, 0, 0);
        PartyMember? risen = null;
        var rose = false;
        for (uint f = 0; f < 400 && !(rose && walk.Sheet?.Rising is null); f++)
        {
            rose |= walk.Sheet?.Rising is not null;
            var (x, y, b) = f switch
            {
                3 => ((short)590, (short)45, PointerButtons.RightPressed | PointerButtons.RightHeld),
                9 => ((short)21, (short)222, Left),
                _ => ((short)320, (short)200, PointerButtons.None),
            };
            if (walk.Sheet?.Rising is { } rise && steps.Count > 0 && steps.Peek().Ready(rise))
            {
                (x, y, b) = (steps.Peek().X, steps.Peek().Y, Left);
                steps.Dequeue();
            }
            if (f == 8)
            {
                hitPoints = walk.World.Creatures[0].MaxHitPoints;
                risen = walk.World.Inventory.Members[0];
                (sword, strength) = (risen!.SkillPoints.Max(), risen.Abilities[0]);
            }
            walk.Frame(new FrameInput(f, 45, 0, x, y, 0) { Pointer = b });
        }
        Assert.Empty(steps);
        Assert.Null(walk.Sheet!.Rising);
        var member = walk.World.Inventory.Members[0]!;
        Assert.Equal(strength, strengthAfterBack);
        Assert.Equal((2, strength + 2, 1), (member.Level, (int)member.Abilities[0], walk.World.Creatures[0].MaxHitPoints - hitPoints));
        Assert.Equal(sword + 100, member.SkillPoints.Max());
    }

    /// <summary>
    /// Switch 8.10 (Fixed): a member who gains two or more levels before a guild visit keeps a round of training for each level gained untrained, in the
    /// game's own record of the save; Classic keeps none (the original's one round). The fixture's first member is given the experience of several levels and
    /// a clear trainings' word; every dialog of the level-up is passed by its continue ball.
    /// </summary>
    [Fact]
    public void EachUntrainedLevelKeepsItsTrainingRoundInFixed()
    {
        var game = WalkGameTests.GameFolder();
        var fixture = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "levelup-game00.sav"));
        if (fixture is null || !File.Exists(fixture))
        {
            TestSettings.NotRun("NOT RUN: the level-up needs WW_GAME_DIR and the fixture levelup-game00");
            return;
        }
        var bytes = File.ReadAllBytes(fixture);
        var save = SaveGameReader.Parse(bytes);
        var record = save.Members[0].Record.ToArray();
        var whole = MemberRecordBytes.Read(record);
        (whole.Experience, whole.TrainingsTaken) = (12000, 0);
        MemberRecordBytes.Write(whole, record);
        save = save with { Members = [save.Members[0] with { Record = record }, .. save.Members.Skip(1)] };
        var made = SaveGameWriter.Write(bytes, save);
        foreach (var (rules, keeps) in new[] { (Core.RuleSets.GameRules.Classic, false), (Core.RuleSets.GameRules.Fixed, true) })
        {
            var walk = new WalkGame(LevelLoader.Load(SaveGameReader.Parse(made) with { GameRules = rules }, new FolderGameFiles(game!)));
            PartyMember? risen = null;
            var rose = false;
            for (uint f = 0; f < 2000 && !(rose && walk.Sheet?.Rising is null); f++)
            {
                rose |= walk.Sheet?.Rising is not null;
                var (x, y, b) = f switch
                {
                    3 => ((short)590, (short)45, PointerButtons.RightPressed | PointerButtons.RightHeld),
                    9 => ((short)21, (short)222, Left),
                    _ => ((short)320, (short)200, PointerButtons.None),
                };
                if (walk.Sheet?.Rising is { } rise)
                {
                    risen = rise.Record;
                    var ball = rise.Abilities?.Ball ?? rise.Skill?.Ball ?? rise.Spell?.Ball;
                    if (ball is { Pressed: CreationCommand.None })
                    {
                        ball.Press(CreationCommand.Continue);
                    }
                }
                walk.Frame(new FrameInput(f, 45, 0, x, y, 0) { Pointer = b });
            }
            Assert.Null(walk.Sheet!.Rising);
            Assert.True(risen!.Level >= 3, $"the member rose to level {risen.Level} only");
            var kept = walk.Folder.Extras.TrainingRounds[risen.RosterSlot];
            Assert.Equal(keeps ? risen.Level - 1 : 0, kept.Count);
            Assert.All(kept, r => Assert.Equal(0u, r));
            // kept in the save's own record and read back
            var saved = walk.SaveFileNow("g43", "");
            Assert.Equal(kept, ExtrasRecord.OfSave(saved).TrainingRounds[risen.RosterSlot]);
        }
    }
}
