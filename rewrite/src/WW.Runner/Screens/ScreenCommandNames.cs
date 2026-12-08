using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Menus;

namespace WW.Runner.Screens;

/// <summary>
/// The names of a screen's commands: a <see cref="HostApi.ScreenElement"/> carries its command as a number, a host's skin names it (<c>Tab</c>, <c>Slot</c>,
/// <c>Left</c> ...). The names are the screens' own command enums'; an element without a command is "Text".
/// </summary>
// new: no original counterpart; the door between the rules' named commands and a host's data that has no reference to the core
public static class ScreenCommandNames
{
    /// <summary>The command's name on a screen, "Text" for 0 on a screen whose commands start at 1, the number itself if the screen has no such command.</summary>
    public static string Of(ScreenKind screen, int command) => screen switch
    {
        ScreenKind.TownHub => Named<TownCommand>(command),
        ScreenKind.MemberSheet => Named<SheetCommand>(command),
        // the save/load screen's fields carry the original's value plus 1 (ClassicSaveLoadLayout); the slots' values are Slot and up
        ScreenKind.SaveLoad => command == 0 ? "Text" : command - 1 >= (int)SaveLoadCommand.Slot ? nameof(SaveLoadCommand.Slot) : ((SaveLoadCommand)(command - 1)).ToString(),
        ScreenKind.Request => Named<RequestCommand>(command),
        ScreenKind.Menu => Named<MenuCommand>(command),
        ScreenKind.Inn => Named<InnCommand>(command),
        ScreenKind.Graveyard => Named<GraveCommand>(command),
        ScreenKind.Creation => Named<CreationCommand>(command),
        ScreenKind.Building => Named<BuildingCommand>(command),
        ScreenKind.Front => Named<FrontCommand>(command),
        ScreenKind.Options => Named<OptionsCommand>(command),
        _ => command.ToString(System.Globalization.CultureInfo.InvariantCulture),
    };

    // an enum whose 0 is None: 0 is a text without a command
    private static string Named<T>(int command) where T : struct, Enum =>
        command == 0 ? "Text" : Enum.IsDefined(typeof(T), command) ? Enum.GetName(typeof(T), command)! : command.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
