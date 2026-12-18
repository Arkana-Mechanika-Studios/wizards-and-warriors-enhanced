namespace WW.Core.RuleSets;

/// <summary>
/// The rules register: every switch (<see cref="All"/>) and every row without one (<see cref="Notes"/>), the one source of the switch set, of a save's rules
/// record and of the generated lists.
/// A switch the code asks nowhere yet is listed as to do. The rows come from the user's decisions of 2026-12-08 ("Decisions on single
/// bugs") and the final bug list.
/// </summary>
// new: not in the original; the switch table of release 1.0
public static class RuleSwitches
{
    private const string User = "user, 2026-12-08", Policy = "data-protecting by the policy (planned.md, 2026-12-08)", Approved = "approved (user, 2026-12-08)",
        ApprovedAfterRun = "approved, after a run confirms it (user, 2026-12-08)", User9 = "user, 2026-12-09",
        Addition11 = "our 1.1 addition, Fixed only (user, 2026-12-10)", User10 = "user, 2026-12-10: an original flaw, not the design",
        Audit = "by the rules: every collected bug is fixed (user, 2026-12-08)",
        ModSlips = "user, 2026-12-09: a mod's own slips are guarded in Fixed and played exactly in Classic (planned.md, \"Mods\")";

    // ---- data-protecting: on in Classic and Fixed ----

    /// <summary>H-11: the Pyramid of Cet's teleporter after the game is won.</summary>
    public static readonly RuleSwitch PyramidTeleporterAfterWin = new("H-11", "The Pyramid of Cet's teleporter stays on after the game is won", RuleKind.DataProtecting,
        "a party that goes back into the Pyramid after the end is thrown out or trapped (the v1.0 patch's level-12 exception is not carried)",
        "on level 12, once the game is won, trigger 89 and bound area 52 are disarmed, as the patched game does", User);

    /// <summary>H-13: the enchantments are not removed on the return to town.</summary>
    public static readonly RuleSwitch EnchantmentsEndInTown = new("H-13", "Enchantments are not removed on the return to town", RuleKind.DataProtecting,
        "Toughen's extra hit points come back to town above the maximum and stay until a heal",
        "the return to town removes every enchantment, as the patched game does", User);

    /// <summary>1.1.21g: a pouch an NPC gives goes into the fist's slot.</summary>
    public static readonly RuleSwitch PouchFromNpcToPack = new("1.1.21g", "A pouch given by an NPC goes into the fist's slot", RuleKind.DataProtecting,
        "the pouch never shows in the pack and is lost at the next change of equipment",
        "the pouch goes into a free pack slot", Policy);

    /// <summary>1.2.5: the spell memory's step loop never ends.</summary>
    public static readonly RuleSwitch SpellMemoryStepEnds = new("1.2.5", "The spell memory's step loop never ends", RuleKind.DataProtecting,
        "a memory whose first entry is empty, with spells behind it and no mana for any, hangs the game",
        "the step stops after five turns", Policy);

    /// <summary>D-S2: the Stout Mines' guard never lets a party in again after it left the mines another way (S2, "the guard keeps the writ", was refuted by a run).</summary>
    public static readonly RuleSwitch StoutMinesReentry = new("D-S2", "The Stout Mines' guard keeps out a party that left the mines another way", RuleKind.DataProtecting,
        "world state 3,30 still says the party is inside: the writ put in the level-3 drawer comes back with \"Some 'o yer friends are still outside...\" for good",
        "the writ put in the level-3 drawer clears 3,30 (a party at that drawer is outside), so the guard lets the party in again", User);

    /// <summary>8.2: Torin keeps every Dragon Arrow.</summary>
    public static readonly RuleSwitch TorinKeepsNoDragonArrow = new("8.2", "Torin keeps every Dragon Arrow and his stock fills", RuleKind.DataProtecting,
        "later arrows are refused and the quest is stuck",
        "Torin takes a Dragon Arrow even with his stock full (in its last entry), so every member can hand theirs in", User);

    /// <summary>Q12: only one Samurai Baton per game.</summary>
    public static readonly RuleSwitch SamuraiBatonReturned = new("Q12", "Only one Samurai Baton per game", RuleKind.DataProtecting,
        "the guildmaster takes the only baton, so a second Samurai can never finish the role's quest",
        "the guildmaster leaves the baton with the new Samurai after the promotion, so it can be handed on", User);

    /// <summary>S3: a shop won't sell back a class-restricted quest item (a quest made impossible for good: data-protecting).</summary>
    public static readonly RuleSwitch BoundItemsSoldToAll = new("S3", "A shop won't sell back a class-restricted quest item", RuleKind.DataProtecting,
        "a quest item sold by mistake cannot be bought back when the member's class may not use it (the Ring of Saints), and the quest cannot be finished",
        "a quest item (a kind the scripts take or wait for, or the kind's quest mark) can be bought back by any member", User9);

    // ---- gameplay: Fixed only ----

    /// <summary>1.1.18c: trap kind 2 always casts spell 93.</summary>
    public static readonly RuleSwitch TrapKindTwoByLevel = new("1.1.18c", "Trap kind 2 always casts spell 93", RuleKind.Gameplay,
        "every trap of kind 2 casts spell 93: the spell is chosen by the trap's power, which is negative there",
        "the spell follows the trap's level, as the code meant: below 4 spell 93, 4 to 8 spell 98, 9 and up spell 102", User);

    /// <summary>1.1.16: ally spell 84 needs a target both lying down and alive.</summary>
    public static readonly RuleSwitch AllySpell84Target = new("1.1.16", "Ally spell 84 needs a target both lying down and alive", RuleKind.Gameplay,
        "allied creatures never cast that spell", "allies cast it on a fallen companion", Approved);

    /// <summary>1.1.21h: a temple rebirth always costs a point of ability 5.</summary>
    public static readonly RuleSwitch RebirthLossTested = new("1.1.21h", "A temple rebirth always costs a point of ability 5", RuleKind.Gameplay,
        "the fifth ability's loss skips the random test the others take", "the fifth ability takes the same test as the others", Approved);

    /// <summary>1.5.3: a load restarts every NPC's script.</summary>
    public static readonly RuleSwitch NpcScriptsResumeAfterLoad = new("1.5.3", "A load restarts every NPC's script", RuleKind.Gameplay,
        "NPCs stand still or start their errands again after a load", "the saved queue (the save holds it) is restored", Approved);

