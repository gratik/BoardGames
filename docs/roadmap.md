# Roadmap

Priority order, highest first. Tick items off as they land. Bugs and niggles found in passing go in as unticked items straight away (bugs under *Correctness*, niggles under *Polish*), with when and how they were found, so they are not lost.

## 1. Correctness

- [x] **Shogi's promotions and pieces in hand never showed in 3D** — found while adding Bao, whose seeds didn't show either: the scene state sends the cells' counts to the 3D view only for games on a list, and Shogi (promoted pieces, the number held in hand) and Bao weren't on it. Shogi's browser check had only played a quiet opening move, so it missed this. The list is now one `SendsCounts` helper, with a test that Bao, Mancala and Shogi send their counts.
- [ ] **A first selection once drew no markers and ignored the move (not reproduced)** — found while checking Lines of Action in the browser, on the first page load after restarting the server: clicking a piece selected it (the status said so, and the accessible grid listed its 3 moves), but the 3D board drew no ring or dots and clicks on the destinations did nothing. Picking another piece fixed it, and New Game or switching games and back didn't bring it back. If it turns up again, check whether the renderer's first `apply` after load skips `updateMarkers`, or whether a fly-in tween was still holding the board.
- [x] **`CameraOverlayManagerTests.ShowVictory_SetsAndClearsState` failed now and then** — found in the full test run while adding Lines of Action (it passed on every rerun). It waited a fixed 250 ms for a 50 ms timer, which ran late while the computer-player tests kept the thread pool busy. The overlay tests now wait for the state to clear, for up to 5 s.
- [x] **Chess rules** — the rules were right; the 4 failing tests used impossible positions and were rewritten. Fixed a real AI bug: Minimax couldn't tell checkmate from stalemate, so a winning computer could stalemate you.
- [x] **Chess: castling and en passant** — "has moved" and "just double-stepped" are kept in `Board.GetCount`, so no history is needed in the rules.
- [x] **Code Breaker computer player** — code setting is now a real move; the computer can crack your code (Knuth's method on Hard) or set one. Pick a side with *Play as* in PvC.
- [x] **Battleship as two grids** — a separate ocean per player, fleet placement (click, rotate, or random), and a probability-hunting computer opponent.
- [x] **Play as X or O against the computer** — e.g. Chess as Black; the computer only moves on its own turn, and undo, stats and fog of war follow your side.
- [x] **Help opens on the wrong game** — the Help dialog opened on the game that was showing when the page loaded (usually Tic-Tac-Toe), not the one being played: `HelpDialog` set `SelectedGame` in `OnParametersSet`, which runs only once because the dialog has no parameters. It now picks `ViewModel.SelectedGame` each time Help opens (`FollowOpening`). *Found 2026-12-12 while checking the Reversi rename; fixed the same day.*
- [x] **Go screen-reader labels match Move History** — the board read "j10" for the point Move History calls "K10", because the labels used chess letters (with an I column). Go labels now use `GoRules.PointName` ("K10, Black stone"). *Found and fixed 2026-12-12 with the bigger Go boards.*
- [x] **Smoke test broke after the game-menu fix** — found while checking Xiangqi and Janggi: the 3D smoke test still clicked the start-screen card after picking each game, but the menu now leaves the start screen itself, so the card vanished mid-click and the test timed out. Removed the stale step; all games pass again.

## 2. Polish

- [x] **The accent colour reset to indigo on every page load** — found while moving storage behind `IBrowserStorage`: the picker showed the saved colour (`ttt_accent`), but nothing applied it until you picked again, because `MainLayout` only read it. `localStorage.js` now applies it on load, like the theme, before Blazor renders. *Found and fixed 2026-12-14.*
- [x] **Connect Four calls its first side Red, but its discs are drawn in the first player's colour, blue by default** — found while adding Patolli, whose stones came out the opposite colour to its side names for the same reason (`ownerHex` uses the player colours from the settings). Patolli was renamed to match (Blue throws first); Connect Four's labels (`CellDescription.SideWord`) still say Red and Yellow. Fixed by dropping the colour names: the labels now say X and O, like the side picker and every other game drawn in the player colours.
- [x] **The header's game controls ran off the side of a narrow window** — found while checking Patolli in the browser pane (674 px wide): the header itself wraps, but its game-controls row didn't, so a variant picker plus long side names ("Blue (throws first)") pushed it to 809 px and the page scrolled sideways. The row and the logo group now wrap too.
- [x] **Gomoku's stones read "marked Black" to screen readers, and its help said "X or O" and "square"** — found while adding the capture rule. Gomoku places Tic-Tac-Toe's marks, so the labels used Tic-Tac-Toe's wording; they now read "b1, Black stone", and the help talks about Black and White stones on points.
- [x] **Per-game sound effects** — synthesised in `sound.js` (no audio files) and triggered by the 3D board as pieces land, so the computer's moves have sound too.
- [x] **Self-host Babylon.js** — served from `wwwroot/lib` (same integrity hashes), with the pinned CDN copy as a fallback.
- [x] **Graphics settings** — Backgrounds / Shadows / Particles & effects / Animations (and later High quality), under *Appearance*; saved per browser.
- [x] **Replay viewer** — step, play back or click any move in Move History; new moves return to live play. Move History now shows who really moved (extra turns, setup phases).
- [x] **Online two-player** — *Online* mode: create a room, share the 5-letter code, play from two browsers (rematch with New Game).
- [x] **Game menu ignored the current game** — on the start screen, picking the game that was already selected from the header's game menu did nothing, so you stayed on the start screen. The menu now goes through `PlayFromLobbyAsync` like the start-screen cards: the current game carries on, any other starts fresh. *Found and fixed 2026-12-12 while checking Tablut.*
- [x] **Backgammon's dice read as "hit"** — found while checking Nard: screen readers heard the dice, the next-roller marker (and Nard's head allowance) as "Row 5, column 5, hit". Backgammon's cells now read as points, bars, trays and "Dice, X to use 1 and 3".
- [x] **Pachisi's and Ludo's throws read as "hit"** — found while adding Pachisi's Western dice: screen readers heard the cowries and Ludo's die as "…, hit". They now read as "Charkoni, X threw 10 (1 shell up)", "Dice, O to use 3 and 5" and "Centre, X rolled 6", and the next-thrower cells say whose turn it is.
- [x] **Bookkeeping markers read as "hit"** — found while adding Pachisi's Western dice: the extra-turn markers in Mancala and Dots and Boxes, Nine Men's Morris's removal marker and Code Breaker's lock and submitted-row markers read as e.g. "Row 4, column 3, X hit", and Morris's counters as "seeds". They now say what they mean ("X goes again", "O must remove one of the other side's men", "X has placed 5 of 9 men", "Row 3, guess scored"), and Mancala's pits and stores read by name ("X's pit 3, 4 seeds").
- [x] **Online seat tests could fail when the suite was busy** — found while adding the Royal Game of Ur: `DroppedSeat_IsFreedAfterTheGracePeriod` failed once in a full `dotnet test` run and passed alone every time. It slept a fixed 300 ms for a 50 ms grace-period timer, which can run late under load; it and `ConnectionBlip_ResumesTheSeat_UnlessItWasGivenUp` now poll for the seat to be freed (up to 5 s).
- [x] **Game of Goose listed seats nobody had** — found while checking the Game of Goose in the browser: in a 2-player game the screen-reader grid read "player 3: free to roll" up to player 6. Each player's status cell is now owned by them for the whole game, and empty ones read "Not in play".
- [ ] **Aadu Puli Aattam's computers rarely finish a game** — found in a scratch computer-vs-computer tally while adding it (6 games per pairing): Medium against Medium drew all 6 under both win rules, Hard goats drew all 6 against Medium tigers, and Medium goats beat Hard tigers once in 6. The goats keep every goat safe but never close the trap, and the tigers can't break through. The evaluation (shared with Bagh Chal) could reward the goats for squeezing the tigers' roam, as Fox and Geese' does.
- [x] **Fanorona's flag icon read "MG"** — found while checking Fanorona in the browser: Windows doesn't draw flag emoji, so the 🇲🇬 icon showed as the letters MG. It's now a tree (🌳), for the baobabs. Flags are best avoided as game icons.
- [ ] **Fanorona's Medium computers draw each other** — found in a scratch computer-vs-computer tally while adding it: Medium against Medium went to the 50-move draw in both games, shuffling a few pieces each in the endgame, while Hard beat Medium both times. The evaluation counts only pieces and diagonal points, so the computer has no plan for cornering the last few enemy pieces.

