# Provenance of code taken from other projects

Every file copied or adapted from another project is listed here. Third-party dependencies and their licences are in
`THIRD-PARTY-NOTICES.md`.

| File here | From | Licence of the source | Change |
|---|---|---|---|
| `rewrite/tests/WW.Architecture.Tests/Dependencies.cs` | the Darklands Restoration project, `Darklands.Architecture.Tests/Dependencies.cs` (an IL scanner of member and type uses) | GPL-3.0-or-later; the same author's own work (Arkana Mechanika Studios) | namespace, product list |
| `rewrite/tests/WW.Architecture.Tests/ArchitectureRulesTests.cs` | rewritten after `ArchitectureRulesTests.cs` of the same project: the "known exceptions only shrink" check and the I/O and clock rule are carried over; the rows, rules and names are this project's | the same | adapted |
| `rewrite/src/WW.Launcher/ILauncher.cs` | the same project's `Darklands.Launcher/ILauncher.cs` (the launcher's contract: reasons, context, result, surface, inputs) | the same | cut to this program's settings; the result carries the whole settings |
| `rewrite/src/WW.Launcher/Launcher.cs`, `LauncherModel.cs`, `LauncherScreen.cs` (and `.Render.cs`, `.Art.cs`) | `Darklands.Launcher/Launcher.cs`, `LauncherModel.cs`, `LauncherScreen*.cs` (the loop, the edited settings, the screen's state and input, the drawing with its art slots and drawn stand-ins) | the same | rewritten for this program: its own colours, its settings rows, pages as tabs; the structure (a model, a screen on a surface, no file writes) is carried over |
| `rewrite/src/WW.Launcher/Drawing/Canvas.cs`, `ImageOps.cs`, `Png.cs`, `TextFace.cs`, `Assets.cs` | `Darklands.Launcher/Drawing/` (the canvas, scaling and slicing, the PNG reader, TrueType text through StbTrueTypeSharp, the embedded fonts and art) | the same | namespace; `Assets` names this program's fonts |
| `rewrite/src/WW.Launcher/Resources/EBGaramond12-Regular.ttf`, `EBGaramond-Italic.ttf`, `EBGaramond-SemiBold.ttf` | the same files of `Darklands.Launcher/Resources/` (EB Garamond) | SIL Open Font License 1.1 (`OFL-EBGaramond.txt`) | none |
| `rewrite/src/WW.Launcher/Resources/EBGaramond-Bold.ttf`, `EBGaramond-Medium.ttf` | EB Garamond, https://github.com/octaviopardo/EBGaramond12 (`fonts/ttf/`, commit 106a4a6d, 2026-03-27); the game's HD interface text | SIL Open Font License 1.1 (`OFL-EBGaramond.txt`) | none |
| `rewrite/src/WW.Launcher/Resources/Cinzel-Bold.ttf` | Cinzel 2.000, https://github.com/NDISCOVER/Cinzel (`fonts/ttf/`, commit 968d2554, 2020-07-17) | SIL Open Font License 1.1 (`OFL-Cinzel.txt`) | none |
| `rewrite/src/WW.Launcher/GameFolders.cs`, `LauncherPlan.cs`, `SettingNames.cs` | `Darklands.Platform/GameFolderSearch.cs` (where to look for the game), `Darklands.Host.Sdl/Program.cs` (when to show the launcher), `CommandLineOptions.Overrides` (what the command line fixes) | the same | this game's files and ids; the disk reads passed in, so the search is tested without a disk |
| `rewrite/src/WW.Host.Sdl/LauncherHost.cs`, `SdlLauncherSurface.cs`, `FolderDialog.cs`, `StartKeys.cs` | `Darklands.Host.Sdl/LauncherHost.cs`, `SdlLauncherSurface.cs`, `SdlDialogs.cs`, `StartKeys.cs` | the same | SDL3-CS instead of its own native layer; the settings file is saved whole |
| `rewrite/src/WW.Host.Launcher/Program.cs` | `Darklands.Host.Launcher/Program.cs` (the launcher as a program of its own) | the same | this program's names and message |
| `rewrite/src/WW.Recording/`, `rewrite/src/WW.Host.Sdl/RunLog.cs`, `ReportPacker.cs`, `ReportMaker.cs`, `ConsoleWindow.cs`, `rewrite/src/WW.Host.Headless/ReportReplayHost.cs` | the same project's input recording and report (`Darklands.Platform/Recording/InputRecording.cs`, `Darklands.Presentation/Recording/GameRecording.cs`, `GameReplay.cs`, the run log and report in `Darklands.Host.Sdl`, `ConsoleWindow.cs`) | the same | rewritten for this program's frames, a delta-coded tape with checkpoints; `ConsoleWindow.cs` carried over with its namespace |
| `rewrite/src/WW.Launcher/GameFolders.Linux.cs` | `Darklands.Platform/GameFolderSearch.Linux.cs` (the Linux places: Heroic's installed games, GOG / Lutris folders, Wine prefixes, Proton, mount roots) | the same | this game's folder name and GOG id; Steam only for its Proton prefixes; reading passed in |
| `rewrite/src/WW.Host.Sdl/SdlLibrary.cs` | `Darklands.Host.Sdl/SdlNative.cs` (the `libSDL3.so.0` beside the program first, then the system's) | the same | a resolver on the bindings' assembly |
| `rewrite/packaging/build_sdl3.sh` | the same project's `tools/linux/build_sdl3.sh` (SDL3 built in an `ubuntu:22.04` container) | the same | the SDL commit of the Windows `SDL3.dll` |
| `rewrite/packaging/linux/WizardsAndWarriorsEnhanced-Launcher`, `install-desktop-entries` | `Darklands.Host.Launcher/linux/DarklandsRP-Launcher`, `install-desktop-entries` | the same | this program's names; one menu entry |
| `rewrite/src/WW.Host.Sdl/Properties/PublishProfiles/linux-x64.pubxml` | `Darklands.Host.Sdl/Properties/PublishProfiles/linux-x64.pubxml` | the same | this release's properties |
| `rewrite/src/WW.Host.Sdl/Shaders/fsr.hlsl` | AMD FidelityFX Super Resolution 1, `ffx_fsr1.h` v1.20210629 (EASU and RCAS, https://github.com/GPUOpen-Effects/FidelityFX-FSR) | MIT; notice in `THIRD-PARTY-NOTICES.md` | ported to HLSL; EASU and RCAS in one pass; reads only the drawn part of a picture; alpha carried; exact reciprocals |
| `rewrite/src/WW.Localization/FluentLocalizer.cs`, `FtlSource.cs`, `ILocalizer.cs`, `KeyMangling.cs`, `LocalizationDiagnostic.cs`, `MissingKeyLog.cs`, `OriginalLocalizer.cs`, `OriginalTable.cs`, `PseudoLocale.cs`, `TextBoxes.cs`, `LanguagePack.cs` | the same project's `Darklands.Localization/` (Fluent through Linguini, the key mangling, the missing-key log, the pseudo-locale, the boxes, the language pack) | GPL-3.0; the user's own work | namespace; this game's keys; the pseudo-locale pads with middle dots (`~` is a mark here); the boxes name a skin font; `LanguagePack` reads the files the shared pack loader gives. `GameTextFormat`, `TextOverlay`, `TypedWords`, `TranslatorTemplate` and `LanguageCheck` are ours, after the Darklands designs |
| `rewrite/src/WW.Workshop.Text/`, `rewrite/src/WW.Host.Common/Languages/LanguagePreview.cs` | the same project's `Darklands.Workshop.Text/` (the text project, export, import, XLIFF, chips, glossary, review marks, languages, the Workshop's version, the pack list, the preview, the groups) | GPL-3.0; the user's own work | this game's keys, template and check; no card rows, layouts or font building; the pack variables are Fluent terms; the preview drawn by this program's own text drawing |
| `rewrite/src/WW.Workshop/` | the same project's `Darklands.Workshop/` (the Deep7 Workshop's window, start page, editor, dialogs, theme, icons, translation box with its chips, import summary, settings), its Inter font files and its sample shelf's idea | the same | rewritten smaller: no Cards page; since 1.1 its look (palette, cards, packs table, icons, chips in the words' box) after Darklands', with this game's own launcher painting and Cinzel title for its banner, no Darklands picture; the samples are this program's own words only |
| `rewrite/src/WW.Host.Common/Languages/PixelFonts/` (`PixelFontBuilder.cs`, `GlyphMarks.cs`, `GlyphDesigns.cs`, `GlyphSpecials.cs`, `PixelFontPack.cs`, `pixel-glyphs.txt`), `rewrite/src/WW.Workshop.Text/FontNeeds.cs`, `rewrite/src/WW.Workshop/FontPackDialog.cs` | the same project's `Darklands.Presentation/Fonts/PixelFontBuilder.cs`, `Marks.cs`, `FontPackMaker.cs`, `Resources/PixelGlyphs.txt`, `Darklands.Workshop.Text/FontNeeds.cs` and its Workshop's font pack offer | the same | the letter designs and marks forked, with letters added; the builder rewritten for this game's fonts; our own `pixel-fonts/` format |

**OpenDeep6SDK** (MIT, Copyright (c) 2026 ReD and OpenDeep6SDK contributors): format knowledge and some reader layouts of
`rewrite/src/WW.Content` are adapted from it; its notice is in `THIRD-PARTY-NOTICES.md`.

**The Bink 1 movie decoder** (`rewrite/src/WW.Content/Movies/`) is this project's own code, written from the public descriptions of the
format (MultimediaWiki's "Bink Container", "Bink Video" and "Bink Audio" pages; Kostya Shishkov's 2009 notes on its coefficient coding),
without opening or copying any implementation's source. Its arithmetic follows the game's own player (RAD's `binkw32.dll`). The format's
constant tables, which those descriptions name but do not list, are not in this repository: the program reads them at run time from the
`binkw32.dll` in the player's game folder (`BinkTables.FromPlayer`).

**Sharp-bilinear** (the interface's "sharp" scaling, `Shaders/canvas.hlsli` and `WW.Host.Common/Canvas.cs` `SharpBilinear`) is this project's own
code, written from the definition of libretro's `sharp-bilinear` shader (Themaister, public domain), the blend one window pixel wide at any scale.

**The original game:** no code, data or text of Wizards & Warriors is in this repository. The rules are rewritten in C# from the
behaviour of the original program; the `// orig:` lines name the original functions they replace.

The licence of this project's own code is the GNU General Public License, version 3 or (at your option) any later version (`LICENSE`,
SPDX `GPL-3.0-or-later`), Copyright (C) 2026 Arkana Mechanika Studios.
