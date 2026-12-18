# Changelog

Changes in Deep7 (formerly Wizards & Warriors Enhanced), newest first. Versions follow [Semantic Versioning](https://semver.org/);
the version is set once, in `Directory.Build.props` (`Version`), and the program prints it with `--version`.

## 1.2.0 (2026-12-18)

**Wizards & Warriors Enhanced is now Deep7.** Look for `Deep7-1.2.0-` and `Deep7-Workshop-1.2.0-` downloads.
The program filenames and settings locations stay the same. Back up your entire saves folder, packs and settings
before upgrading. Extract into a fresh folder and copy any portable files across with the game closed.
Original single-player saves still work. Shared campaigns start with a new world.

**Multiplayer is experimental.** Use a trusted local network. Back up each roster and its pouch files before hosting
or joining. Ordinary sessions update personal characters. Continuing a single-player save replaces
the host's roster with the one from that save. See `docs/MULTIPLAYER.md`.

### New

- **Shared campaigns** let the same group save and resume a world together. Each player starts
  with a copy of their characters. The host saves automatically when the group first gathers in town
  and when all active players return to town hubs after an expedition. There is no save timer.
  **Save campaign** and **Save and quit** require town hubs.
  One manual backup and three rotating automatic backups can be recovered from the campaign list.
  Campaigns require unmodified Classic or Fixed rules. All players need the same protocol 12 build.
- **Lost key** lets a player recover their characters using a private, one-use code for that world.
  Keep the `rescue-*.txt` file offline. A guest also needs the host's approval. Earlier checkpoints
  respect the replacement key. Upgrade existing worlds with each player's original key first.
- In town, a guest can choose **Stay at inn** so the others can play, save and resume without them.
  Their character keeps their belongings and can rejoin later. Hand over any quest items first.
  The original host can continue alone if every guest stays behind. A dropped connection still
  blocks saving.
- **Level change** checkpoints let a group resume on arrival in a dungeon or another map.
  Players who stayed in town keep their places there. Check the save number after a crossing.
  The game skips unsafe transitions. Deep7 reads older campaigns and writes version 3 in town
  and version 4 at level changes. Back up campaigns before updating. The single-player save format is unchanged.

- First person is the default in single player and multiplayer. **Third person (F11) and strategic view (F9)
  are experimental. Expect bugs.** Press F7 to return to first person. Each player controls their own view.
  In strategic view you can rotate, click to walk, interact with people and objects, and pursue an enemy.
  Right-click to cancel. See the camera controls in `docs/SETTINGS.md`.
- **Multiplayer on a LAN (experimental):** the original's unfinished multiplayer made to play, for two to six players.
  MULTI-PLAYER CONNECT, under START THE GAME on the main menu, opens the original's wizard (TCP/IP: host, or join by the network's list or an
  address, an optional password) and its game room (Ready, the host's options, chat, Start). The host's program runs the one world; each
  player brings one character from their own roster, starts in their own town (new adventures begin in Valeia) and walks on their own. The host
  chooses an ordinary session in the wizard with a new one (the game's starting world, as single play's new game makes it) or one of its saves, newest
  first, so a host needs no save to begin. The game room's options have tooltips saying what each does (the four safeguards and the
  *Safemode Override* key, the monsters, the encounters, Ready and Start). A dropped player gets their place back; a host lost sends every
  player home; the host records each ordinary session (`saves/sessions`). The room's chat takes lines of up to 255 characters (the original's), wrapped
  in its box; a refused player is told why on the line under "Unable To Join" (the host's version, rules or rule mods beside theirs, a wrong
  password, a full game; rule mods too many for the notice's four lines are named fewer and counted, every one named in the log).
  Continuing a save replaces the host's roster with the save's, as loading it in single play does (MULTIPLAYER.md,
  "Rosters"). In a new adventure Gareth greets every player at their own inn's door, in their own town. The party panel shows every
  player's character, in town too (another player's portrait is only shown); characters bump into each other, and players entering the
  world together are set down apart. See MULTIPLAYER.md for setup, roster checkpoints and remaining limitations.
  Two host options of ours in the game room, each *Original* by default: **Talks: Protect** (while a character talks with a person no
  monster targets it and nothing hurts it, and it cannot move or act until the talk ends) and **Time-phase: Shared** (each player's
  time-phase key asks for it, every player in the world is told who asks; time-phase runs only while every player in the world asks, and the
  host's pause key pauses the game for everyone until the host lifts it).
  **Escape leaves the game running.** In ordinary sessions the host's menu (Resume, *Current Players*, Settings, Quit) and a joining player's
  (Resume, *Leave the session*) open over the running world. The host's **player list** shows every player's character, where they are
  and their ping, and **kicks** a player (*Kick User*, or *Ban User* for the rest of the session) with a reason the player is shown on the
  way back to their own town, their character sent back to their roster as when leaving. A joining player's character in the world is
  also sent back to their roster at each level change.
- **Player animations.** All 33 original player models now have multiplayer movement, attack,
  spellcasting, injury and death animations. Some poses are approximate.
- **Shared quests and conversations.** Quest events see items carried by players who join later.
  Each player keeps their own NPC answers and merchant selection. An interrupted quest question
  can resume in the same session. Opening a chest closes the trap screen for everyone inspecting it.
- **Leaving and returning.** A host who tries to quit during an unfinished hand-in gets a warning.
  Quit completes the current gift timer. Confirming Quit with an unanswered question can still cost
  the giver the reward. Fixed pouches keep their contents across hosting, joining and single play.
  The game rejects damaged matching pouch files. If a pack fills while someone holds an item,
  the host can resume play and make room before ending the session. Guests see kick reasons
  and save warnings even when the session ends before their first picture.
- **Guest controls and sound.** Clicks use the current pointer in the displayed picture. A short wait
  for out-of-order audio keeps delayed stops in sequence while the picture continues to update.
  A late stop can still silence the old loop after a longer delay without interrupting a new sound.
- **Gates and quest hand-ins.** Town gates take the players who use them. Shared triggers
  respect their firing limits when players arrive together. A delayed event can no longer
  target a replacement character. Disconnecting during Torin's speech keeps the quest
  credit and the giver's reward.
- **Combat and travel.** Monsters let go of fallen players. A party can change levels
  while the host's rescue warning is open. An unfinished spell cannot hit someone on
  the next map. Trading closes on arrival and completed purchases survive the trip.
  A new character cannot inherit another player's assist on a previous map.
- **Subtitles over the movies** (GitHub issue #1): a language pack may carry SubRip files (`subtitles/intro.srt`, `ending1.srt`,
  `ending2.srt`, `ending3.srt`), drawn in HD text over a half-black band at the foot of the picture, on the software and the GPU canvas
  alike, timed by the movie's own frames. They show while the pack is the chosen language; the new row *Movie subtitles* (`packs.subtitles`,
  Display page and launcher) turns them off. No English subtitles are shipped.
