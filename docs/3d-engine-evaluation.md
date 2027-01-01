# 3D Engine & Real-World Realism Evaluation

*Evaluated 2027-01-01 against the actual Board Games OS codebase (353 games: 176 board/card/dice + 177 standalone titles across 19 shelves, 35 standalone games using lazy-loaded 3D).*

## Current 3D Stack in This Repository

- **Engine:** **Babylon.js 9** bundled locally at `src/BoardGames.App/wwwroot/lib/babylonjs/babylon.js` (~8.9 MB, zero external CDN dependency, works offline in PWA mode).
- **Board Games (`wwwroot/js/board3d/`):** Already ships a complete, studio-grade photorealistic PBR pipeline:
  - `environment.js`: Procedural HDR-like studio cube map (`createStudioEnvironment`) with warm key softbox, cool fill, crisp rim strip, walnut bounce, and analytic spherical harmonics (zero external `.hdr` downloads).
  - `materials.js`: Dual `StandardMaterial` / `PBRMaterial` factory with procedural `drawWoodGrain`, `drawNoise`, normal maps, roughness maps, clearcoat, sheen, and earned material finishes (cherry, ebony, frost, jade, glass, metal, marble).
  - `quality.js`: Three-tier automatic quality resolver (`photo` → `standard` → `simple`) with ACES Filmic tone mapping, vignette, FXAA/sharpen `DefaultRenderingPipeline`, mirror board reflections, and PCSS/PCF soft shadows.
  - `camera.js`: Smooth `ArcRotateCamera` with frustum auto-fitting, fly-in transitions, and full user orbit/zoom.
- **Standalone 3D Shelves (`wwwroot/electromech/em3d-utils.js`, 35 games):** Previously used only `StandardMaterial`, a single `HemisphericLight` + `DirectionalLight`, **no HDR environment**, **no ACES tone mapping**, **no procedural wood/felt/metal textures**, and **no interactive orbit rotation**.

## Engine Comparison (2026–2027 Browser Reality)

| Engine | PBR & Lighting | WebGPU Support | Physics | Bundle / Migration Cost | Verdict for Board Games OS |
|---|---|---|---|---|---|
| **Babylon.js 9** *(current)* | Built-in `PBRMaterial`, clearcoat, sheen, anisotropy, clustered lighting, ACES, SSR, volumetric lighting | Native WGSL backend + WebGPU snapshot rendering | Integrated Havok WASM | **0 migration** — already installed locally & powers 176 boards + 35 standalone 3D games | **Best choice — keep & unify!** |
| **Three.js (WebGPU + TSL)** | Superb flexibility via TSL node shaders | First-class unified WebGPU/WebGL backend | External (Rapier/Cannon) | Very high: rewriting 176 boards + custom `board3d/` PBR pipeline | Great for greenfield art demos; unjustified rewrite cost here |
| **PlayCanvas** | Excellent glTF/PBR + lightmapping | Strong WebGPU roadmap | External Ammo.js | High: editor-centric workflow clashes with code-generated procedural games | Poor fit for repo's procedural C#/JS architecture |
| **Godot 4 Web (WASM)** | High-end desktop-style PBR | WebGL2 primary (WebGPU experimental) | Built-in | Heavy WASM download (~30+ MB), awkward Blazor DOM/accessibility integration | Too heavy & poor fit for Blazor Server + 19 instant shelves |

## Verdict: Don't Switch Engines — Unlock What Babylon.js 9 Already Gives Us

Switching engines would burn weeks rebuilding working boards for zero player gain. The dramatic realism gap the player noticed came from **two concrete architecture gaps**, not Babylon.js itself:

1. **Standalone 3D games bypassed `board3d/`'s photorealistic PBR stack.**
2. **Standalone 3D games created `ArcRotateCamera` without attaching orbit/zoom controls or a reset key.**

## High-Impact Realism Roadmap (Making Every Game Look Like Its Real-World Original)

### Implemented Immediately (`#286`, `#287`, `#288`)
1. **Shared PBR + HDR Studio IBL + ACES in `em3d-utils.js`:** Automatically imports `createStudioEnvironment` from `../js/board3d/environment.js`, enables `TONEMAPPING_ACES`, and upgrades named cabinet materials (`wood`, `oak`, `walnut`, `brass`, `gold`, `chrome`, `iron`, `felt`, `baize`, `glass`, `acrylic`, `porcelain`, `plastic`) to `PBRMaterial` with calibrated metallic/roughness/clearcoat/sheen values.
2. **Procedural Surface Grain (`drawWoodGrain` / `drawNoise`):** Applies real procedural oak/walnut wood grain, brushed metallic streaks, and woven green/blue baize textures onto standalone cabinets automatically — zero external image downloads.
3. **Interactive 360° Cabinet & Table Rotation:** Every standalone 3D game now supports **right-drag / middle-drag / touch orbit + wheel zoom + `R` reset + floating `🔄 Orbit` toggle** (so left-click gameplay picking never collides with rotating the cabinet!).
4. **Zero-Nested-Scroll Seamless Embeds (`#284`):** Eliminated the fixed-height inner scrolling iframe trap inside `ArcadeCabinet.razor` so handheld, tabletop, and Vectrex controls are never clipped inside a vertical-scroll-in-vertical-scroll viewport.

