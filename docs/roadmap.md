# Backlog

What is left to work on. Finished work is in [completed.md](completed.md).

- When an item is finished, move it to `completed.md` in the same commit, with the date and a line on how it was done.
- Bugs and niggles found in passing go in straight away under *Bugs and niggles*, with when and how they were found, so they are not lost.
- New games: Barry gave the go-ahead for the ones listed here on 24 December 2026. Ask before building anything new.

## Bugs and niggles

None open.

## Improvements

- [ ] **Game review: position in the piece games** — Chess, Xiangqi, Janggi, Shogi, Draughts and the other capturing games are weighed on pieces alone, so a move that only weakens the position (a broken king's shelter, a bad pawn structure) isn't mentioned. Each would need its own judge of position, checked against a strong engine.
- [ ] **Game review for the games it still skips** — Go, Bao, Omweso, Amazons, Yoté, Senterej and Chinese Checkers aren't reviewed at all (scored at the end, several choices to a turn, or more than two players).
- [ ] **A stronger Spider computer** — at two and four suits it rarely wins.
- [ ] **Turn to Stone for three and four gangs**: an idea from building it (2026-12-24), not asked for yet. The temple has room; the computer would need a search for more than two sides.
- [ ] **Six Feathers: "Report this question"**: a button that copies the question's number and text to send to Barry. Nothing is sent anywhere.

## Making it more fun

Suggested and approved by Barry on 24 December 2026, along with four about getting into a game faster (done, in `completed.md`). Suggested order; ask before starting on them.

- [ ] **Games night** — friends play a series of short games, online or on one device, with a running scoreboard and a winner at the end. Like the Gauntlet, but against each other. *Suggested first.*
- [ ] **Hints that explain** — a hint now gives a stock line for the difficulty ("This move is a strong strategic choice"). Say why instead: takes a piece, blocks their line, gets a piece out of danger. The commentator already works some of this out.
- [ ] **Rivals who remember you** — Blaze, Magpie and Echo mention your past games ("That's two you owe me"), and there is a ladder of rivals to climb.
- [ ] **Rewards you can use** — world tour stops and achievements unlock new boards, pieces and tables. Nothing that is free today gets locked.
- [ ] **A daily challenge to share** — the same deal or dice for everyone, with a score to send to friends. There are 38 puzzles, so the daily puzzle comes round again in about five weeks.
- [ ] **More online reactions** — rooms have 👍 👏 😮 😂 🔥 🤝; add a few short phrases ("Good game", "Your turn!"). No typing, so nothing to moderate.

## Rules left out, to add later

**Standing rule (Barry, 2026-12-20): whenever a game is built or changed with a rule left out or simplified, add a line here in the same commit**, and say so in the game's help.

- [ ] **Igisoro**: the positions in which taking a capture is compulsory (today it may always be declined).
- [ ] **Tchouba**: the longest boards, up to 40 pits a row (16 is the longest here).
- [ ] **Belot**: the Serbian habits where they differ from the Croatian ones (looked for on 23 December 2026: no reliable written source found). No Croatian source was found for scoring kontra either, so it follows the Bulgarian way: check it with a player.
- [ ] **Timberstack**: a full rigid-body physics model (tipping, bouncing, straightening a block by hand); online, the steady-hand pushes are trusted from the player's browser.
- [ ] **Senterej**: the werera with both sides moving at the same moment (today turns of up to three moves), and taking moves back during it.
- [ ] **Shatar**: the older promotion, where a pawn becomes a lesser bers until it has stepped back from the last row; and the count of extra checks before mate (*tuuxei*).
- [ ] **Sittuyin**: setting up behind a curtain, unseen by the other player.
- [ ] **Highstead**: the optional power cards of the original (one special ability each), and its games for three and four players.
- [ ] **Congkak, starting together**: the first pits chosen in secret (today you see your opponent's pick), and a first sowing that ends in the store earning another pit.
- [ ] **Ohvalhu**: play stops after 12 rounds instead of going on until a side can't fill one pit; boards of 6, 7 and 10 pits.
- [ ] **Plakoto and Fevga**: a match of tavli (Portes, Plakoto and Fevga in turn, a double game counting two points).
- [ ] **Dara**: the Nigerian custom that allows threes while dropping (today the rule of Niger, which forbids them, is used).
- [ ] **Zamma**: the smaller 5 × 5 board, and the custom of lifting the taken pieces only at the end of the turn.
- [ ] **Shax**: whether men in a line are safe from capture wasn't stated in the sources found, so it follows Nine Men's Morris: check it with a player.
- [ ] **Tarneeb**: redoubling in the Egyptian game, and the Lebanese tables where everyone bids once.
- [ ] **Briscola**: the version for five with a secret partner (*briscola chiamata*), and partners looking at each other's last three cards.
- [ ] **Under the Log**: the third extra creature of the original, the pillbug, which can move its neighbours.

Not listed above: the move limits many games use so that a game always ends (for example "50 moves without a capture is a draw"). These are additions rather than skipped rules, and each game's help marks them as the app's rule.

## World map and timeline

The aim (Barry, 2026-12-20): a world map with at least one game in every country, then a timeline of when each game was made or first recorded. Both views are built; what is left is the data and the games.

- [ ] **Fill the gaps** — 157 of 196 countries have a game, 39 to go ([world-coverage.md](world-coverage.md)). The games are listed in the next two sections.
- [ ] **Dates still to research:** 37 entries have no recorded year (for example Bao, Omweso, Morabaraba, Fanorona, Snakes and Ladders, Janggi, Konane, Belot, Baloot and most draughts variants), so they sit in the undated group at the end. Find a first-record date with a source for each and fill in `Year` in `GameOrigins`.
- [ ] **A source for each game's origin** — `GameOrigins` has places and dates, but no source per game yet.

## Traditional games

The first batch towards a game in every country (Barry, 2026-12-20): traditional games with their own rules.

Africa

The Middle East
- [ ] **Tâb** (Egypt and the Arab world) — a race and capture game thrown with four stick dice, four rows of pieces fighting their way round.
- [ ] **Okey** (Turkey) — Turkey's favourite tile rummy for four, played with numbered tiles on racks.

Europe
- [ ] **Durak** (Russia) — the "fool" card game: attack and defend, and don't be the last one holding cards.
- [ ] **Skat** (Germany) — Germany's national card game, three players bidding to play alone against two.
- [ ] **Mus** (Spain, the Basque Country) — the partnership card game of bluffing and signals with a Spanish pack.

Asia
- [ ] **Dou Dizhu** ("Fight the Landlord", China) — the most played card game in China: one landlord against two farmers, playing combinations that beat the last.
- [ ] **Koi-Koi** (Japan) — the flower cards (hanafuda): match cards by month to build scoring sets, then risk it all by calling "koi-koi".
- [ ] **Yut Nori** (Korea) — the New Year race game thrown with four sticks, with shortcuts across the board and stacked pieces.
- [ ] **Tiến lên** (Vietnam) — the climbing card game: beat the last play with a higher single, pair, run or bomb and be first out.

The Americas
- [ ] **Truco** (Argentina, Uruguay and Brazil) — the bluffing trick game for two or four: raise the stakes with "truco!" and call "envido" on your cards.

## A game for every empty country

A game counts for every country where it is traditionally played (Barry's choice). Countries marked *to confirm* need a source checked before the game is built or the country counted.

Games from the list above, and the countries they would cover:

- [ ] **Tâb**: Sudan, Libya, South Sudan (*to confirm*)
- [ ] **Durak**: Moldova, Estonia, Lithuania
- [ ] **Mus**: Andorra
- [ ] **Truco**: Uruguay, Paraguay
- [ ] **Chad**: no source found that Dara is played there; still to research.

New games (Laos still needs one: Ouk Chatrang covers Cambodia only):

- [ ] **Chkobba** (North African fishing game): Tunisia, Algeria
- [ ] **Timor-Leste**: no source found that Sueca is played there; still to research.
- [ ] **Monaco**: no source found for Briscola there; still to research.
- [ ] **Shkopi** (Albanian trick game): Albania
- [ ] **Tarokk** (tarot trick game): Hungary, Slovenia
- [ ] **Mariáš**: Czechia, Slovakia
- [ ] **Zolīte**: Latvia
- [ ] **Remi** (Romanian tile rummy, could share Okey's tiles): Romania
- [ ] **Jass** (Swiss trick game): Liechtenstein
- [ ] **Sho** (Bhutanese and Tibetan dice race): Bhutan
- [ ] **Five Hundred**: Australia
- [ ] **Lafo** (Tongan disc game, a Carrom-like skill game): Tonga, Samoa (*to confirm*)

Still to research (no well-recorded traditional game found yet):

- [ ] Zambia and Angola (a four-row sowing game is likely; Omweso could take another rule set)
- [ ] Luxembourg
- [ ] Fiji, Papua New Guinea, Solomon Islands, Vanuatu, Kiribati, Tuvalu, Nauru, Micronesia, Marshall Islands, Palau

## Modern games

Free to play, using the inventors' own names:

- [ ] **Homeworlds** (John Cooper, 1990s): space empires built from coloured pyramids.
- [ ] **Arimaa** (Omar Syed, 2002): played with a chess set and built to be hard for computers.

Well-known modern ways of playing, under our own names and looks (only the way of playing is borrowed):

- [ ] **Tile drafting** (like Azul): take tiles from shared displays, fill pattern rows on your wall.
- [ ] **Gem engine building** (like Splendor): cards that make later cards cheaper.
- [ ] **Route building** (like Ticket to Ride): claim rail links between cities with coloured cards.
- [ ] **Little deduction cards** (like Love Letter): 16 cards, knock others out with clues and bluffs.
- [ ] **Pass-the-hand drafting** (like Sushi Go): pick a card, pass the rest on.

Also worth a look, from an earlier list: Entropy (1977) and Black Box (1976, solo deduction).

## Our own versions of popular modern games

Barry asked for open-source or derived versions of popular games. Game rules can be used freely; names, art, characters and look can't, so each gets its own name and look. Open-source versions exist for some (noted), but they're in other languages and licences (often GPL), so they're a reference for rules, not code to copy. Already in the app, so left out: Monopoly (The Landlord's Game), The Game of Life (Swings and Roundabouts), Jenga (Timberstack), Sorry! (Knockabout), Yahtzee (Yacht), Stratego (L'Attaque), Carcassonne (Shires), Boggle (Letter Maze), Battleship, Connect Four, Othello, Mastermind (Code Breaker), Guess Who (Take the Brain), Quoridor (Hedgerow), Quarto (Fourfold), Abalone (Overboard), Ataxx (Outbreak).

- [ ] **Island settling and trading** (like Catan; open-source Pioneers): hex island, roll for resources, trade, build roads and towns to 10 points.
- [ ] **World conquest** (like Risk; open-source TripleA and Domination): armies, dice battles, continents. Could use the world map.
- [ ] **Crossword tiles** (like Scrabble): letter tiles on a premium-square board; reuses Letter Maze's word list.
- [ ] **Action cards on Crazy Eights** (like Uno, itself from Mau-Mau): skip, reverse, draw two, wild draw four, as a Crazy Eights variant.
- [ ] **Country-house mystery** (like Cluedo): move through rooms, suggest and disprove to find who, where and with what.
- [ ] **Numbered tile rummy** (like Rummikub, from Okey): build and rearrange runs and groups on the table. Pairs with Okey under *Traditional games*.
- [ ] **Working together against the board** (like Pandemic): the first fully cooperative game in the app.
- [ ] **Deck building** (like Dominion): buy cards to improve your own deck.
- [ ] **Colour and shape tiles** (like Qwirkle): lines that share a colour or a shape.
- [ ] **Domino kingdoms** (like Kingdomino): pick domino tiles of land and build a 5×5 kingdom.
- [ ] **Word spies** (like Codenames): give one-word clues to find your team's words. Hard: the computer needs a sense of word meaning.
