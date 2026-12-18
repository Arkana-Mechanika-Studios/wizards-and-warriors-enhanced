using WW.Core.Screens;

namespace WW.Runner.Menus;

/// <summary>
/// The multiplayer screens' words: the original's own (the shipped string table, <c>D6STRING.DAT</c>: every language pack carries them) by their ids, and
/// our own few (the password, the LAN, the rules shown read-only, the refusals) by their keys in the language files (<see cref="MenuTexts"/>, <c>ww.ftl</c>).
/// </summary>
/// <param name="game">A string of the game's table by its id (<c>StringTable.Text</c>).</param>
/// <param name="own">Our own words (a language pack's over the English).</param>
// new: the texts of the original's multiplayer screens (mpconn.c's dpconstr[n] is string 6000 + n; deep6.c's spokestr[n] 5000 + n) and of ours beside them
public sealed class MultiplayerWords(Func<int, string> game, MenuTexts own)
{
    /// <summary>The words of the original's texts in English where no table is given (the tests).</summary>
    public static MultiplayerWords English => Of(null, MenuTexts.English);

    /// <summary>The words of a game's table (null: the English of the texts these screens use) and our own.</summary>
    public static MultiplayerWords Of(Func<int, string>? game, MenuTexts own) =>
        new(game ?? (id => EnglishGame.TryGetValue(id, out var text) ? text : $"string {id}"), own);

    /// <summary>
    /// The words of a game's files (their string table; none: the English) and our own; with <paramref name="translated"/> (a language pack's words for
    /// an English line of the table, null: none) each line of a text (its parts between <c>~</c>) in the pack's words: the screens cut a text into lines of
    /// their own (<see cref="Wrap"/>), which the drawing's overlay would no longer know as the game's (v18a).
    /// </summary>
    public static MultiplayerWords OfFiles(Assets.IGameFiles files, MenuTexts own, Func<string, string?>? translated = null)
    {
        Func<int, string>? table = files.Exists(WW.Content.Text.TextReaders.StringFile)
            ? WW.Content.Text.TextReaders.ReadStrings(files.Read(WW.Content.Text.TextReaders.StringFile)).Text : null;
        if (translated is null)
        {
            return Of(table, own);
        }
        var english = Of(table, own);
        // the text whole (its ~ kept), else line by line
        return Of(id => english.Raw(id) is var raw && translated(raw) is { } whole ? whole : string.Join('~', raw.Split('~').Select(line => translated(line) ?? line)), own);
    }

    /// <summary>Our own words.</summary>
    public MenuTexts Own { get; } = own;

    // a text of the game's table as it is
    private string Raw(int id) => game(id);

    /// <summary>A text of the game's table, its line breaks (<c>~</c>) as spaces.</summary>
    public string Game(int id) => game(id).Replace('~', ' ');

    /// <summary>A text of the game's table with its <c>%s</c> or <c>%d</c> filled, its line breaks as spaces.</summary>
    public string Game(int id, string value) => Fill(Game(id), value);

    /// <summary>A text of the game's table in its lines (split at <c>~</c>), each <c>%s</c> filled with <paramref name="value"/>.</summary>
    public IReadOnlyList<string> Lines(int id, string value = "") => [.. game(id).Split('~').Select(l => Fill(l, value))];

    /// <summary>Our own words by key.</summary>
    public string this[string key] => Own[key];

    /// <summary>Our own words by key, with <c>{0}</c> ... filled.</summary>
    public string Of(string key, params string[] args) => Own.Of(key, args);

    // a C format's first %s or %d filled
    private static string Fill(string text, string value)
    {
        var at = text.IndexOf('%', StringComparison.Ordinal);
        return at >= 0 && at + 1 < text.Length && text[at + 1] is 's' or 'd' ? text[..at] + value + text[(at + 2)..] : text;
    }

    /// <summary>Our own words of the multiplayer screens, by key, in English (the table of <see cref="MenuTexts"/>).</summary>
    public static IEnumerable<(string Key, string English)> Texts() => OwnEnglish.Select(p => (p.Key, p.Value));

