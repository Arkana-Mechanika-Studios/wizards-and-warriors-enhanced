Language packs go here: one folder per pack, as you unzipped it (the folder that holds its pack.json), or the zip itself, for example

  packs/languages/de/pack.json
  packs/languages/de/text/de/...

Then choose it: in settings.json, "packs": { "language": "de" } (the folder's name), or start the game with
--language-pack de. A translation changes the game's words only: the game plays the same, and your saves stay the same.
More: docs/LOCALISATION.md.

To make a translation: docs/TRANSLATING.md. WizardsAndWarriorsEnhanced --translator-template packs/languages/xx writes your
game's English here as a pack to start from; --check-language-pack checks it. The Deep7 Workshop, a download of its own, edits,
checks and plays a pack here in a window (docs/TRANSLATING.md, "The Deep7 Workshop").

Unpacking a new version of the game over this one leaves this folder alone. Keep a zip of each pack you make.
