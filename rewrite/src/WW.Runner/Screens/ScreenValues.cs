using WW.Core.Creatures;
using System.Globalization;
using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Screens;
using WW.Core.Composition;
using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Runner.Screens;

/// <summary>
/// The named values of the 2D screen a walk shows: what the original's drawing functions read of the game's state and
/// the screen's layout does not carry (a sheet's header and page, the item icons, the save slots' pictures ...), for a skin to place. Read only, after the frame:
/// nothing here changes the game, and no frame's hash sees it. An element's value is named by its command and place ("BookElement@115,182"), as the host
/// sees the element.
/// </summary>
// new: what DrawPCStatusHeader_, MakeInventory_, PCStatBook_, PCSpellBook_, PCSkillBook_, SR_Draw_GameBigPic_ and MsgReqInputStr_ read, handed to a host
public static partial class ScreenValues
{
    // D6STRING: pccrstr 2700 + n, splvlstr 1900, clanstr 1300, rolestr 1400, gendstr 1500, alignstr 1600, statusstr 2100, fatstr 2300, abilstr 1100,
    // resiststr 9950, skillstr 1800, epowerstr 2400, spokestr 5064 (the weight line)
    private const int LevelLine = 2736, HighLevelLine = 2737, FirstLevelLine = 2738, SizeLine = 2739, AgeLine = 2740, HitPointLine = 2741, Ordinals = 1900,
        Races = 1300, Roles = 1400, Sexes = 1500, Alignments = 1600, States = 2100, Fatigues = 2300, Abilities = 1100, ResistanceNames = 9950, SkillNames = 1800,
        TraitNames = 2400, WeightLine = 5064, StatNames = 2816;
    private const int FirstPack = 56, FirstWorn = 60, NoPortrait = -1;
    // the statistics page's eight resistances (statsResist), in its columns of four
    private static ReadOnlySpan<int> StatsResistances => [0, 1, 6, 10, 2, 3, 9, 4];

    // tshopstr[110]: "Left Click To Select %s"
    private const int SelectsMember = 8610;

    // the party's portraits on the sheet: the line under the pointer names the member (the world's party, a town's local members)
    // orig: PCInventory_ (pcinvent.c), PCSpellBook_ (pcspell.c), PCSkillBook_ (pcskill.c), PCStatBook_ (pcstats.c)
    // each sprintf_ of tshopstr[110] with the record's name (+8), then DisplayInfoBarLine_
    private static PanelValues PortraitLines(IReadOnlyList<string> names, Core.Text.StringTable s)
    {
        var texts = new Dictionary<string, string>();
        for (var place = 0; place < names.Count; place++)
        {
            var a = ClassicInterface.Portrait(place);
            texts[$"{nameof(SheetCommand.Member)}@{Number(a.Left)},{Number(a.Top)}{CreationHelp.Hover}"] = Format(s.Text(SelectsMember), names[place]);
        }
        return new PanelValues { Texts = texts };
    }

    /// <summary>The values of the screen <paramref name="game"/> shows now; none for the world (its overlay carries its own).</summary>
    public static PanelValues Of(WalkGame game)
    {
        if (game.AtHome && game.Home is { } home)
        {
            return Town(home);
        }
        var values = game.Sheet is { Sheet: { Closed: false } sheet } ? Merged(Merged(game.Parchment(sheet.Current.Member), Sheet(game, sheet)), WalkPortraitLines(game))
            : game.SaveLoad is { Closed: false } saveLoad ? SaveLoad(saveLoad) : PanelValues.Empty;
        // the left column stays shown under the sheet, the save screen and a request: the steered member's parchment (the sheet's member's under its sheet)
        return Merged(game.LastOverlay.Values, values);
    }

    private static PanelValues Merged(PanelValues under, PanelValues over)
    {
        var texts = new Dictionary<string, string>(under.Texts);
        var pictures = new Dictionary<string, IReadOnlyList<PanelPicture>>(under.Pictures);
        foreach (var (name, text) in over.Texts)
        {
            texts[name] = text;
        }
        foreach (var (name, list) in over.Pictures)
        {
            pictures[name] = list;
        }
        var images = new Dictionary<string, Assets.TextureImage>(under.Images);
        foreach (var (name, image) in over.Images)
        {
            images[name] = image;
        }
        var models = new Dictionary<string, ScreenModel>(under.Models);
        foreach (var (name, model) in over.Models)
        {
            models[name] = model;
        }
        return new PanelValues { Texts = texts, Pictures = pictures, Images = images, Models = models };
    }

