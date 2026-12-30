# Adding a Game

This guide walks through implementing a new board game from scratch. Follow every step; skipping UI registration or tests leaves the game unreachable or untested.

## Overview checklist

- [ ] Add value to `GameType` enum
- [ ] Implement `IGameRules`
- [ ] Add one entry to `GameCatalog.All` (name, rules class, board size, side names)
- [ ] Give it a kind in `GameCategories` (`Core/Models/GameCategory.cs`): the start screen's and Help's filters use it, and `GameCategoryTests` fails without one
- [ ] Give it a length and how hard it is to learn in `GameTraits` (`Core/Models/GameTraits.cs`): the start screen's "help me choose" lists use them, and `GameTraitsTests` fails without them
- [ ] Make its start-screen still: run the app and `tools/render-previews` (see [UI and components](ui-and-components.md)); add it to `DEALT` there if it starts on an empty table
- [ ] Two players, no luck, nothing hidden: give it a scale in `Core/Review/ReviewScale.cs` for the game review; anything else goes in `GameReviewer.Unsupported` (a test fails until one is done)
- [ ] Add the rules page `Components/Help/{GameType}Help.razor`
- [ ] Add the history page `Components/History/{GameType}History.razor`
- [ ] Add 3D board + pieces in `wwwroot/js/board3d/` ([3D rendering](3d-rendering.md)) and `GameCell.razor` fallback if needed
- [ ] Add unit tests
- [ ] Verify PvP, PvC, and CvC modes

---

## Step 1: Choose a move model

Every game is either **placement** or **movement** (or a hybrid requiring custom handling).

### Placement games

Examples: Tic-Tac-Toe, Connect Four, Othello, Gomoku.

| Method | Return value |
|--------|--------------|
| `GetAvailableMoves` | `new[] { -1 }` — sentinel meaning "pick a destination" |
| `GetValidDestinations(board, -1, player)` | List of empty/target cell indices |
| `ExecuteMove(board, -1, to, player)` | Place piece at `to` |

Reference implementation: `TicTacToeRules.cs`

```csharp
public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) => new[] { -1 };

public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    => from == -1 ? board.GetAvailableMoves() : Array.Empty<int>();

public void ExecuteMove(Board board, int from, int to, Player player)
{
    if (from != -1) throw new ArgumentException("Placement game requires from == -1.");
    board.MakeMove(to, player, PieceType.Mark);
}
```

The UI detects placement mode when `GetAvailableMoves()` contains `-1` and uses **single-click** interaction.

### Movement games

Examples: Draughts, Chess, Take the Brain, Breakthrough.

| Method | Return value |
|--------|--------------|
| `GetAvailableMoves` | Indices of friendly pieces that can move |
| `GetValidDestinations(board, from, player)` | Legal destination cells from `from` |
| `ExecuteMove(board, from, to, player)` | Move/capture from `from` to `to` |

Reference implementation: `DraughtsRules.cs`

The UI uses **two-click** interaction: select source, then destination.

### Special placement games

Battleship and Code Breaker use the same placement sentinel as Tic-Tac-Toe (`GetAvailableMoves` → `[-1]`). Valid click targets are returned from `GetValidDestinations(board, -1, player)` — e.g. shootable cells for Battleship, active guess row cells for Code Breaker.

---

## Step 2: Add `GameType`

```csharp
// Core/Models/GameType.cs
public enum GameType
{
    // ... existing values ...
    YourGame
}
```

---

## Step 3: Implement `IGameRules`

Create `Core/Services/YourGameRules.cs`:

```csharp
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

public sealed class YourGameRules : IGameRules
{
    public GameType Type => GameType.YourGame;

    public void InitializeBoard(Board board)
    {
        // Set up starting position using board.MakeMove(index, player, pieceType)
    }

    public GameResult CheckResult(Board board)
    {
        // Return XWins, OWins, Draw, or InProgress
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) { ... }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) { ... }

    public void ExecuteMove(Board board, int from, int to, Player player) { ... }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        // Return positive if good for maximizer, negative if bad
        // Used by MinimaxStrategy at non-terminal nodes
    }

    public int[]? GetWinningLine(Board board) => null; // or indices of winning cells

    public int GetPointers(int index) => 0; // bitmask for Take-the-Brain-style arrows
}
```

