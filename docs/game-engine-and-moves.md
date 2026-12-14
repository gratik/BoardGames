# Game Engine & Moves

## GameEngine responsibilities

`GameEngine` (`Core/Services/GameEngine.cs`) is the single authority for:

- Active board and configuration
- Current player and game result
- Move history (encoded integers)
- Mode (PvP / PvC / CvC) and difficulty
- Delegating all rule checks to the active `IGameRules`

The UI and ViewModel never call `IGameRules` directly for gameplay — they go through `IGameEngine`.

## Public API

| Method | Description |
|--------|-------------|
| `StartGame(type, mode, difficulty, config)` | New game; calls `InitializeBoard`, resets history |
| `RestoreGame(type, mode, difficulty, config, history)` | Replay encoded moves to rebuild state |
| `HumanMove(from, to)` | Apply human move (blocked in CvC) |
| `TriggerAiMove()` | AI chooses and applies a move (blocked in PvP) |
| `UndoMove()` | Replay history minus last move(s) |
| `GetAvailableMoves()` | Delegates to rules for current player |
| `GetValidDestinations(from)` | Delegates to rules for current player |

## Move encoding

Every move is stored as a single integer:

```
encoded = (from + 1) * 10000 + to
```

Decode:

```
from = (encoded / 10000) - 1
to   = encoded % 10000
```

### Examples

| Game | Action | from | to | encoded |
|------|--------|------|-----|---------|
| Tic-Tac-Toe | Place X in center | -1 | 4 | 4 |
| Tic-Tac-Toe | Place X in corner | -1 | 0 | 0 |
| Draughts | Move piece 10 → 17 | 10 | 17 | 110017 |
| Chess | Move piece 12 → 28 | 12 | 28 | 130028 |
| Chess | Pawn e7 → f8, promote to knight | 12 | 5 + 64 × 3 = 197 | 130197 |

Placement games always have `from = -1`, so encoded value equals `to`.

Move history is serialized to localStorage for session persistence and used by undo.

## Move notation

Every applied move also gets a human-readable description, stored in `IGameEngine.MoveNotations` (parallel to `MoveHistory` and `MoveMovers`) and shown in Move History. The engine computes it in `ApplyMoveAsync` and in `Replay` from the board just before and just after the move:

```csharp
var before = board.Clone();
_currentRules.ExecuteMove(board, from, to, mover);
notations.Add(MoveNotation.Describe(_currentRules, before, board, from, to, mover));
```

`MoveNotation.Describe` uses the ruleset's own notation when it implements `IMoveNotation`, otherwise `MoveNotation.Default`:

