# File formats the program reads

Wizards & Warriors Enhanced reads the player's own copy of the game from the game folder at run time.
The repository holds no game file and no bytes of one.

The readers are in `rewrite/src/WW.Content`.
They do no file access themselves: a host hands them the bytes.
A file that is cut short or does not match its format raises `ContentFormatException`.

The tests in `rewrite/tests/WW.Content.Tests` check each reader against the player's files when a game folder is given.
Without a game folder those tests report NOT RUN.

Some reader layouts were adapted from OpenDeep6SDK (MIT licence).
Every layout was also read from the original program's code and checked against the game's files.

All numbers are little-endian.
Paths below are relative to the repository root.

## Levels (BSP)

Files: `.bsp` level and model files, in the level and `models` folders.
Reader: `rewrite/src/WW.Content/Bsp/BspLevelReader.cs` (types `BspLevel`, `BspGeometry`, `BspCollisionData`).
Entity text is parsed by `rewrite/src/WW.Content/Bsp/BspEntityParser.cs`.

The format is a Quake-style BSP, version 28.
The header is the version and 15 (offset, length) pairs, 124 bytes in all.
The lumps are in Quake order.

| Lump | Content | Record size |
|---|---|---|
| 0 | entities (text, NUL terminated) | text |
| 1 | planes | 20 |
| 2 | textures (always empty; the textures are in a `.twd`) | none |
| 3 | vertices | 12 |
| 4 | visibility | bytes |
| 5 | nodes | 24 |
| 6 | texture info | 52 |
| 7 | faces | 20 |
| 8 | lighting (one `u16` per surface edge) | 2 |
| 9 | clip nodes | 8 |
| 10 | leaves | 28 |
| 11 | mark surfaces | 2 |
| 12 | edges | 4 |
| 13 | surface edges | 4 |
| 14 | models (sub-models such as doors) | 68 |

The reader gives the game the geometry, the clip-node hulls for collision, and the entity list.
Two entity classes matter: `light` (origin and an id) and `func_door` (model number, slide or rotate, axis, travel, flags).

Notes:
- A BSP holds at most 100 `light` entities. The full light list comes from the level's `.lgt` file.
- Leaf contents -4 (slime) behave as open space for water tests.
- Bit `0x1000` of the texture-info flags is a spare bit above the 12-bit texture number.

### Lighting files

Reader folder: `rewrite/src/WW.Content/Lighting/`.

| Extension | Reader | Content |
|---|---|---|
| `.lf`, `.lfs` | `LightmapFaceTable.cs` | per BSP face, six `i32`: s-min, t-min, width, height, texel count, texel offset |
| `.ls`, `.lss` | `LightmapTexels.cs` | `i32` byte count, then the texels (`.ls` colour RGB565, `.lss` intensity 0..31) |
| `.lgt` | `PointLightList.cs` | 16 bytes per light: x, y, z, intensity as floats |
| `.rgb` | `LightColorList.cs` | 4 bytes per light: R, G, B, unused |

The lightmap is laid on the face plane's dominant axes with one texel per 32 BSP units.

### Texture wads for levels

Files: `.twd`, one per level, plus the shared water wad.
Reader: `rewrite/src/WW.Content/Textures/TextureWad.cs`.

The layout is `i32 -666`, `i32` palette count, `i32` texture count.
Then come the palettes, each 32 shade rows of 256 RGB565 values.
Then each texture: a 64-byte name, an `i16` palette number, `i32` width and height, and four mip levels of palette indices.

## Terrain and navigation

Files: the terrain and navigation files of the outdoor areas and of every level.

| Extension | Reader | What it gives |
|---|---|---|
| `.TMR` terrain map | `rewrite/src/WW.Content/Terrain/TerrainMapReader.cs` | tile grid with heights, textures, baked light, walls, water |
| `.nvs` navigation graph | `rewrite/src/WW.Content/Navigation/NavReaders.cs` | points with positions and links |
| `.l2n` leaf table | `rewrite/src/WW.Content/Navigation/NavReaders.cs` | one navigation point per BSP leaf |
| `.bol`, `.TOL`, `.FOL`, `.NAV`, `.LIT` object lists | `rewrite/src/WW.Content/Objects/ObjectListReader.cs` | placed props, monsters, items, BSP buildings, trees, nav points, lights |

