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
- Fire-and-forget tasks (`CvcScheduler`) run on thread pool
- UI updates from background work must use `InvokeAsync(StateHasChanged)`
- `ConfigureAwait(false)` in `GameEngine` handlers may run off the Blazor sync context

---

## 7. Game-specific limitations

### Chess (`ChessRules`)

- Simplified rules: no check/checkmate/stalemate
- King capture = win
- Auto-queen promotion
- `CheckResult` mostly returns `InProgress`

### Connect Four (`ConnectFourRules`)

- Uses square grid (`Size × Size`), not standard 7×6
- Gravity applied in rules but board is square

### Battleship (`BattleshipRules`)

- Uses the standard placement sentinel (`GetAvailableMoves` → `[-1]`); targets come from `GetValidDestinations(board, -1, player)`
- Both fleets share one board (arcade variant) with fog-of-war rendering in `GameCell`
- Fleet layout is **deterministic** (fixed positions per player) so undo/restore replays stay consistent
- X fleet occupies the top rows; O fleet occupies the bottom rows

### Code Breaker (`CodeBreakerRules`)

- Uses the placement sentinel; interactive cells for the active guess row come from `GetValidDestinations`
- 11×11 grid: guess columns 0–3, submit at column 4, feedback at columns 4–7 after submit, row marker at column 10, secret code at indices 110–113
- Secret cells are hidden in the UI (`GameCell`: index ≥ 110)
- Feedback is calculated when the player clicks submit (column 4), not automatically on filling the last peg

### Draughts / complex movement

- Undo replays history without capture metadata — multi-jump sequences may not restore correctly

---

## 8. InitializeBoard size guards

Several rules silently no-op if board size doesn't match expectations:

```csharp
if (board.Size != 8) return;  // Chess, Draughts, etc.
```

Wrong `BoardSize` in ViewModel = empty board with no error.

---

## 9. PieceType reuse

`PieceType` is shared across all games. Values include chess pieces, battleship ships, Mastermind pegs, and Take the Brain characters. Adding new values requires updating `GameCell.razor` rendering.

---

## 10. Legacy naming

| Legacy | Modern context |
|--------|----------------|
| `ttt_game_state` | All games' saved state |
| `tttSound`, `tttEffects` | Sound/effects for all games |
| `tttStorage` | Stats for all modes |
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

- `AiMoveEvaluation.Index` is destination-only
- `WeightedStrategy.GetMoveEvaluations` block simulation is simplified
- Heatmap on movement games may highlight wrong cells

---

## 13. Test vs production registration

`GameEngineTests` registers 3 rulesets. Production `Program.cs` registers 10. Tests for other games test rules classes directly, not through a subset engine.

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

---

## Quick reference: game classification

| Category | Games | `GetAvailableMoves` | UI clicks |
|----------|-------|---------------------|-----------|
| Placement (sentinel) | TTT, Connect Four, Othello, Gomoku, **Battleship**, **Code Breaker** | `[-1]` | 1 click (targets from `GetValidDestinations`) |
| Movement | Draughts, Chess, Take the Brain, Breakthrough | Source indices | 2 clicks |

---

## Debugging checklist

When something breaks after your change:

1. Does the game type appear in `Program.cs` DI registration?
2. For placement games, are you using `GetValidDestinations` (not raw `GetAvailableMoves`) for cell indices?
3. Does `CheckResult` return correct state after your move?
4. Does AI have legal moves (`GetAvailableMoves` + `GetValidDestinations` both non-empty)?
5. Does `OnGameStateChanged` complete without throwing (check logs)?
6. For CvC, is the next move scheduled after each move?
7. Do tests pass? Run `dotnet test` before committing.