| Game | Examples |
|------|----------|
| Default (grid games) | `c3` (placement), `×c3` (removing a piece), `a3–a4` (move), `a3×c5` (move that captured) — columns a, b, c… left to right, rows numbered from the bottom |
| Draughts / Checkers | `c3–d4`, `c3×e5` (one jump of a capture), `b6×d8, crowned` |
| Chess | `e4`, `Nbd2`, `exd5`, `dxe6 e.p.`, `O-O`, `e8=Q`, `Qh5+`, `Qxf7#` |
| Go | `D5`, `F5 (×2)` (captures), `Pass` — columns A–J without I |
| Backgammon | `Rolled 3-1`, `13/8`, `bar/22`, `6/off`, `*` for a hit — points numbered from the mover's side (in Nard too, where 24 is the mover's head) |
| Patolli | Ur's style: `Threw 3`, `Enters`, `12 → 15 ×`, `40 → home`, with `, throws again` or `, triangle` |
| Bao | Its own: `Seed into e2`, `c1 sown towards d1`, `Sows towards f2`, `Sows the capture from h2`, `Stops in the nyumba` |
| Shogi | Its own, Western style: `P7g-7f`, `Bx3c+` (promoting), `S*5e` (a drop); the promotion choice reads `Promotes` / `Doesn't promote` |
| Fanorona | The default for steps (`d3×e3`) and picked lines (`×f3`); stopping a chain reads `Stops capturing` |
| Surakarta | The default grid notation (`c5×e4` for a capture round the loops) |
| Game of the Amazons | The default for the queen (`d1–d7`); its own for the arrow (`arrow g7`) |
| Mū Tōrere | Its own, by point: `SE–pūtahi`, `N–NE` |
| Hasami Shogi | The default grid notation (`d9–d5`); captures are written as plain moves |
| Yoté | Its own: `@a1` (placing), `b3×d3` (a jump), then `and d5` or `and one from the hand` |
| Dominoes | Its own: `shuffles and deals`, `6\|6 leads`, `5\|1 left`, `2\|5 right`, `draws`, `passes` |
| Kōnane | Its own for the opening lifts (`d5 lifted`); jumps use the default (`d3×d7`, one move however far it goes) |
| Alquerque | The default grid notation; each jump of a chain is its own move (`a1×c3`, `c3×c5`) |
| Hare and Hounds | The default grid notation (the ends are `a2` and `e2`) |
| Aadu Puli Aattam | The default grid notation, like Bagh Chal's (the apex is `c5`) |
| Bagh Chal | The default grid notation: `c3` for placing a goat, `b2–c2`, and `a1×c3` for a tiger's jump |
| Fox and Geese | The default grid notation: `d2–d3`, and `d4×d6` for a jump (each jump of a chain is its own entry) |
| Game of Goose | `Rolled 2+2: 10 → 14, goose → 18, goose → 22`, `Rolled 6+3: start → 26 (first throw of 9)`, `Rolled 1+2: 16 → 19 (the inn: miss a turn)`, `…; X is freed` |
| Senet | `Threw 4`, `9 → 13`, `9 → 12 ⇄` (swapped), `26 → 27 → 15` (washed back), `26 → off` |
| Royal Game of Ur | `Threw 2`, `Start → 2`, `5 → 7 ×`, `12 → 14, rosette`, `13 → off` |
| Pachisi | `Threw 10 (1 shell up)`, `Out of the Charkoni`, `12 → 22`, `12 → 22 ×1`, `78 → home`; Western rules: `Rolled 5-3`, `Entered` |
| Ludo | `Rolled 6`, `Out onto the start`, `12 → 16`, `12 → 16 ×1` (sent a token home), `53 → home` — squares counted from the mover's start |
| Knockabout | `Drew Five`, `Drew Twelve: no move`, `Out onto the start`, `12 → 17 ×1` (sent a token home), `3 → 51 (back)`, `Split: 4 → 7`, `Traded places: 4 ↔ 31`, `Knock! out onto 23 ×1` — squares counted from the mover's start |
| Rainbow Trail | `Drew red: 3 → 7 (red)`, `Drew double blue: Start → 11 (blue)`, `Drew the Windmill: 40 → the Windmill`, `Drew green: Start → 4 (green), Hollow Log to 23 (…)` |
| Snakes and Ladders | `Rolled 4: 17 → 21`, `Rolled 5: 3 → 8, ladder up to 30`, `Rolled 6: needs exactly 2, stays on 98` |
| Battleship | `Random fleet`, `Carrier at A1`, `Fired at B7 — hit` — rows A–J, columns 1–10 |
| Code Breaker | `Guessed red blue green yellow`, `Peg 2: blue`; the code maker's moves never reveal the secret |
| Mancala | `Pit 3 (4 seeds)` |
| Connect Four | `Column 4` |
| Dots and Boxes | `a1–b1 (+1 box)` |

Return `null` from `IMoveNotation.Describe` to fall back to the default for a particular move.

## Results that depend on the game so far

`IGameRules.CheckResult` sees only the current board. Rules that also need earlier positions (chess repetition and the 50-move rule) implement `IPositionHistoryRules`:

```csharp
(GameResult Result, string Reason)? CheckHistory(IReadOnlyList<Board> positions, Player toMove);
```

