# Testing

## Running tests

```bash
# All tests
dotnet test

# Specific class
dotnet test --filter "GameEngineTests"

# Specific test
dotnet test --filter "CvC_ContinuesPlayingMultipleMoves"

# Everything except the browser smoke test (about a minute faster)
dotnet test --filter "Category!=Smoke"
```

Test projects:

- `tests/BoardGames.Tests/BoardGames.Tests.csproj` — unit, engine, ViewModel and bUnit component tests.
- `tests/BoardGames.SmokeTests/BoardGames.SmokeTests.csproj` — the 3D smoke test (below).

## 3D smoke test

`BoardSmokeTests.EveryGame_RendersIn3D_WithoutConsoleErrors` runs the real app in-process (`WebApplicationFactory<Program>` with `UseKestrel(0)`, so a real port) and drives it with Playwright in headless **Edge, or Chrome if Edge is missing**. It uses the browser already installed on the machine (`Channel = "msedge"` / `"chrome"`), so there is no `playwright install` step. Three browsers share the games out between them, which keeps it to about six minutes on four cores. CI gives each its own machine (`SMOKE_SHARE`), as three at once were too much for one there. Software WebGL flags (`--use-angle=swiftshader`) let it run without a GPU.

For every game in `GameCatalog.All` it picks the game from the header picker, waits for the board, hovers the canvas and clicks the first cell. It fails if:

- the browser logged a console error or an uncaught exception, or
- the 3D board didn't start for a game (the canvas stays hidden because the board fell back to the flat grid), or
- the browser has no WebGL at all.

If neither browser can be started, the test passes with a "Skipped" note in its output, except in CI (`CI=true`), where it fails. It takes about a minute. Stop the dev server first if it is running, as usual, since it locks the app's build output.

## CI

`.github/workflows/ci.yml` runs on every push to `main`, on pull requests, and by hand (*Run workflow*). It uses one Ubuntu job for steps 1 to 3 and three beside it for step 4, and deploys only when all four pass:

1. **Restore.** The NuGet audit fails the build on any known vulnerability, because `Directory.Build.props` turns NU1901–NU1904 into errors when `CI=true`.
2. **Build in Release with `-warnaserror`.** The build has no warnings, so keep it that way.
3. **Unit tests**, and the handhelds' rules in Node (`node --test tests/handhelds/*.test.mjs`).
4. **The 3D smoke test**, in the runner's preinstalled headless Edge or Chrome with software WebGL, a third of the games to each job. It prints each game's result.

The SDK comes from `global.json`. To reproduce a CI failure locally, set `CI=true` (`$env:CI = 'true'` in PowerShell) and run the same commands.

## Computer-vs-computer check

`tools/BoardGames.CvcCheck` plays every game's computer against itself through the real engine, the way CvC mode does, and flags a game when:

