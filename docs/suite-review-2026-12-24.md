# Game suite review, 24 December 2026

The [weighted backlog](roadmap.md) records the recommended changes. Start with the Go pass and chess repetition bugs. For computer strength, prioritise Hnefatafl attack and Alquerque defence.

## Follow-up matches

| Game | Evidence | Interpretation |
|---|---|---|
| Hnefatafl | Medium attackers won 2 of 100. Hard attackers won 1 of 30 against Medium while Hard defenders won 29 of 30. | The pooled strength score hides weak attack. |
| Alquerque | Medium X won 39 of 50 with 11 draws. | Look for forced openings and missed defences before adjusting difficulty. |
| Hare and Hounds | Medium hounds won 16 of 100. Hard hounds won 30 of 30 against Medium. | Check Medium's random moves in losing branches. |
| Mū Tōrere | Medium X won 34 of 100 with 66 draws. Hard O drew all 30 against Medium. | Compare Medium replies with the existing solver. |
| Mak-yek | Medium X won 5, O won 2 and 20 were draws. | The original flag came from a single game. Measure repetition over more games. |
| Golf | Hard cleared 10 of 500 and Medium cleared 12 on the same deals. | No clear advantage in this sample. The generic checker counts losses as O wins. |

The 100-game runs used seed 301. The split-seat runs used seed 402, with 30 games per seat. Alquerque, Mak-yek and Golf used seed 502. A temporary checker printed each seat separately. Generic Medium randomness limits exact reproduction.

## Catalogue results

Ran CvcCheck in Release with `--games 12 --budget 12 --strength --seed 1` on default configurations. All games ran. The time budget shortened 22 Medium samples. No illegal moves or unfinished games were reported. The checker skips legality checks on some encoded actions. This screen cannot establish full rule compliance.

The table shows Medium results. For solo games X means a clear and O a loss. Other seats are grouped for multiplayer games. Hard also played Medium except in the two luck-only games. Pooled strength percentages are omitted because they can hide seat differences and misrepresent solo games.

The unit suite passed 1,891 of 1,892 tests under concurrent load. The 19×19 Go timing check took 6.5 seconds against a five-second limit and passed when rerun alone.