The engine keeps a clone of the board at the start and after every move (rebuilt by `Replay`, so it survives undo and restore) and calls `CheckHistory` in `NextTurn` after `CheckResult`. A non-null answer replaces the result and sets `IGameEngine.ResultReason` ("Threefold repetition", "Checkmate"…), which the status bar shows: "Draw — threefold repetition".

## Turn flow (`ApplyMoveAsync`)

After every move (human or AI):

1. `ExecuteMove(board, from, to, CurrentPlayer)`
2. Append encoded move to history
3. `Result = CheckResult(board)`
4. If still in progress:
   - Determine next player round the table: `toMove.Next(board.Players)` (X ↔ O with two; X → O → P3 → … → X with more)
   - Check if next player has legal moves
   - **Placement special case**: if `GetAvailableMoves` contains `-1`, also verify `GetValidDestinations(-1, nextPlayer)` is non-empty
   - If they have no moves → skip them and try the player after; if nobody else can move, the current player keeps the turn
5. Raise `GameStateChanged`

Player **X always starts**. In PvC the human picks a seat in the header ("Play first"/"Play second", or with more than two players "Play 1st"…"Play 6th": `HomeViewModel.Seats`, `PlayerTurns.SeatLabel`) and every other seat is a computer. A seat that is no longer at the table after the player count drops falls back to X.

## More than two players

