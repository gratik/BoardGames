# Mus computer trials, 28 December 2026

The Release test MusTrials runs the seat policies on CardTable. Set MUS_TRIALS for the test process to `all` for team levels, `raise` for partner replies, `solo` for Encaje comparisons or `length` for equal tables. Use the detailed console logger to see the output.

We repeated each deal sequence with the challenger on each side or in each seat. A group shares its deal and decision seeds. Each estimate below gives the percentage followed by one standard error in percentage points, computed from the sample variance of the group means. A zero observed error for a perfect sample does not establish certainty.

## Raising

On eight kings, single game, we let both teams play Hard. We replaced every raise after a partner’s see with letting the see stand on the control side. We kept its decision draws so that games where the option made no difference matched exactly. In 20,000 games per table size, full Hard won 50.33% ± 0.09 at four and 50.54% ± 0.11 at six.

In Encaje one full Hard faced Hard players who could open, fold or see but could never raise. The comparison is with an equal seat’s chance to escape, 66.67% at three or 80% at five.

| Seats / variant | Games | Escaped |
|---|---:|---:|
| 3/12 | 1500 | 69.27% ± 0.43 |
| 3/13 | 1500 | 70.33% ± 0.53 |
| 5/12 | 2500 | 84.76% ± 0.45 |
| 5/13 | 2500 | 86.24% ± 0.46 |

## Levels

The left side of each column names the challenger. Team games measure wins. Encaje measures escape by one challenger against all other seats at the lower level. There were 402 games per pairing, or 405 at five seats. Variant numbers are the saved indices, starting at zero. Encaje uses 12 for four cards and 13 for five.

| Seats / variant | Hard vs Medium | Medium vs Easy | Hard vs Easy |
|---|---:|---:|---:|
| 4/0 | 57.96% ± 1.81 | 57.96% ± 1.39 | 68.91% ± 1.82 |
| 4/1 | 60.95% ± 2.00 | 60.45% ± 1.60 | 74.38% ± 1.80 |
| 4/2 | 64.93% ± 2.00 | 58.46% ± 1.58 | 72.39% ± 1.83 |
| 4/3 | 66.17% ± 1.93 | 64.43% ± 1.89 | 79.10% ± 1.81 |
| 4/4 | 58.21% ± 1.83 | 57.96% ± 1.39 | 68.91% ± 1.82 |
| 4/5 | 61.94% ± 2.00 | 60.45% ± 1.60 | 73.88% ± 1.84 |
| 4/6 | 64.93% ± 2.00 | 58.46% ± 1.58 | 72.39% ± 1.83 |
| 4/7 | 66.42% ± 1.90 | 64.68% ± 1.89 | 78.86% ± 1.82 |
| 4/8 | 59.20% ± 1.77 | 57.21% ± 1.38 | 66.67% ± 1.84 |
| 4/9 | 61.69% ± 1.90 | 62.44% ± 1.57 | 75.62% ± 1.77 |
| 4/10 | 60.70% ± 1.86 | 58.96% ± 1.36 | 66.92% ± 1.71 |
| 4/11 | 62.94% ± 1.84 | 64.18% ± 1.63 | 74.38% ± 1.84 |
| 6/0 | 60.20% ± 1.67 | 57.21% ± 1.38 | 70.65% ± 1.81 |
| 6/1 | 63.18% ± 1.78 | 62.69% ± 1.66 | 79.85% ± 1.84 |
| 6/2 | 66.67% ± 1.78 | 56.47% ± 1.42 | 77.11% ± 1.76 |
| 6/3 | 72.89% ± 1.93 | 60.20% ± 1.63 | 83.83% ± 1.65 |
| 6/4 | 59.95% ± 1.65 | 56.72% ± 1.35 | 70.65% ± 1.81 |
| 6/5 | 62.44% ± 1.79 | 62.19% ± 1.64 | 79.35% ± 1.84 |
| 6/6 | 66.92% ± 1.78 | 56.47% ± 1.42 | 76.87% ± 1.76 |
| 6/7 | 72.89% ± 1.93 | 60.20% ± 1.63 | 83.58% ± 1.66 |
| 6/8 | 62.69% ± 1.76 | 58.96% ± 1.40 | 67.91% ± 1.73 |
| 6/9 | 69.90% ± 1.90 | 63.68% ± 1.58 | 80.60% ± 1.76 |
| 6/10 | 60.45% ± 1.71 | 58.96% ± 1.49 | 69.15% ± 1.75 |
| 6/11 | 68.16% ± 1.81 | 61.94% ± 1.59 | 77.86% ± 1.76 |
| 3/12 | 86.82% ± 1.54 | 92.04% ± 1.23 | 98.26% ± 0.64 |
| 3/13 | 86.07% ± 1.59 | 96.52% ± 0.88 | 99.50% ± 0.35 |
| 5/12 | 97.28% ± 0.77 | 99.01% ± 0.48 | 100.00% ± 0.00 |
| 5/13 | 99.01% ± 0.48 | 99.01% ± 0.48 | 100.00% ± 0.00 |

## Encaje length and seat check

Each row covers 1,000 whole games at one level, rotating the opening dealer. An action includes a deal or a computer play. The two maxima need not come from the same game. Every game ended without a rules limit.

| Seats / variant | Level | Median hands | Median actions | Max hands | Max actions | Losses by seat |
|---|---|---:|---:|---:|---:|---|
| 3/12 | Easy | 7 | 116 | 16 | 255 | 340, 326, 334 |
| 3/12 | Medium | 7 | 121 | 14 | 227 | 324, 347, 329 |
| 3/12 | Hard | 7 | 110 | 10 | 203 | 345, 340, 315 |
| 3/13 | Easy | 7 | 119 | 18 | 260 | 342, 337, 321 |
| 3/13 | Medium | 7 | 110 | 12 | 205 | 345, 318, 337 |
| 3/13 | Hard | 5 | 78 | 10 | 160 | 347, 340, 313 |
| 5/12 | Easy | 14 | 244 | 28 | 453 | 192, 196, 191, 206, 215 |
| 5/12 | Medium | 14 | 283 | 22 | 498 | 211, 215, 185, 199, 190 |
| 5/12 | Hard | 11 | 217 | 18 | 382 | 207, 214, 199, 209, 171 |
| 5/13 | Easy | 13 | 253 | 30 | 500 | 185, 195, 217, 205, 198 |
| 5/13 | Medium | 12 | 251 | 22 | 440 | 204, 181, 187, 196, 232 |
| 5/13 | Hard | 7 | 137 | 15 | 359 | 193, 201, 216, 181, 209 |
