using System.Globalization;
using WW.Core.Screens;
using WW.Core.Text;

namespace WW.Runner.Screens;

/// <summary>
/// The level-up over the member's sheet as the host draws it: its dialog's fields as the sheet's (an ability's row, a skill's, the continue ball), the
/// text window's three lines, the info bar's line, the marks of an ability raised or pointed at.
/// </summary>
// orig: PCLevelUp_ (pccreate.c): DisplayTextAlign3_ of iMsg0 .. iMsg2; ABILButtReq_, PCDrawAbil_, ChooseSkillReq_ (pccreate.c)
internal static class LevelUpValues
{
    // pccrstr (2700 + n): the info bar's lines; abilstr 1100 the abilities' names, abilhelpstr 5600 their help
    private const int ChooseAbility = 2712, ClickAbility = 2713, ContinueOrBack = 2774, Abilities = 1100, AbilityHelp = 5600;

    /// <summary>
    /// The level-up's fields as the sheet's: an ability (group 2), a skill (group 0, as the skill book's), a spell (group 3: one to pick, or a known one's
    /// name), the continue ball; the spell page's book tabs are the sheet's own.
    /// </summary>
    public static IReadOnlyList<ScreenElement> Elements(LevelUpScreen rise) => [.. rise.Layout.Elements.Where(e => e.Command != (int)CreationCommand.Book)
        .Select(e => (CreationCommand)e.Command switch
        {
            CreationCommand.Ability => new ScreenElement((int)SheetCommand.BookElement, e.Argument, e.Area, ScreenElementKind.Text, $"ability {e.Argument}") { Group = 2 },
            CreationCommand.Skill => new ScreenElement((int)SheetCommand.BookElement, e.Argument, e.Area, ScreenElementKind.Text, $"skill {e.Argument}"),
            CreationCommand.Spell or CreationCommand.None => new ScreenElement((int)SheetCommand.BookElement, e.Argument, e.Area, ScreenElementKind.Text, e.Text) { Group = 3 },
            CreationCommand.Scroll => new ScreenElement((int)SheetCommand.ListScroll, e.Argument, e.Area, ScreenElementKind.Button, e.Text, e.Pressed),
            _ => new ScreenElement((int)SheetCommand.BookElement, e.Argument, e.Area, ScreenElementKind.Button, e.Text) { Group = 9 },
        })];

    /// <summary>A level-up's field's name among the values (the sheet's: its command and place).</summary>
    public static string Key(ScreenElement e) => $"{nameof(SheetCommand.BookElement)}@{N(e.Area.Left)},{N(e.Area.Top)}";

    /// <summary>The text window's lines, the info bar's line and the abilities' marks.</summary>
    public static void Add(LevelUpScreen rise, StringTable s, Dictionary<string, string> texts)
    {
        for (var i = 0; i < rise.Lines.Length; i++)
        {
            texts[$"levelup.text.{N(i)}"] = rise.Lines[i];
        }
        if (rise.Abilities is { } points)
        {
            texts[CreationHelp.InfoBar] = points.Points == 0 ? s.Text(ContinueOrBack) : CFormat.Sprintf(s.Text(ChooseAbility), points.Points);
            foreach (var e in Elements(rise).Where(e => e.Group == 2))
            {
                var key = $"{nameof(SheetCommand.BookElement)}@{N(e.Area.Left)},{N(e.Area.Top)}";
                CreationHelp.MoveNumber(texts, e.Argument, key);
                var raised = points.Added[e.Argument] > 0;
                texts[key + ".raised"] = raised ? "+" : "";
                texts[key + ".left"] = raised ? "" : "\u001e";
                texts[key + ".right"] = "\u001f";
                if (points.Points > 0)
                {
                    texts[key + CreationHelp.Hover] = CFormat.Sprintf(s.Text(ClickAbility), s.Text(Abilities + e.Argument), points.Points);
                    texts[key + CreationHelp.Help] = s.Text(AbilityHelp + e.Argument);
                }
            }
        }
        else if (rise.Skill is { } skill)
        {
            texts[CreationHelp.InfoBar] = skill.Picked ? s.Text(ContinueOrBack) : rise.SkillPrompt;
        }
    }

    private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);
}