### Next Recommended Realism Investments
1. **WebGPU Engine Auto-Opt-In (`babylonLoader.js`):** Probe `navigator.gpu` and opt hardware WebGPU devices into `WebGPUEngine` with seamless WebGL2 fallback for faster frame times and richer post-processing.
2. **Procedural Bump/Normal Maps on Arcade Cabinet Cabinets:** Reuse `createHeightNormalMap` from `materials.js` for stamped coin aprons, woven pub darts sisal bristle boards, and rubber mallet grip knurling.
3. **Contact Shadows / Ground Planes & Ambient Occlusion:** Place subtle dark-walnut studio tabletop shadow-catchers beneath EM, parlour, carnival, and instrument cabinets so every 3D object feels physically grounded rather than floating in space.
4. **Optional 3D Tiltable Handheld / Tabletop Cabinet Showcase:** Render real moulded brushed-aluminum LCD handhelds (with recessed dual-screen clamshell hinges) and curved VFD tabletop hoods as optional rotatable 3D shells powered by `CanvasTexture` / `DynamicTexture` mirroring the live SVG/Canvas screen!
5. **Authentic glTF Hero Props for Signature Cabinets:** Slowly introduce compact (<200 KB Draco-compressed) glTF meshes for iconic organic shapes (plush teddy bear/bunny fur profiles in `claw-crane`, sculpted brass liberty bell in `gallery-shot`, classic carved chess knights).

## Semantic PBR Material Naming Conventions (`B-044`)

`em3d-utils.js` classifies semantic names passed to `ctx.mat(name, hex, opts)` automatically into calibrated PBR metallic, roughness, clearcoat, alpha, and tangent-space normal/roughness maps:

| Name Keyword | Surface Class | Metallic | Roughness | Procedural Map |
|---|---|---|---|---|
| `brass`, `gold`, `bell`, `coin`, `hub`, `tick` | Brushed brass | 0.92 | 0.24 | Horizontal anisotropic streaks + bump |
| `copper` | Hammered copper | 0.90 | 0.30 | Noise bump + sheen |
| `aluminum`, `aluminium`, `bezel` | Brushed aluminum | 0.86 | 0.28 | Fine brushed streaks |
| `knurl` | Knurled chrome | 0.90 | 0.28 | Diamond cross-hatch bump |
| `chrome`, `silver`, `iron`, `steel`, `rail`, `prong` | Machined steel | 0.88 | 0.22 | Smooth specular metal |
| `marble`, `vein` | Polished marble | 0.04 | 0.18 | Organic vein strokes + clearcoat |
| `slate`, `stone`, `granite` | Carved stone | 0.04 | 0.62 | Micro-grain noise + bump |
| `wood`, `oak`, `walnut`, `table`, `shell`, `frame` | Lacquered timber | 0.00 | 0.42 | Procedural wood grain + roughness map |
| `leather` | Cabinet leatherette | 0.02 | 0.68 | Fine pebbled bump |
| `felt`, `baize`, `turf`, `cloth`, `plush` | Matte textile | 0.00 | 0.92 | Woven noise normal map |
| `linen`, `quilt`, `woven` | Cross-woven linen | 0.00 | 0.92 | Orthogonal weave + bump |
| `parchment`, `paper` | Cardstock / paper | 0.00 | 0.90 | Warm speckled normal |
| `cork` | Pegboard cork | 0.00 | 0.88 | Coarse porous bump |
| `rubber`, `grip` | Matte rubber | 0.00 | 0.86 | Soft low-sheen finish |
| `bakelite` | Gloss Bakelite | 0.04 | 0.16 | High clearcoat (0.92) |
| `frosted` | Frosted acrylic | 0.05 | 0.42 | Semi-transparent (`alpha: 0.58`) |
| `water`, `glass`, `acrylic`, `mirror`, `window` | Optical glass | 0.08 | 0.08 | Full clearcoat (1.0) |

## Measured WebGL2 / WebGPU Baseline Benchmarks (`B-021`)

Captured with `node tools/benchmark-3d.mjs` (1280×720, headless Edge software ANGLE/SwiftShader, 29 sampled `requestAnimationFrame` deltas after warm-up):

| Scene | Avg Frame Time | p95 Frame Time | Approx. FPS | WebGPU Adapter | Renderer |
|---|---|---|---|---|---|
| `electromech/claw-crane` | `64.9 ms` | `83.4 ms` | `~15.4 FPS` | `false` (fallback to WebGL2) | `WebKit WebGL` (SwiftShader) |
| `electromech/penny-pusher` | `48.3 ms` | `66.8 ms` | `~20.7 FPS` | `false` (fallback to WebGL2) | `WebKit WebGL` (SwiftShader) |
| `sky/orrery-planets` | `53.5 ms` | `66.7 ms` | `~18.7 FPS` | `false` (fallback to WebGL2) | `WebKit WebGL` (SwiftShader) |

Hardware WebGPU devices automatically expose the opt-in **Prefer WebGPU (experimental)** toggle inside the Settings drawer (`B-020`); run `node tools/benchmark-3d.mjs` on a desktop GPU machine to compare native WebGPU frame times directly against these software baselines.

## Quarterly Benchmark Follow-Up Template (`B-515`)

| Quarter | Machine / GPU | Browser | `claw-crane` avg / p95 | `penny-pusher` avg / p95 | `orrery-planets` avg / p95 | WebGPU Active? | Notes |
|---|---|---|---|---|---|---|---|
| 2027 Q1 | Windows (headless Edge, SwiftShader) | Edge | `64.9 ms / 83.4 ms` | `48.3 ms / 66.8 ms` | `53.5 ms / 66.7 ms` | No (WebGL2 fallback) | Initial automated baseline |
| 2027 Q2 | _TBD_ | _TBD_ | _TBD_ | _TBD_ | _TBD_ | _TBD_ | Compare GPU vs software |