| Game | X wins · O wins · draws | Mean moves |
|---|---|---:|
| Aadu Puli Aattam | 0 · 0 · 4 | 88 |
| Alquerque | 4 · 0 · 0 | 53 |
| Backgammon | 6 · 6 · 0 | 165 |
| Bagh Chal | 5 · 0 · 7 | 89 |
| Baloot | 6 · 6 · 0 | 477 |
| Bao | 2 · 10 · 0 | 90 |
| Battleship | 8 · 4 · 0 | 112 |
| Belot | 6 · 6 · 0 | 484 |
| Breakthrough | 7 · 5 · 0 | 62 |
| Camelot | 1 · 2 · 0 | 120 |
| Carrom | 4 · 4 · 0 | 73 |
| Chamgonu | 6 · 3 · 3 | 64 |
| Chess | 2 · 3 · 1 | 122 |
| Chinese Checkers | 1 · 11 · 0 | 122 |
| Code Breaker | 12 · 0 · 0 | 6 |
| Concentration | 4 · 6 · 2 | 44 |
| Connect Four | 7 · 5 · 0 | 25 |
| Crazy Eights | 6 · 6 · 0 | 47 |
| Cribbage | 9 · 3 · 0 | 120 |
| Dominoes | 8 · 4 · 0 | 34 |
| Dots and Boxes | 5 · 7 · 0 | 60 |
| Draughts / Checkers | 1 · 5 · 6 | 127 |
| Fanorona | 9 · 3 · 0 | 58 |
| Farkle | 5 · 7 · 0 | 192 |
| Focus | 4 · 3 · 5 | 103 |
| Fourfold | 5 · 5 · 2 | 29 |
| Fox and Geese | 0 · 2 · 0 | 318 |
| FreeCell | 12 · 0 · 0 | 67 |
| Game of Goose | 4 · 8 · 0 | 37 |
| Game of the Amazons | 3 · 5 · 0 | 157 |
| Gin Rummy | 5 · 7 · 0 | 294 |
| Go | 1 · 2 · 0 | 99 |
| Golf | 0 · 12 · 0 | 43 |
| Gomoku | 5 · 7 · 0 | 90 |
| Goofspiel | 5 · 7 · 0 | 27 |
| Hare and Hounds | 1 · 11 · 0 | 23 |
| Hasami Shogi | 0 · 1 · 0 | 80 |
| Hearts | 3 · 5 (+4 others) · 0 | 676 |
| Hedgerow | 5 · 7 · 0 | 65 |
| Hex | 11 · 1 · 0 | 31 |
| Hnefatafl | 0 · 10 · 2 | 84 |
| Janggi (Korean Chess) | 0 · 1 · 0 | 120 |
| Klondike Solitaire | 6 · 6 · 0 | 99 |
| Knockabout | 5 · 7 · 0 | 261 |
| Kolowis Awithlaknannai | 0 · 1 · 0 | 144 |
| Kōnane | 2 · 10 · 0 | 44 |
| L'Attaque | 4 · 1 · 7 | 533 |
| Lasca | 4 · 7 · 1 | 143 |
| Letter Maze | 8 · 4 · 0 | 112 |
| Liar's Dice | 4 · 8 · 0 | 55 |
| Lines of Action | 5 · 5 · 1 | 55 |
| Ludo | 8 · 4 · 0 | 346 |
| Mahjong | 1 · 2 (+9 others) · 0 | 238 |
| Mahjong Solitaire | 12 · 0 · 0 | 73 |
| Mak-yek | 0 · 0 · 1 | 73 |
| Mancala | 5 · 6 · 1 | 20 |
| Minesweeper | 12 · 0 · 0 | 21 |
| Morabaraba | 4 · 0 · 8 | 105 |
| Mū Tōrere | 3 · 0 · 9 | 58 |
| Nim | 7 · 5 · 0 | 13 |
| Nine Men's Morris | 2 · 4 · 6 | 98 |
| Nonograms | 12 · 0 · 0 | 18 |
| Omweso | 7 · 5 · 0 | 18 |
| Outbreak | 8 · 4 · 0 | 80 |
| Overboard | 7 · 4 · 1 | 194 |
| Pachisi | 8 · 4 · 0 | 419 |
| Patolli | 7 · 5 · 0 | 231 |
| Peg Solitaire | 12 · 0 · 0 | 31 |
| Pegbridge | 2 · 4 · 0 | 27 |
| Puluc | 7 · 5 · 0 | 114 |
| Pyramid | 3 · 9 · 0 | 70 |
| Rainbow Trail | 6 · 6 · 0 | 24 |
| Reversi | 7 · 5 · 0 | 60 |
| Royal Game of Ur | 6 · 6 · 0 | 544 |
| Senet | 8 · 4 · 0 | 367 |
| Shires | 6 · 5 · 0 | 141 |
| Shogi | 2 · 2 · 0 | 101 |
| Shut the Box | 7 · 4 · 1 | 20 |
| Six Feathers | 7 · 5 · 0 | 113 |
| Snakes and Ladders | 7 · 5 · 0 | 55 |
| Spades | 5 · 7 · 0 | 480 |
| Spider | 8 · 1 · 0 | 133 |
| Sprouts | 0 · 3 · 0 | 7 |
| Surakarta | 6 · 2 · 1 | 103 |
| Take the Brain | 6 · 6 · 0 | 44 |
| The Landlord's Game | 8 · 4 · 0 | 90 |
| Threeways | 4 · 2 · 0 | 50 |
| Tic-Tac-Toe | 6 · 3 · 3 | 8 |
| Timberstack | 6 · 6 · 0 | 67 |
| Toguz Korgool | 6 · 6 · 0 | 67 |
| Ultimate Tic-Tac-Toe | 8 · 3 · 1 | 53 |
| Whist | 6 · 6 · 0 | 181 |
| Xiangqi (Chinese Chess) | 0 · 2 · 0 | 148 |
| Y | 3 · 9 · 0 | 28 |
| Yacht | 9 · 2 · 1 | 127 |
| Yoté | 3 · 2 · 1 | 111 |
