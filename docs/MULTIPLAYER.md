# Multiplayer (experimental)

> **Back up your saves, roster and pouch files before you start.** Use a trusted local network.
> Each player needs a separate profile. Everyone should run the same Deep7 build.
>
> Choose [Shared campaigns](#shared-campaigns) to save a world with copies of everyone's characters.
> Ordinary sessions update personal characters. **Continue a save** replaces the host's roster
> with the one in that save. See [Rosters](#rosters).

**What we tested.** On one Windows PC we ran separate game processes with two, three and six
players. All three groups saved and resumed a shared campaign. The larger groups rejoined
in reverse order and kept the right characters. Automated network tests also covered late
joins, repeated disconnects, delay and packet loss.

**What still needs testing.** We need more play on separate PCs and in long sessions.
Please tell us about guest movement, sound, controls and reconnects. Internet play is untested.
[How to report a problem](#reporting-a-problem)

All 33 original player models can move, attack, cast, react to hits and fall. Some poses are
approximate. If a character stands stiff, slides or holds an item in midair, include their
race, sex, outfit and action in your report.

## Camera choice

First person is the default in single player and multiplayer. **Third person (F11) and strategic view (F9)
are experimental. Expect bugs.** Press F7 to return to first person. Each player controls their own view. A guest can rotate or zoom without
moving the host's camera. Use the same Deep7 build on every PC. See [camera controls](SETTINGS.md#camera-controls).

## What it is

The original Wizards & Warriors has a multiplayer mode that was never finished: its screens and texts are in the game, but the main menu
never offered it. This program makes it playable, keeping the original's screens, texts and rules wherever the game shows them.

- **Two to six players on one local network.** One player **hosts**: that player's program runs the one world and sends every other player
  what their window shows. The others **join**.
- **Each player plays one character**, taken from their own roster, and steers only that character.
- **Each player has their own town**, with its own inn and shops. Players meet in the world outside the towns.

## What you need

- **Use the same Deep7 build on every PC.** This build uses protocol 12. Update everyone together.

- **A separate player folder on each PC.** Extract the archive on each machine. Copying another player's
  used folder can duplicate their `session-token.txt` and `campaigns/player.key`. These identify returning
  players. Never share them or use another player's profile.
- **Each player their own copy of the game** (for example the GOG release), installed on their own PC. Every program draws the world from
  its own copy.
- **A character in your roster.** Every player, the host too, needs at least one character to bring: start a new game in single play and
  create one first.
- **Match the host's rules.** For a campaign, choose the same Classic or Fixed preset in *Rules for
  new games*. Campaigns require unmodified rules. In ordinary sessions guests use the rules of their
  newest save or, if they have none, their new game settings. Install the same versions of the host's
  rule mods. Choose your own language and picture packs.

- **The network.** The host's PC listens on **UDP port 27960**. The first time you host, Windows may ask whether to allow the program on the
  network: allow it (private networks). If no prompt comes and players cannot find you, add a firewall rule that lets UDP port 27960 in.

## Shared campaigns

Choose **Shared campaigns** on the host's adventure page to keep a world for the same two to six
players. Use a trusted LAN. The game sends player data over the network without encryption.

1. **Start together.** Select **New shared campaign**. The session name becomes the campaign name.
   Use unmodified Classic or Fixed rules. Each guest's *Rules for new games* must match the host.
   Have everyone join and choose Ready before starting. The group is fixed once play starts.
   The game copies your characters and matching pouch contents into the campaign. Later changes
   stay there. Your personal roster, shops and single-player saves stay separate.
2. **Watch the checkpoint number.** The host saves when a new group first gathers in town
   and after each expedition once all active players reach a town hub. You can be in different
   towns. Finish trades and conversations. Close buildings, character sheets and prompts.
   After shopping or changing equipment, use **Save campaign** to keep those changes.

   **Changing levels.** When a doorway or passage loads another map, the host also tries to save
   just after arrival. Everyone exploring moves together. Anyone staying in town must be idle at
   the hub. An unfinished fight, spell, trade or conversation can prevent the save. Walking through
   a door or climbing stairs on the same map does not trigger a save.

   **Long expeditions have no timed saves.** Press Escape to check the last confirmed number.
   If a crossing is skipped, finishing the fight or trade afterwards will not trigger a save.
   The game tries again at the next safe crossing or return to town. If the host closes the game
   before then, everyone loses all progress since the last confirmed number. Before a long trip,
   gather at town hubs and use **Save campaign**. **Save and quit** also requires town hubs.

3. **Stay behind by choice.** Give the others any keys or quest items they will need before you
   split up. At your town hub or inside the inn, press Escape and choose **Stay at inn** twice.
   Wait for the host to accept. You return to the main menu. Your character keeps their belongings
   and earns no experience while away. The group cannot use those items until you return.
   The host sees **at inn** in *Current Players*. The game records your stay at the next
   successful checkpoint. **Check that the checkpoint number has advanced before closing the game.**
   Until then the previous save still requires everyone who was active at that time.
4. **Leave or reconnect.** A lost connection, a kick or *Leave the session* keeps your place and
   blocks new saves until you return. Rejoin using the same profile. If the old connection still
   appears active, wait for the host to detect the loss. Another player cannot take your place by
   typing your name. A ban lasts until the host ends that session.
5. **Save and quit.** At a town hub the host presses Escape and chooses **Save and quit**. A successful manual
   save closes the session for everyone. If the game is busy or saving fails, the session stays
   open. Finish the blocked action or check the host's disk space and try again. A failed automatic
   save also needs a manual retry if you want to save before the next expedition.
6. **Leave without another save.** The host must choose **Quit without saving** again to confirm.
   Closing the window also skips saving. Changes since the last successful checkpoint are lost.
7. **Resume.** The original host picks **Shared campaigns**, then the latest entry for the world.
   Guests marked **(inn)** can skip that session. All other guests must join and choose Ready.
   If every guest stayed at the inn the host can start alone. A resting guest can join the room or
   return during play, even if the others are exploring. They return to their own town hub with
   their original player number. The next checkpoint records their return. If you load a **Level change**
   save, travellers start on the arrival side of the passage and players in town stay in town.

Deep7 reads earlier shared campaigns. Everyone must return for a checkpoint made before inn stays
were available. Keep backups before updating. Once you upgrade a campaign, keep everyone on the new build.
Original single-player saves still work separately. You cannot convert them into shared campaigns.

### Protect your characters

Each PC has its own `campaigns/player.key`, usually under `saves`. Keep a private backup. A new
campaign also gives **each player, including the host**, a separate 32-character recovery code.
The room shows the end of your own `rescue-*.txt` filename. **Move that file out of `campaigns`
and keep it offline**, or copy the code into a password manager and remove the local copy. Label
it with the campaign and player. You can play with the file removed. Never send anyone your code,
key or profile, even in a bug report.

When upgrading an older campaign, use a trusted network and your original key the first time.
Each guest gets their code on their first successful enrolment, including an inn guest who joins
later. Keep earlier backups private. If you already lost the key before getting a code, you need
your original key backup.

**Hosts** should back up the entire `campaigns` folder privately with the game closed. It includes
the current `.access` file for each world. Refresh this backup after any key change. When undoing
game progress, use **Recover** in the game and keep the latest access file. Restoring an old
folder over everything can bring back old access permissions.

### Lost key

If you still have a trusted backup of your current `player.key`, restore it with Deep7 closed
and join normally. Keep any existing key for your other campaigns. When the original key is
unavailable, use the code on a replacement profile or PC. Each campaign needs its own recovery.

1. **Guest.** Ask the host to open the saved campaign and wait in the lobby. Highlight the session,
   choose **Lost key**, enter the room password if asked, then type your own recovery code.
   Check the world ID against the start of the filename. A lost connection alone needs only a
   normal rejoin.
2. **Host.** Call the guest on a channel you already trust. Check the saved player number and
   name. Compare the short number on both screens. Only choose **Approve** if the person and
   number match. **Decline** or wait one minute to leave access unchanged. The guest never
   needs to read their private recovery code to you.
3. **If the host lost their key**, restore the campaign files and current access file on the
   host PC. Highlight the saved world under **Shared campaigns**, choose **Lost key**, set
   the room password and enter the host's own code. Choose **Next** to replace the host key.
   A guest code cannot unlock the host's place.
4. **After success**, move the new recovery file offline. The old key and used code stop working
   for this world immediately, even when loading older checkpoints. If the connection drops
   while waiting for approval, try a normal join on the replacement PC first.

If both your key and code are gone, a name, room password or host approval alone cannot recover
your characters. A code cannot restore a lost world or missing host access files.

### Returning to an earlier save

The list shows the save number, world, player names, UTC time
and **Auto**, **Level change** or **Manual**. Use **More campaigns** for additional entries.
**Recover** lets the group return to an earlier checkpoint even if the latest one is still readable.
Confirm the number together before choosing Ready. Leave the room to cancel. Continuing from an
older save undoes later progress. The next save can skip numbers to distinguish it from the newer
checkpoint you left behind.

The host keeps the latest save in `world.d7w`. When another save takes its place, a manual save
moves to `previous.d7w` and an automatic save moves to one of three rotating files, `auto-1.d7w`
through `auto-3.d7w`. The oldest automatic copy goes first. These file numbers are storage slots,
not checkpoint numbers. Automatic saves cannot crowd out the last manual save. If the latest file
is missing or damaged, choose an available **Recover** entry. Use a compatible build for a newer
file format. Never rename or mix files. Campaigns have no character export or session recording.

## Hosting a game

1. On the main menu choose **MULTI-PLAYER CONNECT**, the button under START THE GAME.

   <p align="center">
   <img src="screenshots/game/start-screen.jpg" width="60%" alt="The main menu: Start the game, Multi-player connect, Play intro, Credits and Quit the game over the game's title picture" />
   </p>

2. The wizard asks, page by page (Next and Back move between them):
   - **your name**;
   - **the connection**: TCP/IP (the original's modem, serial cable and IPX choices are gone);
   - **Host or Join**: choose Host;
   - **the session's name**, offered as "*your name*'s Game". This page also shows your PC's local address, which players can type to join;
   - Choose **Shared campaigns** for a new or saved group world. For a one-off session choose
     **New adventure** or **Continue a save**. The latter lists single-player saves, newest first.

   - **a password**, if you want one. Leave it empty for none.

   <p align="center">
   <img src="screenshots/multiplayer/wizard-adventure.png" width="60%" alt="The host choosing New shared campaign with a reminder to store the recovery file offline" />
   </p>

   <sub>After choosing *Shared campaigns*, select *New shared campaign* to begin a world with copies of your characters.</sub>

3. **The game room** opens. You see the players as they arrive (six at most, you included) and choose the options. You can change them only
   in a new game while no player has ticked Ready. A resumed campaign keeps its saved options. Rest the pointer on an option to read what it does.

   **Safeguard** (PC Guard by default, as in the original): what players may do to each other. The *override key* is the key named
   *Safemode Override* in the options book (the Keys page's *Override*, Ctrl by default).

   | Safeguard | A harmful act on another player's character | Your area spells and blasts on the other players | Attacking a peaceful person |
   |---|---|---|---|
   | Safe | refused | spare them | only with the override key held |
   | Protected | refused, even with the override key | hit them | only with the override key held |
   | PC Guard (default) | only with the override key held | hit them | only with the override key held |
   | Deathmatch | allowed | hit them | allowed |

   **Monsters**: how strong the monsters are, for every player. **Encounters**: how often monsters come, for every player. Each is a skull
   slider with three stops; the middle one, the original's default, is chosen first. The game room's choices are the ones that count in a
   session: the options book's safeguard, monster and encounter settings do not apply.

   **Start town**: always the village of **Valeia**. Every player starts there, at its inn. (A save does not record which towns its party
   has opened, so the town cannot be chosen.)

   The room also shows the rules (Classic or Fixed) and the rule mods the game plays; these are not choices here.

   Two **host options** of this version change things the original does in a way that can feel harsh with several players. Each is
   *Original* by default, which plays as the original did:

   - **Talks**: *Original*, the world runs on while a player talks with a person, and monsters may attack the talker (encounters are held
     while a talk lasts, as in the original). *Protect* (protect the talker): while a character talks with a person, no monster picks it
     as a target and nothing hurts it (blows, missiles, spells, area spells, traps), and the character cannot move or act until the talk
     ends. Afflictions it already had keep running. The protection ends by itself when the talk ends, or when its player leaves the world,
     drops out or the person dies or turns hostile.
   - **Time-phase**: *Original*, real time only: the time-phase key (T) and the pause key (P) do nothing in a session. *Shared* (shared
     time-phase): your time-phase key asks for time-phase (press it again to withdraw), and every player in the world is told who asks
     ("Bren asks for time-phase (1 of 2).") The game goes into time-phase only while every player in the world asks for it, and back to
     real time as soon as one withdraws or a new player enters the world without asking. Players in their towns do not count. The host's
     pause key (P) pauses the game for every player in the world: each sees the paused card and the world stands still; only the host's
     OK lifts it (another player's OK closes the card for a moment only). Players in their towns go on.

   <p align="center">
   <img src="screenshots/multiplayer/game-room.png" width="80%" alt="The host's game room: Alda the host, Bren ready and Cara not ready, three chat lines, the PC Guard safeguard's tooltip, the start town Valeia, the monsters and encounters sliders, Fixed rules and no rule mods, Start Game and Exit" />
   </p>

   <sub>The host's game room with three players (Bren ready, Cara not yet), a few chat lines, and the pointer resting on PC Guard. The Talks
   and Time-phase options sit under the rules, over Start Game and Exit.</sub>

4. **Chat**: type a line (up to 255 characters, as the original's room takes) and press Enter; everyone in the room sees it. A long line
   wraps in the chat box, which shows the newest lines.
5. When every other player has ticked **Ready**, press **Start Game**. You may also start alone. Every player, you too, begins in their own
   town: go to the inn, choose your one character, and leave the town by a gate to enter the world. In a new adventure Gareth greets each
   player the first time they leave their own inn, in their own town, as in single play's new game; only that player sees and answers it.

## Joining a game

1. On the main menu choose **MULTI-PLAYER CONNECT**: your name, TCP/IP, then **Join**.
2. **The host's address**: leave the box empty to list the games on your local network, or type the host's address (an IP address or the
   PC's name; the host's session-name page shows it).
3. **The list of games**: choose one. **INFO** shows its players. A game with a password says so: you are asked for it, and a wrong one is
   refused.
4. **The game room**: tick **Ready** when you are ready, and chat while you wait. The host starts the game.
5. If the host refuses you, the message says "Network Error / *name* Unable To Join" and, on the line under it, why: another version of the
   program (the host's version and yours), other rules (the host's and yours, for example "the host plays Classic, this program Fixed"),
   other rule mods (the host's list and yours), a wrong password, a full game (six players), or another version of the session's messages.
   When the lists of rule mods are too long for the message, it names fewer and counts the rest ("12 mods"); the log
   (`logs/ww-DATE-TIME.log`) names every one. A game that has already started does not refuse you (below).

The names, session names and addresses you type are remembered for next time.

You can also join a game that is already running: you are seated at once, in your own town, and the players in the world see
"*name* has joined the session."

## Playing together

<p>
<img src="screenshots/multiplayer/world-host.jpg" width="49%" alt="The host's window: Shamino, the host's character, looks across a forest clearing at Birgitte, the other player's character; both are in the party panel, with their chat lines below" />
<img src="screenshots/multiplayer/world-guest.jpg" width="49%" alt="The joining player's window: Birgitte looks back at Shamino before the forest gate; the same party panel and the same chat lines" />
</p>

<sub>One moment from both sides: the host's window (left) and the joining player's (right), each steering their own character and seeing
the other's, with both in the party panel and the same chat lines.</sub>

- **Each player walks their own character,** with their own view, keys and mouse. There is no party leader and no following: everybody
  moves on their own. Characters bump into each other as into any creature; players coming into the world together, or joining near the
  others, are set down apart.
- **The party panel** on the right shows every player's character, in town too: the characters in the world first, in the world's order,
  then those whose players are in their towns. Another player's portrait is only shown: clicking it does nothing (you steer and open the
  sheet of your own character only).
- **Talks.** Nearby players hear the conversation. Only the person who started it can answer.
  Two players can answer separate questions at the same time. Leaving the world closes your conversation.
  If you lost the connection after handing in a quest item and still had a choice to make,
  return with the same character and talk to that NPC again during the same session.
  With the host's *Protect* option, monsters leave the talker alone meanwhile, and the talker stands still.
- **Chat.** A line you say with nobody to talk to (the talk line takes up to 80 characters, as the original's) goes to every player in the
  world, shown as "NAME: Words..." and wrapped over the dialog window's lines like any long line. As in the original's talk, a line that
  holds a word your character knows is said as that word alone: "The lake is this way" comes out as "Lake...".
- **Level changes take everyone in the world.** When any character steps into a way to another level, every player in the world goes too
  (each sees "Loading... Please Wait"). Players in their towns are not moved.
  A fallen character travels with the party and keeps the remaining time for a rescue.
  Changing levels closes merchant screens and cancels unfinished attacks and spells.
  Completed purchases stay in your pack. Mana already spent stays spent.
- **A town each.** Your town, its inn and its shops are your own. A town gate takes only the players
  who use it. The others can keep playing outside, even when the host is in town.
- **The world keeps running** behind a character sheet, a question or any other screen: there is no pause in a session, except the host's
  own (with the *Shared* time-phase option, above).
- **Ordinary sessions.** The game updates your roster when you leave the inn, a shop or the world.
  Guests also receive a roster when they change levels. Single-player Save and Load are unavailable.
- **Real time only,** as in the original: the time-phase key (T) and the pause key (P) do nothing in a session, unless the host chose the
  *Shared* time-phase option (see the game room above).
- **Experience** is shared among players whose characters hurt the creature and were
  alive when it died. If you change levels together and return, your hits still count.
  Leaving the party ends that credit.
- **Quests and treasure.** Characters who have the same kill quest can each get credit for one kill.
  A quest item on the ground has one owner once picked up. If two people inspect a chest, opening it
  closes both trap screens. The treasure appears once.
- **Merchants.** Scrolling through a merchant's stock changes only your own selection. If another
  player buys the item or replaces it with a different offer, your next click refreshes the list
  without spending your gold. Check the new offer before buying.
- **Items and gold** go to the first character to pick them up. To give something away, open your inventory, click the item
  or stack of gold and click the other character's portrait. If their pack is full, look at their feet for the excess.
  To share something from a pouch, take the item out first. If the recipient's portrait changes while you hold an item,
  put it down and pick it up again before giving it to the new character.
- **Splitting a stack.** If another player gives you gold while you split yours, the extra coins stay on the left.
  If the two stacks have grown too large to combine, they stay separate even if you cancel.
  Dragging or gathering also leaves stacks separate if combining them would exceed 10 million.
- **Death.** Five seconds after your character falls, you see "The Entire Party Has Been Wiped Out!" This warning applies to you
  alone, even if you host the game. The world keeps running while the warning is open.
- **Spellcasting.** Click the magic ball to open your spellbook. If that readies your last spell, click again to open the book.
  You can also use the spells tab on your character sheet. Choose a school, then click a spell you know. Check your mana
  and click the target in the world. For a helpful spell, you can also hold the override key (Ctrl by default) and click a
  teammate's portrait while in range with a clear line of sight. Portraits refuse harmful spells even in Deathmatch.
- **Friendly fire.** To cast a harmful spell directly on another player, target their character in the world. PC Guard requires
  the override key. Protected and Safe block the direct cast. **Only Safe protects nearby teammates from area damage**
  when you cast a spell such as Fire Bomb at a monster.
- **Interrupted casts.** If a player leaves the world, pending spells by or aimed at that character end, including active storms.
  Other casts continue. An item already flying to or from the departing player drops where it is.
- **Delayed clicks.** If the person or creature you clicked has been replaced, the game ignores the old attack or spell.
  The same applies if a portrait changes hands or the party changes level. Choose your target again in the new view.
- **Rescue in the world.** Leave the warning open while another player tries to revive you. The caster can choose Resurrect
  or Rebirth and target your body or portrait. Resurrect can fail and leave you beyond its reach. A teammate who knows
  Rebirth can still try. A successful revival closes the warning. If you fall again, you get a fresh five seconds.
- **Return to town.** Choose OK while dead to go to your own graveyard. Your character returns to the inn dead and keeps
  their current equipment, gold and experience. Gifts stay with the recipient. Choose a living character at the inn,
  pay for rites at the temple, then switch back at the inn and use the gate to rejoin the others.

**Escape in a session** opens a menu that does **not** pause the game: the world, the creatures and the other players go on while it is
open, and your character stands where it is. The host's has *Resume*, *Current Players*, *Settings* and *Quit to the main menu* (which ends
the session for everyone); a joining player's has *Resume* and *Leave the session*. Shared campaigns add the host's save
controls and the guest's *Stay at inn*. The only pause for everyone is the host's pause key
with the *Shared* time-phase option (above). In single play Escape pauses the game as before.

**The host's player list** (*Current Players* in the host's Escape menu) shows every player: their name, their character, where they are
(in the world, in town, at the inn, away after dropping out, banned) and their connection's ping. **Kick User** on a player's row asks first: type
a reason if you like, then choose *Kick User*, *Ban User* or *Cancel*. In an ordinary session, a kicked player gets their character back in their roster, as when
leaving, sees why ("The host has kicked you from the session." and your reason) and is taken to their own town; the others in the world see
"*name* was kicked from the session." If your roster fails to save, the kick notice includes a warning and you return to
the main menu. A kicked player may join again. A ban lasts until the host ends the session.

## Leaving, dropping out, coming back

For a [shared campaign](#shared-campaigns), the host keeps everyone’s progress in one world file.
The following personal roster exchanges apply to ordinary sessions.

- **Ending the game as host.** Press Escape and choose *Quit to the main menu*.
  If a quest hand-in is unfinished, a warning appears. Resume play so the giver can finish
  the conversation, or choose *Quit to the main menu* again to end the session.
  The game completes the current gift timer but never answers a question for the giver.
  Ending with an unanswered question can cost the giver the reward. The NPC keeps the item.
  If you see **Pack full**, someone is holding an item that would be lost when the world closes.
  Resume play, make space and put the item away. Then choose Quit again.
  The host saves their own roster and sends each connected guest their roster. Wait for the main menu before closing the game.
  After five seconds the host sees a warning if any guest hasn't confirmed a save. A missing confirmation can also mean the
  reply was lost. This saves characters without creating a world save.
- **Leaving.** As a guest, press Escape in the world and choose *Leave the session*. The host returns your character to town
  and sends your roster back. Wait for the main menu before closing the game. The others see "*name* has left the session."
  If the final roster cannot be saved within five seconds, you get a warning. Your last saved checkpoint remains available.
  Rejoin while the host is still playing to retrieve the character the host kept for you.
- **A connection stalls.** After about a quarter of a second without input, the host stops repeating a guest's held controls.
  You stay in the party and can move again when your input reaches the host.
- **Dropping out.** A closed connection drops the player immediately. The host also drops a player after **60 seconds**
  of silence. Their character leaves the party.
- **Coming back.** Join the same game again from the same program folder, even after a crash or a restart: you get your place back, in your
  own town, and the others see "*name* is back in the session."
- **When the host leaves**, guests normally see **The Host Has Left The Game** and return to their own town. If the final
  roster fails to save, the game warns you and returns to the main menu to preserve your last checkpoint.
- **If the host closes the window or the connection drops**, the final exchange may never start. Guests keep the last
  checkpoint they received. In the world, that usually means the last level change or departure from town. Gains since then
  can be lost. The game treats a minute of silence from the host as a lost connection.

## Rosters

In ordinary sessions each player keeps a separate roster. The host manages the adventure.

- **At the start** every character of each player's roster is at the inn to be chosen, as when a game begins in single play.
- **Continue a save:** loading the save puts the save's roster in place of the host's roster (`ROSTER.DAT` in the host's saves folder),
  exactly as loading that save from the main menu in single play does. The host's characters from before are then those of the save. To
  keep another roster, copy `ROSTER.DAT` and both matching pouch files, if present, before you host.
- **New adventure:** the host's roster is not replaced.
- **An unreadable roster or damaged matching pouch file** prevents hosting or joining.
  Keep a copy and restore `ROSTER.DAT` and its pouch files
  from the same backup. A new player can start without a roster.
- **If the host cannot save progress**, the game ends the session and warns the host.
  Guests should leave their windows open while the host returns their characters.
  The host may lose changes since the last successful save.
- **Revert at the inn** is unavailable in multiplayer. Everyone shares the same world, and restoring one player could
  undo a completed trade. Restoring an older backup separately can still bring back items you gave away.
- **Your character** returns to your roster when you leave the world, a shop or the inn. Leaving the session while shopping
  saves purchases you have completed. Guests also receive a roster at each level change and when the host kicks them.
  Closing the window skips the final exchange.
- **An item on your pointer** goes back to your character when you fall, leave the session or change levels. If someone filled
  the space while you were holding it, the game tries another space and drops any excess at your feet.
- **Pouches.** Under Fixed rules, hosts and guests who use pouches may also have `ROSTER.DAT.0.wwp` and `ROSTER.DAT.1.wwp`
  beside their roster. Keep these files together when moving or backing up the roster. The game reads only the companion
  that matches your roster. The same files work when switching between single play and multiplayer.
  A roster on its own contains the pouches but cannot restore what's inside them.

## The session recording

Shared campaigns do not create session recordings. For a campaign problem, note the last
confirmed checkpoint number and collect a report from each affected PC.

The host records each ordinary session in `sessions\session-<date>-<time>.wwmp` under the host's saves folder.
Developers can use the recording to replay the session and check where the results begin to differ.

**Treat recordings like saved games.** They include the players' rosters, town files and inputs, including typed text.
For a new adventure the recording also keeps the host's starting world, journals, maps, pouch contents and any
previous inn archive. A continued game includes the selected save. Share a recording only with
someone you trust. You can delete it without affecting your saves.

## Known limits

- **LAN only.** Use a trusted local network. Deep7 sends game data without encryption.
- **The player list shows the host's ping as "host"**, and a player who is away (dropped out or kicked) cannot be kicked again, only
  refused if the host banned them. A ban lasts until the host's session ends.
- **Six seats per session.** A guest who leaves keeps their seat so they can reconnect. Banned players also count toward
  the limit. Once all six seats have been used, a different player can join only in a new session.
- **Chat goes to everyone;** there is no private chat to one player.
- **In ordinary sessions guests bring their own shops and guild flags.** The session keeps changes to these while it runs. A guest's roster
  checkpoints keep the character and belongings. They do not update the guest's shop or guild files.
- **Sounds from the world** reach every player as the host hears them, not from your own character's place.
- **A character left in another town** in single play (Ishad N'ha or Brimloch Roon) cannot be chosen at Valeia's inn.
- **Stand-in looks.** The original game never shipped the pictures of the multiplayer wizard and the game room, so this program draws them in
  the game's style after the original's layout, with the game's own texts; the left side of the wizard is empty.
- **Groups** (characters following another player's, the original's unfinished "Party Options") are not built.
- **No spectating from town.** Once you return to your graveyard, you cannot follow the other characters from there.

## Reporting a problem

See [Reporting a problem](REPORTING.md#a-problem-in-multiplayer). Include the player count, who hosted,
the session type, what each player did and what went wrong on each screen. Keep the reports
for diagnosis. **Keep session recordings, campaign files, keys and recovery codes private.**