    /// <summary>1.5.4: a raft or ship takes another creature's bump.</summary>
    public static readonly RuleSwitch BoatsTakeOwnBumpsOnly = new("1.5.4", "A raft or ship takes another creature's bump", RuleKind.Gameplay,
        "the boat jerks at a bump far away", "a boat takes only its own bumps", Approved);

    /// <summary>8.4: Medkawa walks again after every talk.</summary>
    public static readonly RuleSwitch MedkawaStaysAfterTalk = new("8.4", "Medkawa walks again after every talk", RuleKind.Gameplay,
        "the NPC runs about after each talk", "the NPC stays where the talk left him", Approved);

    /// <summary>8.10: several levels before a guild visit give one round of training.</summary>
    public static readonly RuleSwitch UntrainedLevelsCounted = new("8.10", "Several levels before a guild visit give one round of training", RuleKind.Gameplay,
        "the training of every level but one is lost", "each untrained level is counted and trained at the guild (new save data)", Approved);

    /// <summary>8.11a: the level-up screen has no Back.</summary>
    public static readonly RuleSwitch LevelUpBack = new("8.11a", "The level-up screen has no Back", RuleKind.Gameplay,
        "a misclick on the level-up cannot be undone", "Back undoes the player's choices on that level; it never rolls again", User);

    /// <summary>P-steal: the steal parchment names a stolen item that left its slot by its own kind, not by the entry now in the slot.</summary>
    public static readonly RuleSwitch StolenNameOwnEntry = new("P-steal", "The steal parchment names a stolen item that left its slot after another item",
        RuleKind.Text,
        "after a theft the parchment names the item by whatever entry now sits in the slot it landed in, so another item's state or own name can show",
        "once the stolen item has left its slot, the parchment shows its kind's unknown name, never another item's", User9);

    /// <summary>171: a building's greeting repeats at every member switch.</summary>
    public static readonly RuleSwitch GreetingsOncePerVisit = new("171", "A building's greeting and reminders repeat at every member switch", RuleKind.Gameplay,
        "the guildmaster's script starts again for each member steered, so the opening lines and every open quest's reminder are said again, input blocked meanwhile",
        "during one visit a line already said to that member is not said again, and the opening greeting is said once (the script still runs: quest checks and rewards happen)",
        User9);

    /// <summary>8.11b: the world runs while a member levels up.</summary>
    public static readonly RuleSwitch WorldPausesForLevelUp = new("8.11b", "The world runs while a member levels up", RuleKind.Gameplay,
        "creatures attack during the level-up", "the world waits while the level-up is open", Approved);

    /// <summary>8.19a: horses carry the party up ladders.</summary>
    public static readonly RuleSwitch HorsesStayOffLadders = new("8.19a", "Horses carry the party up ladders", RuleKind.Gameplay,
        "riders climb ladders on horseback", "a rider cannot climb a ladder", ApprovedAfterRun);

    /// <summary>8.19b-ships, G20, Q17: a ship caught on another ship's or a wreck's outline is stuck, and the party cannot go ashore from it: a soft lock,
    /// so the fix is on in both modes.</summary>
    public static readonly RuleSwitch CaughtShipsGoFree = new("8.19b-ships", "A ship caught on another ship or a wreck is stuck for good", RuleKind.DataProtecting,
        "a ship whose outline already cuts into another's (the Marooned Shipwreck by Talrik's camp) can neither sail nor turn, and \"Going ashore...\" leaves the party aboard",
        "a ship already caught on another's outline can sail and turn off it", "a soft lock, fixed in both modes (user's rule, 2026-12-09)");


    /// <summary>X1: sell to an NPC and buy back cheaper.</summary>
    public static readonly RuleSwitch NoResaleBelowPrice = new("X1", "Selling to an NPC and buying back makes money", RuleKind.Gameplay,
        "with the Merchant trait an NPC sells an item back below what it paid for it",
        "an NPC never sells an item back below what it paid", User);

    /// <summary>X2: shop and guild items sell for more than they cost.</summary>
    public static readonly RuleSwitch SaleCountsAddedEnchantments = new("X2", "Shop and guild items sell for more than they cost", RuleKind.Gameplay,
        "the sale price counts the kind's own resistances, heft and regeneration as added enchantments",
        "the sale price counts only added enchantments: resistances, heft and regeneration less the kind's own (one shop run first)", User);

    /// <summary>X3: quest items bought back from NPCs.</summary>
    public static readonly RuleSwitch QuestItemsNotResold = new("X3", "Quest items can be bought back from NPCs", RuleKind.Gameplay,
        "an NPC resells an item it received for a quest (the Dragon Arrow, dragon ore for more Dragon Plates)",
        "an NPC never resells a quest item it was given (one a script takes or waits for); other gifts are resold as in the original", User);

    /// <summary>X4: the Golden Lamp gives more wishes when dropped and picked up.</summary>
    public static readonly RuleSwitch LampWishesStayWithLamp = new("X4", "The Golden Lamp gives more wishes when dropped and picked up", RuleKind.Gameplay,
        "the Genie's count of three wishes is lost with a lamp put on the ground", "the wish count stays with the lamp", User);

    /// <summary>X7: summoned creatures carry loot.</summary>
    public static readonly RuleSwitch SummonedCarryNoLoot = new("X7", "Summoned creatures carry loot", RuleKind.Gameplay,
        "a summoned creature gets loot like any other, which can be stolen (stat ankhs)", "summoned creatures carry no loot", User);

    /// <summary>X1b: a poor NPC pays its purse and a tenth of the rest from nothing.</summary>
    public static readonly RuleSwitch PoorNpcPaysItsPurse = new("X1b", "A poor NPC pays more than its purse", RuleKind.Gameplay,
        "an NPC short of money pays its purse and a tenth of the rest, and its purse stops at 0, so the tenth is money from nothing",
        "an NPC pays at most what its purse holds", Audit);

    /// <summary>G26c, G26d: an item sold to a shop and bought back is fresh.</summary>
    public static readonly RuleSwitch ShopsKeepTheUsedMark = new("G26c", "An item sold to a shop and bought back is fresh", RuleKind.Gameplay,
        "a shop keeps only the kind, so an item that was invoked comes back able to teach again (the Amulet of Holding's Strength, again and again)",
        "a shop keeps an invoked item apart with its mark, and it comes back invoked", User);

    /// <summary>X6: the Evil Eye comes back fresh from its socket.</summary>
    public static readonly RuleSwitch SocketKeepsTheEye = new("X6", "The Evil Eye comes back fresh from its socket", RuleKind.Gameplay,
        "the socket gives back a new Eye, so an Eye that was invoked can be invoked again", "the socket gives back the same Eye, its marks kept", User);

