# Building Wizards & Warriors Enhanced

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

It publishes the SDL host self-contained for win-x64 (the .NET runtime, `SDL3.dll` and the compiled shaders inside), puts the small launcher program beside it (`Wizards & Warriors Enhanced Launcher.exe`, built from `rewrite/src/WW.Host.Launcher`
for the .NET Framework every Windows has: it only starts `WizardsAndWarriorsEnhanced.exe --setup`), adds `LICENSE`,
`THIRD-PARTY-NOTICES.md`, `CHANGELOG.md` and the player's `README.txt`, zips it as
`build\package\WizardsAndWarriorsEnhanced-<version>-win-x64.zip`, then unpacks the zip and checks that the program starts (`--version`,
then its front end for a few frames on SDL's dummy video driver, then the launcher program, which must start the game program with `--setup`). The version is `Version` in `rewrite/Directory.Build.props`.

### The Linux x64 release (experimental)

The same script then builds `build\package\WizardsAndWarriorsEnhanced-<version>-linux-x64.tar.gz` (with its `.sha256`), on Windows; `-NoLinux`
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
