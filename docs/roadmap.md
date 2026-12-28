# Backlog

What is left to work on. Finished work is in [completed.md](completed.md).

- When an item is finished, move it to `completed.md` in the same commit, with the date and a line on how it was done.
- Every update players can notice also adds a file to [`changelog/`](../changelog/README.md) in the same commit.
- Bugs and niggles found in passing go in straight away under *Bugs and niggles*, with when and how they were found, so they are not lost.
- Barry gave the go-ahead for everything listed here on 27 December 2026. Ask before building a game that is not on the list.

## Bugs and niggles

The [24 December review](rules-review-2026-12-24.md) covered 96 games. The [fixes and trial results](backlog-handoff.md) include the new 249th configuration. Add new bugs here with the date and reproduction steps.

- [ ] **Passing one screen round** (2026-12-28): some games draw only the near seat's own cards, and in pass and play the near seat is always the first player's, so the others can't see theirs. Seen and fixed in Landfall. From their drawing code, Branch Lines, Blackthorn Manor, Face Facts, Sneezing Dragons and Whispers may do the same: play each in pass and play with three players, and look at the second player's turn. The fix is the `Viewer` line in `BoardSceneState.cs`.

## Improvements

- [ ] **Game review: position in the piece games** — Chess, Xiangqi, Janggi, Shogi, Draughts and the other capturing games are weighed on pieces alone, so a move that only weakens the position (a broken king's shelter, a bad pawn structure) isn't mentioned. Each would need its own judge of position, checked against a strong engine.
- [ ] **Game review for the games it still skips** — Go and Amazons aren't reviewed at all (scored at the end, or too many moves to look through). Amazons was tried on 28 December 2026: an exact search names a mistake in one game of four, so it needs a judge of territory. Highstead, Bao and Omweso get only missed wins and blunders.
- [ ] **Four-suit Spider** — Medium wins about one deal in eight (504 of 4,000 on deals 30001–34000). What didn't help enough: twice the search (8 of 60), and on 28 December 2026 tuning every weight of its judgement by trial (532 of the same 4,000, no more than chance). Weighing cards that lie in the wrong place made it worse. Its look-ahead is about five times faster since then, so the next step would be to use that time to try several guesses at the row about to be dealt.
- [ ] **First playtest.** Give new players three tasks without coaching. Find a short game for three, learn the first turn, then switch games and recover the first one. Record where they hesitate, whether the first move succeeds and whether they choose another round. Use that feedback to revisit the ranking.

## Rules left out, to add later

**Standing rule (Barry, 2026-12-20): whenever a game is built or changed with a rule left out or simplified, add a line here in the same commit**, and say so in the game's help.

- [ ] **The Magpie's Table** (blackjack on the handheld): splitting pairs, and insurance against the dealer's ace.
- [ ] **Kalik**. Teams of four or five, if the site supports more seats than six.
- [ ] **Truco**. Add Uruguay's game for three. In Truco Paulista, let partners look at each other's cards before they answer. In Truco Mineiro, add sending back the first cards dealt, cards played face down, and Truco as a bet on a single trick.
- [ ] **Mus**. Encaje sessions to an agreed number of losses, usually five to ten.
- [ ] **Orchard Echo**: clues outside the built-in dictionary.
- [ ] **Firebreak** (2026-12-28). By design, each reveal resolves the whole flare chain before anyone can play another event.
- [ ] **Belot**: the Serbian habits where they differ from the Croatian ones (looked for on 23 December 2026: no reliable written source found). No Croatian source was found for scoring kontra either, so it follows the Bulgarian way: check it with a player.
- [ ] **Botifarra**: the duplicate scoring of championships, where several tables play the same hands.
- [ ] **Pi deng** for three players: our source says it exists, but not how the cards are dealt.
- [ ] **Kwin**: playing for a stake, as the source describes it (ours counts hands won); a hand is void after four reshuffles, which is the app's choice.
- [ ] **Konter a Matt**: losing the hand for a wrong card (the computer allows only legal cards).
- [ ] **Timberstack**: a full rigid-body physics model (tipping, bouncing, straightening a block by hand); online, the steady-hand pushes are trusted from the player's browser.
- [ ] **Senterej**: the werera with both sides moving at the same moment (today turns of up to three moves).
- [ ] **Shax**: whether men in a line are safe from capture wasn't stated in the sources found, so it follows Nine Men's Morris: check it with a player.
- [ ] **Zole**: what small zole pays (6 or 7), and forgetting the pools left after the last deal, are the app's choices, as sources differ or say nothing.
- [ ] **Five Hundred**: blind misère: no written source found on 27 December 2026.
- [ ] **Casino**: at most three builds lie on the table at a time, of five cards each. No full rules for Suipi's builds were found, so it uses Casino's.
- [ ] **Durak**: with three or more players the first one out counts as the winner, and a trump may be shown once a round: both are the app's choices.
- [ ] **Murlan**: two or three players: the source found is for four only.
- [ ] **Tiến lên**: the northern rules (looked for on 27 December 2026: no reliable written source found). 3, 2 and 1 points are the app's choice; at the table the loser pays the others.
- [ ] **Hanahuda**. Hard with four players still deals without cutting and keeps its hand. Cutting and trading won 198 of 400 partnership games against the old policy (28 December 2026, seeds 1–200 with seats swapped). Easy keeps the old policy throughout.
- [ ] **Wordweave**: word lists in other languages.
- [ ] **Picnic**: tables of seven and eight, as the whole site stops at six players. With two to five players one pack lasts all three rounds, where the party set shuffles afresh each round.
- [ ] **Sho**: six players, and the names and calls for the numbers. The page on yam couldn't be read on 27 December 2026, and Wikipedia has neither.
- [ ] **Anywoli**: a player with no seeds misses a turn, and repeated positions end the game. Both are the app's choice, as the source doesn't say.
- [ ] **Dala**: the source leaves open what two threes in one move take; the app takes one piece.
- [ ] **Remi pe tablă**: Hard won 627/1,200 against Medium (one deal, seeds 1000–1599, both seats). A trial counting live draws won 637 with two draws, too close to justify a change.
- [ ] **Last Marble Standing**: the original's rule that only the slide just pushed stays put (ours rests the last three, as games didn't end otherwise).
- [ ] **The Penny Drops**: in the original a turn need not drop anything (ours must when it can, as games didn't end otherwise).
- [ ] **Face Facts**: typing questions of your own.
- [ ] **Mind the Teeth** and **Grumpy Donkey**: online, the steady-hand results are trusted from the player's browser.
- [ ] **Rattletrap**: the original's board of squares with a die, building one set machine piece by piece, and being out once caught, were left out on purpose. The aim is trusted from the player's browser online.
- [ ] **Market Town**: showing or hiding the Watchdog by choice (it always guards), holding coins back, and more cards in the manner of the later sets (six are in the third market).

Not listed above: the move limits many games use so that a game always ends (for example "50 moves without a capture is a draw"). These are additions rather than skipped rules, and each game's help marks them as the app's rule.

## World map and timeline

The aim (Barry, 2026-12-20): a world map with at least one game in every country, then a timeline of when each game was made or first recorded. Both views are built; what is left is the data and the games.

- [ ] **Dates still to research:** 43 entries have no recorded year, so they sit in the undated group at the end. Searched on 27 December 2026 without a reliable first record: Janggi, Shatar, Mū Tōrere, Morabaraba, Sueca, Briscola (its French parent Brusquembille has rules from 1718), Pyramid, Bulls and Cows. Looked for again on 28 December 2026, without a first record: Nard, Plakoto and Fevga, Songo, Igisoro, Owela, Tsoro, Shax, Yoté, Zamma, Truco, Tarneeb, Tiến lên and Okey. Sources describe some of them in the 1900s (Owela 1907, Shax 1931, Yoté 1955, Tsoro 1964), but call them older. La Loubère (1691) says only that chess was played in Siam "after our and the Chinese way", which needn't be Makruk. Leads: Krönlein (1855) for Owela, Drake-Brockman (1912) for Shax, Culin (1894) for ohvalhu. Fill in `Year` in `GameOrigins` and the source in `GameSources.Dates`.

## Countries whose game could be better

A game counts for every country where it is traditionally played (Barry's choice). Where the rules are uncertain, the history page says how sure we are and why (Barry, 28 December 2026). Sources, rules, gaps and suggestions for each: [nine-countries.md](nine-countries.md).

- [ ] **Solomon Islands**: counted for Lafo through Tikopia's *tupe*. Rolf Kuschel's "Games on a Polynesian Outlier Island" (*Journal of the Polynesian Society* 84, 1975) describes Bellona's games in full, but neither bellona.dk nor the journal's site could be reached; a game of its own could come from there.

## Modern and popular games

Every game on this list is built; new ideas go here. Our own versions borrow only the way of playing. Names, art, characters and look can't be used freely, so each gets its own name and look. Open-source versions of some exist, often under the GPL, so they are a reference for rules, not code to copy.

## Handhelds

Barry, 28 December 2026: our own versions of the old Game & Watch pocket games, "ideally all of them", and later the same day, asked whether new games in the old style would do or whether there should be one for each original: "The originals ideally". So the aim is one game of ours for every original. Each is an original game that gives the same kind of play, with its own name, characters, art, sounds, layout and levels, never a copy. How they are made: [handhelds.md](handhelds.md).

The lists are the different games of the series (1980 to 1991); re-releases are left out. The notes on how one plays are from Wikipedia's list; check them before designing, above all those marked with a question mark. Low Tide, Seal of Approval, Rainbow's End and Exact Change are extras that answer to none of them.

One screen:

| | Original | Ours | What kind of play is wanted |
|---|---|---|---|
| ✓ | Ball (1980) | **Hot Potatoes** |  |
| ✓ | Flagman (1980) | **Octopus Ahoy** |  |
| ✓ | Vermin (1980) | **Cabbage Patrol** |  |
| ✓ | Fire (1980) | **Flying Lessons** |  |
| ✓ | Judge (1980) | **Pie Noon** |  |
| ✓ | Manhole (1981) | **Beaver Bridge** |  |
| ✓ | Helmet (1981) | **Mind the Cat** |  |
| ✓ | Lion (1981) | **Goats to Bed** |  |
| ✓ | Parachute (1981) | **Dandelion Drop** |  |
| ✓ | Octopus (1981) | **Honey Heist** |  |
|   | Popeye (1981) | none yet | catch what is thrown, dodge the punches |
| ✓ | Chef (1981) | **Short Order** |  |
| ✓ | Egg (1981) | **Windfall** |  |
| ✓ | Turtle Bridge (1982) | **Hippo Post** |  |
| ✓ | Fire Attack (1982) | **Jam Raid** |  |
| ✓ | Snoopy Tennis (1982) | **Snow Business** |  |
| ✓ | Donkey Kong Jr. (1982) | **Free Range** |  |
| ✓ | Mario's Cement Factory (1983) | **Spill the Beans** |  |
| ✓ | Tropical Fish (1985) | **Flea Circus** |  |
| ✓ | Mario the Juggler (1991) | **Cups and Sorcery** |  |

Two screens:

| | Original | Ours | What kind of play is wanted |
|---|---|---|---|
| ✓ | Oil Panic (1982) | **Drip Drip Duck** |  |
| ✓ | Donkey Kong (1982) | **Odd Socks** |  |
| ✓ | Mickey & Donald (1982) | **Hose There?** |  |
| ✓ | Green House (1982) | **Kettle's On** |  |
|   | Donkey Kong II (1983) | none yet | keys and chains (?) |
| ✓ | Mario Bros. (1983) | **Piece of Cake** |  |
| ✓ | Rain Shower (1983) | **Forty Winks** |  |
| ✓ | Lifeboat (1983) | **Popcorn Night** |  |
| ✓ | Pinball (1983) | **Acorn Alley** |  |
| ✓ | Black Jack (1985) | **The Magpie's Table** | traditional blackjack |
| ✓ | Squish (1986) | **Shelf Life** |  |
| ✓ | Bomb Sweeper (1987) | **Let Sleeping Bears Lie** |  |
| ✓ | Safebuster (1988) | **Bill Collector** |  |
| ✓ | Gold Cliff (1988) | **Cheese O'Clock** |  |
|   | Zelda (1989) | none yet | fight through a dungeon (?) |

Colour screens

| | Original | Ours | What kind of play is wanted |
|---|---|---|---|
| ✓ | Spitball Sparky (1984) | **Thar She Blows** | |
| ✓ | Crab Grab (1984) | **Wild Goose Chase** | |

Table tops, panoramas and two-player sets, none with a match yet:

- [ ] **Snoopy** (1983): bat away the notes
- [ ] **Popeye** (1983): a boxing match on the quay
- [ ] **Mario's Bombs Away** (1983): carry the bombs past the flames
- [ ] **Mickey Mouse**, also **Donkey Kong Circus** (1984): juggle on a ball and dodge the torches
- [ ] **Boxing** (1984): two players
- [ ] **Donkey Kong 3** (1984): two players (?)
- [ ] **Donkey Kong Hockey** (1984): two players
- [ ] **Super Mario Bros.** (1986): run and jump
- [ ] **Climber** (1986): leap up a tower of platforms
- [ ] **Balloon Fight** (1986): float and burst (?)

## Tabletops

Barry, 28 December 2026: the tabletop electronic games of the same years, "such as scramble and space invaders", with the glowing displays. Lantern Deep (a scrolling dive) and Frost Watch (a fixed shooter) are made, and Barry asked for more the same evening, wishing for accurate reproductions. We don't copy the old games; we make original ones for the same kinds of play. Each is to be a new game of our own for this kind of machine, with its own name, characters, look and levels, not a copy of one. How they are made: [handhelds.md](handhelds.md). The well-known machines of the time, and the kind of game each points to (check those with a question mark):

- [ ] **Puck Monster** (1982): a maze with chasers in it
- [ ] **Tron** (1982): several short contests in one machine
- [ ] **Caveman** (about 1982): guarding a nest (?)
- [ ] **Firefox F-7** (1983): flying seen from the cockpit
- [ ] **Zaxxon** (1983): a scrolling shooter with height
- [ ] **Crazy Kong** (about 1982): climbing and jumping (?)
- [ ] **Defender** (about 1982): scrolling both ways, and rescues (?)
- [ ] **Amidar** (about 1982): painting round boxes (?)
- [ ] **Gunfighter** (1980): a duel for two players (?)
- [ ] **Demon Driver** (1978): driving; mechanical rather than electronic

## Vectrex

Barry, 28 December 2026: "Add vectrex games to the backlog". Listed only; nothing is to be built until Barry asks. The Vectrex (1982 to 1984) was a console with a tall black screen of its own that drew in glowing lines. We would make original games for that kind of machine, each with its own name, characters, art, look, levels and sounds, not copies.

What it needs first: a display that draws bright lines with a glow and a slight fade behind anything that moves, a tall picture (about 3 wide by 4 high), a see-through coloured overlay for each game, a small joystick that can be pushed part of the way, and four buttons in a row.

The console's games, from Wikipedia's list, as a guide to the kinds of play. Look up how one plays before designing its counterpart:

- [ ] 1982: Armor Attack, Berzerk, Blitz!, Clean Sweep, Cosmic Chasm, Hyperchase, Mine Storm (built into the console), Rip Off, Scramble, Solar Quest, Space Wars, Star Trek: The Motion Picture, Starhawk
- [ ] 1983: Bedlam, Fortress of Narzod, Heads Up, Polar Rescue, Pole Position, Spike, Spinball, Star Castle, Web Wars
- [ ] With a light pen: Art Master (1983), AnimAction and Melody Master (1984). A finger or the mouse could stand in for the pen
- [ ] With 3D glasses: 3D MineStorm (1983), 3D Crazy Coaster and 3D Narrow Escape (1984)