    /// <summary>1.1.21i: an added spell is always priced at the 200 rate.</summary>
    public static readonly RuleSwitch AddedSpellByKind = new("1.1.21i", "An added spell is always priced as a Zap", RuleKind.Gameplay,
        "a Flamestrike or Iceball the magic shop added counts at the Zap's 200 a charge in the sale price",
        "an added spell counts at its own rate: Flamestrike 300, Iceball 400 a charge, as the magic shop asks for them", Audit);

    /// <summary>8.5, Q10: kill quests: the target killed early, a holder away at the kill.</summary>
    public static readonly RuleSwitch KillQuestsPayLate = new("8.5", "Kill quests: the target killed early, a member away at the kill", RuleKind.Gameplay,
        "a guild never offers a kill quest whose target is already dead, and a member who held the quest but was away at the kill is never paid",
        "the guild offers the quest and pays it at once, and pays a holder who was away at the kill on return", User);

    /// <summary>G47: Rumphy reforms and pays his XP again.</summary>
    public static readonly RuleSwitch RumphyPaysOnce = new("G47", "Rumphy pays his experience and treasure at every death", RuleKind.Gameplay,
        "Rumphy's ghost reforms by the level's design and pays its experience and drops its treasure again at each death, a farm",
        "he still reforms, but only the first kill pays and drops treasure; at his death the game's own unused line 1130 says that the remnants of the ghost begin to reform", User);

    /// <summary>RU-3: level 10's scorpion levers make a Gold Scorpion at every pull.</summary>
    public static readonly RuleSwitch ScorpionLeversOnce = new("RU-3", "Level 10's levers make a Gold Scorpion at every pull", RuleKind.Gameplay,
        "levers W3, W4 and W5 of level 10 call up a Gold Scorpion (3,454 experience) each time they are pulled, a farm",
        "each of the three levers works once and calls up its scorpion once", Audit);

    /// <summary>R10: a second guild joined by a role quest begun and cancelled.</summary>
    public static readonly RuleSwitch RisenRolesOnly = new("R10", "A role quest begun opens that role's guild", RuleKind.Gameplay,
        "a member who begins an elite role's quest may join its guild at once, and keeps the membership when the quest is cancelled",
        "a role opens its guild once the member has risen to it, as the manual says (\"as they ascend to the elite roles\")", User9);

    /// <summary>G49: Reset Adventures drops a former class.</summary>
    public static readonly RuleSwitch ResetKeepsFormerClasses = new("G49", "Reset Adventures drops a member's former classes", RuleKind.Gameplay,
        "the reset zeroes the levels of the roles a member held, so a member who changed class loses its former class",
        "the reset keeps the roles' levels, as the manual says it leaves the characters untouched", User9);

    /// <summary>G26a: a drop in the town while a shop is open brings back what was bought.</summary>
    public static readonly RuleSwitch DropKeepsTheShopList = new("G26a", "A drop in the town while a shop is open brings back what was bought", RuleKind.Gameplay,
        "an item dropped from a sheet in the town reads the armory's file into the open shop's list, so what was bought in this visit is for sale again",
        "the open shop's list is written first and read back after the drop, so it stays as it is", Audit);

    /// <summary>76: Call of Home is one way; Fixed brings the party back with a second casting in town (our 1.1 addition).</summary>
    public static readonly RuleSwitch CallOfHomeReturns = new("76", "Call of Home is one way", RuleKind.Gameplay,
        "Call of Home takes the party to town and no further: the spell keeps the place it left, but nothing reads it (an unfinished return)",
        "Call of Home cast in town from a member's spell book takes the party back to where the last Call of Home called it from, once, at the spell's mana " +
        "(the place is kept, in the saved game too, until that trip uses it up or the next Call of Home replaces it)", Addition11);

    /// <summary>2.2.4: a pouch holds nothing; Fixed gives it 16 cells of its own (our 1.1 addition).</summary>
    public static readonly RuleSwitch PouchesHoldItems = new("2.2.4", "A pouch holds nothing", RuleKind.Gameplay,
        "a pouch is an unfinished feature: it holds no items, opening it shows the member's own pack (the original stops the game there), and a dropped pouch " +
        "is lost, since the Pouch has no model",
        "a pouch holds 16 cells (two rows of the pack's grid) of small things: no weapon but a wand or rod, no armour, jewellery, light, gold or other pouch; what it " +
        "holds weighs in full and goes with it when it is dropped, given or stolen; a dropped pouch lies on the ground as the game's unused leather pack model " +
        "and is picked up with what it holds; an NPC does not buy a pouch that holds something", Addition11);

    /// <summary>Q6: the isle's shrine lever brings the party back into the flooded lever room.</summary>
    public static readonly RuleSwitch ShrineLeverArrivesDry = new("Q6", "Coming back from the isle's shrine by its lever lands the party in a flooded room",
        RuleKind.Gameplay,
        "the level keeps the party's place inside the shrine, which on the next level is the flooded lever room: the party arrives under water and drowns " +
        "(so the shrine cannot be visited twice, Q7)",
        "the party arrives in the dry room below the flooded lever room, at the foot of the way up into it", User10);

    /// <summary>H-4b: curses with period 0 never act.</summary>
    public static readonly RuleSwitch CursePeriodFromData = new("H-4b", "Curses with period 0 never act", RuleKind.Gameplay,
        "the Vampire's Ring and the Stone of Clover have a curse period of 0: the CD game crashed on it, v1.00 skips it, so their drain never comes",
        "their curse drains a hit point every 10 ticks of the worn items' clock", User9);

    // ---- text and pictures: Fixed only ----

    /// <summary>1.1.4: a fade start of 128 or more is read as a signed byte.</summary>
    public static readonly RuleSwitch FadeStartUnsigned = new("1.1.4", "A fade start of 128 or more is read as a signed byte", RuleKind.Text,
        "the creature flashes see-through for one frame", "the fade starts where it should", Approved);

    /// <summary>1.1.17a: a light beam is cut at its reach, then reset to full length.</summary>
    public static readonly RuleSwitch LightBeamKeepsReach = new("1.1.17a", "A light beam is cut at its reach, then reset to full length", RuleKind.Text,
        "the beam overshoots", "the beam stops at its reach", Approved);

    /// <summary>1.1.17b: the collapse effect starts at the cylinder model's first frame.</summary>
    public static readonly RuleSwitch CollapseFirstFrame = new("1.1.17b", "The collapse effect starts at the cylinder model's first frame", RuleKind.Text,
        "its first frames look wrong", "it starts at its own first frame", Approved);

