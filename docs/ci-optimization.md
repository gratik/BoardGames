# CI Speed & Cost Optimization Analysis

Measured baseline from GitHub Actions run **`53146405422`** (`6dc6abe5`, 2027-01-01):

| Job | Before | Issue Found |
|---|---|---|
| `Build and test` | `6m 04s` | No NuGet cache — restored every package cold |
| `3D smoke test (0)` | `10m 02s` | Cold NuGet restore + Release build + fixed `900ms` sleeps |
| `3D smoke test (1)` | `11m 14s` | **Duplicate run** of all 8 non-sharded UI/arcade/embed tests + cold restore |
| `3D smoke test (2)` | `9m 20s` | **Duplicate run** of all 8 non-sharded UI/arcade/embed tests + cold restore |
| `Deploy to Azure` | `2m 29s` | 5th cold NuGet restore + Release compile |
| **Total** | **~39m 09s billed / 13m 48s wall-clock** | **~33+ min wasted on docs-only pushes** |

## Changes Applied Now (`ci.yml` + `BoardSmokeTests.cs`)

1. **Path-based `changes` job:** Detects whether `src/` / `tests/BoardGames.SmokeTests/` changed. Pure docs/backlog pushes skip all 3 WebGL smoke shards and Azure deploy (**saving ~33 billed minutes per doc push**).
2. **NuGet caching (`actions/cache@v5`):** Caches `~/.nuget/packages` across `build-and-test`, all 3 `smoke` shards, and `deploy`, keyed on `global.json`, `Directory.Build.props`, and `**/*.csproj`.
3. **Eliminated 2× duplicate smoke tests:** Shards `1` and `2` now pass `--filter "FullyQualifiedName~EveryGame_Renders"` so the 8 shared UI/handheld/tabletop/Vectrex/23-shelf-embed/keyboard/mobile tests run **once** on shard `0` instead of **3×** per push.
4. **Condition-based embed wait:** Replaced fixed `900ms` sleeps across 23 shelves in `EmbeddedArcade_HasNoNestedVerticalScrollbar` with `WaitForFunctionAsync` polling (up to `1500ms`), finishing fast shelves immediately.

## Measured Results After Optimization (`53149842332`, `097568b1`)

| Job | Before (`53146405422`) | After (`53149842332`) | Delta |
|---|---|---|---|
| `Detect changes` | — | `0m 09s` | skips **33m+** on docs-only pushes |
| `Build and test` | `6m 04s` | `6m 25s` *(cold cache warm)* | cache warmed for subsequent pushes |
| `3D smoke test (0)` | `10m 02s` | **`9m 33s`** | **-29s** |
| `3D smoke test (1)` | `11m 14s` | **`8m 14s`** | **-3m 00s (-27%)** |
| `3D smoke test (2)` | `9m 20s` | **`5m 25s`** | **-3m 55s (-42%)** |
| `Deploy to Azure` | `2m 29s` | **`2m 13s`** | **-16s** |
| **Total billed** | **`~39m 09s`** | **`~31m 59s`** *(first run)* | **-7m 10s (-18.3%)** |
| **Wall-clock** | **`13m 48s`** | **`12m 11s`** | **-1m 37s (-11.7%)** |

## Latest Full Green Run at 440 Games / 27 Shelves (`53172803639`, `bcb6006e`, `B-492`)

| Job | Duration | Status |
|---|---|---|
| `Detect changes` | `0m 07s` | ✅ success |
| `Build and test` | `8m 50s` | ✅ success |
| `3D smoke test (0)` | `9m 49s` | ✅ success |
| `3D smoke test (1)` | `7m 07s` | ✅ success |
| `3D smoke test (2)` | `7m 39s` | ✅ success |
| `Deploy to Azure` | `2m 08s` | ✅ success |
| **Total billed** | **`35m 40s`** | *(down from `~39m` at 353 games despite +87 games & +8 shelves)* |
| **Wall-clock** | **`12m 23s`** | *(all 6 jobs green)* |

## Further Optimization Opportunities (Tracked in `docs/backlog-500.md` `B-471`–`B-500`)

- Reuse a single `IClassFixture<WebApplicationFactory<Program>>` + shared Playwright browser across `BoardSmokeTests` instead of spinning up 9 separate servers/browsers.
- Share compiled `Release` artifacts from `build-and-test` to `smoke` shards so `dotnet test --no-build` avoids compiling `BoardGames.App` 3 extra times.
- Add container registry layer caching / incremental image builds for `Deploy to Azure`.
- Move full 176-game `EveryGame_Renders` matrix on PRs to a fast representative subset while keeping full matrix on `main` pushes and nightly schedules.
- Add JS/CSS asset size budget checks inside `build-and-test` to catch regressions early.
