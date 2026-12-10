using WW.Content.Saves;
using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Physics;
using WW.Core.RuleSets;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Screens;
using WW.Runner.Walk;
using WW.TestSupport;
using Xunit;
using static WW.Runner.Tests.BuildingTests;

namespace WW.Runner.Tests;

/// <summary>
/// The Fixed switches that need the game's data, on the fixtures and in the town: a body sinking at the save kept (1.4.1, both presets), the creatures' heights at a load
/// (1.5.11), the walking NPCs at a load (1.5.3), the bob after a load (1.5.5), Rumphy's experience (G47), the Golden Lamp taken where it lies (X4), the
/// reset that keeps the roles' levels (G49) and a drop while the armory is open (G26a). Classic keeps the original's ways.
/// </summary>
// new: tests LevelContents, WalkNpcTalk.Load, WalkWorld.KeepAcrossTheLoad, Damage, NpcMachine's TAKEPARTYITEM, RosterReset and TownGame.Dropped by preset
public sealed class Fix2WalkTests
{
    private const int SinkingSlot = 62, Rumphy = 12, GoldenLamp = 442, NotUsable = 903, Bought = -1, EvilEye = 178;
    private const byte Invoked = 0x10;

    private static (byte[] Bytes, FolderGameFiles Files)? Fixture(string name)
    {
        var folder = WalkGameTests.GameFolder();
        var path = folder is null ? null : Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", name));
        if (folder is null || path is null || !File.Exists(path))
        {
            TestSettings.NotRun($"NOT RUN: Fix2WalkTests needs the game folder and fixtures/{name}");
            return null;
        }
        return (File.ReadAllBytes(path), new FolderGameFiles(folder));
    }

    private static WalkGame Walk((byte[] Bytes, FolderGameFiles Files) fixture, RulePreset preset)
    {
        var file = SaveFile.Parse(fixture.Bytes);
        file.Gap = RulesRecord.Write(preset);
        return new WalkGame(LevelLoader.LoadSave(file.Bytes(), fixture.Files));
    }

    // the original's own save made about 3 s after the load of body-game01: slot 62 at its place, sunk to 1,287.5, its rest
    // clock run out and fading (register 1.4.1); some 6 s after the load the body is gone, as it would be unsaved
    [Theory]
    [InlineData(RulePreset.Classic)]
    [InlineData(RulePreset.Fixed)]
    public void ABodySinkingAtTheSaveIsKeptAndVanishesOnItsTime(RulePreset preset)
    {
        if (Fixture("body-game01.sav") is not { } fixture)
        {
            return;
        }
        var walk = Walk(fixture, preset);
        var spider = walk.World.Creatures[SinkingSlot];
        Assert.NotEqual(0, spider.InUse);
        Assert.Equal(DeathStates.Dead, spider.DeathState);
        Assert.Equal(CreatureAction.Dead, spider.Action);
        uint frame = 0;
        for (; frame < 80; frame++)
        {
            walk.Frame(new FrameInput(frame, 45, 0, 320, 200, 0));
        }
        Assert.Equal(1287.5f, spider.Position.Y, 0.01f);                       // the original's save after its load
        Assert.Equal(0, spider.FallStart);
        Assert.Equal(1, spider.FadeDirection);
        for (; frame < 200; frame++)
        {
            walk.Frame(new FrameInput(frame, 45, 0, 320, 200, 0));
        }
        Assert.NotEqual(0, spider.AiFlags & CreatureFlags.Gone);
    }

    // the creatures of a level read from its segment: slot, height
    private static Dictionary<int, float> Heights(WalkGame walk) =>
        walk.World.World.CreatureObjects.Keys.Where(s => s >= CreatureTable.PartySlots).ToDictionary(s => s, s => walk.World.Creatures[s].Height);

    /// <summary>The product's save of a new game's first level holds the heights of the level's starting segment, some of other models.</summary>
    [Fact]
    public void FixedGivesEachCreatureItsModelsHeight()
    {
        if (Fixture("product-tour-game00.sav") is not { } fixture)
        {
            return;
        }
        var classic = Heights(Walk(fixture, RulePreset.Classic));
        var fixedWalk = Walk(fixture, RulePreset.Fixed);
        var fixedHeights = Heights(fixedWalk);
        Assert.Equal(classic.Keys.Order(), fixedHeights.Keys.Order());
        Assert.Contains(classic.Keys, s => classic[s] != fixedHeights[s]);
        var templates = LevelLoader.LoadSave(fixture.Bytes, fixture.Files).Game.Creatures.Where(c => c.Template is not null).ToDictionary(c => c.Slot, c => c.Template!);
        Assert.All(fixedHeights.Keys.Where(templates.ContainsKey), s =>
            Assert.Equal(CreatureEntry.Heights(templates[s].TypeId, templates[s].ModelHeight, templates[s].ModelLift).Height, fixedHeights[s]));
    }

