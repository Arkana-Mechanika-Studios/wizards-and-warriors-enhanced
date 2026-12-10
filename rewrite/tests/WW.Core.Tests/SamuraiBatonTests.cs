using System.Reflection;
using WW.Core.Characters;
using WW.Core.Events;
using WW.Core.RuleSets;
using WW.Core.Scripts;

namespace WW.Core.Tests;

/// <summary>
/// The Samurai promotion's TAKEITEM 248 (GM 6 and GM 13) leaves the Samurai Baton with the member in both presets (switch Q12, data-protecting): its only
/// source is treasure record 77, so the original lets one Samurai per game finish the role's quest. Every other item is still taken.
/// </summary>
// new: tests GuildMachine's TAKEITEM against GMExecuteCode_ (guild.c), L_0054CC5C
public sealed class SamuraiBatonTests
{
    private const byte TakeItemOp = 13, EndOp = 1;

    // the seams answer nothing but the item taken
    public class Seams : DispatchProxy
    {
        public readonly List<int> Taken = [];

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method!.Name == nameof(IGuildScriptSeams.TakeItem))
            {
                Taken.Add((int)args![1]!);
            }
            return method.ReturnType.IsValueType && method.ReturnType != typeof(void) ? Activator.CreateInstance(method.ReturnType) : null;
        }
    }

    private static List<int> Run(GameRules rules, int item)
    {
        var party = new Party();
        party[0] = new PartyMember();
        var talk = new DialogueTalk(party, new WorldStates(new byte[4096], 0), new short[256]);
        talk.Cursor.Code = [TakeItemOp, (byte)item, (byte)(item >> 8), EndOp];
        var seams = DispatchProxy.Create<IGuildScriptSeams, Seams>();
        new GuildMachine(talk, new GuildmasterRecord(), new GameRandom(1), seams) { GameRules = rules }.Run();
        return ((Seams)(object)seams).Taken;
    }

    [Theory]
    [InlineData(RulePreset.Classic)]
    [InlineData(RulePreset.Fixed)]
    public void ThePromotionLeavesTheBatonWithTheMember(RulePreset preset) => Assert.Empty(Run(GameRules.Of(preset), 248));

    [Fact]
    public void AnyOtherItemIsTaken() => Assert.Equal([256], Run(GameRules.Classic, 256));

    [Fact]
    public void WithTheSwitchOffTheBatonIsTakenAsInTheOriginal() =>
        Assert.Equal([248], Run(GameRules.Classic.With(RuleSwitches.SamuraiBatonReturned, false), 248));
}
