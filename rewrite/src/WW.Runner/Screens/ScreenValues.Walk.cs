using WW.Core.Creatures;
using System.Globalization;
using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Screens;
using WW.Core.Composition;
using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Runner.Screens;

// new: the walk's member sheet's values (the header, the book's page, the journal, the map, the level-up), split from ScreenValues
public static partial class ScreenValues
{
    // the member's sheet of the walk
    private static PanelValues Sheet(WalkGame game, MemberSheet sheet)
    {
        var member = sheet.Current.Member;
        var pc = game.World.Inventory.Members[member];
        if (pc is null || game.Start.Texts is not { } t)
        {
            return PanelValues.Empty;
        }
        var c = game.World.Creatures[member];
        // the hit points are the member's creature's in the world (the walk's record keeps none)
        var hits = Format(t.Strings.Text(HitPointLine), c.HitPoints, c.MaxHitPoints, State(pc, pc.Petrified, t.Strings));
        var texts = new Dictionary<string, string> { ["sheet.hp"] = hits };
        var images = new Dictionary<string, Assets.TextureImage>();
        if (game.Sheet?.Rising is { } rise)
        {
            return Rising(rise, pc, Saved(game, member) ?? pc, WorldValues.Status(c, pc.Petrified), t.Strings, texts);
        }
        if (sheet.Current is JournalBook journal)
        {
            JournalValues.Add(journal, pc, Saved(game, member) ?? pc, t.Strings, texts, images, game.Rules);
        }
        if (sheet.Current is MapBook map)
        {
            MapValues.Add(map, game.WalkStart.MapFile, game.World.Automap, game.WalkStart.MapPictures, game.World.Camera.Angles.Y, game.WalkStart.NoteFont, texts, images,
                part => game.World.Automap is { Radar: true } ? Core.Automap.MapRadar.Level(part, game.World.World, game.Start.FirstTerrainSlot, game.World.Creatures, game.Start.Props) : []);
        }
        return Merged(Sheet(pc, Saved(game, member) ?? pc, pc.Petrified, WorldValues.Status(c, pc.Petrified), sheet, game.Start.ItemKinds, t.Strings, game.Start.Spells),
            new PanelValues { Texts = texts, Images = images });
    }

    // the level-up's page over a sheet: the statistics (abilities), the skill book (skills) or the spells; its lines and marks; the header the sheet's
    // member's (its portrait), its level line the record's; no page of the sheet behind it (the inventory's weight)
    private static PanelValues Rising(LevelUpScreen rise, PartyMember pc, PartyMember saved, IReadOnlyList<PanelPicture> status, Core.Text.StringTable strings,
        Dictionary<string, string> texts)
    {
        var risen = new Dictionary<string, IReadOnlyList<PanelPicture>>();
        var record = rise.Record;
        if (rise.Page == SheetBook.Skills)
        {
            Skills(record, LevelUpValues.Elements(rise), strings, texts, risen);
        }
        else if (rise.Page == SheetBook.Spells && rise.Spell is { } spell)
        {
            // the spell page as creation's: the schools offered, the open school's spells to pick (keyed as the sheet's fields)
            CreationHelp.SpellLines(record, false, spell, strings, texts, risen, LevelUpValues.Key);
        }
        else
        {
            // the record raised: its abilities, ratings, speed and protections (in the walk its resistances are the walk's, laid over as a save lays them)
            Statistics(record, strings, texts);
        }
        LevelUpValues.Add(rise, strings, texts);
        var (headerTexts, headerPictures) = (new Dictionary<string, string>(), new Dictionary<string, IReadOnlyList<PanelPicture>>());
        Header(pc, saved, pc.Petrified, status, strings, headerTexts, headerPictures);
        var header = new PanelValues { Texts = headerTexts, Pictures = headerPictures };
        var level = new Dictionary<string, string>();
        Header(record, record, -1, [], strings, level, risen);
        texts["sheet.line1"] = level["sheet.line1"];
        risen.Remove("sheet.portrait");
        risen.Remove("sheet.status");
        return Merged(header, new PanelValues { Texts = texts, Pictures = risen });
    }

    // the walk's party's portrait lines, by the members' names (pc +8)
    private static PanelValues WalkPortraitLines(WalkGame game) => game.Start.Texts is { } t
        ? PortraitLines([.. game.World.World.Party.Select(slot => slot < t.MemberNames.Count ? t.MemberNames[slot] ?? "" : "")], t.Strings)
        : PanelValues.Empty;

    // the member's whole record as the save has it (the height, weight, age and alignment the walk's record does not read), read once a save; null without one
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Content.Saves.SaveGame, Dictionary<int, PartyMember>> SavedRecords = [];

    /// <summary>A member's whole record in the walk: the one a level-up made whole, else the start save's (read once); null with neither.</summary>
    internal static PartyMember? Saved(WalkGame game, int member)
    {
        // a record made whole by a level-up is its own saved record
        if (game.World.Inventory.Members[member] is { Level: > 0 } whole)
        {
            return whole;
        }
        if (game.StartSave is not { } save || save.Members.FirstOrDefault(m => m.Slot == member) is not { Record.Count: > 0 } saved)
        {
            return null;
        }
        var records = SavedRecords.GetValue(save, _ => []);
        if (!records.TryGetValue(member, out var found))
        {
            found = Content.Saves.MemberRecordBytes.Read([.. saved.Record]);
            records[member] = found;
        }
        return found;
    }

    /// <summary>The world's panels as a screen of the walk shows them: under an open sheet the left column's box is the sheet's member's.</summary>
    // orig: PCInventory_ (pcinvent.c): the sheet's member's box in the left column (the portraits as they are)
    public static IReadOnlyList<MemberPanel> Panels(WalkGame game) =>
        game.Sheet is { Sheet: { Closed: false } sheet } ? [.. game.LastOverlay.Members.Select(m => m with { Column = m.Slot == sheet.Current.Member })] : game.LastOverlay.Members;
}
