using WW.Content.Saves;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Screens;
using Xunit;
using static WW.Runner.Tests.BuildingTests;

namespace WW.Runner.Tests;

/// <summary>
/// The options book's reset adventures in the town (<c>ResetAdventures_</c> with 1): the adventures' working files are deleted (in memory: the game's
/// folder is only read), the party goes back to the inn, and each roster member loses its home town, its quest items, quests, NPC attitudes and bits,
/// guild ranks and roles, keeping its other items and getting its natural weapons made again.
/// </summary>
public sealed class ResetAdventuresTests
{
    [Fact]
    public void TheResetDeletesTheAdventuresFilesAndResetsTheRosterNotItsOtherItems()
    {
        if (Open() is not { } town)
        {
            return;
        }
        var files = town.Folder.Files;
        foreach (var name in new[] { GameArchive.WorldFile, GameArchive.SegmentFile(3), GameArchive.JournalFile(2), GameArchive.ShopFiles[4] })
        {
            files.Set(name, [1, 2, 3]);
        }
        files.Warship = 1;
        files.UniqueBits = 5;
        town.Party.HasWarship = true;
        town.GarethGreeting = false;

        // the first member: a quest item in the pack and another kept, a guild rank, a quest, a role level, an NPC's bit and attitude, a home town
        var slot = town.Party.Members[0].RosterSlot;
        var member = town.Party.Members[0];
        var quest = Kind(town, k => (k.Flags & ItemKind.Bound) != 0);
        var plain = Kind(town, k => k.Flags == 0);
        member.Items[10].Id = (short)quest;
        member.Items[11].Id = (short)plain;
        member.GuildRanks[2] = 3;
        member.QuestFlags[7] = 1;
        member.RoleLevels[1] = 4;
        member.NpcRegisters[5] = 0x10;
        member.Attitudes[9] = 50;
        member.HomeTown = 2;
        member.Items[Equipment.FirstNatural].Id = 0;

        town.ResetAdventures();

        Assert.Null(files.File(GameArchive.WorldFile));
        Assert.Null(files.File(GameArchive.SegmentFile(3)));
        Assert.Null(files.File(GameArchive.JournalFile(2)));
        Assert.Null(files.File(GameArchive.ShopFiles[4]));
        Assert.Equal(GameArchive.NoAutomap, files.Automap);
        Assert.Equal(0, files.Warship);
        Assert.Equal(0, files.UniqueBits);
        Assert.False(town.Party.HasWarship);
        Assert.True(town.GarethGreeting);
        Assert.Equal(0, town.Party.Count);                                   // PartyToInn_

        var after = town.Roster.Read(slot);
        Assert.Equal(0, after.Items[10].Id);
        Assert.Equal(plain, after.Items[11].Id);
        Assert.Equal(1, after.Items[Equipment.FirstNatural].Id);            // ItemToInv_ of kinds 1 to 4 into slots 56 to 59
        Assert.All(after.GuildRanks, r => Assert.Equal(0, r));
        Assert.Equal(0, after.QuestFlags[7]);
        Assert.Equal(0, after.RoleLevels[1]);
        Assert.Equal(0u, after.NpcRegisters[5]);
        Assert.Equal(0, after.Attitudes[9]);
        Assert.Equal(0, after.HomeTown);
    }

    private static int Kind(Runner.Screens.TownGame town, Func<ItemKind, bool> test) =>
        Enumerable.Range(5, town.ItemKinds.Count - 5).First(k => test(town.ItemKinds[k]));
}
