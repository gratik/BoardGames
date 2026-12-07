# Architecture

## Overview

BoardGames uses a layered, plugin-based architecture. Game-specific logic lives in `IGameRules` implementations; shared orchestration lives in `GameEngine` and `HomeViewModel`.

```
┌──────────────────────────────────────────────────────────────┐
│  Presentation (Blazor Razor Components)                      │
│  Home.razor, GameBoard, GameCell, MainLayout, HelpDialog     │
└────────────────────────────┬─────────────────────────────────┘
                             │ injects / binds
┌────────────────────────────▼─────────────────────────────────┐
│  ViewModel                                                   │
│  HomeViewModel — UX, CvC scheduling, persistence, highlights │
└────────────────────────────┬─────────────────────────────────┘
                             │
┌────────────────────────────▼─────────────────────────────────┐
│  Application services                                        │
│  GameEngine, AiPlayer, CvcScheduler, CameraOverlayManager    │
└────────────────────────────┬─────────────────────────────────┘
                             │
┌────────────────────────────▼─────────────────────────────────┐
│  Domain (Core)                                               │
│  IGameRules*, Board, enums, BoardConfiguration               │
└────────────────────────────┬─────────────────────────────────┘
                             │
┌────────────────────────────▼─────────────────────────────────┐
│  Infrastructure                                              │
│  LocalStorageStatsService (browser persistence)              │
└──────────────────────────────────────────────────────────────┘
```

## Dependency injection

All services are registered in `Program.cs` with **scoped** lifetime (one instance per Blazor circuit):

| Service | Implementation | Role |
|---------|----------------|------|
| `IGameRules` (one per game) | Registered from `GameCatalog.All` | Game logic plugin |
| `IGameEngine` | `GameEngine` | Turn management, history, events |
| `IAiPlayer` | `AiPlayer` | Routes AI by difficulty |
| `IAiStrategy` (×3) | Random, Weighted, Minimax | Difficulty-specific move selection |
| `IStatsService` | `LocalStorageStatsService` | Win/loss/draw stats |
| `HomeViewModel` | `HomeViewModel` | UI state and orchestration |

`GameEngine` receives `IEnumerable<IGameRules>` and picks the active ruleset:

```csharp
_currentRules = _rulesets.First(r => r.Type == type);
```

## Data flow: human move

```
User clicks cell (3D canvas → GameBoard.OnSceneCellClick, or DOM GameCell)
  → GameBoard.OnHumanMove
    → HomeViewModel.HandleHumanMoveAsync
      → IGameEngine.HumanMove(from, to)
        → IGameRules.ExecuteMove + CheckResult
          → GameEngine.NotifyGameStateChangedAsync
            → HomeViewModel.OnGameStateChanged
              → SaveGameState, highlights, schedule AI (PvC)
                → HomeViewModel.StateChanged
                  → Home.razor StateHasChanged
```

## Data flow: AI / CvC move

```
CvcScheduler fires after delay
  → HomeViewModel.TriggerAiMoveWithIndicatorAsync
    → IGameEngine.TriggerAiMove
      → IAiPlayer.ChooseMove → decode (from, to)
        → ApplyMoveAsync (same path as human)
          → OnGameStateChanged
            → Schedule next CvC move if still in progress
```

## Event model

- `GameEngine.GameStateChanged` — `Func<Task>?`; invoked after every state change; handlers run in parallel via `Task.WhenAll`.
- `HomeViewModel.StateChanged` — `Action?`; synchronous UI refresh signal.
- `HomeViewModel.StatsRefreshRequested` — `Func<Task>?`; triggers stats panel reload after game ends.

Components subscribe in `OnInitialized` and unsubscribe in `Dispose`.

## Online play

`OnlineRoomService` (singleton) holds rooms. Each `OnlineRoom` owns a `GameEngine` resolved from its own DI scope, plus two seats.

- **Joining:** the view model swaps its engine for the room's and subscribes to its events, so a move by either player re-renders both browsers through their own Blazor circuits.
- **Moves:** they go through `OnlineRoom.MoveAsync`, which runs under a lock and only accepts the seat whose turn it is.
- **Viewer side:** each browser passes its own seat to `GameBoard` as `PlayerSide`. The room's engine is shared, so `IGameEngine.HumanSide` can't be used for this. Hidden pieces follow the seat.
- **Storage:** online games aren't saved to local storage, but results count towards the *Online* stats card.

## Persistence

| Key | Content | Written by |
|-----|---------|------------|
| `ttt_game_state` | Serialized game + move history | `HomeViewModel.SaveGameStateAsync` |
| `ttt_player_prefs` | Player names and colors | `HomeViewModel.SavePlayerPrefsAsync` |
| `ttt_stats_{mode}` | Win/loss/draw counts per mode | `LocalStorageStatsService` |
| `ttt_muted` | Sound mute flag | `HomeViewModel.ToggleMuteAsync` |
| `ttt_graphics` | 3D graphics switches | `HomeViewModel.SetGraphicsAsync` |
| `ttt_accent` | Theme accent color | `MainLayout.OnAccentChanged` |

Game state is restored on first render (`Home.razor` → `InitializeAsync`). JS interop must run in `OnAfterRenderAsync(firstRender: true)` because prerendering has no browser context.

## Design patterns in use

| Pattern | Where |
|---------|-------|
| **Strategy** | `IAiStrategy` per difficulty |
| **Plugin / rules** | `IGameRules` per game type |
| **MVVM** | `HomeViewModel` + thin Razor components |
| **Event-driven UI** | Engine events → ViewModel → component refresh |
| **Fire-and-forget scheduling** | `CvcScheduler`, `CameraOverlayManager` |

## Blazor Server considerations

- Components and ViewModel share a scoped DI container per circuit.
- Fire-and-forget tasks (`CvcScheduler`) run on the thread pool; UI updates must go through `InvokeAsync(StateHasChanged)`.
- `GameEngine.InvokeHandlerAsync` uses `ConfigureAwait(false)` — handlers may not resume on the Blazor sync context.
- JS interop calls from handlers should be wrapped in try/catch (see `SaveGameStateAsync`).

## Extension points

| Goal | Primary touch points |
|------|---------------------|
| New game | `IGameRules`, `GameType`, a `GameCatalog` entry, `Components/Help/{GameType}Help.razor`, 3D board style |
| New AI difficulty | `Difficulty` enum, new `IAiStrategy`, `AiPlayer` registration |
| New UI feature | `HomeViewModel` + relevant component |
| New persistence | `IStatsService` or new keys in ViewModel |
| Custom board/piece rendering | `wwwroot/js/board3d/` (3D) and `GameCell.razor` (DOM fallback) |

See [Adding a game](adding-a-game.md) for the full extension workflow.
