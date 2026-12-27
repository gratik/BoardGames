# Backlog

What is left to work on. Finished work is in [completed.md](completed.md).

- When an item is finished, move it to `completed.md` in the same commit, with the date and a line on how it was done.
- Every update players can notice also adds a file to [`changelog/`](../changelog/README.md) in the same commit.
- Bugs and niggles found in passing go in straight away under *Bugs and niggles*, with when and how they were found, so they are not lost.
- New games: Barry gave the go-ahead for the ones listed here on 24 December 2026. Ask before building anything new.

## Bugs and niggles

- [ ] **Timing tests** (2026-12-27). During Truco review, run the full unit suite on a busy PC to reproduce slow moves in Camelot (Hard, 8.1 seconds) and Threeways (Hard, 5.5 seconds), and a slow Mancala variant 1 game (21 seconds). All three `Quickly` tests passed separately. Check sensitivity to concurrent work.

- [ ] **Turn to Stone** (2026-12-27). The full suite during Firebreak review flagged `EachLevel_BeatsTheOneBelow`. The Truco run also saw 7 wins against a minimum of 8. Check the win thresholds under concurrent test load.

- [ ] **Music style** (2026-12-27). Browser checks for Firebreak exposed a missing BPM. Tilewright, Whispers and Market Town also select `lute`, an instrument without a matching style in `music.js`. Check playback on these tables.

- [ ] **Go timing test** (2026-12-27). During the full Firebreak test run, `Computer_On19x19_AnswersQuickly_InTheMiddleGame` took 5.5 seconds against its five-second limit. It passed in isolation. Check how sensitive this test is to concurrent work.
- [ ] **Move History** (2026-12-27). After the first deal in Firebreak on a phone, the history heading says “1 moves”. Check singular wording after the first move in any game.

The [24 December review](rules-review-2026-12-24.md) covered 96 games. The [fixes and trial results](backlog-handoff.md) include the new 249th configuration. Add new bugs here with the date and reproduction steps.

- [ ] **Unit tests that fail when the PC is busy** (2026-12-27): with other jobs taking all the processors, up to 18 tests fail and then pass when run by themselves. Most have a time limit on a computer player (names ending in `Quickly`). `RoomStorageTests.ARestoredSeat_IsGivenUp_IfItsPlayerNeverComesBack` and `CvcSchedulerTests.Schedule_ExecutesActionAfterDelay` wait for a fixed time. Measure work done, or use a fake clock, instead of real time.

## Improvements

