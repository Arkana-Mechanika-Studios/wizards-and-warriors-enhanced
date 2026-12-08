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

    private const PointerButtons Left = PointerButtons.LeftPressed | PointerButtons.LeftHeld;
}