- **A language pack's own movies**: `movies/intro.bik` and `movies/book.bik` play in place of the game's while the pack is chosen, from a
  folder or a zip (read into memory). Only Bink 1 revision `i` is read; another revision or Bink 2 is named as such. A movie that cannot be
  opened is not played: the game's plays and the log says why.
- **The pack check reads subtitles and movies**: a broken subtitle file, a movie of another kind or cut short, or a damaged frame (every frame
  is decoded when the game folder is known) refuses the pack; a file of a movie the game does not have, and a `book.bik` without an ending's
  sound track, are warnings. A pack of subtitles only (no texts) checks clean.
- **For translators** (TRANSLATING.md, "New in 1.2.0 for translators"). The language packs cover
  the multiplayer screens (`ww:mp.*`) and the *Movie subtitles* row, each with a note in the template saying where it shows and how much room
  it has, and the game's own multiplayer strings, which a pack now translates on those screens too. The Deep7 Workshop shows a pack made for an
  older version what is new since then: a count on the start page, a first section and the filter **New**. Its new **Pictures** lists the
  game's pictures with words, the multiplayer's "Multiplayer" and "Not Ready" included, and starts a pack's own picture from the game's. Its
  new **Subtitles** starts a movie's subtitles from a timing template (the cue times read from the player's own movie, no words; also
  `--subtitle-template MOVIE FILE`), edits the cues' words and plays the movie from a cue. The sample packs translate the new row.
- **`--play-movie NAME [--from TIME]`** plays one movie with the chosen pack's subtitles; **`--shot-at TIME FILE`** writes its picture at a
  time without a window (LOCALISATION.md, "Subtitles and videos").

### Changed

