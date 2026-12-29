# Backlog handoff · 24 December 2026

Work in the current working tree. Earlier platform improvements are mixed with this pass, including untracked files. Preserve them. Follow [roadmap](roadmap.md) in descending score and move finished items into [completed](completed.md). The quiz and deferred expansions are separate from this bug pass.

## 2026-12-29 backlog status update

- GitHub issue **#6** (*Modularize monolith / GameCatalog*) is now completed in code: `GameCatalog.All` is composed from themed helper slices, with the remaining inline descriptor groups extracted into partial files.
- Remaining open backlog issues are:
  - **#10** (*Deepen Medium AI beyond win → block → random*) — next actionable item.
  - **#5** (*Split HomeViewModel god object*) — intentionally skipped for now by request.

## Verification

- Run `dotnet test tests/BoardGames.Tests -c Release` with `$env:DOTNET_PROCESSOR_COUNT=4`.
- Run `dotnet run --project tools/BoardGames.CvcCheck -c Release -- --matrix --games 1 --seed 24` for legal actions and replay. Use `--only Hnefatafl,Alquerque --games 50 --strength --budget 300 --seed 502` for paired strength. Add `--trace` to inspect openings. Seeds printed per deal are 10000 times the command seed plus the zero-based deal index.
- Release passed 1,931 tests. The Medium matrix reported zero flags across 249 configurations. The first browser sweep exposed a missing top cell in the Classic hover marker. Its height and position now use the playable rows. The repeat browser run passed both the 96-game WebGL sweep and the mobile lobby test.

## Trial results and next priorities

1. **8/10 Hnefatafl.** Seed 402, 30 trials per seat. Hard attackers went from 1 win to 7 on 11×11. Final edge penalty gave Medium attackers 5 wins, 7 draws and 18 losses. Hard attackers had 7 wins, 9 draws and 14 losses. Hard defenders had 18 wins, 8 draws and 4 losses. Kept the earlier Tablut evaluation because an edge ends the game there. Tablut Medium attackers went 6/6/18, Hard attackers 9/6/15, Hard defenders 21/6/3. On independent seed 731 Medium attackers went 8/13/29 on 11×11 and 12/12/26 on Tablut. Inspect positions two moves before an escape with --trace. Preserve both tactical block tests.
2. **7/10 Alquerque.** Seed 502 originally gave 39 X wins and 11 draws. Depth four and continuing capture chains gave 14 X wins, 1 O win and 35 draws. On seed 402, 30 trials per seat, Medium O went 2/23/5 and Hard O 4/23/3, while Hard X went 13/17/0. Three of four opening replies are forced. On a fresh board after X 27→20, O can take from 13 or 15 to 27. A seed 301 probe chose 15 on Medium and 13 on Hard. Neither is a proven losing reply. On independent seed 731 Medium X went 14/33/3 and the slowest move took 0.16 s. Review quiet endgame cycles before adding a puzzle or changing the evaluator.
3. **Spider.** Run the checker with --matrix --only Spider --games 8 --seed 502 --budget 300. In order of one, two and four suits, Medium won 8, 0, 0 before and 8, 2, 0 after. Average two-suit runs rose from 1 to 2.75. Four suits cleared no runs in this small sample. The first experiment regressed one suit to 4 wins, so keep single-suit scoring and expansion separate. Hard limits search to 600 positions after 30 quiet moves and restores its 2,500 budget on progress. Evaluate alternative multi-suit strategies on more deals. Never reveal stock or face-down identities to the search.
4. **Hare and Hounds.** Medium hounds won 55/100 on seed 301 and 27/50 on seed 502. Hard hounds still won all 30 on seed 402.
5. The unranked optional rules expansions remain in the roadmap under Rules left out. These include the Backgammon cube, honours in Whist and regional variants. They need separate design and tests. No new game was added.

## Checker notes

- Five Medium Reversi histories matched on repeated seed 502 runs with --trace. Ten matched trials for Golf, Whist, Baloot, Belot, Spades and Hearts completed with no flags. Solo clears are the first W/D/L count. Golf on 500 matched deals at seed 502 gave Easy 2 clears (11.12 cards left on average), Medium 12 (8.94) and Hard 10 (7.99). Hard no longer receives fictitious O wins. A small sample verifies the checker, not relative strength.
- On Windows run one build of CvcCheck per configuration at a time. A running Release process locks its DLL. Use Debug for concurrent experiments or wait for Release to finish.
- Browser verification uses dotnet test tests/BoardGames.SmokeTests -c Release. The sweep covers the catalogue and switches Connect Four to Classic to check 42 cells and Ctrl+Home.
