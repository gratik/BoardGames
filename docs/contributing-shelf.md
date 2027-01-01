# Contributing a New Standalone Shelf (`B-508`)

BoardGames OS keeps all 27 standalone shelves driven by a single C# registry (`ShelfCatalog.cs`). Follow these steps to add a new 5-game shelf in ~10 minutes:

## 1. Create the Static Shelf Folder
Under `src/BoardGames.App/wwwroot/<shelf>/`, create:
- `index.html` — includes `/app.css`, `../handhelds/handhelds.css`, `<shelf>.css`, a `<a class="skip-link" href="#main">Skip to game</a>` link, and `<script type="module" src="main.js">`.
- `<shelf>.css` — must include a `@media (prefers-reduced-motion: reduce)` guard (enforced by `contracts.test.mjs`).
- `main.js` — adds `is-embed` when `?embed=1`, calls `mountArcadeGuide()`, and toggles `aria-pressed` on Mode A / Mode B buttons.
- `games.js` — imports and exports `GAMES = [...]` in the **exact same order** as `ShelfCatalog.cs`.
- `games/<id>.js` — each file must contain exact substrings `id: '<id>'`, `name: '<Name>'`, and `tagline: '<Tagline>'`, exporting original open-source art, sound, and gameplay.

## 2. Register Metadata Once
1. Add the shelf entry to `src/BoardGames.App/Core/Handhelds/ShelfCatalog.cs` (`ChipLabel`, `BadgeLabel`, `KindLabel`, `Wing`, `HasShell3D`, `Hue`, `SearchKeywords`, `Items`).
2. Add complete `ArcadeGuide` entries (`YearLabel`, `Maker`, `History`, `Objective`, `Controls`, `Tips`, `>= 3` `TutorialSteps`) in `ArcadeGuideCatalog.cs`.
3. Add `/<shelf>/` to `/sitemap.xml` in `src/BoardGames.App/Program.cs`.

## 3. Capture & Visually Inspect Previews
Start the local app and run:
```powershell
node .agents/skills/capture-and-inspect-previews/scripts/capture-shelf.mjs http://127.0.0.1:5234 <shelf> "<canvas-selector>" "<bg-hex>"
```
Inspect every generated `wwwroot/images/previews/handhelds/<id>.webp` (each must be unique SHA-256 and `< 120 KB`).

## 4. Sync Docs & Verify
1. Update live game counts in `README.md`, `src/BoardGames.App/Components/App.razor`, and `src/BoardGames.App/wwwroot/manifest.webmanifest`.
2. Add a `changelog/YYYY-MM-DD-<topic>.md` file (every non-empty line must start with `- New: `, `- Better: `, or `- Fixed: `).
3. Run `pwsh scripts/verify.ps1`.
