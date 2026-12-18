using WW.Content.Saves;
using WW.Core.Characters;
using WW.Core.Composition;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Frame;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Tests;
using WW.Runner.Walk;
using static WW.Net.Tests.Rig;

namespace WW.Net.Tests;

public sealed partial class CombatTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheSpellbookCannotStopTheRescueClock(bool host)
    {
        if (Join(SpellEffect.Rebirth) is not (var rig, var guest, var seat))
        {
            return;
        }
        var player = host ? rig.Game.Seats[0] : seat;
        var caster = player.Front!.Steered;
        var world = rig.Game.World;
        var row = OpenSpellPage(rig, guest, player, SpellEffect.Rebirth, out var page);
        var click = FieldClick(page, SheetCommand.BookElement, row);
        TurnAs(rig, guest, player, click with { Pointer = PointerButtons.None });
        world.Fight.Damage.Hurt(caster, 30000, -1, -1, -1);
        TurnAs(rig, guest, player, click);
        Assert.Equal(PartyControls.NoData, world.Controls.KeptSpell[caster]);
        Assert.Equal(PartyWipe.StartMs - (int)click.ElapsedMilliseconds, player.Front.Wipe.GraveTime);
        Assert.Equal(ScreenKind.None, TurnAs(rig, guest, player, Rig.Idle()).Kind);
    }

    [Fact]
    public void TheGuestCanHealTheHostThroughTheInventoryTabAndKeepTheSpellOnLeave()
    {
        if (Join(SpellEffect.Heal) is not (var rig, var guest, var seat))
        {
            return;
        }
        var world = rig.Game.World;
        var caster = world.Inventory.Members[seat.Front!.Steered]!;
        var target = rig.Game.Seats[0].Front!.Steered;
        var patient = world.Creatures[target];
        var row = OpenSpellPage(rig, guest, seat, SpellEffect.Heal, out var page, fromInventory: true);
        ChooseSpell(rig, guest, seat, page, row, hover: true);
        var spell = rig.Game.Start.Spells[row];
        world.Fight.Damage.Hurt(target, patient.HitPoints / 2, -1, -1, -1);
        var injured = patient.HitPoints;
        Assert.InRange(injured, 1, patient.MaxHitPoints - 1);
        var portrait = InterfaceClicks.Portrait(0, WalkScript.FrameMs, world.World.Party.IndexOf(target));
        TurnAs(rig, guest, seat, portrait with { SafeModeOverride = true });
        CheckManaCost(rig, guest, seat, row);
        for (var i = 0; i < 250 && patient.HitPoints == injured; i++)
            Step(rig, guest);
        Assert.True(patient.HitPoints > injured);
        Assert.Equal(patient.HitPoints, guest.Latest!.Overlay.Members.Single(m => m.Slot == target).HitPoints);

        byte[]? roster = null;
        guest.RosterReturned = bytes => roster = bytes;
        guest.RequestLeave();
        rig.HostTurn();
        guest.Poll();
        var saved = new RosterFile(roster!).Read(caster.RosterSlot);
        Assert.True(world.Npcs.Seams.HasSpell(saved, spell.Id));
        Assert.Equal(caster.MaxMana[spell.School], saved.MaxMana[spell.School]);
    }

    [Fact]
    public void TheSpellbookCannotSpendAnotherPlayersMana()
    {
        if (Join(SpellEffect.Rebirth) is not (var rig, var guest, var seat))
        {
            return;
        }
        var host = rig.Game.Seats[0];
        var world = rig.Game.World;
        var target = host.Front!.Steered;
        var fallen = world.Inventory.Members[target]!;
        var caster = world.Inventory.Members[seat.Front!.Steered]!;
        var spell = rig.Game.Start.Spells[SpellRow(rig, SpellEffect.Rebirth)];
        DieAndWaitForWarning(rig, guest, host);
        fallen.Mana[spell.School] = fallen.MaxMana[spell.School] = 100;
        caster.Mana[spell.School] = 0;
        var row = OpenSpellPage(rig, guest, seat, SpellEffect.Rebirth, out var page);
        ChooseSpell(rig, guest, seat, page, row, hover: false);
        TurnAs(rig, guest, seat, GuestCreatureClick(rig, guest, target));
        for (var i = 0; i < 80; i++)
            Step(rig, guest);
        Assert.InRange(caster.Mana[spell.School], 0, spell.ManaCost - 1);
        Assert.Equal(100, fallen.Mana[spell.School]);
        Assert.Equal(3, world.Creatures[target].DeathState);
        Assert.True(host.Front.Wipe.Over);
        Assert.Equal(ScreenKind.Request, host.LastFrame.Screen.Kind);
    }

    [Fact]
    public void TheGuestCanTryRebirthAfterResurrectFails()
    {
        if (Join(SpellEffect.Resurrect, SpellEffect.Rebirth) is not (var rig, var guest, var seat))
        {
            return;
        }
        var host = rig.Game.Seats[0];
        var target = host.Front!.Steered;
        var world = rig.Game.World;
        var body = world.Creatures[target];
        var caster = world.Inventory.Members[seat.Front!.Steered]!;
        var school = rig.Game.Start.Spells[SpellRow(rig, SpellEffect.Rebirth)].School;
        caster.Mana[school] = caster.MaxMana[school] = 200;
        DieAndWaitForWarning(rig, guest, host);

        // A roll below one always gives zero. The first attempt must fail and deepen the death.
        var fortitude = body.OtherAbilities[2];
        CreatureScores.Set(body, 5, 1);
        var first = OpenSpellPage(rig, guest, seat, SpellEffect.Resurrect, out var page);
        ChooseSpell(rig, guest, seat, page, first, hover: false);
        TurnAs(rig, guest, seat, GuestCreatureClick(rig, guest, target));
        CheckManaCost(rig, guest, seat, first);
        for (var i = 0; i < 250 && body.DeathState == 3; i++)
            Step(rig, guest);
        Assert.Equal(4, body.DeathState);
        Assert.Equal(4, world.Inventory.Members[target]!.Petrified);
        Assert.Equal(ScreenKind.Request, host.LastFrame.Screen.Kind);
        Assert.True(host.Front.Wipe.Over);
        Assert.True(guest.Latest!.Overlay.Members.Single(m => m.Slot == target).DeadPortrait >= 0);

        CreatureScores.Set(body, 5, fortitude);
        var second = OpenSpellPage(rig, guest, seat, SpellEffect.Rebirth, out page);
        ChooseSpell(rig, guest, seat, page, second, hover: false);
        Assert.Equal(first, world.Controls.SpellMemory[seat.Front.Steered][1]);
        TurnAs(rig, guest, seat, GuestCreatureClick(rig, guest, target));
        CheckManaCost(rig, guest, seat, second);
        for (var i = 0; i < 250 && host.Front.Wipe.Over; i++)
            Step(rig, guest);
        Assert.Equal(0, body.DeathState);
        Assert.False(host.Front.Wipe.Over);
        Assert.Equal(ScreenKind.None, host.LastFrame.Screen.Kind);
    }

    [Fact]
    public void TheSpellbookCanCloseWithoutReplacingTheRememberedSpell()
    {
        if (Join(SpellEffect.Heal, SpellEffect.Rebirth) is not (var rig, var guest, var seat))
        {
            return;
        }
        var caster = seat.Front!.Steered;
        var world = rig.Game.World;
        var heal = OpenSpellPage(rig, guest, seat, SpellEffect.Heal, out var page);
        ChooseSpell(rig, guest, seat, page, heal, hover: false);
        var rebirth = OpenSpellPage(rig, guest, seat, SpellEffect.Rebirth, out page);
        var hover = FieldClick(page, SheetCommand.BookElement, rebirth) with { Pointer = PointerButtons.None };
        page = TurnAs(rig, guest, seat, hover);
        TurnAs(rig, guest, seat, FieldClick(page, SheetCommand.Exit, 1));
        for (var i = 0; i < 20 && seat.LastFrame.Screen.Kind == ScreenKind.MemberSheet; i++)
            Step(rig, guest);
        Assert.Equal(ScreenKind.None, seat.LastFrame.Screen.Kind);
        Assert.Equal(heal, world.Creatures[caster].CurrentSpell);
        Assert.Equal(heal, world.ReadyData[caster]);
        Assert.Equal(heal, world.Controls.KeptSpell[caster]);
        Assert.DoesNotContain(rebirth, world.Controls.SpellMemory[caster]);
        Assert.NotEqual(SpellOrder.DeedSpell, world.Motion.ActionQueue[caster].Action);
    }

    [Fact]
    public void TheGuestCanChooseASpellOnTheFirstClick()
    {
        if (Join(SpellEffect.Rebirth) is not (var rig, var guest, var seat))
        {
            return;
        }
        var row = OpenSpellPage(rig, guest, seat, SpellEffect.Rebirth, out var page);
        var click = FieldClick(page, SheetCommand.BookElement, row);
        // Both packets arrive before the next host tick, so no frame of hover reaches the book.
        guest.Send(click with { Pointer = PointerButtons.None });
        ChooseSpell(rig, guest, seat, page, row, hover: false);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheSpellbookCannotSwitchToAnotherPlayersCaster(bool host)
    {
        if (Join(SpellEffect.Rebirth) is not (var rig, var guest, var seat))
        {
            return;
        }
        var player = host ? rig.Game.Seats[0] : seat;
        var other = host ? seat : rig.Game.Seats[0];
        var row = OpenSpellPage(rig, guest, player, SpellEffect.Rebirth, out _);
        var place = rig.Game.World.World.Party.IndexOf(other.Front!.Steered);
        TurnAs(rig, guest, player, InterfaceClicks.Portrait(0, WalkScript.FrameMs, place));
        var page = TurnAs(rig, guest, player, Rig.Idle());
        Assert.Equal(player.Front!.Steered, page.Picture);
        TurnAs(rig, guest, player, FieldClick(page, SheetCommand.StepMember, 1));
        page = TurnAs(rig, guest, player, Rig.Idle());
        Assert.Equal(player.Front.Steered, page.Picture);
        ChooseSpell(rig, guest, player, page, row, hover: true);
        Assert.Equal(PartyControls.NoData, rig.Game.World.Controls.KeptSpell[other.Front.Steered]);
    }

    // Sample the charge when casting starts. Mana can regenerate before the spell reaches the target.
    private static void CheckManaCost(Rig rig, NetGuest guest, WalkSeat player, int row)
    {
        var pc = rig.Game.World.Inventory.Members[player.Front!.Steered]!;
        var spell = rig.Game.Start.Spells[row];
        for (var i = 0; i < 250; i++)
        {
            var before = pc.Mana[spell.School];
            Step(rig, guest);
            if (pc.Mana[spell.School] < before)
            {
                Assert.Equal(before - spell.ManaCost, pc.Mana[spell.School]);
                return;
            }
        }
        throw new TimeoutException("The selected spell never spent mana.");
    }

    // Send a learned spell in the guest's own roster, before the inn and the gate copy the character into the world.
    private static byte[] CasterRoster(Rig rig, Hello hello, SpellEffect[] effects)
    {
        var roster = new RosterFile(hello.Roster);
        var slot = Array.FindIndex(roster.Places, p => p > 0);
        var pc = roster.Read(slot);
        foreach (var effect in effects)
            Teach(rig, pc, effect);
        roster.WriteRecord(slot, pc);
        return roster.Bytes();
    }

    private static int SpellRow(Rig rig, SpellEffect effect)
    {
        var spells = rig.Game.Start.Spells;
        return Enumerable.Range(0, spells.Count).First(i => spells[i].Id == (int)effect);
    }

    private static void Teach(Rig rig, PartyMember pc, SpellEffect effect)
    {
        var spell = rig.Game.Start.Spells[SpellRow(rig, effect)];
        pc.Mana[spell.School] = pc.MaxMana[spell.School] = 100;
        rig.Game.World.Npcs.Seams.LearnSpell(pc, spell.Id);
    }

    private static int OpenSpellPage(Rig rig, NetGuest guest, WalkSeat player, SpellEffect effect, out ScreenFrame page, bool fromInventory = false)
    {
        var caster = player.Front!.Steered;
        var world = rig.Game.World;
        var row = SpellRow(rig, effect);
        var spell = rig.Game.Start.Spells[row];
        var pc = world.Inventory.Members[caster]!;
        if (player.Leads)
            Teach(rig, pc, effect);
        Assert.True(world.Npcs.Seams.HasSpell(pc, spell.Id));
        if (fromInventory)
        {
            TurnAs(rig, guest, player, InterfaceClicks.Ball(0, WalkScript.FrameMs, InterfaceClicks.Fight));
            var inventory = TurnAs(rig, guest, player, Rig.Idle());
            Assert.Equal((int)SheetBook.Inventory, inventory.PictureSet);
            TurnAs(rig, guest, player, FieldClick(inventory, SheetCommand.Tab, 1));
        }
        else
        {
            TurnAs(rig, guest, player, InterfaceClicks.Ball(0, WalkScript.FrameMs, InterfaceClicks.Magic));
        }
        var cover = TurnAs(rig, guest, player, Rig.Idle());
        Assert.Equal(ScreenKind.MemberSheet, cover.Kind);
        Assert.Equal((int)SheetBook.Spells, cover.PictureSet);
        Assert.Equal(caster, cover.Picture);
        TurnAs(rig, guest, player, SchoolClick(rig, spell.School));
        page = TurnAs(rig, guest, player, Rig.Idle());
        if (!player.Leads)
            Assert.Equal($"{pc.Mana[spell.School]}/{pc.MaxMana[spell.School]}", guest.Latest!.Values.Text("spell.mana"));
        return row;
    }

    private static FrameInput SchoolClick(Rig rig, int school)
    {
        var texts = rig.Game.Start.Texts!;
        var layout = new ClassicSheetLayout(texts.SpellMask, texts.PanelFont!);
        for (short y = 136; y < 420; y++)
            for (short x = 100; x < 350; x++)
                if (layout.SchoolAt(new ScreenPointer(x, y, default)) == school)
                    return Rig.Idle(x, y, Click);
        throw new InvalidOperationException($"School {school} is missing from the spell mask.");
    }

    private static void ChooseSpell(Rig rig, NetGuest guest, WalkSeat player, ScreenFrame page, int row, bool hover)
    {
        var click = FieldClick(page, SheetCommand.BookElement, row);
        if (hover)
            TurnAs(rig, guest, player, click with { Pointer = PointerButtons.None });
        Assert.Equal(ScreenKind.None, TurnAs(rig, guest, player, click).Kind);
        var world = rig.Game.World;
        var caster = player.Front!.Steered;
        Assert.Equal(WalkClicks.SpellReadyMode, world.ReadyModes[caster]);
        Assert.Equal(row, world.ReadyData[caster]);
        Assert.Equal(row, world.Creatures[caster].CurrentSpell);
        Assert.Equal(row, world.Controls.KeptSpell[caster]);
        Assert.Equal(row, world.Controls.SpellMemory[caster][0]);
        if (!player.Leads)
        {
            var panel = guest.Latest!.Overlay.Members.Single(m => m.Steered);
            Assert.False(panel.FightMode);
            Assert.NotNull(panel.SecondBarSchool);
            Assert.Equal(world.Inventory.Members[caster]!.Mana[rig.Game.Start.Spells[row].School], panel.SecondBar);
        }
        Assert.Equal(ScreenKind.None, TurnAs(rig, guest, player, Rig.Idle()).Kind);
    }
}