    /// <summary>
    /// The values of the town's screen <paramref name="home"/> shows now: the steered member's gold on the left column's parchment (the hub, the inn,
    /// the buildings: <c>DrawScrollGold_</c>), under the town's sheet's header and page when it is open.
    /// </summary>
    public static PanelValues Town(TownGame home)
    {
        if (home.Creation is { } creation)
        {
            return Creation(creation, home.Strings, home.Rules());
        }
        var gold = home.Party.Count > 0 ? ScrollGold(home.Party.Records[home.Party.Steered]!, home.Strings) : PanelValues.Empty;
        if (home.Building is { Rules: IItemScreen list } building)
        {
            gold = Merged(gold, Items(building, list, home.ItemKinds, home.Party.Count > 0 ? home.Party.Records[home.Party.Steered] : null));
        }
        else if (home.Building is { Rules: GuildRolesScreen or GuildTrainingScreen } guild)
        {
            gold = Merged(gold, GuildList(guild, home.Strings));
        }
        else if (home.Building is { Rules: EnchantScreen enchant } enchanting)
        {
            gold = Merged(gold, Enchantments(enchanting, enchant, home.ItemKinds, home.Strings));
        }
        else if (home.Building is { Rules: RitesScreen rites } temple)
        {
            gold = Merged(gold, Patients(temple, rites, home.Roster));
        }
        gold = home.Building is { } open ? Merged(gold, TownInfoLines.Of(home, open)) : gold;          // the info bar's lines
        var speakers = new Dictionary<string, string>();                // the building's speakers: its keeper and the party's members
        DialogSpeakers.Add(speakers, home.Party.Records.OfType<PartyMember>().Select(m => m.NameText), home.Building?.Talk.Name ?? home.Guide?.Talk.Name);
        DialogMessages.Town(speakers, home);
        gold = Merged(gold, new PanelValues { Texts = speakers });
        if (home.Building is null && home.Guide is { Dialog.Active: true })
        {
            gold = Merged(gold, new PanelValues { Pictures = new Dictionary<string, IReadOnlyList<PanelPicture>> { [TownDialogLines.Expanded] = TownDialogLines.Top } });  // the guide's tall window
        }
        if (home.Inn is { } inn && home.Hub is null && home.Building is null && home.Creation is null && home.Sheet is not { Sheet.Closed: false })
        {
            gold = Merged(gold, InnValues.Of(inn, home.Roster, home.Strings));          // the roster's pictures
        }
        if (home.Graves is { } graves)
        {
            gold = Merged(gold, GraveyardValues.Of(graves));          // the graves' portraits and names
        }
        if (home.Sheet is not { Sheet: { Closed: false } sheet })
        {
            return gold;
        }
        var pc = home.Party.Records[sheet.Current.Member];
        // the sheet's view shows the town's last screen (CreateTownThumb_ in a town; the world's view in the world)
        gold = Merged(gold, new PanelValues { Texts = new Dictionary<string, string> { [TownViewValue] = "1" } });
        // a town's record is whole (the roster's): it is its own saved record; its life state is its own (no creature in a town)
        if (pc is not null && sheet.Current is JournalBook journal)
        {
            var texts = new Dictionary<string, string>();
            var images = new Dictionary<string, Assets.TextureImage>();
            JournalValues.Add(journal, pc, pc, home.Strings, texts, images, home.Rules());
            gold = Merged(gold, new PanelValues { Texts = texts, Images = images });
        }
        gold = Merged(gold, PortraitLines([.. home.Party.Order.Select(m => home.Party.Records[m]?.NameText ?? "")], home.Strings));
        return home.Sheet.Rising is { } rise && home.Party.Records[rise.Member] is { } up ? Merged(gold, Rising(rise, up, up, LifeIcon(up.Petrified), home.Strings, []))
            : pc is null ? gold : Merged(gold, Sheet(pc, pc, pc.Petrified, LifeIcon(pc.Petrified), sheet, home.ItemKinds, home.Strings, home.Content.SpellRows));
    }

