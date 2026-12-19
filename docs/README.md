# BoardGames — Developer Documentation

A multi-game board game platform built with **.NET 11** and **Blazor Server**. The app hosts forty-five games behind a shared rules engine, AI system, and UI shell. It evolved from a Tic-Tac-Toe project; legacy naming (`ttt_*` keys, JS globals) remains in places.

## Quick start

```bash
# From BoardGames/ (repository root)
dotnet build BoardGames.slnx
dotnet run --project src/BoardGames.App
```

Open the URL shown in the terminal (typically `https://localhost:7xxx`).

```bash
dotnet test tests/BoardGames.Tests
```

## Documentation index

| Document | Purpose |
|----------|---------|
| [Architecture](architecture.md) | Layers, data flow, DI, and design patterns |
| [Project structure](project-structure.md) | Solution layout, key files, and folders |
| [Adding a game](adding-a-game.md) | **Step-by-step guide** to implement and wire up a new game |
| [Game engine & moves](game-engine-and-moves.md) | Turn flow, move encoding, undo, game modes, CvC |
| [AI system](ai-system.md) | Strategies, difficulty, heuristics, hints |
| [UI & components](ui-and-components.md) | Blazor components, ViewModel binding, rendering |
| [3D rendering](3d-rendering.md) | Babylon.js board renderer, interop, animations, fallback |
| [Testing](testing.md) | Test organization, patterns, and how to add tests |
| [Hosting](hosting.md) | Azure Container Apps, the container image and deploying from CI |
| [Conventions & gotchas](conventions-and-gotchas.md) | Critical pitfalls, legacy quirks, known limitations |

## Supported games

