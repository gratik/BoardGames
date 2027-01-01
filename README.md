# BoardGames OS

A collection of **440 classic board, card, dice, retro arcade, 8-bit museum, and interactive fiction games across 27 standalone shelves** — paired with the cited **[Encyclopedia of Games & Play](/encyclopedia/)**, **70 full-3D Babylon.js WebGL standalone titles**, and **122 rotatable 3D console/computer models** — built with **.NET 11**, **Blazor Server**, and **Babylon.js 9**. See [3D Engine & Realism Evaluation](docs/3d-engine-evaluation.md), [Platform Redesign](docs/platform-redesign-proposal.md), [591-Item Master Backlog](docs/backlog-500.md), and [CI Speed & Cost Analysis](docs/ci-optimization.md).

## Run locally

```bash
dotnet run --project src/BoardGames.App
```

Then open the URL printed in the terminal.

## Highlights

- **440 integrated games in one unified lobby:**
  - **176** board, card, and dice games (`GameCatalog.All`)
  - **43** LCD handheld games (`HandheldCatalog.All`)
  - **21** glowing VFD tabletop games (`HandheldCatalog.Tabletops`)
  - **28** Vectrex-style CRT vector console games (`HandheldCatalog.Vectrex`)
  - **10** Electromechanical & coin-op 3D Babylon.js cabinets (`HandheldCatalog.Electromech`)
  - **5** Word & logic desk solitaires (`HandheldCatalog.Logic`)
  - **5** Parlour dexterity & pub 3D tables (`HandheldCatalog.Parlour`)
  - **5** Pen-and-paper & roll-and-write sheets (`HandheldCatalog.Paper`)
  - **5** Retro pocket tech & rhythm toys (`HandheldCatalog.Synth`)
  - **5** World classics & abstracts (`HandheldCatalog.Classics`)
  - **5** Pub & boardwalk mini-sports (`HandheldCatalog.Sports`)
  - **5** Brainteasers & spatial puzzles (`HandheldCatalog.Puzzles`)
  - **5** 8-bit micro classics (`HandheldCatalog.Micro`)
  - **5** Vintage clocks & precision timers (`HandheldCatalog.Clocks`, including rotatable 3D brass sundial)
  - **5** Geometric craft & tangram puzzles (`HandheldCatalog.Craft`)
  - **14** Ancient writing & codes (`HandheldCatalog.Scripts`, complete B-051..B-080 desk with 3D cuneiform tablet, printable reference sheet, ciphers & historical scripts)
  - **17** Astronomy & sky observatory (`HandheldCatalog.Sky`, complete B-081..B-110 observatory with 3D brass orrery, Saturn rings, crank, Saros, Astrolabe, Voyager & Kepler)
  - **30** 8-Bit Computer History Museum original games (`HandheldCatalog.Micro8`, all 5 playable per machine: rotatable 3D BBC Micro, Oric Atmos, ZX Spectrum, Atari 800XL, C64 & Amstrad CPC 464)
  - **6** Interactive Fiction & Text Adventure homages (`HandheldCatalog.TextAdv`, 1976–1987 eras with original platforms & verb-noun parser)
- **80s/90s Retro Tech OS shell:** Putty-beige light & graphite-phosphor dark themes, Bento Command Deck, Era Ribbon (`Ancient` → `1990+`), global Command Palette (`Ctrl+K` / `Cmd+K` / `/`), unified `ArcadeCabinet` wrapper (`/?arcade=<id>`), slide-over `#settings-drawer`, and sticky mobile thumb bar.
- **Photorealistic 3D PBR with automatic fallback:** Zero-download procedural studio HDR environment, tangent-space wood/marble/slate/shell normal & roughness maps, clearcoat, velvet felt sheen, ACES Filmic tone mapping, vignette, FXAA/sharpen, and automatic capability-based fallback (`Automatic`, `Photorealistic 3D`, `Standard 3D`, `Simple 3D (fast)`).
- **Online multiplayer & sharing:** Rooms with PINs, invite links (`/?room=`), quick match, spectator support, games nights, clocks, PGN/SGF import/export, and printable boards (`/print/{game}`).
- **Hardened web delivery:** Brotli/Gzip response compression, security headers, `/health`, `/ping`, `/sitemap.xml`, `robots.txt`, OpenGraph/Twitter tags, and PWA manifest shortcuts.

## Repository guide

- Docs index: [docs/README.md](./docs/README.md)
- Architecture: [docs/architecture.md](./docs/architecture.md)
- Project structure: [docs/project-structure.md](./docs/project-structure.md)
- 3D rendering & PBR pipeline: [docs/3d-rendering.md](./docs/3d-rendering.md)
- UI & components: [docs/ui-and-components.md](./docs/ui-and-components.md)
- Testing guide: [docs/testing.md](./docs/testing.md)
- Changelog entries shown in-app: [changelog/](./changelog/)
- Main app project: [src/BoardGames.App/](./src/BoardGames.App/)

## Online hosting note

Current online-room state is in-process/in-file-store, so production hosting is effectively **single replica** today.
Scale-out past one replica needs shared real-time/session infrastructure (for example Azure SignalR plus a shared room store, or sticky-session routing with shared state).
The wake-up path remains `waking.html` + `/ping`; structured readiness info is exposed at `/health`.
Online room identity is tab-local (`sessionStorage`) rather than account-based auth; room PINs protect joining by code but are not a replacement for full user identity.

## License

Licensed under the [MIT License](./LICENSE).
