# Deep7

**Deep7** is the new name for **Wizards & Warriors Enhanced** starting with version 1.2.

*Wizards & Warriors* — D.W. Bradley's 2000 party role-playing game from Heuristic Park, a land of villages, crypts, forests and
guilds seen through a first-person 3D view — rebuilt for Windows and Linux, and played from your own copy of the game.

**[Download the latest release](https://github.com/Arkana-Mechanika-Studios/wizards-and-warriors-enhanced/releases)** · [Installation](#getting-started) · [Upgrade from 1.1](#upgrading-from-11) · [Release notes](CHANGELOG.md)

## New in Deep7 1.2

- **[LAN multiplayer](#multiplayer-experimental) · Experimental.** Two to six players can explore together.
  Bring one character each, trade items, finish quests, share experience and raise a fallen ally from the spellbook.
- **[Shared campaigns](docs/MULTIPLAYER.md#shared-campaigns).** Save a world together and resume with the same characters.
  Guests can reconnect or stay at the inn while the others play.
- **Campaign backups and recovery.** Return to a manual save or one of three automatic backups.
  If you lose your player key, use your private recovery code to reclaim your characters.
- **[Third person and strategic view](docs/SETTINGS.md#camera-controls) · Experimental. Expect bugs.**
  Follow your character from behind or look down on the action. Each player controls their own camera.
- **Strategic controls.** With Fight active, click to walk, use objects, talk or pursue and repeatedly attack an enemy.
  Right-click to stop. Drag with the middle mouse button to rotate the view.
- **Player animations.** All 33 original player models can move, attack, cast, react to hits and fall in multiplayer.
  Some poses are approximate.
- **[Movie subtitles and translation tools](docs/TRANSLATING.md#new-in-120-for-translators).** Language packs can subtitle the intro and endings.
  The [Workshop](docs/WORKSHOP.md) adds picture and subtitle editors and highlights new text for translators.

### One adventure, two players

| Host · Shamino sees Birgitte | Guest · Birgitte sees Shamino |
| :---: | :---: |
| ![Birgitte in a forest clearing, with both party portraits and the chat visible](docs/screenshots/multiplayer/world-host.jpg) | ![Shamino outside the town gate, with the same portraits and chat](docs/screenshots/multiplayer/world-guest.jpg) |

### Two new camera views

| Third person · F11 | Strategic view · F9 |
| :---: | :---: |
| ![A purple-robed spellcaster facing a giant skull in a red and gold chamber](docs/screenshots/game/third-person.png) | ![Overhead view of a character marked by a gold ring and two creatures on a wooded lakeshore](docs/screenshots/game/strategic.png) |

**First person is the default** in single player and multiplayer. Press **F7** to return to it.
Zoom with the mouse wheel in either experimental view. Press **F12** to switch shoulders in third person.

<details>
<summary>More screenshots of the game and launcher</summary>

<p>
<img src="docs/screenshots/game/start-screen.jpg" width="49%" alt="The start screen: the game's title picture with Start the game, Multi-player connect, Play intro, Credits and Quit the game" />
<img src="docs/screenshots/game/character-creation.jpg" width="49%" alt="Creating a character: choosing one of the ten races" />
<img src="docs/screenshots/game/town.jpg" width="49%" alt="The village of Valeia and its inn, on a wide window" />
<img src="docs/screenshots/game/walk-outdoors.jpg" width="49%" alt="A lake shore: the forest, its tall pines and the far hills beyond" />
<img src="docs/screenshots/game/crypt.jpg" width="49%" alt="A corridor of a crypt lit by a wall sconce" />
<img src="docs/screenshots/game/fight.jpg" width="49%" alt="A spell bursts in sparks on a creature" />
</p>

<sub>The game as it plays (`docs/screenshots/game`): the start screen, character creation, the village of Valeia, a lake shore
with the world drawn twice as far as the original draws it, a crypt, a spell on a creature.</sub>

<p>
<img src="docs/screenshots/game/guide-talk.jpg" width="49%" alt="Gareth, the guide, speaking in the village" />
<img src="docs/screenshots/game/character-sheet.jpg" width="49%" alt="A character sheet: the inventory of a ninth-level Zenmaster" />
<img src="docs/screenshots/game/spell-wheel.jpg" width="49%" alt="The spellbook: the wheel of the six schools of magic" />
<img src="docs/screenshots/game/automap.jpg" width="49%" alt="The automap of a level, drawn as the party explores" />
</p>

<sub>Gareth the guide, a late-game character's inventory, the spellbook, the automap.</sub>

<p align="center">
<img src="docs/screenshots/launcher.png" width="60%" alt="The launcher's Files page: the game folder, the saves folder, where the saves are kept, the settings file, the rules for new games" />
</p>

<sub>The launcher, a settings screen before the game. The game's pictures above are the original's, drawn by this program from your copy.</sub>

</details>

## About Deep7

Deep7 rewrites the game in C# for .NET 10, with its own renderer (Direct3D 12 or Vulkan through
SDL3), its own platform layer and its own sound, music and movie playback. The rules of the game — combat, characters,
magic, items, creatures, the scripts of the levels — have been rewritten from the original program and checked against it: ported
functions were run beside the original's own machine code on the same states, and sessions played in the original are replayed and
compared frame by frame. The pictures, the music and the sound are the original's, drawn and played from your own copy of the game.

**You need your own copy of Wizards & Warriors**, for example the GOG release. Nothing from the game is included here or in the
releases: the program reads your installation and never writes into it (unless you ask it to keep the saves there, below).

## Upgrading from 1.1

Your original single-player saves still work. Shared campaigns start with copies of your characters
and a new world. A single-player save cannot be converted into a shared campaign.

Close the game and Workshop. Back up your settings, packs and **entire saves folder**, including the roster and its pouch files.
Extract Deep7 into a new folder. If you kept these files beside the old program, copy `settings.json`, `packs` and
`saves` into the new folder. On the launcher's **Files** page, check the game and save locations before playing.
Keep the old installation until you have checked your characters and loaded a save.

The executables and profile folders keep their existing names. On Linux, run `./install-desktop-entries` in the
new folder to update an existing menu shortcut. If you use the [Workshop](docs/WORKSHOP.md), extract its matching
download into the new game folder. To go back to 1.1, keep a separate copy of your new progress and
restore the old installation with its matching backup.

## Getting started

1. Download `Deep7-1.2.0-win-x64.zip` from the
   [releases page](https://github.com/Arkana-Mechanika-Studios/wizards-and-warriors-enhanced/releases) and unpack it into a folder of
   its own. It holds the game (`WizardsAndWarriorsEnhanced.exe`, with the .NET runtime inside it, and `SDL3.dll`), the launcher
   (`Wizards & Warriors Enhanced Launcher.exe`), the licence and notices, `RELEASE_NOTES.md`, a short `README.txt` and a `docs` folder.
   Nothing else has to be installed.
2. Start **`Wizards & Warriors Enhanced Launcher.exe`**, a settings screen before the game. It looks for your game in the program's
   folder, the folder above it and the folders directly inside it (a copy in a `game` folder beside the program), then in the usual
   places (GOG's install, Steam's libraries); if it finds none, press **Browse** on the *Game folder* row and choose the folder with
   `deep6.exe` (or type, paste or drop it). Look at the display and sound pages if you like, then press **Play**.
3. Play. From then on `WizardsAndWarriorsEnhanced.exe` goes straight to the game: the logo, the intro, the start screen. Hold
   **Shift** while it starts, or start it with `--setup`, to get the launcher again. If the game cannot be found or cannot start, the
   launcher opens by itself and says why.

Your settings and saved games are **beside the program** (`settings.json` and a `saves` folder), so copying the folder carries them. If
that folder cannot be written (a copy under Program Files) they go to `%APPDATA%\WizardsAndWarriorsEnhanced` instead and the launcher
says so. The launcher's *Saves kept* row can choose **in the game folder** instead: the saves then go to the original's own `save`
folder (`save\gameNN.sav`), shared with the original game — the one place the program writes in the game's folder.

### Linux

There is also a release for Linux x64, `Deep7-1.2.0-linux-x64.tar.gz`. It is built from the same code and plays the same Windows copy
of the game (GOG's), installed through Heroic, Lutris, Wine or Bottles, or simply copied from Windows.

1. Unpack it with `tar -xzf Deep7-1.2.0-linux-x64.tar.gz` (tar keeps the program executable; if a tool of yours
   lost that, `chmod +x WizardsAndWarriorsEnhanced WizardsAndWarriorsEnhanced-Launcher install-desktop-entries`). The folder holds the game
   (`WizardsAndWarriorsEnhanced`, with the .NET runtime inside it, and `libSDL3.so.0`), the launcher script
   (`WizardsAndWarriorsEnhanced-Launcher`), `install-desktop-entries`, the same licence, notices, release notes, `README.txt` and `docs`.
2. Run `./WizardsAndWarriorsEnhanced-Launcher` for the launcher (the settings screen; its **Play** starts the game), or
   `./WizardsAndWarriorsEnhanced` to go straight to the game, as on Windows. `./install-desktop-entries` adds the game to your desktop's
   application menu (`--remove` takes it away; run it again after moving the folder).
3. Without a game folder named, the program looks in its own folder, the folder above it and the folders directly inside it, then in
   Heroic's list of installed GOG games, the usual GOG / Heroic / Lutris folders
   (`~/Games/Heroic/Wizards and Warriors`, `~/GOG Games`, `~/Games`), and Wine prefixes (`WINEPREFIX`, `~/.wine`, Lutris' `~/Games/*`,
   Heroic's and Bottles' prefixes, Steam's Proton prefixes, also on a Steam Deck's SD card), each under `drive_c/GOG Games` or GOG Galaxy's
   folder; if it finds none, choose the folder with `deep6.exe` in the launcher. The game's files are found whatever the case of their names.
4. SDL: the release carries its own `libSDL3.so.0` (SDL 3.5.0, built on Ubuntu 22.04: it should load on Ubuntu 22.04 and later, Debian 12
   and later and SteamOS), loaded before the system's. If it does not load on your system, delete it and install SDL 3 instead (Debian 13
   and Ubuntu 25.04 and later `libsdl3-0`, Fedora `SDL3`, Arch and SteamOS `sdl3`): the program then uses the system's `libSDL3.so.0`.
   The Linux build uses Vulkan for GPU rendering. If it cannot start the GPU renderer, it draws the game in software.

The settings and saves go beside the program as on Windows; if that folder cannot be written, to `~/.config/WizardsAndWarriorsEnhanced`
(or `$XDG_CONFIG_HOME/WizardsAndWarriorsEnhanced`).

## Playing

The keys and the mouse are the original's. In the world:

| Keys | What |
|---|---|
| Up and Down, or keypad 8 and 2 | walk forward and back |
| keypad 4 and 6 | turn |
| Left and Right, or keypad 7 and 1 | step sideways |
| PageUp and PageDown, or keypad 9 and 3; keypad 5 | look up and down; look straight ahead again |
| Shift; keypad 0 | run; jump |
| Space; T | pass the turn in a fight; the time key: switch between real time and time-phase (turn by turn) |
| X | disarm a trap |
| F1 to F5; F6 | the fight, magic, steal, use and carry hotkeys; the automap |
| Enter | talk |
| P; W; Tab | pause; the dialog window's size; the mouse's up-down axis (tilt or walk) |
| keypad + and - | the view distance, farther and nearer |
| Ctrl | hold to override the safeguard mode (target anyone) |

**In single player**, use the floppy-disk button to save while exploring. The red cross at the bottom of the left column
opens the save screen; save there, or press its own red cross to go back to the main menu. In a town the party is kept after each
building you leave, as in the original. The hub offers only Load. [Multiplayer saving works differently](#multiplayer-experimental).

The mouse works as in the original: click what you want to use or talk to in the view, drag members in their panels, click a portrait to
steer that member and right-click it to open its sheet. Looking with the mouse turns the view at once and in proportion to your hand, at any
frame rate (the original's smoothing was made for 20 to 30 frames a second and felt sluggish today); *Sensitivity* on the Mouse page sets
how far.

Deep7 also adds these shortcuts. The menu descriptions apply to single player.
**In multiplayer, Escape opens the session menu and the world keeps running.**

| Keys | What |
|---|---|
| Alt-T | the settings, on every screen: the main menu, character creation, the town, the buildings, the world, the sheet, the map (the game waits under them; Alt-T or Escape again closes them) |
| Escape | in the world, a menu: save, load, settings (pages Display, Mouse, Keys, Gameplay and Sound), quit to the main menu; on the town's and the front end's screens the settings, where the original gives Escape no use (in a talk, a typed name, the guide's scene and the credits it is the original's) |
| F11 / F9 | third person / strategic view (experimental, expect bugs) |
| F7 | return to first person (default) |
| Mouse wheel | zoom in third person or strategic view |
| F12 | switch shoulders in third person |
| Middle mouse drag | rotate the strategic camera |
| Ctrl-F9 | switch the interface between the original's look and yours (*Interface look*, below) |
| Ctrl-F11 | mark a glitch where you see it (below) |
| Ctrl-F10 | an inspect box by the pointer: what is under it |
| Ctrl-F12 | make a problem report (below) |

### Multiplayer (experimental)

Choose **MULTI-PLAYER CONNECT** for two to six players on a trusted local network. Use the same
Deep7 build on every PC. Each player needs their own game files, saves folder and character.
**Back up your saves, roster and pouch files before you start.**

| What you want | What the host chooses | Where progress goes |
| --- | --- | --- |
| A world the same group can resume | **Shared campaigns** | The host saves the world and copies of everyone's characters. Personal progress stays separate. |
| A one-off adventure | **New adventure** | Each player's personal characters update at checkpoints. |
| To play from the host's solo save | **Continue a save** | The host's current roster is replaced by the one in that save. Personal characters update as you play. |

In a **shared campaign**, the host saves automatically when the group first gathers in town,
when all active players return to town hubs and after safe level changes. **There is no save timer.**
Press Escape to check the last checkpoint. To save by hand, gather at town hubs and have the
host choose **Save campaign** or **Save and quit**.

Leaving or disconnecting blocks further saves until that player rejoins. If a guest plans to miss
a session, hand over any needed quest items and choose **Stay at inn** before leaving. Check that
the save number advances. The original host and all other active players must return.

Keep your `campaigns/player.key` private and store each world's `rescue-*.txt` offline.
[Lost key](docs/MULTIPLAYER.md#lost-key) requires your code and, for guests, host approval.
See the [multiplayer guide](docs/MULTIPLAYER.md) for setup, backups and recovery.

| Host · Save campaign | Guest · Stay at inn |
| :---: | :---: |
| ![The host's Escape menu confirming shared checkpoint 2](docs/screenshots/multiplayer/save-campaign.png) | ![The guest's Stay at inn option and a reminder to hand over quest items](docs/screenshots/multiplayer/stay-at-inn.png) |

## Settings

The launcher sets the game folder, the saves, the display (and, under *Advanced*, the graphics card's driver) and the sound; the game's own
settings (Alt-T on any screen, or Escape) have the pages Display, Mouse, Keys, Gameplay and Sound. Each row explains itself in the line under
the rows when you point at it or select it. The Gameplay page is the original game's options with its own names (Random monsters,
Monster difficulty, Safeguard mode, View distance, Game speed, Movement arrows, Look/move cursors), the same values its options book shows,
and the tooltips. Everything is kept in `settings.json`, beside the program. The ones you may want:

| Setting | What |
|---|---|
| `paths.gameFolder` | your game's folder |
| `paths.saveFolder`, `paths.savesInGameFolder` | another folder for the saves (empty: `saves` beside the program); `true` keeps them in the game's own `save` folder |
| `display.width`, `display.height`, `display.fullscreen` | the window, 1280 x 720 by default; full screen |
| `display.vsync`, `display.msaa` | wait for the display's refresh (`true`); anti-aliasing samples, `1`, `2`, `4` (default) or `8` |
| `display.gpuDriver` | the launcher's *Advanced* row: `vulkan`, `direct3d12` or empty (automatic, SDL's choice); on Linux `vulkan` or empty only |
| `display.gamma` | the *Brightness* row, `1` (the original's) by default, `0.5` to `3` |
| `display.uiScaling` | how the game's 640 x 480 interface fills the window: `sharp` (default: crisp, each pixel a flat block, blended only where two meet), `smooth` (bilinear, softer), `integer` (whole steps only, wider borders), or an upscaler on the graphics card, `fsr` (AMD FSR 1); the software renderer draws it `sharp` |
| `display.interfaceLook` | the *Interface look* row, first on the Display page, and Ctrl-F9: `original` sets the three below to the original's look (`sharp`, `original`, `black`), `enhanced` (default) gives back your own choices of them (kept meanwhile in `display.enhancedLook`); `custom` when you change one of them while the look is the original's |
| `display.text` | the *Interface text* row: `hd` (default: the lettering drawn afresh at the window's resolution in EB Garamond, with the original's shadows and outlines), `hdOriginal` (the game's own letters, smoothed; the *Interface look* `original` sets it) or `original` (the game's letters as pixels) |
| `display.townView`, `display.sideBands` | on a wide window: the town's panels at the window's `edges` (default) or the `original` 4:3 screen; a `blurred` (default) or `black` fill beside 4:3 screens |
| `mouse.sensitivity`, `mouse.invertUpDown` | how far the view turns and tilts for a mouse motion, `0.25` to `3` (default `1`, the original's); the up-down motion turned the other way (`false`) |
| `gameplay.encounters`, `gameplay.difficulty` | *Random monsters* `0` Seldom, `1` Average (default), `2` Often; *Monster difficulty* `0` Easy, `1` Normal (default), `2` Hard |
| `gameplay.safeMode` | *Safeguard mode*: `0` Safe, `1` Protected, `2` Guarded (default), `3` Deathmatch |
| `gameplay.viewDistance` | the view distance slider, `0` (near) to `100` (far): 8 to 16 tiles for the rules, drawn twice as far outdoors; `100` by default (16 tiles, drawn to 32) |
| `gameplay.fightSpeed` | *Game speed*, the speed of real time: `0` real time (default) to `10` slow time |
| `packs.language`, `packs.subtitles` | the language pack (empty: English); its subtitles over the movies, `true` (default) or `false` (the *Movie subtitles* row) |
| `sound.volumes` | master, music, speech, effects and ambient, `0` to `100` (default `[100, 75, 100, 100, 100]`) |
| `keys.map` | each action's keys by name, e.g. `"Forward": ["Keypad 8", "Up"]`, `"Settings": ["Alt+T"]`, `"InterfaceLook": ["Ctrl+F9"]`; set them on the settings' *Keys* page |

A value out of range is replaced by its default and reported. A command-line option (`--game`, `--saves`, `--size 1600x900`,
`--fullscreen`, `--gpu-driver`, `--no-sound` and so on) wins over the file for that run. The whole file and the
command line: [docs/SETTINGS.md](docs/SETTINGS.md), also in the release's `docs` folder.

## Status: version 1.2.0

Single-player mode includes the front end, intro movie and menus, party creation, towns with their guilds and shops, the
levels and their walk, the fights, the spells, the items, the creatures, the scripts and events of the levels, the automap, the journal,
saving and loading in the original's own save format.

**Other changes in 1.2.0**

- **Save fixes** preserve spells learned while exploring and the state of opened chests across saves and level changes.
- **The mouse** turns the view at once and the same at any frame rate; the cursor stays put after a right-click look.
- **The camera** (Fixed rules): looking up or down stops just short of straight up or down, so the picture no longer turns over and walking
  forward never goes backwards. Classic keeps the original's limit.
- **Fixed:** a crash when the pointer passed over an item that a save or a level's return had brought back; two creatures drawn as one
  (a skeleton on a worgur, a bird on a butterfly); the experience lines after a kill; picture-only mods in party creation; the launcher's
  rows and buttons with a translation's longer words.
- **Toad Village water** now uses the animated water texture in both renderers. The solid surface that showed
  through the pond has been removed. See [issue #5](https://github.com/Arkana-Mechanika-Studios/wizards-and-warriors-enhanced/issues/5).

New in 1.1.2:

- **Easier picture mods:** a mod's pictures may be the game's own BMP files as well as PNG; a mod that only changes pictures applies to
  every game, saved ones included; the launcher's Mods page says why a folder is not a mod. See [docs/SETTINGS.md](docs/SETTINGS.md#packs).
- A chosen language pack loads even when a folder of the same name (a translation's source files) sits beside the program, and converted
  packs are named after their language.

New in 1.1.1:

- **A fight that could hang is fixed:** a heal could put an arrow back on the ground twice, and the game then looped for ever on that spot.
- **An Attack key**, F by default: it attacks the creature under the pointer, else the nearest foe ahead in reach.
- **The bar beside each portrait says what it shows** when you point at it (stamina, or the readied school's mana); with the Enhanced
  look stamina is amber.
- **Heal, cure and potion lines** show in the battle log at once.
- **Language packs carry translated pictures** (`textures/`), and the settings pages make room for a translation's words.
- **The launcher finds the game in a folder beside it**, such as `game`.
- **After a hang** the launcher says so plainly and Play starts the program afresh.

New in 1.1:

- **Language packs.** A pack in `packs/languages/` draws the game in another language: the game's texts from your copy, the lines it
  joins from parts, the journal, the names, and every word of ours. Accented Latin letters the game's fonts lack are built in the game's own
  pixel look from your font files, or drawn in HD; Greek and Cyrillic are always drawn in HD. The game plays the same and saves stay the same. No translation
  ships with the game: [docs/LOCALISATION.md](docs/LOCALISATION.md) and [docs/TRANSLATING.md](docs/TRANSLATING.md).
- **The Deep7 Workshop (beta)**, a translators' editor with a live preview, as a separate download: [see below](#the-deep7-workshop).
- **Mods** in `packs/mods/`, chosen on the launcher's Mods page: their own data, rules, shops, pictures and models.
- **Pouches hold items** (Fixed rules), and more of the original's bugs are fixed: [docs/FIXED.md](docs/FIXED.md).
- **Fights start in time-phase** in every level, as the original's single play does; *Fights start in* in the settings keeps real time.

The full list is in `RELEASE_NOTES.md`.

New in 1.0:

- **Classic and Fixed rules.** New games play **Fixed** by default: the original with its known bugs and exploits fixed, each one a
  separate rule listed in [docs/FIXED.md](docs/FIXED.md) (also in the release's `docs` folder). **Classic** keeps the original's rules, bugs included. Both fix
  the bugs that damage saved games, lose items or quests for good, or stop the game. A saved game keeps the rules it was started with;
  games saved by the original or by 0.9.0 play Classic, and "Rules for this game" in the settings switches a running game (a copy is
  kept first).
- **Ludmeister's mod v1.1** plays in full, with Classic or Fixed alike: since 1.1 it is converted once into a mod pack from your copy of the mod (see [SETTINGS.md](docs/SETTINGS.md#ludmeisters-mod) and [FIXED.md](docs/FIXED.md#mod-guards)).
- **Your own texts.** A `translation.json` beside `settings.json` replaces the program's own texts (the tooltips, the settings, the
  launcher); `docs/translation.example.json` in the release lists them all. The game's own texts come from your copy of the game.
- **Linux x64** is a supported release like Windows.

The renderer is the program's own and draws at any window size. It follows the original's software renderer — its sky by the game's
clock, its fog and light — with a few improvements: the horizon stays steady and the far hills keep their place as you turn, nothing at
the edge of the view pops in and out, and outdoors the world is drawn twice as far as the original draws it (the rules keep the
original's distance).

Left out on purpose: the R key's half-size view, the original's speed aid for slow computers, is not provided.

Everything that knowingly differs from the original is listed with its reason in [docs/KNOWN-DIFFERENCES.md](docs/KNOWN-DIFFERENCES.md);
what the Fixed rules change is in [docs/FIXED.md](docs/FIXED.md), and every bug players have reported, with what this program does about it, in
the bug register [docs/BUGS.md](docs/BUGS.md). If anything else differs, or does not work on your machine, please report it.

## The Deep7 Workshop

<p align="center">
<img src="docs/screenshots/workshop/editor-preview.png" width="80%" alt="The Deep7 Workshop's editor: the game's English, a translator's French beneath it, and the preview in the game's own lettering" />
</p>

The **Deep7 Workshop** (beta) is an editor for translators, a download of its own: it shows the game's English beside your words, draws
them as the game draws them (in your game's fonts, with the width each text needs), groups the people's lines by person, checks the
pack with the game's own check, imports and exports texts (JSON, CSV, XLIFF, an AI's answer) and starts the game with your pack. It
makes the same language packs you could write by hand. Download `Deep7-Workshop-1.2.0-win-x64.zip` or
`Deep7-Workshop-1.2.0-linux-x64.tar.gz` from the
[releases page](https://github.com/Arkana-Mechanika-Studios/wizards-and-warriors-enhanced/releases) and unpack it into Deep7's folder
(it also works with Wizards & Warriors Enhanced 1.1). Open a pack made for an older version and it shows what is new since then, ready to translate. Its
**Pictures** page starts a translation of the game's pictures with words, and **Subtitles** the movies' subtitles from a timing
template. [docs/WORKSHOP.md](docs/WORKSHOP.md) shows it with pictures,
[docs/TRANSLATING.md](docs/TRANSLATING.md) is the step-by-step guide. A translation made for the original game that coded its letters
as the game's fonts drew them becomes a pack with the game program's `--convert-keyboard-translation`.

## Reporting a problem

Press **Ctrl-F11** to mark a glitch, then **Ctrl-F12** to create a local report. After a crash,
use **Make a problem report** in the launcher. **Nothing is uploaded automatically.**

[Open an issue](https://github.com/Arkana-Mechanika-Studios/wizards-and-warriors-enhanced/issues/new)
with your version and the steps to reproduce the problem. For multiplayer, include the player count,
session type and what happened on each PC. Review attachments for personal information. Reports can
include screenshots, typed text, settings and a saved game. Keep player keys, recovery codes, campaign
files and multiplayer recordings private. [Reporting guide](docs/REPORTING.md)

## License

Deep7 is free software: you can redistribute it and/or modify it under the terms of the GNU General Public License
as published by the Free Software Foundation, either version 3 of the License, or (at your option) any later version. See `LICENSE`.

This covers the project's own code only. *Wizards & Warriors* itself is not part of it and not licensed by it; you need your own copy of
the game. It is a trademark of its owners; this project is not affiliated with or endorsed by them. Third-party components keep their
own licences (`THIRD-PARTY-NOTICES.md`); code reused from other projects is listed in `PROVENANCE.md`.

## Community

Questions, bug reports and suggestions: the project's
[GitHub issues](https://github.com/Arkana-Mechanika-Studios/wizards-and-warriors-enhanced/issues). New versions come out on the
[releases page](https://github.com/Arkana-Mechanika-Studios/wizards-and-warriors-enhanced/releases).

---

## Technical section

### Building

Requirements: Windows 10 or 11 (64-bit) and the .NET 10 SDK; `BUILDING.md` has the details, the optional shader compiler and the
release package.

```powershell
dotnet build rewrite\WW.slnx                 # build everything (warnings are errors)
powershell -File rewrite\check.ps1           # the gate: the build and every test project
dotnet run --project rewrite\src\WW.Host.Sdl -- --game "<your game folder>"
powershell -File rewrite\package.ps1         # the release zip, with a start check
```

`package.ps1` also builds the Linux x64 tarball: the same program published for `linux-x64` with
`libSDL3.so.0` beside it, built once from the source of the Windows `SDL3.dll` by `rewrite/packaging/build_sdl3.sh` in an `ubuntu:22.04`
container (Docker), packed with Unix modes so the program and the scripts stay executable, and checked statically (it cannot be started
on Windows). `-NoLinux` skips it.

The build's output goes to `build\` beside `rewrite\`. The version is set once, in `rewrite/Directory.Build.props`
(`WizardsAndWarriorsEnhanced.exe --version` prints it).

### How it is made

The game's rules are a C# reimplementation of the original program, kept apart from the screens, the sound and the host
([docs/architecture.md](docs/architecture.md)). Each ported function cites the original function it replaces by name
(`// orig: <Name_> (<module>)`); the tests check that every type carries such a line and that no address of the original program appears
in the code. A part that does not yet do what the original does is marked `STAND-IN` with what it lacks.

The rules are checked against the original itself ([docs/faithfulness.md](docs/faithfulness.md)): **function tests** ran the original's
machine code and the C# on the same generated states and compared every changed byte, call and return value; **recorded sessions**
played in the original are replayed from the same saved game and the rewrite's state is compared with the recording column by column on
every frame. The function tests drive the original through a harness that is not part of this repository; the replay tests need
recordings that hold game data and report `NOT RUN` here. The files the program reads are described in [docs/formats.md](docs/formats.md).

### Layout

| Folder | What |
|---|---|
| `rewrite/src/WW.Core` | the game's rules (no I/O) |
| `rewrite/src/WW.Content` | the readers of the game's files |
| `rewrite/src/WW.Runner` | the game's frame and session, the screens' logic, the settings |
| `rewrite/src/WW.HostApi` | the plain data between the game and a host |
| `rewrite/src/WW.Host.Sdl`, `WW.Host.Common`, `WW.Host.Headless` | the game program players start (SDL's window, GPU renderer and sound); what the hosts share (the interface's layout and skin, the software renderer, the walk loop and the menus); a host without a window, for tests |
| `rewrite/src/WW.Host.Launcher`, `WW.Launcher` | the small launcher program; the launcher's screens |
| `rewrite/src/WW.Net` | the multiplayer's network (LiteNetLib): the session, the codecs of inputs and frames, the LAN list |
| `rewrite/src/WW.Localization`, `WW.Workshop`, `WW.Workshop.Text` | the language packs; the Deep7 Workshop, the translators' editor |
| `rewrite/src/WW.Recording`, `WW.PixelFont` | input recordings, problem reports and glitch marks; the pixel font |
| `rewrite/tests` | the architecture and traceability rules, the readers on the player's files, the rules, the hosts |
| `rewrite/semantics` | the field tables of the original's main records (offsets, types, meanings), checked by the tests |
| `rewrite/packaging` | the release's `README.txt` and player documents |
| `docs` | architecture, faithfulness, file formats, known differences, problem reports, the screenshots |

### Tests

```powershell
powershell -File rewrite\check.ps1                 # the build and every test project
powershell -File rewrite\check.ps1 -RequireGame    # the same, failing when no game folder is given
```

Tests that read the game's files take a copy of its folder from `WW_GAME_DIR`; without it they report `NOT RUN` and the rest run.

### Third-party components

SDL3 (through ppy.SDL3-CS), NLayer, StbTrueTypeSharp, LiteNetLib and the launcher's fonts (EB Garamond and Cinzel, SIL Open Font License) ship
in the release with the .NET runtime; xunit is used by the tests; the shader compiler is a build tool. Their licences are in
`THIRD-PARTY-NOTICES.md`. *Wizards & Warriors* is a 2000 game by Heuristic Park; this project contains none of its files.

## Dedication

This project is dedicated to D.W. Bradley and to everyone at Heuristic Park who made Wizards & Warriors — a world we are still glad to
walk through, a quarter of a century on.
