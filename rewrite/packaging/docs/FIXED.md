# The Fixed rules

New games play with the **Fixed** rules by default: the original game with its gameplay bugs fixed. **Classic** keeps the original's
rules, bugs included. Both fix the bugs that damage saved games or stop the game.

Choose the rules of new games with "Rules for new games" on the launcher's Files page or the game's settings' Gameplay page, or in the
settings file (`rules`: `"fixed"` or
`"classic"`; [SETTINGS.md](SETTINGS.md)). A saved game keeps the rules it was started with; a game saved by the original or by an
earlier version plays Classic. "Rules for this game" on the same page switches the game being played: a copy is kept first. Saved games stay
in the original's format either way.

This list is made from the program's own table of the rules; each entry gives its id: name it when you report a problem with a fix.

## What Fixed changes

- **Trap kind 2 always casts spell 93** (1.1.18c)
  - The original: every trap of kind 2 casts spell 93: the spell is chosen by the trap's power, which is negative there.
  - Now: the spell follows the trap's level, as the code meant: below 4 spell 93, 4 to 8 spell 98, 9 and up spell 102.
- **Ally spell 84 needs a target both lying down and alive** (1.1.16)
  - The original: allied creatures never cast that spell.
  - Now: allies cast it on a fallen companion.
- **A temple rebirth always costs a point of ability 5** (1.1.21h)
  - The original: the fifth ability's loss skips the random test the others take.
  - Now: the fifth ability takes the same test as the others.
- **A load restarts every NPC's script** (1.5.3)
  - The original: NPCs stand still or start their errands again after a load.
  - Now: the saved queue (the save holds it) is restored.
- **A raft or ship takes another creature's bump** (1.5.4)
  - The original: the boat jerks at a bump far away.
  - Now: a boat takes only its own bumps.
- **Medkawa walks again after every talk** (8.4)
  - The original: the NPC runs about after each talk.
  - Now: the NPC stays where the talk left him.
- **Several levels before a guild visit give one round of training** (8.10)
  - The original: the training of every level but one is lost.
  - Now: each untrained level is counted and trained at the guild (new save data).
- **The level-up screen has no Back** (8.11a)
  - The original: a misclick on the level-up cannot be undone.
  - Now: Back undoes the player's choices on that level; it never rolls again.
- **The world runs while a member levels up** (8.11b)
  - The original: creatures attack during the level-up.
  - Now: the world waits while the level-up is open.
- **Horses carry the party up ladders** (8.19a)
  - The original: riders climb ladders on horseback.
  - Now: a rider cannot climb a ladder.
- **Selling to an NPC and buying back makes money** (X1)
  - The original: with the Merchant trait an NPC sells an item back below what it paid for it.
  - Now: an NPC never sells an item back below what it paid.
- **Shop and guild items sell for more than they cost** (X2)
  - The original: the sale price counts the kind's own resistances, heft and regeneration as added enchantments.
  - Now: the sale price counts only added enchantments: resistances, heft and regeneration less the kind's own (one shop run first).
- **Quest items can be bought back from NPCs** (X3)
  - The original: an NPC resells an item it received for a quest (the Dragon Arrow, dragon ore for more Dragon Plates).
  - Now: an NPC never resells a quest item it was given (one a script takes or waits for); other gifts are resold as in the original.
- **The Golden Lamp gives more wishes when dropped and picked up** (X4)
  - The original: the Genie's count of three wishes is lost with a lamp put on the ground.
  - Now: the wish count stays with the lamp.
- **Summoned creatures carry loot** (X7)
  - The original: a summoned creature gets loot like any other, which can be stolen (stat ankhs).
  - Now: summoned creatures carry no loot.
- **A poor NPC pays more than its purse** (X1b)
  - The original: an NPC short of money pays its purse and a tenth of the rest, and its purse stops at 0, so the tenth is money from nothing.
  - Now: an NPC pays at most what its purse holds.
