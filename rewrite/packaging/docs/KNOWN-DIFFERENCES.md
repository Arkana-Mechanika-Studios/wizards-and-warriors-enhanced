# Known differences from the original

What you may notice when you play Wizards & Warriors Enhanced after the original, in plain words. The rules of the game are the original's;
what differs is listed here. If you find another difference, please report it (see REPORTING.md).

## On purpose: what we changed or added

- **A launcher.** A settings screen before the game: the game folder, the display, the sound, the interface. The original has none.
- **Escape opens a menu in the world.** Save, load, settings, quit to the main menu. The original does nothing on Escape.
- **The settings on every screen.** Alt-T opens them anywhere: the main menu, the logo and the intro, character creation, the town and its
  buildings, the load screen, the world, the sheet and the map; Escape does the same on the town's and the front end's screens. The game
  waits under them, dimmed, and goes on as it was when they close. The original has its options book only (the hub's and the world's
  options ball). Where the original reads Escape (a talk, a typed name, the guide's scene, the credits, a movie) it still does.
- **An "original look" switch.** Ctrl-F9, or *Interface look* on the Display page, sets the interface to the original's look (4:3 town,
  black sides, crisp pixels) and back to your own choices.
- **Your own window.** Any window size, full screen, vertical sync, anti-aliasing, a GPU renderer (Direct3D 12 or Vulkan),
  and an interface scale. The original has fixed sizes.
- **The interface enlarged to the window.** The original's 640 x 480 screens (menus, buildings, character creation and sheet, the panels, movies) fill
  the window crisply by default ("sharp": each pixel a flat block, blended only on the screen pixel where two meet); *smooth*, whole
  steps and an optional upscaler (AMD FSR 1, on the graphics card) can be chosen. The original showed them at 640 x 480.