    [Fact]
    public void FixedKeepsTheNpcsWalkingAfterALoad()
    {
        if (Fixture("save100-game00.sav") is not { } fixture)
        {
            return;
        }
        var classic = Walk(fixture, RulePreset.Classic).World;
        var fixedWorld = Walk(fixture, RulePreset.Fixed).World;
        // the NPCs saved walking (action 1) whose start runs SetNPCMode_: it stands them in Classic, Fixed leaves them walking (two in this save)
        var walking = fixedWorld.Npcs.Active.Where(s => fixedWorld.Creatures[s].Action == 1).ToArray();
        Assert.Equal(2, walking.Count(s => classic.Creatures[s].Action != 1));
    }

    [Theory]
    [InlineData(RulePreset.Classic, 5)]
    [InlineData(RulePreset.Fixed, 0)]
    public void ALoadStartsTheBobAfreshInFixed(RulePreset preset, int bob)
    {
        if (Fixture("save100-game00.sav") is not { } fixture)
        {
            return;
        }
        var file = SaveFile.Parse(fixture.Bytes);
        file.Gap = RulesRecord.Write(preset);
        var start = LevelLoader.LoadSave(file.Bytes(), fixture.Files);
        var before = new WalkGame(start).World;
        before.Body.Bob = 5;                                                   // the walk before stopped mid-step
        var after = new WalkGame(start with { Game = start.Game with { FollowsAnotherWorld = true } }).World;
        after.KeepAcrossTheLoad(before);
        Assert.Equal(bob, after.Body.Bob);
    }

    [Theory]
    [InlineData(RulePreset.Classic, false, true)]
    [InlineData(RulePreset.Fixed, false, true)]                                // his first death pays in both
    [InlineData(RulePreset.Classic, true, true)]
    [InlineData(RulePreset.Fixed, true, false)]                                // a reformed Rumphy pays nothing and drops no treasure in Fixed
    public void RumphyPaysOnceInFixed(RulePreset preset, bool diedBefore, bool pays)
    {
        if (Fixture("crypt-game00.sav") is not { } fixture)
        {
            return;
        }
        var world = Walk(fixture, preset).World;
        var slot = Enumerable.Range(CreatureTable.PartySlots, world.Creatures.Count - CreatureTable.PartySlots)
            .First(s => world.Creatures[s].Kind == Rumphy && world.Creatures[s].InUse != 0);
        var rumphy = world.Creatures[slot];
        world.Fight.Book.NpcStatus[rumphy.Species] = diedBefore ? DeathStates.Dead : (short)0;
        Array.Clear(world.Fight.Book.ExperienceOwed);
        var dropped = false;
        world.FightSeams.Loot = _ => dropped = true;                            // his treasure falls through this seam (AddMonTreasure_)
        world.Fight.Damage.Hurt(slot, 10_000, 0, -1, 0);
        Assert.Equal(DeathStates.Dead, rumphy.DeathState);
        Assert.Equal(pays, world.Fight.Book.ExperienceOwed.Sum() > 0);
        Assert.Equal(pays, dropped);                                            // the treasure goes with the experience
    }

    [Theory]
    [InlineData(RulePreset.Classic, true)]
    [InlineData(RulePreset.Fixed, false)]
    public void TheJinniTakesADroppedLampInFixed(RulePreset preset, bool stays)
    {
        if (Fixture("lastparty-game00.sav") is not { } fixture)
        {
            return;
        }
        var world = Walk(fixture, preset).World;
        var member = world.Creatures[world.World.Party[0]];
        var lamp = world.ItemObjects.Create(GoldenLamp, member.Position, default, flies: false);
        var npcs = world.Npcs;
        npcs.Npc.Npc = npcs.Active[0];
        npcs.Npc.NpcNumber = world.Creatures[npcs.Active[0]].Species;
        npcs.Dialogue.Member = 0;
        npcs.Dialogue.Cursor.Code = [66, GoldenLamp & 0xFF, GoldenLamp >> 8, 0, 0, 1];          // TAKEPARTYITEM 442, 0; END
        npcs.Dialogue.Cursor.Pc = 0;
        npcs.Machine.Run();
        Assert.Equal(stays, world.World.TerrainObjects.ContainsKey(lamp.Slot));
    }

