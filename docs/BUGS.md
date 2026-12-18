# The bug register

Every bug of Wizards & Warriors players have reported that we know of (in forums, FAQs, the original's patch notes and players' lists), and the
ones we found ourselves that a player can notice, each checked against the original game, with what this program does about it. It is made
from the program's own table of the rules, as [FIXED.md](FIXED.md) is; the id after an entry is the one FIXED.md gives it: name it when you
report a problem with a fix. Found one that is not here, or met one marked not reproduced? [REPORTING.md](REPORTING.md) says how to send a
save or a short video. What else differs from the original is in [KNOWN-DIFFERENCES.md](KNOWN-DIFFERENCES.md).

170 entries: 51 fixed by the Fixed rules, 36 fixed in both rule sets, 41 the game's design, 23 not reproduced, 19 about the original program, not the game.

## Fixed by the Fixed rules

New games play the Fixed rules by default; the Classic rules keep the original's behaviour ([FIXED.md](FIXED.md) says how to choose).

- **Trap kind 2 always casts spell 93** (1.1.18c): the spell follows the trap's level, as the code meant: below 4 spell 93, 4 to 8 spell 98, 9 and up spell 102.
- **Ally spell 84 needs a target both lying down and alive** (1.1.16): allies cast it on a fallen companion.
- **A temple rebirth always costs a point of ability 5** (1.1.21h): the fifth ability takes the same test as the others.
- **A load restarts every NPC's script** (1.5.3): the saved queue (the save holds it) is restored.
- **A raft or ship takes another creature's bump** (1.5.4): a boat takes only its own bumps.
- **Medkawa walks again after every talk** (8.4): the NPC stays where the talk left him.
- **Several levels before a guild visit give one round of training** (8.10): each untrained level is counted and trained at the guild (new save data).
- **The level-up screen has no Back** (8.11a): Back undoes the player's choices on that level; it never rolls again.
- **The world runs while a member levels up** (8.11b): the world waits while the level-up is open.
- **Horses carry the party up ladders** (8.19a): a rider cannot climb a ladder.
- **Selling to an NPC and buying back makes money** (X1): an NPC never sells an item back below what it paid.
- **Shop and guild items sell for more than they cost** (X2): the sale price counts only added enchantments: resistances, heft and regeneration less the kind's own (one shop run first).
- **Quest items can be bought back from NPCs** (X3): an NPC never resells a quest item it was given (one a script takes or waits for); other gifts are resold as in the original.
- **The Golden Lamp gives more wishes when dropped and picked up** (X4): the wish count stays with the lamp.
- **Summoned creatures carry loot** (X7): summoned creatures carry no loot.
- **A poor NPC pays more than its purse** (X1b): an NPC pays at most what its purse holds.
- **An item sold to a shop and bought back is fresh** (G26c): a shop keeps an invoked item apart with its mark, and it comes back invoked.
- **The Evil Eye comes back fresh from its socket** (X6): the socket gives back the same Eye, its marks kept.
- **An added spell is always priced as a Zap** (1.1.21i): an added spell counts at its own rate: Flamestrike 300, Iceball 400 a charge, as the magic shop asks for them.
- **Kill quests: the target killed early, a member away at the kill** (8.5): the guild offers the quest and pays it at once, and pays a holder who was away at the kill on return.
- **Rumphy pays his experience and treasure at every death** (G47): he still reforms, but only the first kill pays and drops treasure; at his death the game's own unused line 1130 says that the remnants of the ghost begin to reform.
- **Curses with period 0 never act** (H-4b): their curse drains a hit point every 10 ticks of the worn items' clock.
- **Level 10's levers make a Gold Scorpion at every pull** (RU-3): each of the three levers works once and calls up its scorpion once.
- **A role quest begun opens that role's guild** (R10): a role opens its guild once the member has risen to it, as the manual says ("as they ascend to the elite roles").
- **Reset Adventures drops a member's former classes** (G49): the reset keeps the roles' levels, as the manual says it leaves the characters untouched.
- **A drop in the town while a shop is open brings back what was bought** (G26a): the open shop's list is written first and read back after the drop, so it stays as it is.
- **Call of Home is one way** (76): Call of Home cast in town from a member's spell book takes the party back to where the last Call of Home called it from, once, at the spell's mana (the place is kept, in the saved game too, until that trip uses it up or the next Call of Home replaces it).
- **A pouch holds nothing** (2.2.4): a pouch holds 16 cells (two rows of the pack's grid) of small things: no weapon but a wand or rod, no armour, jewellery, light, gold or other pouch; what it holds weighs in full and goes with it when it is dropped, given or stolen; a dropped pouch lies on the ground as the game's unused leather pack model and is picked up with what it holds; an NPC does not buy a pouch that holds something.
- **Coming back from the isle's shrine by its lever lands the party in a flooded room** (Q6): the party arrives in the dry room below the flooded lever room, at the foot of the way up into it.
- **A fade start of 128 or more is read as a signed byte** (1.1.4): the fade starts where it should.
- **A light beam is cut at its reach, then reset to full length** (1.1.17a): the beam stops at its reach.
- **The collapse effect starts at the cylinder model's first frame** (1.1.17b): it starts at its own first frame.
- **Lightning clears another effect's trail mark** (1.1.17c): lightning clears only its own mark.
- **Bounce and slide effects add the clipped place** (1.1.17d): the effect stays at the wall.
- **An event's effect at a member climbs when repeated** (1.1.18a): the spot is lifted once.
- **Changing robes on the sheet loses the body's animation fix-ups** (1.1.23): the fix-ups are kept.
- **The sheet has no ship form** (1.1.24): the sheet shows the ship.
- **Sprite light is a byte** (1.1.25): the light is held to its range.
- **A load keeps the walk's bob and view catch-up** (1.5.5): a load starts the view afresh.
- **A segment keeps other models' heights** (1.5.11): each model's own height.
- **The journal lists three classes at most** (8.9): every class is listed: the current one and the three highest others, the rest on the experience page's further pages (its page arrows).
- **The Warlock's class text promises all the schools** (8.14): the class text names the Moon and Fiend schools.
- **The view distance's and the mouse axis' keys act behind questions and books** (6.13): those keys act only in the world's own view; a key held over a screen acts when the screen closes.
- **A vampire's bite is out of reach without a thrown weapon** (G40): a bite under way keeps its hand until the blow lands.
- **An item that falls onto a low object rests on its top** (KD-1): items dropped by members and creatures' loot slide off an object's top and land beside it; items the level places on purpose stay.
- **A ladder cannot be climbed down** (G17): a step backwards on a ladder climbs down; turning away still lets go.
- **A prop's looping sound plays on after the prop is gone** (PB-creak): the sound is stopped when its prop is gone.
- **An NPC left alone holds back the random encounters** (R2-encounters): an NPC told it is alone holds nothing; a talk still holds the encounters.
- **A building's greeting and reminders repeat at every member switch** (171): during one visit a line already said to that member is not said again, and the opening greeting is said once (the script still runs: quest checks and rewards happen).
- **The steal parchment names a stolen item that left its slot after another item** (P-steal): once the stolen item has left its slot, the parchment shows its kind's unknown name, never another item's.
- **Looking up or down tips the view over** (V-pitch): the view stops at 248 steps (about 87 degrees), just short of straight up or down, and walking on the ground follows the heading whatever the tilt (swimming and flying still go where the view looks).

## Fixed in both rule sets

These protect your saved games, keep the game running or were fixed by the original's own patch; Classic has them too.

- **The Pyramid of Cet's teleporter stays on after the game is won** (H-11): on level 12, once the game is won, trigger 89 and bound area 52 are disarmed, as the patched game does.
- **Enchantments are not removed on the return to town** (H-13): the return to town removes every enchantment, as the patched game does.
- **A pouch given by an NPC goes into the fist's slot** (1.1.21g): the pouch goes into a free pack slot.
- **The spell memory's step loop never ends** (1.2.5): the step stops after five turns.
- **The Stout Mines' guard keeps out a party that left the mines another way** (D-S2): the writ put in the level-3 drawer clears 3,30 (a party at that drawer is outside), so the guard lets the party in again.
- **Torin keeps every Dragon Arrow and his stock fills** (8.2): Torin takes a Dragon Arrow even with his stock full (in its last entry), so every member can hand theirs in.
- **Only one Samurai Baton per game** (Q12): the guildmaster leaves the baton with the new Samurai after the promotion, so it can be handed on.
- **A shop won't sell back a class-restricted quest item** (S3): a quest item (a kind the scripts take or wait for, or the kind's quest mark) can be bought back by any member.
- **A ship caught on another ship or a wreck is stuck for good** (8.19b-ships): a ship already caught on another's outline can sail and turn off it.
- **Hangs, crashes and fatal errors** (1.2.1-1.2.4, 1.2.7-1.2.9): a long first word, a line that fits nothing, a zero-length sight line, a fatigue limit of 0, opening a pouch, the original's fatal errors and script faults: the game goes on.
- **Reads and writes outside the original's tables** (1.1.13, 1.1.18e, 1.1.20a, 1.1.21k, 1.2.11-1.2.13, 8.8c): the scripts' who -1 and who 6, the pack grid, the texture animation copy, the hull pieces' stack, the map's edge, the trait list: nothing is read or written past them.
- **Settings and saves torn at quit** (8.22): every file is written aside and moved into place whole.
- **The sheet shows 20 skills and 10 traits; the level-up lists 20 skills** (8.8a, 8.8b): the lists scroll, so every skill can be seen and raised (a skill must never become impossible to raise).
- **The town's view turns at the redraw rate** (8.20): the town turns at the original's pace on any machine.
- **Armour resistances count by body coverage** (8.13): the rule is the design's (as armour class) and stays; the item box shows the value worn beside each protection, e.g. "Protect Fire:20% (worn 3%)".
- **Stale texts left in a buffer** (1.1.15, 1.1.21l): nothing is shown where the original shows what a buffer held: no Classic can be made.
- **The program's own save faults: the members' quest flags and the level after a segment change** (D1, D2): the walk reads and writes the members' quest flags, and a save made after a segment change names the level the party is on.
- **Items an NPC gives were made whole and identified** (R2-writ): an item an NPC gives or sells is made as found, as the original's NetMsg_GIVEITEMTOPC_ makes it (the Miner's Permit comes back unidentified).
- **Misspelt names in the game's data** (cdmod typos): "Cursed Rapier -1", "Moat Piranha" and "Venomous Bat" spelt right; the yellow gem (item 163), named "Amethyst Gem" like the purple one, is the "Topaz Gem" (while both gems carry that name: a data file that renamed them keeps its own names).
- **A switch's key was neither used up nor given back** (R2-keys): a lock that uses its key up (the Stout Mines' drawer takes the writ) empties the slot, and a switch turned off gives its key back, as in the original.
- **A building's lines cannot be hurried** (171): a click on the dialog window or Space or Enter shows every waiting line at once and keeps it in the history; the script runs on, nothing is cleared.
- **The level-up hangs when every listed skill is at level 12** (G23): the skill pick is skipped when no listed skill can take a point, so the level-up goes on; the picks it could not spend are kept in the save and offered at the next level-up.
- **Thieves take quest items** (G27): a thief never takes a quest item (keys, idols, a quest's potion or ring: the kinds the original marks and those the scripts take); other items are still stolen.
- **Two spells misnamed in the program's ally-cure table** (100): the names were the program's own (CureDisease, CureBlindness for spells 3 and 18); they read Awaken and Exorcism, as the spell list does; play is unchanged.
- **A full map part gave a sound instead of the warning** (6.4): the map book shows the original's warning card (string 7613) when a part is full, as D6WarnSpoke_ does; the sound was our stand-in.
- **Slow doors and lifts; the Colosseum's turning room never turns on a fast display** (D-Q14, G13, Q14): on frames shorter than the design's 45 ms a MOVEENTITY counts its distance by the time and a turning part keeps the fraction of its step, so both move as on the design frame.
- **Spell effects and a blast's push last less on a fast display** (1.1.21d, 1.1.21e, 1.1.22): on frames shorter than 45 ms the effects step once per 45 ms of time and a push's end is tested on a 45 ms frame, so they last as on the design frame.
- **A blow from an empty hand slot stopped the program** (G40-hand): a member's blow from a hand with no slot (the bite's, cleared before it lands) reads the word before the items, as the original does: "out of reach", no fault.
- **The view stops turning left and right while it still looks up and down** (8.17, G22): while the look holds the cursor the system's pointer is held too, so the mouse's sideways motion has no screen edge; let go, the pointer is back where it was.
- **The fight and steal parchments named an unidentified item by its real name** (P-ready): the parchment names the item in hand (or in use, or just stolen) as the fight lines do, as the original's DrawReadyData_ does: a found weapon not yet identified shows its unknown name ("?Sword?").
- **Bugs the original's own patch (v1.0) fixed** (H-2, H-3, H-4, H-6, H-7, H-10, H-12, H-14): items lost in the inn's trading and the inn's gold copied, clicks during a guild's quest check, the Vampire's Ring's crash, the Eye of the Serpent purged, Scabban met outside his laboratory, Toad Village's credit and its tunnels, the rewards of Jathil and Grue Morde, the Shrine of Anephas altar lift, the vampire's bite out of range and the Spirit Shield with robes: fixed as the patch fixed them.
- **Gareth's dream scene is missing; the opening scene plays only once** (8.6, Q2, G7): the original plays the guide's scene in the first new game only; every new game plays it.
- **The master volume does not change the music** (5.17): the master volume sets the music's volume too.
- **The game stops in a fight against a Rogue Leader** (I3-hang): an arrow stuck in a member or a creature stayed on the ground's list of its place; when it fell out (a heal, the member's sheet opened, a death) it was filed there again and the game went round that list for ever; it now leaves the list when it sticks, as in the original.
- **A heal's line is missing from the fight's messages** (I3-heal): a heal's, a cure's or an affliction's line waited until the next damaging spell; it is shown when the spell lands, as the original sends it.
- **The experience lines are missing after a kill** (V15-award): a kill's (or a box's or a deed's) experience was given but no line "... Earns N Exp" showed; each member's line shows again, as the original shows it.

