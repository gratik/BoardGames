# Rules and variants review, 24 December 2026

[Weighted findings](roadmap.md) · [Default game strength review](suite-review-2026-12-24.md)

## What ran

All 96 games were exercised. Forty have 100 named options between them, including their defaults. Nineteen support multiple player counts. The audit also included Tic-Tac-Toe at sizes 3 through 8, both flat and cubic.

A temporary .NET harness ran every offered combination through GameEngine in computer mode once on Easy (seed 42) and once on Medium (seed 24). The 248 configurations produced 496 finished games and 89,124 recorded actions. Each row below gives totals across its configurations. Seeds were supplied to strategies and rules with random constructors. Other randomness may vary.

Each run checked the selected destination against the rules on a copy of the preceding board. Code Breaker uses a whole-code computer action outside its human destination list. That exception was reviewed separately in ExecuteWholeCode. After restoring each history, the result, next player, action count, cell owners, piece types and counts matched. For solo games the table shows one human seat even though the engine uses two result slots.

The help review compared the catalogue options, player counts and draw limits with local help and rules. Focused tests checked full boards, repeated mills, imported Go scoring, clock carry-over, final tied bids and column height. The backlog includes reproduction details. Matching a replay does not prove a rule correct. This review did not independently certify regional rules, exercise every branch, test online synchronisation or wait for real-time quiz deadlines.

## Coverage by game