- **The interface's text drawn afresh.** By default every text of the interface (menus, buildings, the sheet, the message window, the
  books) is drawn at your window's own resolution in EB Garamond, in the original's places, colours and sizes, with the original's shadows
  and outlines; the lines break where the original breaks them. *Interface text* on the Display page brings back the game's own letters,
  smoothed (the Original look's choice) or as plain pixels. Text painted into the game's pictures (the screens' titles, the buttons' words)
  stays as it is.
- **Names the original cuts are shown whole when they fit.** The original cuts a name too long for its plate letter by letter ("LVL 1
  LOCKPI"); in HD text a name is made a little smaller or narrower first, so it is shown whole when it fits the plate that way. Only a few
  long names are still cut ("scroll of blessin"), where the original cuts them too. With *Interface text* set to the original's letters the
  names are cut as the original cuts them.
- **HD text breaks the message windows' lines afresh.** The original breaks a message at the window's width in its own letters; HD letters are
  narrower, so in HD text every message window (the world's, the buildings', the town guide's) shows its messages broken afresh at the HD
  width: fewer, longer lines, and earlier messages in the rows that frees. What the game keeps (the message ring, its scrolling) is the original's line for line; only the picture differs.
  The other panels' wrapped texts (a scroll, a description) are broken at the HD width too. With *Interface text* set to the original's
  letters the lines break as the original breaks them.
- **Wide screens.** The world's view fills the window. In the towns the original's picture stays as it is, with the panels at the window's
  edges; beside it and beside other 4:3 screens is a soft blurred copy of the picture. The settings *Town view* and *Side bands* bring the
  plain 4:3 look back.
- **Settings and saves beside the program,** not in the game's folder or in `%APPDATA%`. Saved games can instead go to the original's own
  `save` folder, shared with the original game (see SETTINGS.md).
- **A safe save of the settings.** The settings file, the saved games and the roster are written to a temporary file and moved into place,
  and the settings keep the last good copy as `settings.json.bak`. The original could leave a torn file when it was killed while writing.
- **The town's zoom keeps the original's pace** (a frame each 45 ms) on any screen. The original ran it as fast as the computer could redraw,
  so on a fast machine one click flew from end to end.
- **Problem reports and glitch marks** (Ctrl-F12, Ctrl-F11, Ctrl-F10): the program packs what a developer needs; nothing is sent. The original
  has nothing like them. See REPORTING.md.
- **Boxes that wrap their text,** and the typed name taking capitals, accents and punctuation as the original's keyboard does.
- **The brightness starts as the original's** (gamma 1). A settings file made by an earlier version keeps its own value; set *Gamma* on the
  Display page to change it.
- **The keys can all be changed** on the *Keys* page of the game's settings, and the mouse's look and steps on the *Mouse* page.
- **Long skill and trait lists scroll.** A member with more than 20 skills or 10 traits gets scroll arrows on the sheet's skill page (the
  journal's arrows), and the mouse wheel scrolls the list too; the level-up then lists every skill, so each can be raised. The original
  shows only the first 20 skills and 10 traits and the level-up lists 20 at most, so the rest could not be seen or raised. With 20 skills
  and 10 traits or fewer the page is exactly the original's.
- **Pouches open the member's own pack.** A pouch can be bought, carried, dropped and sold, but opening one shows the member's pack and
  the pouch holds nothing. The original's pouch screen was never finished and stops the game. Pouches that hold items are planned.
- **The R key does nothing.** In the original it draws the world's view at half size with its software renderer, a speed aid for slow
  computers; that view is not provided here.

## Still open: what is not like the original yet

- **Multiplayer** is not part of this release.
- **The sun and the moon keep their height over the dawn band** when you turn or look up and down. In the original they are points of the
  world while the band is laid flat from the horizon, so on a tipped or turned view the sun climbs over the band or sinks into it; here it
  stands over the band where the original puts it when you look straight at it.
- **The world is drawn twice as far outdoors,** 16 to 32 tiles instead of the original's 8 to 16, set by the same view distance slider and
  keys; the rules (how far creatures notice you) keep the original's distance. The far edge fades into the distance. This replaces "straight
  ahead the distance is the original's" below.
- **The view distance starts at its farthest:** the slider starts at 100 (16 tiles, drawn to 32); the original's Medium options start at 50
  (12 tiles).
- **The backdrop's hills keep their compass direction:** the original lays the band of hills and the horizon trees from the view's edge, so
  they slide along with the view at about half the world's pace as you turn; here they turn with the world. The band is about half again as
  wide on screen. **The horizon is steady:** the original hangs the band from the ground straight ahead, so it jumped up and down as you
  turned over hills; here it hangs from the mean height of the land all round you.
- **The far edge of the view is not trimmed tile by tile** as the original trims it: the original leaves out the trees and walls of the
  last row of ground the edge cuts, which made them pop in and out while turning when we did the same, so we draw everything up to the edge.
- **The far edge of the view is a circle around you,** not a line across the view: the original stops drawing at a fixed distance straight
  ahead, so at the sides of its view it sees farther, and on our wider view far crowns and trees popped in and out as you turned or looked
  up and down. Straight ahead the distance is the original's; at the sides of the view a few far trees the original shows are left out,
  and a tree past the edge goes whole instead of being cut across. A near crown is left out only when it is very near you, not when it
  reaches the side of the view.
- **The look of the world is close to the original's, not pixel for pixel.** We follow the original's own (software) renderer, not
  the fog and light of its 3D card path, and draw it at your window's size, so edges and distant details can differ by a pixel or a shade.
- **Windows (10 or 11, 64-bit); Linux x64 experimental.** The Linux release (`WizardsAndWarriorsEnhanced-0.9.0-linux-x64.tar.gz`)
  is built and packed from the same code. It needs a graphics card and driver with Vulkan (Mesa's or NVIDIA's own driver): without Vulkan the menus show but the 3D world is not drawn. Unpack it with `tar -xzf`, start
  `./WizardsAndWarriorsEnhanced-Launcher` (or `./WizardsAndWarriorsEnhanced`), and `./install-desktop-entries` adds it to the desktop's menu.
  It looks for the GOG copy in Heroic's list, the usual GOG / Heroic / Lutris folders and Wine prefixes (`WINEPREFIX`, `~/.wine`, Lutris,
  Heroic, Bottles, Proton), and finds the game's files whatever the case of their names. Its own `libSDL3.so.0` is loaded first, the
  system's SDL 3 if that one is deleted. The graphics card is used through Vulkan only (Direct3D 12 is Windows only).

## The original's own flaws, kept as they are

The game's rules are the original's, flaws included, because the aim is the same game. Players have found these, and we have checked that
the original does the same; none is changed in this release:

- The journal lists three classes of a member at most.
- Gaining several levels before you visit a guild gives one round of training, not one for each level.
- Enchanting armour with a resistance counts it by the body part's share (boots count less than a helm).
- The Warlock can train only the Moon and Fiend schools of magic, though its text says all.
- Create Portal works on every level but one, while Call of Home works only in the open lands.
- The level-up has no way back, and the world goes on while a member rises.
- A kill quest whose target was killed before you took the quest is never offered; a member away at the kill loses the quest.
- Torin keeps every Dragon Arrow handed to him, so after a few hand-ins his stock is full and a further arrow is refused.
- Medkawa goes back to walking about after every talk.
- An item that falls onto a low prop (a crate, a barrel, a gravestone) rests on top of it; beside a tree it falls to the ground.

## Not seen in the original, not yet understood

A few things players report could not be reproduced and are open: the Elder's animation, a cursor that stays red after holding Ctrl, the
view that now and then will not turn, snags in tight corridors under water, and the Glowstone missing from a Sunken City chest. The
Leprechaun's charm (the Stone Of Clover) did not crash the game when tried.