    // the left column's parchment in a town: the word GOLD, the steered member's gold and the gold's icon, where the world's parchment has its word, name and icon
    // orig: DrawScrollGold_ (townsmit.c); as the original behaves: spokestr[4] in font 8 centred on column 50 at row 340, sprintf("%d", lpc +0x108) by
    // PlotScrollName_ at row 352, DrawShadedItemIcon_(0x65) at row 366
    private static PanelValues ScrollGold(PartyMember steered, Core.Text.StringTable strings) => new()
    {
        Texts = new Dictionary<string, string> { ["ready.word"] = strings.Text(GoldWord), ["ready.name"] = Number(steered.Gold) },
        Pictures = new Dictionary<string, IReadOnlyList<PanelPicture>> { ["ready.icon"] = [new("item", GoldIcon)] },
    };

    // an item screen's items: each shown entry's icon on its field (named by the field: "Item:entry")
    // orig: NewITEMREQ_ (townsmit.c); the entry's kind's icon drawn at the field's place
    private static PanelValues Items(TownBuilding building, IItemScreen list, IReadOnlyList<ItemKind> kinds, PartyMember? member)
    {
        var pictures = new Dictionary<string, IReadOnlyList<PanelPicture>>();
        var texts = new Dictionary<string, string>();
        foreach (var e in building.Layout.Elements.Where(e => e.Command == (int)BuildingCommand.Item))
        {
            var kind = list.Items.Ids[e.Argument];
            if (kind > 0 && kind < kinds.Count)
            {
                pictures[$"Item:{Number(e.Argument)}"] = [new("item", kinds[kind].Icon)];
                // the name under the icon
                // a sell list's entry has the member's pack slot as its identification word (ShopServices.List): its own name once identified
                var slot = list.Items.Identified[e.Argument];
                texts[$"{nameof(BuildingCommand.Item)}@{Number(e.Area.Left)},{Number(e.Area.Top)}.name"] =
                    member is not null && slot >= 0 && slot < member.Items.Length && member.Items[slot].Id == kind ? ItemNames.InShop(member, slot, kinds).ToLowerInvariant() : ShopItemName(kinds[kind]);
            }
        }
        return new PanelValues { Pictures = pictures, Texts = texts };
    }

    /// <summary>An item's name under its icon in a shop's strip: the kind's name, every capital lowered (the strip's font draws them as small capitals).</summary>
    // orig: SmitItemName_ (townsmit.c); the stock's items have no holder: the kind's name
    private static string ShopItemName(ItemKind kind) =>
        System.Text.Encoding.Latin1.GetString(kind.Name).Split('\0')[0].ToLowerInvariant();

    /// <summary>The picture set of a guild list's role icons (<c>roleIcon</c>, <c>roleicon/ROLEBUnn.BMP</c>).</summary>
    public const string RoleButtons = "rolebutton";

    // a guild's role or training list: each field's role icon ("Item:entry") and its name under it ("Item@left,top.name"), lower-cased as the
    // original writes it: a role's name, or an offer's ability, skill or trait by its kind
    // orig: NewROLEREQ_, NewTRAINREQ_ (townsmit.c); roleIcon[r] or roleIcon[trainType[e].role] at the field, rolestr[r] or
    // abilstr, skillstr, epowerstr by the offer's kind byte (1, 2, 3: GetTrainFlags_ makes no other), lower-cased (A to Z + 0x20)
    private static PanelValues GuildList(TownBuilding building, Core.Text.StringTable strings)
    {
        var pictures = new Dictionary<string, IReadOnlyList<PanelPicture>>();
        var texts = new Dictionary<string, string>();
        foreach (var e in building.Layout.Elements.Where(e => e.Command == (int)BuildingCommand.Item))
        {
            var (icon, name) = building.Rules switch
            {
                GuildTrainingScreen t when e.Argument < t.Training.Offers.Count => OfferPicture(t.Training.Offers[e.Argument], strings),
                _ => (e.Argument, strings.Text(Roles + e.Argument)),
            };
            pictures[$"Item:{Number(e.Argument)}"] = [new(RoleButtons, icon)];
            texts[$"Item@{Number(e.Area.Left)},{Number(e.Area.Top)}.name"] = LowerAscii(name);
        }
        return new PanelValues { Pictures = pictures, Texts = texts };
    }