| Game | Rules class | Move style | Default board |
|------|-------------|------------|---------------|
| Tic-Tac-Toe | `TicTacToeRules` | Placement | 3×3 (3D optional) |
| Draughts / Checkers | `DraughtsRules` (rule sets in `DraughtsVariant`) | Movement; a capture is played jump by jump; English, International, Brazilian, Russian or Pool rules | 8×8 (10×10 for International) |
| Take the Brain | `TakeTheBrainRules` | Movement | 7×8 (the printed board, in an 8×8 grid) |
| Connect Four | `ConnectFourRules` | Placement | 7×7 |
| Reversi | `OthelloRules` (id `Othello`) | Placement | 8×8 |
| Chess | `ChessRules` | Movement | 8×8 |
| Gomoku | `GomokuRules` | Placement; the "With captures" variant (Ninuki-renju) takes a flanked pair, and five pairs also wins | 15×15 |
| Breakthrough | `BreakthroughRules` | Movement | 8×8 |
| Battleship | `BattleshipRules` | Placement (shots) | 10×10 |
| Code Breaker | `CodeBreakerRules` | Placement (pegs) | 11×11 |
| Mancala (Kalah, Oware, Congkak) | `MancalaRules` | Placement (pick a pit; seeds in `Board.GetCount`); rules variants | 4×4 (14 cells used), 5×5 for Congkak (16) |
| Toguz Korgool | `ToguzKorgoolRules` (Mancala's engine) | Kyrgyz and Kazakh mancala: 9 pits, 9 stones; sowing starts in the emptied pit; even piles are taken; a pile made 3 can become a tuzdyk that banks for its owner. 82 wins | 6×6 (20 cells, plus the two tuzdyks) |
| Nine Men's Morris | `NineMensMorrisRules` | Placement, then movement (phases) | 7×7 (24 points used) |
| Hex | `HexRules` | Placement | 11×11 rhombus |
| Dots and Boxes | `DotsAndBoxesRules` | Placement (draw a line) | 11×11 grid = 5×5 boxes |
| Hnefatafl | `HnefataflRules` | Movement (rook-like); Tablut as a 9×9 variant | 11×11, or 9×9 for Tablut |
| Xiangqi | `XiangqiRules` (engine in `PalaceChess`) | Movement on the points; river and palaces | 10×10 grid, 9 columns used |
| Janggi | `JanggiRules` (engine in `PalaceChess`) | Movement (plus a pass move); four set-ups as variants | 10×10 grid, 9 columns used |
| Go | `GoRules` | Placement (plus a pass move) | 9×9, 13×13 or 19×19 |
| Chinese Checkers | `ChineseCheckersRules` | Movement (steps and hop chains), 2, 3, 4 or 6 players | 17×17 grid, 121-hole star |
| Backgammon | `BackgammonRules` | Roll (encoded move), then one move per die; Nard (Long Nardy) as variant 1 | 6×6 (points, bars, trays, dice cells) |
| Snakes and Ladders | `SnakesAndLaddersRules` | Roll only (encoded move), 2 to 6 players | 10×10 (squares 1–100; counts are bitmasks of the players on each square) |
| Ludo | `LudoRules` (geometry in `LudoBoard`) | Roll (encoded move), then move one token; a 6 rolls again; 2 to 4 players | 15×15 cross (counts hold each player's tokens as base-5 digits) |
| Rainbow Trail | `RainbowTrailRules` (deck in `CardDeck`) | Draw a card only (encoded move), 2 to 4 players | 10×10 (cells 0–73 the trail, counts are bitmasks of players; 80–96 the deck, last card and pile) |
| Knockabout | `KnockaboutRules` (Ludo's `LudoBoard`, deck in `CardDeck`) | Draw a card (encoded move), then move, swap or knock a token by the card's rule; Split Seven can take two moves; 2 to 4 players | 15×15 cross (counts as in Ludo; deck, pile, hand and split cells in the corners) |
| Patolli | `PatolliRules` | Aztec race round a 52-square cross with five beans (all five marks count 10); enter on a 1, captures only on the centre squares, arm ends throw again, triangles cost a throw; three stones each, or six | 14×14 grid: the cross, with piles, beans and turn state in the corners |
| Bao | `BaoRules` | Bao la Kiswahili: 4×8 pits, namua (seeds from hand into the inner row, capturing the pit opposite) then mtaji (sowing from the board); compulsory captures sown in from a kichwa, relay sowing, the nyumba's tax and safari; an empty inner row or no move loses | 8×8 grid: four rows of pits, then a row of hands and turn state |
| Shogi | `ShogiRules` | Japanese chess: captured pieces go to the captor's hand and drop back as theirs; optional promotion in the far three ranks (forced when a piece could never move again); no second pawn on a file, no pawn-drop mate; checkmate wins, fourfold repetition draws unless one side checked throughout | 11×11 grid: the 9×9 board inside, each side's hand on an outer row |
| Lines of Action | `LinesOfActionRules` | 12 pieces each on 8×8: a piece moves exactly as many squares as there are pieces on its line, jumping its own but not the enemy's, and captures by landing; join all your pieces into one group to win (the mover wins if both join) | 9×9 grid: a row of turn state, then the 8×8 board |
| Fanorona | `FanoronaRules` | 22 pieces each on the 9×5 alquerque grid: capture lines of pieces by approach or withdrawal (choosing when a step does both), compulsory, with optional chains that change direction every step and never revisit a point; one capture on the first turn; take every piece to win | 9×9 grid: a row of turn state, then the 9×5 board in the bottom 5 rows |
| Surakarta | `SurakartaRules` | 12 pieces each on 6×6: step one square any way; capture only by riding a circuit through at least one corner loop to the first piece met, which must be an enemy. 50 moves without a capture end it, more pieces winning | 6×6 (in a 7×7 grid under a state row) |
| Game of the Amazons | `AmazonsRules` | Four queens each on 10×10: a turn is a queen move, then an arrow fired from it like a queen (a second move from the same square) that blocks its square for good. A side that can't move loses | 10×10 (in an 11×11 grid under a state row) |
| Mū Tōrere | `MuTorereRules` | Māori: four pieces each on an eight-point star and its centre (pūtahi); move to the one empty point, along the ring or to or from the centre (into the centre only beside an enemy). A player who can't move loses. Solved: Hard plays perfectly | 3×3 (8 ring points + centre) |
| Hasami Shogi | `HasamiShogiRules` (on `SandwichRules`) | Japanese: nine pawns each move like rooks; sandwich enemy lines between two of yours, or hold both squares beside a corner. One piece or fewer loses; 60 quiet moves → more pieces wins | 9×9 (in a 10×10 grid) |
| Mak-yek | `MakYekRules` (on `SandwichRules`) | Thai: sixteen pieces each move like rooks; flank a single enemy, or step in between two to take both. Taking every piece wins; 60 quiet moves → more pieces wins | 8×8 (in a 9×9 grid) |
| Kolowis Awithlaknannai | `KolowisRules` (on `JumpChainRules`) | Zuni, reconstructed: a strip of triangles (`KolowisGrid`), 23 pieces each, steps any way along a line, compulsory chained jumps; take every piece or leave no move to win; 50 quiet moves draw | 47 points in an 8×8 grid (from cell 8) |
| Puluc | `PulucRules` | Maya: a row of nine, five warriors each, four corn kernels (none up counts 5); land on an enemy stack to take its warriors prisoner, and free your own; a stack past the far end comes home and its prisoners die; no free warriors left loses | 4×4: cells 0–8 the row, 9 and 10 the ends, 11 the thrower, 12 the kernels |
| L'Attaque | `LAttaqueRules` | Hermance Edan's 1909 game of hidden ranks (the one Stratego copied): arrange 36 pieces in secret, attack to reveal, capture the Flag. The first game with hidden pieces on both sides; the computer never peeks |
| Klondike Solitaire | `KlondikeRules` | The first card game, and the first for one player (`GameDescriptor.Solo`): the patience most people call solitaire. Seven columns built down in alternating colours, four foundations built up by suit, the stock turned one card at a time (or three, in the Draw three rules) with unlimited passes. The deal is the first move, numbered (`DealFrom` + 1–99,999) so a saved game replays to the same cards. O never has a move, so every turn comes back to the player; the modes are Play (PvC) and Watch (CvC), never online, and results stay out of the vs-computer tallies. Lost when no move can help, or after 300 moves without progress |
| FreeCell | `FreeCellRules` | Patience for one with every card face up: eight columns, four free cells, foundations by suit. Deals use the classic numbered-deal generator (`Shuffle`), so deal *n* matches everyone's deal *n*. A run moves as far as (free cells + 1) × 2^(empty columns) allows, and safe cards go home by themselves (in the rules and in the search alike). The computer (`Solver`) runs a best-first search for a whole solution and remembers it, so it doesn't search again each move. Lost when there's no move, or after 250 moves with nothing going home |
| Spider | `SpiderRules` | Two-pack patience: ten columns, one, two or four suits (the variant). A card goes on one rank higher, a run in one suit moves whole, the stock deals a card onto every column only when none is empty, and a king-to-ace run in one suit clears itself. The computer (`Table.Search`) looks ahead best-first, up to and including the next deal, treating face-down and newly dealt cards as unknown; it keeps its plan (`Plans`) and remembers positions it has played through (`Seen`, ignoring column order) so it never goes round in circles. While rows are left to deal, an empty column counts against a position, so it fills them and deals. Lost when there's no move, or after 200 moves with no card turned, run cleared or row dealt |
| Pyramid | `PyramidRules` | Patience of pairs adding to 13 (a king alone) off a 28-card pyramid kept in every other column of a 13-wide grid (`Peak`), the stock turned onto a waste three times through. Won by clearing the pyramid. The computer tries the orders of taking the pairs in view (and the waste cards already seen) for the most pyramid cards taken, turning the stock only when no pair is left |
| Mahjong | `MahjongRules`, `MahjongTile` | Hong Kong old style for four: 144 tiles with flowers and seasons, thirteen each, draw and discard; claims for chow (next seat only), pung, kong or a win, settled by priority with each seat's choice kept secret until all have chosen; concealed and added kongs draw from the back of the wall. Faan scoring with a 13-faan limit (`Faan`, `PointsFor`): the discarder pays double, or everyone on a self-drawn win. One round or a full game of four winds. Medium discards by shanten and then by how many unseen tiles help; Hard also pushes for a flush and widens its waits. The checker gives it a fair share of a quarter, and expects Hard to be only a little stronger |
| Mahjong Solitaire | `MahjongSolitaireRules` | Tile-matching patience for one on the Turtle (87, 36, 16, 4 and 1 tiles in five layers, all 144 tiles of a set). Places are kept in half-tile units (`Slot`): the bottom layer one cell per tile in rows 0–7, the upper layers in blocks below. A tile is free with nothing on it and nothing on its left or its right; free tiles of a kind match, flowers with flowers, seasons with seasons. Every deal can be won: `DealTiles` takes free pairs of places off the empty layout at random and gives each pair matching tiles. The computer (`Solver`) searches depth-first, takes the last two of a kind or all four without choosing, prunes positions where a kind can never pair up (`Jammed`, using what lies on what), restarts with a shaken order, and remembers the way it found (`Plans`). Over 200 deals Easy cleared 40%, Medium 99%, Hard all of them
| Focus | `FocusRules` | Sid Sackson's 1963 stacking game for two on an 8×8 board less three squares a corner (`IsSquare`), the middle 6×6 starting full in alternating pairs. Move the top n pieces of a stack you lead exactly n squares orthogonally, jumping anything; landing on a stack puts yours on top. Over five high the bottom pieces come off: your own to your reserve, the other side's captured. A reserve piece may be dropped on any square instead of moving. Lose when you lead no stack and have no reserve; drawn after `DrawAfter` (80) moves with nothing leaving the board. Each stack is its square's count (`Code`: a leading 1, then a bit a piece from the bottom, 1 = X); the reserves and captures are counts in the cut-off corners (56/57 for X, 7/6 for O), the quiet-move count in corner 0. The computer searches with alpha-beta on a compact copy of the position (Hard 3 plies, Medium 2, Easy 1 with random moves); over 10 games each, Hard beat Medium 10–0 and Medium beat Easy 10–0. |
| Hedgerow | `HedgerowRules` | A wall race in the family of Blockade and Quoridor, under its own name: two pawns cross a 9×9 garden to the far edge, each side planting up to ten two-square hedges that may not overlap, cross, or cut either pawn off (checked by breadth-first search). Pawns jump an adjacent pawn, or step to its side when a hedge or the edge is behind it. A 17×17 grid holds squares (even, even), gaps and crossings; every move is a click with from = -1, a square to step there or a gap to plant a hedge from it (`HedgeAt`). Each pawn's count is its hedges left (X's also counts turns, for the draw after 300). The computer searches pawn steps plus the hedges that cut the other pawn's shortest route (`Blocks`), scored by the difference in route lengths: Hard 3 plies, Medium 1, Easy mostly walks. Over 20 games, Hard beat Medium 18–2 and Medium beat Easy 19–1. |
| Nim | `NimRules` | Take any number of matches from one heap; clicking a match takes it and those to its right. Heaps 1-3-5-7 or 3-4-5 where the last match loses, or 3-4-5 where it wins (the variant). `LastCell` remembers who took last. Hard plays Bouton's formula (`WinningMove`: the binary XOR of the heaps, with the misère switch when only single matches would be left), Medium usually does, Easy takes at random |
| Peg Solitaire | `PegSolitaireRules` | The board puzzle for one (`GameDescriptor.Solo`, no deal to choose): jump a peg over its neighbour along a row or column into an empty hole, taking the jumped peg off; one peg left wins, stuck with more loses. English board of 33 holes from an empty middle, or European of 37 (the variant, drawn from `BoardSceneState.Variant`) from an empty d6, since an empty middle can't end on one peg there. The computer (`Solve`) runs a depth-first search over bit masks, remembering failed positions across searches, and keeps the way it found; Hard searches up to 3 million positions (both boards solve in about a second from the start), Medium 20,000, then both take the jump leaving fewest lonely pegs; Easy often guesses |
| Shut the Box | `ShutTheBoxRules` | The pub dice game for 2 to 4, a turn each at one box of tiles 1–9 (or 1–12, the variant and board size 10 or 13): roll two dice (one once the 7 and up are shut), shut open tiles adding up to the roll by clicking them (they shut when the picked ones make it), until a roll can't be made; the open tiles are the score. Shutting every tile wins at once, else the lowest score. Three rows show: the tiles (0 open, 1 picked, 2 shut), the dice and turn cell, the scores. The computer shuts a whole set at once (`ShutFrom` + mask). Hard plays the exact best for the lowest expected score (`ExpectedScores`, over every set of open tiles), averaging about 10.9 left over 400 turns; Medium takes the fewest, highest tiles (11.0), Easy any way (19.8) |
| Yacht | `YachtRules` | The 1930s dice game Yahtzee came from, for 2 to 4: five dice, up to three rolls a turn (a roll is `RollFrom` + the five faces, decided in `GetActions`), clicking dice to keep them (the computer sets all its keeps at once with `KeepFrom` + a mask), then one box of the score card filled. Two cards (the variant, and the board size): the 1938 twelve boxes (14×14), or the modern thirteen with the 63-point bonus, Yacht bonuses and the joker (17×17). Row 0 holds the dice and the cup; each later row is a line of the card, a column a player; open boxes are pencilled in (`Miss`) after a roll. The computer (`Planner`) values each hand of five by its best box less that box's usual score, and each keep by averaging every way the rest can fall: Hard looks over both rolls left, Medium one, Easy keeps its commonest face. Over 40 games of three, Hard averages most |
| Whist | `WhistRules` | Short whist for two partnerships (X and player 3 against O and player 4): thirteen each, the dealer's last card turned up for trumps (`TrumpCardCell`, taken up when the dealer plays), follow suit or trump, a point for each trick over six, to 5 or 10, honours not scored. Medium plays the old maxims (second hand low, third hand high, don't beat your partner, trump when the other side is winning); Hard plays each legal card out against guessed hands. The checker gives it a fair share of a half, as two sides |
| Hearts | `HeartsRules` | Four-player Hearts (Black Lady) to 100 or 50: the three-card pass (left, right, across, keep), the 2♣ lead, following suit, no points on the first trick, breaking hearts, 1 a heart and 13 for the Q♠, and shooting the moon. Lowest score wins. Medium passes its most dangerous cards, ducks, and dumps the queen and high hearts; Hard plays each legal card out against guessed hands that respect who has shown out of a suit. Four players only, so `GameDescriptor.DefaultPlayers` is 4 and `Online` is false (rooms seat two) |
| Cribbage | `CribbageRules` | Two-player six-card Cribbage to 121 (or 61), hand after hand on one board: two each to the crib, the cut (his heels), the play to 31 (`PegPoints`: fifteens, pairs, runs, goes and the last card, with goes worked out automatically by `Advance`) and the show (`ShowPoints`: fifteens, pairs, runs, flushes and nobs). The first to reach the target wins at once; `DescribeResult` notes a skunk. Medium keeps the four that score best alone and takes the most points in the play; Hard averages each four over every starter, counts what it gives the crib, and weighs the opponent's best reply |
| Gin Rummy | `GinRummyRules` | One hand of two-player Gin: take or pass the upcard, then draw from the stock or the discards and discard; knock with 10 or less deadwood (`Best` finds the melds that leave the least), gin with none. The defender lays off automatically (`LayOff`); undercuts and gin score 25 extra, and two cards left in the stock voids the hand. `DescribeResult` puts the score under the board. Medium takes discards that lower its deadwood and knocks at once; Hard also weighs each card's chances to meld and avoids feeding the cards its opponent took |
| Crazy Eights | `CrazyEightsRules` | Shedding game for 2 to 4 players: follow suit or rank, eights are wild and call a suit, draw until you can play, pass once the stock is empty; first out wins, or the lowest hand if everyone passes. Hands are hidden like Dominoes'. Medium keeps its eights and follows its longest suit; Hard (`Simulate`) tries each play against guesses at the hidden cards that respect the suits each player has drawn on, and plays each guess out Medium's way |
| Golf | `GolfRules` | Patience of seven face-up columns played one rank up or down onto a single foundation; Classic puts nothing on a king, Turn the corner joins kings and aces. One pass through the stock. Medium plays the longest run in view; Hard (`Planner`) weighs each place to stop a run by the run the next stock card would likely start, averaged over the cards not yet seen |
| Pegbridge | `PegbridgeRules` | TwixT's idea (Alex Randolph, 1962) under this collection's own name: pegs on a 24×24 board link up a knight's move apart unless a link would cross another; bridge your two edges. Links place themselves and stay; pie rule |
| Threeways | `ThreewaysRules` | Havannah's rules (Christian Freeling, 1979) under this collection's own name: on an 8-a-side hexagon, win with a ring around any point, a bridge between two corners, or a fork joining three sides. Pie rule; the computer plays by random play-outs |
| Y | `YRules` | John Milnor's connection game of the early 1950s, found again by Schensted and Titus in 1953: join all three sides of a 13-a-side triangle of hexagons with one group. Never drawn; the pie rule evens out the first move. The computer plays by random play-outs |
| Overboard | `OverboardRules` | This collection's marble-shoving game, in the family of Abalone (1987): rows of up to three move along or sideways on a 61-hole hexagon, outnumber a row to shove it, push five off to win |
| Outbreak | `OutbreakRules` | The clone-and-jump game (Infection, 1988; Ataxx, 1990) under its own name: grow one square or jump two on a 7×7 dish, turning every enemy next to where you land; most pieces wins |
| Camelot | `CamelotRules` | George S. Parker's knights and men (World Camelot Federation rules) on 160 squares: plain moves, canters over your own pieces, compulsory chained jumps, the knight's charge; two pieces in the enemy castle wins |
| Lasca | `LascaRules` | Emanuel Lasker's 1911 draughts on the 25 light squares of a 7×7 board: a jumped piece goes under the jumper as a prisoner, jumping a column takes only its top piece (freeing what's under it), compulsory captures, promotion at the end of a move; you lose when you can't move |
| The Landlord's Game | `LandlordsGameRules` | Lizzie Magie's 1904 patent, for 2 to 4: two dice round 40 spaces; buy or rent free lots, pay rent on others', $5 necessities and fares, franchises, luxuries, the legacy, No Trespassing to jail; $100 notes against lots when short, the poorhouse when there's nothing to borrow on; after five (or three) rounds the richest wins | 11×11: the outer ring is the track (owner = lot holder, count = players there); inside, the dice, the turn and phase, the treasury, and each player's purse, rounds, notes, tickets and jail cells |
| Yoté | `YoteRules` | West African: 12 pieces each in hand; place one or step a piece; a jump captures and takes a second enemy piece, from the board or the hand. No pieces loses; 3 or fewer each is a draw; 50 quiet moves (placing doesn't count) → more pieces wins | 5×6 (in a 6×6 grid) |
| Dominoes | `DominoesRules` | The draw game with a double-six set, 2 to 4 players: shuffle and deal is a move (seeded, so replays deal the same tiles); highest double leads; match an end, draw when stuck, pass when the boneyard is empty. First out wins; a blocked line goes to the fewest pips. Other hands stay face down | 14×14 grid (boneyard, line of 55, hands) |
| Kōnane | `KonaneRules` | Hawaiian checkers on a full 6×6, 8×8 or 10×10 board: Black lifts a stone from the centre or a corner, White one beside the hole, then every move is an orthogonal jump that may carry on in a straight line; whoever can't move loses | (N+1)×(N+1) grid: a counting row, then the N×N board |
| Alquerque | `AlquerqueRules` | 12 men each on the 5×5 alquerque board; steps never go back, jumps go any way and are compulsory, and a piece keeps jumping while it can; no men or no move loses, 50 quiet moves draw | 6×6 grid: a counting row, then the 5×5 board (as Bagh Chal) |
| Hare and Hounds | `HareAndHoundsRules` | 3 hounds (move first, never backwards) against 1 hare on 11 points; the hounds trap the hare, the hare gets past them or waits out 10 stalling moves. The computer solves it exactly | 5×5 grid: the board in the bottom 3 rows, a counting row on top |
| Aadu Puli Aattam | `AaduPuliRules` | Bagh Chal's rules (`TigersAndGoatsRules`) with 3 tigers and 15 goats on the 23-point triangle board; tigers need 5 goats, or all 15 as a rules choice | 6×6 grid: a counting row, then the triangle's points (`HuntBoard.FromLines`) |
| Bagh Chal | `BaghChalRules` | Asymmetric: goats are placed (moves from -1), then move; tigers step or jump to capture, one a turn; 5 taken or every tiger blocked | 6×6 grid: a counting row, then the 5×5 alquerque board (`AlquerqueGrid`), 5 columns in play |
| Fox and Geese | `FoxAndGeeseRules` | Asymmetric: geese step forwards or sideways, the fox steps or jumps to capture (chained jumps); trap the fox, or take geese until fewer than 4 remain; 13 or 17 geese | 7×7 grid, the 33-point cross (corners hold turn state) |
| Game of Goose | `GooseRules` | Roll two dice (encoded move); no choices. Geese, bridge, inn, well, maze, prison, death; exact finish counting back | 9×9 grid, 8 columns in play (`BoardShape`): the spiral, and a row that keeps the turn |
| Senet | `SenetRules` | Throw four sticks (encoded move, a bit mask), then move one piece; 1, 4 and 5 throw again; swaps, guards, blockades, the houses | 10×10 grid, 4 columns in play (`BoardShape`): three rows plus the borne-off piles |
| Royal Game of Ur | `UrRules` | Throw four pyramid dice (encoded move, a bit mask), then move one piece; rosettes throw again | 8×8 grid, 3 columns in play (`BoardShape`); start and finish piles in the board's gaps |
| Pachisi | `PachisiRules` (geometry in `PachisiBoard`) | Cowrie throw (encoded move), then move one piece; grace throws throw again; 2 to 4 players, partners in 4. Variant 1: two dice (Western rules) | 19×19 cross (counts hold two base-5 digits per player: out and back) |

## Core concepts (read these first)

1. **Plugin rules** — Each game implements `IGameRules`. The engine selects the active ruleset by `GameType`.
2. **Placement vs movement** — Placement games use `from = -1` and return `[-1]` from `GetAvailableMoves`. Movement games return source cell indices.
3. **Encoded moves** — History stores one `int` per move: `(from + 1) * 10000 + to`.
4. **MVVM orchestration** — `HomeViewModel` coordinates UI, AI scheduling, persistence, and animations; components stay thin.
5. **Scoped DI** — All game services are scoped per Blazor circuit (one browser session).

## For AI assistants extending this codebase

When asked to add or modify a game:

1. Read [Adding a game](adding-a-game.md) end-to-end before writing code.
2. Read [Conventions & gotchas](conventions-and-gotchas.md) — especially the `-1` sentinel rule and `GetValidDestinations` vs `GetAvailableMoves`.
3. Match existing patterns in a similar game (placement → `TicTacToeRules`; movement → `DraughtsRules`).
4. Add one entry to `GameCatalog.All` (registers the rules and lists the game everywhere) a rules page `Components/Help/{GameType}Help.razor` and a history page `Components/History/{GameType}History.razor`.
5. Add tests under `tests/BoardGames.Tests/Core/` and include the ruleset in integration test helpers.
6. Do **not** iterate `GetAvailableMoves` directly for placement games — always resolve destinations via `GetValidDestinations(board, -1, player)`.

## Tech stack

| Item | Detail |
|------|--------|
| Runtime | .NET 11 (`net11.0`), SDK pinned in `global.json` |
| UI | Blazor Server (Interactive Server) |
| Tests | xUnit, bUnit, Moq |
| Persistence | Browser `localStorage` and `sessionStorage` via `IBrowserStorage` (`BrowserStorage`) |
| Frontend assets | Bootstrap, custom CSS/JS in `wwwroot/` |
| Board rendering | Babylon.js 9 (WebGL, lazy-loaded from jsDelivr) with DOM-grid fallback |