Terrain map (`.TMR`):
- A 4096-byte header holds the width and height in tiles (multiples of 32). The rest of the header is editor data that the game does not read.
- A name table of 1024 four-byte entries follows. A name selects a tile texture.
- Then `width * height` tiles of 16 bytes, row by row: texture `u16`, height `s16`, six baked light bytes, a constant word, wall flags, water kind, wall type, one zero byte.
- Related files: `rewrite/src/WW.Content/Terrain/TileNames.cs`, `TileTexture.cs`, `TerrainWallFiles.cs`, `LevelInteriorsReader.cs`.

Navigation graph (`.nvs`):
- `i32 -666`, an editor counter, a point count.
- Then 32 bytes per point: position (three floats), one float the game does not use, six `s16` links, a `u16` flags word, a `u16` id.
- Links are 0-based with -1 for none.
- The `.l2n` file holds one `s16` per BSP leaf, also 0-based with -1 for none.
- The per-level link tables (`D6LINKnn`) are in the records section below.

Object lists:
- Records are 64 bytes. Record 0 is a header with the record count.
- Each record has a kind byte, a three-character id, position, rotation, and kind-specific bytes.
- The record index is the object's tag in the world. The reader keeps deleted records in place.

## Models and animations

Files: `.mdl` in the `models` folder and its sub-folders.
Reader: `rewrite/src/WW.Content/Models/ModelReader.cs` (types `Model`, `ModelPart`, `ModelPalette`, `Attachment`).

Versions 9 and 10 are read.
The header has a magic number, the version, the offset of the part table, and a palette kind.

| Palette kind | Content |
|---|---|
| 0, 3 | 32 shade rows of 256 RGB565 values |
| 1 | 256 RGB888 values |
| 2 | the name of a shared palette under `models\refpal` |

After the palette:
- The frame count and an optional table that says which frames store vertices.
- An animation table of 256 entries: first frame, last frame, action frame. A last frame below the first plays backwards.
- Attachment points: per slot, translations and 3x3 rotations for each frame.
- The parts, found through the part table.

A part holds:
- Up to four levels of detail (one in version 9), each with corners (vertex, u, v) and polygons (first corner, corner count, texture).
- Polygon flags: mesh group in the low 5 bits, then translucent, masked and two-sided bits. Polygons are fans; a polygon with one corner is a sprite.
- Vertex animation: per frame, a start vertex of `s16` coordinates and `s8` steps for the next vertices of each path, plus root motion.
- Textures as width, height and palette indices.
- A list of extra texture records, kept as raw bytes.

The reader gives the game the meshes, textures, frame data, animation ranges, attachment poses and a height per frame.

## Textures, palettes, fonts and pointers

| Files | Reader | Content |
|---|---|---|
| `.p16` shade tables | `rewrite/src/WW.Content/Textures/ShadeTable.cs` | 32 rows of 256 RGB565 values (16384 bytes) |
| `DEEP6.PAL` | `rewrite/src/WW.Content/Textures/GamePalette.cs` | 768 bytes of RGB base colours, then a 32 x 256 byte lookup table (8960 bytes in all) |
| `.bmp` (8-bit) | `rewrite/src/WW.Content/Textures/IndexedBitmap.cs` | colour indices, top row first; the game colours them with a shade table |
| `.ant` animated textures | `rewrite/src/WW.Content/Textures/AnimatedTextureSet.cs` | frames of one size, plain or compressed |
| `.alf` glow pictures | `rewrite/src/WW.Content/Textures/GlowPicture.cs` | RGB565 colour and a 0..31 alpha per pixel |
| `skydrop.m2k` | `rewrite/src/WW.Content/Textures/SkyDrop.cs` | sky band of palette indices and a table of 2048 RGB565 colours |
| interface pictures | `rewrite/src/WW.Content/Screens/RgbPictureReader.cs`, `IndexedPictureReader.cs` | RGBA pictures with a see-through mask, and 8-bit masks |
| `.PTR` mouse pointers | `rewrite/src/WW.Content/Screens/PointerReader.cs` | picture name, hot spot, frames and frame times |
| `D6FNTnn.FNT` fonts | `rewrite/src/WW.Content/Text/TextReaders.cs`, `FontGlyphReader.cs` | glyph widths and glyph bitmaps (one plane or colour) |

