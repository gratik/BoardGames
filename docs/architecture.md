# Architecture

## Overview

`BoardGames.Core` builds the game engine, catalog, rules and shared services with the standard .NET SDK. The web host and command-line tools reference that assembly. Core has no dependency on Blazor or the host. Its sources still live under `src/BoardGames.App/Core/` and retain the `BoardGames.App.Core` namespace. The web project excludes these files from compilation. Add any embedded game data to `src/BoardGames.Core/BoardGames.Core.csproj` so the rules can load it in both the host and the tools.

BoardGames uses a layered, plugin-based architecture. Game-specific logic lives in `IGameRules` implementations; shared orchestration lives in `GameEngine` and `HomeViewModel` (which delegates online rooms, move interaction, and persistence to `OnlineSession`, `MoveInteraction`, and `PersistenceCoordinator`).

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
│  BrowserStorage, SafeJs, LocalStorage*Service (browser)      │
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
| `IBrowserStorage` | `BrowserStorage` | All `localStorage` / `sessionStorage` reads and writes |
| `IStatsService` | `LocalStorageStatsService` | Win/loss/draw stats |
| `IProgressService` | `LocalStorageProgressService` | Records, tutorials, puzzles, achievements |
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

`OnlineRoomService` (singleton) holds rooms. Each `OnlineRoom` owns a `GameEngine` resolved from its own DI scope, a seat for each player the game was set up for (two to six, `config.Players`) and any number of spectators.

- **Joining:** the view model swaps its engine for the room's and subscribes to its events, so a move by either player re-renders both browsers through their own Blazor circuits.
- **Moves:** they go through `OnlineRoom.MoveAsync`, which runs under a lock and only accepts the seat whose turn it is, once every seat is taken.
- **Computer seats:** the host of a room for three or more can fill the empty seats with computers (`FillWithComputers`), at the host's difficulty when the room was made. The room plays them itself (`RunComputersAsync`, one move at a time under the same lock, `ComputerDelay` apart). Someone joining later takes over the first computer's seat.
- **Rematches:** every person seated must ask (computers always agree); then everyone moves one seat on in turn order, so with two they swap sides.
- **Viewer side:** each browser passes its own seat to `GameBoard` as `PlayerSide`. The room's engine is shared, so `IGameEngine.HumanSide` can't be used for this. Hidden pieces follow the seat.
- **Storage:** online games aren't saved to local storage, but results count towards the *Online* stats card and the per-game record (not for spectators).
- **Who is who:**
  - A player is a *client id*, kept in `sessionStorage` (`bg_client_id`). It is per tab and survives a refresh, so a second tab in the same browser is a different player.
  - Each page load also has a *connection id*. A seat remembers which connection holds it, so a late "disconnect" from an old tab doesn't mark the player away after they have already rejoined.
- **Quick match:** `OnlineRoomService.QuickMatchAsync` seats the player in a waiting room for the same game, or opens one.
  - Only rooms a quick match opened (`OnlineRoom.IsOpen`, saved with the room) take part, and only while a seat is empty, no move has been made and someone at the table is connected (`IsWaitingForAnyone`). The same settings are preferred, then the fewest empty seats, then the longest wait.
  - Matches are made one at a time (`_matching`), so two people asking together find each other. `OnlineRoom.TakeSeat` finds and takes a seat in one step, so joining by code can't take the same one.
  - Pages in Online mode without a room list `WaitingGames` and redraw on `WaitingChanged`.
  - Someone who drops out while waiting isn't matched until they are back. If another player started waiting meanwhile, the returning page joins them (`MatchAgainIfAloneAsync`).