- **The mouse turns smoothly at any frame rate** (GitHub issue #4, "the mouse feels sluggish"): the look turns the view at once and in
  proportion to the hand's motion, every pixel alike, so a slow hand turns the view, a motion turns from its first frame, the view stops
  when the hand stops, and the same motion turns it as far at 30, 60, 144 or 240 frames a second. The original's filter (each frame's turn
  rounded, averaged with the last frames' and small turns dropped) was made for its 20 to 30 frames a second; at today's frame rates it
  swallowed a slow hand and ran on after the hand stopped. At sensitivity 1 a half-second turn goes about as far as in the original. In a
  network game the host turns each player's member with that player's own mouse settings.
- **Fixed rules: the view stops short of straight up or down** (GitHub issue #4: "looking fully up or down, forward moves backward"):
  under the Fixed rules (the default) looking up or down stops at about 87 degrees, so the picture never turns over and the sky does not
  jump, and walking on the ground goes the way the party faces whatever the tilt; swimming and flying still go where the view looks. The
  Classic rules keep the original's 102 degrees, past vertical, where forward walks backwards (FIXED.md, V-pitch).
- **`--launcher-pictures` and `--menu-pictures` draw the settings' language pack**: the launcher's pages in its words (and the Mods page's
  mods and the report's link), the tour's menus in the pack's words and letters, as the player sees them.

### Fixed

- **Learned spells and opened chests.** Saving or changing levels now keeps spells learned
  during exploration and the current lock and trap state. Returning to an opened chest
  keeps its existing treasure and prevents a second roll.

- **Water in Toad Village** ([#5](https://github.com/Arkana-Mechanika-Studios/wizards-and-warriors-enhanced/issues/5)).
  A solid building texture showed through the waves, leaving straight edges across the pond.
  The GPU and software renderers now use the game's animated water texture and draw the pond once.

- **Multiplayer, the play test of 2026-12-15** (two players met an encounter on the road):
  - **Creatures shown to the joining player**: a creature whose kind the level had not shown yet (an encounter on the road) was never drawn
    in a joining player's window, so it was attacked by creatures it could not see. Every creature now shows on every player's screen.
  - **Other players' movement.** All 33 original character models can walk, run, attack, block, cast spells,
    react to hits and fall in multiplayer. A fallen player stays down until revived. The game recovers
    matching poses where available and fits the remaining poses to the character's own movement tracks.
  - **Each character once in the party panel**: under the host's "The Entire Party Has Been Wiped Out!" a joining player's character
    waiting in its town showed in five rows; it shows once.
  - **The world under the notice**: the host's view went black under its notice after its character died; the world now goes on showing
    under it. Any notice or question opened over the world, in single play too, now shows the world around it, as the original
    does, where the view was black.
  - **Both buttons of a notice say OK**: the notice shows OK twice, as the original does, and the right one's tooltip said "No"; both say OK.
  - **A joining player's log** now notes its session (joining, the world, the creatures it was shown, its character's death, leaving).
  - "The Entire Party Has Been Wiped Out!" for a player whose own character died while the others live is the original's rule, and stays.
- **A player's portrait figure stays in its frame** (multiplayer, play test 6: a long thin blade ran from a character's other hand out of the
  arch, over the panel's border into the view): a player's window showed its character's live body in the left box, framed to what hangs on
  it, so a side weapon worn in the other hand (a wakizashi beside a long sword) stuck out to the box's edge. It now shows the character's
  dressed snapshot, as the host's own window and the original do.
- **A view filled from inside a body** (multiplayer, the play test: two players' characters came into the world on the same spot, one
  player's view filled with the other's face): a body the camera stands in, or one standing inside the camera's own character, is no longer
  drawn in that view; bodies apart are drawn as before.
- **Keys typed faster than the game's frames are no longer lost**: a frame takes 16 typed keys, and the keys past them were dropped (a
  chat line typed by a script stopped at 16 characters); they now come in the next frames.
- **Signs are typed as the keyboard's layout gives them**: a key the layout makes a sign (a comma, a full stop, `!`, `?` ...) typed the US
  key at its place, so a French keyboard's comma typed `m`; a sign key now types the layout's sign. Letters and the digits' row type as
  before.
- **The original lettering: MULTI-PLAYER CONNECT is whole on its button** (it read "MULTI-PLAYER CONNEC"): the label, wider than the
  button in the game's font, is set with its letters closer, as it fits; the other four buttons look as before. In the multiplayer's wizard
  and game room a line too wide for its box is narrowed in its own font instead of changing to a smaller one partway down a list, and a
  player's "host" and "Ready" are readable.
- **The game stopped when the pointer went over an item lying in the world that a save or a level's return brought back**
  (GitHub issue #4): such an item had no kind for the name under the pointer. It is now named as any other item.
- **Two creatures drawn as one** (GitHub issue #4: a skeleton on a worgur, a bird on a butterfly, a skeleton inside a thief): a
  creature of a loaded save that left play (an encounter's, a summons' or the wildlife's) and whose place a new creature then took was
  still drawn with its old body on the new one. It was always one creature, hence "they die together". Now only the new creature is drawn.
- **The cursor jumped after a right-click look**: letting go of the right button after turning the view could leave the pointer
  anywhere in the window. The pointer now stays where the look took it and is there again when the look ends, in a window or full
  screen.
- **A picture-only mod showed nothing in party creation** (GitHub issue #1): the main menu, creation, the inn and the load screen
  were drawn over the game's own pictures, and a ticked look mod showed only once a game was loaded or started. Ticked look mods now draw
  on every screen, from the main menu on, a game or none; a mod with data, rules or models still waits for a game that plays it. The picture
  tour (`--menu-pictures`) and the replays' pictures (`--walk --replay`, `--walk --report ... --png`) draw the settings' look mods too.
- **The experience lines show again after a kill**: each member's "... Earns N Exp" line in the message window, as in
  the original, in Classic and Fixed alike (the experience was always given; only its line was missing).
- **The launcher's rows are no longer squeezed** (GitHub issue #1): a row is never lower than its letters need (the tallest accented capital
  to the deepest descender), so Cyrillic descenders no longer touch the next row. A page with more rows than fit scrolls instead: Up and Down
  keep the row in focus shown, the mouse wheel scrolls, and a gold scroll mark beside the rows shows where the page is. The Display page
  (twelve rows and the Advanced heading) now scrolls in English too.
- **Cyrillic and Greek keep the launcher's small capitals** (issue #1): the tabs, the headings and the Play button are drawn in Cinzel, which
  has no Cyrillic or Greek; those letters now come from EB Garamond Bold as capitals and small capitals at Cinzel's heights (the tab and Play
  labels), not from the plain text face in mixed case and a few pixels too low. In the HD game text, the fonts with small capitals (the shops'
  and guilds' lists) draw a Cyrillic small letter as a small capital too (EB Garamond has small capitals for Latin and Greek only).
- **A pack's longer button words fit** (issue #1): *Save and quit* and *Play* grow to the left for a longer word (a Russian "Save and quit" of 17 letters),
  the notice giving them the room, and a word longer still is narrowed with a margin each side. In the game's HD text, a pack's centred line
  narrowed to its box (a menu button, a shop's label) keeps a small margin instead of touching the box's edges. English is drawn as before.
- **The launcher's foot line has room** (issue #1): the problem report's link and the keys' help share one line under the buttons, the help at
  the right, clear of the window's edge.

## 1.1.2 (2026-12-12)

- **A chosen language pack is found again when a folder of the same name sits beside the program** (GitHub issue #1): the setting `ru` read a
  translation's source folder `Ru` in the program's folder as the pack, refused it and drew the game in English. An installed pack's id now comes
  first; a folder or zip is read only when no installed pack has that id.
- **A converted pack is named after its language** in the launcher's list ("Русский (converted)"), not after the folder it came from.
- **A picture mod can be the game's own BMPs** (issue #1): a mod's `textures/` takes `portrait/PCHEAD00.BMP` (any case; 24 or 8 bits,
  uncompressed, as the game reads them) beside PNG. A BMP the game cannot read is refused with why; a PNG and a BMP of one picture: the PNG
  is used, with a warning. `--check-pack --game` reads BMPs as PNGs; a language pack's pictures may be BMPs too.
- **Picture-only mods apply to every game, saved ones included:** a mod that only replaces pictures (a *look mod*: capabilities `textures`)
  shows over any game once ticked, a loaded one too, and no save names it, so a save loads without it. Mods with data, rules or models keep
  the rule that a saved game plays its own. A replay does not need a look mod. The Mods page says "Applies to every game".
- **The Mods page says why a folder is not a mod:** a folder or zip in `packs/mods` or `packs/languages` that the program cannot use (no
  `mod.json`, bad JSON, an unknown capability, ...) is listed greyed, not tickable, with its reason in one line ("portraits: no mod.json, so it
  is not a mod").

## 1.1.1 (2026-12-12)

- **Language packs carry translated pictures:** a pack may hold `textures/NAME.png` (as a mod's pictures), drawn in place of the game's
  picture of that name while the pack is the chosen language, also over a mod's: the options book's title, tabs and buttons and other
  words painted into pictures, without changing the game folder. The pack check reads them, the Workshop's list counts them, and the
  converter of keyboard-coded translations puts the translation's own changed pictures into the pack (issue #1).
- **An attack key (both modes):** *Attack*, F by default (the Keys page's row after *Fight*), acts in the world view as a left click with
  the steered member's ready mode: on the creature under the pointer; else, with a weapon or a harming spell readied, on the nearest hostile
  creature in sight, within reach and no more than a quarter turn from where the member faces; else the refusal sound (issue #3).
- **The second bar beside each portrait says what it shows:** pointed at, its help line reads "Stamina 38/40" or "Mana (Fire) 12/30" (the
  school's name the game's). With the *Interface look* Enhanced the stamina bar is amber; mana stays blue and health green. The Original look
  is unchanged (issue #3).
- **After a hang:** the launcher says that the game got stuck in a turn and was stopped after 10 seconds, and that its link makes a problem
  report with the session's recording. Play then starts the program afresh instead of a second game beside the stuck one.
- **The original's option pages in a pack's language:** their drop lists (render quality, driver, the game page's) grow for the pack's words
  as far as their row has room. English is unchanged. The language tools' text boxes give these lists and our page's rows the most room the
  page can give, so the check warns "narrowed" only when a text really is.
- **Heals in the fight's messages (both modes):** a heal's line ("... is healed of ..."), and a cure's, an affliction's or a blessing's, shows
  when the spell or the potion takes effect, as in the original; it waited until the next damaging spell, so often never showed (issue #3).
- **A fight that stopped the game (both modes):** an arrow stuck in a member or a creature stayed on the ground's list of its place; when it
  fell out (a heal, the member's sheet opened, a death) the game went round that list for ever, and after 10 seconds gave up (issue #3, a
  fight against Rogue Leaders). The arrow now leaves the list when it sticks, as in the original.
- **Hangs (both modes):** a turn angle that is not a number or is far too large, a fade with no period, a message whose first letter does not
  fit the line, and an object filed twice on the ground's or the world's lists no longer stop the game; the original hangs on them.
- **The converter of keyboard-coded translations keeps a size's `x`:** a letter code written right between two digits (the options book's
  "1024x768") is kept as written, not read as the letter the translation's fonts drew on it.
- **The options book's page of ours in a pack's language:** the page is laid out for the pack's words. Each value box is as wide as its
  row's widest choice and each label gets the room it needs, within the page's columns; only what the page cannot hold is narrowed. Before,
  the boxes kept the English widths and the pack's words were squeezed, some to a single stroke. English is unchanged.
- **The launcher finds a game in a folder inside the program's** (a copy in `game\` beside `WizardsAndWarriorsEnhanced.exe`): after the
  program's folder and the one above it, each folder directly inside the program's is looked in (its own `packs`, `saves`, `logs`,
  `reports`, `docs` and `Workshop` passed over), on Windows and Linux.
- **Replays of modded games:** a session's recording names the packs it played (each mod's and the language pack's id, version and a hash
  of its content, and a mod's rules; never their files), so a problem report from a modded game can be replayed: the developer's replay
  is given the packs (`--packs DIR`), says plainly when one is missing or differs (`--any-packs` plays anyway), and `--mods` names the mods
  of an older report's recording (REPORTING.md, "For developers").
- **The Windows zips name their files with `/`** (the game's and the Workshop's): `unzip` on Linux and macOS no longer warns or makes file
  names holding backslashes. The packaging script checks that no entry name holds `\`.

## 1.1.0 (2026-12-12)

- **Time-phase by default (both modes):** each level starts in time-phase, as the original's single play does (a fight waits for each
  member's order); T still switches to real time. A new setting, *Fights start in* (`gameplay.startInTimePhase`), keeps real time for
  players who prefer it.
- **Packs:** one loader for language packs (`pack.json`) and mods (`mod.json`), each a folder or a zip of one in `packs/languages/` or
  `packs/mods/` beside the program. A manifest names its format and the capabilities it uses; a pack whose format or capability this
  version does not know is refused with a sentence, never misread. `--check-pack FOLDER-OR-ZIP` prints every problem of a pack (exit code
  0, 1 warnings, 2 refused) and `--list-packs` lists the packs found; the settings file's `packs` section chooses the language and the mods
  of new games (SETTINGS.md, "Packs"). No language or mod content yet.
- **Language packs:** a pack in `packs/languages/` draws the game's texts in another language. This covers the string
  table, the narration, the members' lines, the people's and the guildmasters' scripts and keywords, the names, and our
  tooltips. The game plays the same: rules, timing, keyword matching, saves and replays keep the English. Darklands
  Restoration's `pack.json` and Fluent files are accepted. Keywords are typed in the pack's language (any alphabet,
  through the system's input method), and a pack may list more words for a keyword. A pack whose letters the game's
  fonts lack is drawn in HD text. A pack may bring its own HD fonts, with a fallback face for a title face without its
  letters. `packs.language` or `--language-pack` chooses the pack. For translators there is a template of your own game's
  English, each text with its key, box and arguments (`--translator-template`), a pseudo-language
  (`--pseudo-language-pack`) and a checker (`--check-language-pack`, also run by `--check-pack`). See LOCALISATION.md
  and TRANSLATING.md. No translation of the game ships with Enhanced.
- **Saves:** the program's own record in a save moves to format 4 (sections, so later fields are added without moving the others): it
  keeps the game's mods by id and version (a mod this version does not know is kept for a version that does) and room for what pouches
  hold. Saves of 1.0 still load as before. A record that cannot be read now plays Classic without mods, and the game says so.
- **Console output in any alphabet:** the program's messages (the converter's letter table, the pack checker) show Cyrillic, Greek and
  every other letter in a Windows terminal whatever its code page, and are written as UTF-8 when redirected to a file or pipe.
- **The journal (Fixed):** the experience page lists every class of a member: the current one and the three highest on its first page, the
  rest on further pages turned by the page arrows. Classic keeps the original's three.
- **Call of Home's return trip (Fixed):** Call of Home readied in town from a member's spell book takes the party back to where the last
  Call of Home called it from, once, at the spell's mana. Classic keeps the one-way spell.
- **Pouches that hold items (Fixed):** a pouch holds 16 cells of small things (nothing worn or wielded: no weapon but a wand or rod, no armour,
  jewellery, light, gold or other pouch). A click on the pouch opens its grid over two rows of the pack; items move in and out by click, and an item dropped on a
  closed pouch goes in. What it holds weighs in full and shows on the info bar; dropped, given or picked up, the pouch keeps it. A dropped
  pouch now lies on the ground (as the game's unused leather pack) and can be picked up again; an NPC does not buy a pouch that holds
  something. Like items stack in a pouch as in the pack, and a right click on an item in the pouch opens its box (use, read, divide,
  gather, identify, repair, drop). Saves keep the contents in the program's own record (format 4), and drop them once the pouch is gone for
  good. Classic keeps 1.0's pouch.
- **The isle's shrine (Fixed):** coming back from the shrine by its lever no longer lands the party in the flooded lever room, where it drowned:
  it arrives in the dry room below it, at the foot of the way up (Q6, Q7). Classic keeps the original.
- **Documents:** the bug register `BUGS.md` (in the release's `docs` folder and the repository's) lists every bug players have reported,
  each checked against the original, with its verdict: fixed by the Fixed rules, fixed in both, the game's design, not reproduced, or the
  original program's and not the game's. KNOWN-DIFFERENCES and the README link it.
- **Mods' data and rules:** a mod changes items, monsters, treasure lists and spells by record and field (`data/*.json`), and sets rule
  parameters from a fixed list (`rules.json`: the experience and class skill tables, the spell level and skill picks formulas, a Quick
  Learner's bonus, the random monsters' timers); no code. Two mods that change the same field to different values clash: `--check-pack` warns of it, and the
  game does not start with the clashing mods chosen, naming the mods and the fields. The mods are laid into the game's files as they are
  read; nothing in the game folder changes.
- **Ludmeister's mod:** `--convert-ludmeister MOD-FOLDER` makes a mod pack from your copy of Ludmeister's mod v1.1 (SETTINGS.md). The 1.0
  way (the mod's files copied over the game's, its deep6.exe recognised) is gone: such a deep6.exe is refused, and the message names the
  converter. A save marked with the mod plays the converted pack, or says the mod is missing and keeps its mark. The mod plays with Classic
  or Fixed; Fixed guards two slips of its formulas (FIXED.md, "Mod guards"). A game records the mods it plays; `packs.mods` chooses those of
  new games on the launcher's Mods page.
- **Mods' shops and the launcher's Mods page:** a mod may set the shops' starting stock; it stocks a new game's shops, and once the shops of a
  saved game the mod joins, after which they keep their stock. Two mods that set a field to the same value combine (the checker notes it);
  only different values clash. The launcher's new Mods page lists the mods installed to tick for new games and shows a clash; Play waits
  until one of two clashing mods is unticked.
- **Our own words in language packs:** a language pack also translates Enhanced's own words as `ww:` keys: the menus, the settings, the
  launcher, the notices of a game loaded (a save's record that cannot be read, a mod missing), why a `deep6.exe` is refused, the question
  about glitch marks not yet reported, and every key's name (letters, digits, F-keys, signs; issue #1). Their English is the repository's
  `ww.ftl`, which the translator's template writes too; the checker and the pseudo-language cover them. With `translation.json` as well,
  the pack's words win and the file gives the keys the pack leaves out; `translation.json` translates the launcher now too. The settings'
  and the launcher's Display page have a *Language* row (English or an installed pack). A run with a pack writes
  `logs/ww-DATE-TIME.untranslated.txt` with what still showed English. See LOCALISATION.md, "Our own texts".
- **The options book's key names in language packs:** the key list of the original's options book names keys by keys of their own too
  (`ww:book.key.keypad-8`, English `NUMPAD8`), so a pack translates them; without a pack they are the original's names, as before.
- **Language packs reach more of the game's texts:** a shop's and a guild's lower-cased names, a speaker's name drawn alone in
  the dialog, and a word a member says with the game's "..." after it. The Warlock's class text the Fixed rules give is a key of
  ours (`ww:rules.warlockClassText`). The log of what still showed English no longer lists a guildmaster's lines a pack did
  translate, nor our own words joined in one line. LOCALISATION.md lists what a pack still cannot reach.
- **Language packs reach the lines the game joins and the journal:** a line the game joins from parts (the sheet's race, sex and
  alignment and its height, weight and age, a trap's difficulty, the fight's blows and parries, a failed cast, an item's tags and
  quantity, a guild's shortfalls) is a key of ours, `ww:join.NAME` in the template's `joins.ftl`, whose arguments are the parts in the
  pack's words, so a pack writes the whole line in its own word order. A journal entry's paragraphs are translated whole and broken into
  the page's lines again. What a player writes (a member's name, a map marker, a save's description, a typed word) is shown as typed,
  even when it matches a text the pack translates. The pseudo-language puts its texts between guillemets, not square brackets (the game's
  `]` ends a page). Without a pack nothing changes. See LOCALISATION.md, "Lines the game joins" and "The player's own words".
- **The journal's pages follow a language pack's words:** with a pack, a journal entry's pages are laid out from its translated
  paragraphs (the journal's own rows, width and page-full rule), so a translation longer than the English gets more pages instead
  of being cut at the end of a page; the page arrows and the page number follow. Without a pack the pages are the original's.
- **The W&W Workshop (beta):** a translators' editor, as Darklands Restoration has, in its own download
  (`WizardsAndWarriorsEnhanced-Workshop-<version>-win-x64.zip`, `-linux-x64.tar.gz`): unzip it into Enhanced's folder. It opens a
  language pack over your own game's English, grouped by part (the game's texts, each NPC and guildmaster, the names, our own
  words, the screens), shows the English beside your words with the arguments and breaks to insert, draws a live preview in
  your game's own fonts, keeps a glossary, variables and review marks, runs the game's check, and plays the pack in the game
  with saves of its own. It exports and imports JSON, CSV and XLIFF 2.0, and copies a request for an AI chat and reads its
  answer back. A sample shelf holds Enhanced's own words in German, French and Russian (none of the game's texts). The font
  builder comes later. TRANSLATING.md, "The W&W Workshop". The game is unchanged by it.
- **Fonts in the game's own look:** a language pack's accented Latin letters are built in the look of each of
  the game's 14 fonts from the player's own game files (`--make-font-pack FOLDER`, or the Workshop's **Font pack…** and *Build a
  matching font*), into the pack's `pixel-fonts/` (a new capability, format 1). The game draws them as its own letters, so a
  French or Polish pack keeps the original lettering; a line holding a letter they lack is drawn in HD. The pack check reads them
  too. Greek and Cyrillic are always drawn in HD (their pixel letters read badly): the builder refuses them with a sentence, as it
  does Chinese, Japanese and Korean, and a pack built before with Greek or Cyrillic pixel letters has its pixel fonts ignored, so it draws wholly in HD (the check says so). Romanian ș ț Ș Ț (comma below) and ĸ ŉ ſ are built too, so every
  Latin-script European language draws fully in the original look. A shared pack may include its built `pixel-fonts/`. Without such a pack the game's fonts are unchanged.
  LOCALISATION.md, "Fonts in the game's own look".
- **Mods' pictures and models:** a mod replaces the game's pictures and textures by name with PNG files of any size (an HD texture pack:
  the world, the models and the interface sample the whole picture), and its models with `.mdl` files in the original's format, each with
  its own animations, action frames and attachment points. A model that lacks an animation, an attachment point, the eyes or the
  costume overlays of the game's model it replaces is refused with a sentence that says which. Two mods bringing the same picture or model
  clash unless the files are the same. `--check-pack` reads every picture and model of a mod, and checks them against the game folder
  (`--game DIR` or the settings'). Classic and Fixed both play them.
- **The pouch's lines in language packs:** the two lines of a pouch that holds items (a trader's "empty it first" and the info bar's
  "holds N") are keys of ours too (`ww:pouch.notEmpty`, `ww:pouch.holds`), in `ww.ftl` and `translation.example.json`.
- **Converting an old keyboard-coded translation:** `--convert-keyboard-translation FOLDER --letters TABLE --out PACK` turns a
  translation that wrote its letters as the game's Latin codes and redrew the game's fonts (the Russian one of GitHub issue #1) into a
  language pack in real letters: its data files and its `translation.json` read through the letter table (the translator's, or guessed
  from its fonts), the texts it left in English left out, its keywords typed in its letters, drawn in HD (no pixel fonts).
  The pack's `CONVERTED.txt` names by key what the table could not map. TRANSLATING.md, "Converting an old keyboard-coded translation".
- **The converter's letter guess:** without `--letters`, the letters read from a translation's fonts are paired with its codes all at once
  for the closest likeness in all, and a letter far rarer than its code is in the translation's texts is not taken for it. On the Russian
  translation the guess now matches the translator's table on every letter (it swapped "е" and "о" and read "б" as "Ё"). With
  `--letters`, a code the table leaves out is weighed by its share of all the letter codes, the table's too: the Russian
  translation's `}` is now Ъ, as without the table (it came out as ё).
- **A language pack's text wider than its box is narrowed to fit:** the pack check warned such texts as "shrunk to fit", but a
  left-aligned one ran on past its panel (the sheet's race, sex and alignment line in Russian) and a centred one was cut. Now a
  pack's text wider than its box is drawn narrowed across to the box, whole and at its own height, in every lettering (the game's
  fonts, the pack's pixel fonts, HD), at the window's pixels when the interface is scaled; the launcher fits its words in a pack's
  language the same way, and the Workshop's preview shows such a text narrowed as the game draws it, naming its full width. Without
  a pack nothing changes.
- **The Workshop: texts with nothing to translate are done.** A text of only arguments, breaks, digits or signs (`{ $arg0 }{ $arg1 }`, a
  key's name such as `#`) counts as done without a translation, in the groups' progress and the filters; the pack check counts it as
  done ("N of M done (T translated, K with nothing to translate)"), and a run's untranslated log leaves it out. The editor opens on the
  first text the filter shows, its words in the right-hand panel, instead of an empty panel.
- **The Workshop: notices and foldable sections.** Started outside the game's program folder (its own download unzipped elsewhere),
  the start page says so at the top, where the Workshop is and that it belongs in the game's folder as `Workshop`, and offers
  *Choose the game's program folder…* (remembered); New pack and Start from it ask for that folder first, or for a folder of the
  translator's own, and never make a pack in the Workshop's own folder, where the game never looks. Without a game folder, a notice
  at the top of the start page and the editor offers *Choose the game folder…*, which reads the open pack again with the game's
  texts. The left column's section headings fold and unfold with their done/total count; a pack opens with only the current text's
  section unfolded, so the NPCs, Guildmasters, Names, Our words and Screens headings all show; a search counts what each section
  holds; Ctrl+Up/Down go on into the next group, unfolding its section.
- **The Workshop keeps its settings beside itself, and tells its packs apart.** Its `settings.json` is in the Workshop's own folder, as the
  game keeps its own (the application data folder only when that folder cannot be written, with a notice), so copies of the game no longer
  share the packs they remember. Each row of the start page shows the part of its folder that tells it from the others (the game's own
  packs from the program folder, a remembered pack by its copy's folder name), with the whole folder in its tip; a pack remembered from
  outside the game's packs carries an "opened from elsewhere" note, and a right-click offers *Remove from list* (nothing is deleted).
- **The Workshop's new look.** The Workshop takes Darklands Restoration's Workshop's look and finish: a banner from the launcher's
  painting with the Cinzel title, the Beta badge and the versions; the Inter font, a dark palette with gold accents, rounded cards and
  line icons. The start page lists the packs as a table (language badge, pack and folder, a progress bar with "N of M", when it was
  changed or last opened), with *Filter packs*, *Open folder…* and *New pack* at the top, the samples as rows (*Play*, *Start from this
  sample*) and keyboard hints at the foot. In the editor the codes of a text (`{ $arg0 }`, `<br>`, `{ -hero }`) are coloured chips in
  both boxes: one piece the cursor steps over and typing or a deletion never breaks, the pack's text kept exactly. A slim top bar holds
  the pack's name and language, Save, Check (with the count of problems), Glossary, Export, Import, Copy for AI, Paste result and *Play
  in game*; each group shows its progress; the window's title says when the pack is not saved. Keys: Ctrl+S save, Ctrl+N new pack,
  Ctrl+O open a folder, Ctrl+E export, Ctrl+I import, Enter on the start page opens the last pack. An import now ends on its own
  summary window: how many texts were set (each marked for review), set with codes to fix, kept because reviewed, refused; *Open*
  goes to a text, *Use* takes the file's words for a kept text, *Undo import* puts everything back. The Workshop's download carries
  the fonts' licences (`OFL-Inter.txt`, `OFL-Cinzel.txt`).
- **Fix: language packs reach creation's help and the item box's lines:** the help shown when the pointer rests on a race or a sex in
  creation ("Elf~Intelligence+2 Agility+1~...") was joined from the game's texts with no key, so a pack could not translate it. It is a
  join now (`ww:join.raceHelp`, `ww:join.sexHelp`), as are the item box's kind line ("Hand Weapon"), its special attacks, its
  protections (our "(worn 3%)" note is `ww:item.wornShare`), its bonuses and tags, the notice after an item taught something, and a
  save's slot (its date; the description stays as typed). The pack check and the template list them in `joins.ftl`.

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