- [ ] **Game review: position in the piece games** — Chess, Xiangqi, Janggi, Shogi, Draughts and the other capturing games are weighed on pieces alone, so a move that only weakens the position (a broken king's shelter, a bad pawn structure) isn't mentioned. Each would need its own judge of position, checked against a strong engine.
- [ ] **Game review for the games it still skips** — Go, Bao, Omweso, Amazons, Yoté, Senterej and Chinese Checkers aren't reviewed at all (scored at the end, several choices to a turn, or more than two players).
- [ ] **A stronger Spider computer** — on eight matched deals, Medium two-suit wins rose from zero to two. Four suits still cleared no runs. Check a larger sample and review how the computer uses empty columns before dealing.
**First playtest.** Give new players three tasks without coaching. Find a short game for three, learn the first turn, then switch games and recover the first one. Record where they hesitate, whether the first move succeeds and whether they choose another round. Use that feedback to revisit the ranking.
- [ ] **8/10 — Hnefatafl balance.** The new attacker improved from 1 to 7 Hard wins in 30 on seed 402. Defenders still win more often. Check further seeds and look for missed containment tactics in both variants.
- [ ] **7/10 — Alquerque draws.** After tuning, 23 of 30 Medium games drew on seed 402. Review endgame cycles and the two choices after 27→20. Only add a defensive puzzle if a missed escape is confirmed.

## Rules left out, to add later

- [ ] **Truco**. Add Flor, a second Real envido, best of three, partner signals, six players, the Uruguayan form with a turned-up *muestra* and Brazilian forms.

- [ ] **Mus**. Add partner signals, four kings, Juego Real and best of three. This table plays one game to 40, offers bets and raises of 2 or 5 (only órdago can raise a stake of 40 or more) and asks the second partner only after a fold.

- [ ] **Firebreak**. Stations are unlimited, with no relocation. Event targets are chosen by the holder between reveals. A flare chain still resolves in one move.
- [ ] **Orchard Echo**: two-player cooperation, clues outside the built-in dictionary, and checking irregular word forms beyond the common endings.

**Standing rule (Barry, 2026-12-20): whenever a game is built or changed with a rule left out or simplified, add a line here in the same commit**, and say so in the game's help.

- [ ] **Belot**: the Serbian habits where they differ from the Croatian ones (looked for on 23 December 2026: no reliable written source found). No Croatian source was found for scoring kontra either, so it follows the Bulgarian way: check it with a player.
- [ ] **Timberstack**: a full rigid-body physics model (tipping, bouncing, straightening a block by hand); online, the steady-hand pushes are trusted from the player's browser.
- [ ] **Senterej**: the werera with both sides moving at the same moment (today turns of up to three moves).
- [ ] **Shax**: whether men in a line are safe from capture wasn't stated in the sources found, so it follows Nine Men's Morris: check it with a player.
- [ ] **Zole**: what small zole pays (6 or 7), and forgetting the pools left after the last deal, are the app's choices, as sources differ or say nothing.
- [ ] **Jass**: Weis are announced automatically, so a player can't keep one quiet.
- [ ] **Five Hundred**: the game for two, and bidding without looking at the hand (blind misère).
- [ ] **Tarok**: the compulsory klop, and a bidder naming a higher game than the one that won the bidding.
- [ ] **Casino**: at most three builds lie on the table at a time, of five cards each. No full rules for Suipi's builds were found, so it uses Casino's.
- [ ] **Durak**: with three or more players the first one out counts as the winner, and a trump may be shown once a round: both are the app's choices.
- [ ] **Zsírozás**: the four calls partners may make to each other when it is the other's turn (beat it, don't beat it, grease it, don't grease it).
- [ ] **Murlan**: two or three players: the source found is for four only.
- [ ] **Tiến lên**: the northern rules (looked for on 27 December 2026: no reliable written source found). 3, 2 and 1 points are the app's choice; at the table the loser pays the others.
- [ ] **Dou Dizhu**: the game for four with two packs, which needs a table that can hold two of the same card.
- [ ] **Hanahuda**: the cut (the cutter takes a few cards, looks at the bottom one and chooses who is dealt to first), and trading one of three cards of a month from the first hand.
- [ ] **Homeworlds**: the good-and-evil game with secret roles for three or more, which needs a rule set of its own that hides something and a win shared by several; five or more players.
- [ ] **Wordweave**: with three or four players, a challenge by anyone and not only the next player; word lists in other languages; the British spellings in Letter Maze too (its saved games store places in the list).
- [ ] **Sneezing Dragons**: the cards of the later expansions.
- [ ] **Picnic**: from the party set: the spoon, the menu and special order cards, the set-collecting riceballs and fruit, and tables of six to eight. One pack lasts all three rounds, where the party set shuffles afresh each round.
- [ ] **Sho**: six players, and the names and calls for the numbers. After killing the other side's last stack the extra throw is always given; some don't.
- [ ] **Anywoli**: a player with no seeds misses a turn, and repeated positions end the game. Both are the app's choice, as the source doesn't say.
- [ ] **Dala**: the source leaves open what two threes in one move take; the app takes one piece.
- [ ] **Okey**: Hard plays no better than Medium in Okey 101 (47% of 120 games).
- [ ] **Remi pe tablă**: in Remi etalat, opening from 45 points and the bonus for the turned-up tile, as one Romanian site has them. Hard plays no better than Medium there (51% of 120 games).
- [ ] **Last Marble Standing**: the original's rule that only the slide just pushed stays put (ours rests the last three, as games didn't end otherwise).
- [ ] **The Penny Drops**: the original's game for two pairs, two sets of pennies each. In the original a turn need not drop anything (ours must when it can, as games didn't end otherwise).
- [ ] **Face Facts**: typing questions of your own.
- [ ] **Mind the Teeth** and **Grumpy Donkey**: online, the steady-hand results are trusted from the player's browser.
- [ ] **Rattletrap**: the original's board of squares with a die, building one set machine piece by piece, and being out once caught, were left out on purpose. The aim is trusted from the player's browser online. The move list and the win tune tell how a run ends a moment before the marble lands.
- [ ] **Market Town**: showing or hiding the Watchdog by choice (it always guards), holding coins back, and the action cards of the later sets.
- [ ] **Branch Lines**: the ferries, tunnels and stations of the later maps.
- [ ] **Landfall**: offers of several kinds of goods at once, offers by the players whose turn it isn't, and the larger island for five and six.

