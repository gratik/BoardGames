---
name: babylon-3d-cabinet
description: >-
  Use this skill when building or upgrading rotatable 3D Babylon.js PBR hardware
  models, electromechanical cabinets, or scientific museum props using
  `em3d-utils.js`.
---

# Babylon.js 3D Cabinet & Prop Guide

Reuse `src/BoardGames.App/wwwroot/electromech/em3d-utils.js` so all 3D shelves share consistent studio lighting, PBR materials, fallback handling, and orbit UX.

## Required Patterns

1. **Create the scene with `createEMScene(container, views, clearHex)`:**
   - Gives you procedural studio HDR lighting, ACES Filmic tone mapping, soft PCF shadows on hardware GPUs, and graceful `StandardMaterial` fallback on software WebGL (`SwiftShader` / `llvmpipe`).
   - Provides floating `🔄 Rotate` (toggle left-drag orbit; right-drag always orbits) + `⟲` reset pill, `R` key reset, and **double-click reset**.
2. **Use semantic PBR material names with `ctx.mat(name, hex, opts)`:**
   - `brass` / `gold` / `bell` / `coin` → brushed-brass streaks + metallic normal/roughness map
   - `slate` / `stone` / `granite` / `marble` → carved-slate micro-grain normal/roughness map
   - `wood` / `oak` / `walnut` / `shell` / `table` → procedural wood grain + clearcoat
   - `felt` / `baize` / `turf` / `plush` → matte normal-mapped cloth
   - `porcelain` / `ceramic` / `ivory` / `glass` / `acrylic` → high-clearcoat finish
3. **Reuse shared scene props:**
   - `ctx.addGround(y, size)` or `ctx.addStudioTable(y, w, d)` for grounded contact shadows.
   - `ctx.addBrassPlaque(text, x, y, z, w, h)` for engraved museum nameplates.
   - `ctx.castShadow(mesh)` on primary solid structures.
4. **Live camera presets (`V` key):** Provide 3 meaningful views (e.g., `3/4 Hero`, `Top Aim`, `Detail / Side`) and expose `cameraName` and `cycleCamera()`.
5. **Prevent leaks on switch:** Always return `dispose()` calling `ctx.dispose()`, and guard async model imports with an incrementing `mount3dToken` so rapid tab switches dispose stale scenes cleanly.
6. **Hide orbit HUD in thumbnails:** `capture-shelf.mjs` automatically hides `.em3d-orbit-hud` during preview capture.
