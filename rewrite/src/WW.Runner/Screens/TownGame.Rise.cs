using WW.Core;
using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Items;
using WW.Core.Physics;
using WW.Core.Screens;
using WW.HostApi;

namespace WW.Runner.Screens;

/// <summary>The level-up from the town's sheet: the walk's level-up screen over a town member's record.</summary>
// orig: PCLevelUp_ (pccreate.c) from the sheet's level ball (PCStatusSwitchBox_ in the town, mode 2)
// tests: TownSheetTests
public sealed partial class TownGame
{
    // the level-up of a member over its own creature: the level rules over the town's tables, the game's generator and equipment, its screen over the sheet;
    // null without the sheet's layout (creation's places are made from it)
    // orig: PCLevelUp_ (pccreate.c); the tables InitPCCreate_ reads, ChooseSkill_'s and ButtABReq_'s places (as WalkGame.LevelUpRulesOf)
    // UNCERTAIN: the creature of a member in the town is the sheet's unused one (MemberHitPoints 0): the hit points' gain goes to the record only; the
    // original's gMonster slot in the town holds what the last level left there
    private LevelUpScreen? Rise(int member, Creature creature, Equipment equipment)
    {
        if (_content.SheetLayout is not ClassicSheetLayout sheet || Party.Records[member] is not { } record)
        {
            return null;
        }
        var layout = new ClassicCreationLayout(sheet, name => _content.PanelFont?.StrWidth(name) ?? 0);
        var screen = new LevelUpScreen(member, record, creature,
            new LevelUpSetup(layout, _content.Creation, _content.Index, _content.Spells, _content.SpellName, Strings, Sounds))
        {
            Extras = Folder.Extras, WithBack = Rules().IsOn(Core.RuleSets.RuleSwitches.LevelUpBack),
        };
        var levels = new Levels(_content.Characters, _content.Spells, _content.Index, new CreatureTable(), Random, screen) { GameRules = Rules() };
        screen.Start(new LevelUp(levels, equipment, Random, screen, screen, Sounds) { Rounds = Rounds(), GameRules = Rules() });
        return screen;
    }

    // a turn of the level-up over the town's sheet; at its end the sheet again
    // orig: PCLevelUp_ (pccreate.c); its dialogs' loops (PCLevelUpDelay_, the ability and skill dialogs)
    private static void RiseTurn(TownSheet sheet, LevelUpScreen rise, ScreenPointer pointer, int elapsed)
    {
        rise.Turn(pointer, elapsed);
        if (rise.Done)
        {
            sheet.Rising = null;
        }
    }

    // the level-up's page with the sheet's panel around it (as the walk's RisingFrame)
    private ScreenFrame RiseFrame(TownSheet sheet, LevelUpScreen rise) =>
        _frame.Frame(ScreenKind.MemberSheet, (int)rise.Page, rise.Member, [.. sheet.Panel(rise.Member, rise.Page), .. LevelUpValues.Elements(rise)]);
}
