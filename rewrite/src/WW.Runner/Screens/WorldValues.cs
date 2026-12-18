using WW.Core.Creatures;
using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Composition;
using WW.Core.Interface;
using WW.Core.World;
using WW.Runner.Walk;

namespace WW.Runner.Screens;

/// <summary>
/// What the world screen's panels show that its layout does not carry, read from the walk's state: each member's role
/// icon and armour, status icons, jewel, level mark, damage number, dead portrait and second bar (PCPartyBox_), and the steered member's parchment (its ready
/// mode's word, the readied item or spell: DrawReadyData_). Read only: the drawing reads these, no rule does, and no frame's hash sees them. The damage numbers
/// are the one state kept from frame to frame (the original's splatter queue).
/// </summary>
/// <param name="world">The walk's world.</param>
/// <param name="start">The game's start (its texts, item kinds and spells).</param>
/// <param name="special">A member's special operation (<c>gPCSpecOpMode</c>, the mode balls').</param>
// new: what PCPartyBox_, DrawPartyShield_, PlotStatusIcons_, CheckSplatter_ (d6pc.c) and DrawReadyData_ (d6spoke.c) read, handed to a host
public sealed partial class WorldValues(WalkWorld world, StartingGame start, Func<int, int> special)
{
    // the parchment's words (D6STRING: spokestr 5000 + n) and the use list's two labels
    private const int FightWord = 5023, MagicWord = 5024, UseWord = 5025, GiveWord = 5026, CarryWord = 5027, StealWord = 5028, SpecialWords = 5097,
        DisarmWord = 5108, MapWord = 5121, TradeWord = 5126, UseLabel = 5122, GiveLabel = 5123, SpellNames = 9000,
        BuyLabel = 5127, SellLabel = 5128, HardestWord = 5109, EasiestWord = 5112, NoChanceWord = 5113, ShipWord = 5007;
    private const int SpellMode = 0x10, UseMode = 0x11, FightMode = 0x15, GuardMode = 0x1E, UseAllMode = 0x1F, StealMode = 0x22, ShopMode = 0x23, InspectMode = 0x24,
        SpecialMode = 0x46, MapMode = 0x47;
    private const int WeaponHand = 0, Quiver = 4, BareHand = 0x38, Dead = 3;

    // the schools' names in the game's texts (string 2000 + school, as the creation's help names them)
    private const int SchoolNames = 2000;
    private const byte ShipKind = 0x40;   // the creature type's byte +0x131: a ship
    private static ReadOnlySpan<int> AfflictionOrder => [(int)Affliction.Paralyzed, (int)Affliction.Charmed, (int)Affliction.Insane, (int)Affliction.Calmed, (int)Affliction.Silenced, (int)Affliction.Blinded,
        (int)Affliction.PoisonStrength, (int)Affliction.Nauseous, (int)Affliction.Diseased, (int)Affliction.Cursed, (int)Affliction.Frightened];
    private readonly Dictionary<int, long> _splatterClock = [];

    /// <summary>The parchment's small map's value (an image, the map mode's).</summary>
    public const string ReadyMapValue = "ready.map";

    /// <summary>The record a level-up runs on for a member, null for none: the original's one record is raised at the level-up's start (its panel's mark goes).</summary>
    public Func<int, PartyMember?>? Rising { get; init; }

    /// <summary>The level's map file and its pictures, for the map mode's small map (none: its frame alone).</summary>
    public (Content.Maps.LevelMapFile? File, AutomapPictures? Pictures) Map { get; init; }