- **An item sold to a shop and bought back is fresh** (G26c)
  - The original: a shop keeps only the kind, so an item that was invoked comes back able to teach again (the Amulet of Holding's Strength, again and again).
  - Now: a shop keeps an invoked item apart with its mark, and it comes back invoked.
- **The Evil Eye comes back fresh from its socket** (X6)
  - The original: the socket gives back a new Eye, so an Eye that was invoked can be invoked again.
  - Now: the socket gives back the same Eye, its marks kept.
- **An added spell is always priced as a Zap** (1.1.21i)
  - The original: a Flamestrike or Iceball the magic shop added counts at the Zap's 200 a charge in the sale price.
  - Now: an added spell counts at its own rate: Flamestrike 300, Iceball 400 a charge, as the magic shop asks for them.
- **Kill quests: the target killed early, a member away at the kill** (8.5)
  - The original: a guild never offers a kill quest whose target is already dead, and a member who held the quest but was away at the kill is never paid.
  - Now: the guild offers the quest and pays it at once, and pays a holder who was away at the kill on return.
- **Rumphy pays his experience and treasure at every death** (G47)
  - The original: Rumphy's ghost reforms by the level's design and pays its experience and drops its treasure again at each death, a farm.
  - Now: he still reforms, but only the first kill pays and drops treasure; at his death the game's own unused line 1130 says that the remnants of the ghost begin to reform.
- **Curses with period 0 never act** (H-4b)
  - The original: the Vampire's Ring and the Stone of Clover have a curse period of 0: the CD game crashed on it, v1.00 skips it, so their drain never comes.
  - Now: their curse drains a hit point every 10 ticks of the worn items' clock.
- **Level 10's levers make a Gold Scorpion at every pull** (RU-3)
  - The original: levers W3, W4 and W5 of level 10 call up a Gold Scorpion (3,454 experience) each time they are pulled, a farm.
  - Now: each of the three levers works once and calls up its scorpion once.
- **A role quest begun opens that role's guild** (R10)
  - The original: a member who begins an elite role's quest may join its guild at once, and keeps the membership when the quest is cancelled.
  - Now: a role opens its guild once the member has risen to it, as the manual says ("as they ascend to the elite roles").
- **Reset Adventures drops a member's former classes** (G49)
  - The original: the reset zeroes the levels of the roles a member held, so a member who changed class loses its former class.
  - Now: the reset keeps the roles' levels, as the manual says it leaves the characters untouched.
- **A drop in the town while a shop is open brings back what was bought** (G26a)
  - The original: an item dropped from a sheet in the town reads the armory's file into the open shop's list, so what was bought in this visit is for sale again.
  - Now: the open shop's list is written first and read back after the drop, so it stays as it is.
- **Call of Home is one way** (76)
  - The original: Call of Home takes the party to town and no further: the spell keeps the place it left, but nothing reads it (an unfinished return).
  - Now: Call of Home cast in town from a member's spell book takes the party back to where the last Call of Home called it from, once, at the spell's mana (the place is kept, in the saved game too, until that trip uses it up or the next Call of Home replaces it).
- **A pouch holds nothing** (2.2.4)
  - The original: a pouch is an unfinished feature: it holds no items, opening it shows the member's own pack (the original stops the game there), and a dropped pouch is lost, since the Pouch has no model.
  - Now: a pouch holds 16 cells (two rows of the pack's grid) of small things: no weapon but a wand or rod, no armour, jewellery, light, gold or other pouch; what it holds weighs in full and goes with it when it is dropped, given or stolen; a dropped pouch lies on the ground as the game's unused leather pack model and is picked up with what it holds; an NPC does not buy a pouch that holds something.
- **Coming back from the isle's shrine by its lever lands the party in a flooded room** (Q6)
  - The original: the level keeps the party's place inside the shrine, which on the next level is the flooded lever room: the party arrives under water and drowns (so the shrine cannot be visited twice, Q7).
  - Now: the party arrives in the dry room below the flooded lever room, at the foot of the way up into it.
- **A vampire's bite is out of reach without a thrown weapon** (G40)
  - The original: the frame's re-quiver clears the bite's hand of a member with no thrown weapon, so the bite lands with no weapon and stops "out of reach".
  - Now: a bite under way keeps its hand until the blow lands.
- **An item that falls onto a low object rests on its top** (KD-1)
  - The original: an item a member drops or a creature leaves lies on top of a crate or a headstone, where it can be hard to see or reach.
  - Now: items dropped by members and creatures' loot slide off an object's top and land beside it; items the level places on purpose stay.
- **A ladder cannot be climbed down** (G17)
  - The original: every step on a ladder climbs up; the only way down is to let go and fall, with the fall's damage (the windmill's ladder).
  - Now: a step backwards on a ladder climbs down; turning away still lets go.
- **An NPC left alone holds back the random encounters** (R2-encounters)
  - The original: an NPC that has left the party (Brahmar on level 3) is told every half second that it is alone, and each time holds the random encounters for a minute, so none comes.
  - Now: an NPC told it is alone holds nothing; a talk still holds the encounters.
- **A building's greeting and reminders repeat at every member switch** (171)
  - The original: the guildmaster's script starts again for each member steered, so the opening lines and every open quest's reminder are said again, input blocked meanwhile.
  - Now: during one visit a line already said to that member is not said again, and the opening greeting is said once (the script still runs: quest checks and rewards happen).
- **Looking up or down tips the view over** (V-pitch)
  - The original: the view tilts to 290 steps of a 1,024-step turn (about 102 degrees), past straight up or down: the picture turns over, the sky's colour jumps, and walking forward on the ground goes backwards because the step follows the tipped view.
  - Now: the view stops at 248 steps (about 87 degrees), just short of straight up or down, and walking on the ground follows the heading whatever the tilt (swimming and flying still go where the view looks).

### Text and display

- **A fade start of 128 or more is read as a signed byte** (1.1.4)
  - The original: the creature flashes see-through for one frame.
  - Now: the fade starts where it should.
- **A light beam is cut at its reach, then reset to full length** (1.1.17a)
  - The original: the beam overshoots.
  - Now: the beam stops at its reach.
- **The collapse effect starts at the cylinder model's first frame** (1.1.17b)
  - The original: its first frames look wrong.
  - Now: it starts at its own first frame.
- **Lightning clears another effect's trail mark** (1.1.17c)
  - The original: another effect's trail is cut short.
  - Now: lightning clears only its own mark.
- **Bounce and slide effects add the clipped place** (1.1.17d)
  - The original: an effect jumps at a wall.
  - Now: the effect stays at the wall.
- **An event's effect at a member climbs when repeated** (1.1.18a)
  - The original: EFXATPC lifts the spell spot by three quarters of the height on every run.
  - Now: the spot is lifted once.
- **Changing robes on the sheet loses the body's animation fix-ups** (1.1.23)
  - The original: wrong walk animations until the level is loaded again.
  - Now: the fix-ups are kept.
- **The sheet has no ship form** (1.1.24)
  - The original: a member in ship form shows a body on the sheet.
  - Now: the sheet shows the ship.
- **Sprite light is a byte** (1.1.25)
  - The original: some sprites go black at extreme lights.
  - Now: the light is held to its range.
- **A load keeps the walk's bob and view catch-up** (1.5.5)
  - The original: the view is a little off after a load.
  - Now: a load starts the view afresh.
- **A segment keeps other models' heights** (1.5.11)
  - The original: creatures stand at a wrong height after a level load.
  - Now: each model's own height.
- **The journal lists three classes at most** (8.9)
  - The original: a fourth class is missing from the journal.
  - Now: every class is listed: the current one and the three highest others, the rest on the experience page's further pages (its page arrows).
- **The Warlock's class text promises all the schools** (8.14)
  - The original: the text says "all the different varieties"; the Warlock trains the Moon and Fiend schools (the design, as the manual says).
  - Now: the class text names the Moon and Fiend schools.
- **The view distance's and the mouse axis' keys act behind questions and books** (6.13)
  - The original: the keypad's + and - change the view distance (and Tab the mouse's up-down axis) behind a question, a book, the sheet or a town's screen.
  - Now: those keys act only in the world's own view; a key held over a screen acts when the screen closes.
