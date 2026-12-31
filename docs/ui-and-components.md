# UI & Components

## Page structure

The app has a single main page (`/`) wrapped in `MainLayout`:

```
MainLayout.razor
├── Header (logo, GamePicker, mode, difficulty, board size, new game, undo)
└── @Body
    └── Home.razor
        ├── GameLobby (start screen, with the daily puzzle card; replaces everything below while ViewModel.ShowLobby)
        ├── Results card (game over: Rematch, online Offer / Accept rematch / Replay / Review / Close)
        ├── Game card
        │   ├── Camera overlay (CvC cinematic cues)
        │   ├── TutorialPanel (while ViewModel.Tutorial is set)
        │   ├── PuzzlePanel (while ViewModel.Puzzle is set)
        │   ├── GameStatus
        │   ├── GameBoard
        │   ├── Hint explanation (PvC)
        │   ├── "Learn to play" / "Puzzles" buttons
        │   └── GameControls
        └── Stats column
            ├── StatsPanel
            └── MoveHistory (replay controls; review summary, marks and notes)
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
| `Tutorial`, `TutorialBusy`, `TutorialSpotlight`, `HasTutorial` | TutorialPanel, GameBoard spotlight, Learn button |
| `Puzzle`, `PuzzleSpotlight`, `HasPuzzles`, `SolvedPuzzles` | PuzzlePanel, GameBoard spotlight, Puzzles button |
| `Today`, `DailyPuzzle`, `DailySolvedToday`, `DailyStreak` | The start screen's daily puzzle card |
| `CanReview`, `ReviewRunning`, `Review`, `ReviewMarks`, `ReviewSummary` | Review buttons, MoveHistory marks and notes |

### Key methods (callbacks)

| Method | Trigger |
|--------|---------|
| `HandleHumanMoveAsync(index)` | Cell click |
| `HandleHoverStart/End(index)` | Mouse enter/leave |
| `StartNewGameAsync()` | New Game button |
| `HandleUndoMoveAsync()` | Undo button |
| `HandleModeChangedAsync(mode)` | Mode dropdown |
| `HandleGameTypeChangedAsync(type)` | GamePicker |
| `OpenLobby()` / `PlayFromLobbyAsync(type)` | Logo, View all games / start-screen cards |
| `ShowTour` / `SetShowTour(show)` / `PlayTourStopAsync(type)` | The start screen's World tour tab; playing a stop switches to PvC first |
| `IsWatchingTv`, `TvGameNumber`, `TvResults` / `StartTvAsync()` / `StopTvAsync()` | The start screen's CvC TV card and the TV banner above the board |
| `Gauntlet`, `GauntletPlaying`, `GauntletWaiting` / `GauntletFromLobbyAsync()` / `StartGauntletAsync()` / `NextGauntletGameAsync()` / `EndGauntletAsync()` | The start screen's gauntlet card and the gauntlet banner above the board |
| `HandleDifficultyChangedAsync(diff)` | Difficulty dropdown |
| `HandleHintRequested()` | Hint button (PvC) |
| `ToggleHelp()` | Help button |
| `StartTutorialAsync()` / `TutorialNextAsync()` / `ExitTutorialAsync()` | Learn to play, tutorial Next/Finish, Exit |
| `StartPuzzlesAsync()` / `StartPuzzleAsync(i)` / `RetryPuzzleAsync()` / `NextPuzzleAsync()` / `ShowPuzzleHint()` / `ShowPuzzleSolution()` / `ExitPuzzleAsync()` | Puzzles button and PuzzlePanel |
| `StartDailyPuzzleAsync()` | The daily puzzle card |
| `StartReviewAsync()` | Review on the results card, or "Review the game" in the move list |
| `CanTryAgainFrom(index)` / `TryAgainFromAsync(index)` / `RetryNote` | "Try again from here" on a reviewed mistake, and the note while trying again |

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

### GameLobby.razor (start screen)

A card for every game in `GameCatalog.All` (a still of the board, name, tagline). Above the cards, a search box and a chip per kind of game (`GameCategories`) filter them; `GameCategories.Matches` looks for every word in the name, tagline and kind, ignoring case and accents. Filtered-out cards are hidden, not removed, so their stills stay. Until a still is ready the card shows the game's icon on a coloured panel. The stills ship with the app as `wwwroot/images/previews/{Game}.webp` (640×360, lazy-loaded), made by `tools/render-previews` (run the app, then `npm install && node render-previews.mjs`; card and tile games are photographed a few moves into a computer game, since they start on an empty table). Re-run it when a board's look changes. A game with no shipped still is rendered in the browser instead, one at a time, by `js/board3d/lobbyPreviews.js` (`renderPreview` in `boardRenderer.js` draws `BoardSceneState.Preview(game)`, the opening position, on an off-screen canvas) and cached in localStorage as `bg_preview_v{VERSION}_{Game}`; bump `VERSION` when the boards' look changes. The app opens on it unless the restored game has moves (`HomeViewModel.InitializeAsync` sets `ShowLobby`); the header logo and the picker's **View all games** open it again (`OpenLobby`). Three lists narrow the cards further: players and time (`PlayOptions`, which also picks a shorter variant when that is what fits) and how hard to learn (`GameTraits`). **Surprise me** picks from the ones showing; with players or time chosen, its suggestion appears above the cards, already set up to fit. Picking a card calls `OpenGameAsync`, which asks how to play first if the game is new to you (see *StartDialog*) and otherwise calls `PlayFromLobbyAsync`: the current game carries on where it was (its card shows a **Continue** badge when it has moves), any other game starts fresh. Picking a game from the header picker also closes it. While it shows, the game card (and its 3D board) isn't rendered; coming back builds the board again, which plays the camera fly-in.

**StartDialog.** `HomeViewModel.Start.cs`: `OpenGameAsync` sets `Starting` instead of opening a game you haven't met (`bg_met`, your recent games and your records), and `MainLayout` shows `StartDialog` for it. Nothing starts until `StartAsync(StartChoice)`, so a hosted show doesn't begin talking behind the question; closing it changes nothing. Not asked online, while watching the computers, or for the game you're in the middle of. `Surprise(pool)` always shows it, with **Show me another**.

**World tour.** While not online, tabs under the daily puzzle switch between **All games** and **World tour** (`ShowTour`, kept in the view model so it survives a game). The grid stays in the page with `hidden` while the tour shows, so its board stills aren't lost. The tour (`WorldTourView`) is drawn from `WorldTour` in `Core/Tour`: a progress bar and **Next stop** button, the route of regions, then each region's stops with place, era and a line of history. A stop is cleared once its game has a win in `PlayerProgress.Records` (any level, against the computer or online); a region opens once `WorldTour.WinsToAdvance` (2) stops in the region before are cleared. Locked stops are disabled in the tour only; every game can still be played from **All games**. `PlayTourStopAsync` switches to PvC (if not already) and then calls `PlayFromLobbyAsync`, which scrolls back to the top. `WorldTourTests` checks that every game in `GameCatalog` is exactly one stop.

**CvC TV.** While not online, a card under the daily puzzle starts `StartTvAsync`: CvC on Medium, one game after another from a shuffled lineup of `GameCatalog.All` (no repeats until every game has been on), each at its default rules with up to 4 players, at `TvMoveDelayMs` between moves. When a game ends, `ScheduleNextTvGame` notes the result for the banner's scoreboard and starts the next after `TvBetweenGamesMs`; a game still going after `TvMoveCap` moves is cut short. TV games set `_resultPersisted` so they never count, and `SaveGameStateAsync` skips them. **Stop watching** or the logo calls `StopTvAsync`, which restores the settings from before TV and reloads your saved game. Choosing a mode or a new game ends TV where it is (`EndTv`). The results card is hidden during TV. **⏸ Pause** in the banner, or above the board in ordinary CvC, calls `ToggleCvcPause`: `CvcScheduler.Pause` holds the next scheduled move (or next game) instead of running it, and `Resume` runs it; a move already being played finishes, and the one it schedules is held. A new game, another mode or leaving TV clears the pause (`ClearPause`). The timings are `internal` settings (the test project sees internals) so tests can shorten them.

**Gauntlet.** While not online, a card on the start screen starts a gauntlet (or carries on the one under way). `GauntletCatalog.Pick` draws five different two-player games: one from each of four pools (line/connection, capture, dice race, sow/flip/block) and one more, shuffled. Each is played in PvC at the difficulty the gauntlet started on; `_gauntletStarting` stops that new game from ending the gauntlet, which any other new game, mode change or **Give up** does (`DropGauntletAsync`, which also clears storage). When a gauntlet game ends, `RecordGauntletResultAsync` adds Win/Draw/Loss (3/1/0 points) and the banner offers the next game; after the fifth, `IProgressService.FinishGauntletAsync` keeps the best score and count, which drive the *Ran the gauntlet* and *Clean sweep* achievements. Undo is off during a gauntlet game. The run is saved under `bg_gauntlet_v1` and picked up after a reload only if the restored game is its current one (or it was between games). The results card is hidden while a gauntlet is on, as the banner shows each result.

**Games night.** `HomeViewModel.Night.cs` and `Core/GamesNight/NightRun.cs`. `NightDialog` asks for screen or online, players, games and names; `NightPanel` shows the score above the board. Players are numbered for the whole night while seats move round, so always go through `SeatOf`/`PlayerAt`. A night on one screen is kept in `bg_night_v1`; an online one lives in the room. Starting any other game ends it, and undo is off once a game has a result.

**Rivals.** `Core/Personalities/Rivals.cs` has the ladder (`RivalLadder.Rungs`) and what a rival says about earlier games (`RivalMemory`). Results go through `IProgressService.RecordRivalAsync`, for two-player games only. A new personality needs a rung and all its lines.

**Daily challenge.** `Core/Challenges/DailyChallenge.cs`: the date gives the game and the deal's seed. The first finished go is recorded; `/?challenge=yyyy-MM-dd` shows that day's tile on the start screen without dealing.

**Rewards.** `Core/Progress/Rewards.cs` lists what can be earned and how. Earned ids are stored, so clearing records doesn't take them away. The chosen ones are in `GraphicsSettings` (`BoardLook`, `PieceLook`, `Place`) and drawn as described in `3d-rendering.md`.

**Computer personalities.** In PvC the difficulty picker (title starting "Difficulty") has a *Personalities* group; a value of `p:<id>` calls `SetPersonalityAsync`, `match` calls `SetMatchLevelAsync` (the computer matches your level; `IsMatchingLevel`), and a level calls `HandleDifficultyChangedAsync`, which clears both. `ActivePersonality` is the personality only in PvC. The computer plays under the personality's name (`AssignAiNamesIfNeeded`), and `UpdateBanter` (run on every game change) sets `Banter` for the speech bubble under the player bar: a hello at the start, a taunt when the human loses pieces on the computer's move (or Echo copies a move), and a gloat, concession or shrug at the end. The personality's id is saved in the game state.

**Commentary.** `GraphicsSettings.Commentary` (the 🎙️ switch in GameControls) turns on `UpdateCommentary`, run on every game change. It compares the board with the last one it saw (`_piecesSeen`, by cells held) to count captures, but only when exactly one move was added (not after an undo, restore or jump). It looks for a win in one for each side (`WeightedStrategy.FindWinningMove`, inside a try: some rules can't look ahead out of turn, and only up to 150 moves) and asks `SideToMoveInCheck`. `Commentator.Describe` turns those `MoveFacts` into a line, most interesting fact first. The line is not a live region: the move is already announced. Turning the switch on describes the last move at once.

**Voice moves.** `wwwroot/js/voice.js` (`bgVoice`) wraps the browser's speech recognition: `supported()` and `listen()`, which resolves with up to four guesses, or [] on silence, an error or no permission. `DetectVoiceAsync` runs after the first render; the 🎤 bar shows only where it's supported, outside CvC and shared views. `ListenForMoveAsync` hands the guesses to `HandleSpokenAsync`, which builds every legal move with its squares and notation (`SpeakableMoves`) and tries each guess with `VoiceMoves.Match`: castling words, then "column N" for drops, then squares (a letter then a number; spoken numbers and the phonetic alphabet understood), narrowed by a piece name against the notation's first letter. One fit plays it through `PlayMoveAsync` (so online games send it too); several fits list the choices.

**Print and play.** `Pages/PrintAndPlay.razor` (`/print/{game}`, `PrintLayout`: no header) builds its own `GameEngine` with a fresh rules instance, so it never touches a game in progress, at the game's default size and up to 4 players. The board picture comes from `boardRenderer.js` `fillPrint`: `renderPrint` draws `BoardSceneState.Preview(game, players)` with an orthographic camera straight down (or from the front when `board.vertical`), no backdrop, shadows or effects, on white, and puts the PNG into the `img[data-print-board]` itself. The picture is megabytes, far over the circuit's message limit, so it never comes back to .NET. The `<img>` stays in the page (hidden) so switching to the flat grid and back keeps it. The flat grid is `GameBoard` with `Flat` (no renderer; dark squares on Chess, Draughts and Breakthrough). Pieces are counted from the start position (a lone `Mark` beside real pieces is a token, not a piece); a board that starts empty gets about half its cells' worth of blank counters per side. The rules are the game's `{GameType}Help` component.

**Replay clips.** Home's 🎬 Clip (share bar, finished games only, hidden where `clip.js` `supported()` says the browser has no `MediaRecorder` or `canvas.captureStream`) builds `ReplayClip.Frames`: `BoardSceneState.Build` for each position from `GetPositionAfter`, with the win line on the last, and a caption (game, players, move number and notation, then the result). `clip.js` `record` starts a `BoardRenderer` on a hidden canvas with `preview` (no sounds or quality changes) and `keepPixels` (`preserveDrawingBuffer`, so the frame can be copied at any time), copies it each animation frame onto a second canvas with the caption strip, records that with `MediaRecorder`, steps through the frames at `ReplayClip.DelayMs`, and downloads the result. The frames go to the browser in one call (server to client has no size limit); the video never comes back.

### GamePicker.razor (Layout)

The header's game chooser: a button showing the current game's icon and name that opens a grid of every game in `GameCatalog.All` (icon, name, tagline). Items are `menuitemradio` buttons; Escape or a click on the scrim closes it. It calls `OnPick` only when the game actually changes; the optional `OnBrowseAll` adds a **View all games** link that opens the start screen. Icons and taglines come from each `GameDescriptor` (`Icon`, `Tagline`).

### GameStatus.razor

A plate for each player (avatar, name) either side of the turn or result text. The plate of the player to move glows in that player's colour (`plate-active`); the other is dimmed (`plate-waiting`); the winner's plate keeps the glow. The icon beside the text is the game's own piece for the side to move (`GameCatalog.TurnIcon`: ♔/♚ in Chess, slate/shell in Go, ✖️/⭕ in Tic-Tac-Toe); plain shapes such as Connect Four's disc are drawn in that player's colour. Under the text is the move count. In games whose `GameDescriptor.ShowsCaptures` is true (Draughts, Take the Brain, Chess, Breakthrough, Hnefatafl) each plate lists the pieces that player has taken, worked out by `CapturedPieces.Of(engine)` (`CaptureTally.Lost` on the start position from `Engine.GetPositionAfter(0)` and the current board, cached per engine); promotions are not counted as captures. The 3D trays beside the board use the same list. Keep `.status-text`, `.status-icon` and the `status-win` / `status-draw` / `status-playing` classes: tests rely on them. When the game has a clock (`Engine.Clock`), each two-player plate shows a `ClockFace` under the name. With more than two players (`Players` parameter, from `HomeViewModel.PlayersInPlay`) the turn line sits on top and every player's plate follows in a row (`.status-multi`, `.status-plates`; players 3–6 have `plate-extra`).

### GameControls.razor

Player name/color editors (X and O, plus players 3–6 in games for more than two), hint button, AI visualization toggle, step-through controls, perspective sliders (3D). Its **3D graphics** group holds the `GraphicsSettings` switches (backgrounds, shadows, effects, animations, traditional Go stones, high quality, and **Automatic quality**, which lets the renderer turn graphics down on a slow device; see [3D rendering](3d-rendering.md#graphics-settings-and-replays)). When that happens a short notice (`.quality-toast`, `HomeViewModel.QualityNotice`) says what was turned off.

### MoveHistory.razor

Lists moves from `Engine.MoveHistory` with the player who made each (`Engine.MoveMovers`) and its notation (`Engine.MoveNotations`, e.g. "Nf3", "D5", "13/8"). The component doesn't decode moves itself; the engine records the notation as each move is played (see [Move notation](game-engine-and-moves.md#move-notation)).

### Action bar

The bar under the board (`.phase-hint` in `Home.razor`) shows the rules' phase hint (`IPhaseDescriber`) and one button per `GameAction` the rules offer (`IGameActions`), read from `HomeViewModel.Actions` while a human is to move. Pressing one calls `PerformActionAsync`, which re-checks the move is still legal and plays it. Clicking a board cell that matches an action's `Cell` does the same (Backgammon's dice). Current actions: Go "Pass", Backgammon "🎲 Roll dice", Battleship "Random fleet".

### Chess promotion picker

When a human moves a pawn to the last rank, `HomeViewModel.HandleHumanMoveAsync` sees the under-promotion destinations (`to + ChessRules.PromotionStride`) and sets `PendingPromotion` instead of moving. `Home.razor` then shows "Promote the pawn to: Queen / Rook / Bishop / Knight / Cancel" in the phase-hint bar; `PromoteAsync(piece)` plays the move with `ChessRules.PromotionMove`.

### ClockFace.razor

One player's clock: `m:ss`, tenths under ten seconds, `role="timer"` with a spoken label but no live region (it would talk every second). It reads `GameClock.Remaining` every 100 ms on its own `PeriodicTimer` and re-renders only itself, and only when the text changes, so the page doesn't redraw for the clock. Classes: `clock-running` (filled in the player's colour), `clock-low` (red, under 20 seconds), `clock-out` (struck through at zero).

### MainLayout.razor

Header toolbar with all global controls. On the start screen (`ShowLobby`) it shows only the logo and the theme, accent colour, sound and help buttons; the game's settings, New Game and Undo appear once a game is open. The mode picker reads *Pass and play*, *Vs computer*, *Watch computers* (or *Play* / *Watch* for patience) and *Online*; the difficulty picker only shows when a computer plays. Icons come from `Layout/Icon.razor`, one inline SVG line-icon set (moon, sun, volume, help, palette, undo, plus, search, sliders, close) drawn in `currentColor`; use it rather than emoji for chrome. Up to 820px wide the header is one row (logo, game, New Game and Undo as round icon buttons, a **Game settings** toggle and Help): the wrappers become `display: contents` so every control is a flex item of the header, and the game's settings plus the theme, accent and sound buttons fold into a second row that the toggle (`_settingsOpen`, class `settings-open`) shows. Below 1100px the logo drops its title in a game. The clock picker (*No clock*, or a `TimeControl.Presets` entry such as *⏱ 5+3*) shows when `HomeViewModel.IsClockSupported` (two players, not CvC, not a lesson, puzzle or shared game) and is locked inside an online room, which keeps the host's clock. The game picker lists `GameCatalog.All` in order, using each entry's `Name`. Subscribes to `ViewModel.StateChanged` for re-renders.

### SoundControls.razor (sound bar)

Sits under the board, always visible. Music, Effects and Ambience each have an on/off button (`aria-pressed`) and a volume slider (`aria-label`ed ranges, 0–100 sent as 0–1). The music row shows the track playing and a ⏭ skip button, and *Music credits* lists every recorded track with its licence. The component talks to `wwwroot/js/audioSettings.js` (`window.bgAudio`) directly; settings are saved in localStorage (`bg_music`, `bg_music_volume`, `bg_sfx`, `bg_sfx_volume`, `bg_ambient`, `bg_ambient_volume`). It registers itself with `bgAudio.watch` so `OnMusicChanged` updates the track name when the game or track changes. The header's Mute button still silences everything; the bar then dims and says so.

### HelpDialog.razor

Modal with each game's rules and history. The sidebar lists `GameCatalog.All` under kind headings (`GameCategories`), with a search box that filters it; tabs switch between the game's **Rules**, the component `Components/Help/{GameType}Help.razor`, and its **History**, `Components/History/{GameType}History.razor`. Both are found by name (`HelpDialog.HelpComponent`, `HelpDialog.HistoryComponent`) and shown with `DynamicComponent`. The styles in `HelpDialog.razor.css` reach into those pages with `::deep`. Selected game and tab persist while the dialog is open. Help opens on the game being played and its rules; `HomeViewModel.OpenHistory(game)` (the world tour's 📜 History buttons) opens it on another game's history instead. On opening, the sidebar scrolls the chosen game into view (`bgUi.reveal`).

### StatsPanel.razor

"Your record" for the current mode only (win/loss/draw from `IStatsService`); "All modes" unfolds the other modes. Refreshes via `StatsRefreshRequested` event. Reset clears these and the per-game records (`ResetRecordsAsync`); tutorials, puzzles and achievements are kept.

### ProgressPanel.razor (per-game record and achievements)

Under "Your record": the selected game's record from `ViewModel.Progress` (played, win rate, current streak with the best in its tooltip, fastest win in moves, and a win/draw/loss bar), then "n / N achievements". That button unfolds every achievement; locked ones are greyed out with a 🔒.

- **What counts:** only games that are yours to win, against the computer or online (`PersistResultAsync`); tutorials and puzzles don't count. A draw doesn't break a streak. "Hard wins" count only against the computer on Hard.
- **Storage:** `IProgressService` (`LocalStorageProgressService`, one JSON blob under `bg_progress_v1`) holds the records, finished tutorials (**Finish** on a tutorial's last step), solved puzzles and the date each achievement was unlocked. Puzzles solved before it existed (`bg_puzzles_solved`) are folded in on first load.
- **Achievements:** each `RecordGameAsync`, `CompleteTutorialAsync` or `SolvePuzzleAsync` call returns the achievements it newly earned (`AchievementCatalog.NewlyEarned`). `HomeViewModel.AnnounceAsync` queues them, and Home shows each in turn as an "Achievement unlocked" toast in the bottom-right corner for 4.5 s (click to dismiss).
- **Daily puzzle:** `PuzzleCatalog.Daily(date)` picks one puzzle a day from a fixed shuffle of every puzzle (by an FNV hash of the ids, so it is the same on every server), cycling through them all. The date is the player's own, from the browser (`tttStorage.today`), falling back to the server's. Solving it as the daily (a `PuzzleSession` with `IsDaily`) calls `SolveDailyAsync`, which stores the day; `PlayerProgress.DailyStreak(today)` counts the days in a row (today not solved yet doesn't break it), and seven in a row earns *Seven days running*.
- **Adding an achievement:** add an `Achievement` to `AchievementCatalog.All` with a rule over `PlayerProgress`. It applies on the player's next recorded game, tutorial or puzzle.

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
| `tttStorage.getItem/setItem/removeItem(key, …, area)` | `localStorage.js` | All browser storage, only through `IBrowserStorage` (`area` is `local` or `session`) |
| `tttStorage.setAccent(color)` | `localStorage.js` | Theme accent colour |

Interop calls happen in ViewModel methods, deferred to `OnAfterRenderAsync(firstRender)` for initial loads. Read and write storage through `IBrowserStorage`, never `localStorage` directly. For best-effort calls use the `SafeJs` extensions (`TryInvokeVoidAsync`), which swallow the failures that mean the browser isn't there (see *Persistence* in `architecture.md`).

## Styling

- Global styles in `wwwroot/app.css`; each component has scoped CSS (`*.razor.css`)
- CSS variables: `--accent` (user-configurable theme color), the type scale `--fs-xs` … `--fs-2xl`, `--font` (body) and `--font-display` (headings, titles)
- The header is a dark translucent bar in both themes (`--header-bg`, `--header-text`, `--header-muted`, `--header-border`, `--header-control`, `--header-control-hover`), so the 3D scene stays the focus; header selects and buttons are restyled for it in `app.css`
- Animation classes: `shake`, `ShowResetAnim`, camera overlay transitions

## Adding UI for a new game

1. **Catalog entry** — `GameCatalog.All` gives the name (game picker, help sidebar, tab title), board size, layers, win length and "play as" labels; no view-model or header edits needed
2. **Help** — `Components/Help/{GameType}Help.razor`, plus a lesson in `Core/Tutorials/TutorialCatalog.cs`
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

## Tutorials

Every game has a short guided lesson (**🎓 Learn to play** under the board). The lessons are data in `Core/Tutorials/TutorialCatalog.cs`; each is a list of `TutorialStep`s:

- **Reading step** (`Say`): text and a **Next** button. Moves are refused with a nudge.
- **Scripted move** (`Do`): the learner must play one exact move (`Expect`). Its squares pulse on the board (`TutorialSpotlight` → `BoardSceneState.Spotlight` → rings in `updateMarkers`). Any other move is refused: the board shakes and the panel shows a nudge. An optional `Reply` scripts the opponent's answer, so the next step's text can rely on the position.
- **Free move** (`Play`): any legal move; with `ShowMoves` every legal move is ringed. `Done` lets a step span several clicks (a Code Breaker guess).
- **The last step** is always a reading step and is free play: the learner may finish the game against the computer, then **Finish** (or **Start again**).

`TutorialSession` holds the progress and is engine-agnostic, so `TutorialTests` plays every lesson through the real rules and fails if a scripted move stops being legal. While a tutorial runs, `HomeViewModel` switches to PvC with the learner as X (restoring the previous mode and side on Exit). It drives the opponent itself (`RunOpponentAsync`, which suppresses the usual AI scheduling until free play), locks input while the opponent moves (`TutorialBusy`), hides the results card, disables Undo and doesn't record the result in the stats. Switching game or opening the start screen ends the tutorial.

When you add a game, add its lesson to `TutorialCatalog` (the catalog test fails without one). Keep the text in step with the game's help page.

## Puzzles

**🧩 Puzzles** (under the board, for games that have some) opens the first unsolved puzzle of the selected game. Puzzles are data in `Core/Puzzles/PuzzleCatalog.cs`:

- **The position** is a list of setup moves from the opening. `StartPuzzleAsync` replays them with `RestoreGame`, so the move list, replays, captures and saving work as in any game. Helpers write the moves readably: `C("e2", "e4")` for chess, `Drops(...)` for Connect Four columns, `G(row, col)` for Gomoku, `Stones("A3 B3", "A2 B2")` for a Go diagram.
- **The goal** (`Aim`) is to be reached within `Moves` of your own turns as `Learner`: `Win`, `Capture` (one of the `Target` pieces, or any), `MakeLife` (the Go group on `Target` is safe for good, by Benson's rule in `GoLife`), `Occupy` (a `Target` square, such as a corner in Reversi) or `WinTheCount` (play to the end, however many turns). A chain of jumps, or a mill and the man it takes, is one turn. The `Target` is ringed until the hint is shown. After every move, `PuzzleSession.Update` (called from `OnGameStateChanged`) marks the puzzle solved, failed (the game ended otherwise, or the turns ran out), or still playing.
- **The defence** comes from `PuzzleSolver`, an exact search to the move limit: a wrong move meets the reply that spoils it, and otherwise the capture, life and corner puzzles get the reply that holds out longest. Where nothing helps, or the search passes its budget, the **Hard** computer moves. On a big board `Region` limits the search to the points that matter. Once it is settled, the computer stops and input is locked.
- **Hint** rings the piece of the key move (or the point, for placements). **Show solution** rings the whole move before the first move, and explains it after a miss. **Try again**, **Next puzzle** and the numbered picker restart from the set position.
- Solved puzzles are remembered by `IProgressService` (ticks in the picker). While a puzzle is open, results don't count in the stats, Undo is off and the results card is hidden. Exit, New Game, switching game, mode, side or difficulty, or opening the start screen ends it and puts the previous mode, side and difficulty back.

`PuzzleTests` replays every setup, checks that the learner is to move and the key move is legal, then plays the key move against the best defence and requires the goal in time. For the games small enough to search whole (Go, Reversi, Shogi, Nine Men's Morris, Lines of Action, Alquerque, Kōnane, Fox and Geese) it also proves that the key is the only solution and that there is no quicker one, and for Go that no reply outside the region escapes. A puzzle that stops working after a rules change fails the build.

## Results card

Shown when `Engine.Result != InProgress` (and not while replaying). It names the winner (or a draw), the reason the rules gave, the number of moves and the game, with **Rematch** (`StartNewGameAsync`), **Replay** (closes the card and starts `ToggleReplayPlayback` from move 0) and a close button. It sits inside the game card over the top of the board (bottom of the card on phones), so it never covers the header however many lines the header wraps to. Closing hides it for that finished game only (`Home.razor` remembers game, move count and result).

The camera cue line over the board only appears when the CvC camera director has a message (`CameraCueMessage`). Starting a new game or changing mode clears it (`CameraOverlayManager.Reset`), so a CvC note like "A draw. Next game shortly" doesn't linger in other modes. In CvC it shows the result between games and clears when the next one starts; the fork note lasts one move.

In CvC, game end triggers automatic restart after a pause — the card may show briefly.

## Accessibility

The 3D canvas is `aria-hidden`. Keyboard and screen-reader play go through the DOM grid behind it (`GameBoard`/`GameCell`), which is visually hidden but focusable while the 3D board shows. The focused cell is highlighted in 3D.

**Keyboard** (`wwwroot/js/navigation.js`):

| Key | Does |
|-----|------|
| Tab | Enters the board on the last focused cell, or the first one you can play (the grid is one tab stop) |
| Arrow keys | Move between squares in the layer |
| Home / End | Start / end of the row (with Ctrl: first / last square) |
| PageUp / PageDown | Next / previous layer on 3D Tic-Tac-Toe |
| Enter / Space | Play the focused square: place, select a piece, or move the selected piece there |
| Escape | Drop the selected piece (`OnCancel` → `HomeViewModel.ClearSelection`) |

`navigation.js` keeps exactly one cell at `tabindex="0"` after every render. The board's `aria-describedby` text explains the keys.

**Screen readers:**
- **Structure:** the grid is `role="grid"` → `role="row"` (`display: contents`, so the layout is unchanged) → cells with `role="gridcell"`, `aria-selected` and `aria-disabled` on squares you can't play.
- **Cell labels:** these come from `CellDescription`, in the game's own terms, with squares named as in Move History ("e4, White knight", "c5, Black stone", "Row 2, column 3, marked X", "Row 1, column 4, hit", "4 seeds"). Hidden pieces read as "hidden". The selected piece adds ", selected" and legal targets add ", can move here".
- **Announcements:** a polite live region in `Home` reads `HomeViewModel.Announcement`: each move ("Player O: Nf6. Player X to move." / "Your turn."), the result, selections ("Selected e2, White pawn. 2 moves.") and "Selection cleared."

**Other:**
- The camera overlay uses `aria-hidden` when inactive.
- The results card uses `aria-live="polite"`.

## Component testing (bUnit)

See [Testing](testing.md). Component tests mock `IGameEngine` and register services in bUnit's `Services` collection.

Example pattern from `HomeTests.cs`:

```csharp
JSInterop.Mode = JSRuntimeMode.Loose;
Services.AddSingleton(engineMock.Object);
Services.AddScoped<HomeViewModel>();
var cut = Render<Home>();
```

## Puzzles and game review

- **Adding puzzles:** a puzzle is a setup (moves from the opening), the side to play, a move limit and the key move; `PuzzleTests` replays every setup and checks the key reaches the goal in time against the best defence. Most puzzles were found by a scratch search that plays the computer against itself and keeps positions with exactly one move that forces a win in 1 or 2 (no faster win). Their setups are whole games, pasted in the engine's encoding with `Encoded(...)`. Write each explanation from the position and the solution line, and check it: a search can't tell a pawn from a knight. `GameReviewerTests` also checks that at each of these puzzles every other move is reported as a missed win.
- **Game review** (`Core/Review/GameReviewer.cs`): after a game, looks at each reviewed move (your moves against the computer or online, both sides otherwise). Two verdicts come from an exact search, so they are only claimed when certain: a **missed win** (a forced win in 1 or 2 of your moves was there, and the move played keeps none) and a **blunder** (the move let the other side win at once when another move would have stopped it). It runs off the circuit on its own copy of the rules (`HomeViewModel.Review.cs`), reports the move it is at, and is dropped when the game moves on. Afterwards the replay opens at the first move that decided the game, or else the first mistake.
- **Smaller mistakes** are weighed on the game's scale (`Core/Review/ReviewScale.cs`), a short alpha-beta search that follows captures to the end: **lost** pieces, a **missed chance** to win some, a **worse position**, or letting the other side **force a win**. A verdict stands only when the last two depths that finished agree, so a loss merely pushed past the end of the search isn't called avoidable. Prefer a plain count that can be said in words over the computer player's own score, which is tuned for choosing moves. Set the margin by playing Hard against Easy: Hard should get few marks. Solved games use the solution instead.
- **Limits:** `NodeBudget`, `WeighBudget` and `TimeLimit` (positions cost far more in some games than others); past them the review says nothing. Games with dice, cards or hidden pieces, more than two players (but for Chinese Checkers, `ReviewRace`), or several choices to a turn aren't reviewed (`GameReviewer.Supports`). Games with `IGameActions` buttons are reviewed only if listed in `ActionsUnderstood`. Games won on a count (`WonOnCount`) aren't searched for missed wins, since finishing later is no mistake there.
- **Trying again from a mistake:** replaying a marked move offers **Try again from here** (against the computer or hot-seat, not online or computer-vs-computer). `TryAgainFromAsync` restores the game to just before that move and sets `RetryNote`, which says what went wrong last time without the better move (the review note has that). The first result was already recorded, so `_resultPersisted` stays set and the replayed ending doesn't count, as with an undo after the end. The saved game keeps that (`GameState.Counted`) and the note, so a reload doesn't change it. A new game clears the note.


## 80s/90s Retro Tech OS Design System (2026-12-31)

- **Dual retro themes (`app.css`):** Putty-beige light theme (`#ebe6da`, accent `#d94e1f`) and graphite-phosphor dark theme (`#0e1116`, accent `#4ef0b5`), subtle dot-grid backdrop, `--font-mono` technical metadata, and matching `prefers-color-scheme` `theme-color` meta tags in `App.razor`.
- **Unified Lobby (`GameLobby.razor`):** Integrates all 268 games (176 board/card/dice + 92 electronic arcade titles) with search, player count (including 5 local 2P Duel electronic titles), length, ease, hardware category counters (`BRD`/`LCD`/`VFD`/`CRT`), Bento Command Deck, Era Ribbon (`Ancient` → `1990+`), and sticky mobile thumb bar.
- **Slim Header & `#settings-drawer` (`MainLayout.razor`):** Keeps top navigation uncluttered (`Brand`, `GamePicker`, `Search 268 ^K`, `New`, `Undo`, `Settings ⚙`, `Theme`, `Mute`, `Help`) while moving Mode, Players, Rules, Clock, Side, Opponent/Personalities, Board Size, `3D graphics` quality (with live tier badge & `Reset`), 3D/Perspective, Accent colour, and mobile `Theme`/`Mute` buttons into `#settings-drawer` (with `Escape`-to-close).
- **Command Palette (`CommandPalette.razor` + `js/commandPalette.js`):** Global `Ctrl+K` / `Cmd+K` / `/` modal launcher with multi-token fuzzy ranking, `aria-live` match count, automatic scroll-into-view on arrow navigation, Escape close from anywhere inside the modal, and quick actions (`New Game`, `Undo Move`, `Open Game Settings`, `Print and Play`, `Daily Puzzle`, `Surprise Me`, `Show All Games`, `Handhelds`/`Tabletops`/`Vectrex` shelves, `World Map`, `Timeline`, `CvC TV`, `Theme`, `Mute`, and `Graphics:` tier switches).
- **Arcade Cabinet (`ArcadeCabinet.razor`):** Unified embedded frame (`?embed=1` hides redundant inner back links while keeping sound controls) with `← Deck` (auto-focused on open), shelf counter (`X / N`), `Prev`/`Random`/`Next`, `Link` copy button with `Copied!` feedback for shareable `/?arcade=<id>` URLs, fullscreen anchor, `sandbox` hardening, CRT scanline shimmer behind the iframe, and `Alt+B`/`[`/`]`/`R` keyboard shortcuts.
- **Accessibility:** Skip-to-main-content link (`.skip-link` → `#main-content`), `<noscript>` banner in `App.razor`, crisp `:focus-visible` outlines across Retro Tech OS controls, and high-contrast vignette suppression in 3D PBR mode.
