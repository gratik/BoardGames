# Project Structure

## Solution layout

```
BoardGames/
├── BoardGames.slnx              # Solution file
├── docs/                        # Developer documentation (this folder)
├── src/
│   ├── BoardGames.Core/         # Engine project, compiling the linked BoardGames.App/Core sources
│   └── BoardGames.App/          # Main Blazor web application
├── tests/
│   ├── BoardGames.Tests/        # xUnit + bUnit tests
│   └── BoardGames.SmokeTests/   # Playwright 3D smoke test (every game, headless Edge/Chrome)
└── tools/
    └── BoardGames.CvcCheck/     # Computer-vs-computer checker (weekly CI; see testing.md)
```

## Application project (`src/BoardGames.App/`)

```
BoardGames.App/
├── Program.cs                   # DI registration, middleware pipeline
├── ViewModels/
│   ├── HomeViewModel.cs         # Central UI orchestrator (partial class): game flow, new game, game options
│   ├── OnlineSession.cs         # Online room state, create/join/match/rejoin, invites, reactions, grace timer
│   ├── MoveInteraction.cs       # Selection, hover preview, chess promotion, auto-finish, steady-hand control
│   ├── PersistenceCoordinator.cs # Browser storage I/O for prefs/saves, result persistence, ratings
│   ├── HomeViewModel.Moves.cs   # Thin façade over MoveInteraction plus move/action dispatch and undo
│   ├── HomeViewModel.Computer.cs # Computer moves and the CvC loop (camera cues, fork flash)
│   ├── HomeViewModel.Hints.cs   # Hints and Tic-Tac-Toe fork/block highlights
│   ├── HomeViewModel.Players.cs # Player names, colours, seats, computer names
│   ├── HomeViewModel.Settings.cs # Sound, help, perspective and graphics settings
│   ├── HomeViewModel.Persistence.cs # Thin façade over PersistenceCoordinator for saves/prefs/results
│   ├── HomeViewModel.Circuit.cs # The circuit's dispatcher (UseDispatcher, DispatchAsync) and lifetime token
│   ├── HomeViewModel.Announcements.cs # Screen-reader announcements
│   ├── HomeViewModel.Online.cs  # Thin façade over OnlineSession plus room-to-UI sync and move sending
│   ├── HomeViewModel.Tutorials.cs
│   ├── HomeViewModel.Puzzles.cs # Puzzles and the daily puzzle
│   ├── HomeViewModel.Review.cs  # Reviewing a finished game (off the circuit)
│   ├── HomeViewModel.Progress.cs # Records and achievement toasts
│   ├── HomeViewModel.Replay.cs  # Replay stepping and playback
│   ├── HomeViewModel.Personality.cs # Picking a personality, its name and its speech bubble
│   ├── HomeViewModel.Commentary.cs # Works out each move's facts for the commentator
│   ├── HomeViewModel.Voice.cs   # The 🎤 button: listen, match, play
│   ├── HomeViewModel.Gauntlet.cs # The gauntlet: its games in turn, the score, and keeping it across a reload
│   ├── HomeViewModel.Night.cs   # Games night: on one screen or in the online room
│   ├── HomeViewModel.Challenge.cs # The daily challenge, its first score and sharing it
│   ├── HomeViewModel.Rewards.cs # Earned boards, pieces and places
│   └── HomeViewModel.Tv.cs      # CvC TV: a different computer-vs-computer game after each one, and the scoreboard
├── Core/
│   ├── Interfaces/
│   │   └── IGameRules.cs        # Game rules contract
│   ├── Models/
│   │   ├── Board.cs             # Cell grid (players + piece types)
│   │   ├── BoardConfiguration.cs  # Size, players, variant, and the clock's TimeControl
│   │   ├── GameType.cs          # Enum of supported games
│   │   ├── GameMode.cs          # PvP, PvC, CvC
│   │   ├── GameResult.cs
│   │   ├── Player.cs            # X, O, then P3–P6
│   │   ├── PlayerTurns.cs       # Turn order, winners, default names/colours for any number of players
│   │   ├── PlayerInfo.cs        # Side, name and colour of a player, for the UI
│   │   ├── PieceType.cs         # Shared piece enum across games
│   │   ├── Difficulty.cs
│   │   ├── GameStats.cs
│   │   └── AiMoveEvaluation.cs
│   ├── Tutorials/
│   │   ├── Tutorial.cs          # Tutorial / TutorialStep / TutorialMove records
│   │   ├── TutorialCatalog.cs   # The guided lesson for every game (scripted moves + text)
│   │   └── TutorialSession.cs   # Progress: which moves are allowed, step completion, opponent replies
│   ├── Progress/
│   │   ├── GameRecord.cs        # Your record in one game (streaks, fastest win, Hard wins)
│   │   ├── PlayerProgress.cs    # Records + tutorials + puzzles + daily puzzles + unlocked achievements
│   │   └── AchievementCatalog.cs # The badges and the rule for each
│   ├── Puzzles/
│   │   ├── Puzzle.cs            # A set position (setup moves from the opening) and its goal
│   │   ├── PuzzleCatalog.cs     # The puzzles per game, easiest first, and the daily puzzle
│   │   ├── PuzzleSolver.cs      # Exact search: the defence in play, and the proof in the tests
│   │   ├── GoLife.cs            # Whether a Go group is alive for certain (Benson's rule)
│   │   ├── PuzzleSession.cs     # One attempt: solved / failed / playing, hint and solution
│   │   └── TimeControl.cs       # A clock setting ("5+3") and the presets on offer
│   ├── Personalities/
│   │   ├── Personality.cs       # The named computer opponents: style, portrait and banter
│   │   └── Rivals.cs            # Your score with each rival, the ladder and what they remember
│   ├── Commentary/
│   │   └── Commentator.cs       # A move's facts (capture, check, threat, blunder, result) into a line of commentary
│   ├── Gauntlet/
│   │   └── GauntletRun.cs       # The gauntlet's game pools and draw, and one run's results and score
│   ├── GamesNight/
│   │   └── NightRun.cs          # A night's games, players and points, and the pool of short games
│   ├── Challenges/
│   │   └── DailyChallenge.cs    # The day's deal, its score and the text to share
│   ├── Hints/
│   │   └── HintExplainer.cs     # Why a hinted move is good
│   ├── Tour/
│   │   └── WorldTour.cs         # The world tour: regions, stops with history, which are cleared and open
│   ├── Voice/
│   │   └── VoiceMoves.cs        # What was said ("knight to f3", "column four") into one of the legal moves
│   ├── Review/
│   │   ├── GameReviewer.cs      # Finds the mistakes in a finished game
│   │   └── ReviewScale.cs       # What each game counts (pieces, boxes, steps…) to weigh smaller mistakes
│   └── Services/
│       ├── GameEngine.cs        # Turn engine
│       ├── GameClock.cs         # Two-player game clock: runs from the first move, increment, time-out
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
│           ├── MinimaxStrategy.cs   # Hard
│           └── StyledMoves.cs       # Personality styles (aggressive, hoarder, copycat) on top of Medium
├── Infrastructure/
│   ├── BrowserStorage.cs        # IBrowserStorage: every localStorage/sessionStorage call, failures caught and logged
│   ├── SafeJs.cs                # TryInvokeVoidAsync / TryInvokeAsync and IsUnavailable for best-effort JS calls
│   ├── LocalStorageStatsService.cs
│   └── LocalStorageProgressService.cs  # Per-game records, tutorials, puzzles, achievements (bg_progress_v1)
├── Components/
│   ├── App.razor / Routes.razor
│   ├── Pages/
│   │   ├── Home.razor           # Main game page
│   │   └── PrintAndPlay.razor   # /print/{game}: the board, pieces and rules, laid out to print
│   ├── Layout/
│   │   ├── MainLayout.razor     # Slim Retro Tech OS header, skip link, #settings-drawer, CommandPalette host
│   │   ├── CommandPalette.razor # Global Ctrl+K / Cmd+K / '/' multi-token launcher across 268 games & commands
│   │   ├── ArcadeCabinet.razor  # Sandboxed iframe cabinet wrapper for LCD/VFD/Vectrex games (/?arcade=<id>)
│   │   ├── GamePicker.razor     # Visual game chooser (icons and taglines from GameCatalog)
│   │   ├── PrintLayout.razor    # Bare layout for printable pages
│   │   ├── ThemeToggle.razor
│   │   └── ReconnectModal.razor # Lost connection: a small note, then a box if it lasts
│   ├── Game/
│   │   ├── GameBoard.razor      # 3D canvas host + accessible DOM grid
│   │   ├── GameCell.razor       # Per-cell DOM rendering (fallback / a11y)
│   │   ├── Rendering/BoardSceneState.cs  # Snapshot sent to the 3D renderer
│   │   ├── Rendering/ReplayClip.cs       # A finished game's positions, captioned, for js/board3d/clip.js to record as a video
│   │   ├── GameStatus.razor     # Player plates, turn/result, move count, captures
│   │   ├── ClockFace.razor      # One player's clock on their plate; ticks itself
│   │   ├── GameLobby.razor      # Start screen: the daily puzzle, then a card per game (board stills via js/board3d/lobbyPreviews.js)
│   │   ├── WorldTourView.razor  # The start screen's World tour tab: the route, regions and stops
│   │   ├── TutorialPanel.razor  # Coach card above the board during a tutorial
│   │   ├── PuzzlePanel.razor    # Puzzle card: goal, puzzle picker, hint/solution, verdict
│   │   ├── GameControls.razor
│   │   └── MoveHistory.razor    # Moves, replay controls, and the review's marks and notes
│   ├── Stats/
│   │   ├── StatsPanel.razor
│   │   └── ProgressPanel.razor  # This game's record + achievements list
│   ├── Dialogs/
│   │   ├── HelpDialog.razor     # Help modal: sidebar from GameCatalog, page per game
│   │   ├── StartDialog.razor    # "How do you want to play?", the first time a game is opened
│   │   ├── PanelDialog.razor    # Shared shell of the three below
│   │   ├── NightDialog.razor    # Set up a games night
│   │   ├── RivalsDialog.razor   # The ladder
│   │   └── RewardsDialog.razor  # Choose earned boards, pieces and places
│   └── Help/
│       └── {GameType}Help.razor # One rules page per game (ChessHelp.razor, GoHelp.razor…)
│   └── History/
│       └── {GameType}History.razor # One history page per game: origins, story, popularity, facts, sources
└── wwwroot/
    ├── app.css                  # Retro Tech OS design tokens (putty-beige & graphite-phosphor), skip link, responsive layout
    ├── manifest.webmanifest     # PWA metadata & shortcuts (Daily Puzzle, Handhelds, Tabletops, Vectrex)
    ├── robots.txt               # Search crawler rules
    ├── sw.js                    # Cold-start waking-up service worker (bg-waking-v2)
    ├── audio/                   # Free-licensed background music (CC0 / public domain), see CREDITS.md
    ├── handhelds/               # 43 standalone LCD pocket games (embed-aware via ?embed=1)
    ├── tabletops/               # 21 standalone glowing VFD tabletop games
    ├── vectrex/                 # 28 standalone CRT vector console games
    ├── images/previews/handhelds/ # 92 verified distinct WebP previews across all arcade shelves
    ├── images/takethebrain/     # Piece photos for the Take the Brain DOM fallback
    ├── js/                      # sound.js, ambience.js, effects.js, localStorage.js, navigation.js, commandPalette.js
    │   └── board3d/             # Babylon.js 9 PBR renderer (capabilities.js, environment.js, materials.js, quality.js, autoQuality.js)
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
│   ├── FakeBrowser.cs           # In-memory browser storage for tests
│   ├── BrowserStorageTests.cs
│   ├── LocalStorageProgressServiceTests.cs
│   └── LocalStorageStatsServiceTests.cs
└── Layout/
    ├── MainLayoutTests.cs
    ├── CommandPaletteTests.cs   # Multi-token search, in-game actions, Escape close, live count
    └── ArcadeCabinetTests.cs    # EmbedUrl, sandbox, shelf counter, Prev/Next/Random, OnClose
```
Node tests (run in CI via `node --test tests/handhelds/*.test.mjs`):
- `tests/handhelds/contracts.test.mjs` — validates metadata and SVG path arity across arcade games
- `tests/handhelds/board3d-capabilities.test.mjs` — validates WebGL/GPU tier detection, summary formatting, and studio presets

