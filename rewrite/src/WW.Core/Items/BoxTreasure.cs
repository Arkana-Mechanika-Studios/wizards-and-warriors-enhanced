using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.World;

namespace WW.Core.Items;

/// <summary>
/// The treasure of a chest or a crate when it is opened: the box's record of ten entries, each with a chance, makes items by dice or from the treasure lists
/// (a lucky member may draw twice and keep the dearer) or shares experience; a chest's items fall out of it, a crate's are dropped around it.
/// </summary>
// orig: SetChestTreasure_, SetCrateTreasure_ (traps.c); as the original behaves; tests: WW.FunctionTests TrapAdapters
public sealed class BoxTreasure(IReadOnlyList<ItemKind> kinds, LevelObjects objects, Party party, CharacterSheet sheet, TreasureRules treasure, ItemMaker maker,
    WorldItems world, Experience experience, GameRandom random, ITrapSeams seams)
{
    private const int ChestRadius = 96, TreasureExtension = 0, SecondChance = 3;
    private const double ChestLift = 576.0, TallChestLift = 336.0;
    private const int TallChest = 0xA8;
    private const float CrateLift = 16f, CrateReachLess = -64f;

    /// <summary>
    /// A chest opens: its opening is played and heard; with no record (not above 0) its lid is hidden; else its record's items fall out of it (from 576 above
    /// it, 336 more for prop 168) and are bound to it.
    /// </summary>
    // orig: SetChestTreasure_ (traps.c); as the original behaves; C: eax the member, edx the tag, ebx the record (its offset is record * 200)
    public void FillChest(int member, int tag, int record)
    {
        var slot = ObjectRef.Of(tag).Index;
        if (objects[slot] is not { } box)
        {
            return;
        }
        seams.OpenAnimation(slot);
        seams.OpenSound(slot);
        if (record <= 0)
        {
            seams.HideLid(slot);
            return;
        }
        var at = box.Place with { Y = (float)(box.Place.Y + ChestLift) };
        if (objects.Data[slot] == TallChest)
        {
            at = at with { Y = (float)(at.Y + TallChestLift) };
        }
        Fill(member, record, kind =>
        {
            var made = world.Box(kind, at, box.Turn, ChestRadius);
            if (made != WorldItems.NotBoxed)
            {
                seams.AddExtension(slot, made, TreasureExtension);
            }
        });
    }

    /// <summary>A crate is smashed: its record's items are dropped around it (within its model's reach less 64, at least 0, lifted 16) and bound to it.</summary>
    // orig: SetCrateTreasure_ (traps.c); as the original behaves; C: the reach is chopped toward 0 (__CHP; fistp)
    // BUG: a failed drop answers 0, but the crate tests for -1, so a failure binds object 0 to it
    public void FillCrate(int member, int tag, int record)
    {
        var slot = ObjectRef.Of(tag).Index;
        if (objects[slot] is not { } crate)
        {
            return;
        }
        var radius = (int)((double)crate.ModelReach + CrateReachLess);
        if (radius < 0)
        {
            radius = 0;
        }
        var at = crate.Place;
        Fill(member, record, kind => seams.AddExtension(slot, world.Put(kind, at, CrateLift, radius, 0, null), TreasureExtension));
    }

    // the record's entries in order: an entry passes its chance (a draw below 100); dice (1, 2) or lists (3) make a kind, placed when not 0; 4 shares its dice
    // in experience with everyone; 5 does nothing. A lucky member (a draw below its +0xF0 word, or the lucky trait) draws again one time in three.
    private void Fill(int member, int record, Action<int> place)
    {
        var entries = seams.TreasureRecord(record);
        var lucky = random.Next(100) < party[member]!.Willpower;
        if (sheet.TraitUsable(member, (int)Trait.GoldDigger))
        {
            lucky = true;
        }
        foreach (var e in entries)
        {
            if (e.Kind == 0 || random.Next(100) >= e.Chance)
            {
                continue;
            }
            switch (e.Kind)
            {
                case TreasureEntry.Dice1 or TreasureEntry.Dice2:
                    Place(Dearer(() => maker.Roll(Dice(e)), lucky), place);
                    break;
                case TreasureEntry.FromLists:
                    Place(Dearer(() => treasure.FromLists(e.Values, e.ChanceFirst, e.ChanceSecond), lucky), place);
                    break;
                case SharesExperience:
                    experience.Share(maker.Roll(Dice(e)), member, true);
                    break;
            }
        }
    }

    private const short SharesExperience = 4;

    private static Dice Dice(TreasureEntry e) => new(e.Values[0], e.Values[1], e.Values[2]);

    private static void Place(int kind, Action<int> place)
    {
        if (kind != 0)
        {
            place(kind);
        }
    }

    // a lucky member draws a second kind one time in three and keeps it when it differs and its price is higher (signed)
    private int Dearer(Func<int> draw, bool lucky)
    {
        var kind = draw();
        if (lucky && random.Next(SecondChance) == 0)
        {
            var second = draw();
            if (second != kind && kinds[second].Price > kinds[kind].Price)
            {
                return second;
            }
        }
        return kind;
    }
}