    // the enchantment screen's fields: the item's icon on each ("Item:entry") and the enchantment's name under it, lower-cased
    // orig: NewENCHANTREQ_ (townsmit.c); gItemIcon of the enchanted item's kind, itemenchantstr[itemEnchantType[e]] (string 9300 + k)
    private static PanelValues Enchantments(TownBuilding building, EnchantScreen screen, IReadOnlyList<ItemKind> kinds, Core.Text.StringTable strings)
    {
        var pictures = new Dictionary<string, IReadOnlyList<PanelPicture>>();
        var texts = new Dictionary<string, string>();
        var kind = building.Steered.Items[screen.Slot].Id;
        foreach (var e in building.Layout.Elements.Where(e => e.Command == (int)BuildingCommand.Item && e.Argument < screen.Offers.Count))
        {
            if (kind > 0 && kind < kinds.Count)
            {
                pictures[$"Item:{Number(e.Argument)}"] = [new("item", kinds[kind].Icon)];
            }
            texts[$"Item@{Number(e.Area.Left)},{Number(e.Area.Top)}.name"] = LowerAscii(strings.Text(EnchantmentNames + screen.Offers[e.Argument]));
        }
        return new PanelValues { Pictures = pictures, Texts = texts };
    }

    private const int EnchantmentNames = 9300;

    // the rites' portraits: each member's portrait in its frame ("Patient:slot") and its name under it
    // orig: TEMPLEMorgueReq_, MakePCButt_ (towntmpl.c): gRitesPort[i] (LoadPCPortrait_ of MyPCPortrait_), gRitesName[i] in font 6
    private static PanelValues Patients(TownBuilding building, RitesScreen screen, Content.Saves.RosterFile roster)
    {
        var pictures = new Dictionary<string, IReadOnlyList<PanelPicture>>();
        var texts = new Dictionary<string, string>();
        foreach (var e in building.Layout.Elements.Where(e => e.Command == (int)BuildingCommand.Patient))
        {
            if (screen.Members[e.Argument] is not { } m)
            {
                continue;
            }
            pictures[$"Patient:{Number(e.Argument)}"] = [new("portrait", LevelLoader.PortraitOf(roster.RecordOf(m)))];
            texts[$"Patient@{Number(e.Area.Left)},{Number(e.Area.Top)}.name"] = m.NameText;
        }
        return new PanelValues { Pictures = pictures, Texts = texts };
    }

    private static (int Icon, string Name) OfferPicture(TrainingOffer offer, Core.Text.StringTable strings) => (offer.Role, offer.Kind switch
    {
        Training.AbilityOffer => strings.Text(Abilities + offer.Value),
        Training.SkillOffer => strings.Text(SkillNames + offer.Value),
        _ => strings.Text(TraitNames + offer.Value),
    });

    // the original's lower case: A to Z only
    private static string LowerAscii(string text) => string.Create(text.Length, text, (span, t) =>
    {
        for (var i = 0; i < t.Length; i++)
        {
            span[i] = t[i] is >= 'A' and <= 'Z' ? (char)(t[i] + 0x20) : t[i];
        }
    });

    private const int GoldWord = 5004, GoldIcon = 0x65, LastLifeIcon = 5;

    /// <summary>The value that says a sheet's view shows the town's last screen (a town's sheet), not the world.</summary>
    public const string TownViewValue = "sheet.townView";

    // a town's member's status icons: its life's only (PlotStatusIcons_ with no creature reads no affliction of the town's record)
    private static IReadOnlyList<PanelPicture> LifeIcon(int life) => life is > 0 and <= LastLifeIcon ? [new("static", life)] : [];

