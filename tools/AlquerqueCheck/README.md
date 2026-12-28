# Alquerque endings, 28 December 2026

[Every missed win in the old draws](missed.tsv) gives the seed, one-based move number (each jump counts), consecutive positions won for that side through the mistake, mover, pieces in board-cell numbers, quiet count, required jumping piece (−1 for none), move played, all winning alternatives and minimum moves needed on the quiet clock. A new run starts when a side regains a win. The budget ends at a forced reset or blockade and can be shorter than the whole win.

| Equal players | Old draws / 200 | Reached ≤5 | Won at some point | Always level once covered | New draws / 200 |
|---|---:|---:|---:|---:|---:|
| Medium | 92 | 88 | 19 | 69 | 73 |
| Hard | 118 | 111 | 34 | 77 | 84 |

The 19 Medium games held 34 chances lasting 1–21 moves (median 2), 128 positions altogether. The 34 Hard games held 66 chances lasting 1–19 moves (median 2), 247 positions altogether. Three against two accounted for 30 chances in 17 Medium games and 59 in 31 Hard games. Other mistakes were three against one (3 Medium, 4 Hard), two against two (1, 2) and four against one (0, 1). No conclusion about play above five pieces. The new computers converted every affected draw, with 19 X wins on Medium and 30 X and 4 O wins on Hard. All previously decisive results stayed the same. No forced wins were missed in the covered parts of the new equal-level draws.

On seed 5020010 both levels advanced a2 to a3 on move 36. Only a2 to b2 wins. Forcing progress needs 16 moves on the clock, beyond the four or five turns of ordinary search. The old pair lookup only helped when the pair was already on the board. On Medium seed 3010048 the choice even came mid-jump. From e3 only e1 left a winning pair.

## Measurement

Each batch uses seed 10000 × batch + i for batches 301, 402, 502 and 731 with i from 0 through 49. One seeded random stream per game, fixed search depths, no time cutoff. With identical opponents the seats are interchangeable. Against different opponents use i from 0 through 24 and play both seats per seed. X has a large advantage.

| New Hard against | As X W/L/D | As O W/L/D | Combined W/L/D | Score ± SE |
|---|---|---|---|---|
| Old Hard | 48/6/46 | 7/30/63 | 55/36/109 | 54.75% ± 0.99 pp |
| New Medium | 64/3/33 | 13/42/45 | 77/45/78 | 58.00% ± 2.01 pp |

Draws earn half. Score SE is the sample standard deviation of 100 paired seed averages divided by 10. Draw rates use binomial SE, treating seeds as independent. Medium went from 46.0% ± 3.5 pp to 36.5% ± 3.4 pp and Hard from 59.0% ± 3.5 pp to 42.0% ± 3.5 pp. The paired drops were 9.5 ± 2.1 and 17.0 ± 2.7 percentage points. These are the discovery seeds, with no separate holdout.

## Reproduction from the repository root

The optional first two lines bring in the old player from the starting revision for baseline and head-to-head runs. Omit those lines and the baseline commands for current play alone. OldRules.cs is temporary.

```powershell
$old = git show 9163889e:src/BoardGames.App/Core/Services/AlquerqueRules.cs
$old.Replace("AlquerqueRules", "OldRules") | Set-Content tools/AlquerqueCheck/OldRules.cs
dotnet build tools/AlquerqueCheck -c Release
dotnet run --no-build -c Release --project tools/AlquerqueCheck -- baseline > before.log
dotnet run --no-build -c Release --project tools/AlquerqueCheck -- analyse before.log > before.tsv
dotnet run --no-build -c Release --project tools/AlquerqueCheck -- play > after.log
dotnet run --no-build -c Release --project tools/AlquerqueCheck -- analyse after.log > after.tsv
dotnet run --no-build -c Release --project tools/AlquerqueCheck -- export regenerated.br
```

The opponent suffix in the logs names its seat. Analysis prints mistakes by either player in drawn games only. Export needs a new filename.

## Solver

Rotate the board when O moves. Enumerate 1,785,400 positions with both sides present, in increasing order of total material. Resolve compulsory jumps first using smaller endings with a fresh clock, recursively restricting continuations to the landing piece. With no jumps, a blocked player loses even on the last quiet move. Propagate through legal sideways and forward steps one unit of quiet budget at a time. A losing child proves a win, all winning children prove a loss. Unresolved positions draw. Results persist with more time because either side can force the same decisive line before the limit.

Store signed (minimum budget + 1), zero for draws. Leave the larger horizontal reflection zero for compression. The site loads the 129,079-byte Brotli resource once on demand (1,785,400 bytes expanded), ranks the smaller reflection and chooses a winning move that reduces the required budget between captures. It plays out chains with the live rules. Easy and the ordinary search for unproven wins are unchanged.
