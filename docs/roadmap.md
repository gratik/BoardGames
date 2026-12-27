# Backlog

What is left to work on. Finished work is in [completed.md](completed.md).

- When an item is finished, move it to `completed.md` in the same commit, with the date and a line on how it was done.
- Every update players can notice also adds a file to [`changelog/`](../changelog/README.md) in the same commit.
- Bugs and niggles found in passing go in straight away under *Bugs and niggles*, with when and how they were found, so they are not lost.
- New games: Barry gave the go-ahead for the ones listed here on 24 December 2026. Ask before building anything new.

## Bugs and niggles

- [ ] **Turn to Stone** (2026-12-27). The full suite during Firebreak review flagged `EachLevel_BeatsTheOneBelow`. Check the win thresholds under concurrent test load.

- [ ] **Music style** (2026-12-27). Browser checks for Firebreak exposed a missing BPM. Tilewright, Whispers and Market Town also select `lute`, an instrument without a matching style in `music.js`. Check playback on these tables.

- [ ] **Go timing test** (2026-12-27). During the full Firebreak test run, `Computer_On19x19_AnswersQuickly_InTheMiddleGame` took 5.5 seconds against its five-second limit. It passed in isolation. Check how sensitive this test is to concurrent work.
- [ ] **Move History** (2026-12-27). After the first deal in Firebreak on a phone, the history heading says “1 moves”. Check singular wording after the first move in any game.

The [24 December review](rules-review-2026-12-24.md) covered 96 games. The [fixes and trial results](backlog-handoff.md) include the new 249th configuration. Add new bugs here with the date and reproduction steps.

## Improvements

