# Localisation (language packs)

This is the reference for language packs: what a pack can translate, how each text is named, what a pack looks like, and
the commands that help you make one. To get started, read [TRANSLATING.md](TRANSLATING.md). The language packs follow the
model of the Darklands Restoration Project (same author): its packs' `pack.json`, its Fluent files and its key names fit here.

## The principle: the game plays the same

A language pack changes the words only. Each text is swapped for your translation where it is drawn, and nowhere else.
The game's rules, its timing, the keywords the people you talk to understand, the saves, the recordings and the replays
all keep the game's own English bytes. A save made with a pack loads without it. A replay plays the same in any language.
Without a pack nothing changes.

Deep7 ships no translation of the game's texts. The English comes from your own game files. A pack holds only the
translator's words.

## What a pack translates

* **The game's texts**, read from your game files: the string table (menus, requests, the fight's lines, spell names),
  the numbered messages (the narration), the members' own lines, the people's and the guildmasters' scripts and their
  keywords, and the names of items, monsters, people, guildmasters and props.
* **Our tooltips' names** (the names shown when the pointer rests on a button).
* **Our own words**: the main and in-game menus, the settings menu (its rows, values, buttons and lines), the keys page
  and every key's name, the page of ours in the options book and the key names in its key list, the launcher, the notices of a game loaded (a save's record
  that cannot be read, a mod missing), why a game folder's `deep6.exe` is refused, the question about glitch marks
  not yet reported, the two lines of a pouch that holds items, the Warlock's class text the Fixed rules give, and the item
  box's note of what a protection gives worn (see "Our own texts").
* **The movies**: subtitles over the intro and the endings, and movies of its own in their place (see "Subtitles and videos").
* **Typed keywords.** When you type a word in a talk, you type it in the pack's language. The game is given the
  keyword's English (see "Typing a keyword").
* **Lines the game joins from parts**: a member's race, sex and alignment, height, weight and age, creation's help for a
  race or a sex, the item box's lines, a save's slot, a trap's difficulty, the fight's lines and others. Each is a key of ours whose arguments are the parts, so you write the whole line in your
  word order (see "Lines the game joins").
* **The journal's entries.** Each paragraph is translated whole and then broken into the page's lines in your words;
  the pages follow your text (see "The journal").
* **Words painted into the game's pictures**, when the pack brings its own picture of that name: the options book's title,
  tabs and buttons, and any other picture of the game (see "Translated pictures").

Not translated by a pack:

* The lines of the tools for testing (the glitch mark, the inspect box, the problem report) and the hidden rows for
  testing. They stay English, as the log does. The question at the end about glitch marks not yet reported is translated.
* Words painted into the game's pictures that the pack brings no picture for. They stay as your game folder has them:
  the title and credits pictures, the options book's pages and tabs and its key dialog, the load and save screens'
  titles, the sheet's tabs and the spell schools' wheel, the Yes, No and OK buttons, and the signs in the town pictures
  and on the models. In the options book these are the title, the tabs *graphics*, *sound*, *game* and *keyboard*, the
  labels of the original's pages and the *defaults* button (the pictures `config/cfg_gfx.bmp`, `cfg_snd.bmp`,
  `cfg_game.bmp`, `cfg_key.bmp`, `dflt_up.bmp` and `dflt_dn.bmp`; the tab of our own page is text and is translated).
  A pack may carry any of them redrawn (see "Translated pictures").
* What players write: the members' names, and the words typed in a talk, a map marker or a save's description. They
  are shown as typed, even when one matches a text the pack translates (see "The player's own words").

