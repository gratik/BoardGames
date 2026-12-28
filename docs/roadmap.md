# Backlog

What is left to work on. Finished work is in [completed.md](completed.md).

- When an item is finished, move it to `completed.md` in the same commit, with the date and a line on how it was done.
- Every update players can notice also adds a file to [`changelog/`](../changelog/README.md) in the same commit.
- Bugs and niggles found in passing go in straight away under *Bugs and niggles*, with when and how they were found, so they are not lost.
- Barry gave the go-ahead for everything listed here on 27 December 2026. Ask before building a game that is not on the list. On 28 December 2026 Barry asked for work to stop once the pieces under way were live, so ask before starting on anything here.

## Bugs and niggles

The [24 December review](rules-review-2026-12-24.md) covered 96 games. The [fixes and trial results](backlog-handoff.md) include the new 249th configuration. Add new bugs here with the date and reproduction steps.

- [ ] **Homeworlds, Hard against Hard for two** (found 28 December 2026, after the fix for games that wander): two trial games, one in each of the first two rule sets (rules seed 3), were still going after about 1,200 moves, when the trial stopped. Not looked into: they may end later. Hard against Medium and Medium against Medium do end.
- [ ] **Online, a watcher who reloads the page** drops out of the room and has to open the invite link again (seen on 28 December 2026 in several games). Players come back to their seats.
- [ ] **Kalik, name plates** overlap when beans lie close together near the hole (seen on 28 December 2026 with five players).

## Improvements

- [ ] **Game review: position in the piece games** — Chess, Xiangqi, Janggi, Shogi, Draughts and the other capturing games are weighed on pieces alone, so a move that only weakens the position (a broken king's shelter, a bad pawn structure) isn't mentioned. Each would need its own judge of position, checked against a strong engine.
- [ ] **Game review for the games it still skips** — Go and Amazons aren't reviewed at all (scored at the end, or too many moves to look through), nor Chinese Checkers with more than two players. Amazons was tried on 28 December 2026: an exact search names a mistake in one game of four, so it needs a judge of territory. Highstead, Bao and Omweso get only missed wins and blunders.
- [ ] **7/10 — Alquerque draws** (2026-12-28). Check endings with four or more pieces, especially three against two. Of 200 games per level, 92 Medium and 118 Hard still drew. Every remaining two-against-one draw was level under best play throughout the final 50 moves. Neither reply to 27→20 showed a missed escape.
- [ ] **Four-suit Spider** — Medium wins about one deal in eight (504 of 4,000 on deals 30001–34000). What didn't help enough: twice the search (8 of 60), and on 28 December 2026 tuning every weight of its judgement by trial (532 of the same 4,000, no more than chance). Weighing cards that lie in the wrong place made it worse. Its look-ahead is about five times faster since then, so the next step would be to use that time to try several guesses at the row about to be dealt.
- [ ] **First playtest.** Give new players three tasks without coaching. Find a short game for three, learn the first turn, then switch games and recover the first one. Record where they hesitate, whether the first move succeeds and whether they choose another round. Use that feedback to revisit the ranking.

## Rules left out, to add later

**Standing rule (Barry, 2026-12-20): whenever a game is built or changed with a rule left out or simplified, add a line here in the same commit**, and say so in the game's help.

- [ ] **Tika**. Add the Santa Maria string for extra force and throwing from the foot.
- [ ] **Kalik**. Add the standing model with three beans on edge, the square model, two against two, larger teams and counting several victories.
- [ ] **Truco**. Add betting on Flor and Envido together, the Uruguayan form with a turned-up *muestra* and Brazilian forms.
- [ ] **Mus**. Encaje for three or five and a partner raising after a see.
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
- [ ] **Homeworlds**: five or more players.
- [ ] **Wordweave**: word lists in other languages.
- [ ] **Picnic**: tables of seven and eight, as the whole site stops at six players. With two to five players one pack lasts all three rounds, where the party set shuffles afresh each round.
- [ ] **Sho**: six players, and the names and calls for the numbers. The page on yam couldn't be read on 27 December 2026, and Wikipedia has neither.
- [ ] **Anywoli**: a player with no seeds misses a turn, and repeated positions end the game. Both are the app's choice, as the source doesn't say.
- [ ] **Dala**: the source leaves open what two threes in one move take; the app takes one piece.
- [ ] **Remi pe tablă**: Hard won 627/1,200 against Medium (one deal, seeds 1000–1599, both seats). A trial counting live draws won 637 with two draws, too close to justify a change.
- [ ] **Last Marble Standing**: the original's rule that only the slide just pushed stays put (ours rests the last three, as games didn't end otherwise).
- [ ] **The Penny Drops**: the original's game for two pairs, two sets of pennies each. In the original a turn need not drop anything (ours must when it can, as games didn't end otherwise).
- [ ] **Face Facts**: typing questions of your own.
- [ ] **Mind the Teeth** and **Grumpy Donkey**: online, the steady-hand results are trusted from the player's browser.
- [ ] **Rattletrap**: the original's board of squares with a die, building one set machine piece by piece, and being out once caught, were left out on purpose. The aim is trusted from the player's browser online.
- [ ] **Market Town**: showing or hiding the Watchdog by choice (it always guards), holding coins back, and the action cards of the later sets.
- [ ] **Landfall**: the others can make offers only when they are asked, not at any moment of someone's turn, and the larger island always has open trading.

Not listed above: the move limits many games use so that a game always ends (for example "50 moves without a capture is a draw"). These are additions rather than skipped rules, and each game's help marks them as the app's rule.

## World map and timeline

The aim (Barry, 2026-12-20): a world map with at least one game in every country, then a timeline of when each game was made or first recorded. Both views are built; what is left is the data and the games.

- [ ] **Fill the gaps** — 195 of 196 countries have a game, 1 to go ([world-coverage.md](world-coverage.md)). What is known about each is in the next section.
- [ ] **Coverage checks**. Detect stale counts when origins change. Before Kalik the generated list missed one game for Spain and one country by origin.
- [ ] **Dates still to research:** 43 entries have no recorded year, so they sit in the undated group at the end. Searched on 27 December 2026 without a reliable first record: Janggi, Shatar, Mū Tōrere, Morabaraba, Sueca, Briscola (its French parent Brusquembille has rules from 1718), Pyramid, Bulls and Cows. Leads: La Loubère's book on Siam (1691) for Makruk, whose text has not been checked; Richard Jobson (1623) for mancala in West Africa; Skeat (1900) for congkak. Fill in `Year` in `GameOrigins` and the source in `GameSources.Dates`.

## The last country without a game

A game counts for every country where it is traditionally played (Barry's choice). Where the rules are uncertain, the history page says how sure we are and why (Barry, 28 December 2026). Sources, rules, gaps and suggestions for each: [nine-countries.md](nine-countries.md).

- [ ] **Monaco**: Trente et quarante, if Barry is happy with a casino game.
- [ ] **Solomon Islands**: counted for Lafo through Tikopia's *tupe*. Rolf Kuschel's "Games on a Polynesian Outlier Island" (*Journal of the Polynesian Society* 84, 1975) describes Bellona's games in full, but neither bellona.dk nor the journal's site could be reached; a game of its own could come from there.

## Modern and popular games

Every game on this list is built; new ideas go here. Our own versions borrow only the way of playing. Names, art, characters and look can't be used freely, so each gets its own name and look. Open-source versions of some exist, often under the GPL, so they are a reference for rules, not code to copy.
