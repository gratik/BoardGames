---
name: add-standalone-game
description: >-
  Use this skill when adding a new standalone game, expanding an existing shelf
  (such as micro8, textadv, sky, scripts, clocks, craft), or registering a new
  standalone shelf in BoardGames OS.
---

# Add a Standalone Game or Shelf

Follow every step in order so catalog tests, guides, previews, search, and docs stay 100% consistent.

## 1. Implement the Game Module
1. Create `src/BoardGames.App/wwwroot/<shelf>/games/<id>.js` exporting `GAME`:
   - Required fields: `id`, `name`, `tagline`, `games: { a, b }`, `how` (array), `controls`, `about`, `create`.
   - Keep code, title, art, and audio **100% original open-source** (no copyrighted ROMs, characters, or trademarks).
   - Ensure `mount(host, ctx)` renders cleanly without internal vertical scrollbars.
   - If the game uses `step(dt)`, ensure it does not fall/fail before the player's first input (e.g., use a `started` flag for physics/gravity games).
   - Keep HUD labels clear of suns, borders, and active sprites.
2. Import and append the game in `src/BoardGames.App/wwwroot/<shelf>/games.js` in the **exact** order it will appear in `HandheldCatalog.cs`.
3. Update shelf metadata rosters (e.g., mark `(playable)` in `wwwroot/micro8/systems.js` if applicable).

## 2. Register in C# Catalogs & Guides
1. Add `new("<id>", "<Name>", "<Tagline>", "<shelf>")` to the matching list in `src/BoardGames.App/Core/Handhelds/HandheldCatalog.cs` — `id`, `name`, and `tagline` must match the JS `GAME` export character-for-character.
2. If the game has a dedicated full-3D Babylon.js scene or rotatable 3D hardware model, add `"<id>"` to `HandheldCatalog.Full3DIds`.
3. If adding an **entirely new shelf**, register it once in `src/BoardGames.App/Core/Handhelds/ShelfCatalog.cs` (do **not** add duplicate switch arms to `HandheldCatalog`, `ArcadeCabinet`, or `GameLobby`).
4. Add a `Build(...)` entry in `src/BoardGames.App/Core/Handhelds/ArcadeGuideCatalog.cs` with verified year, maker, historical context, objective, controls, and `>= 3` tutorial steps.

## 3. Capture & Visually Inspect Previews
1. Use the `capture-and-inspect-previews` skill to generate a unique `640×400` `<120 KB` `.webp` preview at `src/BoardGames.App/wwwroot/images/previews/handhelds/<id>.webp`.
2. Inspect representative previews visually for HUD overlap, contrast, and authenticity.

## 4. Update Tests, Docs & Changelog
1. Update counts/assertions in:
   - `tests/handhelds/<shelf>.test.mjs` (plus `contracts.test.mjs` if adding a new shelf)
   - `tests/BoardGames.Tests/Core/HandheldCatalogTests.cs` (`Full3DIds.Count`, `HasShell3D` count, wing counts)
2. Sync live total game count (`GameCatalog.All.Count + HandheldCatalog.Every.Count`) in:
   - `README.md`
   - `src/BoardGames.App/Components/App.razor`
   - `src/BoardGames.App/wwwroot/manifest.webmanifest`
   - `docs/architecture.md` and `docs/backlog-500.md`
3. Add `changelog/YYYY-MM-DD-<slug>.md` where **every non-empty line** starts with `- New: `, `- Better: `, or `- Fixed: `.

## 5. Verify
Run the `verify-and-ship` skill before committing and pushing.