- [ ] **Game review: position in the piece games** — Chess, Xiangqi, Janggi, Shogi, Draughts and the other capturing games are weighed on pieces alone, so a move that only weakens the position (a broken king's shelter, a bad pawn structure) isn't mentioned. Each would need its own judge of position, checked against a strong engine.
- [ ] **Game review for the games it still skips** — Go, Bao, Omweso, Amazons, Yoté, Senterej and Chinese Checkers aren't reviewed at all (scored at the end, several choices to a turn, or more than two players).
- [ ] **A stronger Spider computer** — on eight matched deals, Medium two-suit wins rose from zero to two. Four suits still cleared no runs. Check a larger sample and review how the computer uses empty columns before dealing.
- [ ] **Six Feathers: "Report this question"**: a button that copies the question's number and text to send to Barry. Nothing is sent anywhere.

**First playtest.** Give new players three tasks without coaching. Find a short game for three, learn the first turn, then switch games and recover the first one. Record where they hesitate, whether the first move succeeds and whether they choose another round. Use that feedback to revisit the ranking.
- [ ] **8/10 — Hnefatafl balance.** The new attacker improved from 1 to 7 Hard wins in 30 on seed 402. Defenders still win more often. Check further seeds and look for missed containment tactics in both variants.
- [ ] **7/10 — Alquerque draws.** After tuning, 23 of 30 Medium games drew on seed 402. Review endgame cycles and the two choices after 27→20. Only add a defensive puzzle if a missed escape is confirmed.

## Rules left out, to add later

- [ ] **Firebreak**. Stations are unlimited, with no relocation. Event targets are chosen by the holder between reveals. A flare chain still resolves in one move.

**Standing rule (Barry, 2026-12-20): whenever a game is built or changed with a rule left out or simplified, add a line here in the same commit**, and say so in the game's help.

- [ ] **Belot**: the Serbian habits where they differ from the Croatian ones (looked for on 23 December 2026: no reliable written source found). No Croatian source was found for scoring kontra either, so it follows the Bulgarian way: check it with a player.
- [ ] **Timberstack**: a full rigid-body physics model (tipping, bouncing, straightening a block by hand); online, the steady-hand pushes are trusted from the player's browser.
- [ ] **Senterej**: the werera with both sides moving at the same moment (today turns of up to three moves).
- [ ] **Shax**: whether men in a line are safe from capture wasn't stated in the sources found, so it follows Nine Men's Morris: check it with a player.
- [ ] **Skat**: jump bids (the app always offers the next value), and a table for four with the dealer sitting out.
- [ ] **Mariáš**: separate doubles for the game, the seven and the hundred; the opponents' own announcements (*seven against*, *hundred against*); picking trumps "from the people"; a quiet seven that is beaten; and conceding a plain game, which is always played out here.
- [ ] **Zole**: pools, giving up, and a table for four. What small zole pays (6 or 7) is the app's choice, as sources differ.
- [ ] **Jass**: only Schieber is there, not the many other forms (Differenzler, Coiffeur, Sidi). Weis are announced automatically, and the target is checked at the end of a deal, not the moment a side reaches it.
- [ ] **Five Hundred**: the tables for two, three, five and six players, and bidding without looking at the hand (blind misère).
- [ ] **Tarok**: the game for four with a called king; announcing bonuses and doubling them (*kontra*); bidding a valat; *radli*, the double games owed after a klop; and laying taroks away face up.
- [ ] **Scopa and Chkobba**: the player who cuts may keep a card or give it to the table (Chkobba); Scopone with all the cards dealt out; three players; regional captures and bonus cards.
- [ ] **Casino**: at most three builds lie on the table at a time, of five cards each; Royal Casino, where court cards have numbers. No full rules for Suipi's builds were found, so it uses Casino's.
- [ ] **Durak**: five and six players, the game for two pairs, and passing on by just showing a trump. With three or four players the first one out counts as the winner.
- [ ] **Zsírozás**: the calls partners may make to each other, Sedma for three, and Sedma with wild eights.
- [ ] **Murlan**: two or three players, and jokers or 2s in runs. Runs without them are the app's choice, as sources don't say.
- [ ] **Tiến lên**: hands that win at once (four 2s), trading cards, and the northern rules. 3, 2 and 1 points are the app's choice; at the table the loser pays the others.
- [ ] **Dou Dizhu**: a turned-up card to choose who bids first (the player after the dealer does), and the game for four.
- [ ] **Homeworlds**: the game for three or more players, with its secret good and evil roles.
- [ ] **Tilewright**: the open wall (the back of the board in Azul), where each player chooses where a colour goes.
- [ ] **Tile Rummy**: a joker on the table may only be taken if the tile it stands for is put in its place; a match over several rounds with points; a clock on each turn.
- [ ] **Wordweave**: playing with challenges, where a wrong word may be laid and another player can call it; word lists in British spelling and in other languages.
- [ ] **Crazy Eights with action cards**: answering a 2 with a 2 to pass the draw on, calling "last card", and shuffling the discards into a new stock.
- [ ] **Whispers at Court**: the newer set of 21 cards with two more characters, for up to six players.
- [ ] **Sneezing Dragons**: asking every player whether they say Nuh-uh, so that nobody can tell who holds one; and the cards of the later expansions.
- [ ] **Picnic**: a fifth player, and the larger party set with a choice of dishes.
- [ ] **Lapidary**: choosing to pay with gold while keeping a gem, and choosing between two patrons who would come on the same turn (the first in the row comes).
- [ ] **Yut Nori**: teams sharing four horses, and the other rules for a back-do with nothing on the board (counting it as a do, or waiting by the start).
- [ ] **Sho**: four players (six in some places), and the names and calls for the numbers. After killing the other side's last stack the extra throw is always given; some don't.
- [ ] **Tâb**: choosing who begins by throwing first for a tâb, and boards of 11 and 15 squares a row.
- [ ] **Nsolo**: choosing which seeds to take after a capture (the app takes them from the fullest pits), and the longest boards, up to 36 pits a row.
- [ ] **Anywoli**: a player with no seeds misses a turn, and repeated positions end the game. Both are the app's choice, as the source doesn't say.
- [ ] **Dala**: the source leaves open what two threes in one move take; the app takes one piece.
- [ ] **Okey**: partners with a shared score, players who run out of points leaving while the rest go on, and Okey 101.
- [ ] **Remi pe tablă**: the hand of eight tiles of one number (*grand careu*), calling a deal off with three doubles, and the version laid out on the table (*etalat*).
- [ ] **Last Marble Standing**: the original's rule that only the slide just pushed stays put (ours rests the last three, as games didn't end otherwise).
- [ ] **The Penny Drops**: the original's game for two pairs, two sets of pennies each, the other side choosing the order your pennies start in, and losing at once when a penny comes home out of order (ours goes back to the top). In the original a turn need not drop anything (ours must when it can, as games didn't end otherwise).
- [ ] **Face Facts**: a match over several rounds, and questions of your own or two joined together.
- [ ] **Clatter**: the original's one pull a turn, and having to pull a stick once it is touched.
- [ ] **Mind the Teeth** and **Grumpy Donkey**: online, the steady-hand results are trusted from the player's browser.
- [ ] **Grumpy Donkey**: putting the saddle on first, and a switch for how touchy the donkey is.
- [ ] **Rattletrap**: the original's board of squares with a die, building one set machine piece by piece, and being out once caught, were left out on purpose. The aim is trusted from the player's browser online. The move list and the win tune tell how a run ends a moment before the marble lands.
- [ ] **Market Town**: showing or hiding the Watchdog by choice (it always guards), holding coins back, and the action cards of the later sets.
- [ ] **Branch Lines**: a fifth player, paying with more engines than needed, and the ferries, tunnels and stations of the later maps.
- [ ] **Landfall**: offers of several kinds of goods at once, offers and counter-offers made by the players whose turn it isn't, choosing whom to offer to, and the larger island for five and six.
- [ ] **Continents**: choosing which three cards to hand in, choosing how many dice to throw, placing the first armies one at a time in turn, and secret missions.
- [ ] **Blackthorn Manor**: making your own marks in the notebook. Two things play differently from the usual rules: people don't block a corridor or a door, and cards that can't be shared out evenly lie open instead of some players getting one more.