## Reference material

```
REFERENCE/
└── TakeTheBrain/                 # Original Take the Brain rules reference
.junie/plans/                     # Internal architecture/refactor plans
```

## Key files by task

| Task | Files to open first |
|------|---------------------|
| Add a game | `IGameRules.cs`, similar rules class, `GameType.cs`, `Core/Models/GameCatalog.All.cs and its family files`, `Components/Help/` |
| Fix turn logic | `GameEngine.cs`, relevant `*Rules.cs` |
| Fix AI | `AiPlayer.cs`, `Strategies/*`, rules `HeuristicEvaluate` |
| Fix CvC loop | `HomeViewModel.cs` (`OnGameStateChanged`), `HomeViewModel.Computer.cs`, `CvcScheduler.cs` |
| Fix board/piece display | `wwwroot/js/board3d/*`, `BoardSceneState.cs`; DOM fallback in `GameCell.razor` |
| Fix persistence | `HomeViewModel.Persistence.cs`, `BrowserStorage.cs`, `LocalStorageStatsService.cs` |
| Add header control | `MainLayout.razor` |
| Add help text | `Components/Help/{GameType}Help.razor` |
| Add or correct a game's history | `Components/History/{GameType}History.razor` |

## Naming legacy

The project started as Tic-Tac-Toe. You will encounter:

- `ttt_` prefix on localStorage keys
- `tttSound`, `tttEffects`, `tttStorage` JS globals

(`Home.razor` now sets dynamic `<PageTitle>` values from `GameCatalog.PageTitle` and `ActiveArcade.Name`.)

New code should follow the `BoardGames` naming where practical, but changing legacy keys would break existing saved data.