    // the member's sheet: its header (every book) and its book's page
    private static PanelValues Sheet(PartyMember pc, PartyMember saved, int lifeState, IReadOnlyList<PanelPicture> status, MemberSheet sheet,
        IReadOnlyList<ItemKind> kinds, Core.Text.StringTable strings, IReadOnlyList<Core.Fight.SpellFacts> spellRows)
    {
        var book = sheet.Current;
        var texts = new Dictionary<string, string>();
        var pictures = new Dictionary<string, IReadOnlyList<PanelPicture>>();
        Header(pc, saved, lifeState, status, strings, texts, pictures);
        switch (book)
        {
            case InventoryBook inventory:
                Inventory(kinds, pc, saved, inventory, strings, texts, pictures);
                ItemBoxValues.AddSheet(pc, inventory, kinds, strings, spellRows, texts, pictures);       // the info bar's item lines, the item box when open
                break;
            case PanelBook { Book: SheetBook.Statistics }:
                Statistics(pc, strings, texts);
                break;
            case SpellBook spells:
                SpellPageValues.AddSheet(pc, spells, strings, texts, pictures);
                break;
            case SkillBook skills:
                Skills(pc, skills.Layout.Elements, strings, texts, pictures);
                break;
        }
        return new PanelValues { Texts = texts, Pictures = pictures };
    }

    /// <summary>
    /// The values of creation's screens: the member being made in the sheet's header (its portrait once chosen, the level and role, race, sex and
    /// alignment, size and age, hit points and state, as each is chosen) and, on the abilities' page, its eight abilities.
    /// </summary>
    // orig: PCCRDrawScreen_ (pccreate.c), PCNameSet_ (pccreate.c), PCAbilSet_ (pccreate.c)
    // creation draws the sheet's header and its pages over the member being made (tempPC)
    public static PanelValues Creation(PartyCreation creation, Core.Text.StringTable strings, Core.RuleSets.GameRules rules)
    {
        var m = creation.Member;
        var texts = new Dictionary<string, string>();
        var pictures = new Dictionary<string, IReadOnlyList<PanelPicture>>();
        Header(m, m, m.MaxHitPoints > 0 ? m.Petrified : -1, [], strings, texts, pictures);
        if (m.PortraitChoice != NoPortrait)
        {
            var record = new byte[RosterRules.RecordBytes];
            Content.Saves.MemberRecordBytes.Write(m, record);
            pictures["sheet.portrait"] = [new("portrait", LevelLoader.PortraitOf(record))];      // the record's portrait (MyPCPortrait_), not a field the rules keep
        }
        if (creation.Stage == CreationStage.Abilities)
        {
            for (var i = 0; i < PartyMember.AbilityCount; i++)
            {
                texts[$"ability.name.{Number(i)}"] = strings.Text(Abilities + i);
                texts[$"ability.{Number(i)}"] = Number(m.Abilities[i]);
            }
        }
        CreationHelp.Add(creation, strings, texts, pictures, rules);
        if (creation.Request is SkillChoice choice)
        {
            // the role's skills to choose from: each its name and its level's box, the level and the meter (the share of the way to the next level) once it
            // has points (ChooseSkillReq_ over the sheet's skill rows: SkillLevel_ and gSkillMeter, both drawn only when the skill's points are above 0)
            foreach (var e in choice.Layout.Elements.Where(e => e.Command == (int)CreationCommand.Skill))
            {
                var key = $"{nameof(CreationCommand.Skill)}@{Number(e.Area.Left)},{Number(e.Area.Top)}";
                texts[key] = strings.Text(SkillNames + e.Argument);
                pictures[$"{key}.box"] = [new("skillbox", 0)];
                if (m.SkillPoints[e.Argument] > 0)
                {
                    texts[$"{key}.level"] = Number(m.SkillLevel((Skill)e.Argument));
                    texts[$"{key}.meter"] = Number(Meter(m, e.Argument));
                }
            }
        }
        return new PanelValues { Texts = texts, Pictures = pictures };
    }

