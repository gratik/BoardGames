# Roadmap

Priority order, highest first. Tick items off as they land.

## 1. Correctness

- [x] **Chess rules** — the rules were right; the 4 failing tests used impossible positions and were rewritten. Fixed a real AI bug: Minimax couldn't tell checkmate from stalemate, so a winning computer could stalemate you.
- [x] **Chess: castling and en passant** — "has moved" and "just double-stepped" are kept in `Board.GetCount`, so no history is needed in the rules.
- [x] **Code Breaker computer player** — code setting is now a real move; the computer can crack your code (Knuth's method on Hard) or set one. Pick a side with *Play as* in PvC.
- [x] **Battleship as two grids** — a separate ocean per player, fleet placement (click, rotate, or random), and a probability-hunting computer opponent.
- [x] **Play as X or O against the computer** — e.g. Chess as Black; the computer only moves on its own turn, and undo, stats and fog of war follow your side.

## 2. Polish

- [x] **Per-game sound effects** — synthesised in `sound.js` (no audio files) and triggered by the 3D board as pieces land, so the computer's moves have sound too.
- [x] **Self-host Babylon.js** — served from `wwwroot/lib` (same integrity hashes), with the pinned CDN copy as a fallback.
- [x] **Graphics settings** — Backgrounds / Shadows / Particles & effects / Animations, under *Appearance*; saved per browser.
- [x] **Replay viewer** — step, play back or click any move in Move History; new moves return to live play. Move History now shows who really moved (extra turns, setup phases).
- [x] **Online two-player** — *Online* mode: create a room, share the 5-letter code, play from two browsers (rematch with New Game).

## 3. Quality and maintainability (in order)

- [x] **Page title per game** — the tab now reads e.g. "Chess · Board Games" (`GameCatalog`).
- [x] **Proper move notation** — Move History now reads like the game: chess algebraic (Nf3, exd6 e.p., O-O, Qxf7#), Go points (D5, Pass), Backgammon (13/8, bar/22*, 6/off), Battleship shots (Fired at B7 — hit), Mancala pits, Connect Four columns, Dots and Boxes lines, and a1-style squares elsewhere (`IMoveNotation`, `MoveNotation`). Also fixed a chess bug found while testing: checks by pawns weren't detected.
- [x] **Chess rules gaps** — pick the promotion piece (queen, rook, bishop or knight) from buttons under the board; draws by stalemate, threefold repetition, the 50-move rule and insufficient material, with the reason shown in the status bar (`IPositionHistoryRules`, `IGameEngine.ResultReason`).
- [x] **Line endings** — `.gitattributes` now has `* text=auto` (LF in the repository, native endings on checkout) and marks images as binary; the vendored libraries stay `-text` so their SRI hashes keep matching. The repository was already LF throughout, so nothing needed renormalising.
- [x] **Game registry** — `GameCatalog.All` holds one `GameDescriptor` per game (name, rules class, board size, layers, win length, side names). The header, help sidebar, board set-up, "play as" labels and DI registration all read it, and each game's rules page is its own `Components/Help/{GameType}Help.razor`. Adding a game no longer touches the view model, `MainLayout`, `HelpDialog` or `Program.cs`.
- [x] **Rules-provided actions** — rules implement `IGameActions` to offer buttons (Go's Pass, Backgammon's Roll dice, Battleship's Random fleet); the view model shows whatever the rules offer (`Actions`, `PerformActionAsync`) and an action can also be triggered by clicking a board cell (Backgammon's dice). Dice and fleets are randomised by the rules, so the recorded move replays and syncs online exactly.

## 4. Engine

- [ ] **More than two players** — `Player` is X/O throughout (turns, stats, AI, hidden info). Supporting 3–6 sides would unlock Chinese Checkers for up to six, and games like Ludo.

## 5. New games (suggested order)

| # | Game | Why this order |
|---|------|----------------|
| 1 | ~~**Mancala (Kalah)**~~ ✅ done | Plays unlike anything we have, tiny rule set, great in 3D. |
| 2 | ~~**Nine Men's Morris**~~ ✅ done | Small and quick; placement-then-movement phases reuse both engine paths. |
| 3 | ~~**Hex**~~ ✅ done | Placement only, no draws, minimax works as-is; first hexagonal board layout. |
| 4 | ~~**Dots and Boxes**~~ ✅ done | Very simple rules; fits the chalkboard/neon look. |
| 5 | ~~**Hnefatafl**~~ ✅ done | Asymmetric movement game; reuses the movement-game plumbing. |
| 6 | ~~**Go (9×9)**~~ ✅ done | Reuses Gomoku's board and stones; captures and scoring are the real work. |
| 7 | ~~**Chinese Checkers**~~ ✅ done (two players) | Chained hops on the star board. The 3–6 player game needs the engine to support more than two sides; see below. |
| 8 | ~~**Backgammon**~~ ✅ done | Dice and racing; biggest rules lift, so it comes last. |
