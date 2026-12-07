# UI & Components

## Page structure

The app has a single main page (`/`) wrapped in `MainLayout`:

```
MainLayout.razor
├── Header (game type, mode, difficulty, board size, new game, undo)
└── @Body
    └── Home.razor
        ├── Result banner (win/draw overlay)
        ├── Game card
        │   ├── Camera overlay (CvC cinematic cues)
        │   ├── GameStatus
        │   ├── GameBoard
        │   ├── Hint explanation (PvC)
        │   └── GameControls
        └── Stats column
            ├── StatsPanel
            └── MoveHistory
```

Both `MainLayout` and `Home` inject the scoped `HomeViewModel`.

## HomeViewModel as UI hub

`HomeViewModel` owns all interactive state. Components receive values and callbacks — they do not call `GameEngine` directly (except read-only display via `Engine` parameter).

### Key properties exposed to UI

| Property | Used by |
|----------|---------|
| `Engine` | GameBoard, GameStatus, MoveHistory |
| `Mode`, `SelectedGame`, `Difficulty` | Controls, layout |
| `IsAiThinking` | GameStatus (thinking indicator) |
| `HintIndex`, `HintExplanation` | GameBoard, hint panel |
| `SelectedSourceIndex`, `ValidDestinations` | Movement game selection |
| `HoveredIndex`, `HoveredValidDestinations` | Hover preview |
| `ForkCells`, `BlockCells`, `DrawCells` | Strategic highlights |
| `ShowAiVisualization`, `AiMoveEvaluations` | AI heatmap overlay |
| `PlayerXName`, `PlayerOName`, colors | Status, history, controls |
| `CameraOverlayClass`, `CameraCueMessage` | CvC camera overlay |

### Key methods (callbacks)

| Method | Trigger |
|--------|---------|
| `HandleHumanMoveAsync(index)` | Cell click |
| `HandleHoverStart/End(index)` | Mouse enter/leave |
| `StartNewGameAsync()` | New Game button |
| `HandleUndoMoveAsync()` | Undo button |
| `HandleModeChangedAsync(mode)` | Mode dropdown |
| `HandleGameTypeChangedAsync(type)` | Game dropdown |
| `HandleDifficultyChangedAsync(diff)` | Difficulty dropdown |
| `HandleHintRequested()` | Hint button (PvC) |
| `ToggleHelp()` | Help button |

## Component reference

### GameBoard.razor

Hosts the Babylon.js 3D board (see [3D rendering](3d-rendering.md)) and the accessible DOM cell grid behind it.

- Receives `IGameEngine` and highlight/hover parameters
- Builds a `BoardSceneState` snapshot and pushes it to `js/board3d/boardRenderer.js` when it changes
- Receives canvas clicks/hovers via `[JSInvokable]` `OnSceneCellClick` / `OnSceneCellHover` / `OnSceneHoverEnd`
- The DOM grid stays focusable for keyboard/screen readers and is shown if WebGL is unavailable
- Computes `IsHumanClickable` — false in CvC; false in PvC when AI's turn
- Delegates clicks to `OnHumanMove`
- Supports perspective 3D transforms for Tic-Tac-Toe

### GameCell.razor

Renders a single cell of the accessible DOM grid (visually hidden while the 3D board is active; the visible board if WebGL is unavailable). Game-specific rendering branches:

| Game | Rendering |
|------|-----------|
| Tic-Tac-Toe | SVG X / O marks |
| Take the Brain | Piece images from `wwwroot/images/` |
| Draughts / Breakthrough | Checker-style circles, crown for kings |
| Chess | Unicode piece symbols |
| Battleship | Ship/hit/miss markers |
| Code Breaker | Color pegs; secret cells hidden (index ≥ 110) |
| Default | Text symbol from piece type |

Also renders:

- Fork/block/draw highlight indicators
- Direction pointers (Take the Brain) via `GetPointers` bitmask
- AI evaluation overlay (heatmap / step mode)

### GameStatus.razor

Shows current player, result message, AI thinking spinner, and player names/colors.

### GameControls.razor

Player name/color editors, hint button, AI visualization toggle, step-through controls, perspective sliders (3D).

### MoveHistory.razor

Lists moves from `Engine.MoveHistory` with the player who made each (`Engine.MoveMovers`) and its notation (`Engine.MoveNotations`, e.g. "Nf3", "D5", "13/8"). The component doesn't decode moves itself; the engine records the notation as each move is played (see [Move notation](game-engine-and-moves.md#move-notation)).

### Action bar

