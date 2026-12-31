# Backlog

What is left to work on. Finished work is in [completed.md](completed.md).

- When an item is finished, move it to `completed.md` in the same commit, with the date and a line on how it was done.
- Every update players can notice also adds a file to [`changelog/`](../changelog/README.md) in the same commit.
- Bugs and niggles found in passing go in straight away under *Bugs and niggles*, with when and how they were found, so they are not lost.
- Standing rule (2026-12-29): every backlog item (including improvements and pending games) must have a GitHub issue; roadmap entries must include the issue number.
- Barry gave the go-ahead for everything listed here on 27 December 2026. Ask before building a game that is not on the list.

## Bugs and niggles

The [24 December review](rules-review-2026-12-24.md) covered 96 games. The [fixes and trial results](backlog-handoff.md) include the new 249th configuration. Add new bugs here with the date and reproduction steps.


## Improvements

- [ ] [#48](https://github.com/gratik/BoardGames/issues/48) **Four-suit Spider** — Medium wins about one deal in eight (504 of 4,000 on deals 30001–34000). What didn't help enough: twice the search (8 of 60), and on 28 December 2026 tuning every weight of its judgement by trial (532 of the same 4,000, no more than chance). Weighing cards that lie in the wrong place made it worse. A paired Medium trial on four-suit deals 600–679 on 30 December rejected doubling the completed-run reward from 400 to 800 (wins 15 → 14, runs 142 → 138). On 31 December 2026 a paired 400-deal trial (`600–999`) tested a common-random-numbers 6-sample pre-deal rollout (no hidden-card peeking) and rejected it: wins fell from 54 to 48 and runs cleared from 516 to 464 (experiment reverted).
- [ ] [#49](https://github.com/gratik/BoardGames/issues/49) **First playtest.** Give new players three tasks without coaching. Find a short game for three, learn the first turn, then switch games and recover the first one. Record where they hesitate, whether the first move succeeds and whether they choose another round. Use that feedback to revisit the ranking. Printable facilitator sheet: [playtest-sheet.md](playtest-sheet.md).
- All 54 suite polish, security, SEO/PWA, Command Palette, Arcade Cabinet, UI/accessibility, 3D PBR, testing, and documentation improvements recorded on 2026-12-31 ([`#105`–`#158`](https://github.com/gratik/BoardGames/issues?q=is%3Aissue+in%3Atitle+%5BBacklog%5D)) are complete and recorded in [completed.md](completed.md).

## Rules left out, to add later

**Standing rule (Barry, 2026-12-20): whenever a game is built or changed with a rule left out or simplified, add a line here in the same commit**, and say so in the game's help.

- Rules left out were tracked in GitHub issues on 2026-12-29 (one issue per rule).
- All 31 issues are closed as of 2026-12-30 (6 completed: `#12`, `#15`, `#16`, `#27`, `#28`, `#31`; 25 closed as not planned: `#13`, `#14`, `#17`–`#26`, `#29`–`#30`, `#32`–`#42`).
Not listed above: the move limits many games use so that a game always ends (for example "50 moves without a capture is a draw"). These are additions rather than skipped rules, and each game's help marks them as the app's rule.

## World map and timeline

The aim (Barry, 2026-12-20): a world map with at least one game in every country, then a timeline of when each game was made or first recorded. Both views are built; what is left is the data and the games.

- [ ] [#97](https://github.com/gratik/BoardGames/issues/97) **Dates still to research:** 28 entries have no recorded year, so they sit in the undated group at the end. Added on 31 December 2026, each with its source: Mū Tōrere (1925, Elsdon Best), Kharbga (1944, Jean Quéméneur), Pyramid (1949), Zamma (1952), Yoté (1955), and Bulls and Cows (1968, MOO on Titan). Added on 30 December 2026, each with its source: Owela (1855), Tika (1891), Ohvalhu (1894), Igisoro (1903), Songo (1907), Shax (1912), Belot (1921, French Belote rules), Pool checkers (1961, APCA) and Tsoro (1964). Still without a reliable first record: Nard, Plakoto and Fevga, Anywoli, Morabaraba, Bagh-Chal, Chamgonu, Janggi, Hasami Shogi, Hanahuda, Makruk, Shatar, Sueca, Truco (Argentina and Paraguay), Botifarra, Kwin, Konter a Matt, Tarneeb, Briscola (its French parent Brusquembille has rules from 1718), Kalik, Pi Deng, Murlan, Tiến lên, Sho, Okey 101, Remi etalat, and Baloot. La Loubère (1691) says only that chess was played in Siam "after our and the Chinese way", which needn't be Makruk. Fill in `Year` in `GameOrigins` and the source in `GameSources.Dates`.

## Countries whose game could be better

A game counts for every country where it is traditionally played (Barry's choice). Where the rules are uncertain, the history page says how sure we are and why (Barry, 28 December 2026). Sources, rules, gaps and suggestions for each: [nine-countries.md](nine-countries.md).

- [ ] [#98](https://github.com/gratik/BoardGames/issues/98) **Solomon Islands**: counted for Lafo through Tikopia's *tupe*. Rolf Kuschel's "Games on a Polynesian Outlier Island" (*Journal of the Polynesian Society* 84, 1975) describes Bellona's games in full, but neither bellona.dk nor the journal's site could be reached; a game of its own could come from there.

## Modern and popular games

Every game on this list is built; new ideas go here. Our own versions borrow only the way of playing. Names, art, characters and look can't be used freely, so each gets its own name and look. Open-source versions of some exist, often under the GPL, so they are a reference for rules, not code to copy.

## Handhelds

Barry, 28 December 2026: our own versions of the old Game & Watch pocket games, "ideally all of them", and later the same day, asked whether new games in the old style would do or whether there should be one for each original: "The originals ideally". So the aim is one game of ours for every original. Each is an original game that gives the same kind of play, with its own name, characters, art, sounds, layout and levels, never a copy. How they are made: [handhelds.md](handhelds.md).

The lists are the different games of the series (1980 to 1991); re-releases are left out. The notes on how one plays are from Wikipedia's list; check them before designing, above all those marked with a question mark. Low Tide, Seal of Approval, Rainbow's End and Exact Change are extras that answer to none of them.

Active handheld backlog:

All listed one-screen, two-screen and colour-screen handheld counterparts in this section are complete and recorded in [completed.md](completed.md).

All listed handheld, panorama, two-player and electronic tabletop counterparts in this section are complete and recorded in [completed.md](completed.md).

## Tabletops

Barry, 28 December 2026: the tabletop electronic games of the same years, "such as scramble and space invaders", with the glowing displays. Lantern Deep (a scrolling dive) and Frost Watch (a fixed shooter) are made, and Barry asked for more the same evening, wishing for accurate reproductions. We don't copy the old games; we make original ones for the same kinds of play. Each is to be a new game of our own for this kind of machine, with its own name, characters, look and levels, not a copy of one. How they are made: [handhelds.md](handhelds.md). The well-known machines of the time, and the kind of game each points to (check those with a question mark):

All listed electronic tabletop counterparts in this section are complete and recorded in [completed.md](completed.md).

## Vectrex

Barry, 28 December 2026: "Add vectrex games to the backlog". Listed only; nothing is to be built until Barry asks. The Vectrex (1982 to 1984) was a console with a tall black screen of its own that drew in glowing lines. We would make original games for that kind of machine, each with its own name, characters, art, look, levels and sounds, not copies.

What it needs first: a display that draws bright lines with a glow and a slight fade behind anything that moves, a tall picture (about 3 wide by 4 high), a see-through coloured overlay for each game, a small joystick that can be pushed part of the way, and four buttons in a row.

The console's games, from Wikipedia's list, as a guide to the kinds of play. Look up how one plays before designing its counterpart:

All 28 Vectrex-style vector console titles are complete and recorded in [completed.md](completed.md).


## Proposed New Categories & Games (Awaiting Go-Ahead)

Added on 2026-12-31 for consideration; **nothing here is to be built until approved** (see standing rule at the top of this file). Modern-inspired entries use original names, art, layouts, and sounds.

### Parlour Dexterity & Pub Games *(3D physics showcase for Photorealistic 3D PBR)*
- [ ] [#159](https://github.com/gratik/BoardGames/issues/159) **Crokinole** — Circular waxed-maple disc-flicking table with brass pegs, recessed trough, and 20-point hole.
- [ ] [#160](https://github.com/gratik/BoardGames/issues/160) **Shove Ha'penny** — Traditional British pub slate bed with incised horizontal scoring lanes.
- [ ] [#161](https://github.com/gratik/BoardGames/issues/161) **Tabletop Shuffleboard** — Waxed butcher-block table with weighted chrome/brass pucks and side gutters.
- [ ] [#162](https://github.com/gratik/BoardGames/issues/162) **Kubb** — Nordic throwing game (dowels, kubbs, and central king) adapted to a sunlit courtyard table.
- [ ] [#163](https://github.com/gratik/BoardGames/issues/163) **Tiddlywinks** — Felt-mat cup-and-squidger disc flicking with pot shots and squops.

### Pen-and-Paper & Roll-and-Write *(fast, tactile, ideal for `/print/{game}`)*
- [ ] [#164](https://github.com/gratik/BoardGames/issues/164) **Paper Soccer** — Grid ball-path duel rebounding off drawn lines and borders for bonus turns.
- [ ] [#165](https://github.com/gratik/BoardGames/issues/165) **Bridges (Hashiwokakero)** — Connect numbered islands with single or double bridges into one graph.
- [ ] [#166](https://github.com/gratik/BoardGames/issues/166) **Loop (Slitherlink)** — Single closed loop around numbered edge clues with zero crossings.
- [ ] [#167](https://github.com/gratik/BoardGames/issues/167) **Star Grid** *(Star Battle-style)* — Place N stars per row, column, and region without touching.
- [ ] [#168](https://github.com/gratik/BoardGames/issues/168) **Creek Crossing** *(original roll-and-write)* — Dice-drafting valley & bridge sketch game.

### Word & Logic Solitaires *(fits the Retro Tech OS shell natively)*
- [ ] [#169](https://github.com/gratik/BoardGames/issues/169) **Hangman** — Classic word guessing with topic packs, hints, and optional 2P word-setting.
- [ ] [#170](https://github.com/gratik/BoardGames/issues/170) **Anagrams & Jumble** — Letter-unscrambling ladder with zen/timed modes, streaks, and daily puzzles.
- [ ] [#171](https://github.com/gratik/BoardGames/issues/171) **Sudoku (6×6 & 9×9)** — Unique-solution grids with pencil marks, conflict highlighting, and hints.
- [ ] [#172](https://github.com/gratik/BoardGames/issues/172) **Kakuro** — Cross-sum logic grid combining crossword clues with unique digits.
- [ ] [#173](https://github.com/gratik/BoardGames/issues/173) **Pipe Circuit** *(original rotating-tile logic)* — Rotate copper/phosphor segments until every node lights up.

### Electromechanical & Coin-Op Arcade *(new standalone cabinet shelf: `wwwroot/electromech/`)*
Batch 1 (`#174`–`#178`) is **complete** and recorded in [completed.md](completed.md). Remaining Batch 2 titles:
- [ ] [#184](https://github.com/gratik/BoardGames/issues/184) **Penny Pusher** — Moving upper shelf pushing brass tokens over a tilted ledge into prize trays.
- [ ] [#185](https://github.com/gratik/BoardGames/issues/185) **Bagatelle Brass** — Tabletop spring-plunger marble board with brass arches, nail forest, and scoring pockets.
- [ ] [#186](https://github.com/gratik/BoardGames/issues/186) **Fortune Wheel** — Weighted brass-peg carnival spinner with leather flapper clicker and jackpot ladder.
- [ ] [#187](https://github.com/gratik/BoardGames/issues/187) **Gallery Shot** — 1950s carnival shooting gallery with moving ducks, spinning bullseyes, and bonus bell.
- [ ] [#188](https://github.com/gratik/BoardGames/issues/188) **Air Track** — Tabletop air-hockey striker duel (1P vs AI and 2P local Duel) with mechanical score clock.

### World Classics & Abstracts *(broadening global traditions & modern strategy)*
- [ ] [#179](https://github.com/gratik/BoardGames/issues/179) **Whitewash Towers** *(cliffside builder)* — Original 3D abstract inspired by Santorini with 3-tier plaster towers and optional builder powers.
- [ ] [#180](https://github.com/gratik/BoardGames/issues/180) **Brandubh & Ard Rí** — Traditional Irish (7×7) and Scottish tafl variants complementing Hnefatafl.
- [ ] [#181](https://github.com/gratik/BoardGames/issues/181) **Congkak** — Traditional Malaysia/Indonesia/Singapore boat-shaped mancala with continuous relay-lap sowing.
- [ ] [#182](https://github.com/gratik/BoardGames/issues/182) **Boule Alley** *(mini Pétanque / Bocce)* — Closest-to-the-jack gravel courtyard table with 3D physics.
- [ ] [#183](https://github.com/gratik/BoardGames/issues/183) **Slide Ring** *(hex marble-pushing abstract)* — Original hexagonal abstract pushing rows from the rim to eject opponents and clear runs of 4.
