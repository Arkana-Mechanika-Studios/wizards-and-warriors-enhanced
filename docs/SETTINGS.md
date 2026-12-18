# Settings

Everything is kept **beside the program**: `settings.json` and the `saves` folder sit in the folder you unpacked, next to
`WizardsAndWarriorsEnhanced.exe`. Copy or move that folder and your settings and saves come with it. Nothing is written to
`%APPDATA%` by default.

- **Unwritable folder.** If the program's folder cannot be written (for example under `C:\Program Files`), the settings and the saves
  go to `%APPDATA%\WizardsAndWarriorsEnhanced` instead, and the launcher says so on its Files page.
- **Settings from an older start.** A `settings.json` that an earlier version left in `%APPDATA%\WizardsAndWarriorsEnhanced` is read
  once, if none is beside the program, and saved beside the program from then on. Copy your old `saves` folder next to the program to keep
  those saves.
- **Saves in the game's folder.** On the launcher's Files page the row *Saves kept* chooses **beside the program** (the default) or
  **in the game folder**. The second keeps the saved games in the original game's own `save` folder (`save\gameNN.sav`, seven slots), the same
  files the original game reads and writes, so both programs share them. It is the one place the program writes into the game's folder,
  and it writes only the saved games there (the roster and shop files stay beside the program). If the game's folder cannot be written,
  the saves stay beside the program and the row says so.
- **Your own folder.** The *Saves folder* row (or `--saves DIR`) names any other folder, but never one inside the game's folder other than its own `save`.
- **On Linux.** The same rules: `settings.json` and `saves` beside `WizardsAndWarriorsEnhanced`, in the
  folder you unpacked. Where `%APPDATA%` is named above, Linux uses `~/.config` (or `$XDG_CONFIG_HOME` when it is set): an unwritable
  program folder (for example one under `/opt`) keeps the settings and saves in `~/.config/WizardsAndWarriorsEnhanced`. The original's
  `save` folder in the game folder is found whatever the case of its name (`SAVE`, `Save`), and so are the saved games in it. Problem
  reports go to `reports/` beside the settings file, as on Windows.

## The file

`settings.json` is plain JSON with the sections `display`, `camera`, `mouse`, `keys`, `gameplay`, `sound`, `paths`, `interface`
and `graphics`. The launcher's three pages (Files, Display, Sound) and the game's own settings (Alt-T on any screen, Escape where the
original gives it no use) change them. The `gameplay` section is the original game's own options: the game's settings show them on their
Gameplay page by the original's names, and the original's options book sets the same values. A value out of range is replaced by its
default and reported. `paths.gameFolder` is your game, `paths.saveFolder` an own saves folder (empty: the place above),
`paths.savesInGameFolder` the choice described above.
`rules` is the rules of new games, below. `packs` names the language pack and the mods of new games (below, "Packs").

## Camera controls

First person is the default in single player and multiplayer. **Third person (F11) and strategic view (F9)
are experimental. Expect bugs.** Press F7 to return to first person. Each player controls their own view.

- In third person, press F12 to switch shoulders or center the camera. In either view, use the wheel to zoom.
- In strategic view, drag sideways with the middle mouse button to rotate the camera. In single player one
  figure represents the party. Select another portrait to change the figure.
- With Fight active, left-click visible ground to walk, an object to use it or a friendly character to talk.
  Clicking an enemy starts pursuit and repeated attacks. Right-click or move manually to stop. An attack
  already in progress can still land.
- A red cross means the route stopped. Try a nearer landing or use the keyboard. Walls, trees and stairs
  can hide targets or cause the camera to clip. Switch back to first person if the view gets in the way.

To choose a starting view, set `camera.startView` in `settings.json` to `party` (default), `follow` or
`strategic`. For one launch use `--camera party`, `--camera follow` or `--camera strategic`. The overhead
debug view uses Shift-F9 when debug views are enabled. Ctrl-F9, Ctrl-F11 and Ctrl-F12 keep their usual functions.

