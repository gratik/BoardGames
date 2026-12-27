# AI System

## Overview

AI move selection is split across two layers:

1. **`AiPlayer`** — routes by `Difficulty` to the correct strategy
2. **`IAiStrategy`** — implements move selection for one difficulty level

All strategies share the same move enumeration pattern and return **encoded moves**.

## Difficulty mapping

| Difficulty | Strategy class | Behavior |
|------------|----------------|----------|
| Easy | `RandomStrategy` | Uniform random movable piece, then uniform random legal destination for that piece |
| Medium | `WeightedStrategy` | Win → block opponent win → random |
| Hard | `MinimaxStrategy` | Minimax with alpha-beta pruning |

Registration in `Program.cs`:

```csharp
builder.Services.AddScoped<IAiStrategy, RandomStrategy>();
builder.Services.AddScoped<IAiStrategy, WeightedStrategy>();
builder.Services.AddScoped<IAiStrategy, MinimaxStrategy>();
builder.Services.AddScoped<IAiPlayer, AiPlayer>();
```

`AiPlayer` constructor requires exactly one strategy per `Difficulty` enum value.

## Move selection algorithm

Every strategy uses this pattern:

```csharp
var sources = rules.GetAvailableMoves(board, player)
    .Where(s => rules.GetValidDestinations(board, s, player).Count > 0)
    .ToList();

foreach (var from in sources)
{
    foreach (var to in rules.GetValidDestinations(board, from, player))
    {
        // evaluate or collect
    }
}

return (from + 1) * 10000 + to;
```

Your `IGameRules` implementation must return valid `(from, to)` pairs or AI will throw `InvalidOperationException("No available moves.")`.

## RandomStrategy (Easy)

Picks a random source, then a random destination. Uses `Random.Shared` by default; tests inject a seeded `Random` for determinism.

## WeightedStrategy (Medium)

Priority order for each candidate move:

1. **Win** — if move gives current player immediate win, take it
2. **Block** — if opponent has immediate win next turn, block it
3. **Random** — otherwise pick any legal move

Win/block detection clones the board, executes the candidate move, and checks `CheckResult`.

## Personalities (styled Medium)

`PersonalityCatalog` (Core/Personalities) has named opponents, each with an `AiStyle`. When one is picked in PvC, the view model sets `IGameEngine.Style`, and `TriggerAiMove` calls `IAiPlayer.ChooseStyledMove` (with the last move, for the copycat) in place of `ChooseMove`. CvC ignores the style.

`StyledMoves.Choose` keeps Medium's first two steps (`WeightedStrategy.WinOrBlock`), then:

- **Aggressive** — the most opponent pieces taken (cells held, before and after), then a move that leaves a win waiting.
- **Hoarder** — the most of its own pieces left after the opponent's best reply, then pieces taken.
- **Copycat** — the last move mirrored through the middle of the board (`CellCount - 1 - index`), else any move to that square, else random.

Ties are broken at random. Looking at every reply is skipped above `ReplyBudget` (move × reply) pairs, so Gomoku on 15×15 stays quick.

Games whose rules are an `IAiMoveProvider` (39 of 45) keep their own Medium move: a generic style forced on a game-aware search would make it blunder. There a personality starts from that Medium move and swaps it for one in its style only when the game's own position score, after the best reply, rates it at least as well.

## Match me (adaptive level)

With `IGameEngine.MatchLevel` on in PvC, `TriggerAiMove` asks the computer at `MoveDifficulty` instead of the chosen level: the sign of `rules.HeuristicEvaluate(board, sideToMove)` picks Easy (ahead), Hard (behind) or Medium (level, or if the score throws). Only the sign is used: scales differ by game, so no threshold would mean the same everywhere. Games with their own computer (`IAiMoveProvider`) get the matched level too. A personality and Match me don't combine: choosing one turns the other off.

## Finishing a won game (chess's relatives, Zamma)

`HeritageChess.Finishing` says when a side is far enough ahead to go for mate. From then on Medium and Hard search as deep as their number of positions allows, and `MatingChances` scores how near mate is: the losing king's distance from the edge and its free squares, and how close the winner's pieces are. `HeritageChess.Story` tells the search what the board can't: positions already seen (scored as a draw), the plies left of a count, and the moves left to Senterej's last piece. It comes from the game so far, which `GameEngine` hands to rules that are an `IHistoryAiMoveProvider`. Each search has its own `Lookout`, because the rules' `HeritageChess` is shared by everyone playing. In `ZammaRules` the same idea is `Position.Finishing`, which gives Medium more depth.

