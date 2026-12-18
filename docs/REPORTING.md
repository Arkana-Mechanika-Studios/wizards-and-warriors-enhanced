# Reporting a problem

Deep7 creates a local ZIP when you request a report. **Nothing is uploaded automatically.**
GitHub issues are public. Review the report before sharing it. It may contain a screenshot, typed text,
a saved game, logs and settings. Keep multiplayer recordings private.

## How to report

1. Make the report, either way:
   * in the game, press **Ctrl-F12** (the original game does not use it), on any screen: the main menu and the town too. A box says where the zip is; its screenshot is the picture last shown;
   * on the launcher (`--setup`, or hold Shift at start), the link **make a problem report** under the notice. It packs the logs of your
     last runs and your settings (and, after a crash, the recording of that crash).
   After a crash the launcher opens by itself, says what happened, and has the same link.
2. The program shows the folder with the zip (`reports\ww-report-<date>-<time>.zip`, beside the program; the newest 10 are kept).
3. Open <https://github.com/Arkana-Mechanika-Studios/wizards-and-warriors-enhanced/issues/new>, say what you did, what you expected and
   what happened. Include the version and steps that reproduce the problem. Attach only files you have
   reviewed and are comfortable making public. Never attach game data, passwords or connection tokens.

## A problem in multiplayer

1. Tell us the version, how many people played, which PC hosted and whether you used separate
   PCs. Include the session type, what happened on each screen and the steps that led to it.
2. Keep the host's report and one from each affected guest. After a crash, use the launcher to
   capture the previous run. Check screenshots and logs for personal information before sharing.
3. **Shared campaign.** There is no session recording. Give the last confirmed checkpoint
   number, where each player was and whether anyone disconnected or stayed at an inn.
   Include any save or recovery message, with private details removed.
