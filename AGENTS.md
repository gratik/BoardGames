# BoardGames OS — Repository Agent Rules

Keep these project invariants in mind on every change. For multi-step workflows, activate the matching skill under `.agents/skills/`.

## Build, Shell & Windows Rules
- Always run `dotnet build BoardGames.slnx -warnaserror` and `dotnet test` **sequentially** on Windows (never concurrently — shared output locks fail builds).
- Use PowerShell-native commands: `Select-String` instead of `rg` (not installed), and newline + `if ($LASTEXITCODE -eq 0) { ... }` instead of `&& foreach (...)`.
- For GitHub Actions job status, use `gh run view <id> --json jobs` (`gh run list --json jobs` is invalid).

## Architecture & Single Sources of Truth
- **Shelf registry:** `src/BoardGames.App/Core/Handhelds/ShelfCatalog.cs` is the sole metadata registry for all 27 standalone shelves (`ChipLabel`, `BadgeLabel`, `KindLabel`, `Wing`, `HasShell3D`, `Hue`, `SearchKeywords`, `Items`). Never re-introduce duplicated `switch` statements in `HandheldCatalog.cs`, `ArcadeCabinet.razor`, or `GameLobby.razor`.
- **Bare-directory routing:** `app.MapStaticAssets()` does **not** resolve `/<dir>/` → `/<dir>/index.html`. Keep the redirect middleware in `Program.cs` (preserving query strings) for all shelf and hub routes (`/encyclopedia/`, `/micro8/`, `/textadv/`, etc.).
- **Zero nested scrolling:** Embedded standalone games run inside `ArcadeCabinet.razor` with `window.bgPalette.watchCabinetFrame` auto-sizing the iframe. Do not introduce fixed-height scrolling viewports inside standalone game pages.

## Content, Copyright & Catalog Contracts
- **100% original open-source games:** Never copy ROMs, sprites, prose, trademarks, or copyrighted character names. Document original inspiration, maker, and verified introduction year in `ArcadeGuideCatalog.cs` (with complete `History`, `Objective`, `Controls`, `Tips`, and `>= 3` `TutorialSteps`).
- **Exact contract strings:** Every standalone script under `wwwroot/<shelf>/games/<id>.js` must contain exact substrings `id: '<id>'`, `name: '<Name>'`, and `tagline: '<Tagline>'` matching `HandheldCatalog.cs` verbatim, and be imported in identical order inside `wwwroot/<shelf>/games.js`.
- **No duplicate `All` chips or missing nav links:** When editing `GameLobby.razor`, keep the single `All` pill inside `.lens-bar` and preserve all mobile thumb-bar links (`Deck`, `Arcade`, `Map`, `Time`, `Wiki`).

## Automated Quality Guards (Enforced by Tests)
- **Changelog format:** Every non-empty line in `changelog/*.md` **must** begin with `- New: `, `- Better: `, or `- Fixed: ` (`GameLobbyTests` enforces this).
- **Previews:** Every standalone game needs a unique `.webp` preview (SHA-256 deduplicated across all shelves) under `120 KB` at `wwwroot/images/previews/handhelds/<id>.webp`.
- **Accessibility:** Every authored `.css` file under `wwwroot/` (excluding `lib/`) must contain a `prefers-reduced-motion` guard (`tests/handhelds/contracts.test.mjs`).
- **Doc & manifest sync:** `manifest.webmanifest` must be valid JSON, and `README.md`, `src/BoardGames.App/Components/App.razor`, and `manifest.webmanifest` must quote the exact live total game count (`GameCatalog.All.Count + HandheldCatalog.Every.Count`).

## Issue & AI Hygiene
- Never weaken regression tests to make an AI change pass; strengthen or revert. Reject any AI heuristic tweak that does not improve paired apples-to-apples benchmarks on both dev and held-out deal sets.
- Never close human-playtest or primary-source research issues (`#49`, `#97`, `#98`) without completed evidence.
- Keep `README.md`, `docs/architecture.md`, and `docs/backlog-500.md` synchronized with code changes.