## MinimaxStrategy (Hard)

Full minimax with alpha-beta pruning. Terminal scores:

```
±(1_000_000 - depth)  // prefer faster wins / slower losses
```

Non-terminal nodes use `rules.HeuristicEvaluate(board, maximizer)`.

### Search depth limits

Configured in `MinimaxStrategy.GetMaxDepth`:

| Condition | Depth |
|-----------|-------|
| Tic-Tac-Toe, ≤9 cells | 9 (perfect play) |
| Tic-Tac-Toe, ≤16 cells | 5 |
| Tic-Tac-Toe, larger | 3 |
| Gomoku | 2 |
| Board > 64 cells | 2 |
| Default | 3 |

Large boards (Chess, Gomoku) are intentionally shallow to avoid timeouts.

## HeuristicEvaluate

Each rules class implements board evaluation for the maximizer:

```csharp
public int HeuristicEvaluate(Board board, Player maximizer)
{
    // Positive = good for maximizer
    // Negative = good for opponent
    // 0 = neutral
}
```

Guidelines for new games:

- Return large values only via `CheckResult` at terminal nodes; heuristics should be smaller in magnitude
- Consider material, position, threats, mobility
- See `TicTacToeRules.HeuristicEvaluate` for line-counting example

## AI in game modes

| Mode | When AI runs |
|------|--------------|
| PvP | Never |
| PvC | After human (X) move, if game continues |
| CvC | Continuously via `CvcScheduler` |

`GameEngine.TriggerAiMove` guards:

```csharp
if (Result != GameResult.InProgress) return;
if (Mode == GameMode.PvP) return;
```

## Hints (PvC only)

```csharp
var move = _aiPlayer.ChooseMove(board.Clone(), currentPlayer, difficulty, rules);
HintIndex = move % 10000;  // destination only
```

Hints show the destination cell, not the source. This works for placement games but is incomplete for movement games.

## AI visualization

When `ShowAiVisualization` is enabled:

```csharp
AiMoveEvaluations = _aiPlayer.GetMoveEvaluations(board.Clone(), currentPlayer, difficulty, rules);
```

Each `AiMoveEvaluation` has:

| Field | Content |
|-------|---------|
| `Index` | Destination cell (`to`) only |
| `Score` | Numeric evaluation (nullable) |
| `Label` | Display label (nullable) |

The 3D board draws heatmap tiles and score labels from `BoardSceneState.Heat` (`GameCell.razor` does the same for the DOM fallback), based on `VisualizationMode`.

**Limitation:** `Index` is destination-only. Movement games need `(from, to)` for accurate visualization — not yet implemented.

## CvC AI naming

In CvC mode, player names are replaced with random entries from the `AiNames` array (e.g. "NEXUS", "CIPHER"). Names refresh on new game and CvC restart.

## Testing AI

```csharp
// Deterministic moves in tests
var ai = new AiPlayer(new IAiStrategy[]
{
    new RandomStrategy(new Random(42)),
    new WeightedStrategy(),
    new MinimaxStrategy()
});
```

Strategy-specific tests live in `tests/BoardGames.Tests/Core/Strategies/`.

Common test cases:

- Immediate win taken
- Opponent win blocked
- Valid encoded move returned
- Exception when no moves available
- Minimax completes within time limit on large boards

## Extending AI

### Add a new difficulty

1. Add value to `Difficulty` enum
2. Implement `IAiStrategy` with matching `Difficulty` property
3. Register in `Program.cs`
4. Add UI option in `MainLayout.razor` difficulty dropdown
5. Add tests

### Improve heuristics for a game

Edit `HeuristicEvaluate` in the relevant rules class. Hard AI quality depends heavily on this for large search spaces.

### Game-specific AI

If generic strategies are insufficient, you can add game-specific logic inside `HeuristicEvaluate` and `CheckResult`, or introduce a custom strategy that checks `rules.Type`.

## IAiStrategy interface

```csharp
public interface IAiStrategy
{
    Difficulty Difficulty { get; }
    int ChooseMove(Board board, Player player, IGameRules rules);
    IReadOnlyList<AiMoveEvaluation> GetMoveEvaluations(Board board, Player player, IGameRules rules);
}
```

## IAiPlayer interface

```csharp
public interface IAiPlayer
{
    int ChooseMove(Board board, Player player, Difficulty difficulty, IGameRules rules);
    IReadOnlyList<AiMoveEvaluation> GetMoveEvaluations(Board board, Player player, Difficulty difficulty, IGameRules rules);
}
```
