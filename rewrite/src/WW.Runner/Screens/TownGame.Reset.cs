using WW.Content.Saves;
using WW.Runner.Walk;

namespace WW.Runner.Screens;

/// <summary>The options book's reset adventures, in the town: the working files of the adventures deleted, the party back at the inn, the roster's members reset.</summary>
// orig: ResetAdventures_ (deep6.c), ConFig_DoMouseFieldInput_ (config.c); with 1 after the book's two questions
// tests: ResetAdventuresTests
public sealed partial class TownGame
{
    /// <summary>
    /// Every adventure undone: the world, the levels, the journals, the shops and the automap start again (<see cref="WorkingFiles.ResetAdventures"/>), the
    /// party goes to the inn, the members lose their quests, quest items, guild ranks and roles (<see cref="RosterReset"/>); the guide greets the next party
    /// again, the warship and the guildmasters' unique bits are cleared. Only the working files and the roster change, never a save.
    /// </summary>
    // orig: ResetAdventures_ (deep6.c); the unlinks, Levelmap_Create_, the automap's resets, then with 1 PartyToInn_ and ResetPCCharacters_
    // orig: PartyToInn_, ResetPCCharacters_ (pccreate.c); then gGarethFlag 1, gPartyWarshipFlag 0, gGMUniqueBits 0, gNewInfoReady 1
    public void ResetAdventures()
    {
        Folder.ResetAdventures();
        PartyToInn();
        var (equipment, _) = _content.Items(Random);
        RosterReset.Run(Roster, _content.ItemKinds, equipment, _content.Maker(Random), Rules());
        GarethGreeting = true;
        Party.HasWarship = false;
        Party.Guild.Unique = 0;
        SaveGuild();
    }
}
