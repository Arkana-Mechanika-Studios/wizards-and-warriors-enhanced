Deep7
=====

An enhanced rewrite of Wizards & Warriors (Heuristic Park, 2000) for Windows and Linux.
It reads the game data from your own copy.

Upgrading from Wizards & Warriors Enhanced
-----------------------------------------
Deep7 is the new name for the same project. The programs and settings folders keep their old names.
Original single-player saves still work. You can play from a solo save in an ordinary multiplayer
session. Shared campaigns start with a new world and copies of the players' characters.
Back up your settings, packs and entire saves folder before updating. Keep the old installation until
you have checked your characters and saves. Extract Deep7 into a new folder. If those files were beside
the old program, copy settings.json, packs and saves into the new folder while the game is closed.
If you chose a separate saves location, check the path on the launcher's Files page before playing.
If you also use the Workshop, extract its matching download into the new game folder.
To go back to 1.1, keep a separate copy of your new progress and restore the old installation
with its matching backup.

Camera controls
---------------
First person is the default in single player and multiplayer. Third person (F11) and strategic view (F9)
are experimental. Expect bugs. Press F7 to return to first person. Each player controls their own view.
Use the wheel to zoom. F12 switches shoulders in third person. In strategic view, drag the middle
mouse button to rotate. With Fight active, click to walk, interact or pursue and repeatedly attack
an enemy. Right-click to stop. See docs/SETTINGS.md for controls and known limitations.

What you need
-------------
- Your own copy of Wizards & Warriors, for example the GOG release, installed on this computer.
- Windows 10 or 11 (64-bit) or Linux x64. Both downloads include the .NET runtime and SDL 3.

Starting on Windows
-------------------
Extract the ZIP into a writable folder of its own. Start WizardsAndWarriorsEnhanced.exe to play. It opens the launcher when needed (a first
start, no game found). Start "Wizards & Warriors Enhanced Launcher.exe" to open the launcher for the settings whenever you like
(WizardsAndWarriorsEnhanced.exe --setup does the same). The launcher looks for the game in the program's folder, the
folder above it and the folders directly inside it (a copy of the game in a "game" folder beside the program), then in the
usual places (the GOG install); if it cannot find it, choose the game's folder there. The program never writes into the
game's folder (one exception, below).

Windows settings and saves
--------------------------
They are beside the program: settings.json and the saves folder, in this folder, so copying the folder carries them. Nothing goes to
%APPDATA% (unless this folder cannot be written, for example under Program Files: then they go to
%APPDATA%\WizardsAndWarriorsEnhanced, and the launcher says so). In the launcher's Files page, "Saves kept" can instead keep the
saved games in the original game's own save folder, shared with the original game; the program then writes only the saved games
there. More: docs\SETTINGS.md. Reporting a problem: docs\REPORTING.md.
What differs from the original game, and what is not finished: docs\KNOWN-DIFFERENCES.md.
The Fixed rules (the default for new games) and the Classic rules (the original's, bugs included): docs\FIXED.md.
Every bug players have reported, and what this program does about it: docs\BUGS.md.

  WizardsAndWarriorsEnhanced.exe --version   prints the version
  WizardsAndWarriorsEnhanced.exe --game DIR  starts with that game folder

Multiplayer (LAN, experimental)
-------------------------------
Two to six players can share an adventure on a trusted local network. Each player needs their own game data,
the same Deep7 build and a separate saves folder. Extract a fresh copy on each PC. Back up your roster
and its pouch files first. Continuing a save replaces the host's roster with the one from that save.

Choose MULTI-PLAYER CONNECT, enter your name and select TCP/IP, then Host or Join. The host needs UDP
port 27960 reachable on the LAN. Guests can leave the address blank to find games or enter the host's
address. Guests tick Ready and the host starts. Choose one character at the inn and leave by a gate.

To save a world for the same group, choose Shared campaigns. Everyone plays copies of their characters.
The host saves when the group first gathers in town, when active players return from an expedition
and on safe arrival at another level. There is no save timer. A fight, trade or unfinished action
can prevent a checkpoint. Press Escape to check the save number after a crossing.
Save campaign and Save and quit require all active players to be at town hubs.
Guests can choose Stay at inn in town so the rest can save and resume without them. Give the
others any keys or quest items they need first. Check that the save number advances. If a guest
disconnects without staying at the inn, saving is blocked until they rejoin. The original host
and all active players must return to resume a campaign.
Closing the window skips saving. Use the same protocol 12 build on every PC.
Keep campaigns/player.key private. Back up campaigns and store each rescue-*.txt file offline.
Lost key needs your own code. Hosts must approve guest replacements. Keep the latest .access
file with the world.
See docs/MULTIPLAYER.md before replacing keys or recovering a checkpoint.

Ordinary sessions update personal rosters at checkpoints. Escape leaves the world running. Use Leave
the session as a guest or Quit to the main menu as host. Read docs/MULTIPLAYER.md before playing.

Reporting a problem
-------------------
Press Ctrl-F12 to create a local report. Check it before sharing. Include the version and steps
to reproduce the issue. For a shared campaign, note the last checkpoint number. Only ordinary
sessions produce host recordings. Keep recordings, campaign files, keys and recovery codes private.
See docs/REPORTING.md.

Linux
-----
Unpack Deep7-<version>-linux-x64.tar.gz with tar -xzf to keep the executable permissions.
The game uses Vulkan for GPU rendering and falls back to software rendering if it cannot start the GPU.
From the extracted folder, run
./WizardsAndWarriorsEnhanced-Launcher for the launcher, or ./WizardsAndWarriorsEnhanced to go straight to the game.
./install-desktop-entries adds the game to the desktop's application menu (--remove takes it away). The game is your GOG copy,
installed through Heroic, Lutris, Wine or Bottles, or copied from Windows: the program looks in those places and finds the game's
files whatever the case of their names. libSDL3.so.0 beside the program is loaded first; delete it to use your system's SDL 3
(libsdl3-0, SDL3 or sdl3). Settings and saves are beside the program, else in ~/.config/WizardsAndWarriorsEnhanced.

Licence
-------
GNU General Public License, version 3 or later: LICENSE. The parts by others and their licences:
THIRD-PARTY-NOTICES.md. Changes per version: RELEASE_NOTES.md.