    // the map mode's small map: the radar set for the frame (on while a member of the member's row has a spirit eye) and its dots around the viewer
    // orig: D6ProcessAutomap_ (d6spoke.c); SpiritEyeStatus_ into g_bMapRadar, then jhpMap_ShowWizObjects_ (jhpmap.c)
    private Assets.TextureImage SmallMap(int member)
    {
        IReadOnlyList<Core.Automap.RadarDot> dots = [];
        if (world.Automap is { } map)
        {
            map.Radar = Core.Automap.MapRadar.On(member, world.World.Party, world.LexiconWorld.Row, world.Motion.SpiritEye);
            if (map.Radar)
            {
                dots = Core.Automap.MapRadar.Around(map, map.Viewer, ReadyMapValues.MapWidth, ReadyMapValues.MapHeight, world.World.Grid, world.Creatures, start.Props);
            }
        }
        return ReadyMapValues.Image(world.Automap, Map.File, Map.Pictures, world.Camera.Angles.Y, dots);
    }
    private long _clockMs;

    // the inspect mode's parchment: its word (spokestr 108), the box's name (a prop's) and how hard the trap looks to the member (spokestr 109 to 112 by its chance, 113 at none)
    // orig: DrawReadyData_ (d6spoke.c);: PlotScrollName_ of the prop's name at 352 in font 11, then font 10 at 409
    private string InspectWord(int member, Dictionary<string, string> texts, Dictionary<string, IReadOnlyList<PanelPicture>> pictures, Func<int, string> word)
    {
        var tag = new ObjectRef((uint)world.Controls.InspectTag[member]);
        if (tag.IsProp && start.Props.TryGetValue(tag.Index, out var prop))
        {
            texts["ready.kindName"] = prop.Name;
            // orig: DrawShadedDragIcon_ (d6spoke.c): the box's drag icon (the prop's word +0x1E) for a trap of a kind (gPCInspectTrap not 0)
            if (world.Controls.InspectTrap[member] != 0)
            {
                pictures["ready.icon"] = [new("drag", prop.DragIcon)];
            }
        }
        var chance = world.Items.Rules.DisarmChance(member, world.Controls.InspectLevel[member]);
        // orig: DrawReadyData_ (d6spoke.c); its format ("* %s *"), drawn in font 10 centred on column 50
        texts["ready.difficulty"] = "* " + word(chance <= 0 ? NoChanceWord : Math.Clamp(EasiestWord - chance / 25, HardestWord, EasiestWord)) + " *";
        return word(DisarmWord);
    }

    /// <summary>A member's panel values with the frame's time (the damage number's age).</summary>
    // orig: PCPartyBox_, DrawPartyShield_, PlotStatusIcons_, GetDeadPortraitNum_ (d6pc.c); the fields they read
    public MemberPanel Member(MemberPanel panel, int slot, long clockMs)
    {
        _clockMs = clockMs;
        var c = world.Creatures[slot];
        var pc = Rising?.Invoke(slot) ?? world.Inventory.Members[slot];
        var texts = new Dictionary<string, string>();
        var pictures = new Dictionary<string, IReadOnlyList<PanelPicture>>();
        if (pc is not null)
        {
            pictures["role"] = [new("role", pc.ClassCode)];
            texts["armour"] = pc.ArmorClass.ToString(System.Globalization.CultureInfo.InvariantCulture);
            pictures["jewel"] = [new("jewel", pc.Group)];
            if (pc.Experience >= pc.NextLevelExperience && pc.NextLevelExperience > 0)
            {
                pictures["levelUp"] = [new("levelup", 0)];
            }
        }
        var life = world.Inventory.Members[slot]?.Petrified ?? 0;
        pictures["status"] = Status(c, life);
        if (Splatter(slot) is { } damage)
        {
            texts["damage"] = damage.ToString(System.Globalization.CultureInfo.InvariantCulture);
            pictures["damage"] = [new("splatter", 0)];
        }
        var (now, most, school) = SecondBar(slot, c, pc);
        return panel with
        {
            SecondBar = now, SecondBarMost = most, SecondBarSchool = school < 0 ? null : start.Texts?.Strings.Text(SchoolNames + school) ?? $"school {school}",
            DeadPortrait = life >= Dead && pc is not null ? DeadPortrait(pc) : -1,
            Values = new PanelValues { Texts = texts, Pictures = pictures },
        };
    }