### `IGameRules` member reference

| Member | Purpose |
|--------|---------|
| `Type` | Which `GameType` this class implements |
| `InitializeBoard` | Called once when a new game starts |
| `CheckResult` | Evaluate win/loss/draw after each move |
| `GetAvailableMoves` | Legal sources (or `[-1]` for placement) |
| `GetValidDestinations` | Legal targets from a source |
| `ExecuteMove` | Mutate the board |
| `HeuristicEvaluate` | AI scoring for non-terminal positions |
| `GetWinningLine` | Highlight cells on win (optional) |
| `GetPointers` | Direction arrows on cells (Take the Brain only) |

Boards are square grids (`Board.Size`). A board with fewer columns than rows keeps the square grid and leaves the extra columns unused: say how many are in play in `BoardShape.Columns`, and the DOM grid, keyboard navigation and 3D board (`BoardSceneState.Columns`) skip the rest. Take the Brain does this (7 of 8), and so do Xiangqi and Janggi (9 of 10). The Royal Game of Ur plays on 3 of 8 and keeps its bookkeeping (the dice) in the hidden columns.

### Optional interfaces

Implement these on the rules class only when the game needs them; the engine and UI pick them up automatically.

| Interface | Use it for | Example |
|-----------|-----------|---------|
| `IAiMoveProvider` | A game-specific computer player instead of the generic strategies | Go, Backgammon, Mancala, Snakes and Ladders, Ludo, Pachisi, Royal Game of Ur, Senet, Game of Goose, Fox and Geese, Bagh Chal, Aadu Puli Aattam, Hare and Hounds, Alquerque, Kōnane, Fanorona, Lines of Action, Shogi, Bao, Patolli, Surakarta, Amazons, Rainbow Trail, Knockabout |
| `IPhaseDescriber` | A hint under the board telling the human what to do next | Battleship placement, Code Breaker |
| `IGameActions` | Buttons for moves that aren't board clicks | Pass, Roll dice, Random fleet, Dominoes' shuffle and deal (randomness decided as a move, so replays repeat it) |
| `IPatienceAssist` | Patience helpers: where a double-clicked card goes home, and whether the deal can no longer be lost (shows a Finish button) | Klondike, FreeCell |
| `ICellLook` | How the game's cells read and look, all in the rules class: screen-reader labels, the flat board's text, rows and columns shown, what is private or secret, side names and the turn icon. A game with this needs no branches in `CellDescription`, `GameCell`, `PieceVisibility`, `BoardShape` or `BoardSceneState` (`CellLooks.For` finds it) | Highstead and the other modern games |
| `IMoveNotation` | Your own Move History notation | Chess algebraic, Go points |
| `IHistoryAiMoveProvider` | An `IAiMoveProvider` that also gets the game so far, to steer clear of repeats and move limits | The chess relatives on `HeritageChess` |
| `IPositionHistoryRules` | Results that depend on earlier positions | Chess repetition and 50-move draws |

### Board API

```csharp
board[index]                    // Player at cell (None, X, O)
board.GetPiece(index)           // PieceType at cell
board.MakeMove(index, player, piece)
board.UndoMove(index)
board.Clone()
board.GetAvailableMoves()       // Empty cells only (utility)
board.Size, board.Depth, board.CellCount, board.WinLength
```

### Cell indexing

For a board of `Size × Size` with `Depth` layers:

```
index = z * (Size * Size) + row * Size + col
```

2D boards use `Depth = 1`.

### Piece types

Reuse `PieceType` enum values where possible (`Mark`, `Pawn`, `King`, etc.). Add new enum values only when necessary — update `GameCell.razor` rendering accordingly.

---

## Step 4: Add it to the game catalog

`Core/Models/GameCatalog.All.cs` lists the game families in menu order. Add a descriptor in the corresponding family file, such as `GameCatalog.ClassicBoardGames.cs`. Each game appears once. The following entry describes the game to the rest of the app.

```csharp
new(GameType.YourGame, "Your Game", typeof(YourGameRules), BoardSize: 8),
// optional: Depth: 2, WinLength: 4, Adjustable: true,
//           FirstSide: "Play White", SecondSide: "Play Black",
//           Icon: "♞", Tagline: "One line for the game picker", ShowsCaptures: true,
//           PlayerCounts: [2, 3, 4]   // more than two players: rules read board.Players
//           Variants: [new("Standard", 8), new("Big", 10)]   // a rules choice: rules read board.Variant
```

