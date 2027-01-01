# Changelog Archive (`B-516`)

Quick chronological index of milestones shipped in `changelog/`. Every entry file is linted automatically by `GameLobbyTests` so every non-empty line starts with `- New: `, `- Better: `, or `- Fixed: `.

## 2027-01-01 — Platform, Museum, 3D, UX & Ops Waves
- **Catalog & Museums:** 30/30 `/micro8/` 8-bit museum games, `/textadv/` interactive fiction archive, 10 cited `/encyclopedia/` genre monographs, 14 `/scripts/` games, 17 `/sky/` games (**440 total games**).
- **Architecture & 3D (`#318` 50/50):** `ShelfCatalog.cs` single registry, `em3d-utils.js` PBR/HDR/ACES + 11 procedural textures + 7 geometry helpers + WebGPU toggle + measured benchmarks + 10 visual baselines.
- **UX, A11y & Mobile (`#326`, `#327`):** `ArcadeCabinet` breadcrumbs/jump/theater, `CommandPalette` typo fallback/`@new`/`Help`/mobile sheet, lobby deck toggle/density/random/`J`/`K`/shimmer, 3px `:focus-visible`, `prefers-reduced-transparency`, Skip links, offline pill, dyslexic spacing, text scale `90%–125%`, `30 FPS Eco`, `audit-a11y.mjs`, `audit-mobile-overflow.mjs`.
- **CI, API & Docs (`#329`):** Path-based `changes` job, tightened timeouts, failure artifacts, `/api/arcade-guides` + ETag/`304`, `<lastmod>` + `<priority>` sitemap, `audit-previews.mjs`, `audit-md-links.mjs`, `scripts/verify.ps1`, `scripts/new-shelf.ps1`, `docs/contributing-shelf.md`, Azure rollback runbook.
- **AI & Research (`#48`, `#97`, `#98`):** 4-suit Spider Medium AI `600 → 900` (`54 → 64/400` wins), Bellona/Kuschel (1975) citation, 16 newly sourced `GameOrigins.cs` dates (12 oral/folk traditions honestly undated).