Shade tables are built as `colour * (row + 1) / 32` per channel, then cut to RGB565.
The reader returns the stored values unchanged.
Gamma and pixel format are left to the host.

`TextReaders.cs` also reads the string table (`D6STRING.DAT`) and the numbered messages (`TEXTPAK.000`).
Dialogue scripts (`NPCDATA.PAK`, `GMDATA.PAK`) and the lexicon are read by `rewrite/src/WW.Content/Scripts/DialoguePak.cs` and `LexiconReader.cs`.
Each pak file starts with a directory of (offset, size) pairs.

Town pictures are AVI movies (`townavi` folder):
- `rewrite/src/WW.Content/Screens/AviIndex.cs` indexes a movie's frames.
- `TownPanoramaReader.cs` decodes the 16-bit panorama (64 frames).
- `TownMapReader.cs` decodes the mask movie that says which building a point of the panorama belongs to.

## Records and saves

### Databases

Every database is `(count + 1) * record size` bytes.
Record 0 is a header; its first `u32` is the count.
Record numbers are 1-based and are the ids that other files use.
Reader support: `rewrite/src/WW.Content/Records/FixedRecordFile.cs` and `RecordTable.cs`.

| File | Record size | Reader (in `rewrite/src/WW.Content/Records/`) |
|---|---|---|
| `D6ITEM.DAT` | 284 | `ItemDatabase.cs` |
| `D6MONS.DAT` | 340 | `MonsterDatabase.cs` |
| `D6PROP.DAT` | 56 | `PropDatabase.cs` |
| `D6TREAS.DAT` | 236 (10 entries of 20 per treasure) | `TreasureDatabase.cs` |
| `D6TRLIST.DAT` | 60 | `TreasureListDatabase.cs` |
| `D6NPC.DAT` | 36 | `NpcDatabase.cs` |
| `D6MONSND.DAT` | 184 | `MonsterSoundDatabase.cs` |
| `D6HELM.DAT` | 38, in a 24 x 16 grid after a header | `HelmDatabase.cs` |
| `MONSOUND.DAT` | text lines of id and quoted name | `SoundList.cs` |
| `emitters.dat` | 128 per type | `EmitterFile.cs` |

Each record keeps its full bytes.
Fields that are not decoded stay available as raw bytes.

### Per-level tables

One file per area, numbered `nn` (13 areas), read from `rewrite/src/WW.Content/Triggers/`.

| File | Record size | Reader |
|---|---|---|
| `D6TRIGnn` triggers | 184 | `TriggerTable.cs` |
| `D6BOUNnn` bound areas | 40 | `BoundAreaTable.cs` |
| `D6SPECnn` specials | 28 | `SpecialTable.cs` |
| `D6SWITnn` switches | 20 | `SwitchTable.cs` |
| `D6TRAPnn` traps | 36 | `TrapTable.cs` |
| `D6LINKnn` nav links | 8 | `NavLinkTable.cs` |

Some tables with no entries are only the 4-byte count.
Bound-area boxes are kept as stored; a few have a minimum above the maximum.

### Events

Folder: `rewrite/src/WW.Content/Events/`.
- `EVENTS.DCL` declares the event routines: a count, code offsets, 42-character names, parameter ranges, and an editor part.
- `EVENTS.COD` is the byte code. An instruction is a `u16` opcode (bit 15 is the queued flag), an `i16` operand count, the operands as `i16`, and a `u32` target.
- The reader (`EventProgram.cs`, `EventDeclarations.cs`) decodes the framing only. What each opcode does belongs to the rules code.

### Saves and working files

Folder: `rewrite/src/WW.Content/Saves/` (readers and writers).

| File | Reader | Content |
|---|---|---|
| `save/gameNN.sav` | `SaveGameReader.cs`, `SaveFile.cs` | format 320: header of 21 words, summary and picture, then the packed archive |
| `D6ARCHIV.DAT` and the archive inside a save | `GameArchive.cs` | a 692-byte header, then the working files of the adventure |
| `D6SEGnn.GAM` | `SegmentReader.cs` | objects, creatures and active NPCs of a level |
| `ROSTER.DAT` | `RosterFile.cs` | a header, then member records of 10232 bytes |
| `GMINFO.DAT` | `GuildFile.cs` | guild flags |
| `D6YARDnn.DAT` | `ShopStockFile.cs` | 256 stock entries of 8 bytes and a checksum |
| `JOURNAL.nnn` | `rewrite/src/WW.Content/Journal/JournalFiles.cs` | a member's journal records |
| `lm0b<level>.lm`, `.fog` | `rewrite/src/WW.Content/Maps/LevelMapFile.cs`, `AutomapFiles.cs` | map parts with block pictures, and run-length coded explored masks |

