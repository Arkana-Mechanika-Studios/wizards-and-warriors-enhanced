using System.Runtime.CompilerServices;
using WW.Content.Scripts;

namespace WW.Content.Tests.Scripts;

/// <summary>
/// The dialogue files read as the original's loaders read them: every slot of both directories lies inside its file; every NPC's and guildmaster's string and
/// keyword table decodes (seven NPCs with code have an empty string table); the scripts that exist end with END and one pad byte (the outside SDK's finding,
/// here checked on the files). No game text is written in the tests; real-file tests report "NOT RUN" without a game.
/// </summary>
// new: content tests for DialoguePak (orig: LoadNpcPakHead_, NPCLoadCode_, npc.c; LoadGmPakHead_, GMLoadCode_, guild.c)
public sealed class DialoguePakTests
{
    private const byte End = 0x01;

    private static byte[]? Game(string name, [CallerMemberName] string test = "")
    {
        var files = GameFiles.Find(name, test: test);
        return files.Count == 0 ? null : File.ReadAllBytes(files[0]);
    }

    [Fact]
    public void EveryNpcScriptDecodes()
    {
        if (Game(DialoguePak.NpcFile) is not { } file)
        {
            return;
        }
        var slots = DialoguePak.Slots(file, DialoguePak.NpcSlots, DialoguePak.NpcFile);
        var withCode = 0;
        var silent = 0;
        for (var n = 0; n < DialoguePak.Npcs; n++)
        {
            var script = DialoguePak.Npc(slots, n);
            if (script.Code.Length == 0)
            {
                continue;
            }
            withCode++;
            Assert.Equal(End, script.Code[^2]);
            silent += script.Strings.Count == 0 ? 1 : 0;
        }
        Assert.Equal(137, withCode);
        Assert.Equal(7, silent);
    }

    [Fact]
    public void EveryGuildmasterScriptDecodes()
    {
        if (Game(DialoguePak.GuildFile) is not { } file)
        {
            return;
        }
        var slots = DialoguePak.Slots(file, DialoguePak.GuildSlots, DialoguePak.GuildFile);
        var withCode = 0;
        for (var gm = 0; gm < DialoguePak.Guildmasters; gm++)
        {
            var script = DialoguePak.Guildmaster(slots, gm);
            if (script.Code.Length == 0)
            {
                continue;
            }
            withCode++;
            Assert.Equal(End, script.Code[^2]);
        }
        Assert.Equal(21, withCode);
    }

    [Fact]
    public void ASlotOutsideTheFileFails()
    {
        var file = new byte[16];
        BitConverter.GetBytes(16u).CopyTo(file, 0);
        BitConverter.GetBytes(100u).CopyTo(file, 4);
        Assert.Throws<ContentFormatException>(() => DialoguePak.Slots(file, 2, "test"));
    }

    [Fact]
    public void AStringWithoutItsEndFails()
    {
        byte[] table = [1, 0, 0, 0, 8, 0, 0, 0, (byte)'a', (byte)'b'];
        Assert.Throws<ContentFormatException>(() => DialoguePak.ReadStrings(table, "test"));
    }
}
