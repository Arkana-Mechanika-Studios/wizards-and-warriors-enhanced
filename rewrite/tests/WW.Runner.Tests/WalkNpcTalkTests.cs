using WW.Core.Scripts;
using WW.Core.Composition;
using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The walk on the user's save: the NPCs' talk. The dialogue files are read through the script readers; the Traveler (slot 18,
/// NPC 1, the nearest NPC to the save's party) greets a member who comes within its reach (the NpcReach), a click hails it, its script (the NPC machine)
/// says its speech and offers three answers, and the answer picked is taken up by the script. Every check reads the C# state.
/// </summary>
// new: replaces nothing in the original; the walk's check of the NPCs' talk
public sealed class WalkNpcTalkTests
{
    private const int Traveler = 18, TravelerNumber = 1, TalkHandler = 9, Npcs = 160, Guildmasters = 32;
    private const uint CreatureTag = 0x20000000;

    // 2,000 units south of the Traveler, facing it
    private static WalkGame ByTheTraveler(WalkStart start) => new(LevelLoader.Placed(start, [242021f, 4000f, 73730f, 512f]));

    private static void Frames(WalkGame game, ref uint n, int count)
    {
        for (var i = 0; i < count; i++)
        {
            WalkAttachmentsAndEffectsTests.Frame(game, ref n);
        }
    }

    /// <summary>Both dialogue files are read at the start: 160 NPC scripts (137 with code) and 32 guildmasters' (21 with code), as the content tests count them.</summary>
    [Fact]
    public void TheDialogueFilesAreRead()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        Assert.Equal(Npcs, start.Game.NpcScripts.Count);
        Assert.Equal(137, start.Game.NpcScripts.Count(s => s.Code.Length > 0));
        Assert.Equal(Guildmasters, start.Game.GuildScripts.Count);
        Assert.Equal(21, start.Game.GuildScripts.Count(s => s.Code.Length > 0));
    }

    /// <summary>
    /// The level's NPCs get their scripts; the Traveler greets the steered member who stands within its greeting reach: the member is linked, and the greeting's
    /// run from the script's start registers its handlers (the talk handler among them).
    /// </summary>
    [Fact]
    public void TheTravelerGreetsAMemberInReach()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = ByTheTraveler(start);
        Assert.Contains(Traveler, game.World.Npcs.Active);
        var traveler = game.World.Creatures[Traveler];
        Assert.Equal(TravelerNumber, traveler.Mind!.Number);
        // the save's script half is read, so the talk handler is the one the save's script registered
        Assert.Equal(441, traveler.Mind.Handlers[TalkHandler]);
        uint n = 0;
        Frames(game, ref n, 30);
        Assert.Equal(1, traveler.NpcGreeted[start.Game.Steered]);
        Assert.Empty(game.World.Npcs.Faults);
    }

    /// <summary>
    /// A click hails the Traveler: its speech is said line by line in the dialog window, then it asks a question with three answers (Yes, No, Buzzzz Off); the host
    /// picks the first, and the script takes it up ("Ssssplendid...") with the member's answer echoed.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void ATalkWithTheTravelerTakesAnAnswer()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = ByTheTraveler(start);
        uint n = 0;
        Frames(game, ref n, 30);
        WalkAttachmentsAndEffectsTests.Frame(game, ref n, WalkButtons.Use, WalkAttachmentsAndEffectsTests.PickOf(game, CreatureTag | Traveler));
        // the click makes the Traveler the member's partner; the keyword "Hail" is said from the lexicon's list (ProcessNPCTalk_'s C#)
        SayKeyword(game, ref n, "Hail");
        Frames(game, ref n, 600);
        var lines = game.World.Npcs.Lines;
        Assert.Contains("\u0007Traveler: \u0001Sssstranger, a word with you!", lines);
        Assert.NotNull(game.World.Npcs.Replies);
        Assert.Equal(["Yes", "No", "Buzzzz Off"], game.World.Npcs.Replies!.Answers);
        Assert.Equal(game.World.Npcs.Replies.Answers, game.Overlay().Answers);
        game.Frame(InterfaceClicks.Answer(n++, 33, 0));
        Frames(game, ref n, 600);
        Assert.Null(game.World.Npcs.Replies);
        // the answer is the line PCReplyMsg_ writes (the name in colour 10, the answer in colour 1, "..." unless it ends a sentence)
        Assert.Contains(lines, l => l.EndsWith(": \u0001Yes...", StringComparison.Ordinal));
        Assert.Contains("\u0007Traveler: \u0001Ssssplendid...", lines);
        Assert.Empty(game.World.Npcs.Faults);
    }

    private const string Enter = "\r";

    // a keyword said in the talk (the talk ball first when the member is not in it; a frame of the talk lists the member's keywords the NPCs near
    // answer; a click on the keyword's line picks it, Enter says it)
    internal static void SayKeyword(WalkGame game, ref uint n, string keyword)
    {
        if (game.World.ReadyModes[game.Interface.Screen.Steered] != WW.Core.Screens.ModeBalls.TalkMode)
        {
            game.Frame(InterfaceClicks.Ball(n++, 33, InterfaceClicks.Talk));
        }
        game.Frame(new FrameInput(n++, 33, 0, 0, 0, -1));
        var lexicon = game.World.Lexicon;
        var lines = game.Interface.Screen.Talk!.Lines.Select(w => System.Text.Encoding.Latin1.GetString(lexicon.Text(w))).ToList();
        var index = lines.FindIndex(t => string.Equals(t, keyword, StringComparison.OrdinalIgnoreCase));
        Assert.True(index >= 0, $"no keyword {keyword} in {string.Join(", ", lines)}");
        game.Frame(InterfaceClicks.Answer(n++, 33, index));
        game.Frame(new FrameInput(n++, 33, 0, 0, 0, -1) { Typed = TypedKeys.Of(Enter) });
    }

    /// <summary>A talk's frames are deterministic: the same start, clicks and answer give the same frames' hashes.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheTalkIsDeterministic()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        // each run loads its own start: the walk works on the start's member records (the script's SETPARTYREG writes them), so a second game over the same
        // start would begin where the first left them
        ulong Run()
        {
            var game = ByTheTraveler(WalkAttachmentsAndEffectsTests.Load()!);
            var pick = WalkAttachmentsAndEffectsTests.PickOf(game, CreatureTag | Traveler);
            ulong combined = 0;
            for (uint n = 0; n < 500; n++)
            {
                var input = n == 330 ? InterfaceClicks.Answer(n, 33, 0) : new FrameInput(n, 33, (ushort)(n == 30 ? WalkButtons.Use : WalkButtons.None), 0, 0, n == 30 ? pick : -1);
                combined = combined * 31 + game.Frame(input).StateHash;
            }
            return combined;
        }
        Assert.Equal(Run(), Run());
    }
}
