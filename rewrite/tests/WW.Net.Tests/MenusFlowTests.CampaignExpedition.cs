using WW.Core.PartyMovement;
using WW.HostApi;
using WW.Runner.Menus;
using WW.Runner.Tests;

namespace WW.Net.Tests;

public sealed partial class MenusFlowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CampaignExpeditionSavesOnlyAtSafeCrossings(bool busyExit)
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        using var host = group.Host();
        using var bo = group.Ready(host, "Bo");
        var session = group.Start(host, bo);
        var game = session.Game!;
        var guest = bo.Guest!;
        var frame = EnterThroughGate(session, 2, bo);
        frame = EnterThroughGate(session, frame);
        // Keep wandering monsters on the same schedule for both routes.
        game.World.Random.Reseed(1);
        frame = EnterCrypt(session, frame);
        var entry = LevelCheckpoint(group, session, 1);
        Assert.Equal(2, entry.Generation);
        guest.Poll();

        // Give the test party enough health to survive wandering monsters at the crossing.
        foreach (var member in game.World.World.Party)
        {
            var body = game.World.Creatures[member];
            body.HitPoints = body.MaxHitPoints = 9999;
        }
        var slot = game.Seats[1].Front!.Steered;
        var experience = game.World.Inventory.Members[slot]!.Experience;
        game.World.Inventory.Members[slot]!.Experience += 100;

        // The extended route adds ten minutes inside and five outside at 100 ms per frame.
        var extended = Environment.GetEnvironmentVariable("WW_CAMPAIGN_EXCURSION") == "1";
        Explore(extended ? 6000 : 30, entry.Generation);
        Assert.Equal(1, game.Start.Spoke);
        Assert.False(session.SaveCampaign().Saved);

        game.World.Events!.DeedState.Segment = TownSeatTests.CryptExit;
        session.Tick(SeatsTests.Idle(frame++));
        if (busyExit) game.World.Motion.OrderType[slot] = (short)OrderType.Give;
        session.Tick(SeatsTests.Idle(frame++));
        guest.Poll();
        Assert.True(game.ChangedLevel);
        Assert.Equal(0, game.Start.Spoke);
        if (busyExit) Assert.Equal(MultiplayerWords.English["mp.campaign.skipped"], session.AutomaticSaveNotice);
        var last = busyExit ? entry : LevelCheckpoint(group, session, 0);
        Assert.Equal(busyExit ? 2 : 3, last.Generation);
        game.World.Inventory.Members[slot]!.Experience += 50;
        Explore(extended ? 3000 : 15, last.Generation);

        // A restart now loses either both gains or just the outdoor gain.
        Assert.Equal(experience + (busyExit ? 0 : 100), SavedExperience(last));
        EnterCrypt(session, frame);
        guest.Poll();
        var next = LevelCheckpoint(group, session, 1);
        Assert.Equal(last.Generation + 1, next.Generation);
        Assert.Equal(next.Generation, guest.CampaignGeneration);
        Assert.Equal(experience + 150, SavedExperience(next));

        int SavedExperience(CampaignInfo checkpoint)
        {
            var save = group.Store.Load(checkpoint);
            var restored = save.Resume(fixture.Files, save.Owners());
            return restored.World.Inventory.Members[slot]!.Experience;
        }

        void Explore(int frames, int generation)
        {
            // A wandering monster can still have a blow queued at the end of the
            // walk. Wait up to five seconds for a quiet moment before asking to cross.
            var quiet = 0;
            var turns = 0;
            while (turns < frames || quiet < 3)
            {
                Assert.True(turns < frames + 50, "The party never got a quiet crossing.");
                var input = SeatsTests.Idle(frame++) with { ElapsedMilliseconds = 100 };
                guest.Send(input);
                var move = (turns % 100) switch
                {
                    0 => WalkButtons.StepRight,
                    1 => WalkButtons.StepLeft,
                    2 or 3 => WalkButtons.TurnRight,
                    _ => WalkButtons.None,
                };
                session.Tick(input with { PressedButtons = (ushort)move });
                guest.Poll();
                turns++;
                if (turns >= frames - 2) quiet = game.World.CanCheckpointLevel() ? quiet + 1 : 0;
                Assert.Equal(generation, session.Offer!.Generation);
                Assert.Equal(generation, guest.CampaignGeneration);
            }
            if (extended) Console.WriteLine($"Level {game.Start.Spoke} took {turns} input frames before the crossing.");
            Assert.Equal(2, game.World.World.Party.Count);
            Assert.All(game.World.World.Party, member => Assert.True(game.World.Creatures[member].HitPoints > 0));
        }
    }
}
