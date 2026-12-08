namespace WW.Runner.Screens;

/// <summary>
/// A screen's message window as values, for an HD window that lays its messages out afresh: <c>dialog.window</c> names the command of the window's line
/// elements (the hub's <c>DialogLine</c>, a building's <c>Text</c>), <c>dialog.messages</c> how many messages, <c>dialog.message.N</c> each (oldest first,
/// the colour codes left out). The elements keep the original's lines (the game's state, its scrolling and the replays); drawing only.
/// </summary>
// new: no original counterpart; the original keeps only the broken lines (C# DialogLines.Format)
public static class DialogMessages
{
    /// <summary>The value naming the window's line elements' command.</summary>
    public const string Window = "dialog.window";

    /// <summary>The value counting the messages.</summary>
    public const string Count = "dialog.messages";

    /// <summary>The prefix of a message's value; its number follows.</summary>
    public const string Message = "dialog.message.";

    /// <summary>Adds the window of the elements of <paramref name="command"/> and its <paramref name="messages"/>.</summary>
    public static void Add(IDictionary<string, string> texts, string command, IReadOnlyList<string> messages)
    {
        texts[Window] = command;
        texts[Count] = messages.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
        for (var i = 0; i < messages.Count; i++)
        {
            texts[Message + i.ToString(System.Globalization.CultureInfo.InvariantCulture)] = messages[i];
        }
    }

    /// <summary>Adds the town's message window: a building's lines, or the hub's guide's.</summary>
    public static void Town(IDictionary<string, string> texts, TownGame home)
    {
        if (home.Building is { } building)
        {
            Add(texts, ScreenCommandNames.Of(HostApi.ScreenKind.Building, 0), TownDialogLines.Messages(building.Talk, building.Dialog, home.Content.DialogFont));
        }
        else if (home.Guide is { } guide)
        {
            Add(texts, nameof(Core.Screens.TownCommand.DialogLine), TownDialogLines.Messages(guide.Talk, guide.Dialog, home.Content.DialogFont));
        }
    }

    /// <summary>The messages <paramref name="text"/> (a values' reader) holds, oldest first; empty when there are none.</summary>
    public static IReadOnlyList<string> Of(Func<string, string> text) =>
        int.TryParse(text(Count), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var count)
            ? [.. Enumerable.Range(0, count).Select(i => text(Message + i.ToString(System.Globalization.CultureInfo.InvariantCulture)))] : [];
}