4. **Ordinary session.** The host can keep the matching `session-<date>-<time>.wwmp`
   in the `sessions` folder under their saves. It can contain everyone's characters, town
   data and typed messages. [About recordings](MULTIPLAYER.md#the-session-recording)

**Never post a session recording, campaign folder, player key, recovery code, connection
token or password.** If the developers need an ordinary recording, agree on a private
way to share it with everyone's consent.

## Marking a glitch

When something looks or works wrong, **mark it where it happens**, before you make the report. A mark tells the developer *what* you saw and
*where*, which the recording alone cannot.

1. Press **Ctrl-F11** in the game (the original game does not use it). The game waits: nothing moves while you mark. **It works on every screen**: in the
   world, and in the main menu, the town and its buildings, the load screen, the options book, the character creation and the movies (a movie pauses).
2. **Click the spot** that is wrong. A red cross marks it. Click again to add more spots (a wall and the light on it, a button and its label).
   A mistaken spot goes away with a **right click on its cross**, or with **Backspace in an empty note**, which removes the last spot (the box's hint says both).
3. **Type a short note** of what is wrong: "the door has no texture", "this creature stands in the wall", "the button shows a plain box".
   The note takes any text: capitals, accents and letters of other scripts, digits and punctuation. It wraps inside the box, and a note longer than the box
   scrolls with the cursor (the box says how many lines are above); nothing is drawn outside the box. (The box's font is the game's own, so a letter it does not
   have shows as `?` on the screen; the note itself, and the report, keep every letter as you typed it.) The note holds up to 600 characters.
4. Press **Enter** to add the mark, or **Escape** to close the box and drop the mark (nothing is kept). The game goes on where it stopped. Enter does nothing
   until the mark has a spot or a note.

Make as many marks as you like (the newest 20 go in a report). The next report you make (Ctrl-F12, or the launcher's link) holds them, and its
box says how many: "It holds 2 glitch mark(s)". **Each mark is written to disk as soon as you add it**, in `reports\marks-pending\` (one folder for each mark, with its note and pictures): a mark is not
lost when the game closes or crashes before you make a report. The next report you make, in this run or a later one, packs every mark waiting there
(numbered from 1 in the order made) and then removes them from that folder. A mark made in an earlier run says so at the start of its note, because that
report's recording is of the later run: its frame cannot be replayed, but its note, pictures and facts are all there. **When the program ends with marks
not yet in a report, it says so** (in the log, and in a box) **and asks whether to make the report then.** After a crash, the launcher's report link makes the
report with the marks the crashed run had kept. You can delete the folder `reports\marks-pending\` to throw the waiting marks away.

For each spot the mark keeps the frame (a developer's replay stops there), where you clicked in the window and on the game's 640 x 480 screen, a
small crop and the whole picture, **what is under the point** (a creature, an item, a prop, a building or a door, with the model or building file
it comes from, its record, where it stands and how it is lit; or the interface element and the picture file it is drawn from), and where the
party and the camera were. Please write the note as you would tell it to a friend: what you expected, and what you saw instead.

On a screen that is not the world there is no creature or wall to name; the mark holds the screen's name (for example `new game: TownHub`), the picture shown, and under each
spot the **interface element and the picture file** it is drawn from. A mark made outside the world cannot be replayed to a frame (the recording holds the world's frames only): the
mark's note, picture and facts are what the developer reads. Where a tool cannot work (before the first picture is drawn) the game says so in a line on the screen and in the log.

**Ctrl-F10** shows or hides the **inspect box**: a small box beside the pointer with the same facts, live. It is off at the start, and it is in the
pictures of a report only while it is on. It is a good way to see what the game calls a thing before you mark it.

## What the zip holds

| File | What |
|---|---|
| `report.txt` | the version and commit, the system (Windows, .NET, processors, memory), why the report was made, the game program's size and checksum (which copy of the game you have), the last crash's error, the list of files and what was left out |
| `logs\` | the log of this run and of the one before (everything the program printed, and a crash's error) |
| `settings\settings.json` | your settings file |
| `screenshot.png` | the picture last shown, as you saw it: the world with its interface, or the screen open over it (the save screen, a sheet), the town or a menu (Ctrl-F12 in the game) |
| `marks.json`, `marks\` | your glitch marks and their pictures (above), including those kept from earlier runs; only when some were waiting |
| `recording\recording.wwrec` | the input recording of this run (below) |
| `saves\newest\` | the saved game written last |

Your user name, your user-profile folder and the computer's name are replaced by `<user>`, `<user-profile>` and `<machine>` in every text
file. Saved games and the picture are copied as they are; a saved game holds your characters' names. A file over 20 MB is left out (and
`report.txt` says so).

### The input recording

From the moment the program starts, it notes what the game is given: each frame's keys, mouse position and buttons, the clock's values
the game seeds itself from, what the game reads from your saves folder (the saved games it loads) and the time of day it saves, and the
settings you change while you play. Nothing else: no picture, no sound, no folder name or user name. It stays in memory, packed small,
until you make a report. Measured: a few bytes a frame, about 40 KB for ten minutes of ordinary play; it stops growing at 12 MB.

With it, a developer plays your run again on their own copy of the game, frame by frame, and sees what you saw. It is played only by the
build that made it. A walk begun on the new-game screens (party creation) is recorded but a replay cannot start it; a walk begun by
loading or continuing a saved game can.

## Where things are

Beside the settings file (`settings.json`, beside the program):

* `logs\ww-<date>-<time>.log`: one per run, the newest 5 are kept;
* `reports\`: the zips, the newest 10 are kept;
* `reports\marks-pending\`: the glitch marks not yet in a report (one folder each);
* `logs\session\`: the recording of the last crash;
* `saves\sessions\`: the host's recordings of ordinary multiplayer sessions.

You can read any of them, and delete them whenever you like.

## The console window

The game and the launcher open no console window. Started from a terminal, they print their messages there; **`--log-window`** opens a
console window of their own for the messages. The log file has them in every case.

## For developers

The headless host plays a report's recording: `WW.Host.Headless --replay-report <report zip or recording.wwrec> --game <game folder copy>`.
It prints whether each checkpoint (every 300 frames) held (`replay: same`, exit code 0) or where the replay differs (`replay: different`, exit
code 3); a game that fails where it failed for you prints that error. Another build's recording is refused (`--any-build` plays it anyway).
A recording names the packs the session played: each mod's and the language pack's id, version and a hash of its content, and a mod's rules
(the report holds none of their files). `--packs DIR` gives the replay a folder laid out as the game's `packs` (with `mods` and `languages`;
several joined by the system's path separator), and each walk plays the mods its save names, as the game does. A recorded mod not found
there, refused, or of another version or content is said plainly and refuses the replay (`--any-packs` plays it anyway). A language pack
changes only what is drawn: the replay says so and plays without it. A recording made before 1.1.1 names no pack: `--mods ID,...` names its
mods. A scripted run reads the mods of `--packs DIR` too (a test's modded session).
`--report-at N` makes a scripted run pack a report after N frames of a walk.

A host's session recording plays again with `WW.Host.Headless --mp-replay <session-....wwmp> --game <game folder copy>`: it prints whether
every player's frame held, or the first frame and player that differed.

To a glitch mark: `WW.Host.Headless --replay-report <report zip> --game <game folder copy> --mark N` plays the recording to the frame of mark N,
checks that the game there is the marked one (the same hash) and prints the note, the camera and what the mark found under each point.
`WW.Host.Sdl --walk --report <report zip> --mark N --game <game folder copy> [--png picture.png]` plays to the same frame, draws it with the software
renderer (no window), prints what is under each point now and whether it is what the mark holds (a mark made with the GPU renderer may differ at an
edge: the two renderers' picks agree on most pixels, not all), and with `--png` writes the picture with a cross at each point. `--mark-at
FRAME:X,Y:NOTE` makes a scripted run mark a glitch as a player would (`tN:X,Y:NOTE` after N turns of the front end, the town or a movie, with `--report-at tN`) (and `--mark-pictures DIR` writes its inspect and marker pictures).