Not listed above: the move limits many games use so that a game always ends (for example "50 moves without a capture is a draw"). These are additions rather than skipped rules, and each game's help marks them as the app's rule.

## World map and timeline

The aim (Barry, 2026-12-20): a world map with at least one game in every country, then a timeline of when each game was made or first recorded. Both views are built; what is left is the data and the games.

- [ ] **Fill the gaps** — 176 of 196 countries have a game, 20 to go ([world-coverage.md](world-coverage.md)). The games are listed in the next two sections.
- [ ] **Dates still to research:** 37 entries have no recorded year (for example Bao, Omweso, Morabaraba, Fanorona, Snakes and Ladders, Janggi, Konane, Belot, Baloot and most draughts variants), so they sit in the undated group at the end. Find a first-record date with a source for each and fill in `Year` in `GameOrigins`.
- [ ] **A source for each game's origin** — `GameOrigins` has places and dates, but no source per game yet.

## Traditional games

The first batch towards a game in every country (Barry, 2026-12-20): traditional games with their own rules.

Africa

The Middle East

Europe
- [ ] **Mus** (Spain, the Basque Country) — the partnership card game of bluffing and signals with a Spanish pack.

Asia
- [ ] **Koi-Koi** (Japan) — the flower cards (hanafuda): match cards by month to build scoring sets, then risk it all by calling "koi-koi".

The Americas
- [ ] **Truco** (Argentina, Uruguay and Brazil) — the bluffing trick game for two or four: raise the stakes with "truco!" and call "envido" on your cards.

## A game for every empty country

A game counts for every country where it is traditionally played (Barry's choice). Countries marked *to confirm* need a source checked before the game is built or the country counted.

Games from the list above, and the countries they would cover:

- [ ] **Mus**: Andorra (no source found yet that it is played there)
- [ ] **Truco**: Uruguay, Paraguay (rules on pagat.com; Uruguay plays with the *muestra*, a turned card that makes extra trumps)
- [ ] **Chad**: no source found that Dara is played there; still to research.

New games (Laos still needs one: Ouk Chatrang covers Cambodia only):

- [ ] **Timor-Leste**: no source found that Sueca is played there; still to research.
- [ ] **Monaco**: no source found for Briscola there; still to research.
- [ ] **Lafo** (Tongan disc game, a Carrom-like skill game): Tonga (also Samoa, as *taulafoga*: coconut-shell discs pitched along a mat, up to five each, scoring for those beyond the other side's farthest; traditionalsports.org)

Still to research (no well-recorded traditional game found yet):

- [ ] Libya (no source found that Tâb is played there)
- [ ] Luxembourg (leads: the card games Kujong and Konter a Matt)
- [ ] Fiji, Papua New Guinea, Solomon Islands, Vanuatu, Kiribati, Tuvalu, Nauru, Micronesia, Marshall Islands, Palau (lead for Palau: *hanahuda*, a flower card game with its own scoring sets, rules at tekinged.com/hanahuda; it could share its cards with Koi-Koi)

## Modern games

Free to play, using the inventors' own names:


Well-known modern ways of playing, under our own names and looks (only the way of playing is borrowed):


Also worth a look, from an earlier list: Entropy (1977) and Black Box (1976, solo deduction).

## Our own versions of popular modern games

Barry asked for open-source or derived versions of popular games. Game rules can be used freely; names, art, characters and look can't, so each gets its own name and look. Open-source versions exist for some (noted), but they're in other languages and licences (often GPL), so they're a reference for rules, not code to copy. Already in the app, so left out: Monopoly (The Landlord's Game), The Game of Life (Swings and Roundabouts), Jenga (Timberstack), Sorry! (Knockabout), Yahtzee (Yacht), Stratego (L'Attaque), Carcassonne (Shires), Boggle (Letter Maze), Battleship, Connect Four, Othello, Mastermind (Code Breaker), Guess Who (Face Facts), Quoridor (Hedgerow), Quarto (Fourfold), Abalone (Overboard), Ataxx (Outbreak).

- [ ] **Word spies** (like Codenames): give one-word clues to find your team's words. Hard: the computer needs a sense of word meaning.