    // the header: portrait, gold, the level and role, the race, sex and alignment, the height, weight and age, the hit points and the state, the status icons
    // orig: PCNameSet_, AlignString_, StatusString_ (pccreate.c); REVIEWPlotStatusIcons_ (d6pc.c)
    private static void Header(PartyMember m, PartyMember saved, int lifeState, IReadOnlyList<PanelPicture> status, Core.Text.StringTable s,
        Dictionary<string, string> texts, Dictionary<string, IReadOnlyList<PanelPicture>> pictures)
    {
        if (m.PortraitChoice != NoPortrait)
        {
            pictures["sheet.portrait"] = [new("portrait", m.Portrait)];
        }
        texts["sheet.gold"] = m.Gold != -1 ? Number(m.Gold) : "";       // none before creation rolls it
        if (m.ClassCode != -1)
        {
            var role = s.Text(Roles + m.ClassCode);
            texts["sheet.line1"] = m.Level <= 0 ? Format(s.Text(FirstLevelLine), role)
                : m.Level < 10 ? Format(s.Text(LevelLine), s.Text(Ordinals + m.Level), role) : Format(s.Text(HighLevelLine), m.Level, role);
        }
        var line = "";
        if (m.Race != -1)
        {
            line += s.Text(Races + m.Race) + " ";
        }
        if (m.Sex != -1)
        {
            line += s.Text(Sexes + m.Sex) + " ";
        }
        if (saved.Alignment != -1)
        {
            line += "- " + s.Text(Alignments + Math.Clamp(saved.Alignment / 33, 0, 2));
        }
        texts["sheet.line2"] = line;
        line = saved.BodySize > 0 ? Format(s.Text(SizeLine), saved.BodyWeight / 100, saved.BodyWeight % 100, '"', saved.BodySize) : "";
        if (saved.Age > 0)
        {
            line += Format(s.Text(AgeLine), saved.Age);
        }
        texts["sheet.line3"] = line;
        texts["sheet.hp"] = m.MaxHitPoints > 0 ? Format(s.Text(HitPointLine), m.HitPoints, m.MaxHitPoints, lifeState != -1 ? State(m, lifeState, s) : "") : "";
        pictures["sheet.status"] = status;
        TagValues.AddTabs(s, texts);
    }

    // the save/load screen: each slot's picture of the view (small, in its slot), the selected slot's whole and its party (the roster and each one's state)
    // orig: SR_Draw_GameBigPic_, SR_Draw_GameText_ (sr_game.c); the picture at (392, 8), the party's names and states from (382, 172)
    internal static PanelValues SaveLoad(SaveLoadScreen screen)
    {
        var texts = new Dictionary<string, string>();
        var images = new Dictionary<string, Assets.TextureImage>();
        for (var slot = 0; slot < screen.SlotHeaders.Length; slot++)
        {
            if (screen.SlotHeaders[slot] is { Picture.Count: > 0 } header)
            {
                images[$"save.slot.{Number((int)SaveLoadCommand.Slot + slot)}"] = Picture(header);     // named by the slot field's value (4 + slot)
            }
        }
        if ((uint)screen.State.Slot < (uint)screen.SlotHeaders.Length && screen.SlotHeaders[screen.State.Slot] is { } chosen)
        {
            if (chosen.Picture.Count > 0)
            {
                images["save.picture"] = Picture(chosen);
            }
            for (var i = 0; i < chosen.Members.Count; i++)
            {
                texts[$"save.roster.name.{Number(i)}"] = chosen.Members[i].Name;
                texts[$"save.roster.state.{Number(i)}"] = chosen.Members[i].State;
            }
        }
        return new PanelValues { Texts = texts, Images = images };
    }

    // a slot's picture as RGBA, made once a slot header (the GPU keeps one texture a picture)
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SaveSlot, Assets.TextureImage> SlotPictures = [];

    private static Assets.TextureImage Picture(SaveSlot slot) => SlotPictures.GetValue(slot, s =>
    {
        const int Width = Content.Saves.SaveSlotReader.PictureWidth, Height = Content.Saves.SaveSlotReader.PictureHeight;
        var rgba = new byte[Width * Height * 4];
        for (var i = 0; i < Width * Height && i < s.Picture.Count; i++)
        {
            Assets.Rgb565.Write(s.Picture[i], 255, rgba, 4 * i);
        }
        return new Assets.TextureImage(Width, Height, rgba);
    });