- **Medium against Medium mostly draws** (80% or more), or **one side nearly always wins** (95% or more);
- a game **doesn't finish** in 3,000 moves (15,000 for up to 100 rounds of long Ohvalhu), or a **move takes over 30 seconds**. The games run in parallel and compete for the processor, so the times in the table are rough: a move that's slow there may be quick on its own;
- the computer **plays an illegal move** (each move is checked as a human's would be), or the game throws;
- with `--strength`, Easy scores above or Hard below a fair share by more than two standard errors. Each level plays each seat against Medium on matching seeds. A draw earns a fair share, half in two-sided and partnership games. A crew that plays together wins or loses as one, so there Easy and Hard are compared with the rate an all-Medium crew wins at, and a crew that never wins at any level is flagged. Unfinished trials are excluded and samples below ten completed trials per seat are inconclusive. Chance-only games skip comparisons. Solo levels play X on matching deals and report clears and average progress.

Results that are expected by the nature of the game, like Tic-Tac-Toe always drawing, are listed in `Expectations` at the top of `Program.cs`, each with its reason. Use `--trace` to compare histories. Time budgets can change the number of completed rounds. The weekly `--matrix --games 1` check exercises every variant and seat count, including flat and cubic Tic-Tac-Toe, and verifies replay against the final position.

```powershell
dotnet run --project tools/BoardGames.CvcCheck -c Release
dotnet run --project tools/BoardGames.CvcCheck -c Release -- --only Chess,Fanorona --games 30 --strength
```

Options: `--games N` per matchup (default 20), `--only A,B` (`GameType` names), `--budget S` seconds per configuration checked between complete sets of matched deals (default 90), `--strength`, `--seed N`, `--summary FILE` (appends a Markdown table). The exit code is 1 when anything is flagged.

It's too slow for every push, so `.github/workflows/cvc-check.yml` runs it **weekly** (Mondays 05:00 UTC, 20 games a matchup, with `--strength`) and by hand from the Actions tab, where you can pick the games and the number of games. The table is in the run's summary, and GitHub emails when a scheduled run fails. CI's build compiles the tool on every push, so it can't silently rot.

## Stack

| Package | Purpose |
|---------|---------|
| xUnit | Test framework |
| Moq | Mocking interfaces |
| bUnit | Blazor component rendering |
| coverlet.collector | Code coverage |
| Microsoft.AspNetCore.Mvc.Testing | Web host support |

Target framework: `net11.0`

## Test organization

| Folder | What it tests |
|--------|---------------|
| `Core/` | Engine, board, rules, AI |
| `Core/Strategies/` | Random, Weighted, Minimax |
| `Core/Services/` | CvcScheduler, CameraOverlayManager |
| `ViewModels/` | HomeViewModel integration |
| `Components/` | Razor components via bUnit |
| `Infrastructure/` | BrowserStorage, LocalStorageStatsService, LocalStorageProgressService; `FakeBrowser` (in-memory browser storage) |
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

ViewModel and component tests mock `IGameEngine`, `IJSRuntime`, `IStatsService`. For storage, use `FakeBrowser` instead of mocking: `new FakeBrowser().Storage` is the real `BrowserStorage` over in-memory `Local` and `Session` dictionaries, and setting `Unavailable = true` makes every call fail as if the circuit had gone:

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

## Kalik

The first three rule sets keep the individual hole games to 5, 10 or 20 for two to five players. Standing and Square are matches to two victories for two, four or six players. Hole teams to 10 takes four or six. Partners alternate seats. See [the report notes](nine-countries.md#timor-leste-kalik) and the in-game choices in KalikHelp.

Run `node tests/BoardGames.Tests/Core/kalikHash.mjs` alongside the Kalik tests after changing either physics engine. Set `KALIK_TRIALS` or `KALIK_SEATS` to a fresh output file path for the longer strength or equal-seat trials. The paired trials report the stronger group's share and its standard error across 200 pairs with levels reversed.

See the [Kalik tie-break trials](kalik-trials.md) for round ties, draws by lot, match length and strength by player count.

## Tika

Tika supports 2, 4 or 6 players in First to 10, First to 20, Tikopia (Solomon Islands) and String and foot. The fourth rule set uses cells 41 and 42 for the strung reed in each party. Run `node tests/BoardGames.Tests/Core/tikaHash.mjs` alongside `TikaTests.PhysicsHash` after changing flight calculations.


## Additional Test Suites (2026-12-31)

- **JavaScript / Node (`node --test tests/handhelds/*.test.mjs`, runs automatically in CI):**
  - `tests/handhelds/contracts.test.mjs` — validates metadata and SVG path arity across handheld, tabletop, and Vectrex games.
  - `tests/handhelds/board3d-capabilities.test.mjs` — tests `detectCapabilities`, `resolveQualityTier`, `qualityTierLabel`, `formatCapabilitySummary`, and `STUDIO_PRESETS` / `isStudioPreset`.
- **bUnit Layout & Component Tests:**
  - `tests/BoardGames.Tests/Layout/CommandPaletteTests.cs` — multi-token search ranking, live result count, empty state, in-game actions, board launch callback, and Escape handling.
  - `tests/BoardGames.Tests/Layout/ArcadeCabinetTests.cs` — `BuildEmbedUrl`, `sandbox`/`referrerpolicy` iframe attributes, shelf index counter, Prev/Next wrapping, Random alternative selection, and `OnClose`.
  - `tests/BoardGames.Tests/Layout/MainLayoutTests.cs` — updated for `#settings-drawer` toggle and `New` button.
  - `tests/BoardGames.Tests/Components/GameControlsTests.cs` — covers `.quality-tier-select` reporting the chosen `GraphicsQuality`.
  - `tests/BoardGames.Tests/ViewModels/HomeViewModelTests.cs` — covers `GraphicsSettings` legacy JSON defaults, `LowerGraphicsAsync("quality:standard" / "quality:simple")`, and `OpenArcadeById`.
- **Preview Uniqueness:** `HandheldCatalogTests.AllArcadePreviews_AreDistinctAcrossAllShelves` verifies all 92 arcade WebP previews are byte-distinct across Handhelds, Tabletops, and Vectrex together.