- **Invite links:** the room bar's 🔗 **Invite link** shares `/?room=CODE` (`bgShare.invite` in `navigation.js`): the share sheet on touch devices, otherwise the clipboard. Where the browser refuses both, a box shows the link selected, to copy by hand. `Home` reads `?room=` (`SupplyParameterFromQuery`) after start-up and calls `JoinFromLinkAsync`, which switches to Online, joins, then drops `?room=` from the address (`bgShare.clearRoomParam`) so a refresh rejoins through `sessionStorage`. A link to a closed room says it has expired.
- **Rematch:** neither player can restart the room alone. New Game (or the result card's button) calls `OnlineRoom.RequestRematchAsync`: the first call records an offer (`RematchOfferedBy`), and the other player's call accepts it. Then the seats swap, so whoever moved second moves first, and the offered game starts. Either player can decline or withdraw (`DeclineRematch`); an offer also lapses when a player leaves. Each page follows its client id to the new seat in `OnSeatsChanged`. An offer mid-game reads as "offers a new game".
- **Spectators:** joining a full room by its code lets you watch instead of failing. Spectators can't move or start a rematch, and the room bar shows 👁 and how many are watching.
- **Reconnecting:**
  - `OnlineConnectionHandler` (a `CircuitHandler`) reports the SignalR connection dropping (`OnConnectionDown`) and coming back (`OnConnectionUp`). A drop marks the seat *away* (`OnlineRoomService.Disconnect`) for `ReconnectGrace` (2 minutes).
  - The opponent's room bar counts the grace period down. If the same page reconnects, it takes the seat back (`Resume`).
  - After a refresh, `InitializeAsync` reads the room code from `sessionStorage` (`bg_online_room`) and calls `Rejoin`.
  - When the grace period runs out, the seat is freed: someone else can join, and the dropped page is told its seat was given up.
  - **Leave** frees the seat at once. A room with no players and no spectators closes.
- **Games night:** `OnlineRoom.Night` holds the games, players and winners. `BeginNight` starts it, each result is noted once, and when everyone is ready the rematch opens the night's next game with the seats moved round. It is saved in `RoomSnapshot`.
- **Reactions:** 👍 👏 😮 😂 🔥 🤝 buttons in the room bar call `OnlineRoom.React`, which allows one reaction per connection every 0.7 s and only these emoji and the phrases in `ReactionPhrases`. The `Reacted` event reaches every circuit in the room, and each shows the emoji and the sender's name floating up over the board for 2.6 s (`ViewModel.Reactions`).

## The connection

Every page lives on its WebSocket to the server, so how it copes with a poor network decides how the site feels. When a network loses data, an open connection can stall for 20 seconds while a new one would work at once.

- **Noticing:** the server sends something every 5 seconds (`KeepAliveInterval` in `Program.cs`), and the page gives up after 15 seconds of silence (`js/connection.js`, which starts Blazor in place of its autostart).
- **Coming back:** once a WebSocket has worked on the page, reconnecting opens a new one directly instead of asking over HTTP first, because that request would go down the connection that has stalled. Every third attempt asks as usual, in case WebSockets have stopped working. An attempt that hasn't opened in 8 seconds is dropped, and attempts go on every few seconds for about as long as the server keeps the page's place (3 minutes).
- **What the player sees** (`ReconnectModal`): nothing for 2 seconds, then a small note at the bottom with the board still in view, and the box over the page only after 20 seconds. Blazor's "unhandled error" bar, which it raises for each failed attempt, is hidden meanwhile.
- **After a restart** (a deploy) the server no longer knows the page, so it reloads, and the game comes back from the browser's storage.

## Clocks

A game can be played with a clock: `BoardConfiguration.Clock` holds a `TimeControl` (minutes + seconds a move, from `TimeControl.Presets`), and `GameEngine` gives it a `GameClock` for two-player games not played computer against computer.

- **Rules:** nothing runs until the first move, which isn't timed. Then the clock of the player to move runs; handing the turn over adds the increment (an extra turn, as in Mancala, doesn't). When a clock reaches zero the other player wins, reason *Out of time*. The game ending on the board stops both clocks. With a clock **undo is off** (`CanUndo`), as over the board.
- **Threads:** `GameClock` is locked inside, because moves arrive on a circuit and the time-out on a timer (`TimeProvider.CreateTimer`; `TimeProvider` comes from DI, so tests use `FakeTimeProvider`). The engine raises `GameStateChanged` from that timer, so the view model subscribes to its local engine through `OnLocalStateChanged`, which hands every change to the circuit's dispatcher (inline when already on it). Room engines were already dispatched.
- **Online:** the room's engine has the clock, so both players and spectators read the same one; the host's setting applies, and the picker is locked in a room.
- **Saving:** the time control and both remaining times are saved with the game after every move; a reload carries on from there with the player to move (time since the last move isn't saved). Shared games and the review replay have no clock.

## Sharing games

`Core/Sharing` holds a game as it travels (`SharedGame`): the game, its settings, every move in the engine's encoding, the players' names and the date. Replaying the moves rebuilds it, so the dice and hidden pieces come back exactly as they were.

- **Formats:** the saved file (`*.game.json`) is the record as JSON (`format: "boardgames.game"`, `version: 1`). A share link (`/?game=…`) is the same JSON, Brotli-compressed and base64url-encoded: a 300-move game of Go fits in under 1,200 characters.
- **Reading is defensive:** `SharedGame.TryRead` takes a link code or a file's text and returns null with a reason for anything malformed, of another format, from a newer version, too large (it stops decompressing at 256 KB) or naming an unknown game. Names are cut to 40 characters. Whether the moves are legal is the engine's business when it replays them; if only some replay, the banner says how many.
- **Standard formats, out** (`GameExport`): PGN for Chess (X is White, the engine's SAN, wrapped under 80 columns) and SGF for Go (X is Black, passes as empty moves, area scoring and the app's komi).
- **Standard formats, in** (`GameImport`): a PGN or SGF file becomes a `SharedGame` and opens like a shared link, view only. Only the main line is read: comments, annotation glyphs and side lines are skipped.
  - **PGN:** each move is matched by trying every legal move and comparing the engine's own SAN, ignoring check marks, `!?`, `e.p.` and `e8Q` against `e8=Q`. Games from a FEN set-up, or variants such as Chess960, are turned away with a reason, as is the first illegal move.
  - **SGF:** a recursive reader of the game tree follows the first branch each time, to a depth of about 2,000 so a file of brackets can't exhaust the stack. Sizes must be one the app plays (9, 13, 19). Handicap and set-up stones, and the same colour moving twice, are turned away, since the engine can't replay them.
- **The share bar** under Move History: 🔗 **Share link** (share sheet, else clipboard, else a box to copy from), ⬇ **Save** (the file), ⬇ **PGN** / **SGF** where the game has one, 📂 **Open** (a saved file, PGN or SGF, via `InputFile`, 512 KB at most). Opening a game stops any confetti still falling, and a finished game that's opened isn't celebrated. The result card has 🔗 **Share** too.
- **Viewing someone else's game** (`OpenSharedGameAsync`): view only (`InputLocked`), in PvP mode so no computer moves, with the shared names. `SharedView` stops `SaveGameStateAsync` writing over your own game, and the result never counts towards your record. **Back to my game** restores your settings and your saved game; starting any new game also leaves the shared one.

## Persistence

All storage from C# goes through `IBrowserStorage` (`Infrastructure/BrowserStorage.cs`), which calls `tttStorage` in `localStorage.js`. It reads and writes strings or JSON, in `StorageArea.Local` or `StorageArea.Session`, and never throws:

- If the browser can't be reached (prerendering, a closed tab, a disconnected circuit, storage blocked or full), a read comes back with `Available = false` and an empty value, and a write returns `false`. Script errors are logged as warnings, the routine cases at debug level.
- A stored value that isn't valid JSON for the type asked for is logged, removed, and read as empty.
- Use `ReadJsonAsync` when "nothing stored" and "couldn't ask" must be told apart. For example, `LocalStorageProgressService` doesn't cache an empty read made while prerendering. Otherwise use the `GetAsync` / `GetJsonAsync` shortcuts.

Other JS calls that are best-effort (sounds, effects, audio controls, the 3D renderer) use the `SafeJs` extensions (`TryInvokeVoidAsync`, `TryInvokeAsync<T>`), or catch `SafeJs.IsUnavailable(ex)` when they need to react to a failure. A failed sound or confetti call can no longer break the CvC loop or skip the save after a move.

In tests, `FakeBrowser` (in `tests/BoardGames.Tests/Infrastructure`) is an in-memory `IJSRuntime` with `Local` and `Session` dictionaries and an `Unavailable` switch. Its `Storage` is the real `BrowserStorage`.

| Key | Content | Written by |
|-----|---------|------------|
| `ttt_game_state` | Serialized game + move history | `HomeViewModel.SaveGameStateAsync` |
| `bg_music`, `bg_music_volume`, `bg_sfx_volume` | Music on/off and volume, sound-effect volume | `music.js`, `sound.js` |
| `ttt_player_prefs` | Player names and colors. Only PvP names are saved; computer names in PvC/CvC, and renames made there, never replace them | `HomeViewModel.SavePlayerPrefsAsync` |
| `ttt_stats_{mode}` | Win/loss/draw counts per mode | `LocalStorageStatsService` |
| `bg_progress_v1` | Per-game records, finished tutorials, solved puzzles, days the daily puzzle was solved, unlocked achievements | `LocalStorageProgressService` |
| `bg_client_id`, `bg_online_room` (sessionStorage) | This tab's online identity and current room, for rejoining after a refresh | `HomeViewModel` |
| `ttt_muted` | Sound mute flag | `HomeViewModel.ToggleMuteAsync` |
| `bg_ambient` | Background sound switch (`off` when turned off) | `ambience.js` via `HomeViewModel.ToggleAmbientAsync` |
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
- **View-model state changes only on its circuit's dispatcher** (`HomeViewModel.Circuit.cs`):
  - Work that starts on the circuit stays there, because every `await` resumes on the circuit's synchronisation context. That covers clicks, the replay and step-play loops, `CvcScheduler`'s delays, toasts and countdowns. So never start view-model work with `Task.Run`, `ContinueWith(…, TaskScheduler.Default)` or `async void`.
  - Work that arrives from another circuit is handed over with `DispatchAsync`. An online room raises `SeatsChanged`, `Reacted` and its engine's `GameStateChanged` on whichever circuit caused them. `Home.razor` gives the view model its `InvokeAsync` (`UseDispatcher`). Until then (tests, prerendering) dispatched work runs inline.
  - A room doesn't wait for other players' pages: `OnRoomStateChanged` posts the update and returns.
- **Loops stop with the page.** `Dispose` cancels `_lifetime`. Each loop runs on a token from `NewLoopToken()` (replay, step play) or waits with `DelayAsync` (reactions, toasts, the quality notice, the away countdown). A closed tab no longer keeps timers running or changing state.
- `GameEngine.InvokeHandlerAsync` awaits handlers with `ConfigureAwait(false)`. That only affects its own error handling: each handler starts, and resumes, on the caller's context.
- `StateChanged` subscribers still re-render with `InvokeAsync(StateHasChanged)`, so a notification from any thread is safe.
- Best-effort JS interop goes through `SafeJs` or `IBrowserStorage` (see *Persistence*).

## Extension points

| Goal | Primary touch points |
|------|---------------------|
| New game | `IGameRules`, `GameType`, a `GameCatalog` entry, `Components/Help/{GameType}Help.razor`, 3D board style |
| New AI difficulty | `Difficulty` enum, new `IAiStrategy`, `AiPlayer` registration |
| New UI feature | `HomeViewModel` + relevant component |
| New persistence | `IStatsService` or new keys in ViewModel |
| Custom board/piece rendering | `wwwroot/js/board3d/` (3D) and `GameCell.razor` (DOM fallback) |

See [Adding a game](adding-a-game.md) for the full extension workflow.


## Unified 440-Game Catalog & Retro Tech OS Shell (2027-01-01)

The application now presents **440 games** inside a single unified **Wing-First** lobby (`GameLobby.razor`) and **80s/90s Retro Tech OS** chrome:

- **Board, card, and dice games (`176`):** `GameCatalog.All`, rendered by Babylon.js 9 (`GameBoard.razor`) with an accessible DOM grid fallback.
- **Standalone arcade & tabletop shelves (`264`):** `HandheldCatalog.Every` aggregates twenty-seven standalone HTML/Canvas/SVG/WebGL game hubs (`wwwroot/handhelds/`, `wwwroot/tabletops/`, `wwwroot/vectrex/`, `wwwroot/electromech/`, `wwwroot/logic/`, `wwwroot/parlour/`, `wwwroot/paper/`, `wwwroot/synth/`, `wwwroot/classics/`, `wwwroot/sports/`, `wwwroot/puzzles/`, `wwwroot/micro/`, `wwwroot/reflex/`, `wwwroot/cipher/`, `wwwroot/science/`, `wwwroot/carnival/`, `wwwroot/nav/`, `wwwroot/terminal/`, `wwwroot/studio/`, `wwwroot/atlas/`, `wwwroot/theory/`, `wwwroot/clocks/`, `wwwroot/craft/`, `wwwroot/scripts/`, `wwwroot/sky/`, `wwwroot/micro8/`, `wwwroot/textadv/`):
  - **LCD Handhelds (`43`):** `HandheldCatalog.All`
  - **VFD Tabletops (`21`):** `HandheldCatalog.Tabletops`
  - **Vectrex CRT Vector (`28`):** `HandheldCatalog.Vectrex`
  - **Electromechanical & Coin-Op 3D (`10`):** `HandheldCatalog.Electromech` (all 10 upgraded to lazy-loaded Babylon.js WebGL with 2D canvas fallback)
  - **Word & Logic Solitaires (`5`):** `HandheldCatalog.Logic`
  - **Parlour Dexterity & Pub (`5`):** `HandheldCatalog.Parlour`
  - **Pen-and-Paper & Roll-and-Write (`5`):** `HandheldCatalog.Paper`
  - **Retro Pocket Tech & Rhythm (`5`):** `HandheldCatalog.Synth`
  - **World Classics & Abstracts (`5`):** `HandheldCatalog.Classics`
  - **Pub & Boardwalk Mini-Sports (`5`):** `HandheldCatalog.Sports`
  - **Brainteasers & Spatial Puzzles (`5`):** `HandheldCatalog.Puzzles`
  - **8-Bit Micro Classics (`5`):** `HandheldCatalog.Micro`
  - **Vintage Clocks & Precision Timers (`5`):** `HandheldCatalog.Clocks` (includes rotatable full-3D Babylon.js brass sundial in `sundial3d.js`)
  - **Geometric Craft & Tangram Desk (`5`):** `HandheldCatalog.Craft`
  - **Ancient Writing & Codes Desk (`14`):** `HandheldCatalog.Scripts` (includes rotatable full-3D Babylon.js clay cuneiform tablet in `tablet3d.js` + printable `/scripts/reference.html`)
  - **Astronomy & Sky Observatory (`17`):** `HandheldCatalog.Sky` (includes rotatable full-3D Babylon.js brass solar system orrery in `orrery3d.js` with ringed Saturn, Galilean moons & brass hand-crank)
  - **8-Bit Computer History Museum (`30` playable — complete 5-per-machine roster):** `HandheldCatalog.Micro8` (interactive rotatable 3D PBR hardware models in `micro3d.js` + verified specs & histories for BBC Micro, Oric Atmos, ZX Spectrum, Atari 800XL, C64, and Amstrad CPC 464)
  - **Interactive Fiction & Text Adventures (`6`):** `HandheldCatalog.TextAdv` (reusable verb-noun `parser.js` engine, auto-map, quick-chips, CRT tone switcher, era histories & original platform lists)
  - Fifteen standalone games support local 2-player Duel/Match mode (`HandheldCatalog.DuelIds`).
- **Cabinet wrapper (`ArcadeCabinet.razor`):** Opens standalone arcade games inside the main Blazor shell via a sandboxed iframe (`?embed=1` hides duplicate inner back links while keeping audio controls). Supports `Alt+B`/`[`/`]`/`R` shortcuts, shelf index display (`X / N`), zero-copy random switching, focus-on-open, CRT scanline shimmer placeholder, and shareable `/?arcade=<id>` links (`HomeViewModel.OpenArcadeById`).
- **Command Palette (`CommandPalette.razor` + `js/commandPalette.js`):** Global `Ctrl+K` / `Cmd+K` / `/` launcher using multi-token ranking and `@3d`, `@duel`, `@labs`, `@shelf` prefix filtering across all 440 games and app commands (`New Game`, `Undo Move`, `Open Game Settings`, `Print and Play`, `Daily Puzzle`, `World Map`, `Timeline`, `CvC TV`, `Theme`, `Mute`, arcade shelf jumps, and `GraphicsQuality` switches).
- **Slide-over Settings drawer (`MainLayout.razor`):** Keeps the top bar slim while consolidating Mode, Players, Rules, Clock, Side, Opponent/Personalities, Board Size, `3D graphics` quality selector (with live `Active:` badge and `Reset` to Automatic), 3D/Perspective options, Accent colour, and mobile `Theme`/`Mute` quick buttons. Supports `Escape`-to-close.

## Photorealistic 3D PBR & Capability Fallback Pipeline

`wwwroot/js/board3d/` now implements three rendering quality tiers managed by `GraphicsSettings.Quality` (`GraphicsQuality.Auto` default):

1. **`capabilities.js` (`detectCapabilities`, `resolveQualityTier`, `formatCapabilitySummary`):** Detects WebGL2, software renderers (SwiftShader, llvmpipe, Basic Render Driver), max texture size, anisotropy, memory, CPU cores, and data-saver mode. Exposes diagnostics via `window.bgBoard3dCaps`.
2. **`environment.js` (`createStudioEnvironment`, `STUDIO_PRESETS`):** Zero-download procedural `RawCubeTexture` studio environment (warm key softbox, cool sky fill, rim strip, walnut bounce) with float RGBA when supported and smooth tone-compressed RGBA8 fallback, plus analytic spherical harmonics irradiance.
3. **`materials.js` (`MaterialLibrary`):** In `photo` mode builds `PBRMaterial` instances with procedural tangent-space normal maps, pore-depth roughness maps, clearcoat, velvet felt sheen, metallic reflections, glass IOR 1.52, veined marble, speckled slate, and clam-shell stones; flips cleanly back to `StandardMaterial` in `standard`/`simple` mode with full GPU texture disposal.
4. **`quality.js` & `autoQuality.js`:** Applies ACES Filmic tone mapping, subtle warm vignette (disabled for `HighContrast` palette), FXAA + sharpen `DefaultRenderingPipeline` on WebGL2, `PBRMaterial`-aware mirror reflections, brighter shadow-free `simple` lighting, and runtime FPS step-down (`highQuality` → `quality:standard` → `effects` → `shadows` → `quality:simple` → render scaling).

## HTTP Pipeline, Security Headers & Deep Links

`Program.cs` configures:

- **Brotli & Gzip response compression** (including JS, CSS, SVG, JSON, WASM, HTML, and webmanifest).
- **Security headers middleware:** `X-Content-Type-Options: nosniff`, `X-Frame-Options: SAMEORIGIN`, `Referrer-Policy: strict-origin-when-cross-origin`, and `Permissions-Policy: camera=(), geolocation=(), payment=(), usb=(), microphone=(self)`.
- **Operational endpoints:**
  - `GET /ping` — plain-text `ok` (`Cache-Control: no-store`) used by `sw.js` during cold starts.
  - `GET /health` — JSON status (`status`, `uptimeSeconds`, `boardGames`, `arcadeGames`, `totalGames`, `waitingRooms`) with `Cache-Control: no-store`.
  - `GET /api/arcade-guides` — lightweight guide index summary (`Cache-Control: public, max-age=3600`).
  - `GET /api/arcade-guides/{id}` — full guide JSON with SHA-256 `ETag` and `304 Not Modified` support.
  - `GET /sitemap.xml` — dynamically lists `/`, all 27 shelves (with `<lastmod>` and `<priority>`), and every `/print/{game}`.
  - `wwwroot/robots.txt` — allows public pages and disallows `/ping` and `/health`.
- **Rate Limits & Abuse Guards (`B-507`):**
  - Online rooms cap at **500** concurrent open rooms (**3** hosted per player ID); wrong room codes trigger a **30 s** cooldown after **5** misses.
  - Room reactions are rate-limited to **1 per 0.7 s** per connection; saved room snapshots expire after **7 days** idle (max **256 KB** per file).
  - Shared-game uploads/imports enforce **512 KB** max file size and **256 KB** decompressed Brotli limit.
- **Deep-link query parameters on `/` (`Home.razor`):** `/?room=CODE`, `/?game=...`, `/?arcade=<id>`, `/?cmd=daily`, `/?challenge=...`, and `/?dealChallenge=...`.


## Electronic Game Manuals, Histories & Interactive Tutorials

- **`ArcadeGuideCatalog.cs`** is the single source of truth for **all 264 standalone games** across all 27 shelves: original inspiration name, verified introduction year, era/format, maker/origin, historical notes, objective, controls, tips, and a 4-step interactive tutorial.
- **`GET /api/arcade-guides/{id}`** serves guide JSON (cached 1 h) directly to the standalone arcade pages via `wwwroot/handhelds/guide.js` + `guide.css`.
- **`ArcadeGuideDialog.razor`** opens from the `📖 Guide` button (`Alt+G`) inside `ArcadeCabinet.razor`, giving identical tabbed Manual / History / Tutorial access inside the Blazor shell.
- **`wwwroot/electromech/stage3d.js`** and upgraded **`chimes.js`** provide recessed 3D-depth shading, wood planks, woven baize, domed brass/chrome/wood spheres with shadows, glowing pop bumpers, hit-spark bursts, cabinet shake, and polyphony-guarded metallic chime-bar + solenoid + reel-clack audio.