`SaveGameWriter.cs` writes saved games back.
The `Member*Bytes.cs` files split a member record into item, spell, experience and NPC byte groups.

## Tables read from the game's program file

Folder: `rewrite/src/WW.Content/ExeTables/`.
Entry point: `GameExeTables.cs`, which takes the bytes of the player's `deep6.exe`.
`ExeImage.cs` checks the file's SHA-256 and accepts the GOG build, or a copy of it edited only in its data segment (DGROUP: names, texts, tables),
checked by the SHA-256 of every other part.
Any other file raises an error that names the part that differs and the actual and the supported hash.
Addresses are turned into file offsets through the PE section table.

| Table | Reader | Content |
|---|---|---|
| spells | `SpellTable.cs` | 105 rows: name, id, school, level, slot, cast time, mana, targeting, animation |
| item, prop and monster model names | `ModelNameTables.cs` | name tables and model extensions (animated texture or glow) |
| collision hull sizes | `ClipHullSizes.cs` | three boxes in the BSP hull format |
| dungeon placement | `DungeonPlacementReader.cs` | where each level's BSP is placed in the world |
| other game tables | `CharacterExeTables.cs`, `ItemExeTables.cs`, `SoundExeTables.cs`, `EffectCacheTables.cs`, `HazardTablesReader.cs` and similar | rules data the game keeps in code |

Dungeon placement is not a table in the file.
The numbers are operands of instructions in the loader.
`X86Subset.cs` decodes the small instruction subset that function uses, follows its jumps, and collects the arguments of each placement call.
It stops with an error on any instruction it does not know.

## Sounds, speech and music

Folder: `rewrite/src/WW.Content/Sound/`.

| Files | Reader | What it gives |
|---|---|---|
| `.wav` sound effects and speech | `WaveFile.cs`, `SpeechFiles.cs` | PCM format, samples decoded to 16-bit, play time |
| `MUSIC/*.mp3` | `Mp3File.cs` | play time from the frame headers (MPEG-1 layer III) |

The readers give format and timing.
The host plays the audio.

## Bink movies

Files: `.bik` in the game folder, for example the introduction movie.
Folder: `rewrite/src/WW.Content/Movies/`.
Entry: `BinkFile.cs` reads the header, the sound tracks and the frame index, and gives each frame's sound packets and picture data.
The decoder is `BinkVideo.cs` (picture) and `BinkAudio.cs` (sound), with `BinkBits.cs`, `BinkTree.cs`, `BinkBundle.cs`, `BinkCoefficients.cs` and `BinkColour.cs`.

The decoder is the project's own code, written from public descriptions of Bink 1.
The format's constant tables are not in the repository.
`BinkTables.cs` reads them at run time from the Bink player library (`binkw32.dll`) in the player's game folder.

## Scene recordings (the project's own format)

Files: `.wwsc`.
Reader: `rewrite/src/WW.Content/Scenes/SceneFileReader.cs` (type `SceneFile`).
This is not a game format.
It is a recording of what the world looked like frame by frame, used to test the renderer.
A recording holds names, positions and numbers, never game files.

The file starts with the text `WWSC` and a `u32` version (2).
Then come chunks, each a tag byte and a payload:

| Tag | Chunk | Payload |
|---|---|---|
| 1 | model name | `u32` id, `u16` length, name text |
| 3 | world table | area number, count, then per BSP model: name, origin, box, loaded flag |
| 2 | frame | frame number, time, area, level, sky, fade colour and percent, world clock, camera position and matrices, zoom, object count, then 82 bytes per object |

An object has an id, a model id, position, a 3x3 matrix, a frame, tag and flag bytes, light levels, a leaf and BSP index, and a parent id with an attach point for attached objects.
A world table holds until the next one.