**How a drawn text is found.** A text is recognised where it is drawn by its English: a key's whole text, or one part
of a message (as the message window shows it), in capitals or in lower case where a screen draws it so (a shop's
names), with its arguments, a speaker's name before a line or drawn alone ("Kerielle:"), a word a member says with
the "..." the game adds after it, a line the game joins by its parts, each line of a text a line break parts (the item box's
notice of what an item taught), and a name the game draws in its own case (a trait's in title case).

## How a text is named

Each text has a key that says where the game keeps it. In a `.ftl` file the key is written as a Fluent id: lower case,
with `-` in place of `:`, `/` and `.`. For example, `str:3404` is written `str-3404` and `item:12.name` is written
`item-12-name`.

| Key | Fluent id | The text |
|---|---|---|
| `str:N` | `str-N` | entry N of the string table (`D6STRING.DAT`) |
| `msg:N` | `msg-N` | numbered message N (`TEXTPAK.000`) |
| `talk:F/N` | `talk-F-N` | line N of the members' talk file F (`pctalk`) |
| `lex:N`, `gmlex:N` | `lex-N`, `gmlex-N` | keyword N of the people's lexicon, of the guildmasters' |
| `npc:S/N`, `kw:S/N` | `npc-S-N`, `kw-S-N` | line N, keyword N of the people's script S (`NPCDATA.PAK`) |
| `gm:S/N` | `gm-S-N` | line N of the guildmasters' script S (`GMDATA.PAK`) |
| `item:N.name`, `item:N.unid` | `item-N-name`, `item-N-unid` | item N's name, and its name before it is identified |
| `mon:N.name` | `mon-N-name` | monster N's name |
| `npcname:N`, `gmname:J` | `npcname-N`, `gmname-J` | a person's name, a guildmaster's |
| `prop:N.name` | `prop-N-name` | prop N's name |
| `ww:tooltip/SCREEN/KEY` | `ww-tooltip-screen-key` | our tooltip's name on a screen (`all`: every screen) |
| `ww:SECTION.KEY` | `ww-section-key` | our own word (see "Our own texts"), e.g. `ww:menus.main.continue` |
| `ww:join.NAME` | `ww-join-name` | a line the game joins from parts (see "Lines the game joins"), e.g. `ww:join.raceSexAlignment` |

The same English can appear under several keys. Each key is translated separately, so a word can be translated
differently in different places.

## How a pack looks

A pack is a folder, or a zip of one, in `packs/languages/` beside the program:

```
packs/languages/de/pack.json
packs/languages/de/text/de/strings.ftl
packs/languages/de/text/de/messages.ftl
packs/languages/de/text/de/npc/005.ftl
...
packs/languages/de/hd-fonts.json     (optional: the pack's own fonts)
packs/languages/de/fonts/...         (optional: their font files)
packs/languages/de/textures/...      (optional: its translated pictures)
packs/languages/de/subtitles/...     (optional: subtitles over the movies)
packs/languages/de/movies/...        (optional: its own movies)
```

`pack.json` is the Darklands Restoration's manifest:

```json
{ "language": "de", "name": "Deutsch", "author": "Your name", "base": "1.1" }
```

* `language` is the language's code. The texts are read from `text/<language>/`.
* `name` is shown to players.
* `author` is you.
* `base` is the version of Deep7 the pack was made for.

The id is the folder's name. The Workshop's `workshop` field is accepted. The fuller manifest of mods (`format`, `id`,
`version`, `game`, `capabilities`) is accepted as well (SETTINGS.md, "Packs").

Each `.ftl` file holds messages in [Fluent](https://projectfluent.org/):

```
# str:1100 · box 110 px (English 63 px, caption)
str-1100 = Kriegergilde
# str:NNNN · box ?; $arg0: a text (%s), $arg1: a number (%d)
str-NNNN = { $arg0 } trifft für { $arg1 } Schaden!
```

* **Arguments.** The game's `%s`, `%d` and the like become `{ $arg0 }`, `{ $arg1 }` … in order. A member's name put
  into a talk line (`$` in the English) is an argument as well. Keep every argument; you can move it anywhere in the
  sentence.
* **Breaks.** A message's line break is `<br>` and the end of a page is `<page>`. Keep as many of each as the English
  has.
* **Marks.** `~` around a word marks a keyword a member learns, and `~` splits a request's lines. Keep as many as the
  English has.
* **Special characters.** A brace or an angle bracket of the English is written `{"{"}`. Leading and trailing spaces are
  written `{" "}`.

You can split a pack into files as you like: every `.ftl` file under `text/<language>/` is read, in path order. The
template's layout (below) is a good start.

## Lines the game joins

Some lines are joined by the game from several texts, each a key of its own: "Human Male - Neutral" is a race, a sex
and an alignment. Each such line is a key of ours, `ww:join.NAME`, in the template's `joins.ftl`. Its English is the
line as the game joins it, and its arguments are the parts, each already in your words (from its own key):

```
# ww:join.raceSexAlignment · $arg0: the race (str:1300 ...); $arg1: the sex (str:1500, str:1501); $arg2: the alignment (str:1600 ...)
ww-join-racesexalignment = { $arg2 } { $arg1 }, { $arg0 }
```

You may reorder the parts, add words around them or leave one out (an article your language has none of). A line you do
not translate is drawn in the English order with its parts in your words.

| Key | English | Its parts |
|---|---|---|
| `ww:join.raceSexAlignment` | `{0} {1} - {2}` | the race, the sex, the alignment (the sheet) |
| `ww:join.raceSex` | `{0} {1}` | the race, the sex (the sheet, before an alignment is chosen) |
| `ww:join.raceHelp` | `{0}~{1}~{2}` | creation's help for a race under the pointer, a line each: the race, its first line of adjustments (`str:2600`, `str:2602` ...), its second (`str:2601`, `str:2603` ...; empty for the human) |
| `ww:join.sexHelp` | `{0}~{1}` | creation's help for a sex under the pointer: the sex, its adjustments (`str:2500`, `str:2501`) |
| `ww:join.sizeAge` | `{0}{1}` | the height and weight (`str:2739`, ending in a space), the age (`str:2740`) |
| `ww:join.trapDifficulty` | `* {0} *` | how hard a trap looks (`str:5109` to `str:5113`) |
| `ww:join.fight.atCreature` | `{0} {1}{2} {3}` | the attacker, what its natural weapon does (an item's name up to its `$`), the article (`str:3950` "a", `str:3951` "an"), the creature attacked |
| `ww:join.fight.atMember` | `{0} {1}{2}` | the attacker, what its natural weapon does, the member attacked |
| `ww:join.fight.weapon` | `{0} {1} {2}` | the attacker, the weapon's verb (`str:3100` ...), the weapon's name |
| `ww:join.fight.parry` | `{0} {1}` | who parried, the parry word (`str:3200` ...) |
| `ww:join.fight.shield` | `{0} {1}` | who blocked, the shield word (`str:3300` ...) |
| `ww:join.fight.castFailed` | `{0}{1}` | the cast line (`str:3438` ...), the failure (`str:3566`, `str:3451`) |
| `ww:join.item.weaponKind` | `{0} {1}` | the item box's kind line: the weapon's kind (`str:9500` ...), the word Weapon (`str:9401`) |
| `ww:join.item.ammoKind` | `{0} {1}` | the ammunition's kind (`str:9550` ...), the word Ammo (`str:9402`) |
| `ww:join.item.armourKind` | `{0} {1}` | the armour's kind (`str:9600` ...), the word Armor (`str:9403`) |
| `ww:join.item.specials` | `{0} {1}` | the word Special (`str:2797`), the special attacks (`str:9900` ...), a space between |
| `ww:join.item.protection` | `{0} {1}:{2}%` | the word Protect (`str:2798`), the kind of harm (`str:9950` ...), the percent |
| `ww:join.item.protectionWorn` | `{0} {1}:{2}% {3}` | the same, and what it gives worn (`ww:item.wornShare`, ours) |
| `ww:join.item.pieces` | `{0}` | the bonuses (`str:2710`, `str:2800` to `str:2804`) and the tags (`str:2700`, `str:2701`), a space between |
| `ww:join.item.taughtName` | `*{0}*` | the notice's first line after an item taught something: the ability's, skill's, trait's or spell's name |
| `ww:join.item.taughtSpell` | `{0} {1}` | its second line for a spell: the school's line (`str:2719`), what came of it (`str:2791`, `str:2792`) |
| `ww:join.saveSlot` | `{0}~{1}` | a save's slot: its description (as typed), its date (`str:5074` to `str:5077`, the month's name in it) |
| `ww:join.item.quantity` | `{0} - {1}` | the item's name and tags, the quantity (`str:2705`) |
| `ww:join.item.tag` | `{0} {1}` | the item's name, its tag (`str:2700` restricted, `str:2701` cursed) |
| `ww:join.guild.shortfall` | `{0}+{1}` | an ability's short name (`str:1200` ...), how much it lacks |
| `ww:join.guild.improve` | `{0}{1}` | the line with the member's name (`str:8584`, ending in a space), the shortfalls (each a `guild.shortfall`, a space between) |

For the natural weapons, translate the item's name with its `$` where the target goes (`item-71-name = жалит $`): the
words before the `$` are the line's part.

**The journal.** The journal's entries come from the people's and the guildmasters' texts. With a pack, each paragraph
is translated whole and broken into the page's lines in your words, as the message window breaks a translated message.
The pages are then laid out from your lines by the journal's own rule: the same rows and width, and a paragraph that
does not fit at the bottom of a page starts the next page again. So the pages follow your text: a longer translation
gets more pages, and nothing is cut. A paragraph longer than a whole page goes on to the next page. The page arrows
and the page number follow your pages. Without a pack, the pages are the original's.

## The player's own words

What a player writes is never translated: the members' names, a map marker, a save's description, the line typed in a
request or in a talk, and a word typed in a talk that the game says back. These are shown as typed, even when one
matches a text the pack translates, in any case: a member named "Pixie" stays "Pixie", while the race Pixie is
translated. A member's name stays as typed inside other lines too (a fight's line, a speaker's name, a line with the
name put in).

## Typing a keyword

In a talk you can type a word as well as click one. With a pack, you type in the pack's language, and the system's input
method works too (any alphabet). When you press Enter, the pack's word finds its keyword whatever its case
and accents, and the game is given the keyword's English. A keyword may list more words the player may type:

```
kw-5-3 = Schwert
    .typed = Klinge, Säbel
```

A word the pack does not know is given as typed, so an English keyword still works.

## Lettering: when a pack's letters force HD text

The game's own fonts have only the English letters. If a pack uses any other letter, its text is drawn in HD (the
setting `display.text`), whatever that setting says. The log says so and names the letters. A pack with pixel fonts
of its own (next section) keeps the original lettering: only a line that holds a letter they lack is drawn in HD.
**Greek and Cyrillic are always drawn in HD:** the game's pixel letters for them read badly, so no pixel fonts are made
for them.

