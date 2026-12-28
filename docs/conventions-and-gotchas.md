# Conventions & Gotchas

Critical knowledge for developers and AI assistants working on this codebase. Read this before making changes.

---

## 1. The `-1` placement sentinel

**Most important convention in the project.**

Placement games (Tic-Tac-Toe, Connect Four, Othello, Gomoku) use a sentinel value:

| Method | Returns |
|--------|---------|
| `GetAvailableMoves(board, player)` | `[-1]` — means "select a destination" |
| `GetValidDestinations(board, -1, player)` | Actual empty cell indices |
| `ExecuteMove(board, -1, to, player)` | Place at `to` |

The UI checks `GetAvailableMoves().Contains(-1)` to enable single-click mode.

### Common mistake

Iterating `GetAvailableMoves` and using values as cell indices:

```csharp
// WRONG — will try to move to index -1
foreach (var to in rules.GetAvailableMoves(board, player))
    rules.ExecuteMove(clone, -1, to, player);

// CORRECT
foreach (var to in rules.GetValidDestinations(board, -1, player))
    rules.ExecuteMove(clone, -1, to, player);
```

This bug previously broke CvC after the first move in `ComputeSpecialHighlights`. Any code simulating moves must use `GetValidDestinations`.

---

## 2. Encoded move history

Moves are stored as `(from + 1) * 10000 + to`.

- Placement: encoded value equals `to` (since `from = -1`)
- Hints and AI visualization use `move % 10000` (destination only) — incomplete for movement games

---

## 3. Player conventions

| Rule | Detail |
|------|--------|
| X always starts | `CurrentPlayer = Player.X` on new game |
| PvC roles | X = human, O = AI (hardcoded) |
| Stats perspective | X win = increment win; O win = increment loss (human-centric) |
| CvC names | Both players get random AI names |

---

## 4. Rules classes are scoped services

`IGameRules` implementations are registered as scoped DI. Some cache per-board data in instance fields (e.g. `_winningLines` in TicTacToeRules). One instance exists per Blazor circuit — do not share mutable state across circuits.

---

## 5. CvC scheduling pitfalls

- `CvcScheduler.Schedule` always cancels any pending scheduled move before creating a new one
- Next move is scheduled in `OnGameStateChanged` — if that handler throws before the schedule line, CvC stops
- `StartNewGameAsync` also schedules the first move directly (line 236) in addition to the schedule triggered by `StartGame`'s state change event
- Do not block or throw in `OnGameStateChanged` for in-progress CvC games

---

## 6. Blazor Server specifics

- JS interop requires browser context — load/save in `OnAfterRenderAsync(firstRender: true)`
- View-model state changes only on the circuit's dispatcher: no `Task.Run`, `ContinueWith` on the default scheduler, or `async void` for view-model work. Events from another circuit (online rooms) go through `DispatchAsync` (see *Blazor Server considerations* in `architecture.md`).
- Loops and timers in the view model use `NewLoopToken()` or `DelayAsync`, so they stop when the page is closed.
- Components re-render with `InvokeAsync(StateHasChanged)` when the view model raises `StateChanged`.
- A **string** parameter needs `@` to take a C# value: `Mode="@ViewModel.Mode"`. Without it Razor passes the text itself ("ViewModel.Mode"), with no warning. Other parameter types take C# either way. This hid the AI overlay for good (fixed 2026-12-17; `HomeTests.AiVisuals_ColourTheCells_AsSoonAsTheyAreTurnedOn`).

---

## 7. Game-specific limitations

### Chess (`ChessRules`)

- Full legal-move generation: moves that leave your king in check are rejected; checkmate wins and stalemate draws
- Castling and en passant are supported (see "Chess special moves" below)
- Promotion choice is encoded in the destination: `square + ChessRules.PromotionStride × choice` (stride 64; choice 0–3 = queen, rook, bishop, knight, see `ChessRules.PromotionMove`). `GetValidDestinations` lists the under-promotions as extra destinations beyond the board, so the AI can pick them and the engine accepts them; the view model hides them from highlights (`OnBoard`) and shows a picker instead (`PendingPromotion`)
- Draws that need the game so far (threefold repetition, 50-move rule) plus stalemate, checkmate and insufficient material are reported by `ChessRules.CheckHistory` (`IPositionHistoryRules`), which also gives the reason shown in the status bar. The 50-move draw is automatic (no claim). Search (minimax) does not see repetition
- `IsSquareAttacked` looks for an attacking pawn one row *behind* the square from the attacker's point of view (X pawns advance towards row 0, so an X pawn attacking row r stands on row r + 1)

### Connect Four (`ConnectFourRules`)

- Square 7×7 remains variant 0 for old games. Classic 7×6 leaves cells 0–6 unused so indices and gravity stay compatible.

### Battleship (`BattleshipRules`)

- Two oceans on a **10×10×2** board (`Depth = 2`): layer 0 (indices 0–99) is X's fleet, layer 1 (100–199) is O's. `HomeViewModel.BoardConfig` forces depth 2; old single-grid saves are discarded on load
- Phases are derived from the board: X places a fleet, then O, then battle (X fires first). Placement and shots both use the placement sentinel `-1`
- A whole random fleet is one move with `from = BattleshipRules.RandomFleetBase + seed`; the seed lives in the move history, so undo/restore replays the same layout. `BattleshipRules.GetActions` offers it as the "Random fleet" button while the player is placing
- Hits/misses are marked on the **target** grid and owned by the shooter
- Fog of war is applied by `PieceVisibility`: in PvC you always see your own fleet; in PvP a fleet shows only on its owner's turn
- The computer (`IAiMoveProvider`) only uses its own hits and misses — never the hidden fleet

