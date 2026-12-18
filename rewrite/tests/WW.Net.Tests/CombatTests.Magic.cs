using WW.Content.Saves;
using WW.Core.Composition;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.SpellAnimation;
using WW.HostApi;
using WW.Runner.Tests;
using WW.Runner.Walk;
using static WW.Net.Tests.Rig;

namespace WW.Net.Tests;

public sealed partial class CombatTests
{
    private const int Deathmatch = 0, Protected = 2, Safe = 3;

    [Fact]
    public void TwoSpellsOnOneCreatureEarnBothPlayersKillCredit()
    {
        if (MagicSession(Safe, SpellEffect.Shock) is not (var rig, var guest, var seat))
        {
            return;
        }
        var host = rig.Game.Seats[0];
        var world = rig.Game.World;
        var leader = host.Front!.Steered;
        var visitor = seat.Front!.Steered;
        var hostRecord = world.Inventory.Members[leader]!;
        var guestRecord = world.Inventory.Members[visitor]!;
        var assists = guestRecord.Assists;
        var kills = hostRecord.FinalBlows;
        var hostXp = hostRecord.Experience;
        var guestXp = guestRecord.Experience;
        Ready(rig, guest, host, SpellEffect.Burn);
        Ready(rig, guest, seat, SpellEffect.Shock);
        var enemy = SpawnEnemy(rig, guest, leader, visitor);
        var body = world.Creatures[enemy];
        body.HitPoints = body.MaxHitPoints = 200;
        body.ExperienceValue = 400;
        Array.Clear(body.Resistances);
        var click = GuestCreatureClick(rig, guest, enemy);
        rig.HostInput = click;
        rig.Turn(guest, click);
        rig.HostInput = Rig.Idle();
        var contributors = (1 << leader) | (1 << visitor);
        for (var i = 0; i < 150 && (body.Damagers & contributors) != contributors; i++)
            Step(rig, guest);
        Assert.Equal(contributors, body.Damagers & contributors);

        // Finish the encounter after both spells have connected. The host gets the final blow.
        world.Fight.Damage.Hurt(enemy, 30000, leader, -1, -1);
        Step(rig, guest);
        Assert.Equal(kills + 1, hostRecord.FinalBlows);
        Assert.Equal(assists + 1, guestRecord.Assists);
        Assert.True(hostRecord.Experience >= hostXp + 200);
        Assert.True(guestRecord.Experience >= guestXp + 200);
    }

    [Fact]
    public void SimultaneousCastsKeepTheirOwnSpellTargetAndManaCost()
    {
        if (MagicSession(Deathmatch, SpellEffect.Shock) is not (var rig, var guest, var seat))
        {
            return;
        }
        var host = rig.Game.Seats[0];
        var world = rig.Game.World;
        var a = host.Front!.Steered;
        var b = seat.Front!.Steered;
        var burn = Ready(rig, guest, host, SpellEffect.Burn);
        var shock = Ready(rig, guest, seat, SpellEffect.Shock);
        // The host resists Shock. Only the guest should take damage from this exchange.
        const int shockResistance = 10;
        world.Creatures[a].Resistances[shockResistance] = 100;
        var hostHealth = world.Creatures[a].HitPoints;
        var guestHealth = world.Creatures[b].HitPoints;
        rig.HostInput = Rig.Idle(320, 200, Click) with { PickedObjectId = b };
        rig.Turn(guest, GuestCreatureClick(rig, guest, a));
        rig.HostInput = Rig.Idle();
        Assert.Equal((b, burn), ((int)world.Motion.ActionQueue[a].Target, (int)world.Motion.ActionQueue[a].Argument));
        Assert.Equal((a, shock), ((int)world.Motion.ActionQueue[b].Target, (int)world.Motion.ActionQueue[b].Argument));
        Step(rig, guest);
        foreach (var (member, row) in new[] { (a, burn), (b, shock) })
        {
            var spell = rig.Game.Start.Spells[row];
            Assert.Equal(100 - spell.ManaCost, world.Inventory.Members[member]!.Mana[spell.School]);
            Assert.Equal(row, world.Controls.KeptSpell[member]);
        }
        var queue = world.Fight.Queue;
        var effects = queue.Effects.Take(queue.EffectCount).ToArray();
        Assert.Contains(effects, e => e.Creature == a && e.Target == b && e.Argument == burn);
        Assert.Contains(effects, e => e.Creature == b && e.Target == a && e.Argument == shock);
        for (var i = 0; i < 100; i++)
            Step(rig, guest);
        Assert.Equal(hostHealth, world.Creatures[a].HitPoints);
        Assert.True(world.Creatures[b].HitPoints < guestHealth);
        foreach (var member in new[] { a, b })
        {
            Assert.Equal(world.Creatures[member].HitPoints, guest.Latest!.Overlay.Members.Single(m => m.Slot == member).HitPoints);
        }
    }