## The pages

Each row explains itself in the line under the rows (the launcher: in its notice) while you point at it or select it. A `*` after a row
means the change shows at the next start.

| Page | Row | In the file | Values |
|---|---|---|---|
| Display | Interface look | `display.interfaceLook` | Enhanced, Original, Custom (below) |
| | Window size | `display.width`, `display.height` | 640 x 480 to 2560 x 1440 (any size in the file) |
| | Full screen | `display.fullscreen` | on, off |
| | Vertical sync * | `display.vsync` | on (default), off |
| | Anti-aliasing * | `display.msaa` | off (1), 2x, 4x (default), 8x |
| | Brightness | `display.gamma` | 0.5 to 3, 1.0 (the game's own colours) by default |
| | Interface scaling | `display.uiScaling` | below |
| | Interface text | `display.text` | below |
| | Language * | `packs.language` | English, or a language pack installed in `packs/languages` (Packs, below) |
| | Movie subtitles | `packs.subtitles` | on (default), off: the language pack's subtitles over the movies, where it has them (Packs, below) |
| | Town view | `display.townView` | below |
| | Side bands | `display.sideBands` | below |
| | GPU driver * (launcher, under *Advanced*) | `display.gpuDriver` | automatic (empty), `vulkan`, `direct3d12` (Windows only; on Linux a `direct3d12` is reported and replaced by automatic) |
| Mouse | Look button | `mouse.lookButton` | `0` left looks, right looks and walks (default); `1`, `2` right looks (the original's three choices) |
| | Sideways motion | `mouse.sidewaysSteps` | turns (default), steps |
| | Up-down motion | `mouse.upDownWalks` | tilts (default), walks |
| | Sensitivity | `mouse.sensitivity` | 0.25 to 3 in steps of 0.25, 1.0 (the original's) by default: how far the view turns and tilts for a motion of the mouse while looking |
| | Invert up-down | `mouse.invertUpDown` | off (default), on: the up-down motion turned the other way |
| Keys | one row an action | `keys.map` | Forward, Back, Step left, Step right, Turn left, Turn right, Look up, Look down, Run, Jump, Pass, Time key (real time or time-phase), Disarm, Menu, Centre view, Override (the safeguard mode's), Distance in, Distance out, Up-down axis, Pause, Dialog window, Talk, Fight, Attack, Magic, Steal, Use, Carry, Automap, Open settings, Switch look |
| Gameplay | Random monsters | `gameplay.encounters` | `0` Seldom, `1` Average (default), `2` Often (the original's spawn frequency) |
| | Monster difficulty | `gameplay.difficulty` | `0` Easy, `1` Normal (default), `2` Hard |
| | Safeguard mode | `gameplay.safeMode` | `0` Safe, `1` Protected, `2` Guarded (default), `3` Deathmatch: how your clicks treat friendly characters; hold Ctrl (the override key) to target anyone |
| | View distance | `gameplay.viewDistance` | `0` (near, 8 tiles) to `100` (far, 16 tiles; the default), in steps of 10 on the page |
| | Game speed | `gameplay.fightSpeed` | `0` real time (default) to `10` slow time: the speed of real time, which the time key (T) switches to from time-phase |
| | Fights start in | `gameplay.startInTimePhase` | `true` time-phase (default: each level starts so, as in the original), `false` real time; T switches during play |
| | Movement arrows | `gameplay.moveArrows` | Off (default), On: arrow buttons in the world's view |
| | Look/move cursors | `gameplay.helpCursors` | On (default), Off: the animated cursors for looking and moving |
| | Tooltips | `interface.tooltips` | on (default), off |
| | Tooltip delay | `interface.tooltipDelay` | 0, 250, 500 (default), 1000 ms |
| | Rules for new games | `rules` | `"fixed"` (default): the original's bugs fixed; `"classic"`: the original's rules, bugs included ([FIXED.md](FIXED.md)). A new game keeps the rules it started with |
| | Rules for this game (only while a game is played) | not in the file: kept in the saved game | below |
| Sound | Master, Music, Speech, Effects, Ambient volume | `sound.volumes` | 0 to 100 each (default `[100, 75, 100, 100, 100]`) |

The mouse turns the view at once and in proportion to the hand's motion, the same at any frame rate: every pixel turns it, from the first
frame of a motion, and it stops when the hand stops. (The original rounded each frame's turn, averaged it with the last frames' and dropped
small turns, which at today's frame rates swallowed a slow hand and kept turning after the hand stopped.) At sensitivity 1 a turn of half a
second goes about as far as in the original at its own 30 frames a second.

A scripted run (a playthrough, a key or click script) plays with the mouse's sensitivity 1, no inversion and the original's rounding and
averaging, whatever the file says, so its recorded mouse motion moves the view as it did when it was made.
Its new games play Classic, as the original it was recorded from.

### The rules of a game

Every game keeps its own rules, Fixed or Classic, in its save: a new game takes *Rules for new games*, a game saved by the original game
or by an earlier version plays Classic. What Fixed changes is listed in [FIXED.md](FIXED.md). The saved game stays in the original's format
(the rules sit in a part of the file the original never reads), so the original game loads it too.

*Rules for this game* switches the game being played. Choose the row, then press Enter to confirm (any other key keeps the rules). The game
is first saved as it is into `saves/rules-copies/` (named by the date and the rules it had), then saved with the other rules into the first
free slot, with the rules added to its description, and play goes on from there; the save you loaded is not changed. It is not allowed in a
fight, nor when every slot is taken.

If a save's rules cannot be read (a damaged file, or rules from a newer version), the game plays Classic and says so when it starts.

The launcher shows *Rules for new games* as the last row of its Files page; it writes the same `rules` setting. The game's other options
stay in the game. *Rules for this game* is only in the game.

You choose Fixed or Classic, never single fixes: the save keeps only that choice, and a game plays the fixes of the version that loads it.

### Ludmeister's mod

Deep7 plays Ludmeister's mod v1.1 (2012) as a mod pack made from your own copy of the mod. Convert it once:

    WizardsAndWarriorsEnhanced --convert-ludmeister MOD-FOLDER [--game GAME-FOLDER] [--out PACK-FOLDER]

MOD-FOLDER holds the mod's `deep6.exe`, `D6ITEM.dat`, `D6MONS.DAT` and `D6TRLIST.DAT` (unpacked from its download; do not copy them over the
game's). The game folder is the settings' unless `--game` names another; the pack is written to `packs/mods/ludmeister` unless `--out`
names another folder. Then tick it on the launcher's Mods page (or write `"packs": { "mods": ["ludmeister"] }` in `settings.json`). A
game folder patched with the mod's `deep6.exe` is refused, and the message names the converter.

With the mod, new games take its items, monsters, treasure lists, experience tables and class skill lists, and play the four formulas its
program changes: spell levels outside a class's schools (skill less 2 instead of half the skill), skill picks per level (a quarter of
Intelligence plus half the level, halved while catching up, at least 2), random encounters one step more often, and a Quick Learner's pick
(15 points more instead of 25). They play with Fixed or Classic alike; Classic plays the mod's own slips as the mod has them, Fixed guards
them ([FIXED.md](FIXED.md), "Mod guards"). *Rules for this game* shows "Fixed + Ludmeister mod v1.1" (or Classic).

A saved game keeps its mods, as it keeps Fixed or Classic: loading it plays its mods whatever the settings say. A save from 1.0 made with
the mod plays the converted pack. Where a save's mod is not installed, the game loads without it, says so, and still names the mod when
saved again. A save made by the original game plays no mod. The mod's no-CD and graphics patches are not needed.

## Advanced / for testing

These stay in the file and on the command line, and no page shows them:

| In the file | Flag | What |
|---|---|---|
| `display.renderer` | `--renderer gpu\|cpu` | `"gpu"` (default) or `"cpu"`, the software renderer |
| `camera.startView` | `--camera party\|follow\|strategic\|overhead\|behind` | `party` starts in first person by default. `follow` and `strategic` are experimental. Expect bugs. The last two views are for debugging. |
| `camera.debugViews` | `--debug-views on\|off` | Enables F8 for free flight, Shift-F9 for overhead and F10 for the rear debug view. Off by default. F7, F9, F11 and F12 work independently. |
| `camera.tacticalPick` | | a click in the debug camera's overhead or behind view picks what is under it there (`true` by default) |
| `mouse.deadZone` | | the up-down motion's dead zone: `0` (the GOG edition's, default) or `4` (the original code's) |
| `keys.map` `"ViewResolution"` | | the original's R key (its software renderer's half-size view); kept in the map, does nothing |
| `gameplay.preset` | | the original options book's *Basic setting*: `0` easy, `1` normal (default), `2` hard |
| `graphics` | | the original options book's graphics page's choices, kept as the book shows them; the renderer reads none of them |

`display.uiScaling` says how the original's 640 x 480 screens (the menus, the buildings, the character creation and sheet, the load and save
screens, the panels in the world, the movies) are enlarged to the window (the launcher's Display page, the game's menu, the options book's own page):

- `"sharp"` (the default): as large as fits, each pixel of the original a flat block, only the one screen pixel where two of them meet blended
  (sharp-bilinear), so the pixels stay crisp and even at 1.5x or 2.25x.
- `"smooth"`: as large as fits, blended (bilinear); softer, blurry at 1.5x or 2.25x. A settings file written before `"sharp"` existed keeps
  `"smooth"` if it says so (it is not changed).
- `"integer"`: by whole numbers only (1x, 2x, 3x ...), the nearest pixel; leaves wider borders (a 1280 x 720 window shows the interface at 1x).
- `"fsr"`: as large as fits, through AMD FidelityFX Super Resolution 1 (its edge-adaptive upscaler and sharpener) on the graphics card.

The upscaler runs on your own copy of the game's pictures as they are drawn; no upscaled picture is shipped. The software renderer
(`display.renderer` `"cpu"`) draws `"fsr"` as `"sharp"`. The scaling changes only the drawing: where the screens lie and where
the pointer points are the same for `"sharp"`, `"smooth"` and `"fsr"`.

Two `display` values shape a window wider than 4:3 (the launcher's Display page, the game's menu and the options book's own page):

- `display.townView`: `"edges"` (the default) puts the town's panels at the window's edges, the original's picture of the view (unchanged,
  at the interface's scale) in the middle between them and the frame's own blurred, darkened enlargement filling the space beside it;
  pointing works as in the original's picture. `"original"` keeps the town's screen 4:3.
- `display.sideBands`: `"blurred"` (the default) fills the sides beside a 4:3 screen (the buildings, the menus, the load screen, the
  character creation, the sheet) with the screen's own picture, enlarged, blurred and darkened; `"black"` leaves them black (and the town's
  space beside the frame).

`display.interfaceLook` is the *Interface look*, the first row of the Display page (the launcher's and the game's) and the key Ctrl-F9
on every screen (`keys.map` `"InterfaceLook"`): a quick way back to the original's look and back again.

- `"enhanced"` (the default): `uiScaling`, `townView` and `sideBands` are your own choices. The second bar beside each portrait (in the
  world and the town) is drawn amber while it shows stamina; mana stays blue and health green. In the other looks both stay the original's
  blue.
- `"original"`: the original's look: `uiScaling` `"sharp"`, `townView` `"original"`, `sideBands` `"black"`. Your own choices are kept in
  `display.enhancedLook` (for example `{"uiScaling": "fsr", "townView": "edges", "sideBands": "blurred"}`) and come back with `"enhanced"`.
  `"sharp"` rather than `"integer"`: both show each of the original's pixels as a flat block, and at a whole-number scale they are the same
  picture, but `"integer"` only takes whole steps, so a 1280 x 720 window would show the 640 x 480 interface at 1x with wide borders;
  `"sharp"` fills the window as the original filled its screen.
- `"custom"`: the look was the original's and one of the three was changed by hand; set it back and the row reads Original again. From
  Custom, Ctrl-F9 goes to the original's look and the row's right step to your enhanced choices.

`display.text` is the *Interface text* row (the launcher's and the game's Display page): how the interface's lettering is drawn.

- `"hd"` (the default): drawn afresh at the window's own resolution in EB Garamond (bundled, SIL Open Font License), in the original's places,
  colours and sizes, with the original fonts' shadows, outlines and plates; a line is never wider than the original's room for it (it is made a
  little smaller or narrower first). The lines break where the original breaks them.
- `"hdOriginal"`: the game's own letters, smoothed (each letter enlarged by Scale2x and averaged down to the window's pixels as it is drawn;
  nothing is shipped or saved).
- `"original"`: the game's own letters as pixels, enlarged as the rest of the interface (`uiScaling`).

The *Interface look* sets it too: `"original"` sets `text` to `"hdOriginal"` (kept with the others in `display.enhancedLook`).

A look that is not one of these becomes `"enhanced"`, and an unknown value in `display.enhancedLook` is left out; both are reported.

`keys.map` holds three keys of this program's own beside the original's: `"Settings"` (Alt-T: the settings on every screen),
`"InterfaceLook"` (Ctrl-F9) and `"Attack"` (F, in both modes; the original binds nothing to F). Only the first two take a modifier (`"Ctrl+"`,
`"Alt+"`); every other action is a plain key, as in the original.

*Attack* (the Keys page's row after *Fight*) acts in the world view as a left click with the steered member's ready mode: on the creature
under the pointer; else, with a weapon or a harming spell readied, on the nearest hostile creature in sight, within the weapon's or the
spell's reach and no more than a quarter turn from where the member faces; else the refusal sound. It can be bound to another key or cleared
like any other row.

Each portrait's second bar shows the readied spell's school's mana while a spell is readied, else stamina; pointed at, its help line says
which ("Stamina 38/40", "Mana (Fire) 12/30"), after the help delay and only with *Help texts* on.

## Translating the interface

This program's own words in the game's window can be translated: the tooltips' names ("Fight", "Next member"), the settings menu (its pages,
rows, values, buttons and lines, the Keys page's actions and key names), the main and in-game menus and their notices, and the page of ours and
the key list's key names (`book.key.Keypad 8`, English `NUMPAD8`) in the original's options book. The game's own texts (names, dialogue, the
options book's other pages) come from the game's files and follow them. The launcher is translated too.

Copy `docs/translation.example.json`, which lists every text with its English, beside `settings.json` as `translation.json`, and change the
texts. Its sections are `tooltips` (the names by screen), `settings`, `keys`, `menus`, `book`, `launcher`, `notice` (the notices of a game
loaded, why a `deep6.exe` is refused, the glitch-marks question), `pouch` (a pouch's two lines) and `rules` (the Warlock's class text
the Fixed rules give); a key is the section's name, a dot and the
key under it (`row.windowSize.name` under `settings` is `settings.row.windowSize.name`), and stays the same when the English changes. `{0}`,
`{1}` ... stand for a value put in (a name, a number) and may move. A text you leave out stays English; a key the program does not know, a
value that is not a text, or a file it cannot read, is named in the log (`logs`) and ignored. The file is read when the program starts (start
it again after a change), and never in scripted runs, recordings or tours. Only what is drawn changes: the settings file, saves and replays
keep the English names and the file's values.

The text is drawn as written. With *Interface text* set to the game's own letters (`"hdOriginal"` or `"original"`), each character is the
game font's letter of that code, so a translation whose own modded game fonts (`D6FNTnn.FNT`) draw other letters at Latin codes can type
its texts in that code (characters above 127 as `\u00XX`). The default HD text draws the characters themselves (EB Garamond has Latin,
Greek and Cyrillic). Boxes keep their size: a longer text is narrowed a little in HD text and may be cut, so keep row names about as long as the
English (the Keys page's two columns are the narrowest).

A language pack can carry these words too, as its `ww:` keys (LOCALISATION.md, "Our own texts"). With both, the pack's words win, and
`translation.json` gives the keys the pack leaves out.

## Packs

A language pack (its
manifest `pack.json`) or a mod (`mod.json`) is a folder, or a zip of one, in `packs/languages/` or `packs/mods/` beside the program. Its
manifest gives its id, name, author, version, the version of Deep7 it was made for, its format and the capabilities it uses (`text`,
`fonts`, `data`, `rules`, `textures`, `models`); Deep7 does not use a pack whose format or capability it does not know, and says why.
In `settings.json`, `packs.language` is the language pack's id (empty: English) and `packs.mods` the ids of the mods new games play. A saved
game keeps its own mods, as it keeps its rules; the language is not saved. A mod that only replaces pictures (a look mod, below) is the
exception: it applies to every game. The log (`logs`) lists the packs found at each start.

`WizardsAndWarriorsEnhanced --check-pack FOLDER-OR-ZIP` reads one pack as the game would and prints every problem (refused, or a warning);
its exit code is 0 for none, 1 for warnings only, 2 when the pack is refused. `--list-packs` lists the packs installed.

A language pack draws the game's texts in its words and changes nothing else: the rules, the keywords the game understands,
the saves and the replays stay the game's English. `packs.language` (or `--language-pack ID-OR-FOLDER` for one run) chooses
it. A pack whose letters the game's fonts lack is drawn in HD text whatever `display.text` says; the log says why. A pack
with pixel fonts of its own (accented Latin, built from your game's fonts) keeps the setting, and only a line holding a letter they lack is
drawn in HD; Greek and Cyrillic always are. The
language packs, their keys and the translators' commands (`--translator-template FOLDER`, `--pseudo-language-pack FOLDER`,
`--check-language-pack FOLDER-OR-ZIP`, `--make-font-pack FOLDER [--scripts latin]`) are described in LOCALISATION.md, and how to make one in TRANSLATING.md.
A language pack may also carry subtitles over the movies and movies of its own (LOCALISATION.md, "Subtitles and videos"); the
subtitles show while `packs.subtitles` is on (the default: the row *Movie subtitles*).

A mod changes the game's items, monsters, treasure lists, spells and the shops' starting stock by record and field (`data/*.json`) and
sets rule parameters from a fixed list (`rules.json`: the experience and class skill tables, three formula choices, the random monsters'
timers); no code. A mod's shop lists stock the shops of a new game, and once the shops of a saved game the mod joins (a game saved while
the mod was not installed); after that the shops keep their stock. Two mods that change the same field to different values cannot be
played together: `--check-pack` warns of it, the launcher's Mods page shows it, and the game does not start with them; the message names
the mods and the fields. Two that set it to the same value combine. The format is described in the source code's documentation.

A mod may also replace the game's pictures (`textures/`: PNG files of any size, an HD texture pack, or BMP files of the game's own kind,
24 or 8 bits, such as the game's pictures touched up) and models (`models/`, `.mdl` files in the original's format) by name. A PNG and a
BMP of the same picture in one mod: the PNG is used, and `--check-pack` warns. A model that lacks what the game's model of its name has (an animation, an attachment point) is refused,
with why. Two mods that bring the same picture or model with different files cannot be played together. `--check-pack FOLDER-OR-ZIP
--game DIR` checks a mod's pictures and models against your game folder (without `--game`, the settings' game folder). A language pack may
bring pictures the same way, for the words painted into them; they are drawn while it is the chosen language, also over a mod's
(LOCALISATION.md, "Translated pictures").

A mod that only replaces pictures (its capabilities are `textures` alone) is a **look mod**: it changes nothing a game keeps, so once
ticked it applies on every screen, from the main menu and party creation on, and to every game, new or saved, and no save names it (a
saved game loads without it and asks for nothing). A mod with
`data`, `rules` or `models` changes the game itself and keeps the rule above: new games play it, a saved game its own.

The launcher's **Mods** page lists the mods installed: tick the ones new games play (it writes `packs.mods`); a ticked look mod says
"Applies to every game". A folder or zip in `packs/mods` or `packs/languages` that the program cannot use is listed greyed, with why
(for example "portraits: no mod.json, so it is not a mod").

For example, a mod that replaces two portraits is a folder `packs/mods/portraits/` holding:

    mod.json
    textures/portrait/PCHEAD00.BMP
    textures/portrait/PCHEAD08.BMP

with `mod.json`:

    { "format": 1, "id": "portraits", "name": "Fixed portraits", "author": "You", "version": "1.0", "game": "1.1",
      "capabilities": ["textures"] }

Each picture is named after the game's picture, its folder included, in any case: `textures/portrait/PCHEAD00.BMP` (the game's own
BMP, as it is or touched up) or `textures/portrait/pchead00.png` replaces the game's `portrait/PCHEAD00.BMP`. A picture of the game's own
size looks as the original (a BMP keeps the original's see-through colour); a larger PNG is drawn smoothly in its place.
`--check-pack packs/mods/portraits --game DIR` says whether every picture reads and matches one of the game's. Then tick the mod on the Mods
page: it is a look mod, so it applies to your saved games too.

## Multiplayer (LAN, experimental)

Two to six players on one local network, the original's unfinished multiplayer made to play: MULTI-PLAYER CONNECT on the main menu. How to
host, join and play, and what is not finished yet: [MULTIPLAYER.md](MULTIPLAYER.md).

What it keeps on your PC:
- **Remembered entries:** the names, session names and addresses you type in the wizard (`MRUName.dat`, `MRUGame.dat`, `MRUTCPIP.dat`,
  beside the saves, five each).
- **Your place in a session:** `session-token.txt` beside the saves, so that joining again after a drop, a crash or a restart gives you your
  place back.
- **The host's recordings:** `sessions/session-<date>-<time>.wwmp` in the saves folder, one for each session hosted.

The host listens on UDP port 27960 (allow the program in the firewall when Windows asks). A session plays the game room's safeguard,
monsters and encounters, not the Gameplay page's; the mouse settings are each player's own.

## Command line

An option given on the command line wins over the file for that run and shows as fixed in the launcher:
`--settings FILE` (or the environment variable `WW_SETTINGS`) names another settings file; `--game DIR`, `--saves DIR`, `--size WxH`,
`--fullscreen`, `--vsync on|off`, `--msaa N`, `--gpu-driver D`, `--renderer gpu|cpu`, `--gamma G`, `--ui-scale S`, `--text hd|hdOriginal|original`,
`--camera party|follow|strategic|overhead|behind`, `--debug-views on|off`, `--no-sound`, `--setup` (show the launcher), `--no-launcher`, `--version`,
`--check-pack FOLDER-OR-ZIP`, `--list-packs` (above), `--convert-ludmeister MOD-FOLDER [--game DIR] [--out DIR]` (Ludmeister's mod,
above), `--language-pack ID-OR-FOLDER`, `--translator-template FOLDER`, `--pseudo-language-pack FOLDER`,
`--check-language-pack FOLDER-OR-ZIP`, `--make-font-pack FOLDER [--scripts latin]` and
`--play-movie intro|ending1|ending2|ending3 [--from TIME] [--shot-at TIME FILE]` (LOCALISATION.md),
`--convert-keyboard-translation FOLDER [--letters FILE] [--translation-json FILE] [--language ru] --out PACK-FOLDER` (TRANSLATING.md).