| Game | Options tested | Seats | Configurations | Easy actions | Medium actions |
|---|---|---|---:|---:|---:|
| Aadu Puli Aattam | Tigers need 5 goats · Tigers must take all 15 | 2 | 2 | 190 | 170 |
| Alquerque | Standard | 2 | 1 | 50 | 45 |
| Game of the Amazons | Standard | 2 | 1 | 140 | 158 |
| Backgammon | Backgammon · Nard (Long Nardy) | 2 | 2 | 601 | 469 |
| Bagh Chal | Standard | 2 | 1 | 28 | 43 |
| Baloot | Game to 152 · Short game to 76 | 4 | 2 | 583 | 514 |
| Bao | Standard | 2 | 1 | 77 | 94 |
| Battleship | Standard | 2 | 1 | 201 | 122 |
| Belot | Game to 151 · Short game to 76 | 4 | 2 | 597 | 583 |
| Breakthrough | Standard | 2 | 1 | 39 | 61 |
| Camelot | Standard | 2 | 1 | 25 | 89 |
| Carrom | Standard | 2 | 1 | 191 | 83 |
| Chamgonu | Standard | 2 | 1 | 87 | 27 |
| Chess | Standard | 2 | 1 | 319 | 68 |
| Chinese Checkers | Standard | 2, 3, 4, 6 | 4 | 1244 | 621 |
| Code Breaker | Standard | 2 | 1 | 11 | 6 |
| Concentration | 12 pairs (4 × 6) · 18 pairs (6 × 6) · The whole pack (4 × 13) | 2, 3, 4 | 9 | 1077 | 651 |
| Connect Four | Standard | 2 | 1 | 18 | 27 |
| Crazy Eights | Standard | 2, 3, 4 | 3 | 82 | 187 |
| Cribbage | Game to 121 · Short game to 61 | 2 | 2 | 260 | 156 |
| Dominoes | Standard | 2, 3, 4 | 3 | 97 | 95 |
| Dots and Boxes | Standard | 2 | 1 | 60 | 60 |
| Draughts / Checkers | English / American · International (10×10) · Brazilian · Russian · Pool checkers | 2 | 5 | 461 | 398 |
| Fanorona | Standard | 2 | 1 | 95 | 56 |
| Farkle | Game to 10,000 · Game to 5,000 | 2, 3, 4 | 6 | 793 | 1365 |
| Focus | Standard | 2 | 1 | 110 | 47 |
| Fourfold | Lines · Lines and squares | 2 | 2 | 44 | 62 |
| Fox and Geese | 13 geese · 17 geese | 2 | 2 | 430 | 392 |
| FreeCell | Standard | 1 | 1 | 258 | 53 |
| Gin Rummy | Game to 100 · One hand | 2 | 2 | 428 | 293 |
| Go | 9×9 · 13×13 · 19×19 | 2 | 3 | 839 | 829 |
| Golf | Classic · Turn the corner | 1 | 2 | 90 | 97 |
| Gomoku | Five in a row · With captures | 2 | 2 | 72 | 172 |
| Goofspiel | Ties: prize thrown away · Ties carry over | 2, 3 | 4 | 134 | 134 |
| Game of Goose | Standard | 2, 3, 4, 5, 6 | 5 | 126 | 224 |
| Hare and Hounds | Standard | 2 | 1 | 10 | 28 |
| Hasami Shogi | Standard | 2 | 1 | 130 | 103 |
| Hearts | Game to 100 · Short game to 50 | 4 | 2 | 1004 | 874 |
| Hedgerow | Standard | 2 | 1 | 61 | 49 |
| Hex | Standard | 2 | 1 | 101 | 29 |
| Hnefatafl | Hnefatafl 11×11 · Tablut 9×9 | 2 | 2 | 90 | 92 |
| Janggi (Korean Chess) | HEEH set-up · EHHE set-up · EHEH set-up · HEHE set-up | 2 | 4 | 735 | 1011 |
| Klondike Solitaire | Draw one · Draw three | 1 | 2 | 384 | 368 |
| Knockabout | Standard | 2, 3, 4 | 3 | 1381 | 1167 |
| Kolowis Awithlaknannai | Standard | 2 | 1 | 130 | 237 |
| Kōnane | 8×8 · 6×6 · 10×10 | 2 | 3 | 159 | 141 |
| The Landlord's Game | Five rounds (1904) · Three rounds | 2, 3, 4 | 6 | 685 | 663 |
| Lasca | Standard | 2 | 1 | 103 | 77 |
| L'Attaque | Standard | 2 | 1 | 327 | 82 |
| Letter Maze | 4 × 4, words of 3 letters or more · 5 × 5, words of 4 letters or more | 2, 3, 4 | 6 | 611 | 1030 |
| Liar's Dice | Ones are wild · No wild ones | 2, 3, 4, 5, 6 | 10 | 1026 | 1916 |
| Lines of Action | Standard | 2 | 1 | 40 | 42 |
| Ludo | Standard | 2, 3, 4 | 3 | 1894 | 2056 |
| Mahjong | One round (East wind) · Full game (four winds) | 4 | 2 | 2126 | 1050 |
| Mahjong Solitaire | Standard | 1 | 1 | 73 | 73 |
| Mak-yek | Standard | 2 | 1 | 73 | 240 |
| Mancala | Kalah · Oware · Congkak / Sungka | 2 | 3 | 114 | 89 |
| Minesweeper | Beginner (9×9, 10 mines) · Intermediate (16×16, 40 mines) · Expert (30×16, 99 mines) | 1 | 3 | 365 | 126 |
| Morabaraba | Standard | 2 | 1 | 125 | 27 |
| Mū Tōrere | Standard | 2 | 1 | 39 | 100 |
| Nim | 1-3-5-7 (last match loses) · 3-4-5 (last match loses) · 3-4-5 (last match wins) | 2 | 3 | 23 | 30 |
| Nine Men's Morris | Standard | 2 | 1 | 127 | 100 |
| Nonograms | 5×5 · 10×10 · 15×15 | 1 | 3 | 199 | 245 |
| Omweso | Omweso (Uganda) · Igisoro (Rwanda and Burundi) · Owela (Namibia) · Tsoro (Zimbabwe) · Tchouba (Mozambique) | 2 | 5 | 226 | 121 |
| Reversi | Standard | 2 | 1 | 60 | 59 |
| Outbreak | Standard | 2 | 1 | 9 | 83 |
| Overboard | Standard | 2 | 1 | 138 | 207 |
| Pachisi | Cowries (traditional) · Two dice (Western) | 2, 3, 4 | 6 | 3545 | 3761 |
| Patolli | Three stones · Six stones (the full game) | 2 | 2 | 750 | 701 |
| Pegbridge | Standard | 2 | 1 | 46 | 475 |
| Peg Solitaire | English (33 holes) · European (37 holes) | 1 | 2 | 54 | 60 |
| Puluc | Standard | 2 | 1 | 52 | 98 |
| Pyramid | Standard | 1 | 1 | 67 | 67 |
| Rainbow Trail | Standard | 2, 3, 4 | 3 | 111 | 106 |
| Senet | Standard | 2 | 1 | 414 | 390 |
| Shires | Full game (70 tiles) · Short game (40 tiles) | 2, 3, 4 | 6 | 666 | 664 |
| Shogi | Standard | 2 | 1 | 312 | 143 |
| Shut the Box | Nine tiles · Twelve tiles | 2, 3, 4 | 6 | 154 | 210 |
| Six Feathers | Short: three feathers · Full: six feathers · Short, no timer · Full, no timer | 2, 3, 4, 5, 6 | 20 | 13168 | 5072 |
| Snakes and Ladders | Standard | 2, 3, 4, 5, 6 | 5 | 672 | 417 |
| Spades | Game to 500 · Short game to 300 | 4 | 2 | 2736 | 684 |
| Spider | One suit · Two suits · Four suits | 1 | 3 | 734 | 445 |
| Sprouts | 3 spots · 2 spots · 4 spots · 3 spots, last move loses | 2 | 4 | 28 | 29 |
| Surakarta | Standard | 2 | 1 | 56 | 140 |
| Take the Brain | Standard | 2 | 1 | 90 | 85 |
| Threeways | Standard | 2 | 1 | 50 | 51 |
| Tic-Tac-Toe | 3–8, flat and 3D | 2 | 12 | 1223 | 1393 |
| Timberstack | Standard | 2 | 1 | 24 | 65 |
| Toguz Korgool | Standard | 2 | 1 | 187 | 104 |
| Ultimate Tic-Tac-Toe | Standard | 2 | 1 | 41 | 48 |
| Royal Game of Ur | Standard | 2 | 1 | 327 | 436 |
| Whist | Short whist to 5 · Long whist to 10 | 4 | 2 | 848 | 424 |
| Xiangqi (Chinese Chess) | Standard | 2 | 1 | 456 | 135 |
| Y | Standard | 2 | 1 | 32 | 28 |
| Yacht | Yacht (1938) · Modern score card | 2, 3, 4 | 6 | 1239 | 1187 |
| Yoté | Standard | 2 | 1 | 99 | 134 |