    // the member's state worded: its life state's word, or how tired it is, "OK" when nothing ails it
    // orig: StatusString_ (pccreate.c); as the original behaves; as the original behaves: any affliction not 0 (unsigned test), any limit not 0 (signed idiv)
    private static string State(PartyMember m, int lifeState, Core.Text.StringTable s)
    {
        if (lifeState != 0)
        {
            return s.Text(States + lifeState);
        }
        var ok = true;
        for (var i = 0; i < 14 && ok; i++)
        {
            ok = i is (int)Affliction.PoisonPeriod or (int)Affliction.PoisonClock || m.StatusWords.Afflictions[i] == 0;
        }
        var v = m.FatigueLimit != 0 ? Math.Clamp(10 * m.Fatigue / m.FatigueLimit, 0, 10) : 0;   // a limit 0 divides by zero in the original
        return v switch
        {
            <= 1 => ok ? s.Text(States) : "",
            <= 4 => s.Text(Fatigues),
            <= 6 => s.Text(Fatigues + 1),
            <= 8 => s.Text(Fatigues + 2),
            _ => s.Text(Fatigues + 3),
        };
    }

    // the inventory: each item's icon at its first cell or worn slot (the held one's too: slot 0's gold keeps its kind), the held item, the weight line
    // orig: MakeInventory_, ItemIcon_DrawInv99_, MakeItemPointer_ (pcinvent.c); the weight line is spokestr 64
    private static void Inventory(IReadOnlyList<ItemKind> kinds, PartyMember m, PartyMember saved, InventoryBook book, Core.Text.StringTable s, Dictionary<string, string> texts,
        Dictionary<string, IReadOnlyList<PanelPicture>> pictures)
    {
        for (var slot = 0; slot < m.Items.Length; slot++)
        {
            // the hands' natural weapons (slots 56 to 59) are not shown
            if (m.Items[slot].Id <= 0 || (uint)m.Items[slot].Id >= (uint)kinds.Count || (slot >= FirstPack && slot < FirstWorn))
            {
                continue;
            }
            pictures[slot < FirstPack ? $"PackCell:{Number(slot)}" : $"WornSlot:{Number(slot - FirstWorn)}"] = [new("item", kinds[m.Items[slot].Id].Icon)];
        }
        if (book.HeldSlot >= 0 && book.Held is { Id: > 0 } held && (uint)held.Id < (uint)kinds.Count)
        {
            texts["pointer"] = "Item";
            pictures["pointer.item"] = [new("item", kinds[held.Id].Icon)];
        }
        texts["sheet.weight"] = Format(s.Text(WeightLine), m.Carried / 10, (m.Capacity > 0 ? m.Capacity : saved.Capacity) / 10);
    }

    // the statistics page: the combat ratings and the eight resistances, each a name and its value
    // orig: PCStatDisplay_, DrawStat_, DrawStatAC_, DrawStatVanilla_ (pcstats.c)
    // orig: PCAbilSet_, PCDrawAbil_ (pccreate.c); the abilities, their rows in _AbilX
    private static void Statistics(PartyMember m, Core.Text.StringTable s, Dictionary<string, string> texts)
    {
        for (var i = 0; i < PartyMember.AbilityCount; i++)
        {
            if (m.Abilities[i] != 0)
            {
                texts[$"ability.name.{Number(i)}"] = s.Text(Abilities + i);
                texts[$"ability.{Number(i)}"] = Number(m.Abilities[i]);
            }
        }
        // the names: Hit, Parry, Armor, Shield, Kills, Assists, Speed (pccrstr 116 to 122)
        string[] names = ["hit", "parry", "armour", "shield", "kills", "assists", "speed"];
        for (var i = 0; i < names.Length; i++)
        {
            texts[$"stat.name.{names[i]}"] = s.Text(StatNames + i);
        }
        texts["stat.hit"] = Signed(m.HitRating - 10);
        texts["stat.parry"] = Signed(m.ParryRating);
        texts["stat.shield"] = Signed(m.ShieldRating);
        texts["stat.armour"] = $"{(m.ArmorClassFine < 0 ? '-' : '+')}{Number(Math.Abs(m.ArmorClassFine) / 100)}.{Number(Math.Abs(m.ArmorClassFine) % 100).PadLeft(2, '0')}";
        texts["stat.speed"] = Signed(Math.Max(0, (3000 - m.RampTime) / 100));
        texts["stat.kills"] = Number(m.FinalBlows);
        texts["stat.assists"] = Number(m.Assists);
        for (var i = 0; i < StatsResistances.Length; i++)
        {
            var k = StatsResistances[i];
            // the record's resistance with the traits' and the ability's (PCSpecialResist_); the elements (10) are the mean of the four kinds 10, 5, 8 and 7
            var v = k == 10 ? (Protection(m, 10) + Protection(m, 5) + Protection(m, 8) + Protection(m, 7)) / 4 : Protection(m, k);
            texts[$"resist.name.{Number(i)}"] = s.Text(ResistanceNames + k);
            texts[$"resist.{Number(i)}"] = $"{Number(Math.Min(100, (v + 2) / 5 * 5))}%";
        }
    }