    /// <summary>The steered member's parchment: its ready mode's word and what the mode readies (an item's icon, name and count; a spell's name and casts).</summary>
    /// <remarks>
    /// With the pointer's <paramref name="target"/> (gTargetId), its name, health and state at the pointer; with a member under the pointer on the party panel
    /// (<paramref name="roster"/>), its tag instead.
    /// </remarks>
    // orig: DrawReadyData_ (d6spoke.c); as the original behaves: the word in font 8 at row 340 centred on column 50, the name at 352, the icon at 366, the count in
    // font 2 at 383, the spell's casts in font 1 at 394, the use list's two labels at 409
    public PanelValues Parchment(int member, uint target = 0, Core.Screens.TrapRequest? trap = null, RosterTag? roster = null)
    {
        var texts = new Dictionary<string, string>();
        var pictures = new Dictionary<string, IReadOnlyList<PanelPicture>>();
        var images = new Dictionary<string, Assets.TextureImage>();
        Names(target, roster, texts);
        Veils(images);
        var pc = world.Inventory.Members[member];
        var mode = world.Controls.Modes[member];
        var data = world.Controls.Data[member];
        string Word(int id) => start.Texts is { } t ? t.Strings.Text(id) : "";
        if (start.Texts is { } tags)
        {
            TagValues.AddModes(tags.Strings, special(member), texts);
        }
        texts["ready.word"] = ReadyWord(member, mode, texts, pictures, Word);
        // the dialog's speakers: the party's members (the talk's input line); the window's lines carry their own colours
        DialogSpeakers.Add(texts, start.Texts?.MemberNames.OfType<string>() ?? []);
        TrapPanel.Add(trap, start.Texts?.Strings, texts, pictures);
        switch (mode)
        {
            case FightMode when pc is not null:
            {
                // the weapon in hand (not the bare hand's slot 0x38); a bow shows its ammunition
                var slot = pc.Ready[WeaponHand];
                if (slot == BareHand)
                {
                    break;
                }
                if (slot >= 0 && Kind(pc.Items[slot].Id) is { WeaponKind: ItemKind.Bow } && pc.Ready[Quiver] >= 0)
                {
                    slot = pc.Ready[Quiver];
                }
                Item(pc, slot, texts, pictures, kindName: false);
                break;
            }
            case UseMode or UseAllMode when pc is not null:
                Item(pc, data, texts, pictures, kindName: false);
                // the use list's two labels, the chosen one in the bold font (pc +0x275F: 0 the usable items, else all)
                texts[pc.UseListKind == 0 ? "ready.use.on" : "ready.use.off"] = Word(UseLabel);
                texts[pc.UseListKind == 0 ? "ready.give.off" : "ready.give.on"] = Word(GiveLabel);
                break;
            case MapMode when world.Fight.Book.ReplyOpen[member] == 0:
                images[ReadyMapValue] = SmallMap(member);
                break;
            case ShopMode when pc is not null:
                ShopParchment(member, pc, texts, pictures, Word);
                break;
            case StealMode when pc is not null && world.Controls.StealTime[member] > 0:
                Stolen(member, pc, texts, pictures);
                break;
            case SpellMode when data >= 0 && data < start.Spells.Count && pc is not null:
            {
                var spell = start.Spells[data];
                texts[spell.Targeting != 0 ? "ready.kindName" : "ready.name"] = Word(SpellNames + spell.Id - 1);
                if (spell.School >= 0 && spell.ManaCost > 0)
                {
                    texts["ready.casts"] = (pc.Mana[spell.School] / spell.ManaCost).ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
                break;
            }
        }
        Talk(member, mode, texts, pictures, Word);
        return new PanelValues { Texts = texts, Pictures = pictures, Images = images };
    }

    // a reply waiting for the member, or its talk mode: the parchment is painted again (its ready data gone) with the list's header, REPLY (spokestr 120)
    // or TALK (119), and the talk's input line on the info bar shows the member's name and the word picked or typed, with the blinking cursor
    // orig: MovementLoop_, ReplyReq_, LexiReq_ (d6spoke.c); PCReply[pcn][0] or ready mode 33, gMainLeft copied over the parchment
    // orig: SetReplyButts_, SetLexiButts_ (npc.c); the header in font 8 centred on column 50 at row 338
    // orig: DrawLexiWord_, DrawReplyWord_, DisplayTalkInput_ (npc.c); "|NAME: text" in font 12 at (147, 458), the name
    // and its colon in dialog colour 10, the text in 1; a typed text keeps its end that fits 272 less the name's width less 18 (Font_RevStrMax_); the
    // cursor (character 127) after it every other 200 ms (its phase is the clock's here)
    private void Talk(int member, int mode, Dictionary<string, string> texts, Dictionary<string, IReadOnlyList<PanelPicture>> pictures, Func<int, string> word)
    {
        const int ReplyWord = 5120, TalkWord = 5119, InputRoom = 272 - 18, CursorMs = 200;
        var reply = world.Npcs.Replies is { } r && r.Member == member;
        if (!reply && mode != Core.Screens.ModeBalls.TalkMode)
        {
            return;
        }
        foreach (var key in texts.Keys.Concat(pictures.Keys).Where(k => k.StartsWith("ready.", StringComparison.Ordinal)).ToList())
        {
            texts.Remove(key);
            pictures.Remove(key);
        }
        texts[TalkHeader] = word(reply ? ReplyWord : TalkWord);
        var name = start.Texts is { } t && member < t.MemberNames.Count && t.MemberNames[member] is { } n ? n : "";
        var lexicon = world.Lexicon;
        var said = "";
        if (!reply && lexicon.Selected[member] != Core.Screens.MemberLexicon.None)
        {
            said = System.Text.Encoding.Latin1.GetString(lexicon.Text(lexicon.Selected[member]));
        }
        else if (!reply && lexicon.Typed.Count > 0)
        {
            said = System.Text.Encoding.Latin1.GetString([.. lexicon.Typed]);
            var room = InputRoom - (start.Texts?.DialogFont.StrWidth(name) ?? 0);
            while (said.Length > 0 && start.Texts is { } f && f.DialogFont.StrWidth(said) > room)
            {
                said = said[1..];
            }
        }
        texts[TalkInput] = $"{name}: {said}" + ((_clockMs / CursorMs) % 2 == 0 ? "\u007f" : "");
    }

    /// <summary>The talk list's header on the parchment (TALK or REPLY) and the talk's input line on the info bar.</summary>
    public const string TalkHeader = "talk.header", TalkInput = "talk.input";

    // over each member's portrait in the right column, by its place: the white veil while it is busy (an action or its recovery running) and the
    // air it has lost under water, filled up from the portrait's bottom (named "veil:place" and "air:place", 51 x 56 each at the box's (0x11, 0x14), see-through elsewhere)
    // orig: PCUpdateCheck_ (d6pc.c), PCPartyBox_ (d6pc.c)
    // gPartyF: phaseClock not 0, or the action word (+0x108) not 0, 1 or 16; drawn by D6_Canvas_WhiteArea16_ (half way to white) and an outline in 0xBF
    // while the life state is below 3; the air: 56 less 56 x air / most air rows of colour 0x38A from the bottom
    private void Veils(Dictionary<string, Assets.TextureImage> images)
    {
        const int Width = 51, Height = 56, Walking = 1, Idle = 0, Ready = 16;
        for (var place = 0; place < world.World.Party.Count; place++)
        {
            var slot = world.World.Party[place];
            var c = world.Creatures[slot];
            if (world.Inventory.Members[slot]?.Petrified >= Dead)
            {
                continue;
            }
            if (c.PhaseClock != 0 || c.Action is not (Idle or Walking or Ready))
            {
                images[$"veil:{place}"] = _veil ??= Veil(Width, Height);
            }
            if (c.AirMax > 0 && c.Air < c.AirMax)
            {
                var rest = Height - Math.Clamp(Height * Math.Max(0, c.Air) / c.AirMax, 0, Height);
                if (rest > 0)
                {
                    images[$"air:{place}"] = Air(Width, Height, rest);
                }
            }
        }
    }

    private Assets.TextureImage? _veil;
    private readonly Dictionary<int, Assets.TextureImage> _air = [];

    // half way to white inside, the 0xBF outline (black) on the edge
    private static Assets.TextureImage Veil(int width, int height)
    {
        var rgba = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var edge = x == 0 || y == 0 || x == width - 1 || y == height - 1;
                var at = ((y * width) + x) * 4;
                (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]) = edge ? ((byte)0, (byte)0, (byte)0, (byte)255) : ((byte)255, (byte)255, (byte)255, (byte)128);
            }
        }
        return new Assets.TextureImage(width, height, rgba);
    }

    // the lost air's rows at the bottom in 0x38A (5-6-5: 0, 112, 80)
    private Assets.TextureImage Air(int width, int height, int rest)
    {
        if (!_air.TryGetValue(rest, out var image))
        {
            var rgba = new byte[width * height * 4];
            for (var y = height - rest; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var at = ((y * width) + x) * 4;
                    (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]) = (0, 112, 80, 255);
                }
            }
            image = new Assets.TextureImage(width, height, rgba);
            _air[rest] = image;
        }
        return image;
    }

    // the name of what the pointer is on, in capitals, and for a creature or member its health (the bar's width by its most hit points, the fill by
    // its hit points, the third it is in) and its state (DEAD, STONE, PARALYZED, ASLEEP: spokestr 8 to 11)
    // orig: DrawTargetName_ (d6spoke.c)
    // the name by the tag's kind, first match: a ship's part (spokestr 7), a creature (MyName_; none for a ship's creature), an item (its kind's name, +0x16), a prop
    // (its type's name, shown for a type with the name bit +0x20 & 4), a BSP entity (GetBspEntityName_: none where the name is empty)
    // orig: DrawTargetName_ (d6spoke.c); a creature whose type's byte +0x131 has 0x40 (a ship) takes the no-target path: no name, no bar
    private void Target(uint target, Dictionary<string, string> texts)
    {
        var tag = new ObjectRef(target);
        if ((target & ObjectRef.ShipPartTag) != 0)
        {
            texts["target.name"] = Word(ShipWord).ToUpperInvariant();
        }
        else if (tag.IsCreature)
        {
            if (tag.Index < world.Creatures.Count && (world.Creatures[tag.Index].Type?.KindFlags & ShipKind) is null or 0
                && CreatureName(tag.Index) is { Length: > 0 } name)
            {
                CreatureLines("target", world.Creatures[tag.Index], name, texts);
            }
        }
        else if (NameOfOther(tag, target) is { Length: > 0 } other)
        {
            texts["target.name"] = other.ToUpperInvariant();
        }
    }

    private string Word(int id) => start.Texts is { } t ? t.Strings.Text(id) : "";

    private string? CreatureName(int slot)
    {
        var c = world.Creatures[slot];
        return slot < start.Texts?.MemberNames.Count ? start.Texts.MemberNames[slot] : c.HasTemplate && start.Texts is { } t && t.TemplateNames.TryGetValue(c.Kind, out var n) ? n : null;
    }

    // an item's, a prop's or a BSP entity's name
    private string NameOfOther(ObjectRef tag, uint target)
    {
        if (tag.IsItem)
        {
            return world.ItemObjects.Body(tag.Index) is { } body ? NameOf(world.ItemObjects.KindOf(body)) : "";
        }
        if (tag.IsProp)
        {
            return start.Props.TryGetValue(tag.Index, out var prop) && (prop.Kind & PointerRules.NamedProp) != 0 ? prop.Name : "";
        }
        return (target & ObjectRef.EntityTag) != 0 ? BspEntityName.Of(start.EntityNames, start.Spoke, BspEntityName.KeyOf(target)) : "";
    }

    // the name line: a member's tag on the party panel, else the target's name at the pointer (MovementLoop_ draws one or the other: gTagFlag)
    private void Names(uint target, RosterTag? roster, Dictionary<string, string> texts)
    {
        if (roster is { } tag)
        {
            Roster(tag, texts);
        }
        else
        {
            Target(target, texts);
        }
    }

    // a creature's name in capitals, its health bar (the bar's width by its most hit points, the fill by its hit points, the third it is in) and its state
    // (DEAD, STONE, PARALYZED, ASLEEP: spokestr 8 to 11), under the values' prefix
    // orig: DrawTargetName_, DrawRosterTargetName_ (d6spoke.c); the same lines in both
    private void CreatureLines(string prefix, Core.Physics.Creature c, string name, Dictionary<string, string> texts)
    {
        const int DeadWord = 5008, StoneWord = 5009, ParalyzedWord = 5010, AsleepWord = 5011;
        const int NarrowestBar = 12, WidestBar = 50, BarPerHitPoints = 4;
        texts[prefix + ".name"] = name.ToUpperInvariant();
        var most = c.MaxHitPoints == 0 ? 1 : c.MaxHitPoints;
        var width = Math.Clamp(most / BarPerHitPoints, NarrowestBar, WidestBar);
        var now = c.HitPoints;
        var filled = Math.Clamp(width * now / most, now > 0 ? 1 : 0, width);
        var third = most / 3;
        texts[prefix + ".width"] = width.ToString(System.Globalization.CultureInfo.InvariantCulture);
        texts[prefix + ".filled"] = filled.ToString(System.Globalization.CultureInfo.InvariantCulture);
        texts[prefix + ".third"] = now > 2 * third ? "high" : now > third ? "middle" : "low";
        var state = c.DeathState >= DeathStates.Dead ? Word(DeadWord) : c.DeathState == DeathStates.Stone ? Word(StoneWord) : c.Afflictions[Affliction.Paralyzed] != 0 ? Word(ParalyzedWord)
            : c.Afflictions[Affliction.Asleep] != 0 ? Word(AsleepWord) : "";
        if (state.Length > 0)
        {
            texts[prefix + ".state"] = state;
        }
    }

    // the tag of a member on the party panel: the creature's lines, its hit points where it has no state ("%d%c%d" with '/'), and the help line
    // orig: DrawRosterTargetName_ (d6spoke.c); MyName_ and UpperAllName_, the state or sprintf_ of +0x1FA and +0x1FC, spokestr 159 to 161
    private void Roster(RosterTag tag, Dictionary<string, string> texts)
    {
        const int OverrideKeyWord = 5159, SelectWord = 5160, ReviewWord = 5161;
        var c = world.Creatures[tag.Member];
        var name = tag.Member < start.Texts?.MemberNames.Count ? start.Texts.MemberNames[tag.Member] : null;
        if (name is not { Length: > 0 })
        {
            return;
        }
        CreatureLines("roster", c, name, texts);
        texts.TryAdd("roster.state", $"{c.HitPoints}/{c.MaxHitPoints}");
        var hint = tag.Hint switch { RosterHint.OverrideKey => OverrideKeyWord, RosterHint.Select => SelectWord, RosterHint.Review => ReviewWord, _ => 0 };
        if (hint != 0 && start.Texts is { } t)
        {
            texts["roster.hint"] = t.Strings.Text(hint);
            texts["roster.hint.colour"] = tag.Hint == RosterHint.OverrideKey ? "low" : "text";
        }
    }

    // an item's icon, name and count (DrawShadedItemIcon_, ItemName_, the count of a stack); the name in font 11 when its spell is a kind one
    // orig: DrawReadyData_ (d6spoke.c), ItemName_ (combat.c); as the original behaves: the fight and use modes name the slot by ItemName_
    // with the member, so an item neither identified nor unique shows the kind's unknown name (+0x16), as the fight lines do
    private void Item(PartyMember pc, int slot, Dictionary<string, string> texts, Dictionary<string, IReadOnlyList<PanelPicture>> pictures, bool kindName)
    {
        if ((uint)slot >= (uint)pc.Items.Length || pc.Items[slot] is not { Id: > 0 } item || Kind(item.Id) is not { } kind)
        {
            return;
        }
        pictures["ready.icon"] = [new("item", kind.Icon)];
        var kindSpell = item.Spell > 0 && ItemSpellRow(item.Spell) is >= 0 and var row && row < start.Spells.Count && start.Spells[row].Targeting != 0;
        var shown = WW.Core.Items.ItemNames.OfSlot(pc, slot);
        texts[kindName || kindSpell ? "ready.kindName" : "ready.name"] = System.Text.Encoding.Latin1.GetString(WW.Core.Items.ItemNames.Text(shown, kind, item));
        if ((kind.Flags & ItemKind.Stacks) != 0)
        {
            texts["ready.count"] = item.Charges.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    // the entry the shop list shows: its icon, name and price (a stock entry bought, or a pack item sold)
    // orig: DrawReadyData_ (d6spoke.c): a sold item's name by ItemName_ and its price by GetNPCSellItemPrice_; a bought one's by the
    // record's +0x16 name and the stock's price, a haggler's discount taken; the price in font 2 under the icon
    private void ShopParchment(int member, PartyMember pc, Dictionary<string, string> texts, Dictionary<string, IReadOnlyList<PanelPicture>> pictures, Func<int, string> word)
    {
        // the trade's two labels where the use list's are (spokestr 127 "Buy" at column 19, 128 "Sell" at 56, row 409, font 11), the chosen one in bold
        var selling = world.Npcs.TradeList.ListKind(member) != 0;
        texts[selling ? "ready.use.off" : "ready.use.on"] = word(BuyLabel);
        texts[selling ? "ready.give.on" : "ready.give.off"] = word(SellLabel);
        ShopItem(member, pc, selling, texts, pictures);
    }

    private void ShopItem(int member, PartyMember pc, bool selling, Dictionary<string, string> texts, Dictionary<string, IReadOnlyList<PanelPicture>> pictures)
    {
        var list = world.Npcs.TradeList;
        if (list.Count == 0 || list.Picked < 0 || world.Creatures[list.Npc] is not { Mind: { } mind } npc)
        {
            return;
        }
        int kindId, price;
        if (selling)
        {
            if ((uint)list.Picked >= (uint)pc.Items.Length || pc.Items[list.Picked].Id <= 0)
            {
                return;
            }
            kindId = pc.Items[list.Picked].Id;
            price = world.Npcs.Trade.SellPrice(mind, member, list.Picked);
            texts["ready.name"] = System.Text.Encoding.Latin1.GetString(WW.Core.Items.ItemNames.Text(WW.Core.Items.ItemNames.OfInstance(pc.Items[list.Picked], true), Kind(kindId)!, pc.Items[list.Picked]));
        }
        else
        {
            kindId = npc.NpcStock[list.Picked];
            if (kindId <= 0)
            {
                return;
            }
            price = world.Npcs.Trade.BuyPrice(npc, member, list.Picked);
            texts["ready.name"] = System.Text.Encoding.Latin1.GetString(Kind(kindId)!.UnknownName).Split('\0')[0];
        }
        if (Kind(kindId) is { } kind)
        {
            pictures["ready.icon"] = [new("item", kind.Icon)];
        }
        // orig: DrawReadyData_ (d6spoke.c); its format ("$%d")
        texts["ready.count"] = "$" + price.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private int ItemSpellRow(int id)
    {
        for (var row = 0; row < start.Spells.Count; row++)
        {
            if (start.Spells[row].Id == id)
            {
                return row;
            }
        }
        return -1;
    }

    // an item kind's name, as the sheet names it (WalkSheet)
    private string NameOf(int kind) => start.Texts?.KindNames is { } names && (uint)kind < (uint)names.Count ? names[kind] : "";

    private ItemKind? Kind(int id) => (uint)id < (uint)start.ItemKinds.Count ? start.ItemKinds[id] : null;

    // the status icons in the original's order: the life state's (static), the afflictions' in a fixed order, then the enchantments (a flier's or a hidden one's
    // first, then each kind once)
    // orig: PlotStatusIcons_ (d6pc.c)
    // as the original behaves: gStatusIcon[state] for 0 < state < 6, gAffliIcon[k] for the words at gMonster +0x214 in the order of
    // the table after gSplatter, gEnchantIcon[3] for gMonster +0xC bits 0x80 or 0x400, gEnchantIcon[kind] for each kind of gMonster +0x13A once; nine at most
    internal static IReadOnlyList<PanelPicture> Status(Core.Physics.Creature c, short life)
    {
        var list = new List<PanelPicture>();
        if (life is > 0 and < 6)
        {
            list.Add(new("static", life));
        }
        foreach (var k in AfflictionOrder)
        {
            if (c.Afflictions[k] > 0)
            {
                list.Add(new("afflic", k));
            }
        }
        if (((uint)c.Flags & 0x480) != 0)
        {
            list.Add(new("enchic", 3));
        }
        var seen = new HashSet<int>();
        for (var i = 0; i < c.EnchantCount && i < c.EnchantKinds.Length; i++)
        {
            if (seen.Add(c.EnchantKinds[i]))
            {
                list.Add(new("enchic", c.EnchantKinds[i]));
            }
        }
        return list;
    }

    // the dead portrait: 8 for a member in its other shape, else by its race
    // orig: GetDeadPortraitNum_ (d6pc.c); as the original behaves: pc +0x2762 == 1 gives 8; the race word +0x1A: 0 and 1 give 0, 2 and 3 give 1, 4 to 9 give 2 to 7
    internal static int DeadPortrait(PartyMember pc) => pc.WisdomTest == 1 ? 8 : pc.Race switch
    {
        0 or 1 => 0,
        2 or 3 => 1,
        >= 4 and <= 9 => pc.Race - 2,
        _ => 0,
    };

    // the second bar: the readied spell's school's points while the ready mode is the sorcery's, else the stamina (the fatigue limit less the fatigue); the
    // school, -1 for the stamina
    // orig: PCPartyBox_ (d6pc.c);: the word at pc +0x102 less the word at gMonster +0x200, over pc +0x102
    // mode 16 with a spell:
    // the school's points (+0x1D8 + 2s) over its most (+0x1E4 + 2s)
    private (int Now, int Most, int School) SecondBar(int slot, Core.Physics.Creature c, PartyMember? pc)
    {
        if (pc is null)
        {
            return (1, 1, -1);
        }
        var data = world.Controls.Data[slot];
        if (world.Controls.Modes[slot] == SpellMode && data >= 0 && data < start.Spells.Count && start.Spells[data].School is >= 0 and var school
            && pc.MaxMana[school] > 0)
        {
            return (pc.Mana[school], pc.MaxMana[school], school);
        }
        return pc.FatigueLimit > 0 ? (Math.Max(0, pc.FatigueLimit - c.Fatigue), pc.FatigueLimit, -1) : (0, 1, -1);
    }

    // the damage number over a member's picture: the first of the blows' amounts the fight queued (AddSplatter_), its time counted down by the frames drawn
    // orig: CheckSplatter_ (d6pc.c): called by the member's box each frame it draws
    private int? Splatter(int slot)
    {
        var elapsed = _splatterClock.TryGetValue(slot, out var last) ? (int)Math.Clamp(_clockMs - last, 0, SplatterQueue.ShownMs) : 0;
        _splatterClock[slot] = _clockMs;
        return world.FightSeams.Splatters.Check(slot, elapsed);
    }
}

/// <summary>The member under the pointer on the party panel and its help line, for its tag.</summary>
/// <param name="Member">The member.</param>
/// <param name="Hint">The help line under its name.</param>
// new: what DrawRosterTargetName_ (d6spoke.c) is given and chose, for the panel's values
public readonly record struct RosterTag(int Member, RosterHint Hint);