Not listed above: the move limits many games use so that a game always ends (for example "50 moves without a capture is a draw"). These are additions rather than skipped rules, and each game's help marks them as the app's rule.

## World map and timeline

The aim (Barry, 2026-12-20): a world map with at least one game in every country, then a timeline of when each game was made or first recorded. Both views are built; what is left is the data and the games.

- [ ] **Fill the gaps** — 179 of 196 countries have a game, 17 to go ([world-coverage.md](world-coverage.md)). The games are listed in the next two sections.
- [ ] **Dates still to research:** 38 entries have no recorded year, so they sit in the undated group at the end. Searched on 27 December 2026 without a reliable first record: Janggi, Shatar, Mū Tōrere, Morabaraba, Sueca, Briscola (its French parent Brusquembille has rules from 1718), Pyramid, Bulls and Cows. Leads: La Loubère's book on Siam (1691) for Makruk, whose text has not been checked; Richard Jobson (1623) for mancala in West Africa; Skeat (1900) for congkak. Fill in `Year` in `GameOrigins` and the source in `GameSources.Dates`.

## Traditional games

The first batch towards a game in every country (Barry, 2026-12-20): traditional games with their own rules.

Africa

The Middle East

Europe

Asia

## A game for every empty country

A game counts for every country where it is traditionally played (Barry's choice). Countries marked *to confirm* need a source checked before the game is built or the country counted.

Games from the list above, and the countries they would cover:

- [ ] **Truco** for Uruguay and Paraguay. The Uruguayan form with the turned-up *muestra* is still to come.
- [ ] **Konter a Matt** (Luxembourg): the national card game for four in partnerships. 24 cards, the queens of spades, hearts and diamonds always trumps. Full rules on Wikipedia, after wellkomm.lu; pagat.com lists it for Luxembourg.
- [ ] **Papua New Guinea**: D. C. Laycock described three card games (*Oceania* 37, 1966). *Kings* is on games.porg.es, but it has no choices to make; *laki* and today's *kwin* and *bom* still need rules.
- [ ] **Laos**: *pi deng* (red cards), a fishing game to 105 points. One family's rules found (klaxonklaxoff.github.io/pi-deng.html); a second source is needed.
- [ ] **Chad**: pagat.com names five card games (Arbatchar, Bassara, Challate, Konkane 10, Koss) but has no rules for them. No source found that Dara is played there.
- [ ] **Libya, Fiji, Timor-Leste**: searched on 27 December 2026 without finding rules tied to the country.

New games (Laos still needs one: Ouk Chatrang covers Cambodia only):

- [ ] **Timor-Leste**: no source found that Sueca is played there; still to research.
- [ ] **Monaco**: no source found for Briscola there; still to research.

Still to research (no well-recorded traditional game found yet):

- [ ] Libya (no source found that Tâb is played there)
- [ ] Luxembourg (leads: the card games Kujong and Konter a Matt)
- [ ] Fiji, Papua New Guinea, Solomon Islands, Vanuatu, Kiribati, Tuvalu, Nauru, Micronesia, Marshall Islands

## Modern games

Free to play, using the inventors' own names:


Well-known modern ways of playing, under our own names and looks (only the way of playing is borrowed):



## Our own versions of popular modern games

Barry asked for open-source or derived versions of popular games. Game rules can be used freely; names, art, characters and look can't, so each gets its own name and look. Open-source versions exist for some (noted), but they're in other languages and licences (often GPL), so they're a reference for rules, not code to copy. Already in the app, so left out: Monopoly (The Landlord's Game), The Game of Life (Swings and Roundabouts), Jenga (Timberstack), Sorry! (Knockabout), Yahtzee (Yacht), Stratego (L'Attaque), Carcassonne (Shires), Boggle (Letter Maze), Battleship, Connect Four, Othello, Mastermind (Code Breaker), Guess Who (Face Facts), Quoridor (Hedgerow), Quarto (Fourfold), Abalone (Overboard), Ataxx (Outbreak).

