# Platform Redesign Proposal: The Living Play & Discovery Atlas

## Why the Old Homepage Outgrew Its Design

BoardGames OS started as a collection of classic board and card games. Today it is **383 interactive experiences across 25 standalone shelves** plus **176 board, card, and dice games** — featuring **40 full-3D Babylon.js WebGL standalone worlds**, **92 rotatable 3D console shells** (43 handhelds, 21 tabletops, 28 Vectrex), verified historical dates from **3200 BCE to 1990+**, manuals, and interactive tutorials.

Yet the homepage (`GameLobby.razor`) still reflects an earlier stage:
- **26 tiny 3-letter counter buttons** (`BRD`, `LCD`, `VFD`, `CRT`, `EM`, `LOG`, `PUB`, `PEN`, `SYN`, `WLD`, `SPT`, `BRN`, `8BT`, `RFX`, `LAB`, `SCI`, `FAIR`, `NAV`, `TERM`, `ART`, `MAP`, `EAR`, `CLK`, `GEO`, `INK`, `SKY`) squeezed into the Bento box.
- **35+ overflowing filter chips** pushing the first playable game cards below the fold.
- **`HelpDialog.razor`** only listed the 176 board/card/dice games, hiding the 207 standalone guides, histories, and tutorials inside `ArcadeCabinet`.

## Core Redesign: Six Curated Museum Wings

Instead of confronting new visitors with 26 opaque shelf codes, organize the platform into **6 human-readable Curated Wings**:

| Wing | Titles | What Lives Inside |
|---|---|---|
| **🎲 Tables & Cards** | **176** | All classic board, card, dice, and abstract games (3D Babylon.js PBR) |
| **🕹️ Retro Hardware** | **92** | 43 LCD handhelds, 21 VFD tabletops & 28 Vectrex CRTs (all with `🧊 3D Shell`) |
| **⚙️ 3D Cabinets & Pub** | **20** | 10 electromechanical coin-op, 5 parlour dexterity & 5 mini-sports tables (100% 3D!) |
| **🧠 Puzzles & Micro** | **25** | Word/logic solitaires, pen-and-paper, brainteasers, 8-bit micro & geometric craft |
| **⚡ Midway & Rhythm** | **15** | Boardwalk carnival booths (3D), reflex trainers & pocket synths |
| **🏛️ Discovery Labs** | **55** | Clocks (3D), Astronomy (3D), Ancient Writing (3D), World Atlas (3D), Music Theory (3D), Science (3D), Nav (3D), Maths/Cipher, Art Studio, World Classics & Retro Terminal |

## Phase 2 User Playtest Checklist (`B-535`)

Compare first-time player discovery speed and confidence on the Wing-First homepage (419 titles across 27 shelves) vs the legacy 26-chip Bento grid:

- [ ] Find any rotatable 3D 8-bit microcomputer within **≤10 seconds** (target: click `Retro Hardware` → `8-Bit Museum` or use `Ctrl+K` / `/`).
- [ ] Locate a specific standalone game guide/history without launching the game (target: `?` Help dialog search).
- [ ] Bookmark and reload a filtered view (`/?wing=labs&only3d=1` or `/?shelf=micro8`) — verify identical results persist.
- [ ] Use the daily history milestone pill (`⏳ <Year>: <Game>`) from the Bento Modes bar to launch a curated title.
- [ ] Verify desktop hover tooltip displays original year, maker, 3D badge, and player count.
- [ ] Verify mobile (`390×844`) thumb bar gives one-tap access to `Deck`, `Arcade`, `Map`, `Time`, and `Wiki` with zero horizontal overflow.

```mermaid
flowchart TD
    Top["Top Bar: Brand · Ctrl+K Search · Help (All 383) · Theme · Settings"]
    Hero["Spotlight Showcase (3D Orrery · Chess · Claw Crane · Cuneiform Tablet · Vectrex)"]
    Side["Daily Puzzle · Quick Modes (Challenge / Night / Gauntlet / Rivals / CvC TV)"]
    Wings["6 Curated Wing Tiles (Visual Preview + Title Count + 1-Click Filter)"]
    Lens["Quick Lens Bar: All (383) | Full 3D | 2-Player | Discovery Labs | Era Ribbon"]
    Drawer["Collapsible 'Browse all 25 shelves' Drawer (power users keep surgical control)"]
    Grid["Unified Card Grid (width/height zero-CLS + content-visibility: auto)"]
    Top --> Hero
    Top --> Side
    Hero --> Wings
    Side --> Wings
    Wings --> Lens --> Drawer --> Grid
```

## Tracked Implementation Items (`B-521`–`B-535`)

See [backlog-500.md](backlog-500.md) (section 13) and GitHub epic issue **`#330`**:
- **Phase 1 (shipping now):** `PlatformWings` model, Wing-First homepage cards, Quick Lens pills (`All`, `Full 3D`, `2P`, `Discovery Labs`), collapsible 25-shelf drawer, zero-CLS `640×400` image dimensions, `content-visibility: auto`, `@3d`/`@duel`/`@labs` Command Palette magic filters, and **unified `HelpDialog.razor` across all 383 games**.
- **Phase 2 (next):** Single `ShelfCatalog` registry replacing duplicated switch statements, URL query sync (`?wing=labs&q=sun`), pinned favorites for standalone games, and desktop hover preview tooltips.
