# Backlog

What is left to work on. Finished work is in [completed.md](completed.md).

- When an item is finished, move it to `completed.md` in the same commit, with the date and a line on how it was done.
- Every update players can notice also adds a file to [`changelog/`](../changelog/README.md) in the same commit.
- Bugs and niggles found in passing go in straight away under *Bugs and niggles*, with when and how they were found, so they are not lost.
- Barry gave the go-ahead for everything listed here on 27 December 2026. Ask before building a game that is not on the list.

## Bugs and niggles

- [ ] **A pale strip behind the grass** (2026-12-27, seen while drawing Kwin). In games with a grass floor and a light `fog` colour (Hedgerow, Swings and Roundabouts, Under the Log, Snakes and Ladders, Rainbow Trail, Mū Tōrere, Smallholding) a blue-grey band lies between the grass and the scene. A green fog, as Kwin has, closes it; their preview pictures need drawing again.
- [ ] **Turn to Stone: a strength test that depends on the PC's speed** (2026-12-27). On a busy PC `EachLevel_BeatsTheOneBelow` once saw Hard win 7 of 12 games where it asks for 8. The computers get a fixed time to think, so a busy PC makes Hard weaker. Limit the thinking by positions looked at in this test, not by time.

The [24 December review](rules-review-2026-12-24.md) covered 96 games. The [fixes and trial results](backlog-handoff.md) include the new 249th configuration. Add new bugs here with the date and reproduction steps.

## Improvements

- [ ] **Game review: position in the piece games** — Chess, Xiangqi, Janggi, Shogi, Draughts and the other capturing games are weighed on pieces alone, so a move that only weakens the position (a broken king's shelter, a bad pawn structure) isn't mentioned. Each would need its own judge of position, checked against a strong engine.
- [ ] **Game review for the games it still skips** — Go, Bao, Omweso, Amazons, Yoté, Senterej and Chinese Checkers aren't reviewed at all (scored at the end, several choices to a turn, or more than two players).
- [ ] **Four-suit Spider** — Medium cleared eight runs on deals 101–120, up from none, but all eight came on one deal. Check more deals and look for ways to uncover the last hidden cards.
- [ ] **7/10 — Alquerque draws.** After tuning, 23 of 30 Medium games drew on seed 402. Review endgame cycles and the two choices after 27→20. Only add a defensive puzzle if a missed escape is confirmed.
- [ ] **First playtest.** Give new players three tasks without coaching. Find a short game for three, learn the first turn, then switch games and recover the first one. Record where they hesitate, whether the first move succeeds and whether they choose another round. Use that feedback to revisit the ranking.

## Rules left out, to add later

**Standing rule (Barry, 2026-12-20): whenever a game is built or changed with a rule left out or simplified, add a line here in the same commit**, and say so in the game's help.

- [ ] **Kharbga**. Add the exchange, by agreement, of one stone for two of the other side's. Its steps are on kharbga.com.
<<<<<<< HEAD
- [ ] **Truco**. Add Flor, a second Real envido, best of three, partner signals, six players, the Uruguayan form with a turned-up *muestra* and Brazilian forms.
- [ ] **Mus**. Partner signals, ten kings, games for three, five or six players and letting a partner raise after a see without adding a confirmation to every bet.
=======
- [ ] **Truco**. Add a second Real envido, best of three, partner signals, six players, asking for a Flor someone kept quiet, betting on Flor and Envido together, the Uruguayan form with a turned-up *muestra* and Brazilian forms.
- [ ] **Mus**. Add partner signals, four kings, Juego Real and best of three. This table plays one game to 40, offers bets and raises of 2 or 5 (only órdago can raise a stake of 40 or more) and asks the second partner only after a fold.
>>>>>>> origin/claude/truco-flor
- [ ] **Firebreak**. Stations are unlimited, with no relocation. Event targets are chosen by the holder between reveals. A flare chain still resolves in one move.
- [ ] **Orchard Echo**: two-player cooperation, clues outside the built-in dictionary, and checking irregular word forms beyond the common endings.
- [ ] **Belot**: the Serbian habits where they differ from the Croatian ones (looked for on 23 December 2026: no reliable written source found). No Croatian source was found for scoring kontra either, so it follows the Bulgarian way: check it with a player.
- [ ] **Kwin**: playing for a stake, as the source describes it (ours counts hands won); a hand is void after four reshuffles, which is the app's choice.
- [ ] **Konter a Matt**: carrying the points of a 20–20 hand over to the next one, instead of adding lines, and losing the hand for a wrong card (the computer allows only legal cards).
- [ ] **Timberstack**: a full rigid-body physics model (tipping, bouncing, straightening a block by hand); online, the steady-hand pushes are trusted from the player's browser.
- [ ] **Senterej**: the werera with both sides moving at the same moment (today turns of up to three moves).
- [ ] **Shax**: whether men in a line are safe from capture wasn't stated in the sources found, so it follows Nine Men's Morris: check it with a player.
- [ ] **Zole**: what small zole pays (6 or 7), and forgetting the pools left after the last deal, are the app's choices, as sources differ or say nothing.
- [ ] **Jass**: Weis are announced automatically, so a player can't keep one quiet.
- [ ] **Five Hundred**: blind misère: no written source found on 27 December 2026.
- [ ] **Casino**: at most three builds lie on the table at a time, of five cards each. No full rules for Suipi's builds were found, so it uses Casino's.
- [ ] **Durak**: with three or more players the first one out counts as the winner, and a trump may be shown once a round: both are the app's choices.
- [ ] **Murlan**: two or three players: the source found is for four only.
- [ ] **Tiến lên**: the northern rules (looked for on 27 December 2026: no reliable written source found). 3, 2 and 1 points are the app's choice; at the table the loser pays the others.
- [ ] **Dou Dizhu**: the game for four with two packs, which needs a table that can hold two of the same card.
- [ ] **Hanahuda**: the cut (the cutter takes a few cards, looks at the bottom one and chooses who is dealt to first), and trading one of three cards of a month from the first hand.
- [ ] **Homeworlds**: the good-and-evil game with secret roles for three or more, which needs a rule set of its own that hides something and a win shared by several; five or more players.
- [ ] **Wordweave**: with three or four players, a challenge by anyone and not only the next player; word lists in other languages; the British spellings in Letter Maze too (its saved games store places in the list).
- [ ] **Picnic**: from the party set: the spoon, the menu and special order cards, the set-collecting riceballs and fruit, and tables of six to eight. One pack lasts all three rounds, where the party set shuffles afresh each round.
- [ ] **Sho**: six players, and the names and calls for the numbers. After killing the other side's last stack the extra throw is always given; some don't.
- [ ] **Anywoli**: a player with no seeds misses a turn, and repeated positions end the game. Both are the app's choice, as the source doesn't say.
- [ ] **Dala**: the source leaves open what two threes in one move take; the app takes one piece.
- [ ] **Remi pe tablă**: in Remi etalat, opening from 45 points and the bonus for the turned-up tile, as one Romanian site has them. Hard won 627/1,200 against Medium (one deal, seeds 1000–1599, both seats). A trial counting live draws won 637 with two draws, too close to justify a change.
- [ ] **Last Marble Standing**: the original's rule that only the slide just pushed stays put (ours rests the last three, as games didn't end otherwise).
- [ ] **The Penny Drops**: the original's game for two pairs, two sets of pennies each. In the original a turn need not drop anything (ours must when it can, as games didn't end otherwise).
- [ ] **Face Facts**: typing questions of your own.
- [ ] **Mind the Teeth** and **Grumpy Donkey**: online, the steady-hand results are trusted from the player's browser.
- [ ] **Rattletrap**: the original's board of squares with a die, building one set machine piece by piece, and being out once caught, were left out on purpose. The aim is trusted from the player's browser online. The move list and the win tune tell how a run ends a moment before the marble lands.
- [ ] **Market Town**: showing or hiding the Watchdog by choice (it always guards), holding coins back, and the action cards of the later sets.
- [ ] **Landfall**: the others can make offers only when they are asked, not at any moment of someone's turn, and the larger island always has open trading.