From this entry the app:

- registers the rules in DI (`Program.cs` loops over `GameCatalog.All`)
- lists the game in the header's game picker (with its `Icon` and `Tagline`) and the help dialog's sidebar, in catalog order
- shows each side's captured pieces in the status bar when `ShowsCaptures` is true
- sets the board up when the game is picked (`HomeViewModel.HandleGameTypeChangedAsync`, `BoardConfig`): `BoardSize`, `Depth` (above 1 the board is always layered), `WinLength` (defaults to the board size)
- offers the board-size picker and 3D toggle only when `Adjustable` is true
- offers a players picker when `PlayerCounts` has more than one entry (see *More than two players* in [Game engine and moves](game-engine-and-moves.md))
- offers a rules picker when `Variants` has more than one entry. The choice is `BoardConfiguration.Variant` / `Board.Variant` (0 = the first), sets the board size (`GameDescriptor.BoardSizeFor`), is saved with the game and travels with online rooms; tutorials always use variant 0
- labels the "play as" choices with `FirstSide` / `SecondSide`
- uses `Name` for the tab title and Move History headings

`GameCatalogTests` fails if a `GameType` has no entry, if the rules class doesn't match, or if the board can't be set up.

---

## Step 5: Wire up UI

### Help page

Create `Components/Help/{GameType}Help.razor` (for example `YourGameHelp.razor`) containing a `<section>` with an `<h4>` title and the rules. `HelpDialog` finds it by that name; `GameCatalogTests.EveryGame_HasAHelpPage` checks it exists. Styles come from `HelpDialog.razor.css` (via `::deep`), so `h5`, `ul`, `.piece-grid` and friends look the same as in the other pages.

### History page

Create `Components/History/{GameType}History.razor`: a `<section class="history">` with the game's name as `<h4>`, a `<p class="history-lead">` summing it up, then `<h5>` sections in this order: *Where it comes from*, *Its story*, *How popular it is* (or *was*), *Did you know?* (a `<ul class="history-facts">`) and *Sources and further reading* (a `<ul class="history-sources">`; link a page where there is one). Copy an existing page for the markup. Keep to what sources support, and say so when a story is a legend or a date is uncertain. `GameCatalogTests.EveryGame_HasAHistoryPage` checks it exists; the help dialog shows it on its *History* tab and the world tour links to it from the game's stop.

### 3D board and pieces

The simplest way for a new game is one module in `wwwroot/js/board3d/modern/`, listed in its `index.js`: it says how to build the board and pieces, how moves are animated and how clickable cells are marked, with shared parts in `kit.js`. A game that draws its own pieces can give `place`, and one with something to drag, `grab` (see The Penny Drops). The older games are spread over the shared files instead:

