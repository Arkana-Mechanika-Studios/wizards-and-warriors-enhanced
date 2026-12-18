# Building Deep7

## What you need

- Windows 10 or 11, 64-bit.
- The .NET 10 SDK (`rewrite/global.json` names the version; a later 10.0 feature band works too).
- For the GPU renderer's shaders, one of:
  - **Microsoft DirectXShaderCompiler v1.9.2609** (the release of 2026-09-29, `dxc_2026_09_29.zip` from the project's GitHub releases page,
    https://github.com/microsoft/DirectXShaderCompiler/releases/tag/v1.9.2609; SHA-256
    `ad31b1fc8443175d204f77a611fdb3ef2ec42759bdc2f1167368de24a4a7e7f1`), unpacked to `tools\dxc\v1.9.2609\` in this folder or any
    folder above it, or named by the environment variable `WW_DXC` (the path of its `dxc.exe`). It compiles the shaders to DXIL
    (Direct3D 12) and SPIR-V (Vulkan). **A release build needs it.**
  - the Windows SDK's `dxc.exe` (10.0.22621.0): DXIL only, so Direct3D 12 only;
  - neither: the program builds without shaders and draws with its software renderer.
- To run the program or the tests that read the game: a copy of Wizards & Warriors (for example the GOG release). Point at a **copy**
  of its folder when you run the tests.

The packages (NLayer, StbTrueTypeSharp, ppy.SDL3-CS with SDL3, and xunit for the tests) are restored from nuget.org by the first build.

## Build and test

```powershell
dotnet build rewrite\WW.slnx
powershell -File rewrite\check.ps1                 # the gate: the build and every test project
powershell -File rewrite\check.ps1 -RequireGame    # the same, failing when no game folder is given
```

The build puts its output in `build\` next to `rewrite\` (`WW_BUILD_DIR` moves it). Warnings are errors, and every public member of the
program needs its XML documentation.

The tests find the game folder in `WW_GAME_DIR`, or in a one-line file `local\rewrite-game-dir.txt` in a folder above the build output.
Without one, each test that needs the game's files prints `NOT RUN` and passes; the others (the architecture and traceability rules, the
readers on made-up data, most of the rules) run on their own. Some tests also take a recorded session (`WW_SCENE_FILE`) or a saved game
(`WW_SAVE_FILE`); without them they report `NOT RUN` as well.

When less than 10 GB of memory is free, `check.ps1` runs the test projects one after another (`-Sequential` forces it).

## Run

```powershell
dotnet run --project rewrite\src\WW.Host.Sdl -c Release -- --game "<your game folder>"
dotnet run --project rewrite\src\WW.Host.Sdl -- --version
```

Without `--game` the launcher asks for the game folder. `--no-sound` starts without sound; `--fullscreen` and `--size WxH` set the
window; `--gpu-driver vulkan` or `direct3d12` picks the GPU path. The comment at the top of `rewrite/src/WW.Host.Sdl/Program.cs` lists
every option.

## The release package

```powershell
powershell -File rewrite\package.ps1
```

The script builds the Windows and Linux game and Workshop downloads in a private staging folder.
It publishes the archives and their SHA-256 files under `build\package\`. Set `WW_BUILD_DIR` to use
a separate build root. Use `-NoWorkshop` to skip the editor and `-NoLinux` to skip both Linux downloads.
The download names use `Product` and `Version` from `rewrite/Directory.Build.props`. For 1.2 the four names start
with `Deep7-1.2.0-` or `Deep7-Workshop-1.2.0-`. The executables and profile folders keep their earlier names.

The Windows ZIP contains the game with the .NET runtime and compiled shaders inside the executable.
`SDL3.dll` and `Wizards & Warriors Enhanced Launcher.exe` sit beside it. The download includes the
licences, player guides and `CHANGELOG.md` as `RELEASE_NOTES.md`. The script unpacks a fresh copy,
checks `--version`, runs the front end for 120 frames with SDL's dummy video driver and checks the
launcher starts the game with `--setup`.

Existing extracted folders stay untouched. Extract a new download into its own folder to test it.
If publication fails, the script tries to restore the previous archives and checksums. If a lock
prevents recovery, keep the staging folder named in the warning. Close any program using the
downloads and verify each checksum before distributing files.

Run `powershell -File rewrite\packaging\Test-PublishArchives.ps1` on Windows to check rollback
and retry with small disposable files. This test needs no game data.

### The Linux x64 release

The same script then builds `build\package\Deep7-<version>-linux-x64.tar.gz` (with its `.sha256`), on Windows; `-NoLinux`
leaves it out. It publishes the SDL host for linux-x64 (`rewrite/src/WW.Host.Sdl/Properties/PublishProfiles/linux-x64.pubxml`: self-contained,
one file) as `WizardsAndWarriorsEnhanced`, with `libSDL3.so.0`, the launcher script `WizardsAndWarriorsEnhanced-Launcher` and
`install-desktop-entries` (`rewrite/packaging/linux`) beside it and the same licence, notices and documents, and packs it with
`rewrite/packaging/PackTar.cs` (a .NET file-based program run by `dotnet run`), which writes the Unix modes a zip made on Windows lacks
(the program, the scripts and `libSDL3.so.0` 0755, the rest 0644) and checks the tarball: every file there, those executable, the ELF files
64-bit x86-64. Nothing is started: the Linux release is not tested by this script.

`libSDL3.so.0` is SDL 3.5.0 from the source of the Windows `SDL3.dll` (libsdl-org/SDL commit ea7a2dab), built by
`rewrite/packaging/build_sdl3.sh` in an `ubuntu:22.04` container, so it loads on Ubuntu 22.04 and later. It is not in the repository
(no binary files are): the first package run builds it with **Docker** (Docker Desktop on Windows, running) into
`build\sdl3-linux-x64\` and later runs reuse it; delete that folder to build it again. By hand, from `rewrite/`:

```
docker run --rm -v "$PWD:/src:ro" -v "$PWD/../build/sdl3-linux-x64:/out" ubuntu:22.04 sh /src/packaging/build_sdl3.sh /out
dotnet publish src/WW.Host.Sdl -p:PublishProfile=linux-x64 -p:WWRequireShaders=true -o <folder>
```

Building on Linux itself has not been tried: the publish should work there with the .NET 10 SDK and DirectXShaderCompiler's Linux build named
by `WW_DXC`; pack the folder with `tar -czf` so the program keeps its executable bit.