### Code Breaker (`CodeBreakerRules`)

- O is the **code maker**, X the **code breaker**. The game opens with O setting the secret (cells 110–113, lock button at 114), so O moves first — `GameEngine` starts with O whenever X has no legal move
- 11×11 grid: guess columns 0–3, submit at column 4, feedback at columns 4–7 after submit, row marker at column 10
- Computer play submits a whole code/guess in one move: `from = CodeBreakerRules.EncodedMoveBase + code` (code = 4 base-6 digits). `CodeBreakerSolver` never reads the secret; Hard uses Knuth's minimax (≤ 5 guesses)
- The secret is visible only to the code maker (PvC human playing O, or PvP during setup) and to everyone once the game ends
- The breaker keeps the turn across clicks; the view model only schedules the computer when `IsAiTurn`

### Mancala (`MancalaRules`)

- Seeds live in `Board.GetCount` / `SetCount` (a per-cell quantity added for Mancala; cloned and cleared by `UndoMove`). A non-empty pit is also marked with its side as owner
- Kalah layout on a 4×4 board: X pits 0–5, X store 6, O pits 7–12, O store 13; cell 14 is the **extra-turn marker**
- An extra turn works by making the opponent have no legal moves while the marker is set, so the engine keeps the turn with the mover — no engine changes needed
- When either row empties, the move that emptied it banks every remaining seed into its owner's store, so `CheckResult` only has to compare stores
- The computer (`IAiMoveProvider`) searches on a plain `int[]` copy with extra-turn-aware alpha-beta (Hard, depth 9; 6 for Congkak, whose relay sowing makes each move long)
- Rules variants by `Board.Variant` (`MancalaRules.Variants`): 0 Kalah, 1 Oware, 2 Congkak / Sungka, 3 Songo (sown clockwise, by decreasing index), 4 Ohvalhu (8 pits on a 7×7 board; closed pits, round and opener kept after the marker), 5 Congkak starting together. The layout is P pits a side: X pits 0…P−1, X store P, O pits P+1…2P, O store 2P+1, marker 2P+2. Congkak has 7 pits, so it needs a 5×5 board; the grid and 3D board take P from the board size (`MancalaRules.PitsFor`, `mancalaLayout` in `boards.js`)
- Oware: stores are never sown into; the end-of-game sweep is replaced by the feeding rule (a starving side that can't be fed ends the game, the other keeps its row) and `CheckHistory` ends a threefold-repeated position the same way. 25 captured wins at once
- Congkak: relay sowing (a last seed in a non-empty pit lifts it and sows on); otherwise Kalah's rules, including the sweep

### Nine Men's Morris (`NineMensMorrisRules`)

- The 24 points are cells of a 7×7 grid (`NineMensMorrisRules.Points`); the 16 mills are listed explicitly
- Spare cells hold state: cell 1/2 = men placed by X/O, cell 4 = "must remove" marker (owner), cell 5 = moves since the last capture (100 → draw)
- One game mixes move models: placing and removing use the `-1` sentinel; sliding/flying use real sources. `GetAvailableMoves` switches per turn, and the view model handles both
- Forming a mill sets the marker so the opponent has no moves and the mover keeps the turn to remove a man (same trick as Mancala's extra turn)
- A player who can't move on their turn loses, so `CheckResult` needs `playerToMove`

### Hex (`HexRules`)

- Cell (r, c) of an N×N grid is drawn as a rhombus: each row shifts half a hex right. The six neighbours are (r−1, c), (r−1, c+1), (r, c−1), (r, c+1), (r+1, c−1), (r+1, c), so diagonal grid neighbours (r±1, c±1 with the same sign) are *not* adjacent
- X joins top↔bottom, O joins left↔right; `GetWinningLine` returns the winning chain in path order, and the renderer traces it with `winPath`
- The computer scores positions by `Distance` (0-1 BFS: own stone 0, empty 1, opponent blocked) — the number of stones each side still needs

### Dots and Boxes (`DotsAndBoxesRules`)

- 5×5 boxes on an 11×11 grid: (even, even) dots, (even, odd) horizontal lines, (odd, even) vertical lines, (odd, odd) boxes
- A line is a `Mark` owned by whoever drew it; a claimed box is a `Pawn` owned by its claimer
- Completing a box sets the extra-turn marker on dot cell 0 (same trick as Mancala)
- The renderer gives line pieces an `h`/`v` variant from the row parity (`variantFor` in `pieceVariants.js`)

### Hnefatafl (`HnefataflRules`)

- X = 24 attackers (move first), O = 12 defenders + the king (`PieceType.King`); every piece moves like a rook
- Restricted squares: throne (60) and the four corners. Only the king stops on them; others may pass over the empty throne
- Capture is custodial and *active* (only the piece that just moved captures). Corners are hostile to all; the throne is hostile to attackers, and to defenders when empty
- The king falls only when surrounded on four sides (the throne can stand in for one); never on the edge. Reaching a corner wins for the defenders
- The no-capture draw counter lives in `Board.GetCount(0)`. `UndoMove` clears a cell's count, so `ExecuteMove` reads it before moving and writes it back after (a piece may stand on cell 0 in Tablut)
- **Tablut** is the 9×9 variant, chosen by board size (`IsTablut`, `HnefataflRules.Sizes`): 16 attackers, 8 defenders, no corners, the king escapes to any edge square (`IsEscape`). Beside or on the throne he needs four sides (three plus the throne); elsewhere two attackers sandwich him (`NearThrone`). `KingEscapeDistance` (corners or edge) drives the computer and the "open path" warning. The 3D board finds the throne and corners from the size and shades Tablut's escape edge

### Backgammon and Nard (`BackgammonRules`)

- Rolls are moves (`from = RollFrom + 10·d1 + d2`, `to = DiceCell`), so replays, undo and online games repeat the same dice. The dice still to use are the count of cell 28, as base-7 digits
- **Nard** (Long Nardy) is variant 1 (`Board.Variant`, `BackgammonRules.Variants`). Move generation works in each player's own point numbers (`Num`, `Index`: 24 is where they start, 1–6 home), which covers Backgammon's opposite directions and Nard's shared one with the same code
- Nard: X's head is cell 23, O's cell 11; both move to lower cells, O wrapping from 0 to 23, so O's home is cells 12–17. No hitting (one checker blocks), so the bars stay empty
- Nard's head rule needs state between the single checker moves of a turn: cell 30's count is how many checkers may still leave the head (set on the roll: 2 on a first roll of 6-6, 4-4 or 3-3, else 1). Cells from 29 up are never drawn in 3D
- The six-point wall is refused only when a move creates it (`IllegalPrime` after the step but not before), so a wall that became "illegal" because the enemy checker past it bore off doesn't freeze the player
- **Matches** are variants 2–4: cells 31–35 hold the match (scores, cube, stage), and doubling, taking, dropping and starting the next game are moves of their own (`DoubleFrom`, `TakeFrom`, `DropFrom`, `NextGameFrom`)

### Xiangqi and Janggi (`PalaceChess`, `PalaceChessRules`)

- Pieces stand on points, but the board is still a grid of cells: a 10×10 board with 9 columns used (`BoardShape.Columns`), one cell per point. Row 0 is O's back rank; X (Red in Xiangqi, Cho in Janggi) is at the bottom and moves first
- `PalaceChess` is the engine shared by both games: a 90-point array of signed piece codes (`Snapshot`), move generation, check detection and a negamax search with quiescence. `PalaceChess.XiangqiRules` and `.JanggiRules` are the two rule sets; the `XiangqiRules`/`JanggiRules` classes wrap them as `IGameRules`
- New piece types: `Advisor`, `Elephant`, `Cannon`. The horse is `Knight` and the chariot `Rook`. The glyph on each piece (C#: `PalaceChess.Glyph`; JS: `palaceGlyph` in `pieces.js`) must stay in step
- Xiangqi: flying-general rule, stalemate loses, perpetual check loses on the third repetition (other repetitions draw). The chasing rules are left out. Draw after 120 quiet plies or with no attackers left
- Janggi: no river; palace diagonals carry generals, guards, chariots, cannons and soldiers; cannons must jump to move and never over or onto a cannon; generals may face. A pass is `from = PalaceChessRules.PassFrom`, `to = 0` (not allowed in check). Double pass, threefold repetition or 200 quiet plies end the game on points (Han gets 1.5), so there are no draws
- The four Janggi set-ups (HEEH, EHHE, EHEH, HEHE) are the game's variants (`JanggiRules.Setups`, via `Board.Variant`), read from each player's own left

### Gomoku (`GomokuRules`)

- The "With captures" variant (`Variant` 1) takes a pair the new stone flanks; playing into a flank is safe. The pairs each side has taken are counts on cells 0 (Black) and 1 (White), which stay ordinary points, as Go's ko and pass counts do
- There's no capture tray: `CaptureTally` compares against the start position, which is empty in a placement game. The pairs taken show in the turn prompt (`DescribePhase`) instead
- The computer is the generic minimax (depth 2). The evaluation adds a growing bonus for pairs taken, so it grabs captures and heads for the fifth

### Go (`GoRules`)

- 9×9, 13×13 or 19×19: the board size is the rules variant (`GoRules.Sizes`), and every helper takes its size from the board (`Nb(s)` picks the neighbour table by point count). Online games use 9×9, like any variant game
- X = black (first), O = white with 6.5 komi on 9×9 and 7.5 on the bigger boards (`KomiFor`); area scoring (stones + territory), so no draws
- Passing is a move: `from = GoRules.PassFrom` (200000), `to = 0`. `GoRules.GetActions` (`IGameActions`) offers the Pass button. Move History labels it "Pass"
- State in counts: the ko point has count 1, and cell 0's count carries consecutive passes ×100. `SetState` clears and rewrites both on every move
- Only the simple ko is forbidden. A longer cycle (a triple ko) ends the game drawn, "no result", the third time the same stones come round with the same side to play (`IPositionHistoryRules.CheckHistory`, comparing stones only)
- The computer runs flat Monte-Carlo playouts (eyes are never filled), plus tactical priors for captures, atari rescues and self-atari, because random playouts alone undervalue them
- On 13×13 and 19×19 it first shortlists moves (`Shortlist`: within two points of a stone, or a star point; the best 24 on Medium, 40 on Hard) and spreads the 9×9 playout budget over the bigger board, so a move still takes about as long
- `BoardSceneState.Territory` is filled once the game is over, so the board can show each side's area

### Chinese Checkers (`ChineseCheckersRules`)

- Holes use axial coordinates (q, r), stored at `(r + 8) × 17 + (q + 8)` on a 17×17 grid; a hole is on the star when all cube coordinates are within ±8 and at most one is outside ±4 (121 holes)
- The six points are numbered 0–5 round the star (`Points`): near (r > 4), y < −4, q > 4, far (r < −4), y > 4, q < −4. `Along(point, cell)` measures progress towards the opposite point
- Seats by player count (`Seats`): 2 → points 0, 3; 3 → 0, 2, 4 (every goal is an empty point); 4 → 0, 1, 3, 4 (two opposite pairs); 6 → all. X always has the near point; `StartOf` / `GoalOf(player, players)` give a player's points. `boards.js` has the same `SEATS` table to tint the points in the players' colours
- `Reachable` returns single steps plus every hop-chain landing. The moving marble's own start hole counts as empty mid-chain
- Win = every goal hole occupied, at least one by you, and the rest only by the player who started there (anti-spoiling). Marbles of other players passing through don't count, otherwise a crowded six-player star hands out early wins. Move count for the draw (400 moves per two players: 600 for three, 1200 for six) is in `Board.GetCount(0)` (off the star)
- With two players a side with no move loses; with more, they just miss the turn (the engine skips them)
- Computer: distance to the goal tip, stragglers, marbles left at home, the distance to the nearest goal hole still to fill, and marbles parked in another player's goal. The last two stop the endgame stalling, where a lone marble shuffles sideways forever. Against several players it compares itself with the closest rival. Hard looks one reply ahead (the next player's)

### Patolli (`PatolliRules`)

- 14×14 grid holding a cross two squares wide; `Track` lists the 52 squares clockwise from the north-west centre square, and each side's step 0 is its own centre square (Blue at index 39, Red at 13). The corner quadrants hold the piles (waiting, home), the beans (`BeansCell`: owner = thrower, count = marks mask + 1), the thrower (`ThrowerCell`, count 1 = an extra throw) and lost throws (`PenaltyCell`, bit 1 Blue, bit 2 Red)
- Turn flow as in Ur: a throw is an action move from `ThrowFrom + mask`; with nothing to move the turn passes at once. A side that has lost its next throw is skipped once; if both have, the skips cancel
- The rules are a reconstruction (the sources describe the board, beans and betting only): enter on a 1, all five marks count 10, captures only on the centre squares, arm ends throw again, triangles cost a throw, overshooting the last square goes home. Variant 0 is three stones each (about 120 clicks a side); variant 1, the full game, six (about 230)
- The computer is Ur's kind: Easy random, Medium and Hard score each move (progress, capture, arm end, triangle, the odds of being hit on a centre square). Hard beats Medium about 60% of the time, which is about as far as skill goes in a game this lucky

### Bao (`BaoRules`)

- 8×8 grid: rows 0–3 are the pits (North outer, North inner, South inner, South outer); seeds are counts, with a `Mark` piece owned by the pit's side whenever a pit isn't empty. Cells 32 and 33 are the seeds in hand; the rest of row 4 keeps the turn's state. Internally each side's pits are a loop of 16, counterclockwise from the right kichwa, so inner pit k faces the opponent's inner pit 7 - k
- A turn can stop for a choice: the direction of a takasa sowing or the kichwa for a first capture (moves from -1 onto a pit, like Kōnane's lifts), or safari at the nyumba (actions). `TurnCell` keeps the mover, and while a choice waits the opponent has no moves, so the engine leaves the turn alone
- Where Wikipedia's account (de Voogt) is silent this version chose: the seed put in during namua stays in a capturing pit; the nyumba stops working when emptied; a takasa from the nyumba is always taxed; 300 turns is a draw and a turn stops after 2,000 seeds sown
- The computer searches whole turns (every chain of choices to the end of the turn): Easy 1 turn ahead, Medium 3, Hard 5; under 20 ms a move

### Shogi (`ShogiRules`)

- 11×11 grid: the 9×9 board in rows and columns 1–9. A count of 1 on a square marks a promoted piece. Each side's hand is one cell per kind (Black's on row 10, White's on row 0) holding a piece of that kind with the number held as its count; a drop is a move from that cell. `PieceType` gained `Lance`, `Silver` and `Gold` (added at the end, so saved games keep their numbers)
- When a move may promote but needn't, `ExecuteMove` makes it unpromoted and records the square in cell 0's count. While that's set neither side has moves, so the engine leaves the turn with the mover, who answers with the `Promote` / `Don't promote` actions (`PromoteFrom`, `DeclineFrom`)
- The engine works on int arrays (`Snapshot`/`Load`). Legality only tests the moves that can matter: everything when in check, king moves, and pieces on a line through their own king; drops out of check never need it. Pawn-drop mate is checked separately
- Fourfold repetition counts only positions without a promotion waiting, so the side to move alternates
- The computer: iterative deepening alpha-beta with capture quiescence. Easy 1 ply with slack, Medium 2, Hard 4 (about 0.2 s a move, 1.5 s at worst)

### Lines of Action (`LinesOfActionRules`)

- The 8×8 board fills the bottom 8 rows of a 9×9 grid (a1–h8), like Kōnane; row 0 keeps whose turn it is, who moved last (to settle a move that joins both sides) and the quiet-move count
- "Joined" means one group by 8-way adjacency (`Groups`). A side with no move passes, so `Apply` hands the turn on only if the other side can move
- The computer's evaluation rewards few groups, pieces close to their own centre (averaged per piece, so losing pieces isn't a bonus) and pieces off the edge. Moves towards the centre are searched first. Hard (depth 3) takes under a second a move

### Fanorona (`FanoronaRules`)

- The 9×5 board fills the bottom 5 rows of a 9×9 grid (a1–i5); `AlquerqueGrid` takes a column count for it. Row 0 keeps the turn's state: the chaining piece, its last direction, the points it has visited (as bits in two counts), whether the player is choosing approach or withdrawal, whose turn it is, quiet moves and whether the first turn is over
- A step that captures both ways moves the piece and waits: the player then picks a line with a move from -1 onto its nearest enemy piece. Stopping a chain is an action (`StopFrom`, the "Stop capturing" button), like Go's pass
- The computer's search doesn't spend depth on carrying on a chain or picking a line. "Must capture?" is worked out once per position, and "can this side move?" is just "does any piece have an empty neighbour" (a chain only carries on while it can capture). Without those, Hard took seconds a move in long endgames

### Surakarta (`SurakartaRules`)

- The 6×6 board sits in a 7×7 grid below a state row: `TurnCell` (1 when Black is to move) and `QuietCell` (moves since the last capture). `BoardShape` keeps 6 columns.
- `Circuits` lists the two loops as 24 points each (row, column, row, column round the board); a point on both lines of a circuit appears twice. `CaptureRoutes` walks every occurrence both ways and counts a loop each time it crosses from one side's line to the next. The moving piece's own square counts as empty, so a capture can pass back over where it started.
- Steps never capture. The renderer draws a capture flying the route (`SURA.route` in `boards.js`), loops and all, so it has to agree with `CaptureRoutes`.
- A side that can't move passes. After 50 quiet moves, or when neither side can move, more pieces wins and equal is a draw.

### Game of the Amazons (`AmazonsRules`)

- The 10×10 board sits in an 11×11 grid below a state row: `TurnCell` and `ArrowCell` (the queen's cell + 1 while its arrow is still to come). Arrows are `PieceType.Arrow`, owned by the side that fired them only for colour.
- A turn is two engine moves: the queen's move leaves the turn with the mover (the opponent has no moves while an arrow is owed), then the arrow. The view model keeps the queen selected after it moves (`KeepSelectedIfItMustGoOn`), so the next click fires.
- The computer plans the whole turn (queen and arrow) at once and caches the plan, so the arrow move it is asked for next is the one it chose. Game review skips Amazons: a two-move turn doesn't fit its search.


### Turn to Stone (`TurnToStoneRules`)

- Cells: row = ring (0 the doorways, 3 at the sisters' feet), column = spoke, clockwise from above. Row 4 keeps the state in counts: where they look, which way they turn, whose turn, hauls home, who moved last, the quiet-move clock
- A thief is a `Pawn`, with gold a `King`. A statue is `PieceType.Statue` with no owner; its count is who it was (0 = a fallen pillar)
- The third and fourth gangs' cells follow the rest of the state (`HomeCellOf`, `LastMovedCellOf`). How many thieves still wait outside isn't stored: it is two less the gang's statues
- The first move wakes the sisters (`WakeFrom` + where they look + 8 × where the pillars lie), so the start differs each game and replays agree. The same player then moves
- The rules came out of simulations, and each one earns its place: gold must be carried out (otherwise it is only a race), the thief who moved last rests (otherwise good players dither and most games never end), and the sisters turn back after a catch (that is where the changes of lead come from). Measure again before changing one
- The computer searches a small struct (`Position`), not the `Board`: Easy one move with one random in four, Medium two, Hard as deep as 0.7 s allows (up to eight). Measured 2026-12-24: Medium beat Easy in 95% of 900 games, Hard beat Medium in 179 of 180, and the first player won 49% between equals

### Mū Tōrere (`MuTorereRules`)

- A 3×3 grid: the centre is cell 4 and `Ring` lists the eight points in order round it. There is always exactly one empty point.
- A piece may move into the centre only if it has an enemy next to it on the ring. A player who can't move loses; the third repetition, or 100 moves, is a draw.
- The whole game is solved once (`Solve`, by retrograde analysis) and cached: Hard plays perfectly, so Hard against Hard always draws.

### Alquerque and Kolowis Awithlaknannai (`JumpChainRules`)

- Both play on an `IPointGraph`: `AlquerqueGrid` (the lattice of crosses, also used by Bagh Chal and Fanorona) or `KolowisGrid` (three offset rows joined into triangles; points are numbered row by row from cell 8, not by grid position, so the DOM grid doesn't look like the board). The jumped point comes from the graph's `Jumps`, not from halving the move.
- The first three cells hold the chain, quiet count and turn: no point may use them.

### Hasami Shogi and Mak-yek (`SandwichRules`)

- Both are thin classes over `SandwichRules`, which takes its size from `N` and its rules from `LinesCapture`, `CornerCaptures`, `Intervention` and `LosingCount`. Each keeps a static `Cell`/`IsSquare` for its own size for callers outside the rules.
- Mak-yek: 8×8 in a 9×9 grid, single-piece flanks, intervention takes both pieces stepped between, and only having none left loses.

#### Hasami Shogi

- The 9×9 board sits in a 10×10 grid below a state row (`TurnCell`, `QuietCell`); `BoardShape` keeps 9 columns.
- Captures are checked from the moved piece in four directions, plus corners: a piece in a corner is taken when both squares beside it are held. Moving in between two enemies is safe.

### Yoté (`YoteRules`)

- The 5×6 board sits below a state row: `TurnCell`, `QuietCell`, `RemoveCell` (the capturer's cell + 1 while a second piece is owed) and the two hand cells, each holding its count.
- A jump leaves the turn with the capturer, who then takes one more enemy piece (a move onto it, or onto the enemy's hand cell). The computer's search doesn't spend depth on that second take.
- Placing doesn't count towards the 50 quiet moves; without that, both computers kept pieces in hand and every game was drawn.
- Capture trays don't apply: pieces in hand aren't on the board for the tally to count.

### Dominoes (`DominoesRules`)

- The 14×14 grid holds the state row (turn seat, dealt, pass, the two end counts, the boneyard's size and one "lacks" bitmask per seat), the boneyard order (cells 14–41), the line of play (42–96, the lead at 69) and 21 hand slots per seat from 98. A tile is a count, `Code(l, r) = 1 + l·7 + r`.
- Shuffling and dealing is a move (`DealFrom` + a seed), so undo, replays and shared links deal the same tiles. Before the deal X's only move is to deal.
- Drawing (only when you can't play) keeps the turn; passing (only with the boneyard empty) moves it on. The lacks bitmasks record the numbers each seat passed on, which the Hard computer uses.
- Hidden information: `PieceVisibility` hides other players' hands (yours against the computer or online, the mover's otherwise). `BoardSceneState` sends hidden tiles as backs with count 0, and never sends the boneyard order. Game review skips Dominoes.
### Kōnane (`KonaneRules`)

- An N×N board (6, 8 or 10, the rules choice) sits in an (N+1)×(N+1) grid below a counting row holding `TurnCell`; `BoardShape` keeps N columns, so the points read a1 upwards whatever the size. The grid size is `KonaneRules.GridSize(N)`
- The opening lifts are moves from -1 onto the mover's own stone (the notation reads "d5 lifted"). A multi-jump in a straight line is one move from its start to where it stops, so there is no chain state. No capture tally: the opening lifts would count as captures

### Alquerque (`AlquerqueRules`)

- Bagh Chal's layout: a 6×6 grid, the board in the bottom-left 5×5 (a1–e5) below a counting row with `ChainCell` (the jumping piece's point + 1 mid-chain), `QuietCell` and `TurnCell`. The counters are counts on unowned cells, so the capture tally only sees men
- A chain keeps the turn by leaving `TurnCell` alone, as in Fox and Geese, and the computer's search doesn't spend depth on a jump that carries on. Steps may never go back (rows towards the mover's own side); jumps go any way

### Hare and Hounds (`HareAndHoundsRules`)

- The 11 points sit in the bottom three rows of a 5×5 grid (the ends are a2 and e2); the top row keeps `TurnCell` and `StallCell` (the hounds' moves straight up or down in a row; 10 lets the hare win). The lines are a `HuntBoard`
- The game can never repeat a position (hounds only go forward, or sideways a limited number of times), so the computer solves it exactly with a memoised search over (hare, hounds, side to move, stalls). Hard plays perfectly and always wins with the hounds; Medium chooses randomly 9% of the time as hounds and 25% as hare. Easy chooses randomly 60% of the time. `HareAndHoundsRules.Value` gives a position's perfect-play value

### Tiger hunt games (`TigersAndGoatsRules`: Bagh Chal, Aadu Puli Aattam)

- The rules, computer player and prompts live in `TigersAndGoatsRules`; each game gives its grid size, its board as a `HuntBoard`, the tigers' starting points, the number of goats and how many the tigers need. `HuntBoard.FromLines` builds a board from its lines listed point by point (a step is to the next point on a line, a jump to the one after); `HuntBoard.From(AlquerqueGrid)` builds the alquerque board
- Aadu Puli Aattam's 23 points sit in a 6×6 grid under the counting row: the apex is cell 8, rows 2–4 the three long lines (columns 0–5) and row 5 the base (columns 1–4). The tigers' target (5 or all 15) is `Board.Variant`

### Bagh Chal (`BaghChalRules`)

- `AlquerqueGrid` is the shared 5×5-with-diagonals geometry (points, lines, steps and jumps). It takes a `firstRow`: Bagh Chal's board sits in rows 1–5 of a 6×6 grid so that the default notation reads the points a1–e5; row 0 keeps `PlacedCell`, `TakenCell`, `QuietCell` and `TurnCell`, and column 5 is hidden (`BoardShape`)
- Goats are X and move first; placing is a move from -1 (like Nine Men's Morris), the only goat move until all 20 are placed. Tigers are O (`PieceType.King`). One capture a turn
- The computer searches 1, 2 or 4 moves (Easy, Medium, Hard). Keep the depths even: at 3, the goats' search ended on their own move, never saw the tiger's reply, and Medium goats lost every game
- Taken goats aren't counted from the board (they were never on it at the start), so the game doesn't use the capture trays; the 3D markers draw the hand and taken piles from the count cells

### Fox and Geese (`FoxAndGeeseRules`)

- A 7×7 grid without its 2×2 corners holds the 33 points; three corner cells keep turn state: `ChainCell` (fox's point + 1 while it must keep jumping; the geese then have no moves, so the engine leaves the turn with the fox), `QuietCell` (moves without a capture or a goose moving up, for the 50-move draw) and `TurnCell` (1 while the fox is to move, so "trapped" and "geese can't move" are only judged for the side to move)
- Geese are X and move first; the fox is O (`PieceType.King`). The variant (`Board.Variant`) picks 13 or 17 geese
- The computer searches whole moves (a chain of jumps counts as one ply) with alpha-beta: Easy 1 ply, Medium 3, Hard 5. The evaluation is from the geese's side, and what makes them trap the fox is `Roam`: the empty points the fox can reach and the geese it could jump from there (gaps in the wall). Rewarding geese for moving up instead made them walk past the fox and strand themselves in the top arm

### Game of Goose (`GooseRules`)

- Squares 0 (the start) to 63 spiral inwards round the top-left 8×8 of a 9×9 grid, so 8 columns are in play. Like Snakes and Ladders, a square's count is a bitmask of the players on it
- The last row keeps the turn, because missed turns break the engine's plain round-the-table order: `DiceCell` (count 10·d1 + d2), `RollerCell` (owner = who rolls next) and one status cell per player (turns still missed at the inn, or `Waiting` in the well or prison). Only the roller has a move
- A roll is `from = RollFrom + 10·d1 + d2`; `Journey` gives every stage (geese, bridge, maze, death, counting back from 63), and the JS `GOOSE.journey` mirrors it for the animation

### Senet (`SenetRules`)

- The 30 squares run down the first 3 columns of a 10×10 grid (row = place along the board, column = the board's row, snaking); column 3 holds each side's borne-off pieces (`OffCell`), so 4 columns are in play. Both players use the same square numbers
- A throw is `from = ThrowFrom + mask` (bit k: stick k white side up; no white sides scores 5). `SticksCell` and `ThrowerCell` work like Ur's dice and thrower cells; `ThrowerCell`'s count is 1 for an extra throw (1, 4, 5)
- Backward moves are only legal when no forward move is. A move into the House of Water records `to` = square 27; the piece lands on `SenetMove.Land` (15 or the nearest free square before it)

### Royal Game of Ur (`UrRules`)

- The board runs down the first 3 columns of an 8×8 grid (`BoardShape.Columns`): row = file along the board, column 0 X's side, 1 the shared middle row, 2 O's side. The side rows have no squares at files 4 and 5, so those cells hold each player's waiting (file 4) and finished (file 5) pieces as counts
- A piece's step is the same number for both players along the middle row (5–12), so threat checks compare steps directly
- A throw is `from = ThrowFrom + mask` (bit k: die k shows a marked tip). `DiceCell` (hidden column 3) keeps the last throw so the dice stay on the table; `ThrowerCell` says who throws next (count 1 after a rosette) and is empty while a throw waits to be used

### Pachisi (`PachisiRules`, `PachisiBoard`)

- A square's count holds every piece on it: two base-5 digits per player (going out, coming back up the shared middle column). Steps: -1 waiting, 0–6 down the middle column, 7–74 the loop, 75–81 back up, 82 home
- Traditional throws are moves `from = ThrowFrom + shells up`; grace throws (6, 10, 25) bring a piece out and throw again; partners with four players
- **Western dice rules** are variant 1 (`PachisiRules.Variants`). Rolls are `from = RollFrom + 10·d1 + d2`. The dice and bonus moves in hand share `ThrowCell` as a `Miss` piece (count = doubles this turn + 3 × amounts as base-21 digits; the renderer draws only amounts up to 6 as dice), and the doubles count rides on `ThrowerCell`'s count between rolls, so no extra cells are needed and the route animation sees nothing new
- Western pieces enter straight onto step 7 (their arm's end square), skipping the middle column; blockades are two pieces of one player on a square (`Blockade`), and the home column holds only that player's returning pieces, so it can't be blocked by anyone else

### Rainbow Trail (`RainbowTrailRules`) and card decks (`CardDeck`)

- `CardDeck` keeps a shuffled deck on the board so undo, replays and online games see the same cards: one cell per kind of card holds how many are left (piece `Mark`), and a pile cell holds the total. Drawing the last card refills the deck
- Which card comes next is picked when the move is offered (`GetActions`, `ChooseAiMove`) and stored in the move, `from = DrawFrom + card`, like a dice roll. Nothing random happens while a move is replayed
- Trail cells 0–73 hold a bitmask of the players on each (Start, stones 1–72, Rainbow's End); 80–94 are the deck counts, 95 the card just drawn (piece `Hit`, count = card + 1), 96 the pile
- The rules keep no turn state: every player always has a draw, so the engine passes the turn round the table

### Knockabout (`KnockaboutRules`)

- Ludo's board and seats (`LudoBoard`) and token encoding (base-5 digits per player); the deck is a `CardDeck` whose count cells are listed (1–5 and 15–20) since no 11 free cells sit in a row
- A turn is two moves: draw (`from = DrawFrom + card`, `to = HandCell`), then play the card. A card with no move is discarded as it is drawn and the draw passes on
- Split Seven's first part sets `SplitCell` (steps left × 1000 + the moved token's cell + 1) and keeps the card in hand, so only the mover has moves and the engine keeps the turn with them. A part is only offered if another token can then use the rest
- Positions are Ludo steps plus `BehindStart` (-2): the square behind a token's start is never reached going forward (tokens turn into their home row first), only by moving back. Forward from it goes to the start; back from the start goes towards the home row
- The second rule set, Island partners, is in `KnockaboutRules.Island.cs`. Its hands are secret, which `KeepsHandsPrivate(variant)`, `HidesInformation(game, variant)` and `IsVisible(…, variant)` tell; the first rule set hides nothing. The deal carries a number, and every card drawn follows from it (`SeedCell`). Two tokens of a side on a track square are a pair: no other state says so
- Trade Places offers both "move 11" and "swap" on the same target; moving 11 onto an opponent wins (it knocks them home), so that target is the move, never the swap

### Chess special moves

- Per-square counts on the board record castling and en passant state: 0 = unmoved, 1 = has moved, 2 = a pawn that just advanced two squares. The 2s reset to 1 at the start of every move, so en passant is only possible on the next turn
- Castling is generated only in legal-move generation (`AddCastling`), never in attack detection, so it can't recurse into `IsSquareAttacked`

### Turn order and the human's side

- Turns do not always alternate: a side keeps the turn when the opponent has no legal move (Othello passes, Code Breaker guesses, Battleship fleet placement). `GameEngine.NextTurn` handles this, and `RestoreGame` replays through passes
- `IGameEngine.HumanSide` (picked in the header in PvC) decides who the computer plays. Undo in PvC rewinds until it is the human's turn again
- PvC stats are recorded from the human's point of view

### Reversi keeps the `Othello` id

- The game is shown as **Reversi** (Othello is a trademark), but `GameType.Othello`, `OthelloRules`, `OthelloHelp` and the JS keys (`'Othello'` in pieces, music, ambience, backdrops) keep the old name. Saved records, achievements and settings are keyed by the enum name, so renaming it would lose players' progress

### Draughts / Checkers (`DraughtsRules`, `DraughtsVariant`)

- Five rule sets chosen by `board.Variant`: English / American (0), International 10×10 (1), Brazilian (2), Russian (3), Pool checkers (4). `DraughtsVariant` holds each one's flags (men capture backwards, flying kings, most captures, crowned mid-capture, crowning ends the move)
- A capture is played one jump per move. While a piece is mid-capture, cell 0 (a light square) holds its cell + 1 and only that piece may move, so the engine keeps the turn with the jumper; `CheckResult` is always in progress until the sequence ends
- Jumped pieces stay on the board with count 1 until the sequence ends (they block and can't be jumped twice), then are lifted together
- Cell 2 counts king moves in a row without a capture; 50 (25 each) is a draw
- The computer (`IAiMoveProvider`) searches whole turns, so a capture sequence counts as one ply (the generic minimax assumes turns alternate)

---

## 8. InitializeBoard size guards

Several rules silently no-op if board size doesn't match expectations:

```csharp
if (board.Size != 8) return;  // Chess, Draughts, etc.
```

Wrong `BoardSize` in ViewModel = empty board with no error.

---

## 9. PieceType reuse

`PieceType` is shared across all games. Values include chess pieces, battleship ships, Mastermind pegs, and Take the Brain characters. Adding new values requires updating `pieces.js` (3D) and `GameCell.razor` (DOM fallback).

---

## 10. Legacy naming

| Legacy | Modern context |
|--------|----------------|
| `ttt_game_state` | All games' saved state |
| `tttSound`, `tttEffects` | Sound/effects for all games |
| `tttStorage` | All browser storage (local and session), through `BrowserStorage` |
| Page title "Tic-Tac-Toe" | Multi-game platform |

Do not rename localStorage keys without a migration — users lose saved data.

---

## 11. Fork highlight logic (Tic-Tac-Toe)

`ComputeSpecialHighlights` and `HasForkOpportunity` in `HomeViewModel` use simplified fork detection:

- Counts multiple immediate winning cells, not true fork setups
- Simulation does not include opponent turns between moves
- Drives CvC camera flash effects — semantically approximate, not rigorous

When modifying this code, always use `GetValidDestinations(board, -1, player)`.

---

## 12. AI visualization limitations

- The overlay (*Appearance & AI Visuals* → AI Evaluation Overlay) scores the side to move with the current difficulty's strategy: Easy gives no scores, Medium 2 (win), 1 (block) or 0, Hard the minimax score. Turning it on or off updates the board at once (`RefreshAiEvaluations`).

- `AiMoveEvaluation.Index` is destination-only
- `WeightedStrategy.GetMoveEvaluations` block simulation is simplified
- Heatmap on movement games may highlight wrong cells

---

## 13. Test vs production registration

`GameEngineTests` registers 3 rulesets. Production `Program.cs` registers every game in `GameCatalog.All`. Tests for other games test rules classes directly, not through a subset engine.

When adding a game, update both production DI and test helpers (`HomeViewModelTests.CreateEngine`).

---

## 14. Exception handling silences failures

Several paths swallow exceptions:

| Location | Effect |
|----------|--------|
| `OnGameStateChanged` catch | Logs error; CvC scheduling skipped |
| `SaveGameStateAsync` catch | Game not persisted silently |
| `CvcScheduler` catch | AI move chain stops silently |
| `InvokeHandlerAsync` catch | Individual handler failure logged |

When debugging "game stopped responding", check logs for swallowed exceptions first.

---

## 15. Code style conventions

- Services and rules classes are `sealed`
- Config/stats use `record` types
- Async methods return `Task` (not `void`), except fire-and-forget event handlers explicitly marked
- Comments explain non-obvious business logic only
- New game rules go in `Core/Services/{Name}Rules.cs`
- Tests mirror source structure under `tests/BoardGames.Tests/`
- Line endings: `.gitattributes` sets `* text=auto`, so text files are stored with LF and checked out with your platform's endings. Images are marked `binary`. The vendored Babylon.js and earcut files under `wwwroot/lib` are `-text` and must stay byte-for-byte identical: their SRI hashes in `wwwroot/js/board3d/babylonLoader.js` would stop matching if Git rewrote them

---

## Quick reference: game classification

| Category | Games | `GetAvailableMoves` | UI clicks |
|----------|-------|---------------------|-----------|
| Placement (sentinel) | TTT, Connect Four, Othello, Gomoku, **Battleship**, **Code Breaker** | `[-1]` | 1 click (targets from `GetValidDestinations`) |
| Movement | Draughts, Chess, Take the Brain, Breakthrough | Source indices | 2 clicks |

---

### Card games on `CardRules`
Traditional card games share `Core/Services/Cards`. A game works on a `CardTable` (hands, table, stock, plates, scores) and describes its moves as whole-number codes: under 100 plays that card, anything else is a call or a play of its own. `CardRules` turns codes into board moves, buttons, hidden cards, notes and a computer player (Hard deals the unseen cards out many times and plays each choice on with `Policy`). `TrickRules` adds tricks. `SoloRules` adds a lone player, a contract and a talon. `FishingRules` takes cards from the table by number, and `ClimbingRules` finds every combination a hand can play; the player picks cards and presses Play. `Numbers` from `CardTable.Free` on are the game's own and are cleared at each deal; whatever must last from hand to hand goes in the spare `Score` places. The words on the plates are listed twice, in `CardWords.PlateWords` and `board3d/traditional/cards.js`: only add at the end.

## Debugging checklist

When something breaks after your change:

1. Does the game have an entry in `GameCatalog.All` (which also registers its rules in DI)? `GameCatalogTests` checks this
2. For placement games, are you using `GetValidDestinations` (not raw `GetAvailableMoves`) for cell indices?
3. Does `CheckResult` return correct state after your move?
4. Does AI have legal moves (`GetAvailableMoves` + `GetValidDestinations` both non-empty)?
5. Does `OnGameStateChanged` complete without throwing (check logs)?
6. For CvC, is the next move scheduled after each move?
7. Do tests pass? Run `dotnet test` before committing.
