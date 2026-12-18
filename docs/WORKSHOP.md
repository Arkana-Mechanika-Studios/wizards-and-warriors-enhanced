# The Deep7 Workshop

<p align="center">
<img src="screenshots/workshop/start.png" width="80%" alt="The Workshop's start page: a French pack with its progress, and three sample packs to play or to start from" />
</p>

The **Deep7 Workshop** is an editor for translators of *Deep7*. It shows the game's English beside your
words, draws your words as the game draws them, checks the pack, and starts the game with your pack so you can see it in
place. It is for anyone who wants to translate the game, from a few menu words to the whole of it, and you need not be a
programmer. It makes the same language packs you could write by hand in a text editor ([LOCALISATION.md](LOCALISATION.md)
describes them), and you can go back and forth between the two at any time.

The Workshop is a **beta**: it does what this page says, but it is young. Please tell us
what is awkward or wrong ([issues](https://github.com/Arkana-Mechanika-Studios/wizards-and-warriors-enhanced/issues)); a pack
you made with it is never at risk, because the pack is plain text files.

No translation ships with the game, and none is part of the Workshop. The English comes from your own copy of
*Wizards & Warriors*: the Workshop reads your game folder and never writes into it. (The pictures on this page show a small made-up
French pack, written for them, over the game's English.)

## Download and install

The Workshop is a download of its own, beside the game's, on the
[releases page](https://github.com/Arkana-Mechanika-Studios/wizards-and-warriors-enhanced/releases):

| System | File |
|---|---|
| Windows (64-bit) | `Deep7-Workshop-1.2.0-win-x64.zip` |
| Linux (x64) | `Deep7-Workshop-1.2.0-linux-x64.tar.gz` |

1. You need **Deep7 or Wizards & Warriors Enhanced 1.1 or later** and your own copy of the game.
2. Unpack the Workshop's file **into Deep7's folder**, the one with `WizardsAndWarriorsEnhanced.exe` (on Linux
   `tar -xzf` there; tar keeps the program executable). It makes a `Workshop` folder beside the game.
3. Start `Workshop\WizardsAndWarriorsWorkshop` (on Linux `Workshop/WizardsAndWarriorsWorkshop`). Nothing else has to be installed.

The Workshop finds your game as the launcher does; if it does not, its start page asks for the game's folder (the one with
`deep6.exe`) and remembers it. Its settings are kept beside it, in its own folder.

## What it does

### Start page

The start page lists your packs (those in the game's `packs\languages` folder and the ones you opened lately) with the language,
the name players see, how many of the game's texts each one translates, and when it was last changed. Click a pack to open it.
**New pack** asks for a language, a name and your name, and makes the pack where the game looks for it. **Open folder…** opens a pack
kept anywhere else. Below, three small **samples** (German, French, Russian: only the program's own words) show what a pack
looks like; **Play** starts the game with one, and **Start from this sample** copies it as the beginning of your own.

A pack made for an older version of the game shows how many texts the game has added since then, for example "71 new since 1.1".

### The editor, with the preview

<p align="center">
<img src="screenshots/workshop/editor-preview.png" width="80%" alt="The editor at a text with an argument: the English above, the translator's French below, and the preview in the game's lettering with the width it needs" />
</p>

The left column lists the game's texts by part, each with a bar and a count of how many are done: the game's own texts (the
string table, the narration, the party members' lines, the lexicon), the people, the guildmasters, the names, our own words
(menus, settings, the launcher) and the texts by the screen they are seen on. In the middle are the texts of the part you chose, in
the order of the game; on the right the English, a box for your words, and a **preview**: your words drawn as the game draws them,
in your game's own fonts (or in HD text, as the game does for letters the fonts lack), with the width they need against the room
the screen gives. A text too wide for its box is shown narrowed to fit, as the game draws it, and the editor says how wide it is: a
shorter wording reads better.

The parts of a text the game fills in (a name, a number) and its line breaks appear as small coloured chips, in the English and in
your words. Each chip is one piece that typing never breaks in half, and the **Insert** buttons at the foot put one at the cursor, so
none is mistyped. The editor tells you when one is left out. A text you leave empty stays English in the game.

### The people's lines, grouped by person

<p align="center">
<img src="screenshots/workshop/editor-people.png" width="80%" alt="The editor in the NPCs part: a list of people on the left, one person's lines in the middle, one line with its preview on the right" />
</p>

Each person's lines are kept together under the first words that person says, and each guildmaster's under their name, so you
can translate a conversation in order and keep the voice of one character the same from the first line to the last. The same goes
for the party members' lines and for the texts by screen.

### Check

<p align="center">
<img src="screenshots/workshop/check.png" width="80%" alt="After Check: the filter Problems lists the texts with a problem; the open one is a French word too wide for its box, with the warning in words" />
</p>

**Check** saves the pack and runs the game's own pack check, the same as `--check-language-pack`. Each text with a problem is marked,
the button shows how many there are, the filter **Problems** lists them and **F8** steps from one to the next. The check finds a
code that was left out or added, a break that does not match, a text wider than the room it has, and what the game cannot read. The
filters **To do**, **Done**, **Review** and **English** (texts still English word for word) help you find where to go on.

### Import and export

**Export…** writes texts (the part you are in, the ones still to do, or all of them) with their context: where each is seen, how
much room it has, what must stay as it is, your glossary's words. JSON is for an AI chat or a script, CSV for a spreadsheet, XLIFF 2.0
for a translation tool. **Import…** reads such a file back.

<p align="center">
<img src="screenshots/workshop/import-summary.png" width="60%" alt="The import summary: six texts set, one with a code to fix, one kept because it was reviewed, one refused because no text has that key" />
</p>

Every text an import sets is marked **Needs review**, a text you had already reviewed is kept until you choose **Use**, and a
summary says what happened: how many texts were set, which of them have a code to fix, which were kept, which were refused.
**Open** goes to a text; **Undo import** puts everything back. **Copy for AI** and **Paste result** do the same through the
clipboard with an AI chat. Nothing is ever sent anywhere by the Workshop: you copy and paste yourself.

### Also in the Workshop

* **New since …**: in a pack made for an older version, the left column starts with the texts added since then, by group
  (Multiplayer, Subtitles, the string table). Each one is marked *new in 1.2.0*, and the filter **New** lists them.
* **Pictures** lists the game's pictures with words in them (the options book, the save book's titles, the Yes, No and
  OK buttons, the multiplayer's lettering and "Not Ready"), shows where each one is seen and whether your pack has its
  own, and **Start from the game's picture** writes your game's picture into the pack, ready to paint over.
* **Subtitles** shows the intro and the two spoken endings. **Start from the timing template** writes a movie's cues
  with their times, read from your own game's movie, and no words. You write each cue's words, and **▶** plays the movie
  in the game from that cue with your subtitles.
* **Play in game** saves, then starts the game with your pack, with saves of its own kept apart from yours.
* **Glossary** keeps the words you agreed to translate one way (the editor tells you when a text does not use them) and
  **Variables** keeps words you write once and use in many texts, such as a place's name in your language.
* **Font pack…** builds your language's accented Latin letters in the look of each of the game's fonts, from your own game
  files. Greek and Cyrillic are always drawn in HD text.
* Every change can be kept: **Save** (Ctrl+S) writes plain text files, and the Workshop asks before it closes a pack with changes.

## Where to go from here

* **[TRANSLATING.md](TRANSLATING.md)** is the step-by-step guide: from nothing to a translation you can play and share, with or
  without the Workshop.
* **[LOCALISATION.md](LOCALISATION.md)** describes the pack format itself: the files, the text format, the fonts.
