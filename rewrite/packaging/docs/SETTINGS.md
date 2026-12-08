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
- **On Linux (experimental).** The same rules: `settings.json` and `saves` beside `WizardsAndWarriorsEnhanced`, in the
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
| | Town view | `display.townView` | below |
| | Side bands | `display.sideBands` | below |
| | GPU driver * (launcher, under *Advanced*) | `display.gpuDriver` | automatic (empty), `vulkan`, `direct3d12` (Windows only; on Linux a `direct3d12` is reported and replaced by automatic) |
| Mouse | Look button | `mouse.lookButton` | `0` left looks, right looks and walks (default); `1`, `2` right looks (the original's three choices) |
| | Sideways motion | `mouse.sidewaysSteps` | turns (default), steps |
| | Up-down motion | `mouse.upDownWalks` | tilts (default), walks |
| | Sensitivity | `mouse.sensitivity` | 0.25 to 3 in steps of 0.25, 1.0 (the original's) by default: how far the view turns and tilts for a motion of the mouse while looking |
| | Invert up-down | `mouse.invertUpDown` | off (default), on: the up-down motion turned the other way |
| Keys | one row an action | `keys.map` | Forward, Back, Step left, Step right, Turn left, Turn right, Look up, Look down, Run, Jump, Pass, Time key (real time or time-phase), Disarm, Menu, Centre view, Override (the safeguard mode's), Distance in, Distance out, Up-down axis, Pause, Dialog window, Talk, Fight, Magic, Steal, Use, Carry, Automap, Open settings, Switch look |
| Gameplay | Random monsters | `gameplay.encounters` | `0` Seldom, `1` Average (default), `2` Often (the original's spawn frequency) |
| | Monster difficulty | `gameplay.difficulty` | `0` Easy, `1` Normal (default), `2` Hard |
| | Safeguard mode | `gameplay.safeMode` | `0` Safe, `1` Protected, `2` Guarded (default), `3` Deathmatch: how your clicks treat friendly characters; hold Ctrl (the override key) to target anyone |
| | View distance | `gameplay.viewDistance` | `0` (near, 8 tiles) to `100` (far, 16 tiles; the default), in steps of 10 on the page |
| | Game speed | `gameplay.fightSpeed` | `0` real time (default) to `10` slow time: the speed of real time, which the time key (T) switches to from time-phase |
| | Movement arrows | `gameplay.moveArrows` | Off (default), On: arrow buttons in the world's view |
| | Look/move cursors | `gameplay.helpCursors` | On (default), Off: the animated cursors for looking and moving |
| | Tooltips | `interface.tooltips` | on (default), off |
| | Tooltip delay | `interface.tooltipDelay` | 0, 250, 500 (default), 1000 ms |
| Sound | Master, Music, Speech, Effects, Ambient volume | `sound.volumes` | 0 to 100 each (default `[100, 75, 100, 100, 100]`) |

A scripted run (a playthrough, a key or click script) plays with the mouse's sensitivity 1 and no inversion, whatever the file says, so its
recorded mouse motion moves the view as it did when it was made.

## Advanced / for testing

These stay in the file and on the command line, and no page shows them:

| In the file | Flag | What |
|---|---|---|
| `display.renderer` | `--renderer gpu\|cpu` | `"gpu"` (default) or `"cpu"`, the software renderer |
| `camera.startView` | `--camera party\|overhead\|behind` | the debug camera's view the window starts in |
| `camera.debugViews` | `--debug-views on\|off` | the debug camera's keys work (F8 free, F9 overhead, F10 behind and above, F7 back); `false` by default, and then those keys do nothing |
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

- `"enhanced"` (the default): `uiScaling`, `townView` and `sideBands` are your own choices.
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

`keys.map` holds two keys of this program's own beside the original's: `"Settings"` (Alt-T: the settings on every screen) and
`"InterfaceLook"` (Ctrl-F9). Only these two take a modifier (`"Ctrl+"`, `"Alt+"`); every other action is a plain key, as in the original.

## Command line

An option given on the command line wins over the file for that run and shows as fixed in the launcher:
`--settings FILE` (or the environment variable `WW_SETTINGS`) names another settings file; `--game DIR`, `--saves DIR`, `--size WxH`,
`--fullscreen`, `--vsync on|off`, `--msaa N`, `--gpu-driver D`, `--renderer gpu|cpu`, `--gamma G`, `--ui-scale S`, `--text hd|hdOriginal|original`,
`--camera party|overhead|behind`, `--debug-views on|off`, `--no-sound`, `--setup` (show the launcher), `--no-launcher`, `--version`.
