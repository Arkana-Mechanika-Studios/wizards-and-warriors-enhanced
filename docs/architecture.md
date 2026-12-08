# Architecture

Wizards & Warriors Enhanced is a new program, not a patched copy of the original. The game's rules are rewritten in C# from the original
program; everything around them (the window, the renderer, sound, input, files, the menus' drawing) is the program's own.

## Projects and their layers

The solution is `rewrite/WW.slnx`. Dependencies point down; `WW.Architecture.Tests` checks the rules below on the compiled assemblies.

| Project | Holds | May reference |
|---|---|---|
| `WW.HostApi` | the plain data that passes between the game and a host each frame: input, the scene to draw, sounds, music, screens. Only enums and unmanaged structs, so a C interface could mirror it | nothing |
| `WW.Core` | the game's rules: the party and its movement, collision and physics, the creatures' decisions, the fight, spells, items, events and scripts, the screens' logic, text | nothing |
| `WW.Content` | the readers of the game's files (`formats.md`) and of saved games, and their writers where the game writes | `WW.Core` |
| `WW.Runner` | the game's frame loop and session: it starts a game, runs its turns on a game thread and hands each frame to the host; the menus, the replay of recorded sessions | `WW.HostApi`, `WW.Core`, `WW.Content` |
| `WW.Host.Sdl` | the program players start: SDL3 window and input, the GPU renderer (SDL_GPU: Direct3D 12 or Vulkan) and the software renderer, sound and music output, movies, the interface skin | `WW.HostApi`, `WW.Runner` |
| `WW.Host.Headless` | the same game without a window, for tests and checks | `WW.HostApi`, `WW.Runner` |
| `WW.Launcher` | the launcher: finds the game folder, sets paths and options before the game starts | (its own) |

`WW.HostApi`, `WW.Core`, `WW.Content` and `WW.Runner` are **pure**: they may use only the framework assemblies that do no input, output,
threads or devices. The game never calls the host: it reads the files through an interface the host gives it (`IGameFiles`) and returns
what to draw and play as data. Two hosts given the same input give the same frames, which the tests check by hashing each frame on both.

## The frame

The original runs its game loop and draws inside it. The rewrite keeps the original's order of work within a turn (input, the party,
creatures, physics, events, effects, the camera) on a game thread, and the host draws the frame the turn produced. The game's random
numbers come from the same generator as the original's, drawn in the same order, so a recorded session plays the same way.

Floating-point arithmetic follows the original's: plain C# `double` arithmetic, cast to `float` where the original stores a float, gives
the original's bits under the original's x87 control word (53-bit precision). `WW.Core/X87.cs` holds the few operations that need more
care (rounding to integers, the original's trigonometric tables). The tests compare these against real x87 results.

## The renderer and the interface

The renderer is the program's own: it draws the levels, terrain, models, sprites, water and sky from the game's files, at any window size,
with its own lighting of the original's light maps. The interface (the world's panels, the screens of the towns and guilds, the
inventory, the dialogs) is laid out by skins (`WW.Host.Sdl/Ui/*.json`), which name the game's own pictures by file and place; the pictures
themselves are read from the player's copy at run time.

## Where code comes from

Every type of the program says where it comes from on a comment line: `// orig:` names the original function it replaces, with its
module, or `// new:` says it has no counterpart in the original. `faithfulness.md` describes how the rewrite is checked against the
original. Parts that do not yet do what the original does are marked `STAND-IN` in the code, with what they lack.
