# BoardGames OS

A collection of **353 classic board, card, dice, and retro electronic games across 19 standalone shelves** (including LCD handhelds, VFD tabletops, Vectrex CRT vector, 3D electromechanical, 3D parlour dexterity, 3D mini-sports, 3D boardwalk carnival, word & logic, pen-and-paper, pocket synth, world classics, brainteasers, 8-bit micro, reflex & timing, maths & cipher lab, science & nature toybox, nautical & aviation instruments, retro terminal desk, and retro art studio) built with **.NET 11**, **Blazor Server**, and **Babylon.js 9**.

## Run locally

```bash
dotnet run --project src/BoardGames.App
```

Then open the URL printed in the terminal.

## Highlights

- **353 integrated games in one unified lobby:**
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