    /// <summary>1.1.17c: lightning clears another effect's trail mark.</summary>
    public static readonly RuleSwitch LightningKeepsTrails = new("1.1.17c", "Lightning clears another effect's trail mark", RuleKind.Text,
        "another effect's trail is cut short", "lightning clears only its own mark", Approved);

    /// <summary>1.1.17d: bounce and slide effects add the clipped place.</summary>
    public static readonly RuleSwitch BounceAtWall = new("1.1.17d", "Bounce and slide effects add the clipped place", RuleKind.Text,
        "an effect jumps at a wall", "the effect stays at the wall", Approved);

    /// <summary>1.1.18a: EFXATPC lifts the spell spot on every run.</summary>
    public static readonly RuleSwitch EventEffectHeight = new("1.1.18a", "An event's effect at a member climbs when repeated", RuleKind.Text,
        "EFXATPC lifts the spell spot by three quarters of the height on every run", "the spot is lifted once", Approved);

    /// <summary>1.1.23: changing robes on the sheet loses the body's animation fix-ups.</summary>
    public static readonly RuleSwitch RobesKeepAnimations = new("1.1.23", "Changing robes on the sheet loses the body's animation fix-ups", RuleKind.Text,
        "wrong walk animations until the level is loaded again", "the fix-ups are kept", Approved);

    /// <summary>1.1.24: the sheet has no ship form.</summary>
    public static readonly RuleSwitch SheetShipForm = new("1.1.24", "The sheet has no ship form", RuleKind.Text,
        "a member in ship form shows a body on the sheet", "the sheet shows the ship", Approved);

    /// <summary>1.1.25: sprite light is a byte.</summary>
    public static readonly RuleSwitch SpriteLightRange = new("1.1.25", "Sprite light is a byte", RuleKind.Text,
        "some sprites go black at extreme lights", "the light is held to its range", Approved);

    /// <summary>1.5.5: a load keeps the walk's bob and view catch-up.</summary>
    public static readonly RuleSwitch LoadResetsWalkBob = new("1.5.5", "A load keeps the walk's bob and view catch-up", RuleKind.Text,
        "the view is a little off after a load", "a load starts the view afresh", Approved);

    /// <summary>1.5.11: a segment keeps other models' heights.</summary>
    public static readonly RuleSwitch SegmentModelHeights = new("1.5.11", "A segment keeps other models' heights", RuleKind.Text,
        "creatures stand at a wrong height after a level load", "each model's own height", Approved);

    /// <summary>8.9: the journal lists three classes at most; Fixed lists every class (four on the first page, the rest on further pages).</summary>
    public static readonly RuleSwitch JournalAllClasses = new("8.9", "The journal lists three classes at most", RuleKind.Text,
        "a fourth class is missing from the journal",
        "every class is listed: the current one and the three highest others, the rest on the experience page's further pages (its page arrows)",
        "approved (user, 2026-12-08); every class: " + Addition11);

    /// <summary>8.14: the Warlock's class text promises every school.</summary>
    public static readonly RuleSwitch WarlockClassText = new("8.14", "The Warlock's class text promises all the schools", RuleKind.Text,
        "the text says \"all the different varieties\"; the Warlock trains the Moon and Fiend schools (the design, as the manual says)",
        "the class text names the Moon and Fiend schools", User);

    /// <summary>6.13: the view distance's and the y-axis's keys act behind every screen.</summary>
    public static readonly RuleSwitch HeldKeysInWorldOnly = new("6.13", "The view distance's and the mouse axis' keys act behind questions and books", RuleKind.Text,
        "the keypad's + and - change the view distance (and Tab the mouse's up-down axis) behind a question, a book, the sheet or a town's screen",
        "those keys act only in the world's own view; a key held over a screen acts when the screen closes", "every collected bug is fixed (user, 2026-12-09)");

    /// <summary>G40: a vampire's bite is "out of reach" for a member with no thrown weapon.</summary>
    public static readonly RuleSwitch BiteKeepsItsHand = new("G40", "A vampire's bite is out of reach without a thrown weapon", RuleKind.Gameplay,
        "the frame's re-quiver clears the bite's hand of a member with no thrown weapon, so the bite lands with no weapon and stops \"out of reach\"",
        "a bite under way keeps its hand until the blow lands", "every collected bug is fixed (user, 2026-12-09)");

    /// <summary>KD-1: an item that falls onto a low object rests on it.</summary>
    public static readonly RuleSwitch DroppedItemsSlideOff = new("KD-1", "An item that falls onto a low object rests on its top", RuleKind.Gameplay,
        "an item a member drops or a creature leaves lies on top of a crate or a headstone, where it can be hard to see or reach",
        "items dropped by members and creatures' loot slide off an object's top and land beside it; items the level places on purpose stay", "user, 2026-12-08");

    /// <summary>G17: a ladder cannot be climbed down.</summary>
    public static readonly RuleSwitch LadderClimbsDown = new("G17", "A ladder cannot be climbed down", RuleKind.Gameplay,
        "every step on a ladder climbs up; the only way down is to let go and fall, with the fall's damage (the windmill's ladder)",
        "a step backwards on a ladder climbs down; turning away still lets go", "every collected bug is fixed (user, 2026-12-09)");

    /// <summary>PB-creak: a prop's looping sound plays on after the prop is gone.</summary>
    public static readonly RuleSwitch GonePropSoundStops = new("PB-creak", "A prop's looping sound plays on after the prop is gone", RuleKind.Text,
        "a prop removed or replaced while its looping sound plays leaves the sound looping for good (a creaking loop in Skull Castle)",
        "the sound is stopped when its prop is gone", "every collected bug is fixed (user, 2026-12-09)");

    /// <summary>R2-encounters: an NPC left alone holds back the random encounters.</summary>
    public static readonly RuleSwitch AloneNpcHoldsNothing = new("R2-encounters", "An NPC left alone holds back the random encounters", RuleKind.Gameplay,
        "an NPC that has left the party (Brahmar on level 3) is told every half second that it is alone, and each time holds the random encounters for a minute, so none comes",
        "an NPC told it is alone holds nothing; a talk still holds the encounters", "user, 2026-12-09");