    [Fact]
    public void DepartureStopsFlightsByAndAtThatMemberWithoutDiscardingTheItems()
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var host = rig.Game.Seats[0].Front!.Steered;
        var member = seat.Front!.Steered;
        var world = rig.Game.World;
        var enemy = Monster(world);
        var launcher = world.Deeds.Launcher!;
        var (bow, arrow) = world.Inventory.ArmWithBow(host, 10);
        Assert.True(bow > 0 && arrow > 0);
        var queue = world.Fight.Queue;
        foreach (var (owner, target) in new[] { (host, member), (member, host), (host, enemy) })
        {
            var shot = new MissileEvent { Creature = owner, Target = target, Kind = arrow, Weapon = bow, Ammunition = arrow, Tracking = 1 };
            launcher.Launch(owner, shot, null);
            queue.AddMissile(shot);
        }
        var shots = launcher.Flight.Missiles.Slots.Where(m => m.Active).ToArray();
        Assert.Equal(3, shots.Length);
        var remaining = shots.Single(m => m.Target == enemy);
        remaining.LastHit = (short)member;
        guest.Dispose();
        rig.Host.Poll();
        Assert.True(seat.Away);
        Assert.Equal(enemy, Assert.Single(queue.Missiles.Take(queue.MissileCount)).Target);
        Assert.Same(remaining, Assert.Single(shots, s => s.Active));
        Assert.Equal(CreatureTable.NoTarget, remaining.LastHit);
        foreach (var stopped in shots.Where(s => !s.Active))
        {
            Assert.Contains(world.ItemObjects.Made, item => item.Body == stopped.Body!.Object);
            Assert.Single(world.Items.World.List, number => number == stopped.Body!.Number);
        }
    }

    [Fact]
    public void DepartureClearsOnlySpellsThatReferenceTheReleasedSlot()
    {
        if (Join() is not (var rig, var guest, var seat))
        {
            return;
        }
        var host = rig.Game.Seats[0].Front!.Steered;
        var member = seat.Front!.Steered;
        var world = rig.Game.World;
        var enemy = Monster(world);
        var row = SpellRow(rig, SpellEffect.Shock);
        var effects = world.Effects;
        var from = world.Creatures[host].Position;
        var to = world.Creatures[member].Position;
        const int Sparkball = 13;
        int Make(int owner, int target) => effects.Making.Make(Sparkball, from, to, owner, target, row, 0);
        var outgoing = Make(member, host);
        var incoming = Make(host, member);
        var other = Make(host, enemy);
        var scene = effects.Making.Make(Sparkball, from, to, host, member, row, AttackQueue.EffectAtSceneObject);
        // An explosion ring can reuse a storm record without overwriting its old caster.
        var ring = effects.Table.Storms.First(s => s.InUse == 0);
        ring.Owner = member;
        effects.StormMaking.NewRing(71, from, 100, 1);
        Assert.NotEqual(0, ring.InUse);
        Assert.NotNull(effects.Table[outgoing]);
        Assert.NotNull(effects.Table[incoming]);
        var accumulation = effects.Accumulation;
        accumulation.Find(host, member, row);
        accumulation.Find(host, enemy, row);
        accumulation.Find(member, host, row);
        var trails = effects.Trails.All;
        (trails[0].InUse, trails[0].Owner, trails[0].Victim) = (true, member, enemy);
        (trails[1].InUse, trails[1].Owner, trails[1].Victim) = (true, enemy, member);
        (trails[2].InUse, trails[2].Owner, trails[2].Victim) = (true, host, enemy);
        var queue = world.Fight.Queue;
        queue.AddEffect(host, 1, member, Sparkball, row, -1, AttackQueue.EffectAtSceneObject);
        queue.AddDeed(host, 1, member, AttackQueue.DeedSmash, 0);
        queue.AddDeed(host, 1, member, AttackQueue.DeedBlow, 0);
        queue.AddDeed(enemy, 1, member, AttackQueue.DeedSpell, row);
        queue.AddDeed(member, 1, enemy, AttackQueue.DeedSpell, row);
        guest.Dispose();
        rig.Host.Poll();
        Assert.True(seat.Away);
        Assert.Null(effects.Table[outgoing]);
        Assert.Null(effects.Table[incoming]);
        Assert.NotNull(effects.Table[other]);
        Assert.NotNull(effects.Table[scene]);
        Assert.NotEqual(0, ring.InUse);
        Assert.False(trails[0].InUse);
        Assert.False(trails[1].InUse);
        Assert.True(trails[2].InUse);
        var kept = Assert.Single(accumulation.Records.Take(accumulation.Count));
        Assert.Equal((host, enemy), (kept.Owner, kept.Target));
        Assert.Equal(AttackQueue.EffectAtSceneObject, Assert.Single(queue.Effects.Take(queue.EffectCount)).Flags);
        Assert.Equal(AttackQueue.DeedSmash, Assert.Single(queue.Deeds.Take(queue.DeedCount)).Kind);
    }

    [Fact]
    public void BurnCanReachAStandingGuest()
    {
        if (MagicSession(Deathmatch, SpellEffect.Shock) is not (var rig, var guest, var seat))
        {
            return;
        }
        var host = rig.Game.Seats[0];
        var world = rig.Game.World;
        var target = seat.Front!.Steered;
        var row = Ready(rig, guest, host, SpellEffect.Burn);
        var hp = world.Creatures[target].HitPoints;
        TurnAs(rig, guest, host, Rig.Idle(320, 200, Click) with { PickedObjectId = target });
        CheckManaCost(rig, guest, host, row);
        for (var i = 0; i < 200 && world.Creatures[target].HitPoints == hp; i++)
            Step(rig, guest);
        Assert.True(world.Creatures[target].HitPoints < hp);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LeavingDuringTheCastingAnimationCancelsEffectsInBothDirections(bool guestCasts)
    {
        if (MagicSession(Deathmatch, SpellEffect.Shock) is not (var rig, var guest, var seat))
        {
            return;
        }
        var host = rig.Game.Seats[0];
        var player = guestCasts ? seat : host;
        var target = (guestCasts ? host : seat).Front!.Steered;
        var caster = player.Front!.Steered;
        var world = rig.Game.World;
        var row = Ready(rig, guest, player, SpellEffect.Shock);
        TurnAs(rig, guest, player, Rig.Idle(320, 200, Click) with { PickedObjectId = target });
        CheckManaCost(rig, guest, player, row);
        var queue = world.Fight.Queue;
        Assert.Contains(queue.Effects.Take(queue.EffectCount), e => e.Creature == caster && e.Target == target);
        guest.Dispose();
        rig.Host.Poll();
        Assert.True(seat.Away);
        Assert.DoesNotContain(queue.Effects.Take(queue.EffectCount), e => e.Creature == caster && e.Target == target);
        var survivor = world.Creatures[host.Front!.Steered];
        var hp = survivor.HitPoints;
        for (var i = 0; i < 100; i++)
            rig.HostTurn();
        Assert.Equal(hp, survivor.HitPoints);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FirestormCannotFollowADepartedCasterOrTarget(bool guestCasts)
    {
        var network = new MemoryNetwork();
        if (Join(network.Listen, network.Connect, [SpellEffect.Firestorm], Deathmatch) is not (var rig, var guest, var seat))
        {
            return;
        }
        var host = rig.Game.Seats[0];
        var player = guestCasts ? seat : host;
        var released = seat.Front!.Steered;
        var target = (guestCasts ? host : seat).Front!.Steered;
        var caster = player.Front!.Steered;
        var world = rig.Game.World;
        var row = Ready(rig, guest, player, SpellEffect.Firestorm);
        TurnAs(rig, guest, player, Rig.Idle(320, 200, Click) with { PickedObjectId = target });
        CheckManaCost(rig, guest, player, row);
        var table = world.Effects.Table;
        bool Active(StormRecord storm) => storm.InUse != 0 && storm.Owner == caster && storm.Target == target;
        for (var i = 0; i < 200 && !table.Storms.Any(Active); i++)
            Step(rig, guest);
        Assert.Contains(table.Storms, Active);
        if (guestCasts)
        {
            var rosters = new List<byte[]>();
            guest.RosterReturned = rosters.Add;
            guest.RequestLeave();
            rig.HostTurn();
            guest.Poll();
            Assert.True(guest.FinalRosterReceived);
            Assert.True(RosterFile.IsComplete(Assert.Single(rosters)));
        }
        else
        {
            guest.Dispose();
            rig.Host.Poll();
        }
        Assert.True(seat.Away);
        Assert.DoesNotContain(table.Storms, Active);
        Assert.Equal(table.Storms.Count(s => s.InUse != 0), table.StormCount);

        using var next = new NetGuest(network.Connect(), rig.Hello("Cy", "cy"));
        var replacement = rig.WelcomeInWorld(next);
        Assert.Equal(released, replacement.Front!.Steered);
        var hp = world.Creatures[released].HitPoints;
        for (var i = 0; i < 30; i++)
            Step(rig, next);
        Assert.Equal(hp, world.Creatures[released].HitPoints);
        Assert.Equal(PartyControls.NoData, world.Controls.KeptSpell[released]);
    }

    [Fact]
    public void ADeadCasterCannotReleaseAnUnfinishedSpell()
    {
        if (MagicSession(Deathmatch, SpellEffect.Shock) is not (var rig, var guest, var seat))
        {
            return;
        }
        var host = rig.Game.Seats[0].Front!.Steered;
        var caster = seat.Front!.Steered;
        var world = rig.Game.World;
        var row = Ready(rig, guest, seat, SpellEffect.Shock);
        TurnAs(rig, guest, seat, GuestCreatureClick(rig, guest, host));
        CheckManaCost(rig, guest, seat, row);
        var hp = world.Creatures[host].HitPoints;
        world.Fight.Damage.Hurt(caster, 30000, -1, -1, -1);
        for (var i = 0; i < 100; i++)
            Step(rig, guest);
        Assert.Equal(hp, world.Creatures[host].HitPoints);
        Assert.True(world.Creatures[caster].DeathState > 0);
    }

    [Fact]
    public void BlessingReachesBothPlayersAndExpiresOnTheSharedClock()
    {
        if (MagicSession(Safe, SpellEffect.Blessing) is not (var rig, var guest, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var host = rig.Game.Seats[0].Front!.Steered;
        var caster = seat.Front!.Steered;
        var row = Ready(rig, guest, seat, SpellEffect.Blessing);
        TurnAs(rig, guest, seat, GuestCreatureClick(rig, guest, host));
        CheckManaCost(rig, guest, seat, row);
        const int Might = 1;
        var enchantments = world.Deeds.Enchantments;
        for (var i = 0; i < 200 && enchantments.Find(host, Might) < 0; i++)
            Step(rig, guest);
        foreach (var member in new[] { host, caster })
        {
            var index = enchantments.Find(member, Might);
            Assert.True(index >= 0);
            Assert.True(world.Creatures[member].EnchantTime[index] > 0);
            world.Creatures[member].EnchantTime[index] = 1;
        }
        Step(rig, guest);
        Assert.Equal(-1, enchantments.Find(host, Might));
        Assert.Equal(-1, enchantments.Find(caster, Might));
    }

    [Theory]
    [InlineData(Deathmatch, false, true)]
    [InlineData(WalkWorld.PcGuard, false, false)]
    [InlineData(WalkWorld.PcGuard, true, true)]
    [InlineData(Protected, true, false)]
    [InlineData(Safe, true, false)]
    // The original portrait shortcut only accepts helpful spells, even in Deathmatch.
    [InlineData(Deathmatch, true, false, true)]
    [InlineData(WalkWorld.PcGuard, true, false, true)]
    [InlineData(Protected, true, false, true)]
    [InlineData(Safe, true, false, true)]
    public void ShockUsesTheCastersOwnOverride(int safeguard, bool control, bool allowed, bool byPortrait = false)
    {
        if (MagicSession(safeguard, SpellEffect.Shock) is not (var rig, var guest, var seat))
        {
            return;
        }
        var host = rig.Game.Seats[0].Front!.Steered;
        var caster = seat.Front!.Steered;
        var world = rig.Game.World;
        var row = Ready(rig, guest, seat, SpellEffect.Shock);
        var spell = rig.Game.Start.Spells[row];
        var hp = world.Creatures[host].HitPoints;
        var click = byPortrait ? InterfaceClicks.Portrait(0, WalkScript.FrameMs, world.World.Party.IndexOf(host)) : GuestCreatureClick(rig, guest, host);
        rig.HostInput = Rig.Idle() with { SafeModeOverride = !control };
        rig.Turn(guest, click with { SafeModeOverride = control });
        rig.HostInput = Rig.Idle();
        Assert.Equal(allowed, world.Motion.ActionQueue[caster].Action == SpellOrder.DeedSpell);
        if (allowed)
            CheckManaCost(rig, guest, seat, row);
        for (var i = 0; i < 100 && world.Creatures[host].HitPoints == hp; i++)
            Step(rig, guest);
        Assert.Equal(allowed, world.Creatures[host].HitPoints < hp);
        Assert.Equal(world.Creatures[host].HitPoints, guest.Latest!.Overlay.Members.Single(m => m.Slot == host).HitPoints);
        if (!allowed)
            Assert.Equal(100, world.Inventory.Members[caster]!.Mana[spell.School]);
    }

    [Theory]
    [InlineData(Safe)]
    [InlineData(Protected)]
    [InlineData(WalkWorld.PcGuard)]
    [InlineData(Deathmatch)]
    public void FireBombHurtsBystandersExceptInSafeMode(int safeguard)
    {
        if (MagicSession(safeguard, SpellEffect.FireBomb) is not (var rig, var guest, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var host = rig.Game.Seats[0].Front!.Steered;
        var caster = seat.Front!.Steered;
        var row = Ready(rig, guest, seat, SpellEffect.FireBomb);
        var enemy = SpawnEnemy(rig, guest, host, caster);
        var victim = world.Creatures[enemy];
        var hp = victim.HitPoints;
        var bystander = world.Creatures[host];
        var health = bystander.HitPoints;
        TurnAs(rig, guest, seat, GuestCreatureClick(rig, guest, enemy));
        CheckManaCost(rig, guest, seat, row);
        for (var i = 0; i < 200 && victim.HitPoints == hp; i++)
            Step(rig, guest);
        Assert.True(victim.HitPoints < hp);
        Assert.Equal(safeguard != Safe, bystander.HitPoints < health);
        Assert.Equal(bystander.HitPoints, guest.Latest!.Overlay.Members.Single(m => m.Slot == host).HitPoints);
    }

    [Fact]
    public void ArmorplateProtectsTheOtherPlayerEvenInSafeMode()
    {
        if (MagicSession(Safe, SpellEffect.Armorplate) is not (var rig, var guest, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var host = rig.Game.Seats[0].Front!.Steered;
        var caster = seat.Front!.Steered;
        var row = Ready(rig, guest, seat, SpellEffect.Armorplate);
        var portrait = InterfaceClicks.Portrait(0, WalkScript.FrameMs, world.World.Party.IndexOf(host));
        TurnAs(rig, guest, seat, portrait with { SafeModeOverride = true });
        CheckManaCost(rig, guest, seat, row);
        const int Armor = 8;
        var enchantments = world.Deeds.Enchantments;
        for (var i = 0; i < 200 && enchantments.Find(host, Armor) < 0; i++)
            Step(rig, guest);
        var index = enchantments.Find(host, Armor);
        Assert.True(index >= 0);
        Assert.Equal(-1, enchantments.Find(caster, Armor));
        Assert.True(world.Creatures[host].EnchantTime[index] > 0);
    }

    private static int SpawnEnemy(Rig rig, NetGuest guest, int near, int target)
    {
        var world = rig.Game.World;
        var place = world.Creatures[near].Position;
        var enemy = world.MakeCreature(-1, world.Creatures[Monster(world)].Kind, place with { X = place.X + 1000 }, default, target, flags: 0);
        Assert.True(enemy >= CreatureTable.PartySlots);
        Step(rig, guest);
        return enemy;
    }

    private (Rig, NetGuest, WalkSeat)? MagicSession(int safeguard, SpellEffect spell)
    {
        var network = new MemoryNetwork();
        var session = Join(network.Listen, network.Connect, [spell], safeguard);
        if (session is (var rig, _, _))
            Assert.Equal(safeguard, rig.Game.World.SafeMode);
        return session;
    }

    private static int Ready(Rig rig, NetGuest guest, WalkSeat seat, SpellEffect spell)
    {
        var row = OpenSpellPage(rig, guest, seat, spell, out var page);
        ChooseSpell(rig, guest, seat, page, row, hover: false);
        return row;
    }
}