- **A prop's looping sound plays on after the prop is gone** (PB-creak)
  - The original: a prop removed or replaced while its looping sound plays leaves the sound looping for good (a creaking loop in Skull Castle).
  - Now: the sound is stopped when its prop is gone.
- **The steal parchment names a stolen item that left its slot after another item** (P-steal)
  - The original: after a theft the parchment names the item by whatever entry now sits in the slot it landed in, so another item's state or own name can show.
  - Now: once the stolen item has left its slot, the parchment shows its kind's unknown name, never another item's.

## Fixed in both modes

These protect your saved games or keep the game running; Classic has them too.

- **The Pyramid of Cet's teleporter stays on after the game is won** (H-11)
  - The original: a party that goes back into the Pyramid after the end is thrown out or trapped (the v1.0 patch's level-12 exception is not carried).
  - Now: on level 12, once the game is won, trigger 89 and bound area 52 are disarmed, as the patched game does.
- **Enchantments are not removed on the return to town** (H-13)
  - The original: Toughen's extra hit points come back to town above the maximum and stay until a heal.
  - Now: the return to town removes every enchantment, as the patched game does.
- **A pouch given by an NPC goes into the fist's slot** (1.1.21g)
  - The original: the pouch never shows in the pack and is lost at the next change of equipment.
  - Now: the pouch goes into a free pack slot.
- **The spell memory's step loop never ends** (1.2.5)
  - The original: a memory whose first entry is empty, with spells behind it and no mana for any, hangs the game.
  - Now: the step stops after five turns.
- **The Stout Mines' guard keeps out a party that left the mines another way** (D-S2)
  - The original: world state 3,30 still says the party is inside: the writ put in the level-3 drawer comes back with "Some 'o yer friends are still outside..." for good.
  - Now: the writ put in the level-3 drawer clears 3,30 (a party at that drawer is outside), so the guard lets the party in again.
- **Torin keeps every Dragon Arrow and his stock fills** (8.2)
  - The original: later arrows are refused and the quest is stuck.
  - Now: Torin takes a Dragon Arrow even with his stock full (in its last entry), so every member can hand theirs in.
- **Only one Samurai Baton per game** (Q12)
  - The original: the guildmaster takes the only baton, so a second Samurai can never finish the role's quest.
  - Now: the guildmaster leaves the baton with the new Samurai after the promotion, so it can be handed on.
- **A shop won't sell back a class-restricted quest item** (S3)
  - The original: a quest item sold by mistake cannot be bought back when the member's class may not use it (the Ring of Saints), and the quest cannot be finished.
  - Now: a quest item (a kind the scripts take or wait for, or the kind's quest mark) can be bought back by any member.
- **A ship caught on another ship or a wreck is stuck for good** (8.19b-ships)
  - The original: a ship whose outline already cuts into another's (the Marooned Shipwreck by Talrik's camp) can neither sail nor turn, and "Going ashore..." leaves the party aboard.
  - Now: a ship already caught on another's outline can sail and turn off it.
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

## The design, kept in both modes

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

## Mod guards

A mod (such as Ludmeister's mod v1.1, converted from your copy: [SETTINGS.md](SETTINGS.md)) may choose formulas from a fixed list. Classic plays
a mod's formula exactly as the mod has it, slips included; Fixed guards these slips. They change nothing in a game without such a mod.

- **A mod's spell level below 0** (LM-1b)
  - Classic: with a mod's spell level "skill less 2" (Ludmeister's mod), a skill of 1 in a school outside the class's schools gives spell level -1; the program then counts the spells to learn below that level, none, and makes the level 0.
  - Fixed: the level is 0 at once; the school offers nothing either way.
- **A mod's skill picks at least 2** (LM-2b)
  - Classic: with a mod's skill picks "a quarter of Intelligence plus half the level" (Ludmeister's mod), a level gives at least 2 picks, as the mod's program has it.
  - Fixed: at least 1, as the mod's readme says.