    /// <summary>Level 6's socket takes the Evil Eye and gives it back when switched off: the original gives a new Eye, Fixed the Eye it took.</summary>
    [Theory]
    [InlineData(RulePreset.Classic, false)]
    [InlineData(RulePreset.Fixed, true)]
    public void TheSocketGivesBackTheEyeItTook(RulePreset preset, bool marked)
    {
        if (Fixture("repro-eye-game00.sav") is not { } fixture)
        {
            return;
        }
        // the party taken to level 6, where the socket is (the save maker's segment change, as the level's own LOADSEGMENT)
        var fixtures = Path.GetFullPath(Path.Combine(WalkGameTests.GameFolder()!, "..", "..", "fixtures"));
        var made = SaveMaking.SaveMaker.Make(SaveMaking.SaveRecipe.Parse("save eye6\nfrom repro-eye-game00\nsegment 6,-1,-1,0,0\n")[0], fixtures, WalkGameTests.GameFolder()!);
        var world = Walk((made.Save, fixture.Files), preset).World;
        var events = world.Events!;
        var w = events.World;
        var n = Enumerable.Range(1, w.Switches.Length - 1).FirstOrDefault(i => w.Switches[i].KeyItem == EvilEye);
        Assert.True(n > 0, $"spoke {w.States.Spoke}: " + string.Join(",", Enumerable.Range(1, w.Switches.Length - 1).Select(i => $"{i}:{w.Switches[i].KeyItem}/{w.Switches[i].Flags}")));
        var sw = w.Switches[n];
        var key = sw.IsEntity == 1 ? SwitchHits.EntityKey | (uint)(sw.ObjectId / 100_000 << 16) | (uint)(sw.ObjectId % 100_000) : unchecked((uint)w.Ids.Tag(sw.ObjectId));
        var m = world.World.Party[0];
        var member = world.Inventory.Members[m]!;
        var slot = world.Inventory.Find(m, EvilEye);
        if (slot < 0)
        {
            slot = Enumerable.Range(1, 55).First(s => member.Items[s].Id == 0);
            world.Inventory.Inventory.Maker.Make(member.Items[slot], EvilEye, MakeMode.Found);
        }
        member.Items[slot].Flags |= Invoked;                                     // the Eye was used
        var on = sw.On;
        events.HitTheSwitch(m, key, slot, 0);
        Assert.NotEqual(on, sw.On);
        Assert.Equal(-1, world.Inventory.Find(m, EvilEye));                       // the socket holds it
        events.HitTheSwitch(m, key, -1, 0);
        var back = world.Inventory.Find(m, EvilEye);
        Assert.True(back >= 0, "the socket gave the Eye back");
        Assert.Equal(marked, (member.Items[back].Flags & Invoked) != 0);
    }

    [Theory]
    [InlineData(RulePreset.Classic)]
    [InlineData(RulePreset.Fixed)]
    public void AQuestItemSoldIsBoughtBackByAnyMember(RulePreset preset)
    {
        if (Open() is not { } town)
        {
            return;
        }
        town.Rules = () => GameRules.Of(preset);
        town.OpenBuilding(GameStage.Armory);
        Quiet(town, Turn(town));
        var building = town.Building!;
        var member = building.Steered;
        member.Gold = 1_000_000;
        var list = new ShopList();
        int Buys(GameRules rules, short kind)
        {
            (list.Ids[0], list.Counts[0]) = (kind, 1);
            var buying = new ShopBuying(new ShopPrices(town.ItemKinds) { GameRules = rules }, town.OpenTrade!.Equipment, town.ItemKinds)
            {
                QuestItems = town.OpenTrade.Buying.QuestItems,
            };
            var button = 0;
            return buying.Buy(list, 0, member, building.Inventory, n => button = n, (n, _) => button = n) ? Bought : button;
        }
        // a quest kind the member may not use (its class, race, sex or alignment)
        var kind = (short)Enumerable.Range(5, town.ItemKinds.Count - 5)
            .First(k => town.OpenTrade!.Buying.QuestItems!.Is(k) && !town.OpenTrade.Equipment.MayUse(member, (short)k) && town.ItemKinds[k].Category != ItemKind.Gold);
        Assert.Equal(NotUsable, Buys(GameRules.Of(preset).With(RuleSwitches.BoundItemsSoldToAll, false), kind));      // the original's refusal
        Assert.Equal(Bought, Buys(GameRules.Of(preset), kind));
    }

    [Theory]
    [InlineData(RulePreset.Classic, 0)]
    [InlineData(RulePreset.Fixed, 4)]
    public void TheResetKeepsTheRolesLevelsInFixed(RulePreset preset, int level)
    {
        if (Open() is not { } town)
        {
            return;
        }
        town.Rules = () => GameRules.Of(preset);
        var slot = town.Party.Members[0].RosterSlot;
        town.Party.Members[0].RoleLevels[1] = 4;
        town.ResetAdventures();
        Assert.Equal(level, town.Roster.Read(slot).RoleLevels[1]);
    }

    [Theory]
    [InlineData(RulePreset.Classic, true)]
    [InlineData(RulePreset.Fixed, false)]
    public void ADropWhileTheArmoryIsOpenBringsNothingBack(RulePreset preset, bool back)
    {
        if (Open() is not { } town)
        {
            return;
        }
        town.Rules = () => GameRules.Of(preset);
        town.OpenBuilding(GameStage.Armory);
        Quiet(town, Turn(town));
        var list = town.Stock.List[town.Town];
        var entry = list.Present().First(e => list.Counts[e] > 1);
        var count = list.Counts[entry];
        list.Counts[entry]--;                                                  // bought in this visit: the list alone knows it
        var dropped = (short)Enumerable.Range(5, town.ItemKinds.Count - 5).First(k => town.ItemKinds[k].Flags == 0 && town.ItemKinds[k].Price > 0);
        town.Dropped(new InventoryItem { Id = dropped });
        Assert.Equal(back ? count : count - 1, list.Counts[entry]);
        Assert.Contains(dropped, list.Ids);
    }
}
