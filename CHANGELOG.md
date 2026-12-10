# Changelog

All notable changes of Wizards & Warriors Enhanced, newest first. Versions follow [Semantic Versioning](https://semver.org/);
the version is set once, in `Directory.Build.props` (`Version`), and the program prints it with `--version`.

## 1.0.2 (2026-12-10)

- **Fixed in both modes:** the inn's and the shipyard's pictures (and a translated location picture larger than its frame) ran past the
  town's view over the portraits' column and the bottom bar; they are cut at the view, as the original draws them (GitHub issue #1).
- **Translations:** the settings' window size ("1280 x 720") and smoothing ("4x") take their sign from the translation
  (`settings.value.size`, `settings.value.times` in `translation.json`), so a translation whose font draws the Latin "x" as another letter
  can choose its own (GitHub issue #1).

## 1.0.1 (2026-12-10)

- **Documents:** FIXED.md and SETTINGS.md are in the repository's `docs` folder too, linked from the README; FIXED.md names no file of ours
  that is not published.
- **Fixed in both modes:** an item taken from a level came back after a save and a load; an item dropped on the ground lost its own record
  (charges, condition, its name) when the level was left or the game saved and loaded.
- **Fixed in both modes:** Call of Home did nothing: the spell now takes the party to the caster's home town, as in the original.
- **Fixed in both modes:** a translated text with letters the game's own font lacks (Cyrillic in `translation.json`, say) no longer stops
  the program when drawn with *Interface text* set to the game's own letters: such a letter shows as "?" (GitHub issue #1).

## 1.0.0 (2026-12-10)

- **Classic and Fixed rules:** new games play **Fixed** by default, the original with its known bugs and exploits fixed, each one a rule of
  its own (`FIXED.md` in the docs lists them, generated from the program's table); **Classic** keeps the original's rules. Both fix what damages
  saves, loses items or quests for good, or stops the game. A save keeps the rules its game was started with (in a small record the original
  ignores; the original's and 0.9.0's saves play Classic); "Rules for new games" is on the launcher's Files page and in the settings, and
  "Rules for this game" switches a running game, a copy of the save kept first.
- **Launcher:** the ‹ › buttons fit their rows on a page with many rows (Display), the line under a folder row stays inside its frame, and
  "Wizards & Warriors was not found" goes once the game folder is found.
- **Linux x64** is a supported release like Windows: the "experimental" label is gone.
- **Ludmeister's mod v1.1:** a game folder patched with the mod (its `deep6.exe` and three data files) plays it in full: the mod's
  `deep6.exe` is recognised by its exact contents and read like the GOG build (its experience and skill tables), and its four formula changes
  (spell levels, skill picks per level, random encounter rates, the Quick Learner) are rules of their own beside Fixed or Classic. A save keeps
  whether its game was started with the mod and says so when loaded in a folder that differs; the launcher names the mod on the game folder
  line (SETTINGS.md, "Ludmeister's mod").
- **Translations:** a `deep6.exe` edited only in its text and data (a fan translation's names) is accepted and read as the original reads
  it; the launcher names the part of any other file that differs and does not offer Play (before, any edited file stopped New Game
  without a word).
- **Translations:** this program's own words in the game's window can be translated with a `translation.json` beside the settings: the
  tooltips' names, the settings menu (rows, values, lines, the Keys page's actions and key names), the main and in-game menus and the page of
  ours in the options book (`docs/translation.example.json` lists every text with its English; SETTINGS.md, "Translating the interface").
- **Saves:** the members' quest flags are kept by a save and a load; a save made after a change of level names the level the party is on.
- **The return to town** ends the members' enchantments, as in the original (Toughen no longer leaves hit points above the maximum).
- **Quests:** Torin takes a Dragon Arrow from every member, even with his stock full; the guildmaster leaves the Samurai baton with the new
  Samurai; the Stout Mines' guard lets a party back in after it left the mines another way; the writ and other items an NPC gives come back
  as found (unidentified), as in the original.
- **Items:** a Pouch given by an NPC goes into the pack instead of being lost.
- **Items:** the fight parchment, and the steal mode's after a theft, name an item not yet identified by its unknown name ("?Sword?"), as the
  fight lines and the original do; they showed the real name before.
- **Fixed mode, the steal parchment:** once a stolen item has left the slot it landed in, the parchment names it by its own kind (its unknown
  name), not by whatever item now sits in that slot, as the original does.
- **Names:** "Cursed Rapier -1", "Moat Piranha" and "Venomous Bat" are spelt right; the yellow gem is the "Topaz Gem".
- **Fixed in both modes:** the Pyramid of Cet's teleporter is off after the game is won; the spell memory's step no longer hangs when no
  spell has mana; the level-up goes on when every listed skill is at level 12; thieves never take quest items; doors, lifts, the
  Colosseum's turning room, spell effects and a blast's push keep the design's pace on fast displays; the view keeps turning during a long
  mouse look (the system pointer is held while the look holds the cursor).
- **Fixed in both modes (2):** a quest item sold to a shop by mistake can be bought back by any member; the skill picks a level-up could not
  spend wait in the save for the member's next level-up.
- **The Fixed rules** also correct: NPCs' trade prices (a haggler's buy-back never below what the NPC paid, a poor NPC pays its purse, a
  quest item given is not resold, a shop counts only added enchantments and prices an added spell by its kind); a used item sold and bought back stays
  used, and the Evil Eye comes back from its socket as it went in; a drop in the town no longer brings back what was just bought; kill
  quests are offered when the target is already dead and pay a holder who was away; the Spirit of Rumphy pays his experience once and
  says, at his death, the game's own unused line that he reforms; the Golden Lamp's three wishes stay with the lamp; level 10's scorpion
  levers work once; a role quest begun no longer opens its guild; Reset Adventures keeps former classes; Medkawa stays after his talk; a
  temple rebirth takes the fifth ability only by the willpower test; the Vampire's Ring and the Stone of Clover drain as other cursed items
  do; a load keeps walking NPCs walking, starts the view afresh, gives creatures their own height.
- **Fixed in both modes:** a blow from a hand whose weapon slot was cleared (a bite under way after a change of class) no longer stops the
  program.
- **Fixed mode, fights and effects:** a light beam stops at its reach; a collapse starts at its own first frame; lightning leaves other
  effects' trails; bouncing and sliding effects stay at a wall; an event's effect at a member leaves the member where it stands; a fade start
  of 128 or more is the most see-through, not a flash; sprites keep their light at the extremes; a bite under way keeps its hand; allies cast
  Stone to Flesh on a companion turned to stone; summoned creatures carry no loot.
- **Fixed mode, the world:** an item dropped on a low object (a crate, a headstone) slides off it; a step back on a ladder climbs down; a
  rider takes no hold of a ladder; a standing raft or ship takes no other creature's bump; a gone object's looping sound stops; an NPC that has left
  the party no longer holds back the random encounters (level 3).
- **Fixed mode, the interface:** the journal lists a fourth class; the world waits while a member levels up; the view-distance keys don't act
  behind a question or a book; the sheet shows the ship's form at sea and keeps a body's animation fix-ups after a change of robes.
- **Buildings, both modes:** a click on the dialog window, or Space or Enter, shows the guildmaster's waiting lines at once (they stay in the
  history, and the quest checks and rewards still happen); a guild's training line says "already trained" for that guild's own training.
- **Fixed mode, the town and the level-up:** several levels gained before a guild visit give a round of training each; the level-up's
  dialogs have a Back ball that undoes the choices made on that level (nothing is rolled again); during one visit a guildmaster does not
  repeat a line to a member who heard it, and greets with the opening lines once.
- **Ships, both modes:** a ship whose outline is caught on another ship or a wreck (the Marooned Shipwreck by Talrik's camp) can turn and
  sail off it; the original holds it there for good and "Going ashore..." leaves the party aboard, a soft lock, so Classic has the fix too.
- **The item box** (both modes) shows beside each protection what it gives worn: armour counts by the share of the body it covers, so Fire
  20% on boots gives 3% ("Protect Fire:20% (worn 3%)"); a weapon's, a shield's or clothing's protections give none.
- **Fixed mode:** the Warlock's class text at creation names the Moon and Fiend schools, the ones its guild trains.
- **Both modes:** a body saved while it sinks is there after the load and vanishes when its time is up, as in the original (a run of the
  original showed the load keeps it; the earlier Classic drop is gone).
- **Fixed mode:** a reformed Spirit of Rumphy drops no treasure (only his first death does); the five kill quests whose guild checks the
  level's own mark of the creature's death (the Werewolf, Doshi-Gin, Bloodbeard, Xydusa, the Hydra) are offered and paid late like the
  others.
- **Both modes:** a member who died stays dead after a change of level. Before, the next level (and a save made there) brought the member
  back at 0 hit points: no blow could hurt it, so a fight around it never ended and the party was never counted as wiped out.
- **Names, modified data:** the yellow gem is renamed "Topaz Gem" only while both gems are named "Amethyst Gem"; a data file that renamed
  them itself (Ludmeister's mod: 164 "Topaz Gem") keeps its own names instead of showing two Topaz Gems.

## 0.9.0 (first public release)

The first public release of the rewrite: a new program in C# (.NET 10) that plays Wizards & Warriors (Heuristic Park, 2000) from the
player's own copy of the game. No game data is included.

- **The game from start to play:** the original's front end (the logo, the intro movie, the main menu), a new party, loading and saving
  in the original's save format, the towns, the guilds and the shops, the levels and their walk, the fights, the spells, the items,
  the creatures' decisions, the scripts and events of the levels.
- **The original's rules, checked against it:** the game's rules are rewritten from the original program and compared with it, function
  by function and on recorded sessions (`docs/faithfulness.md`).
- **Its own renderer and platform:** SDL3 for the window, input and sound; a GPU renderer (Direct3D 12 or Vulkan through SDL_GPU) at any
  window size, and a software renderer when no GPU path is available; the game's music (its MP3 tracks), speech and sounds; the game's
  Bink movies, decoded by the program's own decoder.
- **Problem reports:** Ctrl-F12 in the game, or the launcher's "make a problem report" (also offered after a crash), packs the logs, the settings, the last saved game, a screenshot and an input recording into a zip beside the program, to attach to a GitHub issue; nothing is sent. A developer plays the recording back frame by frame. The game and the launcher open no console window (`--log-window` shows one). The launcher's Gameplay page is gone: those are the game's own options, set in its options book.
- **Saves keep more of the game:** a save now keeps which NPCs died (the scripts that ask about them answer the same after a load), each member's remembered spells and special ability, the Light and Spirit Eye spells, a vampire's bonus, the view's pitch, each member's fight target, a body being dragged and an inspected trap; the shops' stock is part of the saved game (what was bought or sold is still so after a load, and a new game starts from the shipped stock); the remembered spells and the spell ball's choice also survive the move to another part of a level.
- **The settings on every screen:** Alt-T (rebindable on the Keys page) opens the game's settings over the logo, the intro, the main menu, character creation, the town hub, every building, the load screen, the world, the sheet and the map; the game waits under them, dimmed, and goes on exactly as it was when they close. Escape opens them too on the town's and the front end's screens, where the original gives Escape no use; where it has one (a talk, a typed name, the guide's scene, the credits) it is unchanged. The original's options book refuses the key while it is open (closing the book writes its own page).
- **Interface look: Enhanced / Original:** the first row of the Display page (launcher and game) and Ctrl-F9 on every screen switch the interface to the original's look (`sharp` pixels, the town 4:3, black sides) and back to your own choices, kept in `settings.json` (`display.interfaceLook`, `display.enhancedLook`); a part changed by hand in the original's look reads Custom.
- **HD interface text:** every text of the interface is drawn afresh at the window's resolution in EB Garamond (bundled, SIL Open Font License), in the original's places, colours and sizes, with the original fonts' measured shadows, outlines and plates, by both renderers from the same laid-out runs (`display.text` `"hd"`, the default; *Interface text* on the Display page, `--text`). `"hdOriginal"` draws the game's own letters smoothed at run time (the Original look's lettering), `"original"` the plain pixels. The lines break as the original breaks them, but the message windows (the world's, the buildings', the town guide's) lay their messages out afresh at the HD width; a line too wide is made smaller, then narrower, and only then cut. Names the original cuts are shown whole when they fit (KNOWN-DIFFERENCES.md). Tooltips are a size larger than the original's tag letters; an ability's "+" and arrows keep the original's gap to its number.
- **Settings in the player's words:** the game's settings have the pages Display, Mouse, Keys, Gameplay and Sound, the launcher Files, Display
  and Sound; every row explains itself in the line under the rows (the launcher's notice) when you point at it or select it. The Gameplay page
  shows the original's options by its own names (Random monsters Seldom/Average/Often, Monster difficulty, Safeguard mode Safe/Protected/Guarded/
  Deathmatch, View distance near to far, Game speed real time to slow time, Movement arrows, Look/move cursors) and the tooltips; the Keys page
  reads Forward, Step left, Time key, Override and so on (the `keys.map` names are unchanged). The mouse's Sensitivity (0.25 to 3) and Invert
  up-down act on the look (a scripted run keeps the original's 1 and off). Gamma is called Brightness. The GPU driver is on the launcher only,
  under Advanced; the renderer, the debug camera (now off by default, `--debug-views on`), its tactical pick and the up-down dead zone are
  for testing: kept in `settings.json` and on the command line (SETTINGS.md, "Advanced / for testing").
- **HD text after the first play test:** the arrows of the creation screen's abilities and the typing caret are the original font's own glyphs
  (no empty boxes); typed text stays still while the caret blinks; tooltips are sized to their HD text, centred both ways, with a fine darker
  edge; the message windows and wrapped panels break their lines at the HD widths (the game's own message lines are unchanged); the world's
  reply list is a little smaller; the settings' Keys page lays its 32 rows in two columns (its rows overlapped, in every lettering), every row
  of our settings is sized to fit its box at any window size, and Ctrl-F10/F11/F12 work over the settings.
- **Glitch marks and an inspect box:** Ctrl-F11 pauses the game so you can click the spot that looks wrong and type a note; the mark keeps the frame, the spot, a picture and what is under it (the model or building and its original file, the creature's or item's record, the interface element and its picture), and the next problem report holds it, so a developer can replay your run to that frame. Ctrl-F10 shows the same facts live in a box by the pointer.
- **A launcher** that finds the game folder and sets the paths and options before the game starts; `Wizards & Warriors Enhanced Launcher.exe`
  opens it as a program of its own. It is drawn at 1280 x 720 (scaled to the window, 960 x 540 at the smallest) in Cinzel and EB Garamond, with
  places for a painted background and plates, and tells you when GOG lists the game at a folder that is no longer there.
- **A crisp interface at any size:** the original's 640 x 480 screens fill the window sharp-bilinear by default (`display.uiScaling`
  `"sharp"`: each pixel a flat block, only the screen pixel where two meet blended), so text and thin lines stay crisp at 1.5x or
  2.25x where `"smooth"` blurred them; `"smooth"`, `"integer"` (whole steps) and an upscaler that runs on the graphics card over your own
  copy of the art, `"fsr"` (AMD FidelityFX Super Resolution 1), can be chosen on the launcher's Display page or in the
  game's menu. A settings file that already says `"smooth"` keeps smooth. (An xBRZ upscaler was tried and is not included: its licence, GPL-3.0-only,
  would have made the whole program GPL-3.0-only. A settings file that says `"xbrz"` loads as `"sharp"`.)
- **Wide screens:** the world's view fills any window; in the towns the original's view is shown unchanged with the panels at the window's
  edges, and the space beside it, and beside every other 4:3 screen, is a soft blurred copy of the picture (settings *Town view* and
  *Side bands* give the original's 4:3 look back).
- **The look of the world, as the original draws it:** the sky follows the game's clock (dawn, day, sunset, night) and sits on the horizon
  the original finds; the fog is the original's, mixed in by distance, and the far clip hides what the original hides (the forest where
  the gate would be); trees are lit as the original lights them (no longer almost black); the ground's pictures lie as the original
  turns them (dirt paths wind instead of breaking into crosses at every tile edge). The default brightness is the original's
  (gamma 1); a settings file that already holds a value keeps it.
- **Light and depth, as the original draws them:** figures and creatures start fully lit and darken to their place's light, as in the
  original (a creature standing still, such as the Traveler at the new game's gate, was nearly black); the night sky has its stars; the
  trees take their light from the ground around them on every frame. The tree crowns are drawn nearer the eye, as the original draws
  them, so they close the canopy and the backdrop no longer shows between them; the sequoia's crown stands in front of its trunk; and the
  walls of the forest are solid, with no bright gaps between far trunks. The crypts are lit as the original's own renderer lights them
  (no longer too dark and green: the light the level holds, fading to black in the distance), and the wall sconces glow. Sconces,
  candles and fires are drawn at full brightness as in the original; the forest's walls are seen only from outside, so from inside a
  block of forest you see what lies beyond; the flat pictures of trees and plants stay upright when you look up or down; the dawn
  band over the treeline has the original's colours; and a change of fog colour eases in over a few seconds, as in the original.
  The sun and the moon are drawn with the original's own pictures and edge. (The far edge of the view and the dawn band's place were
  changed again after play tests 6 to 9: see the entries below.)
- **Turning (play test 6):** trees, crowns and walls at the far edge of the view no longer pop in and out while you turn (the far-plane
  gate of the previous candidate is taken out again: everything up to the edge of the view is drawn), and the dawn band, the horizon
  trees and the sun move smoothly with the world at any window size, instead of in steps of the original's own pixels. At the original's
  size they lie on the same pixels as before.
- **The sun over the dawn band (play test 7):** the sun and the moon keep their height over the band while you turn or look up and down,
  instead of sinking into it at one heading and standing high over it at another; the band, the far hills and the horizon trees now lie
  where the original's lie against the world on a wide window (they were shifted to the right), and their edges no longer stand in
  uneven steps on a large window.
- **The hills on the horizon stay put (play test 9):** the backdrop's hills and horizon trees keep their compass direction as you turn,
  moving across the view exactly as the world does (the original slides them along with the view at about half the world's pace), and the
  horizon no longer jumps up and down as you turn over hilly ground: the backdrop hangs from the mean height of the land all round you.
- **The world is drawn twice as far outdoors (play test 9):** the view distance slider and Keypad - / + now set the drawing distance from
  16 to 32 tiles (the original's 8 to 16), all round you, and the far edge fades into the distance instead of
  ending on a line. The game's rules (how far creatures notice you) keep the original's distance. The slider now starts at its top,
  100 (16 tiles for the rules, the original's farthest, drawn to 32), where the original's Medium options start at 50 (12 tiles).
- **Pictures from inside a forest:** the walk's picture tool (`--place`) now warns when the spot lies inside a forest's or a castle's
  walls, where no party can walk: from there the walls are seen through and the canopies show as thin dark slivers in the air. The dark
  or orange trees at the foot of the hills band are the band picture's own, as in the original.
- **Turning and looking up and down (play test 8):** far crowns and trees no longer come and go from one moment to the next while you
  turn or look up and down on the spot, and no far crown is cut across: the world ends at the same distance whichever way you look, and
  a tree is drawn whole or not at all. A near tree's crown no longer vanishes at the edges of a wide view or overhead.
- **Loot falls to the ground:** a dead creature's treasure drops from the height the original drops it from and falls to the ground,
  instead of hanging in the air beside a tall creature.
- **Members and forms:** a member's figure wears what the member wears (robes, helmet, hung weapon and shield, hair and eyes) in the walk,
  the sheet, the town and character creation; a polymorphed member takes the form's body and portrait, and a saved form loads with it.
- **Escape and the keys:** Escape opens the in-game menu in the world (save, load, settings, quit to the main menu), an addition of this
  program. Every key of the key map now does its job: pause (P), the dialog window (W), the up-down look (Tab), the view distance
  (keypad + and -). R, the original's half-size view of its software renderer, has no effect here.
- **The talk (Enter):** Enter puts the member in the talk anywhere in the world, as in the original (its key map binds Enter to the talk). A
  second Enter with nothing typed or picked now ends the talk; it used to open it again at once, so the talk could not be left and its
  cursor went on blinking. Escape in the talk ends it, as in the original, instead of opening the in-game menu; the centre-view key
  (keypad 5) levels the view in the talk too, as in the original. A word said (Hail, Goodbye) keeps the talk open, as in the original.
- **Character creation:** the name request looks like the original's (the prompt on top, a field for the name, OK and cancel); typed
  text takes capitals and punctuation; the skill picks show their meter and the "Select CONTINUE To Proceed or GO BACK" line after the
  last pick, as the original does (one skill may take two or three picks; GO BACK takes all picks back). Making a second member, the
  name request shows only the new member's figure (the first member's no longer shows beneath it).
- **The towns' buildings:** the member's figure in the left box stands as in the original (facing you, in its place; it stood turned
  aside), and so do the keepers' and creation's figures in each frame's pose; on entering a building the info bar stays empty, as in the
  original, until the pointer has rested on a portrait or a ball (then the member's gold shows when it rests on nothing).
- **Town travel:** a town ball takes the game to that town as in the original: its inn, its buildings and the hub they return to are the
  new town's (they were the town you came from, so a member at home in Ishad N'ha or Brimloch Roon could not be taken from there).
- **Pace and safety:** the town's zoom turns at the original's pace (a frame each 45 ms) on any display, instead of at the display's
  rate; the settings file is written to a temporary file and moved into place, with the last good copy kept as `settings.json.bak`, and
  the saved games, the roster and the problem report are written the same way, so a crash or a kill cannot leave half a file.
- **Reports and marks:** the boxes of a report and of a glitch mark wrap their text; a glitch mark and a report keep the picture that was on
  screen (the save screen, a sheet, the town), not the world behind it; marks work on every screen and are kept on disk until a report.
- **Long skill and trait lists scroll:** a member with more than 20 skills or 10 traits gets scroll arrows (the journal's) on the sheet's
  skill page, and the mouse wheel scrolls; the level-up then lists every skill, so a skill past the 20th can be raised. The original
  shows the first 20 skills and 10 traits only (and writes past its trait list from the 11th); with 20 and 10 or fewer the page is
  exactly the original's.
- **The program's icon:** the medallion of an angel and a sword (the project's own artwork) is the icon of `WizardsAndWarriorsEnhanced.exe` and of the launcher program in Explorer and the taskbar, in the window of the game and of the launcher, and, on Linux, the `WizardsAndWarriorsEnhanced.png` beside the program that `install-desktop-entries` puts in the menu entry.
- **Linux x64, experimental:** a second release, `WizardsAndWarriorsEnhanced-0.9.0-linux-x64.tar.gz`, built and packed from the same code: the program with its own `libSDL3.so.0` (SDL 3.5.0, the source of the Windows `SDL3.dll`, built on Ubuntu 22.04; the system's SDL 3 is used if it is deleted), the launcher script `WizardsAndWarriorsEnhanced-Launcher` and `install-desktop-entries` for the desktop's menu. It looks for the GOG copy in Heroic's list, the usual GOG / Heroic / Lutris folders and Wine prefixes (`WINEPREFIX`, `~/.wine`, Lutris, Heroic, Bottles, Proton), and finds the game's files, the saves and the original's `save` folder whatever the case of their names. The graphics card is driven through Vulkan; Direct3D 12 is offered on Windows only.
- **Known gaps:** multiplayer is not part of this release, and the Linux release is experimental. Left out on purpose: a pouch opens the
  member's own pack and holds nothing (the original's pouch screen stops the game), and the R key's half-size view is not provided. What
  a player may notice is listed in `docs/KNOWN-DIFFERENCES.md`.