Add a board style in `wwwroot/js/board3d/boards.js` and a piece builder in `pieces.js`. Movement games also go in `MOVEMENT_GAMES` in `palette.js`. See [3D rendering](3d-rendering.md#adding-a-game).

### Action buttons (optional)

If your game has moves that aren't a click on a piece or square (passing, rolling dice, a random set-up), implement `IGameActions` on the rules class:

```csharp
public IReadOnlyList<GameAction> GetActions(Board board, Player player) =>
    CanPass(board, player) ? [new GameAction("Pass", PassFrom, 0)] : [];
```

Each `GameAction` is a button in the bar under the board (`Primary: true` for the main call to action) and plays the move (`From`, `To`) when pressed. Give it a `Cell` to make clicking that board cell trigger it too. Decide anything random (dice, seeds) inside `GetActions` and encode it in the move, so replays, undo and online play see the same result. The view model needs no changes.

### A steady hand (optional)

For a button that needs skill, give its `GameAction` a `Hand` (`HandControl`): the browser shows a panel, and the result is added to the action's `From` before the move is played. `"steady"` catches a swinging marker three times (three digits, 0 perfect to 9), `"lower"` stops a falling rope (one digit, how high above the target it stopped), `"drop"` lets a swinging marble go over a mark (0 to 20, 10 dead on). In a `TableGame`, list where such a move may go in `SkillDestinations`. With `AtOnce` the panel opens as soon as the action's cell has been picked. The computer's hand is drawn from `SteadyHand`. Timberstack, Mind the Teeth and Grumpy Donkey do this.

### Move notation (optional)

Move History shows a1-style squares by default (`c3`, `a3–a4`, `a3×c5`). If your game has its own notation, or uses encoded special moves (`from ≥ 1000`, shown as "Special move" by default), implement `IMoveNotation` on the rules class. See [Move notation](game-engine-and-moves.md#move-notation).

### GameCell.razor (DOM fallback, if needed)

Branch on `CurrentGame == GameType.YourGame` for custom symbols, images, or visibility rules. See existing branches for Take the Brain (images), Draughts (checkers), Code Breaker (hidden secret cells at index ≥ 110), Dominoes (tile glyphs from the count).

If your game hides pieces from a player (a hand of tiles, a secret code), hide them in three places: `PieceVisibility.IsVisible`, the screen-reader text in `CellDescription` (it must not name a hidden piece), and `BoardSceneState`, whose counts reach the browser and must be zeroed for hidden cells. Dominoes does all three and has a test that checks the 3D state.

---

## Step 6: AI support

All three AI strategies iterate moves like this:

```csharp
foreach (var from in rules.GetAvailableMoves(board, player))
    foreach (var to in rules.GetValidDestinations(board, from, player))
        // evaluate or pick randomly
```

Your rules **must** return consistent `(from, to)` pairs for AI to work.

Implement `HeuristicEvaluate` with meaningful scores for Hard difficulty. Terminal wins/losses are detected via `CheckResult`; heuristics matter for mid-game decisions.

Suggested heuristic patterns:

- **Placement games**: count open lines, block threats (see `TicTacToeRules.HeuristicEvaluate`)
- **Movement games**: material count, piece advancement, center control

---

## Step 7: Tests

Create `tests/BoardGames.Tests/Core/YourGameRulesTests.cs`:

```csharp
public class YourGameRulesTests
{
    private readonly YourGameRules _rules = new();

    [Fact]
    public void InitializeBoard_SetsStartingPosition() { ... }

    [Fact]
    public void ExecuteMove_UpdatesBoard() { ... }

    [Fact]
    public void CheckResult_DetectsWin() { ... }

    [Fact]
    public void GetValidDestinations_ReturnsLegalMoves() { ... }
}
```

Add your rules class to the ruleset list in `HomeViewModelTests.CreateEngine()` if you add integration tests.

Run:

```bash
dotnet test --filter "YourGameRulesTests"
```

---

## Step 8: Say so in the changelog

Add a file to [`changelog/`](../changelog/README.md) in the same commit, such as `2026-12-27-your-game.md` with the line `- New: Your Game, what it is in a few words`. It shows under *What's new* on the site and moves the version number on.

---

## Step 9: Manual verification

1. **PvP** — both players can move; game ends correctly
2. **PvC** — human (X) moves, AI (O) responds automatically
3. **CvC** — both sides play continuously until game ends, then auto-restarts
4. **Undo** — reverses last move (PvC also removes AI reply)
5. **New Game** — resets board
6. **Page refresh** — game state restores from localStorage

---

## Minimal placement game template

```csharp
public sealed class ExamplePlacementRules : IGameRules
{
    public GameType Type => GameType.Example;

    public void InitializeBoard(Board board) { /* empty board */ }

    public GameResult CheckResult(Board board)
    {
        // Your win logic
        return board.GetAvailableMoves().Count > 0
            ? GameResult.InProgress
            : GameResult.Draw;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) => new[] { -1 };

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
        => from == -1 ? board.GetAvailableMoves() : Array.Empty<int>();

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (from != -1) throw new ArgumentException("Expected from == -1");
        board.MakeMove(to, player, PieceType.Mark);
    }

    public int HeuristicEvaluate(Board board, Player maximizer) => 0;
    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;
}
```

---

## Related docs

- [Game engine & moves](game-engine-and-moves.md) — encoding, undo, turn switching
- [AI system](ai-system.md) — strategy details and depth limits
- [Conventions & gotchas](conventions-and-gotchas.md) — common mistakes
- [UI & components](ui-and-components.md) — rendering and interaction flow
