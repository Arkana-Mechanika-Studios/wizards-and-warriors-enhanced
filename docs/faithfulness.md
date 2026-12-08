# How faithfulness is checked

The rules of the game are meant to do exactly what the original program does: the same results from the same state, the same random
numbers in the same order, the same float bits. Presentation is free: the renderer, the window, the sound output and the menus' drawing
are the program's own. This page says how the first part is checked, and which checks a public checkout can run.

## Traceability: every rule names its original

Each type and each ported function carries a comment line `// orig: <OriginalName_> (<module>)`, the original function it
replaces, or `// new:` when it has no counterpart. The original program carries debug information with its own function and data names;
the code cites those names. The tests (`TraceabilityTests`, `CitationStartTests` in `rewrite/tests/WW.Architecture.Tests`) check
that every type has such a line, that each citation starts with a name, and that no address of the original program appears in the code.
The project checks each cited name against the original's own names before this repository is written. A part that does not yet do what the original does is marked `STAND-IN` in a
comment that says what it lacks (`StandInLabelTests` checks the form).

## Function by function, against the original's machine code

During development each ported function was run against the original program's own code for that function, on generated states:
a small harness runs the original's machine code on a state, records every byte it changed, every call it made and its return value, and
the C# function is run on the same state and compared byte for byte. Callees are either run for real or answered with the original's
answers. Planted errors in the C# are used to check that a comparison can see a difference. This harness runs the original program and
is not part of this repository; its results are part of the history of each function.

## Recorded sessions, frame by frame

Sessions played in the original were recorded with the original's state hashed in columns at every frame (the party, the creatures, the
objects, the random generator's count). The rewrite replays the same input from the same saved game and compares its own state with the
recording, column by column, at every frame, and the full records at chosen frames. A replay holds when every column matches on every
frame. These tests (`SessionReplayTests` and the walk tests of `rewrite/tests/WW.Runner.Tests`) need the recordings, the saved games and
the game; without them they report `NOT RUN`.

## Readers against the game's files and the original's memory

The readers (`rewrite/tests/WW.Content.Tests`) are tested on made-up data in the repository and, given a game folder, on every file of the
player's copy: each file read whole, sizes and counts as the original expects, round trips where the game writes. Where a table was
dumped from the original's memory while it ran, the reader's result is compared with it (those tests report `NOT RUN` without the dumps).

## Floating point

The original computes with the x87 at 53-bit precision. The tests in `rewrite/tests/WW.Core.Tests` (`X87VectorTests`) compare the C#
arithmetic and `WW.Core/X87.cs` with real x87 results on generated operands; a fuller set of vectors runs when it is present.

## Same frames on every host

The headless host and the SDL host run the same game and must give the same hash for every frame of a scene (`SameHashOnBothHostsTests`),
so the program a player starts plays the game the tests checked.

## What a public checkout runs

Without the game: the architecture, traceability, hygiene and semantics rules, the readers on made-up data, and the rules' own tests.
With `WW_GAME_DIR` set to a copy of the game's folder: the readers on the player's files and the tests that start the game from its
files. The recorded sessions and memory dumps of the original are not distributed (they hold game data); the tests that need them report
`NOT RUN`.