- `Player` has `X`, `O`, then `P3`–`P6`; `GameResult` has `XWins`, `OWins`, `Draw`, then `P3Wins`–`P6Wins` (appended, so saved values keep their meaning).
- `PlayerTurns` (`Core/Models/PlayerTurns.cs`) holds the helpers: `InPlay(count)` (turn order), `player.Next(count)`, `player.WinFor()`, `result.Winner()`, `result.IsWin()`, and default names ("Player 3") and colours for players 3–6. Prefer `result.IsWin()` / `Winner()` over comparing with `XWins` / `OWins`.
- How many play is `BoardConfiguration.Players` (default 2), copied onto `Board.Players` and kept by `Clone()`. Rules read `board.Players`; two-player rules ignore it.
- A game offers more than two with `PlayerCounts` in its `GameDescriptor` (Chinese Checkers: 2, 3, 4, 6). The header then shows a players picker (`HomeViewModel.PlayerCount`, `HandlePlayerCountChangedAsync`). Picking a two-player game resets it to 2, and online games are always two-player.
- In the UI, `HomeViewModel.PlayersInPlay` (`PlayerInfo`: side, name, colour) feeds the status bar (a row of plates when more than two), the move list and the board (`ExtraColours` → `BoardSceneState.Colours`). Players 3–6 get computer names in PvC/CvC (except the human's seat, "Player"), and in PvP their own names ("Player 3" until renamed). Their names and colours are edited under *Appearance* (`GameControls.ExtraPlayers` → `HomeViewModel.SetExtraPlayerAsync`) and saved in `ttt_player_prefs` as `_player3Name`, `_player3Color`… A colour applies in every mode; a name is the PvP name.
- Stats and records: a win counts when the winner is you (`reference.WinFor()`); anyone else winning is a loss.

## Game modes

| Mode | Human input | AI behavior |
|------|-------------|-------------|
| **PvP** | Both players click | None |
| **PvC** | Human plays X only | AI plays O after human move |
| **CvC** | Disabled | Both sides AI; auto-scheduled loop |

### CvC scheduling

Managed by `HomeViewModel` + `CvcScheduler`:

1. `StartNewGameAsync` schedules the first AI move after a delay (`CvcStartDelay = 600ms`)
2. After each move, `OnGameStateChanged` schedules the next move if game is still in progress
3. When game ends, `ScheduleCvcRestart` pauses, starts a new game, and resumes
4. Move delay decays each cycle (`CvcDecayFactor = 0.75`, minimum `CvcMinDelay = 30ms`)

`CvcScheduler.Schedule` replaces any pending scheduled move (cancel + reschedule). Do not call `Schedule` re-entrantly without understanding this behavior.

### Human move guards

```csharp
// GameEngine.HumanMove
if (Mode == GameMode.CvC) return;
if (!GetValidDestinations(from).Contains(to)) return;

// HomeViewModel.HandleHumanMoveAsync
if (Mode == GameMode.PvC && CurrentPlayer == Player.O) return;
```

## Undo

Undo rebuilds the board by replaying history:

```csharp
var history = _moveHistory.Take(_moveHistory.Count - 1).ToList();
// PvC: if CurrentPlayer == X after undo, drop one more move (AI reply)
await RestoreGame(..., history);
```

**Limitations:**

- No capture metadata — undo = full re-init + replay
- Works reliably for placement games
- Complex captures (multi-jump draughts) may not restore captured pieces correctly
- Code Breaker secret code is re-randomized on full replay (only shot history is persisted for Battleship; fleet layout is deterministic on each `InitializeBoard`)

## Board configuration

```csharp
public record BoardConfiguration(int Size, int WinLength, int Depth = 1)
{
    public int Players { get; init; } = 2;   // how many play (see "More than two players")
    public int CellCount => Size * Size * Depth;
}
```

Built in `HomeViewModel`:

```csharp
int winLength = SelectedGame == GameType.ConnectFour ? 4 : BoardSize;
return new BoardConfiguration(BoardSize, winLength, Is3D ? BoardSize : 1);
```

| Game | Size | WinLength | Depth |
|------|------|-----------|-------|
| Tic-Tac-Toe | 3–8 (user choice) | Size | 1 or Size (3D) |
| Connect Four | 7 | 4 | 1 |
| Gomoku | 15 | 15 | 1 |
| Most others | 8 or 10 | Size | 1 |

3D mode is Tic-Tac-Toe only.

## Persistence format

Game state JSON (stored under `ttt_game_state`):

```json
{
  "GameType": 0,
  "Mode": 2,
  "Difficulty": 1,
  "Size": 3,
  "WinLength": 3,
  "Depth": 1,
  "History": [4, 0, 8],
  "IsPerspective": false,
  "RotX": 45,
  "RotZ": -35,
  "Spacing": -140,
  "HumanSide": 1,
  "Players": 2
}
```

`History` is the list of encoded moves. On load, `RestoreGame` replays them in order.

## Events

```csharp
public event Func<Task>? GameStateChanged;
```

Handlers are async and invoked in parallel. Exceptions in one handler are logged but do not block others.

`HomeViewModel.OnGameStateChanged` handles:

- Fork/block/draw highlights (`ComputeSpecialHighlights`)
- Save game state to localStorage
- AI move evaluations (if visualization enabled)
- Stats persistence and confetti on game end
- CvC next-move scheduling or restart

**Important:** Any exception in `OnGameStateChanged` before CvC scheduling will stop the CvC loop. Always use `GetValidDestinations` (not raw `GetAvailableMoves`) when simulating moves in highlight logic.

## IGameEngine interface

```csharp
public interface IGameEngine
{
    Board Board { get; }
    Player CurrentPlayer { get; }
    GameResult Result { get; }
    GameMode Mode { get; }
    GameType GameType { get; }
    Difficulty Difficulty { get; }
    bool CanUndo { get; }
    BoardConfiguration CurrentConfiguration { get; }
    IReadOnlyList<int> MoveHistory { get; }
    IReadOnlyList<Player> MoveMovers { get; }    // who made each move
    IReadOnlyList<string> MoveNotations { get; } // e.g. "Nf3", "D5", "13/8"
    IGameRules Rules { get; }
    event Func<Task>? GameStateChanged;

    Task StartGame(...);
    Task RestoreGame(...);
    Task HumanMove(int from, int to);
    Task TriggerAiMove();
    Task UndoMove();
    IReadOnlyList<int> GetValidDestinations(int from);
    IReadOnlyList<int> GetAvailableMoves();
}
```
