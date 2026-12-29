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

- [ ] [#46](https://github.com/gratik/BoardGames/issues/46) **Game review: position in the piece games** — Chess, Xiangqi, Janggi, Shogi, Draughts and the other capturing games are weighed on pieces alone, so a move that only weakens the position (a broken king's shelter, a bad pawn structure) isn't mentioned. Each would need its own judge of position, checked against a strong engine.
- [ ] [#47](https://github.com/gratik/BoardGames/issues/47) **Game review for the games it still skips** — Go and Amazons aren't reviewed at all (scored at the end, or too many moves to look through). Amazons was tried on 28 December 2026: an exact search names a mistake in one game of four, so it needs a judge of territory. Highstead, Bao and Omweso get only missed wins and blunders.
- [ ] [#48](https://github.com/gratik/BoardGames/issues/48) **Four-suit Spider** — Medium wins about one deal in eight (504 of 4,000 on deals 30001–34000). What didn't help enough: twice the search (8 of 60), and on 28 December 2026 tuning every weight of its judgement by trial (532 of the same 4,000, no more than chance). Weighing cards that lie in the wrong place made it worse. Its look-ahead is about five times faster since then, so the next step would be to use that time to try several guesses at the row about to be dealt.
- [ ] [#49](https://github.com/gratik/BoardGames/issues/49) **First playtest.** Give new players three tasks without coaching. Find a short game for three, learn the first turn, then switch games and recover the first one. Record where they hesitate, whether the first move succeeds and whether they choose another round. Use that feedback to revisit the ranking.

## Rules left out, to add later

**Standing rule (Barry, 2026-12-20): whenever a game is built or changed with a rule left out or simplified, add a line here in the same commit**, and say so in the game's help.

- Rules left out were tracked in GitHub issues on 2026-12-29 (one issue per rule).
- Those issue-tracked items are now closed; no active "rules left out" item is currently in this roadmap section.
Not listed above: the move limits many games use so that a game always ends (for example "50 moves without a capture is a draw"). These are additions rather than skipped rules, and each game's help marks them as the app's rule.

## World map and timeline

The aim (Barry, 2026-12-20): a world map with at least one game in every country, then a timeline of when each game was made or first recorded. Both views are built; what is left is the data and the games.

- [ ] [#97](https://github.com/gratik/BoardGames/issues/97) **Dates still to research:** 43 entries have no recorded year, so they sit in the undated group at the end. Searched on 27 December 2026 without a reliable first record: Janggi, Shatar, Mū Tōrere, Morabaraba, Sueca, Briscola (its French parent Brusquembille has rules from 1718), Pyramid, Bulls and Cows. Looked for again on 28 December 2026, without a first record: Nard, Plakoto and Fevga, Songo, Igisoro, Owela, Tsoro, Shax, Yoté, Zamma, Truco, Tarneeb, Tiến lên and Okey. Sources describe some of them in the 1900s (Owela 1907, Shax 1931, Yoté 1955, Tsoro 1964), but call them older. La Loubère (1691) says only that chess was played in Siam "after our and the Chinese way", which needn't be Makruk. Leads: Krönlein (1855) for Owela, Drake-Brockman (1912) for Shax, Culin (1894) for ohvalhu. Fill in `Year` in `GameOrigins` and the source in `GameSources.Dates`.

## Countries whose game could be better

A game counts for every country where it is traditionally played (Barry's choice). Where the rules are uncertain, the history page says how sure we are and why (Barry, 28 December 2026). Sources, rules, gaps and suggestions for each: [nine-countries.md](nine-countries.md).

- [ ] [#98](https://github.com/gratik/BoardGames/issues/98) **Solomon Islands**: counted for Lafo through Tikopia's *tupe*. Rolf Kuschel's "Games on a Polynesian Outlier Island" (*Journal of the Polynesian Society* 84, 1975) describes Bellona's games in full, but neither bellona.dk nor the journal's site could be reached; a game of its own could come from there.

## Modern and popular games

Every game on this list is built; new ideas go here. Our own versions borrow only the way of playing. Names, art, characters and look can't be used freely, so each gets its own name and look. Open-source versions of some exist, often under the GPL, so they are a reference for rules, not code to copy.

## Handhelds

Barry, 28 December 2026: our own versions of the old Game & Watch pocket games, "ideally all of them", and later the same day, asked whether new games in the old style would do or whether there should be one for each original: "The originals ideally". So the aim is one game of ours for every original. Each is an original game that gives the same kind of play, with its own name, characters, art, sounds, layout and levels, never a copy. How they are made: [handhelds.md](handhelds.md).

The lists are the different games of the series (1980 to 1991); re-releases are left out. The notes on how one plays are from Wikipedia's list; check them before designing, above all those marked with a question mark. Low Tide, Seal of Approval, Rainbow's End and Exact Change are extras that answer to none of them.

Active handheld backlog:

- [ ] [#50](https://github.com/gratik/BoardGames/issues/50) **Popeye** (1981), one-screen line: no counterpart yet. Wanted style: catch what is thrown and dodge punches.

All listed two-screen and colour-screen handheld counterparts in this section are complete and recorded in [completed.md](completed.md).

Table tops, panoramas and two-player sets, none with a match yet:

- [ ] [#51](https://github.com/gratik/BoardGames/issues/51) **Snoopy** (1983): bat away the notes
- [ ] [#52](https://github.com/gratik/BoardGames/issues/52) **Popeye** (1983): a boxing match on the quay
- [ ] [#53](https://github.com/gratik/BoardGames/issues/53) **Mario's Bombs Away** (1983): carry the bombs past the flames
- [ ] [#54](https://github.com/gratik/BoardGames/issues/54) **Mickey Mouse** (1984): juggle on a ball and dodge the torches
- [ ] [#55](https://github.com/gratik/BoardGames/issues/55) **Donkey Kong Circus** (1984): juggle on a ball and dodge the torches
- [ ] [#56](https://github.com/gratik/BoardGames/issues/56) **Boxing** (1984): two players
- [ ] [#57](https://github.com/gratik/BoardGames/issues/57) **Donkey Kong 3** (1984): two players (?)
- [ ] [#58](https://github.com/gratik/BoardGames/issues/58) **Donkey Kong Hockey** (1984): two players
- [ ] [#59](https://github.com/gratik/BoardGames/issues/59) **Super Mario Bros.** (1986): run and jump

## Tabletops

Barry, 28 December 2026: the tabletop electronic games of the same years, "such as scramble and space invaders", with the glowing displays. Lantern Deep (a scrolling dive) and Frost Watch (a fixed shooter) are made, and Barry asked for more the same evening, wishing for accurate reproductions. We don't copy the old games; we make original ones for the same kinds of play. Each is to be a new game of our own for this kind of machine, with its own name, characters, look and levels, not a copy of one. How they are made: [handhelds.md](handhelds.md). The well-known machines of the time, and the kind of game each points to (check those with a question mark):

- [ ] [#60](https://github.com/gratik/BoardGames/issues/60) **Puck Monster** (1982): a maze with chasers in it
- [ ] [#61](https://github.com/gratik/BoardGames/issues/61) **Tron** (1982): several short contests in one machine
- [ ] [#62](https://github.com/gratik/BoardGames/issues/62) **Caveman** (about 1982): guarding a nest (?)
- [ ] [#63](https://github.com/gratik/BoardGames/issues/63) **Firefox F-7** (1983): flying seen from the cockpit
- [ ] [#64](https://github.com/gratik/BoardGames/issues/64) **Zaxxon** (1983): a scrolling shooter with height
- [ ] [#65](https://github.com/gratik/BoardGames/issues/65) **Crazy Kong** (about 1982): climbing and jumping (?)
- [ ] [#66](https://github.com/gratik/BoardGames/issues/66) **Defender** (about 1982): scrolling both ways, and rescues (?)
- [ ] [#67](https://github.com/gratik/BoardGames/issues/67) **Amidar** (about 1982): painting round boxes (?)
- [ ] [#68](https://github.com/gratik/BoardGames/issues/68) **Gunfighter** (1980): a duel for two players (?)
- [ ] [#69](https://github.com/gratik/BoardGames/issues/69) **Demon Driver** (1978): driving; mechanical rather than electronic

## Vectrex

Barry, 28 December 2026: "Add vectrex games to the backlog". Listed only; nothing is to be built until Barry asks. The Vectrex (1982 to 1984) was a console with a tall black screen of its own that drew in glowing lines. We would make original games for that kind of machine, each with its own name, characters, art, look, levels and sounds, not copies.

What it needs first: a display that draws bright lines with a glow and a slight fade behind anything that moves, a tall picture (about 3 wide by 4 high), a see-through coloured overlay for each game, a small joystick that can be pushed part of the way, and four buttons in a row.

The console's games, from Wikipedia's list, as a guide to the kinds of play. Look up how one plays before designing its counterpart:

- [ ] [#70](https://github.com/gratik/BoardGames/issues/70) Armor Attack (1982)
- [ ] [#71](https://github.com/gratik/BoardGames/issues/71) Berzerk (1982)
- [ ] [#72](https://github.com/gratik/BoardGames/issues/72) Blitz! (1982)
- [ ] [#73](https://github.com/gratik/BoardGames/issues/73) Clean Sweep (1982)
- [ ] [#74](https://github.com/gratik/BoardGames/issues/74) Cosmic Chasm (1982)
- [ ] [#75](https://github.com/gratik/BoardGames/issues/75) Hyperchase (1982)
- [ ] [#76](https://github.com/gratik/BoardGames/issues/76) Rip Off (1982)
- [ ] [#77](https://github.com/gratik/BoardGames/issues/77) Scramble (1982)
- [ ] [#78](https://github.com/gratik/BoardGames/issues/78) Solar Quest (1982)
- [ ] [#79](https://github.com/gratik/BoardGames/issues/79) Space Wars (1982)
- [ ] [#80](https://github.com/gratik/BoardGames/issues/80) Star Trek: The Motion Picture (1982)
- [ ] [#81](https://github.com/gratik/BoardGames/issues/81) Starhawk (1982)
- [ ] [#82](https://github.com/gratik/BoardGames/issues/82) Bedlam (1983)
- [ ] [#83](https://github.com/gratik/BoardGames/issues/83) Fortress of Narzod (1983)
- [ ] [#84](https://github.com/gratik/BoardGames/issues/84) Heads Up (1983)
- [ ] [#85](https://github.com/gratik/BoardGames/issues/85) Polar Rescue (1983)
- [ ] [#86](https://github.com/gratik/BoardGames/issues/86) Pole Position (1983)
- [ ] [#87](https://github.com/gratik/BoardGames/issues/87) Spike (1983)
- [ ] [#88](https://github.com/gratik/BoardGames/issues/88) Spinball (1983)
- [ ] [#89](https://github.com/gratik/BoardGames/issues/89) Star Castle (1983)
- [ ] [#90](https://github.com/gratik/BoardGames/issues/90) Web Wars (1983)
- [ ] [#91](https://github.com/gratik/BoardGames/issues/91) Art Master (1983, light pen style)
- [ ] [#92](https://github.com/gratik/BoardGames/issues/92) AnimAction (1984, light pen style)
- [ ] [#93](https://github.com/gratik/BoardGames/issues/93) Melody Master (1984, light pen style)
- [ ] [#94](https://github.com/gratik/BoardGames/issues/94) 3D MineStorm (1983, 3D style)
- [ ] [#95](https://github.com/gratik/BoardGames/issues/95) 3D Crazy Coaster (1984, 3D style)
- [ ] [#96](https://github.com/gratik/BoardGames/issues/96) 3D Narrow Escape (1984, 3D style)