    private static readonly IReadOnlyDictionary<string, string> OwnEnglish = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["mp.wizard.back"] = "Back",
        ["mp.wizard.next"] = "Next",
        ["mp.wizard.addressHelp"] = "Leave the box empty to look for games on this network (the LAN).",
        ["mp.wizard.passwordTitle"] = "Password",
        ["mp.wizard.passwordHost"] = "A password the players must give to join; leave it empty for none.",
        ["mp.wizard.passwordJoin"] = "This game asks for a password.",
        ["mp.wizard.players"] = "Players: {0}",
        ["mp.wizard.locked"] = "{0} (password)",
        ["mp.wizard.searching"] = "Looking for games...",
        ["mp.wizard.adventureTitle"] = "Choose the Adventure",
        ["mp.campaign.title"] = "Shared campaigns",
        ["mp.campaign.help"] = "The host saves in town and at safe level changes. Manual saves require a town hub.",
        ["mp.campaign.new"] = "New shared campaign",
        ["mp.campaign.more"] = "More campaigns",
        ["mp.campaign.import"] = "Play copies of your characters. Move campaigns/rescue-*.txt offline after joining.",
        ["mp.campaign.resume"] = "#{0} {1}",
        ["mp.campaign.backup"] = "Recover #{0} {1}",
        ["mp.campaign.rollback"] = "Recover checkpoint #{0}. Choose Ready only if you agree to lose later progress.",
        ["mp.campaign.rejoin"] = "Rejoin your group on this PC. No shared checkpoint yet.",
        ["mp.campaign.recoverHost"] = "Restore checkpoint #{0}? Later progress will be lost. Exit the room to cancel.",
        ["mp.campaign.return"] = "Shared campaign #{0}. Rejoin with your saved character on this PC.",
        ["mp.campaign.refused"] = "Seat unavailable. Check your profile or use Lost key in the lobby.",
        ["mp.campaign.failed"] = "Save failed. Check disk space and the campaign folder.",
        ["mp.campaign.busy"] = "Finish all actions and gather active players in town.",
        ["mp.campaign.wait"] = "Waiting for {0} to return to a town hub.",
        ["mp.campaign.group"] = "All active players must join and be ready.",
        ["mp.campaign.unavailable"] = "Check your campaign files and key. Use Lost key with a saved code.",
        ["mp.campaign.missing"] = "Some campaigns could not be read. Check the game version and your backups.",
        ["mp.key.backup"] = "Keep this file offline",
        ["mp.key.file"] = "rescue-...-{0}.txt",
        ["mp.key.lost"] = "Lost key",
        ["mp.key.title"] = "Recovery code",
        ["mp.key.host"] = "World {0}. Next replaces the host key. Back cancels.",
        ["mp.key.guest"] = "World {0}. Enter your private code. The host must approve.",
        ["mp.key.invalid"] = "Enter all 32 letters and digits from your recovery file.",
        ["mp.key.replace"] = "Replace player {0} ({1})?",
        ["mp.key.compare"] = "Compare {0} by voice",
        ["mp.key.invalidate"] = "The old key and code will stop working.",
        ["mp.key.wait"] = "Waiting for host approval.",
        ["mp.key.allow"] = "Approve",
        ["mp.key.deny"] = "Decline",
        ["mp.key.failed"] = "Key replacement failed. Reopen the campaign.",
        ["mp.campaign.mods"] = "Shared campaigns require Classic or Fixed without rule mods.",
        ["mp.campaign.saved"] = "Shared checkpoint #{0} saved.",
        ["mp.campaign.unsaved"] = "No shared checkpoint yet.",
        ["mp.campaign.save"] = "Save campaign",
        ["mp.campaign.inn"] = "Stay at inn",
        ["mp.campaign.innConfirm"] = "Hand over quest items. Choose Stay at inn again.",
        ["mp.campaign.innPending"] = "Waiting for the host...",
        ["mp.campaign.innBusy"] = "Finish actions and return to the town hub or inn.",
        ["mp.campaign.stayed"] = "At the inn. The host must save to keep your stay.",
        ["mp.campaign.resting"] = "{0} (inn)",
        ["mp.players.inn"] = "at inn",
        ["mp.world.inn"] = "{0} is staying at the inn.",
        ["mp.tip.inn"] = "At the hub or inn, let the group play and save without you. Give them any quest items they need first.",
        ["mp.tip.campaignLeave"] = "Leave without staying at the inn. The group needs you back before it can save.",
        ["mp.campaign.saveQuit"] = "Save and quit",
        ["mp.campaign.discard"] = "Quit without saving",
        ["mp.campaign.autoSaved"] = "Shared checkpoint #{0} saved automatically.",
        ["mp.campaign.autoFailed"] = "Autosave failed. Check disk space and save before quitting.",
        ["mp.campaign.levelDate"] = "Level change {0}",
        ["mp.campaign.skipped"] = "Level save skipped. Finish actions and save in town.",
        ["mp.campaign.levelFailed"] = "Level save failed. Check disk space and save in town.",
        ["mp.campaign.autoDate"] = "Auto {0}",
        ["mp.campaign.manualDate"] = "Manual {0}",
        ["mp.tip.saveQuit"] = "Save for everyone and close the session. All active players must be at a town hub.",
        ["mp.campaign.quit"] = "Quit again to discard progress since the last save.",
        ["mp.campaign.left"] = "Campaign closed. The host keeps the last shared save.",
        ["mp.campaign.locked"] = "This campaign keeps its saved room settings.",
        ["mp.wizard.newAdventure"] = "New adventure",
        ["mp.wizard.newAdventureHelp"] = "The game's starting world, as a new game begins it.",
        ["mp.wizard.continueSave"] = "Continue a save",
        ["mp.wizard.continueSaveHelp"] = "A world you saved in single play, as you left it.",
        ["mp.wizard.savesTitle"] = "Choose a Save",
        ["mp.wizard.party"] = "Party: {0}",
        ["mp.room.safeguard"] = "Safeguard",
        ["mp.room.town"] = "Start town",
        ["mp.room.difficulty"] = "Monsters",
        ["mp.room.encounters"] = "Encounters",
        ["mp.room.rules"] = "Rules: {0}",
        ["mp.room.ruleMods"] = "Rule mods: {0}",
        ["mp.room.none"] = "none",
        ["mp.room.host"] = "host",
        ["mp.room.chat"] = "Type to chat, Enter sends",
        ["mp.notice.badRoster"] = "Cannot read ROSTER.DAT or its pouch file. Check both or restore a backup.",
        ["mp.notice.badSave"] = "The adventure cannot be loaded. Leave the room and choose another.",
        ["mp.notice.cannotHost"] = "Cannot host on port {0}: {1}",
        ["mp.notice.left"] = "You left the session.",
        ["mp.notice.saving"] = "Saving your roster...",
        ["mp.notice.ending"] = "Waiting for players to save...",
        ["mp.notice.giftPending"] = "Quest reward at risk. Choose Quit again to end.",
        ["mp.notice.packFull"] = "Pack full. Put away held items before Quit.",
        ["mp.notice.hostSave"] = "Session ended. Your progress could not be fully saved.",
        ["mp.notice.pending"] = "Some players have not confirmed their saves.",
        ["mp.notice.unconfirmed"] = "No final roster saved. Last checkpoint kept.",
        ["mp.notice.ok"] = "OK",
        ["mp.world.left"] = "{0} has left the session.",
        ["mp.world.back"] = "{0} is back in the session.",
        ["mp.world.joined"] = "{0} has joined the session.",
        ["mp.refused.protocol"] = "the host speaks another version of the session's messages",
        ["mp.refused.build"] = "the host plays build {0}, this program is {1}",
        ["mp.refused.rules"] = "the host plays {0}, this program {1}",
        ["mp.refused.ruleMods"] = "the host plays the rule mods [{0}], this program [{1}]",
        ["mp.refused.more"] = "{0} more",
        ["mp.refused.mods"] = "{0} mods",
        ["mp.refused.full"] = "the game has its six players",
        ["mp.refused.password"] = "the password is not the game's",
        ["mp.tip.safe"] = "Safe: players cannot hurt each other; area spells spare the party; peaceful people only with the {0} key held",
        ["mp.tip.protected"] = "Protected: players cannot hurt each other, even with the {0} key held; area spells hit the party",
        ["mp.tip.guard"] = "PC Guard: a player can hurt another only with the {0} key held",
        ["mp.tip.deathmatch"] = "Deathmatch: everything is allowed",
        ["mp.tip.town"] = "Every player starts in the village of Valeia, at its inn",
        ["mp.tip.monsters"] = "How strong the monsters are, for every player",
        ["mp.tip.encounters"] = "How often monsters come, for every player",
        ["mp.tip.ready"] = "Tick it when you are ready: the host starts once every player is",
        ["mp.tip.start"] = "Start the game once every player is ready",
        ["mp.room.talks"] = "Talks",
        ["mp.room.timePhase"] = "Time-phase",
        ["mp.room.original"] = "Original",
        ["mp.room.protect"] = "Protect",
        ["mp.room.shared"] = "Shared",
        ["mp.tip.talksOriginal"] = "Original: the world runs on while a player talks with a character, and creatures may attack the talker",
        ["mp.tip.protect"] = "Protect the talker: while a player talks with a character, no creature targets or hurts its member, and the member cannot move or act until the talk ends",
        ["mp.tip.timeOriginal"] = "Original: real time only, with no time-phase and no pause, as in the original's network game",
        ["mp.tip.shared"] = "Shared time-phase: each player's time key asks for it, and it runs while every player in the world asks; the host's pause key pauses the game for everyone",
        ["mp.world.phaseAsks"] = "{0} asks for time-phase ({1} of {2}).",
        ["mp.world.phaseWithdraws"] = "{0} no longer asks for time-phase ({1} of {2}).",
        ["mp.world.paused"] = "The host has paused the game for everyone.",
        ["mp.world.resumed"] = "The host has lifted the pause.",
        ["mp.menu.title"] = "Session",
        ["mp.menu.leave"] = "Leave the session",
        ["mp.players.player"] = "Player",
        ["mp.players.character"] = "Character",
        ["mp.players.where"] = "Where",
        ["mp.players.ping"] = "Ping",
        ["mp.players.inWorld"] = "in the world",
        ["mp.players.inTown"] = "in town",
        ["mp.players.away"] = "away",
        ["mp.players.banned"] = "banned",
        ["mp.players.none"] = "none yet",
        ["mp.kick.title"] = "Kick {0}?",
        ["mp.kick.reason"] = "Reason: {0}",
        ["mp.kick.typeReason"] = "Type a reason (or none), then choose",
        ["mp.notice.kicked"] = "The host has kicked you from the session.",
        ["mp.notice.banned"] = "The host has banned you from this session.",
        ["mp.notice.reason"] = "Reason: {0}",
        ["mp.world.kicked"] = "{0} was kicked from the session.",
        ["mp.refused.banned"] = "the host has banned you from this game",
        ["mp.tip.players"] = "The players, their characters, where they are and their ping; you may kick a player from here",
        ["mp.tip.kick"] = "Send this player back to its own town, with your reason; it may join again",
        ["mp.tip.ban"] = "Send this player back to its own town, with your reason, and refuse it until the session ends",
        ["mp.tip.cancel"] = "Keep this player in the session",
        ["mp.tip.leave"] = "Leave the session for the main menu; your character goes back to your roster as it is now",
        ["mp.tip.menuResume"] = "Back to the game; the world did not stop while this menu was open",
    };

    /// <summary>
    /// Where each of our own multiplayer texts shows and what its arguments are, by key (<see cref="MenuTexts.NoteTable"/>: the translator's template says it
    /// in the text's comment). The wizard's help column and the warnings wrap their lines at spaces; a title, a button or a heading is one line, narrowed to
    /// its box when it is wider.
    /// </summary>
    // new: v18a (every text new in 1.2.0 says where it shows)
    public static IEnumerable<KeyValuePair<string, string>> Notes() => OwnNotes;

    // the column's help (184 px a line, wrapped at about 28 letters), a warning in the request box (263 px a line, wrapped at about 44 letters, four lines at
    // most), a refusal's reason (a warning's line)
    private const string HelpNote = "the multiplayer wizard's right column, the help under the box (184 px a line, wrapped at spaces, about 28 letters a line)";
    private const string WarningNote = "a warning in the request box over the multiplayer picture (263 px a line, wrapped at spaces, about 44 letters, four lines at most)";
    private const string TipNote = "a tooltip in the game room, shown when the pointer rests on its element (wrapped at spaces into lines of about 300 px)";
    private const string MenuColumnNote = "the host's player list (its session menu's 8512 \"Current Players\"), a column's heading (one line, about 130 px)";
    private const string MenuCellNote = "the host's player list, a cell of a player's row (one line, about 130 px)";
    private const string MenuTipNote = "a tooltip over a session's in-game menu, shown when the pointer rests on its button (wrapped at spaces into lines of about 300 px)";
    private const string RefusedNote = WarningNote + ", the line after 5046 \"Network Error ~ NAME Unable To Join\": why the host refused the player";

    private static readonly IReadOnlyDictionary<string, string> OwnNotes = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["mp.wizard.back"] = "the multiplayer wizard's Back button (a blank button of 83 px, under the right column)",
        ["mp.wizard.next"] = "the multiplayer wizard's Next button (a blank button of 83 px, under the right column)",
        ["mp.wizard.addressHelp"] = HelpNote + ", on the page 6103 \"Enter IP Address of Host\"",
        ["mp.wizard.passwordTitle"] = "the multiplayer wizard's page title over the right column (one line, about 220 px), on the password pages",
        ["mp.wizard.passwordHost"] = HelpNote + ", on the host's password page",
        ["mp.wizard.passwordJoin"] = HelpNote + ", on the password page of a game that asks for one",
        ["mp.wizard.players"] = HelpNote + ", on the page 6019 \"Choose Session to Join\" under the chosen game; $arg0: the game's players' names, joined with \", \"",
        ["mp.wizard.locked"] = "the multiplayer wizard's list of games (a row of 184 px); $arg0: the game's name (as its host typed it)",
        ["mp.wizard.searching"] = HelpNote + ", on the list of games while it is looked for",
        ["mp.wizard.adventureTitle"] = "the multiplayer wizard's page title over the right column (one line, about 220 px), on the host's page that chooses the adventure (after the session's name)",
        ["mp.campaign.title"] = "adventure list and campaign page title",
        ["mp.campaign.help"] = "adventure page help",
        ["mp.campaign.new"] = "first campaign row",
        ["mp.campaign.more"] = "cycle through the remaining campaign rows",
        ["mp.campaign.import"] = "campaign import help",
        ["mp.campaign.resume"] = "campaign list row, $arg0 checkpoint number, $arg1 world name",
        ["mp.campaign.backup"] = "recovery row, $arg0 checkpoint number, $arg1 world name",
        ["mp.campaign.rollback"] = "recovery consent, $arg0 checkpoint number",
        ["mp.campaign.rejoin"] = "session list when the host has not saved yet",
        ["mp.campaign.recoverHost"] = "host recovery warning before Start, $arg0 checkpoint number",
        ["mp.campaign.return"] = "session list, $arg0 checkpoint number",
        ["mp.campaign.refused"] = "join refusal",
        ["mp.campaign.failed"] = "save failure in the host menu",
        ["mp.campaign.busy"] = "busy host menu",
        ["mp.campaign.wait"] = "host menu, $arg0 player name",
        ["mp.campaign.group"] = "waiting for the original group before Start",
        ["mp.campaign.unavailable"] = "load failure in the wizard or room, keep the file name player.key",
        ["mp.campaign.missing"] = "the campaign list skipped an unreadable save",
        ["mp.key.backup"] = "local recovery reminder in the room",
        ["mp.key.file"] = "lobby filename, keep rescue-...- and .txt literal, $arg0 public device check",
        ["mp.key.lost"] = "button beside a saved campaign or a listed session",
        ["mp.key.title"] = "wizard title for private code entry",
        ["mp.key.host"] = "host key warning in the wizard, $arg0 world ID prefix",
        ["mp.key.guest"] = "guest code entry in the wizard, $arg0 world ID prefix",
        ["mp.key.invalid"] = "code length warning",
        ["mp.key.replace"] = "host approval box, $arg0 saved player number, $arg1 saved name",
        ["mp.key.compare"] = "both screens during approval, $arg0 public device check to compare by voice",
        ["mp.key.invalidate"] = "host approval warning",
        ["mp.key.wait"] = "guest sign-in with recovery proof",
        ["mp.key.allow"] = "approve a guest identity change",
        ["mp.key.deny"] = "deny a guest identity change",
        ["mp.key.failed"] = "failed access update",
        ["mp.campaign.mods"] = "incompatible rules in the wizard",
        ["mp.campaign.saved"] = "status on all machines, $arg0 checkpoint number",
        ["mp.campaign.unsaved"] = "session menu before the first save",
        ["mp.campaign.save"] = "campaign host menu button",
        ["mp.campaign.inn"] = "campaign guest menu button",
        ["mp.campaign.innConfirm"] = "confirm staying behind with all inventory",
        ["mp.campaign.innPending"] = "waiting for the host to accept an inn stay",
        ["mp.campaign.innBusy"] = "the inn stay was refused",
        ["mp.campaign.stayed"] = "an accepted stay is only durable after a checkpoint",
        ["mp.campaign.resting"] = "saved guest allowed to miss the session, $arg0 player name",
        ["mp.players.inn"] = "player list, guest staying at the inn",
        ["mp.world.inn"] = "world message, $arg0 player name",
        ["mp.tip.inn"] = "campaign inn tooltip",
        ["mp.tip.campaignLeave"] = "ordinary campaign departure tooltip",
        ["mp.campaign.saveQuit"] = "save the campaign and return to the main menu on success",
        ["mp.campaign.discard"] = "leave without another save, asks for confirmation",
        ["mp.campaign.autoSaved"] = "town return confirmation, $arg0 checkpoint number",
        ["mp.campaign.autoFailed"] = "automatic save failure, retry manually",
        ["mp.campaign.levelDate"] = "arrival in the picker, $arg0 UTC date and time",
        ["mp.campaign.skipped"] = "an unsafe transition cannot be saved",
        ["mp.campaign.levelFailed"] = "failed write after a level change",
        ["mp.campaign.autoDate"] = "automatic checkpoint in the picker, $arg0 UTC date and time",
        ["mp.campaign.manualDate"] = "manual checkpoint in the picker, $arg0 UTC date and time",
        ["mp.tip.saveQuit"] = "host save and quit tooltip",
        ["mp.campaign.quit"] = "campaign host quit confirmation",
        ["mp.campaign.left"] = "after leaving a campaign",
        ["mp.campaign.locked"] = "room options on resume",
        ["mp.wizard.newAdventure"] = "the host's adventure page of the multiplayer wizard, the first row of its list (a row of 184 px): the session plays the game's starting world",
        ["mp.wizard.newAdventureHelp"] = HelpNote + ", on the host's adventure page while New adventure is chosen",
        ["mp.wizard.continueSave"] = "the host's adventure page of the multiplayer wizard, the second row of its list (a row of 184 px), shown when the host has a save: the session plays a save",
        ["mp.wizard.continueSaveHelp"] = HelpNote + ", on the host's adventure page while Continue a save is chosen",
        ["mp.wizard.savesTitle"] = "the multiplayer wizard's page title over the right column (one line, about 220 px), on the host's list of its saves, newest first",
        ["mp.wizard.party"] = HelpNote + ", on the host's list of saves under the chosen save's date; $arg0: the names of the save's party, joined with \", \"",
        ["mp.room.safeguard"] = "the game room's right column, the heading over the four safeguard buttons (one line, 192 px)",
        ["mp.room.town"] = "the game room's right column, the heading over the start town's button (Valeia, every player's start; one line, 192 px)",
        ["mp.room.difficulty"] = "the game room's right column, the label left of the monsters' skull slider (one line, 90 px)",
        ["mp.room.encounters"] = "the game room's right column, the label left of the encounters' skull slider (one line, 90 px)",
        ["mp.room.rules"] = "the game room's right column, a line under the sliders (180 px); $arg0: the rules the game plays (Classic or Fixed and its switches)",
        ["mp.room.ruleMods"] = "the game room's right column, a line under the rules (180 px); $arg0: the rule mods' names, joined with \", \", or mp.room.none",
        ["mp.room.none"] = "the game room's rule mods line, and a refusal's lists of rule mods, when there is none (one word)",
        ["mp.room.host"] = "the game room's players' panel, under the host's name where a player's 6049 Ready shows (one line, 126 px)",
        ["mp.room.chat"] = "the game room's chat box, shown while nothing is typed (one line, 374 px)",
        ["mp.notice.badRoster"] = WarningNote + ", when a roster cannot be read or is incomplete",
        ["mp.notice.badSave"] = WarningNote + ", over the game room when the host's Start finds its chosen save cannot be loaded (a damaged or unknown file)",
        ["mp.notice.cannotHost"] = WarningNote + "; $arg0: the port's number, $arg1: the system's reason (in the system's language)",
        ["mp.notice.left"] = "the main menu's notice line after the player left a session with the menu key (one line)",
        ["mp.notice.saving"] = "short wait after a guest chooses Leave, while the host returns the roster (one line)",
        ["mp.notice.ending"] = "host waits for the players to save their last rosters (one line)",
        ["mp.notice.giftPending"] = "host session menu warning on Quit during a quest hand-in (one line)",
        ["mp.notice.packFull"] = "host session menu warning when a held item would be lost on Quit (one line)",
        ["mp.notice.hostSave"] = "main menu warning when the host cannot save local progress (one line)",
        ["mp.notice.pending"] = "host's main menu warning when a guest has not confirmed the last roster (one line)",
        ["mp.notice.unconfirmed"] = "main menu warning when a guest leaves without receiving a final roster (one line)",
        ["mp.notice.ok"] = "the OK button of a multiplayer warning (a round button of 33 px: keep it to two or three letters)",
        ["mp.world.left"] = "the message window of every player in the world (wrapped as the game's lines), when a player left on purpose; $arg0: the player's name",
        ["mp.world.back"] = "the message window of every player in the world (wrapped as the game's lines), when a dropped player came back; $arg0: the player's name",
        ["mp.world.joined"] = "the message window of every player in the world (wrapped as the game's lines), when a player joined late; $arg0: the player's name",
        ["mp.refused.protocol"] = RefusedNote,
        ["mp.refused.build"] = RefusedNote + "; $arg0: the host's build (a version such as 1.2.0), $arg1: this program's",
        ["mp.refused.rules"] = RefusedNote + "; $arg0: the rules the host plays (Classic or Fixed and its switches), $arg1: this program's",
        ["mp.refused.ruleMods"] = RefusedNote + "; $arg0: the host's rule mods, joined with \", \" (or mp.room.none), $arg1: this program's",
        ["mp.refused.more"] = "the last part of a list of rule mods in mp.refused.ruleMods when the notice cannot name them all (the log has them all), after the names it shows; $arg0: how many more",
        ["mp.refused.mods"] = "a list of rule mods in mp.refused.ruleMods when the notice can name none of them (the log has them all); $arg0: how many",
        ["mp.refused.full"] = RefusedNote,
        ["mp.refused.password"] = RefusedNote,
        ["mp.tip.safe"] = TipNote + ", on the safeguard button 6053 \"Safe\"; $arg0: the override key's name as the options book's 4325 \"Safemode Override:\" says it (without the colon)",
        ["mp.tip.protected"] = TipNote + ", on the safeguard button 6052 \"Protected\"; $arg0: the override key's name (4325 without the colon)",
        ["mp.tip.guard"] = TipNote + ", on the safeguard button 6051 \"PC Guard\"; $arg0: the override key's name (4325 without the colon)",
        ["mp.tip.deathmatch"] = TipNote + ", on the safeguard button 6050 \"Deathmatch\"",
        ["mp.tip.town"] = TipNote + ", on the start town's button and name (8750, Valeia: every player starts there)",
        ["mp.tip.monsters"] = TipNote + ", on the monsters' skull slider (mp.room.difficulty)",
        ["mp.tip.encounters"] = TipNote + ", on the encounters' skull slider (mp.room.encounters)",
        ["mp.tip.ready"] = TipNote + ", on a player's Ready box (6049)",
        ["mp.tip.start"] = TipNote + ", on the host's Start Game button (6006)",
        ["mp.room.talks"] = "the game room's right column, lower panel: the heading over the two buttons of the host's option for talks with characters (one line, 83 px)",
        ["mp.room.timePhase"] = "the game room's right column, lower panel: the heading over the two buttons of the host's option for the time-phase (one line, 83 px)",
        ["mp.room.original"] = "the game room's right column, lower panel: the button of a host option that keeps the original game's way (a blank button of 83 px), under mp.room.talks and under mp.room.timePhase",
        ["mp.room.protect"] = "the game room's right column, lower panel: the button under mp.room.talks that protects a player while it talks with a character (a blank button of 83 px)",
        ["mp.room.shared"] = "the game room's right column, lower panel: the button under mp.room.timePhase that shares the time-phase among the players (a blank button of 83 px)",
        ["mp.tip.talksOriginal"] = TipNote + ", on the Original button under mp.room.talks",
        ["mp.tip.protect"] = TipNote + ", on the button mp.room.protect",
        ["mp.tip.timeOriginal"] = TipNote + ", on the Original button under mp.room.timePhase",
        ["mp.tip.shared"] = TipNote + ", on the button mp.room.shared",
        ["mp.world.phaseAsks"] = "the message window of every player in the world (wrapped as the game's lines), when a player asks for the shared time-phase with its time key; $arg0: the player's name, $arg1: how many players ask now, $arg2: how many players are in the world",
        ["mp.world.phaseWithdraws"] = "the message window of every player in the world (wrapped as the game's lines), when a player no longer asks for the shared time-phase; $arg0: the player's name, $arg1: how many players ask now, $arg2: how many players are in the world",
        ["mp.world.paused"] = "the message window of every player in the world (wrapped as the game's lines), when the host pauses the game with its pause key (the game's \"paused\" card shows over every view)",
        ["mp.world.resumed"] = "the message window of every player in the world (wrapped as the game's lines), when the host lifts its pause",
        ["mp.menu.title"] = "the title of a session's in-game menu (Escape in the world; one line, 400 px): the host's and a player's, which do not pause the game",
        ["mp.menu.leave"] = "a player's session menu (Escape in the world), the button that leaves the session (a button of 240 px)",
        ["mp.players.player"] = MenuColumnNote + ", the players' names' column (8512 \"Current Players\")",
        ["mp.players.character"] = MenuColumnNote + ", the characters' column",
        ["mp.players.where"] = MenuColumnNote + ", the column that says where each player is",
        ["mp.players.ping"] = MenuColumnNote + ", the connections' round trip column",
        ["mp.players.inWorld"] = MenuCellNote + ", under mp.players.where: the player is in the world",
        ["mp.players.inTown"] = MenuCellNote + ", under mp.players.where: the player is in its own town (its inn, hub or a building)",
        ["mp.players.away"] = MenuCellNote + ", under mp.players.where: the player dropped or was kicked; its place is kept for its return",
        ["mp.players.banned"] = MenuCellNote + ", under mp.players.where: the host banned the player for the session",
        ["mp.players.none"] = MenuCellNote + ", under mp.players.character: the player has not chosen its character at its inn yet",
        ["mp.kick.title"] = "the title of the host's question before a kick (one line, 400 px); $arg0: the player's name",
        ["mp.kick.reason"] = "the reason's box of the host's question before a kick (one line, 480 px); $arg0: the reason typed so far",
        ["mp.kick.typeReason"] = "the line under the host's question before a kick (one line, 600 px), while no reason is typed",
        ["mp.notice.kicked"] = "the main menu's notice line of a kicked player, back in its town (one line)",
        ["mp.notice.banned"] = "the main menu's notice line of a kicked and banned player, back in its town (one line)",
        ["mp.notice.reason"] = "after mp.notice.kicked or mp.notice.banned on the same notice line; $arg0: the host's reason, as the host typed it",
        ["mp.world.kicked"] = "the message window of every player in the world (wrapped as the game's lines), when the host kicked a player; $arg0: the player's name",
        ["mp.refused.banned"] = RefusedNote,
        ["mp.tip.players"] = MenuTipNote + ", on the host's session menu's 8512 \"Current Players\" button",
        ["mp.tip.kick"] = MenuTipNote + ", on 6009 \"Kick User\" (the player list's row, and the question before a kick)",
        ["mp.tip.ban"] = MenuTipNote + ", on 6010 \"Ban User\" in the question before a kick",
        ["mp.tip.cancel"] = MenuTipNote + ", on 6028 \"Cancel\" in the question before a kick",
        ["mp.tip.leave"] = MenuTipNote + ", on mp.menu.leave",
        ["mp.tip.menuResume"] = MenuTipNote + ", on the session menu's Resume (menus.paused.resume)",
    };

    /// <summary>The ids of the game's strings the multiplayer screens read (the string table's <c>str:ID</c> keys in a language pack).</summary>
    public static IEnumerable<int> GameIds => EnglishGame.Keys;

    // the original's texts the screens read, as the English game ships them (the tests' table without a game folder)
    private static readonly IReadOnlyDictionary<int, string> EnglishGame = new Dictionary<int, string>()
    {
        [5021] = "...Waiting...~For Other Players", [5033] = "...Waiting...~For Controller", [5034] = "...Loading...~Please Wait",
        [5041] = "MULTI-PLAYER CONNECT", [5046] = "Network Error~%s Unable To Join", [5061] = "Dropping %s from the session!",
        [6000] = "TCP/IP", [6006] = "Start Game", [6007] = "Exit", [6016] = "Choose Connection Type", [6017] = "Enter Your Name",
        [6009] = "Kick User", [6010] = "Ban User", [6028] = "Cancel",
        [6018] = "Host or Join a Session?", [6019] = "Choose Session to Join",
        [6020] = "Your computer will need the TCP/IP protocol installed and must be connected to the Internet or a Local Area Network (LAN)",
        [6023] = "Enter the name you would like to assign to this session - Your local IP address is: %s",
        [6024] = "Enter the name you would like to assign to this session",
        [6049] = "Ready", [6050] = "Deathmatch", [6051] = "PC Guard", [6052] = "Protected", [6053] = "Safe", [6054] = "Max Players: 6",
        [6055] = "...Error...~All Clients~Must Be Unreadied", [6056] = "...Error...~Only The Host~May Change Options",
        [6057] = "...Error...~All Clients~Must Be Ready", [6058] = "...Warning...~The Host Has~Left The Game",
        [6082] = "Host", [6083] = "Host a Game", [6084] = "Join", [6085] = "Join a Game", [6086] = "Connecting...", [6092] = "Enter the Session Name",
        [6093] = "%s's Game", [6096] = "...Error...~There Are~No Sessions To Join", [6101] = "Level: %d", [6102] = "Controller: %s",
        [6103] = "Enter IP Address of Host", [6112] = "INFO",
        [4022] = "Easy", [4023] = "Normal", [4024] = "Hard", [4025] = "Seldom", [4026] = "Average", [4027] = "Often",
        [4325] = "Safemode Override:",
        [8512] = "Current Players", [8750] = "The Village Of Valeia", [8751] = "The Town Of Ishad N'ha", [8752] = "The Port Of Brimloch Roon",
    };

    /// <summary>A text cut into lines of at most <paramref name="width"/> characters at its spaces, and at its line breaks (a help block of the wizard's right column).</summary>
    // orig: DrawTextBlock_ (mpconn.c) wraps a text in a column (its code not written in the project; the column's width is the original's 180)
    public static IReadOnlyList<string> Wrap(string text, int width)
    {
        var lines = new List<string>();
        foreach (var paragraph in text.Split('\n'))
        {
            var line = "";
            foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.Length > 0 && line.Length + 1 + word.Length > width)
                {
                    lines.Add(line);
                    line = "";
                }
                line = line.Length == 0 ? word : line + " " + word;
            }
            if (line.Length > 0)
            {
                lines.Add(line);
            }
        }
        return lines;
    }

    /// <summary>A text element at a place, in one of the multiplayer screens' looks (<see cref="MultiplayerLook"/>; a skin picks its font by it).</summary>
    internal static ScreenElement Text(int left, int top, int right, int bottom, string text, int look = MultiplayerLook.Title) =>
        new(0, look, new ScreenArea(left, top, right, bottom), ScreenElementKind.Text, text);

    /// <summary>A button at a place, giving a command and its argument.</summary>
    internal static ScreenElement Button(MenuCommand command, int argument, int left, int top, int right, int bottom, string text, bool pressed = false) =>
        new((int)command, argument, new ScreenArea(left, top, right, bottom), ScreenElementKind.Button, text, pressed);
}
