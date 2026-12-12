Wizards & Warriors Enhanced
===========================

An enhanced rewrite of Wizards & Warriors (Heuristic Park, 2000) for today's Windows. It plays the game from your
own copy: no game data is included in this package.

What you need
-------------
- Your own copy of Wizards & Warriors, for example the GOG release, installed on this computer.
- Windows 10 or 11, 64-bit. Nothing else: the .NET runtime is inside the program and SDL3.dll is beside it.

Starting
--------
Unpack the folder anywhere. Start WizardsAndWarriorsEnhanced.exe to play: it opens the launcher by itself when it needs one (a first
start, no game found). Start "Wizards & Warriors Enhanced Launcher.exe" to open the launcher for the settings whenever you like
(WizardsAndWarriorsEnhanced.exe --setup does the same). The launcher looks for the game in the program's folder, the
folder above it and the folders directly inside it (a copy of the game in a "game" folder beside the program), then in the
usual places (the GOG install); if it cannot find it, choose the game's folder there. The program never writes into the
game's folder (one exception, below).

Settings and saves
------------------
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

Linux
-----
The Linux x64 release (WizardsAndWarriorsEnhanced-<version>-linux-x64.tar.gz) holds the same program for Linux. It needs
a graphics card and driver with Vulkan (Mesa's or NVIDIA's own driver): without Vulkan the menus show but the 3D world is not drawn. Unpack it with tar -xzf (it keeps the program executable), then run
./WizardsAndWarriorsEnhanced-Launcher for the launcher, or ./WizardsAndWarriorsEnhanced to go straight to the game.
./install-desktop-entries adds the game to the desktop's application menu (--remove takes it away). The game is your GOG copy,
installed through Heroic, Lutris, Wine or Bottles, or copied from Windows: the program looks in those places and finds the game's
files whatever the case of their names. libSDL3.so.0 beside the program is loaded first; delete it to use your system's SDL 3
(libsdl3-0, SDL3 or sdl3). Settings and saves are beside the program, else in ~/.config/WizardsAndWarriorsEnhanced.

Licence
-------
GNU General Public License, version 3 or later: LICENSE. The parts by others and their licences:
THIRD-PARTY-NOTICES.md. Changes per version: RELEASE_NOTES.md.