## The game's design, kept in both rule sets

Reported as bugs, these are how the game is made, and stay.

- **Armour resistances by body coverage (the rule)** (8.13): a piece of armour gives its resistance by the share of the body it covers, as armour class.
- **Create Portal, Teleport and Call of Home** (8.15): as the manual says: Call of Home outdoors only, one portal per region, the Pyramid of Cet (level 12) protected against teleportation.
- **The Warlock trains the Moon and Fiend schools** (8.14): the manual names those two; the class text is a switch (8.14).
- **Insanity needs a cure** (R4): as the manual says: a temple, Restore Health or Exorcism; it does not wear off.
- **Chest contents rolled again by a save and a load** (X5): saving and loading is the player's choice.
- **Toad Village, weapons breaking, hit point rolls and other reports** (8.7, Q13, S1, S5, S7, R5, R6, R8, R9, Q14, Q19, Q20): each is how the game is made.
- **Starting gold, Vanish, climbing, kiting, ledge skips** (E2, E11, E12, E15, E16): the player's own tactics.
- **A body saved while it sinks is gone after the load** (1.4.1): the load keeps the body with its rest and sink clocks; it vanishes when its time is up, as it does unsaved (a run of the original: saved again 3 s after the load, the body is there, fading).
- **A guild talk clears the NPCs' message ids** (1.5.14): nothing in play changes: the walk's awaited answers belong to the level left, which keeps them in its own saved part and reads them back on return.
- **The Leprechaun cries "Ye can't catch me" at every blow** (53): his script says the line each time he is attacked (NPC 97's ONACT 0), as a taunt; the line is not repeated by a fault.
- **Cursed armour and jewellery have a low armour class** (821-834): every cursed piece takes the number in its name as its armour class ("Leather Armor -1" gives -1), as the other cursed armours do.
- **Weapons with the same name in pairs** (443, 444, 487, 488): the second of each pair is the off-hand copy a monster wields (flag 0x20); players never get one, except 487 from the Boogres' trade, which is the same weapon.
- **Arrows doubled by a Ranger's Fletchery** (G26b): the trait adds one arrow a minute to the ready stack out of a fight, as the manual says (up to 50); no item is doubled.
- **The Stout Mines' guard keeps the writ** (S2): a run refuted it (repro 2): the guard gives the writ back and opens the shaft; the re-entry fault is D-S2.
- **A deleted member takes the only Signet of the Mavin** (G6): the original refuses to delete a member who carries a quest item (CheckDelPCInventory_: "bound" kinds, the Signet among them), so none is lost; both modes keep that refusal.
- **The Isle of Sands quest can be done only by climbing a tree or by killing Oakenmir** (Q9): Oakenmir's own script sends an evil party away ("Begone").
- **The Monkey Key is lost when the Inquisitor is crushed** (G9): the key is the Inquisitor's death drop and always falls where he dies.
- **Kol leaves without giving the Heretic's Key** (G34): Kol stands in two places on purpose, and the key is not needed to finish the game.
- **"Sanctus Kerah" is missing from the keyword list** (G39): keywords can be typed, as the game means them to be; the list learns only the words an NPC says.
- **King Freyedies' guards say odd lines** (G46): story text, as written.
- **The Serpin coins, the fourth monkey idol, the empty flask and the Serpent's Wand** (N1-N4): each has enough sources in the game: the idol falls when its keeper dies, Harespia drops the wand, and the guild master pays anyway.
- **An NPC attacked in a fight never talks again** (G5-mermaid): any attack on the mermaid ends her talk, as her script says.
- **The Serpent Temple's kitchen lift goes back on a second press** (G11): the temple's lifts go up and down while they are switched on; each has one button.
- **The crypt's fire-pit gate closes before the party gets through** (G14): a puzzle: the floor tiles switch the gate, with no timer.
- **Stuck in the crypt's water tombs** (G16): the way out is the gold key and its switch.
- **The Serpent's Wand is restricted after it is identified** (G33): the reporter took the report back; nothing blocks the wand.
- **Cancelling a role's training keeps the fee** (G43): the manual says the training fee is not refunded.
- **A Pixie's Dodge hampers friendly spells** (G41): Dodge works against blows and missiles only, as the manual describes it.
- **Only some skills rise by use** (G44): the skills used in blows and theft rise by use; the others rise at a level-up.
- **A monk cannot use the Book of Cure Poison** (G35): a book needs its school's skill, and Vinecraft is not a school a monk trains.
- **The Evil Eye needs Ctrl held on a member** (G36): Ctrl is the key that forces a target, as the manual says.
- **A monster's loot can be stolen before it dies** (G26h): Pickpocket is "the ability to steal from monsters" (the manual).
- **Mantraps follow the party to Ishad N'ha** (G42): creatures pursue the party; that is their rule.
- **Swinging doors knock the party about; a chest propping a door is pushed away** (G12): a moving door pushes whatever stands in its way.
- **Nights are dark and time cannot be skipped** (T12): the original has no rest or time skip; a wish, not a fault.
- **Creation lets an ability reach 18** (G26e, G48): the manual: an attribute ranges from 1 to 18.
- **Some traits, flight and alignment never come into play** (GD5): content the game's makers cut before its release; nothing in play refers to it.
- **Xydusa lured into a lift, crates stacked under a portcullis, Reset Adventures as a new game plus** (G3, A4, 192): the player's own tactics, as the game allows them; Reset Adventures is offered for playing again.
- **A lift sticks half the time** (154): a ride takes about 26 seconds, and a pull during the ride does nothing, as in the original.
- **Switching from Magic to Weapon refills the mana bar** (I3-mana): the second bar shows the readied spell's school's mana only while a spell is readied, and the stamina otherwise, as the original's party panel does; our help line over the bar now says which ("Stamina 38/40", "Mana (Fire) 12/30"), and the enhanced look draws the stamina amber.
- **No key to attack** (I3-key): the original has none: in the fight mode a click on a creature attacks it; we added one in both modes, Attack (F): a click's order on the creature under the pointer, else on the nearest foe in reach in front.

## Not reproduced

We tried these in the original game and in this program and could not make them happen. If you meet one, please send a save made just
before it or a short video ([REPORTING.md](REPORTING.md) also shows how to mark the spot in the game).

- **Trolls walk into damaged walls**: no place is known.
- **The vat in the Colosseum counts as above the water**: no place is known.
- **Creatures' models reach into doors and altars**: no place is known.
- **The Stout Mines' trolley stays stuck after a ride with nobody in it, its lever no longer answering**: a ride with nobody in it came back and the lever worked again in our tests.
- **A crash when entering or leaving a place, going back to town or loading a map**: players of the original reported these; the program's loading is written anew and has not crashed in our runs.
- **Odd movement in water**: the swimming and the sinking follow the original's rules.
- **A secret door shows because it is lit lighter or darker than the wall around it**: each door carries its own light in the level's data, as in the original; a save in front of the door tells us which one.
- **A quest in the crab hunt cannot be finished**: no quest of the game names the crabs; tell us whose quest it was.
- **A member sinks into the roof of the crypt's lift**: standing on the roof, inside it and under it, nobody sank in our tests.
- **A member is thrown out of Skull Castle's eye sockets**: a party standing a minute in each socket did not move in our tests.
- **Chests moved in a dungeon are gone after leaving it**: chests pushed by walking in Shurugeon and in the Serpent Temple stayed where they were pushed after saving and loading, and after leaving the level and coming back, in our tests.
- **The game stops at Kerah after she asks for Holy Water**: nothing stopped in four tries, and handing her the water cured her and she left.
- **At the Portal of Isis only Cet comes, and Kerah never appears**: after the narrator Kerah appeared at the portal in our tests.
- **The Serpent Temple's left path is blocked by a false Xydusa**: the decoy went away, and the west skull lever opened its gate in our tests.
- **G'Ezerred Ra's room in Skull Castle stays locked after he gets the Holy Relic**: with the party beside him through his scene, the way out opened in our tests.
- **The pit in the Shrine of Anephas cannot be crossed**: a party walked into the Pit Trap Room and down into the pit in our tests; we found no place where it would be stuck.
- **The door of Skull Island's castle stays shut after monsters were crushed in it**: its lever took the party in, in our tests.
- **Toad villagers block the only tunnel for good**: in a minute and a half the toads in their village stood still or took a few steps, as they do in the original game, in our tests.
- **The party is caught under water (the Temple of Serpents, Skull Castle's playroom pool, the Dragon Spire's pool)**: a party swam about freely at each place we tried; the collision is the original's.
- **Monsters walk under water**: none did at the water places we watched.
- **The cursor stays red after holding Ctrl, with the refusal sound**: Ctrl forces a target while it is held; we found no way to leave the cursor red.
- **The Glowstone is missing from a Sunken City chest**: the Glowstone is a fixed item of its two chests, which no roll changes; we could not make it go missing.
- **The Colanth, with the Eye of the Serpent, is gone after leaving its level**: leaving its level and coming back, the Colanth was there with the Eye in our tests; the Eye itself is kept since the original's patch.

## The original program, not the game

These came from the original program's own screen, renderer, mouse or set-up on today's machines. This program has its own, so they
do not happen here.

- **The game minimizes when the cursor goes onto a second monitor**: the original's full screen loses the focus; this program runs in its own window.
- **Crashes and freezes when the game starts on a modern Windows**: the original's DirectDraw, DirectPlay and installer; this program has its own window, sound and set-up.
- **A crash while the game detects a Radeon card**: the original's Direct3D detection; this program has its own renderer.
- **An error of the program with an unofficial deep6.exe**: the original program only; this program does not run it.
- **A click on the town's automap hangs the game**: the original's screen under a DirectDraw wrapper; this program's map is its own.
- **Wine ignores the mouse's clicks**: this program has a native Linux build.
- **The mouse needs a fan's patch; a hotfix resets the settings**: this program reads the mouse itself and keeps its own settings file.
- **The figure at the top left is blank after quitting to the menu and loading**: a DirectDraw surface the original lost.
- **Picking things in the world needs the software renderer**: the original's Direct3D picking; this program picks with its own renderer.
- **No 4:3, no window and few resolutions**: this program runs in a window or full screen at any size.
- **The mouse lags and has a dead zone**: the GOG release's mouse patch; this program reads the mouse itself.
- **Waterfalls have gaps and the water is opaque**: the original's renderers; this program draws the world itself.
- **Torchlight lights about a foot around the party**: the light of the original's Direct3D path; this program follows the original's software renderer.
- **Textures and light are missing on dark tiles**: the original's renderer.
- **The underwater ruins slow the game down badly**: the original renderer's speed.
- **A crash when touching a crypt wall**: the original's software renderer, which this program does not use.
- **The dungeons are too dark with Direct3D**: a Direct3D option of the original; this program has its own brightness setting.
- **The town's buildings will not open**: the original's town video masks on some machines; this program's town screens are its own.
- **GOG's cloud saves were removed**: a feature of GOG's service, not of the game.
