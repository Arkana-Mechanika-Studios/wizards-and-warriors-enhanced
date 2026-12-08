using WW.TestSupport;
using WW.Content.Saves;
using WW.Core;
using WW.Core.Items;
using WW.Core.Composition;
using WW.Core.Screens;
using WW.Core.Sound;
using WW.Core.World;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The walk on the user's save:
/// - an arrow: the steered member, armed with a bow (a labelled stand-in for the inventory screen), shoots the Giant Tree Spider from 3,000 units; the missile flies
///   through the C#, lands, its arrow is spent from the quiver and lies in the world;
/// - the spider killed by the arrows drops its loot (the save's +0x130 words), which the member is ordered to take and picks up (OpGetItem_'s path);
/// - a chest: a click examines it (ExamineTrap_), its trap is decided, the disarming key sets it off or disarms it until the box opens, and its treasure falls into the
///   world bound to it (SetChestTreasure_); a treasure item is then picked up.
/// Every check reads the C# state; no game text is written here.
/// </summary>
// new: replaces nothing in the original; the walk's check of the missiles, the boxes and the world's items
public sealed class WalkMissilesLootAndChestsTests
{
    private const int FrameMs = 33, Spider = 62, Chest = 2765, Arrows = 60, ClickEvery = 30;
    private const float SpiderX = 91970f, SpiderZ = 35391f, TowardsTheSpider = 512f, BowRange = 3000f, NearBowRange = 1500f, ChestStandOff = 700f;
    private const uint CreatureTag = 0x20000000;