The shipped HD face (EB Garamond) has the Latin, Greek and Cyrillic letters.

## Fonts in the game's own look

The game's fonts hold the English letters only. A pack can bring the letters its language needs in the look of the
game's own fonts: accented Latin (Latin-1 and Latin Extended-A), built for each of the 14 fonts the game draws its text
in. Greek and Cyrillic are not built: they are drawn in HD. The game then draws them as it draws its own letters (with the same colours, shading and outline), and
the text stays in the original lettering. A letter the built fonts still lack is drawn in HD text, and only for the line that
holds it.

The fonts are built on your machine from your own game files, so no game data ships with a pack built this way (the
built letters are new drawings, but they are made from the game's fonts). **A pack you share may include its built `pixel-fonts/`
folder** (the project's decision): players then need not build them, and the pack check says nothing about it. The letters carry
pieces of the game's own letter shapes, so share such a pack only with players who own the game, as for any pack. A pack without
the folder works too: each player builds it (below). Two ways:

* In the Deep7 Workshop: **… › Font pack…** on an open pack (*Build*, then *Open the charts*), or *Build a matching font*
  when making a new pack whose letters the game's fonts lack.
* In a terminal: `WizardsAndWarriorsEnhanced --make-font-pack packs\languages\fr` builds the accented Latin letters;
  `--game DIR` names the game folder. A Greek or Cyrillic pack (`el`, `ru`, `uk`, `be`, `bg`, `sr`, `mk`, `kk`, `ky`,
  `tg`, `mn`) is refused with a sentence: its letters are drawn in HD. `--scripts latin` builds the Latin letters
  whatever the pack's language (`--scripts` naming `greek` or `cyrillic` gets the same sentence).

How the letters are made: an accented letter is the font's own letter with a mark drawn to the font's stroke weight above
or below it (the letter gives up a row when the mark does not fit). Romanian ș ț Ș Ț take a comma below (not the
cedilla's hook), ĸ is the k without its ascender, ŉ an n after an apostrophe and ſ a long s from a small design; every
face gets them. ß, æ, ø, ł and the like are made from the font's letters or drawn from small designs, scaled to the
font's capital and small-letter heights, widths and stroke weight, and painted with the font's own colours row by row,
with its outline when it has one. A font of capitals only (the title font) draws small letters as capitals, and a font
of small capitals draws them small.

With *Interface text* `"original"` the pixel letters are enlarged as the pictures are (*Interface scaling*,
SETTINGS.md): at a whole number (2x, 3x) every pixel stays sharp; at a fraction (1.5x in a 1280 x 720 window) the
default `"sharp"` scaling makes some pixels one window pixel wider than others and blends the step between two pixels
over one window pixel, so thin accents look uneven and soft. `"integer"` scaling keeps them crisp (with wider borders),
and `"hdOriginal"` text smooths them evenly.

**The files.** The capability is `pixel-fonts`; its place is the folder `pixel-fonts/` (a `pack.json` without a
capabilities list gets it from the folder). For each game font there is a JSON file named after it (`D6FNT57.json`) and a
grey picture beside it:

```json
{ "format": 1, "font": "D6FNT57.FNT", "height": 13, "image": "D6FNT57.png",
  "glyphs": { "Ж": [0, 0, 11], "ж": [11, 0, 9] } }
```

Each glyph is the cell `[x, y, width]` of the picture, as tall as the font. A pixel's grey level is the byte the game's
font holds there (a palette index of a colour font, or 1 for ink and 255 for the outline in a one-colour font), and a
transparent pixel is empty. Only letters past the game's own 128 are read: the game's own glyphs always come from your
game files. `format` is the file's version: a version of the program refuses a format it does not know, with a sentence,
and draws those letters in HD. A pack whose `pixel-fonts/` holds Greek or Cyrillic letters (built before they moved to
HD) has none of its pixel fonts read: it is drawn wholly in HD, as the same pack without them, and the check says so in
one line. `pixel-fonts/charts/` holds a chart
of each font (the letters four times their size) for looking at them; the game does not read it.

**The check.** `--check-pack` and the Workshop's check read the pixel fonts as the game does (a pack that carries its built
`pixel-fonts/` gets no warning for it). They warn about a file that
cannot be read, a format this version does not know, letters of the game's own 128, Greek or Cyrillic letters and a
stray picture. A font made for a
font of another height (another version of the game's files) is an error, and its letters are drawn in HD: build the
fonts again. A letter counts as drawable when a pixel font or an HD face has it, and a text's width is measured in the
pixel fonts when its font draws all its letters.

**Greek and Cyrillic** are always drawn in HD, in the shipped HD face (or a face of the pack's own): `--make-font-pack`
and the Workshop refuse them with a sentence. **Chinese, Japanese and Korean** cannot be drawn in the game's pixel fonts
either: they are refused the same way, and their letters are drawn in HD with a face of the pack's own that has them
(below). A pixel font for them is planned for a later version.

## A pack's own fonts

A pack can bring its own HD fonts: `hd-fonts.json` at its top, with the shape of the shipped set (roles `display`,
`label`, `body` and `bodyStrong`, each with a face, a size and a room, and which game font takes which role). Its font
files go in `fonts/`; a face it does not have there is the shipped face of that name. A role may name a `fallback` face. The fallback
draws a line whose letters the role's face lacks; a title face without Cyrillic is an example. A role without a fallback
uses the shipped face of the same role. A set that cannot be read is reported, and the shipped set draws.

## Translated pictures

A pack may hold pictures in place of the game's, for the words painted into them: `textures/NAME.png`, the format of
the mods' pictures (SETTINGS.md, "Packs"). `NAME` is the game file's path without its ending, in lower or upper case:
`textures/config/cfg_gfx.png` replaces `config/cfg_gfx.bmp` (the options book's graphics page, with its title and
tabs), `textures/config/dflt_up.png` the *defaults* button.

* A PNG of any size. The game keeps its own picture's size for what counts in it (where it is drawn, where a click
  falls) and draws the PNG there; a larger one is drawn in its detail.
* Its alpha is its own: a see-through pixel shows what lies behind. The game makes some pictures see-through where they
  are pure green (`#00FF00`: the options book's slider knob, the shops' and guilds' buttons, the pointers; the
  lexicon's skull where it is black); a redrawn one needs those pixels see-through in its PNG (the converter does this).
* It is drawn only while the pack is the chosen language. It changes nothing else: no rule reads it and no save
  records it.
* When a mod brings a picture of the same name, the pack's is drawn: its picture carries the words of the language
  the player chose.
* The pack check (`--check-pack`, `--check-language-pack`) reads each picture whole, as it reads a mod's. A file that is
  not a PNG it reads refuses the pack. With your game folder known, a name the game has no picture of is a warning
  ("nothing shows it"). The Workshop's list shows how many pictures a pack has, with their names in the tip.
* The converter of keyboard-coded translations (TRANSLATING.md) puts the translation's own changed pictures into the
  pack.
* The pictures with words that the program shows, by version (`src/WW.Host.Common/Languages/WordedPictures.cs`): the
  options book's four pages (`config/cfg_game`, `cfg_gfx`, `cfg_snd`, `cfg_key`), its *defaults* button
  (`config/dflt_up`, `dflt_dn`) and its key box (`config/keydlg`), the save book's titles (`savegfx/r_screen`,
  `s_screen`), the request boxes' Yes, No and OK (`yesup`, `yesdp`, `noup`, `nodp`, `okup`, `okdp`); since 1.2.0 the
  multiplayer screens' "Multiplayer" lettering (`mpc`) and the game room's "Not Ready" (`notready`). The Deep7 Workshop
  lists them (**Pictures**), marks the ones newer than the pack, and writes the game's own one into the pack to paint
  over.

The pictures are the game's pictures redrawn: share a pack holding them only with players who own the game.

## Subtitles and videos

A language pack can put subtitles over the game's movies, and carry movies of its own in place of the game's.

**Subtitles.** One SubRip file (`.srt`, UTF-8) per movie, in `subtitles/`:

| File | Movie |
|---|---|
| `subtitles/intro.srt` | the intro (at the first start, and the front menu's PLAY INTRO) |
| `subtitles/ending1.srt` | the first ending's movie |
| `subtitles/ending2.srt` | the second ending's movie (the same pictures, another narration) |
| `subtitles/ending3.srt` | the third ending's movie (silent in the game; optional) |

A file is blocks of a number, a times line, one to three lines of text and a blank line:

```
1
00:00:04,200 --> 00:00:07,500
A lantern burns in the dark hall,
and the night is long.

2
00:00:08,000 --> 00:00:10,250
Every gate of the town is shut.
```

* Times are hours, minutes, seconds and milliseconds from the movie's start (a `.` for the comma is read too). They
  count the movie's own frames, not the clock: a slow machine never shows a line before its picture. A cue shows from
  its start to its end; two cues at once are drawn one above the other, the later one on top.
* The numbers are not read: the cues are taken in the order of their start times. A byte order mark and Windows line
  ends are fine. Tags (`<i>`, `{\an8}`) are left out (a warning): the lines are drawn in one style.
* The lines are drawn in HD text (the pack's own `hd-fonts.json`, else the shipped set's `body` face), white with a dark
  outline and shadow, centred over a band of half black at the foot of the picture. A line too wide for the picture is
  broken at a space; more than three lines cover the picture (a warning).
* Subtitle Edit, Aegisub and VLC read and write this format: time the lines there while the movie plays, and save as
  SubRip.
* **The timing template.** `--subtitle-template intro|ending1|ending2 FILE [--game DIR]` writes a file of cues with
  their times and no text, from the player's own movie: one cue per spoken phrase. The sound track is read in windows of
  50 ms, and a window is loud when it is within 22 dB of the track's loud level. Loud runs less than 200 ms apart are
  joined; runs of 250 ms or less are dropped. Phrases up to 700 ms apart are joined into one cue of at most 6 s, and a
  phrase longer than 7 s is split into equal parts. Each cue is held 200 ms after its sound, at least a second, and never
  into the next cue. The Workshop's **Subtitles** writes the same file, edits each cue's words as plain lines, and plays
  the movie in the game from a cue (`--play-movie NAME --from TIME`). A cue left empty shows nothing, and the check
  warns about it. No English narration is written: the template has times only.
* Subtitles show when the chosen pack has them; the setting *Movie subtitles* (`packs.subtitles`, SETTINGS.md) turns
  them off.

We ship no English subtitles: the narration is the game's own text. A player may make an English pack of subtitles only
(`"language": "en"`, nothing but `subtitles/`); it changes nothing but the movies. Like a translation of the speech, share it
only with players who own the game.

**Videos.** A pack's `movies/intro.bik` and `movies/book.bik` (the game's file names) play in place of the game's while
the pack is the chosen language. The three endings share `book.bik` and choose its sound track by number: track 0 for
the first ending, track 1 for the second; the third asks for track 2, which the game's file does not have, so it is
silent. A pack's `book.bik` without a track an ending asks for plays that ending silent.

* Only Bink 1 movies of revision `i`, the kind of the game's own (any picture size; sound in Bink's usual kind, any
  rate, mono or stereo) are read. Another revision, or Bink 2, is refused with its name: save the movie again as
  Bink 1 revision `i` with RAD's tools. The movies are decoded with the tables of your game's own `binkw32.dll`, so a
  pack's movie plays only where the game is installed, as the game's do.
* A movie the program cannot open (another kind, cut short) is not played: the game's plays, and the log says why. A
  frame damaged inside it ends the movie there, as with the game's own.
* A movie in a zip pack is read into memory while it plays (about 100 MB for an intro); in a folder pack it is read as it
  plays. Store `.bik` files in a zip without compression: they do not shrink.
* A pack with a dubbed intro is about 100 MB. Offer two downloads (the text pack, and the videos as a second zip that
  unzips into the same folder), or one with and one without the videos.
* A movie made from the game's pictures with new sound is the game's work redrawn: share it only with players who own
  the game.

Only language packs carry subtitles and movies, not mods (for now). Their capabilities are `subtitles` (place `subtitles/`) and
`movies` (place `movies/`); a `pack.json` without `capabilities` gets them from its files.

**The check.** `--check-pack` and `--check-language-pack` read the subtitles and the movies:

* a subtitle file with a times line that cannot be read, or a cue that ends before it starts, refuses the pack (the file
  and line are named); a file of a movie the game does not have (`subtitles/credits.srt`) is a warning: nothing plays it;
* a movie of another name than `intro.bik` or `book.bik` is a warning; one the reader refuses (another revision, Bink 2,
  cut short) refuses the pack;
* with your game folder known, every frame of each movie is decoded (some seconds for an intro), and a damaged frame
  refuses the pack; without it, only the head is read, and a warning says so;
* a `book.bik` without track 0 or 1 is a warning ("ending 2 will be silent"); each movie's size, frame rate and length
  are printed.

**Seeing it.** `--play-movie intro|ending1|ending2|ending3 [--from TIME] [--language-pack ID-OR-FOLDER]` plays one
movie with the chosen pack, its subtitles and its sound in a window from TIME (seconds, or `M:SS.fff`), and ends.
`--shot-at TIME FILE` (repeatable) instead writes the picture at that time, subtitle included, to a PNG file, without a
window.

## Our own texts

Deep7's own words are keys of their own, `ww:` and the key of `translation.json` (SETTINGS.md, "Translating the
interface"): `ww:settings.row.windowSize.name` is written `ww-settings-row-windowsize-name`. Their English is in the
repository as `src/WW.Host.Common/Languages/ww.ftl`, and the template writes it as `ww.ftl`. These words are ours, so
`ww.ftl` and its translations can be shared freely.

* The sections: `menus`, `settings`, `keys`, `book`, `launcher`, `notice`, `pouch` and `rules`. `notice` holds the notices of a game
  loaded, why a `deep6.exe` is refused and the glitch-marks question. `pouch` holds the two lines of a pouch that holds
  items (Fixed rules): a trader's refusal (`ww:pouch.notEmpty`) and the info bar's count (`ww:pouch.holds`, the pouch's
  line and the number). `rules` holds the texts the Fixed rules give in place of the game's: the Warlock's class text
  (`ww:rules.warlockClassText`). `item` holds the item box's note of ours after a protection, what it gives worn
  (`ww:item.wornShare`, "(worn 3%)"). A notice's parts are keys of their own and are
  translated too: why a save's record could not be read (`ww:notice.record.check`), and the part of `deep6.exe` that
  differs (`ww:notice.exe.part.code`).
* A key's name is `ww:keys.key.` and the key's name in lower case, a space written `-`:
  `ww:keys.key.left-shift`, `ww:keys.key.f1`, `ww:keys.key.keypad-plus`. A sign is written as its word:
  `ww:keys.key.semicolon` (`;`), `ww:keys.key.left-bracket` (`[`). `Ctrl` and `Alt` are `ww:keys.modifier.ctrl` and
  `ww:keys.modifier.alt`. A key the pack leaves out keeps its name.
* The options book's key list names keys in the original's style (`NUMPAD8`, `LSHIFT`): those names are
  `ww:book.key.` and the same id, `ww:book.key.keypad-8` (English `NUMPAD8`), `ww:book.key.left-shift` (`LSHIFT`),
  `ww:book.key.f1` (`F1`). A key the pack leaves out keeps the original's name.
* `{ $arg0 }`, `{ $arg1 }` ... are the values put in (a name, a number), as `{0}`, `{1}` ... in `translation.json`.
* `mp` (since 1.2.0) holds the multiplayer screens' words of ours: the wizard's buttons and help lines (`ww:mp.wizard.*`),
  the game room's labels and chat line (`ww:mp.room.*`), why a host refused a player (`ww:mp.refused.*`, the line under
  the game's own "Network Error"), the notices (`ww:mp.notice.*`) and the drop lines in the world's message window
  (`ww:mp.world.*`). The rest of those screens are the game's own strings (`str:5021` to `str:6112`), shown for the first
  time in 1.2.0. The template's comment of every text added since 1.2.0 says where it shows, how much room it has and
  what each argument is: `# ww:mp.room.chat · the game room's chat box ...`.

**What is new since a pack was made.** `src/WW.Host.Common/Languages/text-history.txt` lists the texts each version
added (our own words whole; the game's strings where a version first shows one). A pack's `pack.json` `"base"` names
the version it was made for (none: 1.1). The Deep7 Workshop counts the texts added since then on its start page and lists
them in a first section and the filter **New**. Once every one has words, the next save sets `"base"` to the current
version. A text of ours that no version lists fails the build (`TextHistoryTests`).

**`translation.json` and a language pack.** `translation.json` (1.0) still works. With both, the pack wins: a key both
give shows the pack's words, a key only `translation.json` gives shows its words, and a key neither gives stays English.
This is how the tooltips already combine. The pack is the shared, checked translation. Its words are Unicode and drawn
in HD text, while a `translation.json` may be written in a modded game font's codes, which would draw wrongly next to
the pack's.

**The language row.** The settings' Display page and the launcher's have a *Language* row, after *Interface text*. It
offers English and each language pack installed in `packs/languages`, by its name, and writes `packs.language`. The
change shows at the next start. A pack the settings name that is not installed shows as "ID (not installed)".

**What still showed English.** A run with a language pack writes, beside its log, `logs/ww-DATE-TIME.untranslated.txt`
when something still showed English:

* the texts drawn that no key reached (a pack cannot translate these: please report them). Our own words joined in one
  line (key names in a list, a chord, a row's restart mark " *") count as reached;
* the keys the pack does not translate, with how often each was drawn, the key and its Fluent id.

A run in English writes no such file.

## Choosing the language

In `settings.json`, `packs.language` is the language pack's id (empty: English). On the command line,
`--language-pack ID-OR-FOLDER` wins for that run, and a folder or zip anywhere can be named. This plays a pack you are
still writing. The log lists the pack used and its counts.

## The translator's template and the pack check

* `WizardsAndWarriorsEnhanced --translator-template FOLDER [--game DIR]` writes the game's English, from your game folder,
  as a pack to start from:
  * `strings.ftl`, `messages.ftl`, `talk.ftl`, `lexicon.ftl` and `names.ftl`;
  * one file per person's script (`npc/NNN.ftl`) and per guildmaster's (`guild/NN.ftl`);
  * `tooltips.ftl`;
  * `ww.ftl`, our own words (see "Our own texts");
  * `joins.ftl`, the lines the game joins (see "Lines the game joins"), each part described in its comment.

  Each message comes under a comment with its key, its box and its arguments:

  ```
  # str:NNNN · box 220 px (English 181 px, font10); $arg0: a text (%s), $arg1: a number (%d)
  ```

  The box is the room the screen gives the text. It is measured on our screens; `box ?` means no screen of ours measured
  it. A translation wider than its box is drawn narrowed across to fit it, whole and at its own height, in every lettering
  (the game's fonts, the pack's pixel fonts, HD); the further it is narrowed, the harder it reads. These are your game's
  texts: keep them to yourself, and share only your translation.

  The options book's page of ours (`ww:book.row.*`, `ww:book.value.*` and the `ww:settings.value.*` words it shows) is laid out
  for the pack's words: each value box as wide as the widest of its row's choices, each label given the room it needs,
  the columns moved within the page. Only what the page still cannot hold is narrowed, the longest labels first. The
  original's pages (graphics, game, keyboard) keep their places, but each drop list grows for the pack's words up to
  what comes next on its row. For these texts the template's box is the most the page can give, so a warning about
  them means the text really is narrowed.
* `--pseudo-language-pack FOLDER` writes the pseudo-language's pack (`qps`). Every text is accented, made about a third
  longer and put between guillemets (`«` ... `»`; not brackets, since `]` ends a page in the game's messages). Play it to
  find a text no key reaches (it stays plain English) and a box that is too narrow.
* `--check-language-pack FOLDER-OR-ZIP [--game DIR]` checks a pack as the program reads it (`--check-pack`, its
  pictures included: see "Translated pictures") and then checks its texts against your game's English.

  Errors:
  * a Fluent syntax error;
  * a message of no known key;
  * an argument lost or unknown;
  * a letter no HD face has.

  Warnings:
  * a different count of `<br>`, `<page>` or `~`;
  * a text wider than its box (it is narrowed to fit: worth a shorter word);
  * a typed word that two keywords share.

  The exit code is 0 when the check finds nothing, 1 when there are warnings and 2 when there are errors.
  `--check-pack` on a language pack checks its texts too when the game folder is known.

## Not yet

* Other Bink revisions than `i` for a pack's movies (added when a translator's file needs one).
* **Pixel fonts for Chinese, Japanese and Korean.** The font builder makes accented Latin only ("Fonts in the game's
  own look"); other alphabets are drawn in HD (Greek and Cyrillic always: by choice, as their pixel letters read badly).
