using WW.Core.Composition;
using WW.Core.Fight;
using WW.Core.Items;

namespace WW.Runner.Sweep;

/// <summary>
/// The items' sweep: every kind of the item table made and given to the steered member, worn where its kind allows, invoked, used on a creature by the use
/// mode's click, dropped into the world and picked up again by a click. The first step that throws is the row's message.
/// </summary>
// new: the headless host's sweep; the steps are the walk's own rules (Inventory.GiveNew, Equipment.Wear, ItemUse.Invoke, the use click, DropInWorld, the pick-up click)
internal static class SweepItems
{
    private const int UseFrames = 30, KindsPerArena = 12, PickUpTries = 3;
    private static readonly IReadOnlyList<string> Steps = ["give", "wear", "invoke", "use", "drop", "pick up"];

    /// <summary>Sweeps every item kind that has a name.</summary>
    public static void Run(SweepContext sweep)
    {
        var kinds = sweep.Start(0).Game.ItemKinds;
        sweep.Log.Add("item", "table", "NOTE", $"{kinds.Count} kinds");
        var done = new int[Steps.Count];
        SweepArena? arena = null;
        for (var kind = 1; kind < kinds.Count; kind++)
        {
            var k = kind;
            if (k % KindsPerArena == 1)
            {
                arena = new SweepArena(sweep, 1);
            }
            var step = "";
            if (!sweep.Guard("item", $"kind {k}", () => Try(arena!, sweep.Log, kinds[k], k, done, s => step = s)))
            {
                sweep.Log.Add("item", $"kind {k}", "NOTE", $"stopped at the step '{step}'");
            }
        }
        sweep.Log.Add("item", "steps done", "NOTE", string.Join(", ", Steps.Select((n, i) => $"{n} {done[i]}")) + $" of {kinds.Count - 1} kinds");
    }

    private static void Try(SweepArena arena, SweepLog log, ItemKind made, int kind, int[] done, Action<string> at)
    {
        var (game, play, world) = (arena.Game, arena.Play, arena.Game.World);
        var steered = arena.Member;
        var member = world.Inventory.Members[steered]!;
        var inventory = world.Inventory.Inventory;
        at(Steps[0]);
        var slot = inventory.GiveNew(member, kind);
        if (slot < 0)
        {
            return;   // the pack is full or the kind is not carried
        }
        done[0]++;
        at(Steps[1]);
        var places = world.Inventory.Equipment.WornSlots(member, kind);
        for (var bit = 0; bit < 16 && places != 0; bit++)
        {
            var worn = Equipment.FirstWorn + bit;
            if ((places & (1 << bit)) != 0 && member.Items[worn].Id == 0 && world.Inventory.Equipment.MayWear(member, worn, worn, kind) == 0)
            {
                member.Items[worn] = member.Items[slot].Copy();
                member.Items[slot] = new InventoryItem();
                world.Inventory.Equipment.Wear(member);
                member.Items[slot] = member.Items[worn].Copy();
                member.Items[worn] = new InventoryItem();
                world.Inventory.Equipment.Wear(member);
                done[1]++;
                break;
            }
        }
        at(Steps[2]);
        world.ItemUse.Invoke(member, slot, statusScreen: false);
        done[2]++;
        at(Steps[3]);
        if (member.Items[slot].Id != 0)
        {
            world.ReadyModes[steered] = WalkClicks.UseItemReadyMode;
            world.ReadyData[steered] = slot;
            if (arena.Creature >= 0 && arena.CreaturePick() is var pick and >= 0)
            {
                play.Use(pick);
            }
            play.Frames(UseFrames);
            done[3]++;
        }
        at(Steps[4]);
        if (member.Items[slot].Id != 0)
        {
            var before = world.ItemObjects.Made.Select(m => m.Slot).ToHashSet();
            world.Inventory.DropInWorld(kind, steered, false, member.Items[slot]);
            member.Items[slot] = new InventoryItem();
            play.Frames(UseFrames);
            done[4]++;
            at(Steps[5]);
            // the new object of the kind (a freed lower slot is taken again, so the last slot is not always the new one)
            var lying = world.ItemObjects.Made.FirstOrDefault(m => m.Kind == kind && !before.Contains(m.Slot));
            if (lying is null)
            {
                log.Add("item", $"kind {kind}", "NOTE", made.Model <= 0
                    ? $"not lying after the drop: '{Name(made)}' has no model ({made.Model}; category {made.Category}), and PutItemInTheWorld_ makes no object without one"
                    : $"not lying after the drop: '{Name(made)}' has the model {made.Model}");
            }
            else
            {
                // a click while the member flinches from a blow is ignored (ProcessAction_ takes clicks only standing or walking), so it is tried again
                for (var tries = 0; tries < PickUpTries && world.ItemObjects.Exists(lying.Slot); tries++)
                {
                    play.Use(game.Scene.MadeItemPick(lying.Slot));
                    play.Frames(UseFrames);
                }
                done[5]++;
                if (world.ItemObjects.Exists(lying.Slot))
                {
                    log.Add("item", $"kind {kind}", "NOTE", $"'{Name(made)}' still lies after the pick-up click (the member's action {world.Creatures[steered].Action}, at {world.Creatures[steered].Position}, the item at {lying.Body.Position}, order {world.Motion.OrderType[steered]}, ready mode {world.ReadyModes[steered]}, inspect trap {world.Controls.InspectTrap[steered]})");
                }
            }
        }
    }

    private static string Name(ItemKind kind) => System.Text.Encoding.Latin1.GetString(kind.Name).TrimEnd('\0');
}
