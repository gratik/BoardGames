# Testing

## Running tests

```bash
# All tests
dotnet test

# Specific class
dotnet test --filter "GameEngineTests"

# Specific test
dotnet test --filter "CvC_ContinuesPlayingMultipleMoves"
```

Test project: `tests/BoardGames.Tests/BoardGames.Tests.csproj`

## Stack

| Package | Purpose |
|---------|---------|
| xUnit | Test framework |
| Moq | Mocking interfaces |
| bUnit | Blazor component rendering |
| coverlet.collector | Code coverage |
| Microsoft.AspNetCore.Mvc.Testing | Web host support |

Target framework: `net10.0`

## Test organization

| Folder | What it tests |
|--------|---------------|
| `Core/` | Engine, board, rules, AI |
| `Core/Strategies/` | Random, Weighted, Minimax |
| `Core/Services/` | CvcScheduler, CameraOverlayManager |
| `ViewModels/` | HomeViewModel integration |
| `Components/` | Razor components via bUnit |
| `Infrastructure/` | LocalStorageStatsService |
| `Layout/` | MainLayout |

## Patterns

### 1. Direct engine construction

Most core tests build a real `GameEngine` with explicit dependencies:

```csharp
private GameEngine CreateEngine()
{
    var strategies = new IAiStrategy[]
    {
        new RandomStrategy(),
        new WeightedStrategy(),
        new MinimaxStrategy()
    };
    var rulesets = new IGameRules[]
    {
        new TicTacToeRules(),
        new DraughtsRules(),
        // include all rulesets under test
    };
    var ai = new AiPlayer(strategies);
    return new GameEngine(ai, rulesets, Mock.Of<ILogger<GameEngine>>());
}
```

Note: `GameEngineTests.CreateEngine()` only includes 3 rulesets (subset for speed). Production registers all 10.

### 2. Deterministic AI

```csharp
new RandomStrategy(new Random(42))
```

Seeded random makes AI moves reproducible in integration tests.

### 3. Async everywhere

All engine and ViewModel methods return `Task`. Tests must use `async Task` and `await`:

```csharp
[Fact]
public async Task StartGame_ResetsBoard()
{
    var engine = CreateEngine();
    await engine.StartGame(GameType.TicTacToe, GameMode.PvP, Difficulty.Easy, BoardConfiguration.Default);
    Assert.Equal(Player.X, engine.CurrentPlayer);
}
```

### 4. Moq for interfaces

ViewModel and component tests mock `IGameEngine`, `IJSRuntime`, `IStatsService`:

```csharp
_engineMock.Setup(e => e.Result).Returns(GameResult.InProgress);
_engineMock.Setup(e => e.GetAvailableMoves()).Returns(new[] { -1 });
```

### 5. bUnit component tests

```csharp
public class HomeTests : BunitContext
{
    public HomeTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton(engineMock.Object);
        Services.AddScoped<HomeViewModel>();
    }

    [Fact]
    public void OnInitialized_CallsStartGame()
    {
        var cut = Render<Home>();
        // assert
    }
}
```

`JSRuntimeMode.Loose` allows JS interop calls without explicit setup.

### 6. TaskCompletionSource for async timing

Scheduler tests avoid flaky fixed delays:

```csharp
var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
scheduler.Schedule(50, () => { completed.TrySetResult(); return Task.CompletedTask; });
await completed.Task.WaitAsync(TimeSpan.FromSeconds(1));
```

## What to test for a new game

### Rules unit tests (`Core/YourGameRulesTests.cs`)

| Test | Validates |
|------|-----------|
| `InitializeBoard_*` | Starting position correct |
| `ExecuteMove_*` | Board updates, piece types |
| `CheckResult_*` | Win, loss, draw detection |
| `GetValidDestinations_*` | Legal moves only |
| `GetAvailableMoves_*` | Correct sentinel or source indices |
| `HeuristicEvaluate_*` | AI scoring direction (optional) |

### Engine integration

If game has unusual turn logic:

```csharp
await engine.StartGame(GameType.YourGame, ...);
await engine.HumanMove(-1, cellIndex);
Assert.Equal(expectedPlayer, engine.CurrentPlayer);
```

### ViewModel integration

For games affecting CvC or special UX:

```csharp
await vm.HandleModeChangedAsync(GameMode.CvC);
// wait for moves
Assert.True(engine.MoveHistory.Count >= 2);
```

## Existing test highlights

| Test | What it guards |
|------|----------------|
| `CvC_ContinuesPlayingMultipleMoves` | CvC loop doesn't stall after first move |
| `CodeBreaker_CalculateFeedback_DetectsWin` | Mastermind feedback on submit |
| `Schedule_FromWithinRunningAction_ChainsNextAction` | Scheduler re-entrancy |
| `HumanMove_IsNoOp_InCvCMode` | Humans can't move in CvC |
| `Cells_AreNotClickable_InCvC_Mode` | UI blocks CvC clicks |

## Adding tests to CI

Tests run via standard `dotnet test`. No special configuration required.

Coverage collected via coverlet when enabled:

```bash
dotnet test --collect:"XPlat Code Coverage"
```

## Common test pitfalls

1. **Forgetting to await** — causes false passes or race conditions
2. **Blocking on async** — use `async Task` tests, not `.GetAwaiter().GetResult()`
3. **Incomplete ruleset list** — `GameEngine` throws if game type not registered in test engine
4. **Unmocked JS interop** — use `JSRuntimeMode.Loose` in bUnit or setup mocks
5. **Timing-dependent CvC tests** — use polling with timeout, not exact delay assertions
6. **Moq extension methods** — can't mock `InvokeVoidAsync` extension directly; mock `IJSRuntime.InvokeAsync` or use Loose mode

## Test file template (rules)

```csharp
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using Xunit;

namespace BoardGames.Tests.Core;

public class ExampleRulesTests
{
    private readonly ExampleRules _rules = new();

    private static Board CreateBoard(int size = 8)
        => new(new BoardConfiguration(size, size, 1));

    [Fact]
    public void InitializeBoard_SetsExpectedPieces()
    {
        var board = CreateBoard();
        _rules.InitializeBoard(board);
        // assert piece positions
    }

    [Fact]
    public void CheckResult_ReturnsInProgress_OnNewGame()
    {
        var board = CreateBoard();
        _rules.InitializeBoard(board);
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board));
    }
}
```

## Global usings

`GlobalUsings.cs` imports common namespaces (Xunit, Moq, core models). New test files inherit these automatically.