The bar under the board (`.phase-hint` in `Home.razor`) shows the rules' phase hint (`IPhaseDescriber`) and one button per `GameAction` the rules offer (`IGameActions`), read from `HomeViewModel.Actions` while a human is to move. Pressing one calls `PerformActionAsync`, which re-checks the move is still legal and plays it. Clicking a board cell that matches an action's `Cell` does the same (Backgammon's dice). Current actions: Go "Pass", Backgammon "🎲 Roll dice", Battleship "Random fleet".

### Chess promotion picker

When a human moves a pawn to the last rank, `HomeViewModel.HandleHumanMoveAsync` sees the under-promotion destinations (`to + ChessRules.PromotionStride`) and sets `PendingPromotion` instead of moving. `Home.razor` then shows "Promote the pawn to: Queen / Rook / Bishop / Knight / Cancel" in the phase-hint bar; `PromoteAsync(piece)` plays the move with `ChessRules.PromotionMove`.

### MainLayout.razor

Header toolbar with all global controls. The game picker lists `GameCatalog.All` in order, using each entry's `Name`. Subscribes to `ViewModel.StateChanged` for re-renders.

### HelpDialog.razor

Modal with per-game rules. The sidebar lists `GameCatalog.All`; the page for the chosen game is the component `Components/Help/{GameType}Help.razor`, found by name (`HelpDialog.HelpComponent`) and shown with `DynamicComponent`. The styles in `HelpDialog.razor.css` reach into those pages with `::deep`. Selected game persists while dialog is open.

### StatsPanel.razor

"Your record" for the current mode only (win/loss/draw from `IStatsService`); "All modes" unfolds the other modes. Refreshes via `StatsRefreshRequested` event.

## Interaction models

### Placement games (single click)

Detected when `Engine.GetAvailableMoves()` contains `-1`:

```csharp
// HomeViewModel.HandleHumanMoveAsync
if (availableMoves.Contains(-1))
    await _engine.HumanMove(-1, index);
```

### Movement games (two click)

1. First click on own piece → sets `SelectedSourceIndex`, populates `ValidDestinations`
2. Second click on destination → `HumanMove(source, dest)`, clears selection
3. Clicking another own piece re-selects

### CvC

All human input disabled. `CvcScheduler` drives `TriggerAiMoveWithIndicatorAsync` in a loop.

## State refresh pattern

```csharp
// Home.razor
protected override void OnInitialized()
{
    ViewModel.StateChanged += HandleStateChanged;
}

private void HandleStateChanged() => InvokeAsync(StateHasChanged);
```

Never call `StateHasChanged` directly from background threads — always marshal via `InvokeAsync`.

## JavaScript interop

| Global | File | Purpose |
|--------|------|---------|
| `tttSound.play(name)` | `sound.js` | Move/win/draw sounds |
| `tttEffects.triggerConfetti()` | `effects.js` | Win celebration |
| `tttStorage.getItem/setItem/removeItem` | `localStorage.js` | Stats persistence |
| `localStorage.getItem/setItem` | Direct | Game state, prefs, mute, accent |

Interop calls happen in ViewModel methods, deferred to `OnAfterRenderAsync(firstRender)` for initial loads.

## Styling

- Global styles in `wwwroot/css/`
- Scoped CSS: `GameCell.razor.css`, `HelpDialog.razor.css`
- CSS variables: `--accent` (user-configurable theme color)
- Animation classes: `shake`, `ShowResetAnim`, camera overlay transitions

## Adding UI for a new game

1. **Catalog entry** — `GameCatalog.All` gives the name (game picker, help sidebar, tab title), board size, layers, win length and "play as" labels; no view-model or header edits needed
2. **Help** — `Components/Help/{GameType}Help.razor`
3. **Board & piece rendering** — `wwwroot/js/board3d/boards.js` and `pieces.js` (see [3D rendering](3d-rendering.md)); `GameCell.razor` for the DOM fallback
4. **Click behavior** — if not standard placement/movement, extend `HandleHumanMoveAsync`
5. **Visibility rules** — `Core/Services/PieceVisibility.cs` if pieces should be hidden (shared by 3D and DOM renderers)

## 3D Tic-Tac-Toe

When `Is3D` is enabled:

- `BoardConfiguration.Depth = BoardSize` (N×N×N cube)
- The 3D board shows the N layers side by side; perspective mode stacks them as glass layers
- Optional perspective mode: the rotation sliders drive the camera angles and spacing sets the layer gap
- Cell index: `z * size² + row * size + col`

Only available for Tic-Tac-Toe (`Is3DSupported`).

## Page title

The browser tab shows the current game, e.g. "Chess · Board Games" (`GameCatalog.PageTitle`). Each game's player-facing name is its `GameCatalog` entry's `Name`. `<HeadOutlet>` in `App.razor` must be `InteractiveServer` (like `<Routes>`), or the title never changes after the first render.

## Result banner

Shown when `Engine.Result != InProgress`. Clicking anywhere starts a new game. Includes "Play Again" button.

In CvC, game end triggers automatic restart after a pause — the banner may flash briefly.

## Accessibility

- Cells use `aria-label` describing position and occupancy
- `aria-disabled` on non-clickable cells
- Camera overlay uses `aria-hidden` when inactive
- Result banner uses `aria-live="polite"`

## Component testing (bUnit)

See [Testing](testing.md). Component tests mock `IGameEngine` and register services in bUnit's `Services` collection.

Example pattern from `HomeTests.cs`:

```csharp
JSInterop.Mode = JSRuntimeMode.Loose;
Services.AddSingleton(engineMock.Object);
Services.AddScoped<HomeViewModel>();
var cut = Render<Home>();
```
