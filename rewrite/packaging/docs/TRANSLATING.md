# Translating Wizards & Warriors

This guide is for translators, not programmers. It takes you from nothing to a translation you can play and share. Every
detail is in [LOCALISATION.md](LOCALISATION.md).

## What you need

* **Wizards & Warriors itself**, the English version. Your translation is built on your own copy of the game: the
  English comes from it, and nothing of the game comes with Deep7.
* **Deep7.** It plays your translation.
* **The Deep7 Workshop** (below), or **a text editor** that saves UTF-8, such as Notepad, Notepad++ or VS Code.

The Deep7 Workshop is the translators' editor: it shows the English beside your words, draws each text as the game draws
it, checks the pack and plays it in the game. You can also write a pack by hand in plain text files (steps 1 to 6 below);
both make the same pack, and you can switch between them at any time.

## The Deep7 Workshop

The Workshop's page, with pictures of what it does, is WORKSHOP.md, in the [docs folder of the project's page](https://github.com/Arkana-Mechanika-Studios/wizards-and-warriors-enhanced/tree/main/docs).

The Workshop is a download of its own, beside the game's: `Deep7-Workshop-<version>-win-x64.zip`
(or `-linux-x64.tar.gz`). Unzip it into Deep7's folder, so that the `Workshop` folder lies beside
`WizardsAndWarriorsEnhanced.exe`, and start `Workshop\WizardsAndWarriorsWorkshop`. It needs Deep7 or Wizards & Warriors Enhanced 1.1 or later.

**The start page** lists your packs (those in `packs\languages\` and those you opened lately) and the sample shelf.
Each pack is a row: its language, its name and folder, how many of the game's texts it translates ("N of M"), and when it
was changed or last opened; click it to open it, or press Enter to open the last one. *Filter packs* narrows the list.
*New pack* (Ctrl+N) asks for the language, the name players see and your name, and makes the pack in `packs\languages\`, where the
game finds it. *Open folder…* (Ctrl+O) opens a pack kept anywhere else. The Workshop finds your game as the launcher does;
*… › Game folder* chooses another. Without a game folder it shows Deep7's own words only: a notice at the top of the
start page and of the editor says so, and its *Choose the game folder…* button (the same as *… › Game folder…*) reads the
open pack again with the game's texts.

If `WizardsAndWarriorsEnhanced.exe` is not in the folder above the Workshop (it was unzipped somewhere else), the start
page says so at the top and offers *Choose the game's program folder…*; the Workshop remembers it. Until then *New pack*
and *Start from this sample* ask for that folder first, or let you choose a folder of your own for the pack, knowing the game does
not look there (move the pack into `packs\languages\` to play it).

The Workshop keeps its own settings (the game folder, the packs you opened lately, your name for new packs) in `settings.json` beside
itself, in its `Workshop` folder, as the game keeps its own: copying the game's folder copies them, and a second copy of the game never
shares them. Only when that folder cannot be written (a copy under Program Files) does it use `%APPDATA%\WizardsAndWarriorsWorkshop`, and the
start page says so. The start page lists the packs in the game's `packs\languages` and the ones you opened from elsewhere; those carry
a note ("opened from elsewhere"), and a right-click on one offers *Remove from list* (the pack's files stay where they are).

**The sample shelf** holds three small packs (German, French, Russian) of Deep7's own words: the main menu, the pause
menu and the settings' pages. *Play* starts the game with one; *Start from this sample* copies it into `packs\languages\` as your
own pack. The samples hold none of the game's texts: those come from your own copy of the game.

**The editor.** The left column lists the texts by part: *Game texts* (the string table, the narration, the members' lines,
the lexicon), *NPCs* (each person's lines and keywords, under the first words they say), *Guildmasters* (each under their
name), *Names* (items, monsters, people, props), *Our words* (Deep7's menus, settings, launcher and tooltips) and
*Screens* (the texts by the screen they were seen on). Each section's heading folds and unfolds it and says how many of
its texts are done; the editor opens with only the current text's section unfolded, so every heading shows. Each group
says how many of its texts are done. While you search, each heading also says how many texts it holds that the search
found (and, with the filter *Review*, *Problems* or *English*, how many it shows). A text with nothing to translate (only
arguments, breaks, digits or signs, such as `{ $arg0 }{ $arg1 }`) is done as it is: the game
shows its English, which is the same in every language, and the check does not count it as missing. The filter shows
*All*, *To do*, *Done*, *Review*, *Problems* or the texts still *English* word for word; the search finds a key, an
English text or your words. The editor opens on the first text the filter shows.

Choose a text and write your words under the English. The text's arguments and breaks (`{ $arg0 }`, `<br>`, `<page>`)
are coloured chips in both boxes: each is one piece, which the cursor steps over and which typing or a deletion never
breaks in half (select it whole to delete it). The chips at the foot (*Insert*) put one at the cursor, so nothing is
mistyped. *Copy the English* starts from the English's words; *Clear* empties the box. The editor says when an argument or a break is left out, when a
glossary term is used, and what the check found. The preview draws your words as the game does, in your game's own
fonts (or the HD text, for letters the game's fonts lack, as the game does), and says how wide they are against the room
the screen gives. A text wider than its box is shown narrowed to fit, as the game draws it, and the editor names its
full width ("N px wide in a box of M px": a shorter wording reads better). A text you leave empty stays English in the
game.

* **Accept and next** (Ctrl+Enter) keeps your words and goes to the next text to do; Ctrl+Up and Ctrl+Down go to the text
  before and after, on into the group before or after (unfolding its section); F8 goes to the next text with a problem;
  Ctrl+F searches; Alt+1 to Alt+9 insert the text's codes.
* **Needs review** marks a text to look at again (the filter *Review* lists them).
* **Save** (Ctrl+S) writes the pack in the template's layout, each text under its comment; the window's title says
  "(not saved)" until then. Close a pack or the Workshop and it asks
  to save.
* **Check** saves, then runs the game's own check (as `--check-language-pack`): each text with a problem is marked, the
  filter *Problems* lists them, and F8 steps through them. The button shows how many texts have a problem.
* **Play in game** saves, then starts the game with your pack. Its saves are kept in the pack's own `.workshop\saves`
  folder, apart from your own games. The game starts at its own beginning: it has no way to start at a given text.
* **Export…** writes texts (the group shown, the ones to do, or all) with their context: where the text is, its room, what
  must stay, the glossary's terms. JSON is for an AI chat or a script, CSV for a spreadsheet, XLIFF 2.0 for a CAT tool
  or DeepL. **Import…** reads such a file back. Every text it sets is marked for review, and a text you have already
  reviewed is kept until you choose *Use*. A summary says how many texts were set, how many of them have codes to fix,
  how many were kept and how many it refused; *Open* goes to a text, and *Undo import* puts everything back. Export is
  Ctrl+E, Import Ctrl+I.
* **Copy for AI** puts the group's texts on the clipboard as a request for an AI chat. Paste the chat's answer back with
  **Paste result**. Nothing is ever sent anywhere by the Workshop.
* **Glossary…** keeps the pack's agreed words (`glossary.tsv`). The editor shows a text's terms and notes a translation
  that does not use them.
* **Variables…** keeps words you write once and use in many texts as `{ -name }` (Fluent terms, in `variables.ftl`), such
  as a title or a place's name in your language.
* **Notes…** keeps the style an export asks for (the tone, how the party is addressed).
* **Variables…**, **Notes…**, **Font pack…** and the *Game folder* are in the **…** menu at the right of the top bar.

The Workshop's own files in a pack (`glossary.tsv`, `workshop.json` with the review marks, `.workshop\`) are not read by
the game, and the pack check does not count them as problems. You can leave them out when you share the pack.

**Font pack…** (in the **…** menu, on an open pack) builds your language's accented Latin letters in the look of each of
the game's fonts, from your own game files, into the pack's `pixel-fonts\` folder, and shows a chart of them. The preview
and the game then draw your text in the original lettering. A pack you share may include its built `pixel-fonts\`
folder, so players need not build them; without it each player builds them from their own game files. A new pack whose
letters the game's fonts lack offers *Build a matching font* as it is made. Greek and Cyrillic are always drawn in HD
text, and Chinese, Japanese and Korean cannot be built either: the Workshop says so, and offers no font (step 5).

## New in 1.2.0 for translators

1.2.0 adds multiplayer and movie subtitles. A pack made for 1.1 keeps working: what it does not translate shows in
English. This is what is new to translate:

* **154 multiplayer texts** (`ww:mp.`) cover the wizard, room, chat, session menus,
  player list, shared saves, inn stays and key recovery. Keep the filename pattern
  `rescue-...-{ $arg0 }.txt` intact. The argument is the public check shown in the lobby.
* **Two camera warnings** (`ww:menus.notice.followCamera` and `ww:menus.notice.strategicCamera`)
  must fit on one line. Keep the experimental warning and the F7 shortcut in both.
* **Two settings texts** describe Movie subtitles on the Display page
  (`ww:settings.row.subtitles.name` and `.help`). Two request box tooltips use
  `ww:tooltip/Request/Left#1` and `ww:tooltip/Request/Right#1`.

* **43 of the game's own strings that 1.2.0 shows for the first time:** the multiplayer screens' titles, help texts,
  notices and options (`str:5021` to `str:6112`), the player list's title (`str:8512` "Current Players"), and the
  experience line "... Earns N Exp" (`str:3513`). A
  keyboard-coded translation converted from the original game often has them already.
* **Two pictures with words:** the "Multiplayer" lettering over the multiplayer screens (`MPC.BMP`, as
  `textures/mpc.png`) and the game room's "Not Ready" (`NOTREADY.BMP`, as `textures/notready.png`). See "Translated
  pictures".
* **Movie subtitles** for the intro and the two spoken endings. The Workshop, or `--subtitle-template`, writes a timing
  template for each one: the cue times, no words. See "Subtitles and videos".

**In the Workshop.** Open a pack made for an older version, and its row on the start page says how many texts are new
since then ("71 new since 1.1"). Its editor shows a first section, *New since 1.1*: the new texts by group
(Multiplayer, Subtitles, the string table). The filter **New** lists them too, and each one is marked *new in 1.2.0*. The
bar's **Pictures** and **Subtitles** buttons open the pictures and the movies (below). The version a pack was made for
is the `"base"` in its `pack.json`. Once every new text has your words, the next save sets it to the current version
and the marks go away. A pack with no `"base"` counts as made for 1.1.

By hand: `--translator-template` writes the new texts with the others; their comments name the place, and the keys
above are the list.

## 1. Write the template

Open a terminal in Deep7's folder and run:

```
WizardsAndWarriorsEnhanced --translator-template packs\languages\de
```

Deep7 finds the game where the launcher found it; `--game DIR` names another folder. This makes a pack of the game's
English in `packs\languages\de`:

* `pack.json`;
* `text\en\` with the game's texts, one message per text, each under a comment that says where the text is drawn, how much
  room it has, and what its arguments are.

These are your game's texts. Keep them to yourself, and share only your translation.

## 2. Make it your language

* In `pack.json`:
  * set `language` to your language's code (`de`, `fr`, `ru`, `el`, ...);
  * set `name` to the name players will see (`Deutsch`);
  * set `author` to your name.
* Rename the folder `text\en` to your code (`text\de`).

## 3. Translate

Open the `.ftl` files and change the words after each `=`. Keep these as they are:

* the arguments `{ $arg0 }`, `{ $arg1 }`, ...: the game puts a name or a number there; you may move them in the sentence;
* the breaks `<br>` (a new line) and `<page>` (the end of a page);
* the `~` marks: around a keyword a member learns, and between the lines of a request.

A text you have not translated (or deleted) stays English, so you can translate a little at a time. Start with
`strings.ftl` (the menus and the requests) and `names.ftl`.

`ww.ftl` holds Deep7's own words: its menus, settings, launcher, key names and notices. Its comment names the key;
`{ $arg0 }` is a value put in, as above. These words are ours, so you can share their translation freely. A key's name
you leave out (`ww-keys-key-f1 = F1`) keeps its name. The options book's key list has its own key names in the
original's style (`ww-book-key-keypad-8 = NUMPAD8`).

`joins.ftl` holds the lines the game joins from parts: "Human Male - Neutral" is `ww-join-racesexalignment = { $arg0 }
{ $arg1 } - { $arg2 }`, the race, the sex and the alignment, each already in your words. Write the whole line in your word
order (`{ $arg2 } { $arg1 }, { $arg0 }`); the comment says what each part is. A natural weapon's name holds a `$` where
its target goes (`item-71-name = tries to sting $`): keep the `$` in your words (LOCALISATION.md, "Lines the game joins").
A join with `~` (creation's help for a race or a sex, a save's slot) draws each part between them on a line of its own:
keep the `~`s.

What players write (the members' names, a map marker, a save's description, a typed word) is never translated, even when
it matches one of your words.

The comment's box says how wide the text may be (`box 110 px (English 63 px)`). A longer translation is narrowed across
to fit the box (whole, at its own height, in every lettering), and at some point it becomes hard to read, so keep it near
the room given.

For a keyword (`lex-...`, `kw-...`), you may list more words players can type for it:

```
lex-12 = Handel
    .typed = Kaufen, Verkaufen
```

## 4. Check

```
WizardsAndWarriorsEnhanced --check-language-pack packs\languages\de
```

Every error and warning comes with its file, line and key: an argument lost, a key misspelt, a text too wide, a letter
no font has. Fix the errors; look at the warnings.

## 5. Play it

Choose the pack: pick it in the *Language* row of the settings' Display page (in the launcher or the game; it shows at the
next start), or set `packs.language` to its id (the folder's name) in `settings.json`. Or start the game with
`--language-pack packs\languages\de` (any folder works, so you can also play a pack you keep elsewhere). The game plays the
same, and only the words change. Your saves are the same saves.

Letters the game's own fonts lack are drawn in HD text. The shipped face has Latin, Greek and Cyrillic. For another
alphabet, or for your own look, a pack can bring its own fonts (LOCALISATION.md, "A pack's own fonts").

To keep the game's own lettering for accented Latin letters, build pixel fonts for your pack:
`WizardsAndWarriorsEnhanced --make-font-pack packs\languages\de` (or the Workshop's **Font pack…**). It draws your
letters in the look of each of the game's fonts, from your own game files, into the pack's `pixel-fonts\` folder, with
charts to look at in `pixel-fonts\charts\`. A letter they still lack is drawn in HD, for that line only. Greek and
Cyrillic are always drawn in HD (LOCALISATION.md, "Fonts in the game's own look").

To find a text you missed, play the pseudo-language once (`--pseudo-language-pack FOLDER`, then `--language-pack FOLDER`).
Every text a pack reaches comes out accented and between guillemets (`«` ... `»`); a plain English text is one no key
reaches. Please report such a text.

After a run with your pack, `logs` holds `ww-DATE-TIME.untranslated.txt` beside the run's log when something still
showed English: the texts no key reached, and the keys your pack does not translate yet, with how often each was drawn.

## 6. Share it

Zip the pack's folder: `pack.json` and `text\` (and `hd-fonts.json`, `fonts\` and `pixel-fonts\` if you made them: a shared pack
**may include its built `pixel-fonts\`**, and then players need not build them). Players unzip it into
`packs\languages\`.

Before you share it, delete every English text you did not translate. The template holds your game's texts, and those are
not yours to share.

## Translated pictures

Some words are painted into the game's pictures: the options book's title, its tabs and its *defaults* button, the
load and save screens' titles, the Yes, No and OK buttons, and others. Your pack may carry them redrawn: put a PNG of
the picture under `textures/`, named by the game's file without its ending (`textures/config/cfg_gfx.png` for
`config/cfg_gfx.bmp`). It is drawn in place of the game's while your pack is the chosen language, also over a mod's
picture of that name. Start from the game's own picture so it keeps its size and its see-through parts, and check the
pack (step 4): it reads every picture. In the Workshop, **Pictures** lists every picture with words that the game
shows, with where it shows. *Start from the game's picture* writes your game's own one into the pack, ready to paint
over. 1.2.0 adds two of them: the "Multiplayer" lettering (`textures/mpc.png`) and "Not Ready" (`textures/notready.png`). LOCALISATION.md, "Translated pictures", says more.

## Subtitles and videos

Your pack can put subtitles over the game's movies, and carry movies of its own.

**Subtitles.** Write one SubRip file (`.srt`, UTF-8) per movie into the pack's `subtitles\` folder: `intro.srt` for the
intro, `ending1.srt` and `ending2.srt` for the two narrated endings (`ending3.srt` if you want lines over the silent
third). Each cue is a number, a times line, its lines and a blank line:

```
1
00:00:04,200 --> 00:00:07,500
A lantern burns in the dark hall,
and the night is long.
```

**The timing template.** You do not have to time the cues yourself. In the Workshop, **Subtitles** › *Start from the
timing template* writes `subtitles/intro.srt` (or `ending1.srt`, `ending2.srt`). It holds one cue per spoken phrase,
with its times read from your own game's movie, and **no words**. Write each cue's words as you hear the narration. The
▶ beside a cue saves, then plays the movie in the game from that cue with your subtitles. Without the Workshop,
`WizardsAndWarriorsEnhanced --subtitle-template intro subtitles\intro.srt --game YOUR-GAME-FOLDER` writes the same
file. A cue you leave empty shows nothing, and the check warns about it: delete it, or move its times in a subtitle
editor if a phrase is split in the wrong place.

Or time the lines in Subtitle Edit, Aegisub or VLC while the movie plays (the game's movies are `movie\intro.bik` and
`movie\book.bik` in your game folder; the endings are `book.bik`'s sound tracks 0 and 1), and save as SubRip. Then see
them in the game: `WizardsAndWarriorsEnhanced --play-movie intro --language-pack YOUR-PACK-FOLDER` plays the intro with
your subtitles (`--from 1:05` starts there; any key ends it), and `--shot-at 1:05 shot.png` writes the picture at that
time instead. The lines are drawn in HD text over a dark band at the foot of the picture; keep a cue to one or two lines.
The game's English is the narration you hear, so a translation of it, or an English transcript, is the game's text:
share such a pack only with players who own the game.

**Videos.** A dubbed movie goes into the pack's `movies\` folder under the game's name: `movies\intro.bik`, or
`movies\book.bik` for the endings (its sound track 0 is the first ending's, track 1 the second's). It must be a Bink 1
movie of revision `i`, as the game's are; the check names any other kind. A pack with an intro is about 100 MB: share
the videos as a second zip that unzips into the same folder, and zip `.bik` files without compression.

Check the pack (step 4): it reads every subtitle file and decodes every frame of each movie. LOCALISATION.md, "Subtitles
and videos", says more.

## Converting an old keyboard-coded translation

Some old translations of the original game kept its English letter codes and redrew its fonts instead: the Russian one
writes "а" as `f`, "Г" as `U` and so on (the keys of a Russian keyboard), and its fonts draw the glyph of `f` as "а".
Deep7 reads real letters, so such a translation shows as Latin gibberish. The converter turns it into a language pack:

```
WizardsAndWarriorsEnhanced --convert-keyboard-translation C:\old-translation --letters letters.txt --out packs\languages\ru
```

* **`C:\old-translation`** holds the translation's files: the ones the game's English comes from (`D6STRING.DAT`,
  `TEXTPAK.000`, `pctalk\TALKPAK.*`, `NPCDATA.PAK`, `GMDATA.PAK`, `D6ITEM.DAT`, `D6MONS.DAT`, `D6NPC.DAT`, `D6PROP.DAT`,
  `deep6.exe` for the guildmasters' names; any it lacks keep the English), its modded fonts (`D6FNTnn.FNT`) and, if it
  has one, its `translation.json` (or name it with `--translation-json FILE`). Your own game folder gives the English
  (`--game DIR`, else the settings').
* **`letters.txt`** is the letter table, one letter a line with the code that stands for it: `а = f`, a code below the
  space written `\u0017` (`ж = \u0017`). A letter may have more than one code. Without `--letters` the table is guessed
  from the translation's fonts, each code paired with the letter its glyph looks most like (all the codes at once, so
  two alike letters such as "е" and "о" each go to the code they fit best), a letter far rarer in the language than
  its code is in the translation's texts left out ("Ё" for a common code). With `--letters`, the fonts fill in only the
  codes the table leaves out. The guess is still a guess: for the Russian translation it gets all 63 of the
  translator's letters right, but check it (the command prints it, and `CONVERTED.txt` holds it), and if a letter is
  wrong, correct it and convert again with `--letters`.
* **`--language`** gives the pack's language (`ru` unless you say otherwise).

The pack holds every text the translation changed, in real letters under Deep7's keys, and the keywords as words
the player types. It has no pixel fonts: its letters are drawn in HD text (Cyrillic and Greek always are), as the
command and `CONVERTED.txt` say. The translation's redrawn fonts are read only to guess the letters a table leaves out.
A text the translation left in English stays out, so it shows the game's English. A letter code written right between two digits, as the `x` of a size
"1024x768", is kept as written: it is a number's sign, not a letter, whatever the translation's fonts drew on it. The pack's `CONVERTED.txt` names, by key, each
text holding a code the table does not name (kept as it was: add the code to the table and convert again), each text
left in English, and the table used.

The translation's own pictures come along: each picture file of the game's that the translation changed and that is a
24-bit bitmap (the interface's pictures, where the options book's title and tabs are) is written into the pack as
`textures/NAME.png` (see "Translated pictures"), with its pixels as the translation drew them and see-through where the
game's picture is. Pictures the same as the game's are skipped. `CONVERTED.txt` and the command's summary name the
pictures placed, those it could not place (another format, whose colours come from elsewhere) and any other file of the
game's the translation changed that the pack does not carry. Then check the pack (step 4) and play it (step 5). Converting again writes over the pack, but never over
a folder of other files.

The translation is its translator's work: share the converted pack only with their consent.

## Reporting a problem

A text that stays English, a translation that is cut, or a keyword that does not work: open an issue on the project's
GitHub page. Name the language pack, the key (from the template's comment) and the screen, or follow REPORTING.md.