## 3. Quality and maintainability (in order)

- [x] **Page title per game** — the tab now reads e.g. "Chess · Board Games" (`GameCatalog`).
- [x] **Proper move notation** — Move History now reads like the game: chess algebraic (Nf3, exd6 e.p., O-O, Qxf7#), Go points (D5, Pass), Backgammon (13/8, bar/22*, 6/off), Battleship shots (Fired at B7 — hit), Mancala pits, Connect Four columns, Dots and Boxes lines, and a1-style squares elsewhere (`IMoveNotation`, `MoveNotation`). Also fixed a chess bug found while testing: checks by pawns weren't detected.
- [x] **Chess rules gaps** — pick the promotion piece (queen, rook, bishop or knight) from buttons under the board; draws by stalemate, threefold repetition, the 50-move rule and insufficient material, with the reason shown in the status bar (`IPositionHistoryRules`, `IGameEngine.ResultReason`).
- [x] **Line endings** — `.gitattributes` now has `* text=auto` (LF in the repository, native endings on checkout) and marks images as binary; the vendored libraries stay `-text` so their SRI hashes keep matching. The repository was already LF throughout, so nothing needed renormalising.
- [x] **Game registry** — `GameCatalog.All` holds one `GameDescriptor` per game (name, rules class, board size, layers, win length, side names). The header, help sidebar, board set-up, "play as" labels and DI registration all read it, and each game's rules page is its own `Components/Help/{GameType}Help.razor`. Adding a game no longer touches the view model, `MainLayout`, `HelpDialog` or `Program.cs`.
- [x] **Rules-provided actions** — rules implement `IGameActions` to offer buttons (Go's Pass, Backgammon's Roll dice, Battleship's Random fleet); the view model shows whatever the rules offer (`Actions`, `PerformActionAsync`) and an action can also be triggered by clicking a board cell (Backgammon's dice). Dice and fleets are randomised by the rules, so the recorded move replays and syncs online exactly.

From a code review, 2026-12-14:

- [x] **Move to .NET 11** — all three projects target `net11.0`, and `global.json` pins SDK 11.0.101 (rolling forward to later feature bands). The test packages are on their latest versions too (bUnit 2.15, Playwright 1.66, Test SDK 18, xunit runner 4, coverlet 10). *Done 2026-12-14.*
- [ ] **Add CI** — there is no `.github/workflows` or `.editorconfig` yet (the SDK is now pinned, see above). Add CI jobs for the build, the tests and the Playwright smoke suite. Set `CI=true` there so the NuGet audit fails the build (see below).
- [x] **Resolve dependency vulnerability warnings** — `AngleSharp 1.4.0` (moderate) and `Microsoft.Extensions.Validation 10.0.0` (high) both came in only through bUnit 2.6.2 in the unit-test project. bUnit 2.15.2 and the move to .NET 11 clear both. `Directory.Build.props` now audits every package, transitive ones included, and when `CI=true` it turns the audit warnings (NU1901–NU1904) into errors. *Done 2026-12-14.*
- [x] **.NET 11 analyzer warnings about JS interop** — found while moving to .NET 11: the new Blazor analyzers flagged JS interop calls that weren't wrapped in try/catch (BL0016 in `GameBoard.razor`, `MainLayout.razor` and `HomeViewModel.cs`) and a test that verified `InvokeAsync<object>` where the call is void (BL0010). The app's calls now go through `IBrowserStorage` and `SafeJs` (see below). The test verifies the real void call. The test project turns off BL0016, which there only flags mock setups. *Done 2026-12-14.*
- [ ] **Two older compiler warnings** — CS0108 (`BaghChalRules.InHand` hides `TigersAndGoatsRules.InHand`: add `new`, or drop the copy if it's the same) and CS8631 in `SoundControlsTests.cs:19` (an `Assert.Equal` on `string?` items). Found while moving to .NET 11; they were there before it.
- [ ] **Fix cross-thread UI updates** — the replay loop runs through `Task.Run` and raises UI notifications from the thread pool (`ViewModels/HomeViewModel.Replay.cs:72`), and reactions change UI state through `TaskScheduler.Default` (`ViewModels/HomeViewModel.Online.cs:188`). Route these through the Blazor circuit's dispatcher (`InvokeAsync`) instead.
- [ ] **Replace the replay and step-loop fire-and-forget patterns** — `StartStepPlayLoop` is `async void` (`ViewModels/HomeViewModel.Announcements.cs:88`), so its exceptions go unobserved and it is hard to cancel. Keep and cancel the `CancellationTokenSource`s so a disposed or disconnected circuit can't keep timers running or change state.
- [x] **Split the remaining large orchestration file** — `HomeViewModel.cs` was still 1,111 lines despite the partial classes. The code moved unchanged into six more partials: `Moves` (selection, hover, promotion, actions, undo), `Computer` (computer moves and the CvC loop), `Hints` (hints and Tic-Tac-Toe highlights), `Players` (names, colours, seats), `Settings` (sound, help, perspective, graphics) and `Persistence` (save/load and results). What's left (~400 lines) is game flow: start-up, the lobby, `OnGameStateChanged`, new game and the game-option handlers. *Done 2026-12-14.*
- [x] **Centralise browser and storage behaviour** — persistence was spread across the view model, `MainLayout` and the two storage services, each with its own `try { } catch { }`. Now every `localStorage` / `sessionStorage` call goes through `IBrowserStorage` (`Infrastructure/BrowserStorage.cs`). It handles JSON, logs failures once, removes corrupt values, and reports when the browser couldn't be reached, so progress isn't cached from a prerendered empty read. Best-effort calls (sounds, confetti, audio controls, the renderer) use the `SafeJs` extensions. That also means a failed sound can no longer skip the CvC scheduling in `OnGameStateChanged`. The accent colour is set by `tttStorage.setAccent` instead of `eval`. Tests use `FakeBrowser`, an in-memory browser over the real `BrowserStorage`. *Done 2026-12-14.*

## 4. Visual polish (in order)

- [x] **Board takes centre stage** — the camera fits each board (wide boards like Backgammon, Mancala and Battleship are framed properly), a taller canvas that fills its area edge to edge with a soft vignette, and a compact statistics panel that shows only the current mode. Fixed along the way: the camera kept the previous game's distance after switching games (Babylon `setTarget` recomputed it), and a resize mid-flight left boards cropped.
- [x] **Restyle the UI around the scene** — a darker translucent header with a logo and a visual game picker, a richer status bar (turn glow, move count, captured pieces), a game-over results card (winner, reason, length; Rematch / Replay), and one consistent type scale and palette for light and dark themes. *Done: the header is a dark blurred bar in both themes with a logo and `GamePicker` (icons and taglines from `GameCatalog`); `GameStatus` has glowing player plates, a move count and captured pieces (`CaptureTally`, for games with `ShowsCaptures`); a results card replaces the old banner; `--font-display` and a `--fs-*` type scale; the camera cue only shows when it has something to say.*
- [x] **Moves feel better** — pieces lift and arc between squares, land with a small bounce and dust, captured pieces fly to a tray beside the board, the last move's squares stay highlighted, and legal moves show as soft glowing dots. *Done: `animateMove` lifts, carries, leans and sets pieces down with a squash and dust; capture games get trays (`BoardSceneState.Captured`, `CapturedPieces`); `BoardSceneState.LastMove` drives amber last-move tiles or rings; legal-move dots have halos.*
- [x] **Pieces and materials** — bevelled, textured Backgammon checkers; slate-and-shell Go stones; glass-bead Mancala seeds; lacquered board finishes with reflections and better shadows on higher graphics settings. *Done: marbled, grooved checkers; lens-shaped slate/shell stones for Go and Gomoku; fresnel glass seeds; a new **High quality (reflections)** graphics switch (`GraphicsSettings.HighQuality`) for mirror-lacquered boards and contact-hardening shadows.*
- [x] **Start screen and transitions** — a home screen of game cards (preview, one-line description) and a fade or camera fly-in when switching games. *Done: `GameLobby` start screen (shown when no game is in progress, and from the logo or "View all games"), with a Continue badge on an unfinished game; new boards fade in while the camera swoops down to its home view (`flyIn`).*

## 5. Next round (in order)

Loose ends from the visual polish:

- [x] **Game-specific status icon** — the turn icon is always ✖️/⭕; show each game's own piece (knight, stone, checker…). *Done: `GameCatalog.TurnIcon`; plain shapes are tinted in the player's colour.*
- [x] **Replays show trays and the last move** — capture trays and the last-move highlight follow the replay position instead of going blank. *Done: `GameBoard.ReplayMoveCount` → `BoardSceneState.Build(movesPlayed)`.*
- [x] **Results card clears the header** — it sits below the header however tall the header is (it wraps on narrow windows). *Done: the card now lives inside the game card, over the board.*
- [x] **Go stones in player colours (optional)** — a setting to use your player colours instead of slate and shell. *Done: **Traditional Go stones** switch (`GraphicsSettings.TraditionalStones`); the turn icon follows it.*
- [x] **Board previews on the start screen** — small snapshots of each game's 3D board on its card instead of an icon. *Done: rendered in the browser from `BoardSceneState.Preview` and cached in localStorage (`lobbyPreviews.js`).*

Gameplay and features:

- [x] **Interactive tutorials** — a short guided first game per game, step by step, as well as the rules page.
- [x] **Puzzles** — set positions with a goal ("mate in 1", "win in 2"); the Hard AI defends and the game checks the answer. Six to start with (Tic-Tac-Toe, Connect Four, Chess ×3, Gomoku); more can be added to `PuzzleCatalog`.
- [x] **Per-game stats and achievements** — your record per game (not only per mode), streaks, and badges.
- [x] **Online play: reconnect, spectators, reactions** — rejoin a room after a dropped connection, watch a room, and send quick emoji reactions.
- [x] **Ambient sound** — a quiet soundscape matched to each backdrop, with its own mute.

Accessibility:

- [x] **Keyboard and screen-reader play on the 3D board** — arrow-key cursor over the board and spoken moves ("Knight to f3, takes pawn").
- [x] **Colour-blind palettes and reduced motion** — safe player-colour presets, and the new animations respect "reduce motion".

Code health:

- [x] **Split the big files** — break up `boardRenderer.js` (trays, markers, camera, quality) and `HomeViewModel.cs` (lobby, replay, online).
- [x] **Remove dead files** — removed the unused `wwwroot/css/app.css` (its board-shake rules, which never loaded, moved into `wwwroot/app.css`), the leftover `wwwroot/index.html`, `wwwroot/sounds/` and template `NavMenu`, and a duplicate `sound.js` script tag.
- [x] **3D smoke test** — a browser test that loads every game and fails on console errors (`tests/BoardGames.SmokeTests`, Playwright with the installed Edge/Chrome; see [Testing](testing.md#3d-smoke-test)).
- [x] **Automatic graphics quality** — detect slow devices and turn effects down (`autoQuality.js`; see *Graphics settings* in [3D rendering](3d-rendering.md)).

## 6. Engine

- [x] **Take the Brain as printed** — the board, pointers and starting squares now follow the original board (`REFERENCE/TakeTheBrain`): 8×7 squares with a player down each side, turned a quarter turn so X starts at the bottom. The Brain moves only where its square's pointers allow, and a Ninny reaching an enemy Numskull start is promoted only once one of your Numskulls has been captured. The 3D board is redrawn as the printed card. Games saved on the old layout stop replaying at the first move that no longer fits.

- [x] **More than two players** — `Player` gains `P3`–`P6`, `BoardConfiguration.Players` sets how many play, and the engine passes the turn round the table (`PlayerTurns`). Chinese Checkers is now for 2, 3, 4 or 6 players. A game for more than two (Ludo, say) only needs `PlayerCounts` in its catalog entry and rules that read `board.Players`. Online play stays two-player.

## 7. New games (suggested order)

| # | Game | Why this order |
|---|------|----------------|
| 1 | ~~**Mancala (Kalah)**~~ ✅ done | Plays unlike anything we have, tiny rule set, great in 3D. |
| 2 | ~~**Nine Men's Morris**~~ ✅ done | Small and quick; placement-then-movement phases reuse both engine paths. |
| 3 | ~~**Hex**~~ ✅ done | Placement only, no draws, minimax works as-is; first hexagonal board layout. |
| 4 | ~~**Dots and Boxes**~~ ✅ done | Very simple rules; fits the chalkboard/neon look. |
| 5 | ~~**Hnefatafl**~~ ✅ done | Asymmetric movement game; reuses the movement-game plumbing. |
| 6 | ~~**Go (9×9)**~~ ✅ done | Reuses Gomoku's board and stones; captures and scoring are the real work. |
| 7 | ~~**Chinese Checkers**~~ ✅ done (2, 3, 4 or 6 players) | Chained hops on the star board. |
| 8 | ~~**Backgammon**~~ ✅ done | Dice and racing; biggest rules lift, so it comes last. |
| 9 | ~~**Snakes and Ladders**~~ ✅ done | Simplest of the race games, so it goes first and builds what the others share: a die for 2–6 players (from Backgammon), a track of squares that pieces follow, and pieces that move square by square. Rolling and moving are automatic (no choices), so the computer only rolls. Climb ladders, slide down snakes, land exactly on 100 to win. A 10×10 board that snakes back and forth, painted snakes and ladders in 3D, pieces that climb and slide along them. |
| 10 | ~~**Ludo**~~ ✅ done | Reuses the track and die and adds real choices: which piece to move, leaving the yard on a 6, capturing by landing on a piece, safe squares, a home column. 2–4 players on the cross-shaped board. Needs an AI that weighs moves (advance, capture, run to safety). |
| 11 | ~~**Pachisi**~~ ✅ done | The traditional Indian game Ludo comes from, on the same cross-shaped track, so it reuses most of Ludo. Adds cowrie-shell throws (count the shells that land mouth up) instead of a die, castle squares where pieces are safe, and the 2-against-2 partnership game for 4 players. |
| 12 | ~~**Colour-card race for young children**~~ ✅ done as **Rainbow Trail** | No choices at all: draw a card and move to the next square of that colour (double cards move two). Adds a shuffled card deck the next game reuses. An original theme, name and artwork, not the commercial game's (its name and look are trademarked). |
| 13 | ~~**Card-driven race with bumping**~~ ✅ done as **Knockabout** | Ludo's movement with cards instead of a die: each card has its own rule (move backwards, split a move between two pieces, swap places with an opponent, send one back to start). Reuses Ludo's track and the deck from game 12. An original name, card names and artwork, not the commercial game's. |
| 14 | ~~**More checkers rules**~~ ✅ done | Checkers is already here as *Draughts* (English draughts, which is American checkers). Add a rules choice: International draughts (10×10, men capture backwards, flying kings), Russian and Brazilian draughts, and Pool checkers. Mostly rule options on the existing game, so it goes last. Show the game as "Draughts / Checkers" so it can be found by either name. |

## 8. Sound and music (in order)

- [x] **Better sound effects for each game** — replace the shared synthesised set with sounds that fit each game: a wooden knock for Chess, a clack of discs dropping for Connect Four, a stone click for Go, dice rattle for Backgammon, splash and explosion for Battleship, and so on. Cover moves, captures, promotions, illegal moves, check, and separate win, loss and draw stings (a win when *you* win, a loss when the computer beats you). Synthesised in `sound.js` where that sounds good; otherwise short free-licensed samples (see the licence rule below).
- [x] **Background music for each game** — a looping track (or small playlist) that suits each game's backdrop: calm classical for Chess, 70s funk for Take the Brain, sea shanty for Battleship… Free and open licences only: CC0, public domain, or CC-BY with credit (e.g. OpenGameArt, FreePD, Incompetech). Record each track's title, author, source URL and licence in `wwwroot/audio/CREDITS.md` and on an in-app credits page. Streamed lazily, small files (OGG/MP3), fading in and out on game change; it ducks under the win and loss stings and mixes with the ambient soundscape.
- [x] **On-screen sound and music controls** — separate controls for effects, music and ambience: on/off and volume for each, and skip track for music. Always visible beside the board (not only in a menu), saved per browser, keyboard and screen-reader friendly, and still respecting the browser's autoplay rules (music starts after the first click).


## 9. More traditional games (suggested order)

From the list of ancient, race, mancala, hunting and abstract games. Already here: Chess, Draughts / Checkers, Go, Nine Men's Morris, Hnefatafl, Backgammon, Mancala (Kalah), Pachisi, Ludo, Snakes and Ladders, Othello and Gomoku. The rest is ordered so cheap rule options on existing games come first, then new games that reuse a board or engine piece we already have, then the big ones.

| # | Game | Why this order |
|---|------|----------------|
| 1 | ~~**Rename Othello to Reversi**~~ ✅ done | "Othello" is a registered trademark; Reversi is the traditional name for the same game. Shown as Reversi; the help mentions the Othello edition, and the internal id stays `Othello` so saved progress survives. |
| 2 | ~~**Go 13×13 and 19×19**~~ ✅ done | A board-size choice on the existing Go (like Draughts' variants), 7.5 komi on the bigger boards. The computer shortlists moves near the stones and the star points, and its playouts no longer allocate, so a 19×19 move on Hard takes about a second. |
| 3 | ~~**Tablut**~~ ✅ done | A rules choice on Hnefatafl: the 9×9 Sámi game Linnaeus recorded, as commonly played today. 16 attackers against 8 defenders and the king, who escapes to any edge square; four sides on or beside the throne, two attackers anywhere else. |
| 4 | ~~**Nard (Long Nardy)**~~ ✅ done | A rules choice on Backgammon: both players run the same direction, no hitting, a single checker blocks a point, start from one stack. Reuses the board, dice and bearing off. |
| 5 | ~~**Mancala rules: Oware, Congkak / Sungka**~~ ✅ done | Rules choices on Mancala. Oware: 4 seeds, no stores in play, capture 2s and 3s on the opponent's side, skip the origin pit, don't starve the opponent. Congkak / Sungka: 7 pits, relay sowing (pick up and keep going), simultaneous-start rule dropped. |
| 6 | ~~**Western dice rules for Pachisi**~~ ✅ done | A rules choice on Pachisi: two dice instead of cowries, enter on a 5, blockades, bonus moves for captures and getting home (the Western version is sold under trademarked names, so give it a plain name). |
| 7 | ~~**Royal Game of Ur**~~ ✅ done | First new race game: 2 players, 7 pieces each, four tetrahedral dice (0–4), rosettes give another throw and are safe. Reuses the track and Ludo's move-choice AI. Rules are a modern reconstruction (Irving Finkel's); say so in the help. |
| 8 | ~~**Senet**~~ ✅ done | Race game on a 3×10 board that snakes, throwing sticks, swapping places with a lone enemy, guarded pairs, the House of Water. Reconstructed rules (Kendall / Bell); say so in the help. |
| 9 | ~~**Game of Goose**~~ ✅ done | No choices, like Snakes and Ladders: 63-square spiral, geese double your throw, the bridge, inn, well, maze, prison and death squares. Reuses the automatic track game, 2–6 players. |
| 10 | ~~**Fox and Geese**~~ ✅ done | First hunting game: one fox against 13 (or 17) geese on the cross-shaped board. Asymmetric sides, like Hnefatafl; the fox jumps to capture, the geese try to trap it. |
| 11 | ~~**Bagh Chal**~~ ✅ done | 4 tigers and 20 goats on the 5×5 grid with diagonals. Goats are placed, then moved (Nine Men's Morris' two phases); tigers jump to capture. Builds the alquerque grid the next games share. |
| 12 | ~~**Aadu Puli Aattam**~~ ✅ done | 3 tigers and 15 goats on the triangular board. Same engine as Bagh Chal; new board shape only. |
| 13 | ~~**Hare and Hounds**~~ ✅ done | Tiny 11-point board, 3 hounds against 1 hare; hounds can't move backwards, the hare wins by getting past them or stalling. Small enough for a perfect computer player. |
| 14 | ~~**Alquerque**~~ ✅ done | 12 pieces each on the alquerque grid; the ancestor of draughts (compulsory jumps, chained captures). Reuses the Bagh Chal board and Draughts' capture chains. |
| 15 | ~~**Konane**~~ ✅ done | Jump-only on a filled 8×8 (or 10×10) grid: remove two stones to start, then you must jump, last to move wins. Reuses the Go/Gomoku stones. |
| 16 | ~~**Fanorona**~~ ✅ done | 9×5 alquerque grid, capture by approach or withdrawal, chains that can't revisit a point or repeat direction. Hardest rules of the grid games, so it comes after them. |
| 17 | ~~**Lines of Action**~~ ✅ done | 8×8, move as many squares as there are pieces on that line, jump your own but not the enemy's, connect all your pieces to win. Reuses the chess board; needs a connectivity check and its own evaluation. |
| 18 | ~~**Gomoku with captures**~~ ✅ done | A rules choice on Gomoku: capture a pair by flanking it, win with five in a row or five captures (traditional Ninuki-renju; the commercial version's name is trademarked). |
| 19 | ~~**Xiangqi (Chinese chess)**~~ ✅ done | 9×10 board played on the points, river and palaces, cannons that jump to capture, flying general rule, perpetual-check rules simplified. Pieces with Chinese characters on discs. Reuses Chess's move generation and search. |
| 20 | ~~**Janggi (Korean chess)**~~ ✅ done | Reuses Xiangqi's board and most pieces: no river, different elephant and cannon moves, passing allowed, the starting knight/elephant swap, scoring when it ends in a block. |
| 21 | ~~**Shogi (Japanese chess)**~~ ✅ done | 9×9, captured pieces drop back in as yours, promotion zone, pentagonal pieces with characters. Drops make it the biggest chess-family lift, so it goes last of the three. |
| 22 | ~~**Bao**~~ ✅ done | East African mancala on 4 rows of 8, two phases (seeds in hand, then from the board), the nyumba, capturing and sowing direction choices. The most complex mancala rules, so it comes well after the simple ones. |
| 23 | ~~**Patolli**~~ ✅ done | Aztec race on a cross-shaped track with five beans as dice. Played as a race only, without the gambling stakes; reconstructed rules. Last because rules sources disagree. |

**Not planned:** **Mehen** and **Liubo** — their rules are lost; only boards and pieces survive, so any game would be invented rather than traditional.