    private static WalkStart? Load()
    {
        var game = WalkGameTests.GameFolder();
        var save = string.IsNullOrEmpty(game) ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (string.IsNullOrEmpty(game) || save is null || !File.Exists(save))
        {
            if (Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1")
            {
                Assert.Fail("NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            }
            return null;
        }
        return LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(save)), new FolderGameFiles(game!)).WithoutSavedReadyModes();
    }

    // a frame of the test's input; with keep, the player keeps the steering on that member through a fight (InterfaceClicks.Keeping)
    private static void Frame(WalkGame game, ref uint n, WalkButtons buttons = WalkButtons.None, int pick = -1, int keep = -1) =>
        game.Frame(InterfaceClicks.Keeping(game, keep, new FrameInput(n++, FrameMs, (ushort)buttons, 0, 0, pick)));

    private static int PickOf(WalkGame game, uint tag) => Enumerable.Range(0, 40000).First(p => game.Scene.TagOf(p) == tag);

    // the steered member shoots at the spider every 30 frames until the condition holds (at most the frames given); the spider's pick is looked up at each click:
    // the picture's numbers move when a creature leaves play
    private static void ShootUntil(WalkGame game, ref uint n, int steered, Func<bool> done, int most, Action? each = null)
    {
        for (var i = 0; i < most && !done(); i++)
        {
            var click = i % ClickEvery == 0;
            Frame(game, ref n, click ? WalkButtons.Use : WalkButtons.None, click ? PickOf(game, CreatureTag | Spider) : -1, steered);
            each?.Invoke();
        }
    }

    // the steered member, once idle (a click while it acts is not taken), is ordered to take the item object in a slot and walks to it; frames until it is gone
    // (at most the frames given)
    private static void Take(WalkGame game, ref uint n, int steered, int slot, int most)
    {
        var member = game.World.Creatures[steered];
        for (var i = 0; i < most && (member.Action > 1 || game.World.Steered != steered); i++)
        {
            Frame(game, ref n, keep: steered);
        }
        Frame(game, ref n, WalkButtons.Use, PickOf(game, ObjectRef.Item(slot).Value));
        for (var i = 0; i < most && game.World.ItemObjects.Exists(slot); i++)
        {
            Frame(game, ref n);
        }
    }

    /// <summary>
    /// A shot: armed with a bow and 60 arrows, in the fight mode, the member's clicks on the spider launch missiles (MissileLauncher) that fly frame by frame toward it
    /// and land (BlowLanding.LandMissile): its hit points fall, each launch spends one arrow from the quiver (ChargeRules), and the ended arrows lie in the world on the
    /// world item list (Missile_Attach_'s drop: no model has attach points in the walk).
    /// </summary>
    [Fact]
    public void AnArrowFliesLandsAndIsSpent()
    {
        if (Load() is not { } start)
        {
            return;
        }
        var game = new WalkGame(LevelLoader.Placed(start, [SpiderX, 2200f, SpiderZ + BowRange, TowardsTheSpider]));
        var steered = start.Game.Steered;
        var (bow, arrow) = game.World.Inventory.ArmWithBow(steered, Arrows);
        Assert.True(bow > 0 && arrow > 0);
        var member = game.World.Inventory.Members[steered]!;
        var quiver = member.Ready[Equipment.ReadyAmmunition];
        Assert.Equal(arrow, member.Items[quiver].Id);
        var spider = game.World.Creatures[Spider];
        var hitPoints = spider.HitPoints;
        uint n = 0;
        game.Frame(InterfaceClicks.Ball(n++, FrameMs, InterfaceClicks.Fight));
        var flight = game.World.Deeds.Launcher!.Flight;
        var launches = 0;
        var closer = false;
        var wasFlying = new HashSet<object>();
        var lastDistance = new Dictionary<object, float>();
        ShootUntil(game, ref n, steered, () => launches >= 3 && closer && spider.HitPoints < hitPoints, 3000, () =>
        {
            foreach (var m in flight.Missiles.Slots.Where(s => s.Active && s.Body is not null))
            {
                var o = m.Body!.Object;
                var d = Distance(o.Position, spider.Position);
                if (wasFlying.Add(o))
                {
                    launches++;
                }
                else if (d < lastDistance[o])
                {
                    closer = true;
                }
                lastDistance[o] = d;
            }
        });
        Assert.True(launches >= 3, $"{launches} missiles launched");
        Assert.True(closer, "no missile came closer to the spider from one frame to the next");
        Assert.True(spider.HitPoints < hitPoints, "no arrow hurt the spider");
        Assert.True(member.Items[quiver].Charges <= Arrows - launches, $"{member.Items[quiver].Charges} arrows left after {launches} launches");
        // the missile is drawn: a frame with one in flight has an item object of the arrow's model at the missile's place
        var arrowModel = start.ItemModels[start.Game.ItemKinds[arrow].Model];
        var drawn = false;
        var pick = PickOf(game, CreatureTag | Spider);
        for (var i = 0; i < 600 && !drawn; i++)
        {
            var click = i % ClickEvery == 0;
            var scene = game.Frame(new FrameInput(n++, FrameMs, (ushort)(click ? WalkButtons.Use : WalkButtons.None), 0, 0, click ? pick : -1)).Scene;
            foreach (var m in flight.Missiles.Slots.Where(s => s.Active && s.Body is not null))
            {
                var at = m.Body!.Object.Position;
                foreach (var o in scene.ObjectSpan)
                {
                    drawn |= o.Kind == SceneObjectKind.Item && game.ModelNames[o.ModelId] == arrowModel && o.Position.X == at.X && o.Position.Y == at.Y && o.Position.Z == at.Z;
                }
            }
        }
        Assert.True(drawn, "a missile in flight is drawn with its arrow's model");
        MadeItem[] Lying() => [.. game.World.ItemObjects.Made.Where(m => m.Kind == arrow && !flight.Missiles.Slots.Any(s => s.Active && s.Body?.Object == m.Body))];
        // which arrows miss and lie depends on the game's random, which the NPCs' stock rolls at the start (LoadNPC_) draw from first: shoot on until one lies
        for (var i = 0; i < 3000 && Lying().Length == 0 && spider.DeathState == 0; i++)
        {
            var click = i % ClickEvery == 0;
            game.Frame(new FrameInput(n++, FrameMs, (ushort)(click ? WalkButtons.Use : WalkButtons.None), 0, 0, click ? pick : -1));
        }
        var lying = Lying();
        Assert.NotEmpty(lying);
        Assert.All(lying, m => Assert.Contains(m.Slot, game.World.Items.World.List));
        Assert.Contains(game.World.Messages!.Sent, line => line.Contains(start.Game.Texts!.MemberNames[steered]!, StringComparison.Ordinal));
    }

    /// <summary>
    /// A dead creature's loot: the spider carries kind 118 (the save's +0x130 words). Shot dead, its loot falls where it stood as an item object on the world item list
    /// (AddMonTreasure_); a click on it orders the member to take it, the member walks there and picks it up (OpGetItem_ through ProcMsgREQITEM_): the object is gone
    /// and the member's pack holds the kind. Shot from 1,500 units: where the loot falls depends on the game's random, and from 3,000
    /// the member stands below the spider's slope, where some drops lie out of its walk's reach.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void ADeadCreaturesLootFallsAndIsPickedUp()
    {
        if (Load() is not { } start)
        {
            return;
        }
        var game = new WalkGame(LevelLoader.Placed(start, [SpiderX, 2200f, SpiderZ + NearBowRange, TowardsTheSpider]));
        var steered = start.Game.Steered;
        var spider = game.World.Creatures[Spider];
        var loot = spider.Loot[0];
        Assert.True(loot > 0, "the save's spider carries loot");
        game.World.Inventory.ArmWithBow(steered, Arrows);
        uint n = 0;
        game.Frame(InterfaceClicks.Ball(n++, FrameMs, InterfaceClicks.Fight));
        // when the spider dies depends on the game's random; with the level's far fauna taken out of play (their turns no longer draw) it
        // takes longer than 6,000 frames
        ShootUntil(game, ref n, steered, () => spider.DeathState != 0, 30000);
        Assert.NotEqual(0, spider.DeathState);
        // the steering may have passed on in the fight: the player takes the member back
        for (var i = 0; i < 300 && game.World.Steered != steered; i++)
        {
            Frame(game, ref n, keep: steered);
        }
        // out of the fight by the guard's mode ball (the fight key's second press turned the stand-in's mode to none)
        game.Frame(InterfaceClicks.Ball(n++, FrameMs, InterfaceClicks.Guard));
        var dropped = game.World.ItemObjects.Made.Single(m => m.Kind == loot);
        Assert.Contains(dropped.Slot, game.World.Items.World.List);
        Assert.Equal(0, spider.Loot[0]);
        Assert.True(Distance(dropped.Body.Position, spider.Position) <= 512f + 1f, "the loot fell within the drop radius");
        Assert.Equal(-1, game.World.Inventory.Find(steered, loot));
        Take(game, ref n, steered, dropped.Slot, 3000);
        Assert.False(game.World.ItemObjects.Exists(dropped.Slot));
        Assert.True(game.World.Inventory.Find(steered, loot) >= 0, "the member's pack holds the loot");
        Assert.Contains(game.World.Items.Lines, l => l.What == nameof(Receipt.PickedUp) && l.Kind == loot);
    }

    /// <summary>
    /// A chest: set down 700 units from chest 2765 (trap of kinds 2, level 1, treasure record 92), a click examines it: the trap is decided and the member stands in the
    /// inspect mode with its kind and level, and the trap screen opens: its bash button sets the trap off, and opens the box when every live device was hit; the box
    /// is examined and bashed again until it opens. Then the trap is open, and the treasure lies in the world above the box, each item bound to it (the extension of kind 0); a treasure item is picked up.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void AChestIsExaminedItsTrapIsDealtWithAndItsTreasureIsTaken()
    {
        if (Load() is not { } start)
        {
            return;
        }
        var probe = new WalkGame(start);
        var chest = probe.World.World.TerrainObjects[Chest].Position;
        var game = new WalkGame(LevelLoader.Placed(start, [chest.X, chest.Y + 100f, chest.Z + ChestStandOff, TowardsTheSpider]));
        var steered = start.Game.Steered;
        var tag = ObjectRef.Prop(Chest).Word;
        var trap = game.World.Items.TrapOn(tag, game.World.Events!.World.Ids)!;
        Assert.Equal(Trap.Undecided, trap.State);
        var controls = game.World.Controls;
        var pick = PickOf(game, (uint)tag);
        uint n = 0;
        Frame(game, ref n);
        Frame(game, ref n, WalkButtons.Use, pick);
        Assert.NotEqual(Trap.Undecided, trap.State);
        if (trap.State == Trap.Decided)
        {
            Assert.Equal(PartyControls.InspectMode, controls.Modes[steered]);
            Assert.Equal(trap.Kind, controls.InspectTrap[steered]);
            Assert.Equal(trap.Level, controls.InspectLevel[steered]);
            Assert.Equal(tag, controls.InspectTag[steered]);
        }
        for (var tries = 0; trap.State != Trap.Open; tries++)
        {
            // the trap's spell now flies and lands, so each bash goes with the member hurt; the member is kept whole, and the bashes are many (the devices are hit by chance)
            Assert.True(tries < 400, "the box never opened");
            game.World.Creatures[steered].HitPoints = game.World.Creatures[steered].MaxHitPoints;
            game.World.Creatures[steered].Afflictions.Clear();
            if (controls.Modes[steered] != PartyControls.InspectMode)
            {
                Frame(game, ref n, WalkButtons.Use, pick);       // examined again (an examination may set the trap off at once)
                Frame(game, ref n);
                continue;
            }
            var before = trap.SetOffs;
            var screen = game.Interface.Screen.Trap!;
            Assert.True(screen.Open, "the inspect mode opens the trap screen");
            game.Frame(InterfaceClicks.Click(new FrameInput(n++, FrameMs, 0, 0, 0, -1), ClassicInterface.TrapButton(TrapRequest.BashButton)));
            for (var frames = 0; screen.Open; frames++)
            {
                Assert.True(frames < 100, "the bash ends after its 1,200 ms");
                Frame(game, ref n);
            }
            Assert.Equal(before + 1, trap.SetOffs);                   // a bash always sets the trap off; hitting every live device opens the box
            Frame(game, ref n);
        }
        Assert.Equal(0, trap.Kinds);
        var bound = game.World.Items.Extensions.Where(e => e.Box == Chest && e.Kind == 0).Select(e => e.Other).ToArray();
        Assert.NotEmpty(bound);
        foreach (var slot in bound)
        {
            var body = game.World.ItemObjects.Body(slot)!;
            Assert.True(body.Position.Y > chest.Y, "the treasure falls out of the box from above it");
            Assert.True(Distance(body.Position, chest) < 96f + 1f, "within the chest's radius");
        }
        var taken = game.World.ItemObjects.Made.First(m => bound.Contains(m.Slot));
        var gold = game.World.Inventory.Members[steered]!.Items[0].Charges;
        Take(game, ref n, steered, taken.Slot, 3000);
        Assert.False(game.World.ItemObjects.Exists(taken.Slot));
        Assert.DoesNotContain(game.World.Items.Extensions, e => e.Other == taken.Slot);
        Assert.True(game.World.Inventory.Find(steered, taken.Kind) >= 0 || game.World.Inventory.Members[steered]!.Items[0].Charges > gold, "the member holds the item (or its gold)");
    }

    [Fact]
    public void OpeningAChestQueuesAndAttenuatesItsFollowedVoice()
    {
        if (Load() is not { } start)
            return;
        var world = new WalkGame(start).World;
        var chest = world.World.TerrainObjects[Chest];
        var listener = chest.Position with { Y = chest.Position.Y + chest.ModelLift, Z = chest.Position.Z - 1024f - 12288f };
        world.Sounds.Listen(listener, Mat3.Identity, 0);
        world.SoundCues.Take();
        world.Items.OpenSound(Chest);
        var played = Assert.Single(world.SoundCues.Take());
        Assert.Equal((CueAction.Play, 559, -5000, 0), (played.Action, played.Sound, played.Volume, played.Pan));
        Assert.True(played.Voice > 0);
        Assert.Equal(1, world.Sounds.Stage.FollowedCount);
        chest.Position = chest.Position with { Z = chest.Position.Z + 12288f };
        world.Sounds.Listen(listener, Mat3.Identity, 1);
        var level = Assert.Single(world.SoundCues.Take());
        Assert.Equal((CueAction.Level, played.Voice, -10000), (level.Action, level.Voice, level.Volume));
    }

    /// <summary>The same scripted scene twice gives the same frames: the chest's run, hashed frame by frame, with the arrows and items in the hash.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheItemsInTheWorldAreDeterministic()
    {
        if (Load() is not { } start)
        {
            return;
        }
        ulong[] Run()
        {
            var game = new WalkGame(LevelLoader.Placed(start, [SpiderX, 2200f, SpiderZ + BowRange, TowardsTheSpider]));
            game.World.Inventory.ArmWithBow(start.Game.Steered, Arrows);
            var pick = PickOf(game, CreatureTag | Spider);
            var hashes = new ulong[600];
            for (uint n = 0; n < hashes.Length; n++)
            {
                var buttons = n % ClickEvery == 5 ? WalkButtons.Use : WalkButtons.None;
                hashes[n] = game.Frame(n == 1 ? InterfaceClicks.Ball(n, FrameMs, InterfaceClicks.Fight) : new FrameInput(n, FrameMs, (ushort)buttons, 0, 0, buttons == WalkButtons.Use ? pick : -1)).StateHash;
            }
            Assert.NotEmpty(game.World.ItemObjects.Made);
            return hashes;
        }
        Assert.Equal(Run(), Run());
    }

    private static float Distance(Vec3 a, Vec3 b) => MathF.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Z - b.Z) * (a.Z - b.Z)));
}