    /// <summary>V-pitch: the view tilts past straight up and down, turns over, and walking forward goes backwards.</summary>
    public static readonly RuleSwitch ViewStopsShortOfVertical = new("V-pitch", "Looking up or down tips the view over", RuleKind.Gameplay,
        "the view tilts to 290 steps of a 1,024-step turn (about 102 degrees), past straight up or down: the picture turns over, the sky's colour jumps, and "
        + "walking forward on the ground goes backwards because the step follows the tipped view",
        "the view stops at 248 steps (about 87 degrees), just short of straight up or down, and walking on the ground follows the heading whatever the tilt "
        + "(swimming and flying still go where the view looks)", "user, 2026-12-14");

    // ---- guards against a mod's own slips: on in Fixed, like a gameplay fix; nothing changes without the mod's formula ----

    /// <summary>LM-1b: a mod's spell level "skill less 2" below 0 is 0.</summary>
    public static readonly RuleSwitch ModSpellLevelFloor = new("LM-1b", "A mod's spell level below 0", RuleKind.Mod,
        "with a mod's spell level \"skill less 2\" (Ludmeister's mod), a skill of 1 in a school outside the class's schools gives spell level -1; the program then counts the spells to learn below that level, none, and makes the level 0",
        "the level is 0 at once; the school offers nothing either way", ModSlips);

    /// <summary>LM-2b: a mod's skill picks "a quarter of Intelligence plus half the level" give at least 1, not 2.</summary>
    public static readonly RuleSwitch ModSkillPicksAtLeastOne = new("LM-2b", "A mod's skill picks at least 2", RuleKind.Mod,
        "with a mod's skill picks \"a quarter of Intelligence plus half the level\" (Ludmeister's mod), a level gives at least 2 picks, as the mod's program has it",
        "at least 1, as the mod's readme says", ModSlips);

    /// <summary>Every switch, in the register's order: the record and the lists read it.</summary>
    public static IReadOnlyList<RuleSwitch> All { get; } =
    [
        PyramidTeleporterAfterWin, EnchantmentsEndInTown, PouchFromNpcToPack, SpellMemoryStepEnds, StoutMinesReentry, TorinKeepsNoDragonArrow, SamuraiBatonReturned,
        BoundItemsSoldToAll, TrapKindTwoByLevel, AllySpell84Target, RebirthLossTested, NpcScriptsResumeAfterLoad, BoatsTakeOwnBumpsOnly, MedkawaStaysAfterTalk,
        UntrainedLevelsCounted, LevelUpBack, WorldPausesForLevelUp, HorsesStayOffLadders, CaughtShipsGoFree, NoResaleBelowPrice, SaleCountsAddedEnchantments,
        QuestItemsNotResold, LampWishesStayWithLamp, SummonedCarryNoLoot, PoorNpcPaysItsPurse, ShopsKeepTheUsedMark, SocketKeepsTheEye, AddedSpellByKind,
        KillQuestsPayLate, RumphyPaysOnce, CursePeriodFromData, ScorpionLeversOnce, RisenRolesOnly,
        ResetKeepsFormerClasses, DropKeepsTheShopList, CallOfHomeReturns, PouchesHoldItems, ShrineLeverArrivesDry,
        FadeStartUnsigned, LightBeamKeepsReach, CollapseFirstFrame, LightningKeepsTrails, BounceAtWall, EventEffectHeight, RobesKeepAnimations, SheetShipForm,
        SpriteLightRange, LoadResetsWalkBob, SegmentModelHeights, JournalAllClasses, WarlockClassText,
        HeldKeysInWorldOnly, BiteKeepsItsHand, DroppedItemsSlideOff, LadderClimbsDown, GonePropSoundStops, AloneNpcHoldsNothing,
        GreetingsOncePerVisit, StolenNameOwnEntry, ViewStopsShortOfVertical,
        ModSpellLevelFloor, ModSkillPicksAtLeastOne,
    ];

