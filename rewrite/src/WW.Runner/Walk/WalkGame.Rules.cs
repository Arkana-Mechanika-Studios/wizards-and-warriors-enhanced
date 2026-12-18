using WW.Content.Saves;
using WW.Runner.Mods;
using WW.Core.RuleSets;
using WW.Runner.Flow;
using WW.Runner.Menus;
using WW.Runner.Screens;

namespace WW.Runner.Walk;

// new: not in the original; the rules of the game being played: what a load says of the save's rules record, and the settings'
// "Rules for this game", which keeps a copy of the game, saves it with the other rules as a new slot and goes on from that save
public sealed partial class WalkGame : IGameRules
{
    /// <summary>The folder in the player's folder where a game is copied before its rules are switched.</summary>
    public const string RulesCopies = "rules-copies";

    private IReadOnlyList<Content.TextReason> _rulesNotices = [];

    /// <inheritdoc/>
    public GameRules Rules => _world.GameRules;

    // the world's switches keep the sockets' key marks in the game's own record, the working files' (X6); the pack's rules what the pouches hold (2.2.4)
    private void ShareTheExtras()
    {
        _world.Events?.ShareExtras(Folder.Extras);
        _world.Inventory.Inventory.Pouches = Folder.Extras.Pouches;
        ApplyStackLimit();
    }

    // the town's shops and temple play the game's rules too, as they are when asked (a switch of "Rules for this game" reaches them)
    private void ShareTheRules(TownGame? home)
    {
        if (home is not null)
        {
            home.Rules = () => Rules;
        }
    }

    /// <summary>The game's rules as a line ("Fixed", "Classic, with 1.1.18c on"), for a problem report.</summary>
    public string RulesLine => Rules.ToString();

    /// <summary>A save's rules as a line ("Fixed", "Classic, with 1.1.18c on", "Fixed + ludmeister 1.1"): its records', Classic without one.</summary>
    public static string RulesOfSave(byte[] save) => SavedMods.RulesLine(save);

    /// <summary>A save's rules without its mods ("Fixed", "Classic, with 1.1.18c on"): a session's rules line.</summary>
    public static string RulesAloneOfSave(byte[] save) => SavedMods.Records(save).Rules.Rules.ToString();

    /// <summary>The rules for new games as a line ("Fixed"): a session's rules line when the player has no save.</summary>
    public static string RulesForNewGames(GameSettings settings) => settings.RulesForNewGames().ToString();

    /// <summary>The ids of the mods a save names.</summary>
    public static IReadOnlyList<string> ModIdsOfSave(byte[] save) => [.. SavedMods.Records(save).Mods.Select(m => m.Id)];

    /// <summary>
    /// What the player is told of the loaded save's records (an unreadable record, a mod missing), once, in <paramref name="texts"/>' words (English when null),
    /// each sentence a line (<see cref="ModsAtLoad.NoticeBreak"/>); null when there is nothing (left) to tell.
    /// </summary>
    public string? TakeRulesNotice(MenuTexts? texts = null)
    {
        var notices = _rulesNotices;
        _rulesNotices = [];
        return notices.Count == 0 ? null : string.Join(ModsAtLoad.NoticeBreak, notices.Select((texts ?? MenuTexts.English).Say));
    }

    // a start made from a save: what its rules record and its mod say to the player is kept for the host to show
    private WalkStart Noticed(WalkStart start)
    {
        _rulesNotices = start.Save?.RulesNotices ?? [];
        return start;
    }

    /// <inheritdoc/>
    public string? RulesRefusal(MenuTexts? texts = null) =>
        RefusalKey() is { } key ? (texts ?? MenuTexts.English)[key] : null;

    // the translation's key of why the rules cannot be switched now, or null
    private string? RefusalKey() =>
        SaveFolder is not IPlayerFolder ? "settings.rules.noFolder"
        : !InWorld || _saveLoad is not null || _seat.Question is not null || _seat.Sheet is not null ? "settings.rules.inWorldOnly"
        : _walkStart.Reload is null ? "settings.rules.noReload"
        : InAFight ? "settings.rules.inFight"
        : FreeSlot() is null ? "settings.rules.noFreeSlot"
        : null;

    /// <inheritdoc/>
    public string SwitchRules(RulePreset preset, MenuTexts? texts = null)
    {
        var t = texts ?? MenuTexts.English;
        var presetName = t[$"settings.value.rules.{RulePresets.Name(preset)}"];
        if (RulesRefusal(t) is { } refusal)
        {
            return refusal;
        }
        if (Rules.Preset == preset && Rules.IsPlainPreset)
        {
            return t.Of("settings.rules.already", presetName);
        }
        var folder = (IPlayerFolder)SaveFolder!;
        var slot = FreeSlot()!.Value;
        var now = folder.Now;
        var description = _walkStart.Save?.Description is { Length: > 0 } before ? before : "Game";
        var date = new WalkSave(folder, Texts, SaveFileNow).Date();
        // the game as it is now, with its rules, kept first; nothing changes if the copy cannot be written
        var copy = SaveFileNow(description, date);
        var copyName = $"{RulesCopies}/{now:yyyyMMdd-HHmmss}-{Rules.Preset.ToString().ToLowerInvariant()}.sav";
        folder.WriteFile(copyName, copy);
        // the same save with the new rules' record (the record is the only difference), as a new slot, and the game goes on from it
        var file = SaveFile.Parse(copy);
        file.Gap = SaveGap.Join(RulesRecord.Write(preset), SaveGap.Extras(file.Gap).ToArray());
        file.Description = SaveGameWriter.Field(file.Description, Shortened($"{description} ({preset})", SaveFile.DescriptionBytes - 1));
        var switched = file.Bytes();
        folder.Write(slot, switched);
        LoadSaved(folder.Read(slot) ?? switched);
        return t.Of("settings.rules.switched", presetName, (slot + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), RulesCopies);
    }

    // the first empty save slot, or null
    private int? FreeSlot() => Enumerable.Range(0, MenuLoadScreen.Slots).Cast<int?>().FirstOrDefault(s => SaveFolder?.Read(s!.Value) is null);

    // a creature in use, alive, not of the party, not an NPC (whose target is whom it walks to or talks with) and not a pacifist, is after a member
    private bool InAFight
    {
        get
        {
            var party = _world.World.Party;
            return Enumerable.Range(0, _world.Creatures.Count).Any(s => !party.Contains(s) && _world.Creatures[s] is { InUse: not 0, DeathState: 0, Species: 0 } c
                && (c.AiFlags & Core.Creatures.CreatureFlags.Pacifist) == 0 && party.Contains(c.Target));
        }
    }

    private static string Shortened(string text, int most) => text.Length <= most ? text : text[..most];
}