    // a member's protection of a kind as the statistics page adds it: the record's resistance (pc +0x4E) and its traits' and ability's
    // orig: PCStatDisplay_ (pcstats.c); PCSpecialResist_ (combat.c)
    private static int Protection(PartyMember m, int kind) => m.Resistances[kind] + SpecialAttacks.MemberResist(m, kind);

    // the skills page: each listed skill's name, level and meter (the share of the way to its next level); the traits' names
    // orig: SkillRequest_, LoadSkillMeters_, SkillMeter_ (pcskill.c); TraitRequest_ (pcskill.c)
    private static void Skills(PartyMember m, IEnumerable<Core.Screens.ScreenElement> elements, Core.Text.StringTable s, Dictionary<string, string> texts,
        Dictionary<string, IReadOnlyList<PanelPicture>> pictures)
    {
        foreach (var e in elements)
        {
            if (e.Command != (int)SheetCommand.BookElement)
            {
                continue;
            }
            var key = $"{nameof(SheetCommand.BookElement)}@{Number(e.Area.Left)},{Number(e.Area.Top)}";
            if (e.Group == 1)
            {
                texts[key] = s.Text(TraitNames + e.Argument);
                continue;
            }
            texts[key] = s.Text(SkillNames + e.Argument);
            var level = m.SkillLevel((Skill)e.Argument);
            texts[$"{key}.level"] = Number(level);
            texts[$"{key}.meter"] = Number(Meter(m, e.Argument));
            pictures[$"{key}.box"] = [new("skillbox", 0)];
        }
    }

    // a skill's share of the way from its level's points to the next level's, in percent
    // orig: SkillMeter_ (pcskill.c), SkillAtLevel_ (pccreate.c); the base skill level (XSkillLevel_) and the points each level takes (100, then half as many again)
    private static int Meter(PartyMember m, int skill)
    {
        var level = m.BaseSkillLevel(skill);
        int Points(int at)
        {
            var (sum, step) = (0, 100);
            for (var i = 0; i < at; i++)
            {
                sum += step;
                step = 3 * step / 2;
            }
            return sum;
        }
        var (from, to) = (Points(level), Points(level + 1));
        return to > from ? (m.SkillPoints[skill] - from) * 100 / (to - from) : 0;
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Signed(int value) => (value < 0 ? "-" : "+") + Number(Math.Abs(value));

    // the original's printf texts (%s, %d, %c, %2d, %02d) filled in order
    internal static string Format(string format, params object[] values)
    {
        var text = new System.Text.StringBuilder();
        var next = 0;
        for (var i = 0; i < format.Length; i++)
        {
            if (format[i] != '%' || i + 1 >= format.Length)
            {
                text.Append(format[i]);
                continue;
            }
            var j = i + 1;
            while (j < format.Length && (char.IsDigit(format[j]) || format[j] == '-'))
            {
                j++;
            }
            if (j >= format.Length)
            {
                break;
            }
            if (format[j] == '%')
            {
                text.Append('%');
            }
            else if (next < values.Length)
            {
                var spec = format[(i + 1)..j];
                var value = Convert.ToString(values[next++], CultureInfo.InvariantCulture) ?? "";
                var width = spec.TrimStart('0', '-').Length > 0 ? int.Parse(spec.TrimStart('-'), CultureInfo.InvariantCulture) : 0;
                text.Append(spec.StartsWith('0') ? value.PadLeft(width, '0') : spec.StartsWith('-') ? value.PadRight(width) : value.PadLeft(width));
            }
            i = j;
        }
        return text.ToString();
    }
}