    /// <summary>The rows with no switch: fixed in both modes, the design, and the open ones.</summary>
    public static IReadOnlyList<RuleNote> Notes { get; } =
    [
        new("1.2.1-1.2.4, 1.2.7-1.2.9", "Hangs, crashes and fatal errors", NoteGroup.FixedInBoth,
            "a long first word, a line that fits nothing, a zero-length sight line, a fatigue limit of 0, opening a pouch, the original's fatal errors and script faults: the game goes on"),
        new("1.1.13, 1.1.18e, 1.1.20a, 1.1.21k, 1.2.11-1.2.13, 8.8c", "Reads and writes outside the original's tables", NoteGroup.FixedInBoth,
            "the scripts' who -1 and who 6, the pack grid, the texture animation copy, the hull pieces' stack, the map's edge, the trait list: nothing is read or written past them"),
        new("8.22", "Settings and saves torn at quit", NoteGroup.FixedInBoth, "every file is written aside and moved into place whole"),
        new("8.8a, 8.8b", "The sheet shows 20 skills and 10 traits; the level-up lists 20 skills", NoteGroup.FixedInBoth,
            "the lists scroll, so every skill can be seen and raised (a skill must never become impossible to raise)"),
        new("8.20", "The town's view turns at the redraw rate", NoteGroup.FixedInBoth, "the town turns at the original's pace on any machine"),
        new("8.13", "Armour resistances count by body coverage", NoteGroup.FixedInBoth,
            "the rule is the design's (as armour class) and stays; the item box shows the value worn beside each protection, e.g. \"Protect Fire:20% (worn 3%)\""),
        new("8.13", "Armour resistances by body coverage (the rule)", NoteGroup.Design, "a piece of armour gives its resistance by the share of the body it covers, as armour class"),
        new("8.15", "Create Portal, Teleport and Call of Home", NoteGroup.Design,
            "as the manual says: Call of Home outdoors only, one portal per region, the Pyramid of Cet (level 12) protected against teleportation"),
        new("8.14", "The Warlock trains the Moon and Fiend schools", NoteGroup.Design, "the manual names those two; the class text is a switch (8.14)"),
        new("R4", "Insanity needs a cure", NoteGroup.Design, "as the manual says: a temple, Restore Health or Exorcism; it does not wear off"),
        new("X5", "Chest contents rolled again by a save and a load", NoteGroup.Design, "saving and loading is the player's choice"),
        // the evidence of each: the project's study files, section 1c (the note's text is published, so it names no private file)
        new("8.7, Q13, S1, S5, S7, R5, R6, R8, R9, Q14, Q19, Q20", "Toad Village, weapons breaking, hit point rolls and other reports", NoteGroup.Design,
            "each is how the game is made"),
        new("E2, E11, E12, E15, E16", "Starting gold, Vanish, climbing, kiting, ledge skips", NoteGroup.Design, "the player's own tactics"),
        new("1.4.1", "A body saved while it sinks is gone after the load", NoteGroup.Design,
            "the load keeps the body with its rest and sink clocks; it vanishes when its time is up, as it does unsaved (a run of the original: saved again 3 s after the load, the body is there, fading)"),
        new("1.5.14", "A guild talk clears the NPCs' message ids", NoteGroup.Design,
            "nothing in play changes: the walk's awaited answers belong to the level left, which keeps them in its own saved part and reads them back on return"),
        new("53", "The Leprechaun cries \"Ye can't catch me\" at every blow", NoteGroup.Design,
            "his script says the line each time he is attacked (NPC 97's ONACT 0), as a taunt; the line is not repeated by a fault"),
        new("821-834", "Cursed armour and jewellery have a low armour class", NoteGroup.Design,
            "every cursed piece takes the number in its name as its armour class (\"Leather Armor -1\" gives -1), as the other cursed armours do"),
        new("443, 444, 487, 488", "Weapons with the same name in pairs", NoteGroup.Design,
            "the second of each pair is the off-hand copy a monster wields (flag 0x20); players never get one, except 487 from the Boogres' trade, which is the same weapon"),
        new("G26b", "Arrows doubled by a Ranger's Fletchery", NoteGroup.Design,
            "the trait adds one arrow a minute to the ready stack out of a fight, as the manual says (up to 50); no item is doubled"),
        new("1.1.15, 1.1.21l", "Stale texts left in a buffer", NoteGroup.FixedInBoth, "nothing is shown where the original shows what a buffer held: no Classic can be made"),
        new("D1, D2", "The program's own save faults: the members' quest flags and the level after a segment change", NoteGroup.FixedInBoth,
            "the walk reads and writes the members' quest flags, and a save made after a segment change names the level the party is on"),
        new("R2-writ", "Items an NPC gives were made whole and identified", NoteGroup.FixedInBoth,
            "an item an NPC gives or sells is made as found, as the original's NetMsg_GIVEITEMTOPC_ makes it (the Miner's Permit comes back unidentified)"),
        new("cdmod typos", "Misspelt names in the game's data", NoteGroup.FixedInBoth,
            "\"Cursed Rapier -1\", \"Moat Piranha\" and \"Venomous Bat\" spelt right; the yellow gem (item 163), named \"Amethyst Gem\" like the purple one, is the \"Topaz Gem\" (while both gems carry that name: a data file that renamed them keeps its own names)"),
        new("R2-keys", "A switch's key was neither used up nor given back", NoteGroup.FixedInBoth,
            "a lock that uses its key up (the Stout Mines' drawer takes the writ) empties the slot, and a switch turned off gives its key back, as in the original"),
        new("S2", "The Stout Mines' guard keeps the writ", NoteGroup.Design, "a run refuted it (repro 2): the guard gives the writ back and opens the shaft; the re-entry fault is D-S2"),
        new("G6", "A deleted member takes the only Signet of the Mavin", NoteGroup.Design,
            "the original refuses to delete a member who carries a quest item (CheckDelPCInventory_: \"bound\" kinds, the Signet among them), so none is lost; both modes keep that refusal"),
        new("171", "A building's lines cannot be hurried", NoteGroup.FixedInBoth,
            "a click on the dialog window or Space or Enter shows every waiting line at once and keeps it in the history; the script runs on, nothing is cleared"),
        new("G23", "The level-up hangs when every listed skill is at level 12", NoteGroup.FixedInBoth,
            "the skill pick is skipped when no listed skill can take a point, so the level-up goes on; the picks it could not spend are kept in the save and offered at the next level-up"),
        new("G27", "Thieves take quest items", NoteGroup.FixedInBoth,
            "a thief never takes a quest item (keys, idols, a quest's potion or ring: the kinds the original marks and those the scripts take); other items are still stolen"),
        new("100", "Two spells misnamed in the program's ally-cure table", NoteGroup.FixedInBoth,
            "the names were the program's own (CureDisease, CureBlindness for spells 3 and 18); they read Awaken and Exorcism, as the spell list does; play is unchanged"),
        new("6.4", "A full map part gave a sound instead of the warning", NoteGroup.FixedInBoth,
            "the map book shows the original's warning card (string 7613) when a part is full, as D6WarnSpoke_ does; the sound was our stand-in"),
        new("D-Q14, G13, Q14", "Slow doors and lifts; the Colosseum's turning room never turns on a fast display", NoteGroup.FixedInBoth,
            "on frames shorter than the design's 45 ms a MOVEENTITY counts its distance by the time and a turning part keeps the fraction of its step, so both move as on the design frame"),
        new("1.1.21d, 1.1.21e, 1.1.22", "Spell effects and a blast's push last less on a fast display", NoteGroup.FixedInBoth,
            "on frames shorter than 45 ms the effects step once per 45 ms of time and a push's end is tested on a 45 ms frame, so they last as on the design frame"),
        new("G40-hand", "A blow from an empty hand slot stopped the program", NoteGroup.FixedInBoth,
            "a member's blow from a hand with no slot (the bite's, cleared before it lands) reads the word before the items, as the original does: \"out of reach\", no fault"),
        new("8.17, G22", "The view stops turning left and right while it still looks up and down", NoteGroup.FixedInBoth,
            "while the look holds the cursor the system's pointer is held too, so the mouse's sideways motion has no screen edge; let go, the pointer is back where it was"),
        new("P-ready", "The fight and steal parchments named an unidentified item by its real name", NoteGroup.FixedInBoth,
            "the parchment names the item in hand (or in use, or just stolen) as the fight lines do, as the original's DrawReadyData_ does: a found weapon not yet identified shows its unknown name (\"?Sword?\")"),
        // the players' reports without a switch, for the public register (BUGS.md): each checked against the original; the evidence of each is in the original
        // register's section 8 (the private docs); the note's text is published, so it names no private file
        new("H-2, H-3, H-4, H-6, H-7, H-10, H-12, H-14", "Bugs the original's own patch (v1.0) fixed", NoteGroup.FixedInBoth,
            "items lost in the inn's trading and the inn's gold copied, clicks during a guild's quest check, the Vampire's Ring's crash, the Eye of the Serpent purged, Scabban met outside his laboratory, Toad Village's credit and its tunnels, the rewards of Jathil and Grue Morde, the Shrine of Anephas altar lift, the vampire's bite out of range and the Spirit Shield with robes: fixed as the patch fixed them"),
        new("8.6, Q2, G7", "Gareth's dream scene is missing; the opening scene plays only once", NoteGroup.FixedInBoth,
            "the original plays the guide's scene in the first new game only; every new game plays it"),
        new("5.17", "The master volume does not change the music", NoteGroup.FixedInBoth, "the master volume sets the music's volume too"),
        new("I3-hang", "The game stops in a fight against a Rogue Leader", NoteGroup.FixedInBoth,
            "an arrow stuck in a member or a creature stayed on the ground's list of its place; when it fell out (a heal, the member's sheet opened, a death) it was filed there again and the game went round that list for ever; it now leaves the list when it sticks, as in the original"),
        new("I3-heal", "A heal's line is missing from the fight's messages", NoteGroup.FixedInBoth,
            "a heal's, a cure's or an affliction's line waited until the next damaging spell; it is shown when the spell lands, as the original sends it"),
        new("V15-award", "The experience lines are missing after a kill", NoteGroup.FixedInBoth,
            "a kill's (or a box's or a deed's) experience was given but no line \"... Earns N Exp\" showed; each member's line shows again, as the original shows it"),
        new("Q9", "The Isle of Sands quest can be done only by climbing a tree or by killing Oakenmir", NoteGroup.Design,
            "Oakenmir's own script sends an evil party away (\"Begone\")"),
        new("G9", "The Monkey Key is lost when the Inquisitor is crushed", NoteGroup.Design, "the key is the Inquisitor's death drop and always falls where he dies"),
        new("G34", "Kol leaves without giving the Heretic's Key", NoteGroup.Design, "Kol stands in two places on purpose, and the key is not needed to finish the game"),
        new("G39", "\"Sanctus Kerah\" is missing from the keyword list", NoteGroup.Design,
            "keywords can be typed, as the game means them to be; the list learns only the words an NPC says"),
        new("G46", "King Freyedies' guards say odd lines", NoteGroup.Design, "story text, as written"),
        new("N1-N4", "The Serpin coins, the fourth monkey idol, the empty flask and the Serpent's Wand", NoteGroup.Design,
            "each has enough sources in the game: the idol falls when its keeper dies, Harespia drops the wand, and the guild master pays anyway"),
        new("G5-mermaid", "An NPC attacked in a fight never talks again", NoteGroup.Design, "any attack on the mermaid ends her talk, as her script says"),
        new("G11", "The Serpent Temple's kitchen lift goes back on a second press", NoteGroup.Design,
            "the temple's lifts go up and down while they are switched on; each has one button"),
        new("G14", "The crypt's fire-pit gate closes before the party gets through", NoteGroup.Design,
            "a puzzle: the floor tiles switch the gate, with no timer"),
        new("G16", "Stuck in the crypt's water tombs", NoteGroup.Design, "the way out is the gold key and its switch"),
        new("G33", "The Serpent's Wand is restricted after it is identified", NoteGroup.Design, "the reporter took the report back; nothing blocks the wand"),
        new("G43", "Cancelling a role's training keeps the fee", NoteGroup.Design, "the manual says the training fee is not refunded"),
        new("G41", "A Pixie's Dodge hampers friendly spells", NoteGroup.Design, "Dodge works against blows and missiles only, as the manual describes it"),
        new("G44", "Only some skills rise by use", NoteGroup.Design, "the skills used in blows and theft rise by use; the others rise at a level-up"),
        new("G35", "A monk cannot use the Book of Cure Poison", NoteGroup.Design, "a book needs its school's skill, and Vinecraft is not a school a monk trains"),
        new("G36", "The Evil Eye needs Ctrl held on a member", NoteGroup.Design, "Ctrl is the key that forces a target, as the manual says"),
        new("G26h", "A monster's loot can be stolen before it dies", NoteGroup.Design, "Pickpocket is \"the ability to steal from monsters\" (the manual)"),
        new("G42", "Mantraps follow the party to Ishad N'ha", NoteGroup.Design, "creatures pursue the party; that is their rule"),
        new("G12", "Swinging doors knock the party about; a chest propping a door is pushed away", NoteGroup.Design,
            "a moving door pushes whatever stands in its way"),
        new("T12", "Nights are dark and time cannot be skipped", NoteGroup.Design, "the original has no rest or time skip; a wish, not a fault"),
        new("G26e, G48", "Creation lets an ability reach 18", NoteGroup.Design, "the manual: an attribute ranges from 1 to 18"),
        new("GD5", "Some traits, flight and alignment never come into play", NoteGroup.Design, "content the game's makers cut before its release; nothing in play refers to it"),
        new("G3, A4, 192", "Xydusa lured into a lift, crates stacked under a portcullis, Reset Adventures as a new game plus", NoteGroup.Design,
            "the player's own tactics, as the game allows them; Reset Adventures is offered for playing again"),
        new("154", "A lift sticks half the time", NoteGroup.Design, "a ride takes about 26 seconds, and a pull during the ride does nothing, as in the original"),
        new("I3-mana", "Switching from Magic to Weapon refills the mana bar", NoteGroup.Design,
            "the second bar shows the readied spell's school's mana only while a spell is readied, and the stamina otherwise, as the original's party panel does; "
            + "our help line over the bar now says which (\"Stamina 38/40\", \"Mana (Fire) 12/30\"), and the enhanced look draws the stamina amber"),
        new("I3-key", "No key to attack", NoteGroup.Design, "the original has none: in the fight mode a click on a creature attacks it; "
            + "we added one in both modes, Attack (F): a click's order on the creature under the pointer, else on the nearest foe in reach in front"),
        new("127", "Trolls walk into damaged walls", NoteGroup.NotReproduced, "no place is known"),
        new("145", "The vat in the Colosseum counts as above the water", NoteGroup.NotReproduced, "no place is known"),
        new("147", "Creatures' models reach into doors and altars", NoteGroup.NotReproduced, "no place is known"),
        new("136", "The Stout Mines' trolley stays stuck after a ride with nobody in it, its lever no longer answering", NoteGroup.NotReproduced,
            "a ride with nobody in it came back and the lever worked again in our tests"),
        new("C3, C5, C6", "A crash when entering or leaving a place, going back to town or loading a map", NoteGroup.NotReproduced,
            "players of the original reported these; the program's loading is written anew and has not crashed in our runs"),
        new("150", "Odd movement in water", NoteGroup.NotReproduced, "the swimming and the sinking follow the original's rules"),
        new("209", "A secret door shows because it is lit lighter or darker than the wall around it", NoteGroup.NotReproduced,
            "each door carries its own light in the level's data, as in the original; a save in front of the door tells us which one"),
        new("Q8, Q18", "A quest in the crab hunt cannot be finished", NoteGroup.NotReproduced, "no quest of the game names the crabs; tell us whose quest it was"),
        new("G15", "A member sinks into the roof of the crypt's lift", NoteGroup.NotReproduced, "standing on the roof, inside it and under it, nobody sank in our tests"),
        new("146", "A member is thrown out of Skull Castle's eye sockets", NoteGroup.NotReproduced, "a party standing a minute in each socket did not move in our tests"),
        new("G52", "Chests moved in a dungeon are gone after leaving it", NoteGroup.NotReproduced,
            "chests pushed by walking in Shurugeon and in the Serpent Temple stayed where they were pushed after saving and loading, and after leaving the level and coming back, in our tests"),
        new("C4", "The game stops at Kerah after she asks for Holy Water", NoteGroup.NotReproduced,
            "nothing stopped in four tries, and handing her the water cured her and she left"),
        new("G4, G5", "At the Portal of Isis only Cet comes, and Kerah never appears", NoteGroup.NotReproduced, "after the narrator Kerah appeared at the portal in our tests"),
        new("G2", "The Serpent Temple's left path is blocked by a false Xydusa", NoteGroup.NotReproduced,
            "the decoy went away, and the west skull lever opened its gate in our tests"),
        new("G10", "G'Ezerred Ra's room in Skull Castle stays locked after he gets the Holy Relic", NoteGroup.NotReproduced,
            "with the party beside him through his scene, the way out opened in our tests"),
        new("Q15", "The pit in the Shrine of Anephas cannot be crossed", NoteGroup.NotReproduced,
            "a party walked into the Pit Trap Room and down into the pit in our tests; we found no place where it would be stuck"),
        new("G8", "The door of Skull Island's castle stays shut after monsters were crushed in it", NoteGroup.NotReproduced, "its lever took the party in, in our tests"),
        new("125", "Toad villagers block the only tunnel for good", NoteGroup.NotReproduced,
            "in a minute and a half the toads in their village stood still or took a few steps, as they do in the original game, in our tests"),
        new("8.18, Q5, Q16", "The party is caught under water (the Temple of Serpents, Skull Castle's playroom pool, the Dragon Spire's pool)", NoteGroup.NotReproduced,
            "a party swam about freely at each place we tried; the collision is the original's"),
        new("143", "Monsters walk under water", NoteGroup.NotReproduced, "none did at the water places we watched"),
        new("8.16", "The cursor stays red after holding Ctrl, with the refusal sound", NoteGroup.NotReproduced,
            "Ctrl forces a target while it is held; we found no way to leave the cursor red"),
        new("8.1", "The Glowstone is missing from a Sunken City chest", NoteGroup.NotReproduced,
            "the Glowstone is a fixed item of its two chests, which no roll changes; we could not make it go missing"),
        new("8.3", "The Colanth, with the Eye of the Serpent, is gone after leaving its level", NoteGroup.NotReproduced,
            "leaving its level and coming back, the Colanth was there with the Eye in our tests; the Eye itself is kept since the original's patch"),
        new("8.21", "The game minimizes when the cursor goes onto a second monitor", NoteGroup.HostOnly,
            "the original's full screen loses the focus; this program runs in its own window"),
        new("C7, T1, T2, T10", "Crashes and freezes when the game starts on a modern Windows", NoteGroup.HostOnly,
            "the original's DirectDraw, DirectPlay and installer; this program has its own window, sound and set-up"),
        new("C8", "A crash while the game detects a Radeon card", NoteGroup.HostOnly, "the original's Direct3D detection; this program has its own renderer"),
        new("C9", "An error of the program with an unofficial deep6.exe", NoteGroup.HostOnly, "the original program only; this program does not run it"),
        new("T3", "A click on the town's automap hangs the game", NoteGroup.HostOnly, "the original's screen under a DirectDraw wrapper; this program's map is its own"),
        new("T5", "Wine ignores the mouse's clicks", NoteGroup.HostOnly, "this program has a native Linux build"),
        new("T6, T8", "The mouse needs a fan's patch; a hotfix resets the settings", NoteGroup.HostOnly, "this program reads the mouse itself and keeps its own settings file"),
        new("T7", "The figure at the top left is blank after quitting to the menu and loading", NoteGroup.HostOnly, "a DirectDraw surface the original lost"),
        new("T9", "Picking things in the world needs the software renderer", NoteGroup.HostOnly, "the original's Direct3D picking; this program picks with its own renderer"),
        new("T11", "No 4:3, no window and few resolutions", NoteGroup.HostOnly, "this program runs in a window or full screen at any size"),
        new("PB-mouse", "The mouse lags and has a dead zone", NoteGroup.HostOnly, "the GOG release's mouse patch; this program reads the mouse itself"),
        new("PB-water", "Waterfalls have gaps and the water is opaque", NoteGroup.HostOnly, "the original's renderers; this program draws the world itself"),
        new("PB-torch", "Torchlight lights about a foot around the party", NoteGroup.HostOnly,
            "the light of the original's Direct3D path; this program follows the original's software renderer"),
        new("PB-tiles", "Textures and light are missing on dark tiles", NoteGroup.HostOnly, "the original's renderer"),
        new("PB-slow", "The underwater ruins slow the game down badly", NoteGroup.HostOnly, "the original renderer's speed"),
        new("G21", "A crash when touching a crypt wall", NoteGroup.HostOnly, "the original's software renderer, which this program does not use"),
        new("H-5", "The dungeons are too dark with Direct3D", NoteGroup.HostOnly, "a Direct3D option of the original; this program has its own brightness setting"),
        new("Q1", "The town's buildings will not open", NoteGroup.HostOnly, "the original's town video masks on some machines; this program's town screens are its own"),
        new("S6", "GOG's cloud saves were removed", NoteGroup.HostOnly, "a feature of GOG's service, not of the game"),
    ];

    /// <summary>The index in <see cref="All"/> of the switch with register id <paramref name="id"/>, or -1.</summary>
    public static int IndexOf(string id) => Ids.Index.TryGetValue(id, out var index) ? index : -1;

    /// <summary>The switch with register id <paramref name="id"/>, or null.</summary>
    public static RuleSwitch? Find(string id) => IndexOf(id) is var i and >= 0 ? All[i] : null;

    // new: the ids' index, built on first use (after All)
    private static class Ids
    {
        public static readonly IReadOnlyDictionary<string, int> Index = All.Select((s, i) => (s.Id, i)).ToDictionary(p => p.Id, p => p.i, StringComparer.Ordinal);
    }
}