Not listed above: the move limits many games use so that a game always ends (for example "50 moves without a capture is a draw"). These are additions rather than skipped rules, and each game's help marks them as the app's rule.

## World map and timeline

The aim (Barry, 2026-12-20): a world map with at least one game in every country, then a timeline of when each game was made or first recorded. Both views are built; what is left is the data and the games.

- [ ] **Fill the gaps** — 186 of 196 countries have a game, 10 to go ([world-coverage.md](world-coverage.md)). What is known about each is in the next section.
- [ ] **Dates still to research:** 43 entries have no recorded year, so they sit in the undated group at the end. Searched on 27 December 2026 without a reliable first record: Janggi, Shatar, Mū Tōrere, Morabaraba, Sueca, Briscola (its French parent Brusquembille has rules from 1718), Pyramid, Bulls and Cows. Leads: La Loubère's book on Siam (1691) for Makruk, whose text has not been checked; Richard Jobson (1623) for mancala in West Africa; Skeat (1900) for congkak. Fill in `Year` in `GameOrigins` and the source in `GameSources.Dates`.

## The 10 countries still without a game

A game counts for every country where it is traditionally played (Barry's choice). A source is needed before a game is built or a country counted.

Leads to follow:

- [ ] **Laos**: *pi deng* (red cards), a fishing game to 105 points. One family's rules found (klaxonklaxoff.github.io/pi-deng.html); a second source is needed. Ouk Chatrang covers Cambodia only.
- [ ] **Chad**: pagat.com names five card games (Arbatchar, Bassara, Challate, Konkane 10, Koss) but has no rules for them. No source found that Dara is played there.

Searched on 27 December 2026 without finding a game with rules that is tied to the country:

- [ ] **Timor-Leste**: *kalik*, shooting beans at a hole or at standing beans, is described by a study for the National University and GIZ (2021) and at traditionalsports.org, but how hits score differs between its five forms and isn't written down in full. None found for Sueca.
- [ ] **Monaco**: the Comité des Traditions names only the *pignata*, a pot broken blindfold. No source for Briscola, morra or another game.
- [ ] **Kiribati**: only the ball game *oreano*. Grimble's and Koch's books on the Gilbert Islands aren't online.
- [ ] **Vanuatu**: sand drawing is an art, not a game with a winner. Nothing on *lafo* or bean games in Futuna, Aniwa or Tanna.
- [ ] **Micronesia, Marshall Islands, Nauru**: only sports and children's chasing games. Pollex has no disc game for Nukuoro or Kapingamarangi.
- [ ] **Solomon Islands**: counted for Lafo through Tikopia's *tupe*. Rolf Kuschel's "Games on a Polynesian Outlier Island" (*Journal of the Polynesian Society* 84, 1975) describes Bellona's games in full, but neither bellona.dk nor the journal's site could be reached; a game of its own could come from there.

## Modern and popular games

Every game on this list is built; new ideas go here. Our own versions borrow only the way of playing. Names, art, characters and look can't be used freely, so each gets its own name and look. Open-source versions of some exist, often under the GPL, so they are a reference for rules, not code to copy.
