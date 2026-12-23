# Backlog

What is left to work on. Finished work is in [completed.md](completed.md).

- When an item is finished, move it to `completed.md` in the same commit, with the date and a line on how it was done.
- Bugs and niggles found in passing go in straight away under *Bugs and niggles*, with when and how they were found, so they are not lost.
- New games are backlog only: ask Barry before building one.

## Bugs and niggles

None open.

## Quiz games (Barry, 2026-12-23; the next items to build, in order)

Two quiz games under our own names and looks, planned in detail in [Quiz games: the plan](quiz-games.md): rules, boards, computer players, where the questions come from and their licences, and what the engine needs.

- [ ] **Six Feathers: remember the questions seen**: keep each browser's seen questions between games, so they come back only when the rest have run out. Today a question can't repeat within a game but can in a later one.
- [ ] **Six Feathers: "Report this question"**: a button that copies the question's number and text to send to Barry. Nothing is sent anywhere.
- [ ] **Know Your Onions: a sample of 10 questions** for Barry to judge the humour before the rest are written. Written 2026-12-23 and with Barry: [the ten samples](https://claude.ai/artifact/AMV93fahivEy6hQfEKE7Hj).
- [ ] **Acting out of turn**: let a ruleset accept a move from any seat, on one screen and online, for buzzers.
- [ ] **Know Your Onions** (like You Don't Know Jack): a comedy quiz show for 2 to 4 with a weary host, buzzers, an onion to pass to a rival, odd rounds and a fast final. All questions and jokes written for the app.

## Improvements

- [ ] **Quick match** — online play pairs you with whoever is waiting, without a room code.
- [ ] **Game review for smaller mistakes** — the review only reports missed forced wins and blunders that lose at once. A dropped piece or a worse position would need a scoring scale for each game.
- [ ] **Puzzles for more games** — a "capture" or "make a living group" goal would open up Go. Reversi, Shogi, Nine Men's Morris, Lines of Action, Alquerque, Kōnane and Fox and Geese have none yet.
- [ ] **A stronger Spider computer** — at two and four suits it rarely wins.

## Rules left out, to add later

**Standing rule (Barry, 2026-12-20): whenever a game is built or changed with a rule left out or simplified, add a line here in the same commit**, and say so in the game's help.

- [ ] **Baloot**: doubling (dabl, then three, four and gahwa, which ends the game on one hand); ashkal (buying Sun on a partner's behalf); play going round the other way (counter-clockwise, as in the Gulf); projects shown to the table during the first trick rather than worked out silently.
- [ ] **Backgammon**: the doubling cube, and gammons and backgammons (double and triple wins), so games can be played as a match to a points total.
- [ ] **Mahjong**: robbing a kong (winning on the tile someone adds to a pung); dealer bonuses; the regional extra scoring hands.
- [ ] **The Landlord's Game**: the patent's opening draw of lot tickets; jumping between railroads on a double; sharing a lot's rent when two players stand on it; loans between players.
- [ ] **Six Feathers**: typing the answer instead of choosing it; teams; choosing question packs; rolling on for as long as you answer right (ours stops at three questions); reaching the roost by exact roll.
- [ ] **Shires**: farmers, who claim fields and score for the finished towns beside them.
- [ ] **Letter Maze**: the classic timed round, where everyone writes words at the same time against a sand timer (a solo timed mode would cover it). Today it is turn-based, claiming one word a turn.
- [ ] **Whist**: honours (points for holding the top trumps), as an option.
- [ ] **Shogi**: the "entering king" (jishōgi) point count. Today a game reaching 400 moves is simply a draw.
- [ ] **Bagh Chal**: the ban on repeating a position. Today, once the goats are placed, 60 moves without a capture is a draw instead.
- [ ] **Omweso**: the opening where each player arranges their 32 seeds as they like (today everyone starts with 4 in each outer pit); the special wins (emitwe-ebiri, akakyala, akawumbi); sowing on clockwise after a clockwise capture (today it goes on counter-clockwise).
- [ ] **Igisoro**: choosing not to take a capture ("ndahise"), and the defender's "retreat" ("ndakubye") of front-row seeds; other starting layouts (seeds in the front row).
- [ ] **Tchouba**: the capturing player choosing the two extra pits (today the two fullest are taken); longer boards (up to 40 pits a row), and the 4×4 Shimunana.
- [ ] **Tsoro and Owela**: their usual board sizes (Tsoro commonly 7 pits a row, Owela often longer); today all rule sets use 8.
- [ ] **Belot**: doubling and redoubling (contre, recontre); announcing declarations as the first card of each is played, and choosing whether a card counts in a four or a run; "hanging" points carrying over to the next hand; a valat not being able to win the game; play going counter-clockwise as in Bulgaria; the exact rounding for each contract (today a half rounds up and the other side takes the rest); the Croatian and Serbian bela forms.
- [ ] **Spades**: the common optional extras (blind nil, jokers as top trumps, a 10-for-10 bonus), as options.
- [ ] **Timberstack**: more than two players; a full physics model (blocks sliding, twisting and dragging their neighbours) instead of the balance check and shake; online, the steady-hand pushes are trusted from the player's browser.
- [ ] **Camelot**: a canter coming back to a square it has already been on; a knight whose canter ends beside an enemy piece it can jump being free to stop there (today it must jump).

Not listed above: the move limits many games use so that a game always ends (for example "50 moves without a capture is a draw"). These are additions rather than skipped rules, and each game's help marks them as the app's rule.

## World map and timeline

The aim (Barry, 2026-12-20): a world map with at least one game in every country, then a timeline of when each game was made or first recorded. Both views are built; what is left is the data and the games.

- [ ] **Fill the gaps** — 136 of 196 countries have a game, 60 to go ([world-coverage.md](world-coverage.md)). The games are listed in the next two sections.
- [ ] **Dates still to research:** 34 entries have no recorded year (for example Bao, Omweso, Morabaraba, Fanorona, Snakes and Ladders, Janggi, Konane, Belot, Baloot and most draughts variants), so they sit in the undated group at the end. Find a first-record date with a source for each and fill in `Year` in `GameOrigins`.
- [ ] **A source for each game's origin** — `GameOrigins` has places and dates, but no source per game yet.

## Traditional games

The first batch towards a game in every country (Barry, 2026-12-20): traditional games with their own rules.

Africa
- [ ] **Dara** (Nigeria and Niger) — drop twelve stones each, then move them to make lines of three and take.
- [ ] **Shax** (Somalia) — the Somali morris: place all your pieces, then move and capture in lines of three.
- [ ] **Senterej** (Ethiopia) — Ethiopian chess, where both sides set up their opening moves freely before play proper begins.

The Middle East
- [ ] **Tâb** (Egypt and the Arab world) — a race and capture game thrown with four stick dice, four rows of pieces fighting their way round.
- [ ] **Shatranj** (Persia, now Iran) — medieval chess as played in Baghdad, with the weak fers and the leaping elephant.
- [ ] **Okey** (Turkey) — Turkey's favourite tile rummy for four, played with numbered tiles on racks.

Europe
- [ ] **Durak** (Russia) — the "fool" card game: attack and defend, and don't be the last one holding cards.
- [ ] **Skat** (Germany) — Germany's national card game, three players bidding to play alone against two.
- [ ] **Brandubh** (Ireland) — the Irish tafl on a 7 × 7 board: a king and four defenders against eight attackers.
- [ ] **Plakoto and Fevga** (Greece) — two Greek forms of backgammon, played as variants of the backgammon already here: pinning instead of hitting, and all pieces running the same way.
- [ ] **Mus** (Spain, the Basque Country) — the partnership card game of bluffing and signals with a Spanish pack.

Asia
- [ ] **Dou Dizhu** ("Fight the Landlord", China) — the most played card game in China: one landlord against two farmers, playing combinations that beat the last.
- [ ] **Koi-Koi** (Japan) — the flower cards (hanafuda): match cards by month to build scoring sets, then risk it all by calling "koi-koi".
- [ ] **Yut Nori** (Korea) — the New Year race game thrown with four sticks, with shortcuts across the board and stacked pieces.
- [ ] **Tiến lên** (Vietnam) — the climbing card game: beat the last play with a higher single, pair, run or bomb and be first out.
- [ ] **Makruk** (Thailand) — Thai chess, still played in its homeland more than international chess.
- [ ] **Shatar** (Mongolia) — Mongolian chess, with its own rules for the start and for checkmate.
- [ ] **Congkak's simultaneous start** (Malaysia and Indonesia) — Congkak is here as a Mancala variant; still to add is the opening where both players sow at the same time.

The Americas
- [ ] **Truco** (Argentina, Uruguay and Brazil) — the bluffing trick game for two or four: raise the stakes with "truco!" and call "envido" on your cards.

## A game for every empty country

A game counts for every country where it is traditionally played (Barry's choice). Countries marked *to confirm* need a source checked before the game is built or the country counted.

Games from the list above, and the countries they would cover:

- [ ] **Shax**: Somalia, Djibouti
- [ ] **Senterej**: Ethiopia, Eritrea
- [ ] **Tâb**: Sudan, Libya, South Sudan (*to confirm*)
- [ ] **Durak**: Moldova, Estonia, Lithuania
- [ ] **Mus**: Andorra
- [ ] **Truco**: Uruguay, Paraguay
- [ ] **Shatar**: Mongolia
- [ ] **Dara**: Niger, Chad (*to confirm*)

New games:

- [ ] **Songo** (Fang sowing game, as a Mancala variant): Gabon, Equatorial Guinea, Republic of the Congo, Central African Republic (*to confirm*)
- [ ] **Tarneeb** (Levant partnership trick game): Jordan, Palestine
- [ ] **Chkobba** (North African fishing game): Tunisia, Algeria
- [ ] **Zamma** (Mauritanian alquerque): Mauritania
- [ ] **Sueca** (Portuguese trick game): Portugal, Timor-Leste
- [ ] **Briscola**: Malta, San Marino, Vatican City, Monaco (*to confirm*)
- [ ] **Shkopi** (Albanian trick game): Albania
- [ ] **Tarokk** (tarot trick game): Hungary, Slovenia
- [ ] **Mariáš**: Czechia, Slovakia
- [ ] **Zolīte**: Latvia
- [ ] **Remi** (Romanian tile rummy, could share Okey's tiles): Romania
- [ ] **Jass** (Swiss trick game): Liechtenstein
- [ ] **Sittuyin** (Burmese chess): Myanmar
- [ ] **Ouk Chatrang** (Khmer chess, close to Makruk): Cambodia, Laos (*to confirm*)
- [ ] **Sho** (Bhutanese and Tibetan dice race): Bhutan
- [ ] **Ohvalhu** (Maldivian sowing game, as a Mancala variant): Maldives
- [ ] **Five Hundred**: Australia
- [ ] **Lafo** (Tongan disc game, a Carrom-like skill game): Tonga, Samoa (*to confirm*)

Still to research (no well-recorded traditional game found yet):

- [ ] Zambia and Angola (a four-row sowing game is likely; Omweso could take another rule set)
- [ ] Luxembourg
- [ ] Fiji, Papua New Guinea, Solomon Islands, Vanuatu, Kiribati, Tuvalu, Nauru, Micronesia, Marshall Islands, Palau

## Modern games

Free to play, using the inventors' own names:

- [ ] **Tumbleweed** (Mike Zapawa, 2020): stacking territory game on hexes.
- [ ] **Dameo** (Christian Freeling, 2000): draughts variant where lines of men move together.
- [ ] **Homeworlds** (John Cooper, 1990s): space empires built from coloured pyramids.
- [ ] **Arimaa** (Omar Syed, 2002): played with a chess set and built to be hard for computers.

Well-known modern ways of playing, under our own names and looks (only the way of playing is borrowed):

- [ ] **Polyomino placing** (like Blokus): 2 to 4 players, pieces touch only at corners. *Suggested first.*
- [ ] **Climb and build** (like Santorini): move a worker, add a block, first to stand on level three wins. *Suggested first.*
- [ ] **Bug tiles with no board** (like Hive): surround the other side's queen. *Suggested first.*
- [ ] **Tile drafting** (like Azul): take tiles from shared displays, fill pattern rows on your wall.
- [ ] **Gem engine building** (like Splendor): cards that make later cards cheaper.
- [ ] **Route building** (like Ticket to Ride): claim rail links between cities with coloured cards.
- [ ] **Little deduction cards** (like Love Letter): 16 cards, knock others out with clues and bluffs.
- [ ] **Pass-the-hand drafting** (like Sushi Go): pick a card, pass the rest on.

Also worth a look, from an earlier list: Entropy (1977) and Black Box (1976, solo deduction).

## Our own versions of popular modern games

Barry asked for open-source or derived versions of popular games. Game rules can be used freely; names, art, characters and look can't, so each gets its own name and look. Open-source versions exist for some (noted), but they're in other languages and licences (often GPL), so they're a reference for rules, not code to copy. Already in the app, so left out: Monopoly (The Landlord's Game), Jenga (Timberstack), Sorry! (Knockabout), Yahtzee (Yacht), Stratego (L'Attaque), Carcassonne (Shires), Boggle (Letter Maze), Battleship, Connect Four, Othello, Mastermind (Code Breaker), Guess Who (Take the Brain), Quoridor (Hedgerow), Quarto (Fourfold), Abalone (Overboard), Ataxx (Outbreak).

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
