# Project Structure

## Solution layout

```
TicTakToe.Blazor/
├── BoardGames.slnx              # Solution file
├── docs/                        # Developer documentation (this folder)
├── src/
│   └── BoardGames.App/          # Main Blazor web application
└── tests/
    └── BoardGames.Tests/        # xUnit + bUnit tests
```

## Application project (`src/BoardGames.App/`)

```
BoardGames.App/
├── Program.cs                   # DI registration, middleware pipeline
├── ViewModels/
│   └── HomeViewModel.cs         # Central UI orchestrator
├── Core/
│   ├── Interfaces/
│   │   └── IGameRules.cs        # Game rules contract
│   ├── Models/
│   │   ├── Board.cs             # Cell grid (players + piece types)
│   │   ├── BoardConfiguration.cs
│   │   ├── GameType.cs          # Enum of supported games
│   │   ├── GameMode.cs          # PvP, PvC, CvC
│   │   ├── GameResult.cs
│   │   ├── Player.cs
│   │   ├── PieceType.cs         # Shared piece enum across games
│   │   ├── Difficulty.cs
│   │   ├── GameStats.cs
│   │   └── AiMoveEvaluation.cs
│   └── Services/
│       ├── GameEngine.cs        # Turn engine
│       ├── AiPlayer.cs          # AI router
│       ├── CvcScheduler.cs      # Delayed AI move scheduling
│       ├── CameraOverlayManager.cs
│       ├── TicTacToeRules.cs    # One file per game...
│       ├── DraughtsRules.cs
│       ├── ... (8 more rules classes)
│       ├── Interfaces/
│       │   ├── IGameEngine.cs
│       │   ├── IAiPlayer.cs
│       │   └── IStatsService.cs
│       └── Strategies/
│           ├── IAiStrategy.cs
│           ├── RandomStrategy.cs    # Easy
│           ├── WeightedStrategy.cs  # Medium
│           └── MinimaxStrategy.cs   # Hard
├── Infrastructure/
│   └── LocalStorageStatsService.cs
├── Components/
│   ├── App.razor / Routes.razor
│   ├── Pages/
│   │   └── Home.razor           # Main game page
│   ├── Layout/
│   │   ├── MainLayout.razor     # Header: game/mode/difficulty controls
│   │   └── ThemeToggle.razor
│   ├── Game/
│   │   ├── GameBoard.razor      # Grid renderer (2D and 3D)
│   │   ├── GameCell.razor       # Per-cell rendering
│   │   ├── GameStatus.razor
│   │   ├── GameControls.razor
│   │   └── MoveHistory.razor
│   ├── Stats/
│   │   └── StatsPanel.razor
│   └── Dialogs/
│       └── HelpDialog.razor
└── wwwroot/
    ├── css/                     # App styles
    ├── js/                      # sound.js, effects.js, localStorage.js
    └── lib/bootstrap/           # Bootstrap assets
```

## Test project (`tests/BoardGames.Tests/`)

```
BoardGames.Tests/
├── GlobalUsings.cs
├── Core/
│   ├── GameEngineTests.cs
│   ├── BoardTests.cs
│   ├── AiPlayerTests.cs
│   ├── NewGameRulesTests.cs     # Connect Four, Othello, etc.
│   ├── ChessRulesTests.cs
│   ├── ClassicMBRulesTests.cs   # Battleship, CodeBreaker
│   ├── Strategies/              # AI strategy unit tests
│   └── Services/                # CvcScheduler, CameraOverlayManager
├── ViewModels/
│   └── HomeViewModelTests.cs    # Integration-style ViewModel tests
├── Components/                  # bUnit component tests
├── Infrastructure/
│   └── LocalStorageStatsServiceTests.cs
└── Layout/
    └── MainLayoutTests.cs
```

## Reference material

```
REFERENCE/
└── TakeTheBrain/                 # Original Take the Brain rules reference
.junie/plans/                     # Internal architecture/refactor plans
```

## Key files by task

| Task | Files to open first |
|------|---------------------|
| Add a game | `IGameRules.cs`, similar rules class, `Program.cs`, `GameType.cs` |
| Fix turn logic | `GameEngine.cs`, relevant `*Rules.cs` |
| Fix AI | `AiPlayer.cs`, `Strategies/*`, rules `HeuristicEvaluate` |
| Fix CvC loop | `HomeViewModel.cs` (`OnGameStateChanged`, `TriggerAiMoveWithIndicatorAsync`), `CvcScheduler.cs` |
| Fix cell display | `GameCell.razor`, `GameBoard.razor` |
| Fix persistence | `HomeViewModel.cs` (save/load), `LocalStorageStatsService.cs` |
| Add header control | `MainLayout.razor` |
| Add help text | `HelpDialog.razor` |

## Naming legacy

The project started as Tic-Tac-Toe. You will encounter:

- `ttt_` prefix on localStorage keys
- `tttSound`, `tttEffects`, `tttStorage` JS globals
- Page title still says "Tic-Tac-Toe" in `Home.razor`

New code should follow the `BoardGames` naming where practical, but changing legacy keys would break existing saved data.
