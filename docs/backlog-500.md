# Master 520-Item Backlog (`B-001`–`B-520`)

Structured catalog of **520 concrete improvements, new games, new shelves, 3D Babylon.js upgrades, historical/tutorial enrichments, UX/accessibility enhancements, AI tuning, CI/cost optimizations, and operational upgrades**. Grouped into 12 tracked epic GitHub issues (`B-001`–`B-520`).

Items completed in this session are marked `[x]`; open items remain `[ ]`.

---

## 1. 3D Babylon.js Engine, PBR Realism & Rotation (`B-001`–`B-050`)

- [x] `B-001` Export `buildMapsFromCanvas` from `js/board3d/materials.js` for reuse across standalone 3D games.
- [x] `B-002` Attach tangent-space normal maps to procedural wood grain PBR materials in `em3d-utils.js`.
- [x] `B-003` Attach roughness maps to procedural wood grain PBR materials in `em3d-utils.js`.
- [x] `B-004` Attach tangent-space normal maps to felt/baize/plush PBR materials in `em3d-utils.js`.
- [x] `B-005` Add procedural brushed-brass anisotropic streak texture to `em3d-utils.js`.
- [x] `B-006` Add procedural knurled-chrome bump texture for arcade joysticks and plungers.
- [x] `B-007` Add procedural hammered-copper texture for vintage parlour and horology plates.
- [x] `B-008` Add procedural carved-slate micro-grain normal map for Shove Ha'penny & Sundial plinths.
- [x] `B-009` Add procedural leatherette cabinet-wrap texture for tabletop & Vectrex housings.
- [x] `B-010` Add procedural marble vein normal map for Classics & Craft tabletops.
- [x] `B-011` Add reusable `addStudioTable()` mahogany/oak base pedestal helper to `em3d-utils.js`.
- [x] `B-012` Add reusable `addGlassCover()` refractive acrylic dome/pane helper to `em3d-utils.js`.
- [x] `B-013` Add reusable `addBrassPlaque(text)` engraved DynamicTexture nameplate helper.
- [x] `B-014` Add reusable `addLedBeacon(color)` glowing jewel indicator light helper.
- [x] `B-015` Add reusable `addScrewCorners()` brass corner fastener instancing helper.
- [x] `B-016` Add camera preset transition easing (smooth lerp) when pressing `V` or `R`.
- [x] `B-017` Add touch two-finger pinch-to-zoom tuning on `ArcRotateCamera` in `em3d-utils.js`.
- [x] `B-018` Add double-click/double-tap camera reset shortcut inside 3D stages.
- [x] `B-019` Add ambient occlusion ground contact disc helper (`addContactShadow`) for SwiftShader/fallback GPUs.
- [x] `B-020` Expose WebGPU opt-in toggle in Settings drawer when `detectWebGpu()` reports support.
- [x] `B-021` Benchmark Babylon.js WebGPU vs WebGL2 frame times on 3 representative heavy scenes (`tools/benchmark-3d.mjs`, results in `docs/3d-engine-evaluation.md`).
- [x] `B-022` Add snapshot-rendering mode option (`setSnapshotMode`) for static/idle frames in `em3d-utils.js`.
- [x] `B-023` Pause `requestAnimationFrame` 3D loops automatically when `document.hidden === true`.
- [x] `B-024` Add `IntersectionObserver` pause for off-screen 3D cabinets inside scrolled pages.
- [x] `B-025` Add automatic `engine.setHardwareScalingLevel` adaptation when sustained FPS drops below 28.
- [x] `B-026` Add subtle cabinet idle turntable preview toggle (`Turntable`) in `shell3d.js`.
- [x] `B-027` Add keyboard arrow-key orbit (`Shift+Arrows`) for keyboard-only 3D cabinet rotation.
- [x] `B-028` Add `aria-live` announcements when cycling 3D camera presets with `V`.
- [x] `B-029` Add `em3d-utils.js` light-rig presets (`warm-arcade`, `observatory-cool`, `daylight-garden`, `noir-crt`).
- [x] `B-030` Add soft bloom `GlowLayer` option (hardware GPU only) for neon bulbs, LEDs, and VFD screens.
- [x] `B-031` Add subtle dust-mote ambient particle helper for museum/cabinet spotlights.
- [x] `B-032` Add PBR frosted-glass transparency preset for backlit pixel studio & carnival booths.
- [x] `B-033` Add procedural parchment paper normal map for `/paper/`, `/atlas/`, and `/craft/` 3D trays.
- [x] `B-034` Add procedural rubber matte grip material for handheld buttons & pinball flippers.
- [x] `B-035` Add procedural Bakelite gloss material for 1930s–1950s radios, clocks, and dials.
- [x] `B-036` Add reusable 3D coin geometry (`createCoinMesh`) with milled reeded edge detail.
- [x] `B-037` Add reusable 3D carved wooden pawn/piece lathe profile helper.
- [x] `B-038` Add reusable 3D brass gear generator (`createSpurGear`) with parameterized teeth count.
- [x] `B-039` Add reusable 3D engraved dial ring (`createDialRing`) with crisp tick/numeral DynamicTexture.
- [x] `B-040` Add reusable 3D glass prism refraction helper with dispersion highlight band.
- [x] `B-041` Add reusable 3D coiled cord tube helper (`CreateTube`) for retro controllers & handsets.
- [x] `B-042` Add `dispose()` leak audit script verifying zero orphaned Babylon textures/materials on game switch.
- [x] `B-043` Dispose any lingering previous Babylon.js `Engine` on rapid switches to avoid WebGL context warnings.
- [x] `B-044` Document PBR material naming conventions in `docs/3d-engine-evaluation.md`.
- [x] `B-045` Add Playwright visual regression baseline screenshots for 10 flagship 3D cabinets (`tools/capture-3d-baselines.mjs`, `tests/visual-baselines/3d/`).
- [x] `B-046` Add `prefers-contrast: more` high-visibility rim lighting fallback in `em3d-utils.js`.
- [x] `B-047` Add environment skybox gradient dome option for outdoor scenes (`sundial-arc`, `high-striker`, `table-golf`).
- [x] `B-048` Add procedural brushed-aluminum bezel texture for 1980s stereo & Vectrex pods.
- [x] `B-049` Add procedural corkboard peg texture for dartboards and midway balloon walls.
- [x] `B-050` Add procedural woven-linen texture for patchwork quilts and vintage game boards.

---

## 2. New Shelf: Ancient Writing & Codes (`/scripts/`, `B-051`–`B-080`)

- [x] `B-051` Scaffold `wwwroot/scripts/` hub (`index.html`, `scripts.css`, `games.js`, `main.js`).
- [x] `B-052` Build `cuneiform-clay` (Sumerian Clay Tablet, c. 3200 BCE) core game logic & SVG glyphs.
- [x] `B-053` Build rotatable full-3D Babylon.js clay cuneiform tablet (`tablet3d.js`).
- [x] `B-054` Build `morse-key` (Telegraph Morse Keyer, 1838) dot-dash keying & audio tone trainer.
- [x] `B-055` Build `braille-cell` (Louis Braille Six-Dot Cell, 1824) tactile dot decoding puzzle.
- [x] `B-056` Build `semaphore-arms` (Chappe & Naval Semaphore Flags, 1792) two-arm angle decoder.
- [x] `B-057` Build `rune-stone` (Elder Futhark Carved Runes, c. 150 CE) phonetic matching puzzle.
- [x] `B-058` Add all 5 `/scripts/` entries to `HandheldCatalog.Scripts` & `HandheldCatalog.Every`.
- [x] `B-059` Add verified historical dates, makers, manuals, controls & tutorials in `ArcadeGuideCatalog.cs`.
- [x] `B-060` Wire `/scripts/` into `GameLobby.razor`, `GameLobby.razor.css`, `ArcadeCabinet.razor`, `CommandPalette.razor`, `MainLayout.razor`, `Program.cs`, `manifest.webmanifest`.
- [x] `B-061` Add `tests/handhelds/scripts.test.mjs` and register in `contracts.test.mjs` & `HandheldCatalogTests.cs`.
- [x] `B-062` Capture 5 distinct `.webp` previews for `/scripts/` and verify SHA-256 uniqueness.
- [x] `B-063` Add live Web Audio telegraph sidetone oscillator modulation & WPM speed slider to `morse-key`.
- [x] `B-064` Add full alphabet reference drawer inside `braille-cell`.
- [x] `B-065` Add animated Chappe wooden rooftop semaphore tower mode to `semaphore-arms`.
- [x] `B-066` Add carved granite normal map lighting to `tablet3d.js` cuneiform wedge impressions.
- [x] `B-067` Add Sumerian base-60 sexagesimal number challenge mode to `cuneiform-clay`.
- [x] `B-068` Add Ogham notched-edge wood branch mode to `rune-stone`.
- [x] `B-069` Add Egyptian hieroglyph phonetic cartouche game idea (`cartouche-read`).
- [x] `B-070` Add Mayan vigesimal dot-bar calendar numeral game idea (`maya-glyph`).
- [x] `B-071` Add Greek Attic/Ionic numeral decoder game idea (`attic-num`).
- [x] `B-072` Add Phoenician maritime abjad trade-tablet game idea (`phoenician-log`).
- [x] `B-073` Add Linear B palace inventory tally game idea (`linear-tally`).
- [x] `B-074` Add NATO phonetic alphabet voice-readout drill (`nato-spell`).
- [x] `B-075` Add 19th-century polygraph Pigpen cipher engraving game (`pigpen-cut`).
- [x] `B-076` Add Playfair digraph cipher grid puzzle (`playfair-grid`).
- [x] `B-077` Add Enigma 3-rotor simplified educational demo (`rotor-step`).
- [x] `B-078` Add printable PDF/HTML reference sheets for Morse, Braille, Semaphore, and Futhark.
- [x] `B-079` Add keyboard-only dot/dash keying (`F`/`J` or `Space`) for `morse-key`.
- [x] `B-080` Add touch chord dot buttons for `braille-cell`.

---

## 3. New Shelf: Astronomy & Sky Observatory (`/sky/`, `B-081`–`B-110`)

- [x] `B-081` Scaffold `wwwroot/sky/` hub (`index.html`, `sky.css`, `games.js`, `main.js`).
- [x] `B-082` Build `orrery-planets` (Brass Solar System Orrery, 1713) with full-3D rotatable `orrery3d.js`.
- [x] `B-083` Build `moon-phase` (Lunar Cycle Dial, c. 500 BCE) waxing/waning phase matcher.
- [x] `B-084` Build `equinox-tilt` (Axial Tilt & Seasons, c. 200 BCE) solstice/equinox angle trainer.
- [x] `B-085` Build `meteor-shower` (Radiant Calendar, 1833 Leonids) peak month & parent-body quiz.
- [x] `B-086` Build `planet-weight` (Surface Gravity Scale, 1687 Newton) planetary scale calculator.
- [x] `B-087` Add all 5 `/sky/` entries to `HandheldCatalog.Sky` & `HandheldCatalog.Every`.
- [x] `B-088` Add verified historical dates, makers, manuals, controls & tutorials in `ArcadeGuideCatalog.cs`.
- [x] `B-089` Wire `/sky/` into lobby, cabinet, palette, layout, sitemap, and PWA manifest.
- [x] `B-090` Add `tests/handhelds/sky.test.mjs` and register in `contracts.test.mjs` & `HandheldCatalogTests.cs`.
- [x] `B-091` Capture 5 distinct `.webp` previews for `/sky/` and verify SHA-256 uniqueness.
- [x] `B-092` Add Saturn ring mesh & Galilean moons orbiting Jupiter inside `orrery3d.js`.
- [x] `B-093` Add brass hand-crank animation driving gear ratios proportionally in `orrery3d.js`.
- [x] `B-094` Add 3D terminator shadow sphere mode for `moon-phase`.
- [x] `B-095` Add latitude selector (London, Equator, Sydney, Arctic Circle) to `equinox-tilt`.
- [x] `B-096` Add live animated meteor streak canvas to `meteor-shower`.
- [x] `B-097` Add 3D brass balance beam scale comparison to `planet-weight`.
- [x] `B-098` Add Messier deep-sky object catalog quiz (`messier-log`).
- [x] `B-099` Add Kepler's Third Law orbital period estimator (`kepler-ratio`).
- [x] `B-100` Add refracting brass telescope eyepiece inversion challenge (`lens-focus`).
- [x] `B-101` Add Antikythera eclipse prediction Saros wheel mini-game (`saros-gear`).
- [x] `B-102` Add astrolabe altitude-to-hour brass rete puzzle (`astrolabe-dial`).
- [x] `B-103` Add spectral star class O-B-A-F-G-K-M colour temperature match (`star-spectrum`).
- [x] `B-104` Add solar/lunar eclipse alignment geometry game (`eclipse-line`).
- [x] `B-105` Add binary star parallax distance estimator (`parallax-arc`).
- [x] `B-106` Add comet tail solar-wind direction puzzle (`comet-tail`).
- [x] `B-107` Add Voyager Golden Record pulsar map angle matcher (`pulsar-map`).
- [x] `B-108` Add exoplanet transit light-curve dip detector (`transit-dip`).
- [x] `B-109` Add sundial-to-sidereal-time conversion bonus bridge linking `/clocks/` and `/sky/`.
- [x] `B-110` Add seasonal sky hemisphere toggle (Northern / Southern sky charts).

---

## 4. 3D Babylon.js Upgrades for Existing 2D Standalone Shelves (`B-111`–`B-170`)

- [ ] `B-111` `logic/hangman3d.js` — rotatable wooden chalk easel & carved letter tiles.
- [ ] `B-112` `logic/anagrams3d.js` — rotatable brass letter-rack solitaire tray.
- [ ] `B-113` `logic/sudoku3d.js` — rotatable walnut engraved 9×9 peg tray.
- [ ] `B-114` `logic/wordle3d.js` — rotatable mechanical split-flap letter board.
- [ ] `B-115` `logic/mastermind3d.js` — rotatable Bakelite pegboard with glass code pegs.
- [ ] `B-116` `paper/paper-soccer3d.js` — angled drafting desk with glowing ink path mesh.
- [ ] `B-117` `paper/bridges3d.js` — raised island cylinders & extruded suspension bridges.
- [ ] `B-118` `paper/slitherlink3d.js` — tactile brass pin loop board.
- [ ] `B-119` `paper/battleship-grid3d.js` — ocean acrylic grid with sunken ship silhouettes.
- [ ] `B-120` `paper/yahtzee-sheet3d.js` — leather dice cup & rolling ivory cubes.
- [ ] `B-121` `synth/chime-memory3d.js` — 4-quadrant domed arcade light buttons in walnut case.
- [ ] `B-122` `synth/pocket-drum3d.js` — 8-step amber LED sequencer console with tactile keys.
- [ ] `B-123` `synth/tone-grid3d.js` — glowing matrix step pads with vertical ripple bounce.
- [ ] `B-124` `synth/chord-pad3d.js` — slanted analog synthesizer panel with pitch wheel.
- [ ] `B-125` `synth/morse-rhythm3d.js` — polished brass straight key mounted on oak base.
- [ ] `B-126` `classics/whitewash-towers3d.js` — stacked Aegean plaster tower blocks & blue domes.
- [ ] `B-127` `classics/brandubh3d.js` — carved Celtic oak board with bronze king pawn.
- [ ] `B-128` `classics/congkak3d.js` — sculpted teak boat board with glossy cowrie shells.
- [ ] `B-129` `classics/boule-alley3d.js` — crushed-gravel court with steel boules & boxwood jack.
- [ ] `B-130` `classics/slide-ring3d.js` — hexagonal mahogany frame with glass marbles.
- [ ] `B-131` `puzzles/lights-out3d.js` — frosted amber push-cube matrix with emissive bounce.
- [ ] `B-132` `puzzles/fifteen-puzzle3d.js` — sliding brass numbered tiles in beveled oak tray.
- [ ] `B-133` `puzzles/peg-solitaire3d.js` — turned walnut English cross board with glass marbles.
- [ ] `B-134` `puzzles/hanoi-tower3d.js` — tapered rosewood pegs with graduated lacquered discs.
- [ ] `B-135` `puzzles/nonogram3d.js` — sculpted pixel relief tiles popping up on completion.
- [ ] `B-136` `micro/brick-wall3d.js` — curved 1979 CRT monitor housing around breakout lane.
- [ ] `B-137` `micro/serpent-grid3d.js` — phosphor CRT enclosure with raised glass bezel.
- [ ] `B-138` `micro/block-drop3d.js` — isometric falling crystal tetromino well.
- [ ] `B-139` `micro/doubles-20483d.js` — tactile sliding anodized aluminum tiles.
- [ ] `B-140` `micro/twin-paddle3d.js` — woodgrain 1972 pong console tabletop with twin dials.
- [ ] `B-141` `reflex/reaction-lab3d.js` — F1 aluminum gantry light bar with specular lenses.
- [ ] `B-142` `reflex/pattern-recall3d.js` — recessed brushed-metal memory matrix.
- [ ] `B-143` `reflex/hue-clash3d.js` — illuminated marquee word-colour panel.
- [ ] `B-144` `cipher/caesar-crack3d.js` — concentric rotating brass cipher rings.
- [ ] `B-145` `cipher/binary-flip3d.js` — 8 physical chrome toggle switches & glowing amber bulbs.
- [ ] `B-146` `cipher/number-sprint3d.js` — Nixie-tube brass calculator housing.
- [ ] `B-147` `cipher/prime-hunt3d.js` — perforated Sieve of Eratosthenes brass pegboard.
- [ ] `B-148` `cipher/roman-dial3d.js` — chiseled limestone milestone inscription slab.
- [ ] `B-149` `science/element-quiz3d.js` — glowing specimen sample vial cube rack.
- [ ] `B-150` `nav/signal-flags3d.js` — wooden ship mast & fluttering cloth flag pennants.
- [ ] `B-151` `terminal/teletype-race3d.js` — curved VT100 beige terminal shell with amber CRT.
- [ ] `B-152` `terminal/word-fall3d.js` — slanted phosphor mainframe display desk.
- [ ] `B-153` `terminal/key-chord3d.js` — sculpted buckling-spring mechanical keyboard deck.
- [ ] `B-154` `terminal/command-quiz3d.js` — dual-floppy retro workstation desk monitor.
- [ ] `B-155` `terminal/hex-stream3d.js` — toggle-bank minicomputer front panel (PDP-11 style).
- [ ] `B-156` `studio/pixel-mosaic3d.js` — backlit translucent stained-glass mosaic frame.
- [ ] `B-157` `studio/lite-pegs3d.js` — glowing acrylic pegboard with soft light bleed.
- [ ] `B-158` `studio/spiro-gear3d.js` — rotating interlocking brass drafting rings & pen arm.
- [ ] `B-159` `studio/sym-tile3d.js` — mirrored kaleidoscope prism chamber.
- [ ] `B-160` `studio/colour-mix3d.js` — three RGB spotlight cones intersecting on white stage.
- [ ] `B-161` `atlas/flag-match3d.js` — waving fabric pennant on turned wooden flagpole.
- [ ] `B-162` `atlas/capital-dash3d.js` — illuminated desktop globe pin-drop marker.
- [ ] `B-163` `atlas/time-zones3d.js` — world-time brass airport flip-clock panel.
- [ ] `B-164` `atlas/meridian-hop3d.js` — relief map table with rising region tokens.
- [ ] `B-165` `theory/interval-ear3d.js` — twin struck bronze tuning forks vibrating gently.
- [ ] `B-166` `theory/chord-spell3d.js` — miniature acoustic guitar fretboard & vibrating strings.
- [ ] `B-167` `theory/clef-reader3d.js` — brass music stand holding illuminated parchment score.
- [ ] `B-168` `theory/tempo-match3d.js` — swinging mahogany pyramid metronome in 3D.
- [ ] `B-169` `clocks/analog-read3d.js` — domed brass turret clock with bevel glass & moving hands.
- [ ] `B-170` `craft/tangram-fit3d.js` — extruded lacquered wooden tan polygons resting on cutting mat.

---

## 5. Ten Proposed New Game Categories — 60 New Concepts (`B-171`–`B-230`)

*Botanical & Garden Lab (`/garden/`)*
- [ ] `B-171` `leaf-match` — Identify leaf margins & venation patterns (c. 1753 Linnaeus taxonomy).
- [ ] `B-172` `seed-dispersal` — Match wind/water/animal seed shapes to dispersal mechanics.
- [ ] `B-173` `bloom-clock` — Arrange Linnaeus' 1751 floral horologium opening hours.
- [ ] `B-174` `soil-ph` — Balance loam, peat, and lime ratios for classic garden crops.
- [ ] `B-175` `tree-rings` — Read dendrochronology core rings for wet/dry/fire years.
- [ ] `B-176` `pollinator-path` — Route bees between nectar blooms in minimum hops.

*Geology, Minerals & Fossil Bench (`/geology/`)*
- [ ] `B-177` `mohs-scratch` — Order minerals along the 1812 Mohs scratch hardness scale.
- [ ] `B-178` `rock-cycle` — Route samples through igneous, sedimentary, and metamorphic steps.
- [ ] `B-179` `crystal-axis` — Rotate 3D crystal lattices to identify cubic/hexagonal/tetragonal systems.
- [ ] `B-180` `fossil-strata` — Place trilobites, ammonites, and dinosaurs into geologic layers.
- [ ] `B-181` `quake-epicenter` — Triangulate epicenter using P-wave and S-wave arrival lag.
- [ ] `B-182` `mineral-streak` — Identify ores via porcelain streak-plate pigment clues.

*Culinary & Spice Workshop (`/kitchen/`)*
- [ ] `B-183` `spice-origin` — Match culinary spices to historic trade-route regions.
- [ ] `B-184` `baker-ratio` — Scale classic hydration percentages (bread, pasta, choux).
- [ ] `B-185` `tea-steep` — Time green, oolong, black, and herbal infusions cleanly.
- [ ] `B-186` `knife-cut` — Identify julienne, brunoise, batonnet, and chiffonade cuts.
- [ ] `B-187` `temp-stage` — Hit caramel, soft-ball, and hard-crack sugar temperatures.
- [ ] `B-188` `flavor-wheel` — Balance sweet, sour, bitter, salty, and umami pairs.

*Mechanical Automata & Gear Lab (`/automata/`)*
- [ ] `B-189` `gear-ratio` — Couple brass spur gears to hit target RPM & direction.
- [ ] `B-190` `cam-follower` — Pick eccentric cam profiles driving matching vertical stroke curves.
- [ ] `B-191` `pulley-hoist` — Rig compound block-and-tackle sheaves to lift target loads.
- [ ] `B-192` `escapement-tick` — Balance anchor pallet release angle for steady ticking.
- [ ] `B-193` `bridge-truss` — Toggle triangulated struts to pass load test without buckling.
- [ ] `B-194` `water-wheel` — Match overshot/undershot flume gates to peak wheel torque.

*Optical Illusions & Perception Studio (`/optics/`)*
- [ ] `B-195` `shadow-checker` — Adjust brightness to verify Adelson checker-shadow equivalence.
- [ ] `B-196` `muller-lyer` — Tune segment lengths to defeat arrowhead perception bias.
- [ ] `B-197` `pinhole-camera` — Slide aperture & screen to sharpen inverted camera obscura projection.
- [ ] `B-198` `moiré-pattern` — Rotate twin fine gratings to summon target interference pitch.
- [ ] `B-199` `thaumatrope` — Spin twin-sided Victorian paper disc fast enough to fuse images.
- [ ] `B-200` `zoetrope-strip` — Sequence 8–12 horse/runner animation slit frames smoothly.

*Printing Press & Typography Desk (`/type/`)*
- [ ] `B-201` `serif-spot` — Distinguish Old Style, Didone, Slab, and Geometric typefaces.
- [ ] `B-202` `kerning-eye` — Nudge brass movable-type blocks for balanced visual spacing.
- [ ] `B-203` `mirror-set` — Arrange lead type backwards in a wooden composing stick.
- [ ] `B-204` `paper-fold-iso` — Fold A-series DIN 476 ratios cleanly (A0→A5).
- [ ] `B-205` `ink-cmyk` — Mix halftone screen dots to hit target print swatches.
- [ ] `B-206` `ligature-match` — Spot classic typographic ligatures and punctuation marks.

*Weather & Meteorology Station (`/weather/`)*
- [ ] `B-207` `cloud-atlas` — Identify cumulus, cirrus, stratus, and cumulonimbus decks.
- [ ] `B-208` `beaufort-scale` — Match sea-state descriptions & wind knots on the 1805 Beaufort dial.
- [ ] `B-209` `barometer-drop` — Forecast front passage from mercury barometer trend curves.
- [ ] `B-210` `wind-barb` — Decode standard meteorological map station wind barbs.
- [ ] `B-211` `lightning-lag` — Estimate storm distance from flash-to-thunder audio delay.
- [ ] `B-212` `coriolis-spin` — Predict northern/southern hemisphere cyclone rotation sense.

*Textile, Weaving & Knot Bench (`/loom/`)*
- [ ] `B-213` `weave-draft` — Toggle warp/weft intersections for plain, twill, and satin weaves.
- [ ] `B-214` `knot-match` — Identify bowline, clove hitch, sheet bend, and reef knots.
- [ ] `B-215` `tartan-sett` — Repeat symmetrical thread-count stripes for classic sett patterns.
- [ ] `B-216` `braid-swap` — Track 3-strand and 4-strand braiding crossovers.
- [ ] `B-217` `jacquard-punch` — Punch binary loom cards to weave target pixel motifs.
- [ ] `B-218` `origami-base` — Sequence waterbomb, bird, and frog valley/mountain folds.

*Architecture & Monument Desk (`/arch/`)*
- [ ] `B-219` `column-order` — Identify Doric, Ionic, Corinthian, Tuscan, and Composite capitals.
- [ ] `B-220` `arch-keystone` — Stack voussoirs & drop the wedge keystone to hold span.
- [ ] `B-221` `roof-style` — Match gable, hip, gambrel, mansard, and pagoda silhouettes.
- [ ] `B-222` `golden-ratio` — Frame classic facade proportions near 1:1.618.
- [ ] `B-223` `bridge-span` — Match arch, truss, suspension, and cable-stayed bridges to span limits.
- [ ] `B-224` `floor-plan` — Orient furniture symbols cleanly onto 1:50 blueprint scale grids.

*Vintage Radio & Ham DX Bench (`/radio/`)*
- [ ] `B-225` `band-tune` — Rotate analog dial knob across LW/MW/SW/VHF wavelength markers.
- [ ] `B-226` `q-code` — Decode classic international amateur Q-codes (`QTH`, `QSL`, `QRP`).
- [ ] `B-227` `callsign-map` — Trace amateur radio prefix callsigns back to home countries.
- [ ] `B-228` `s-meter` — Adjust RF gain & squelch to pull faint carrier above static floor.
- [ ] `B-229` `antenna-dip` — Cut dipole length to match target resonant MHz frequency.
- [ ] `B-230` `crystal-set` — Slide cat's whisker across galena crystal for clearest reception.

---

## 6. Electromechanical & Coin-Op Real-World Fidelity (`B-231`–`B-270`)

- [x] `B-231` `penny-pusher`: Add true multi-tier upper/lower moving coin bed geometry matching real Harry Levy cabinets.
- [x] `B-232` `penny-pusher`: Add left/right side "house lose" drop slots with audible clatter into coin box.
- [x] `B-233` `penny-pusher`: Implement finite starting coin bag / cash purse goal & win/bust end state.
- [x] `B-234` `penny-pusher`: Replace approximate push force with deterministic coin-to-pusher AABB/circle contact transfer (zero phantom pushes!).
- [ ] `B-235` `penny-pusher`: Add layered coin stack tilt/topple visual over front lip edge.
- [ ] `B-236` `penny-pusher`: Add side plastic deflectors & bonus keychain/token prizes resting on lower tier.
- [ ] `B-237` `penny-pusher`: Add twin glass rail chutes where players aim & release coins down the backglass.
- [x] `B-238` `claw-crane`: Replace remaining geometric placeholder prizes with multi-part 3D plush bears, bunnies, ducks & capsule balls.
- [x] `B-239` `claw-crane`: Add illuminated arcade cabinet marquee (`PRIZE CRANE`), clear acrylic walls, and internal white LED strip.
- [ ] `B-240` `claw-crane`: Add separate realistic X (Forward) / Y (Right) hold buttons matching classic twin-button cranes.
- [ ] `B-241` `claw-crane`: Add swinging pendulum cable inertia when trolley halts before dropping.
- [ ] `B-242` `claw-crane`: Add spring-loaded 3-prong claw grip tension slip simulation over prize chute.
- [ ] `B-243` `claw-crane`: Add drop-zone sensor chime & flashing rainbow prize chute celebration.
- [ ] `B-244` `skee-roll`: Add netted curved canvas return shroud & coiled wire ball guard.
- [ ] `B-245` `skee-roll`: Add mechanical flip-score scoreboard backglass & incandescent ring bulbs.
- [ ] `B-246` `skee-roll`: Upgrade wooden alley ball spin & seam bump sound effects.
- [ ] `B-247` `pachinko`: Add glass front latch, brushed brass tulip petals, and steel marble hopper tray.
- [ ] `B-248` `pachinko`: Add subtle pin-ping harmonic variation scaled by marble impact speed.
- [ ] `B-249` `bumper-table`: Add painted 1960s mid-century playfield art decal & glowing pop-bumper caps.
- [ ] `B-250` `bumper-table`: Add electromechanical spinning score reel drums clicking 0–9 with carry.
- [ ] `B-251` `bumper-table`: Add steel plunger spring pull gauge & flipper coil hum SFX.
- [ ] `B-252` `shooting-gallery`: Add rotating brass carnival target ducks & wooden barn silhouette rails.
- [ ] `B-253` `shooting-gallery`: Add cork-pop recoil puff & mechanical brass reset bell.
- [ ] `B-254` `fortune-wheel`: Add flexible leather flapper clicking across brass divider pegs with deceleration.
- [ ] `B-255` `fortune-wheel`: Add painted carnival sunburst wedges with gold leaf border.
- [ ] `B-256` `horse-derby`: Add grooved felt race track slots & spring-clattering miniature horse models.
- [ ] `B-257` `strength-hammer`: Add rubber-rimmed striker pad, heavy cable wire guide & sliding brass puck.
- [ ] `B-258` `baseball-pitch`: Add 1950s painted outfield stadium wall & mechanical swinging bat solenoid.
- [ ] `B-259` `boxing-rings`: Add miniature articulated twin boxer puppets & brass round bell.
- [ ] `B-260` `love-tester`: Add glowing frosted red mercury column tube & chrome hand grips.
- [ ] `B-261` Add authentic coin-drop slot animation (`INSERT 10p / 25¢`) before each EM cabinet play.
- [ ] `B-262` Add subtle internal fluorescent cabinet hum toggle in EM audio mixer.
- [ ] `B-263` Add mechanical ticket-dispenser strip animation awarding tickets on winning EM rounds.
- [ ] `B-264` Add glass reflection overlay toggle for high-readability play in bright rooms.
- [ ] `B-265` Add EM cabinet camera preset focusing squarely on player control deck (`Control Deck`).
- [ ] `B-266` Add EM cabinet side-art decals generated via crisp DynamicTexture.
- [ ] `B-267` Add woodgrain apron molding & metal kickplate grounding at bottom of every EM cabinet.
- [ ] `B-268` Add persistent EM ticket bank & prize shelf trophy room across all 10 cabinets.
- [ ] `B-269` Add realistic solenoid clunk envelope presets (`coil-soft`, `coil-snap`, `bell-brass`, `reel-click`).
- [ ] `B-270` Add `em3d-diagnostics.html` internal showcase page listing all 38+ 3D scenes side by side.

---

## 7. Handheld, Tabletop & Vectrex Cabinet Authenticity (`B-271`–`B-310`)

- [ ] `B-271` Add molded dual-screen clamshell hinge bevel & latch hook geometry to `shell3d.js`.
- [ ] `B-272` Add embossed hairline brushed-aluminum faceplate texture on handheld `shell3d.js` units.
- [ ] `B-273` Add realistic rubber cross D-pad (`+`) option for later handheld models in `shell3d.js`.
- [ ] `B-274` Add tiny recessed `GAME A` / `GAME B` / `TIME` pill buttons to `shell3d.js`.
- [ ] `B-275` Add perforated speaker grille dot pattern on handheld & tabletop 3D shells.
- [ ] `B-276` Add coin battery screw-cap detail on rear casing of handheld `shell3d.js` models.
- [ ] `B-277` Add authentic tabletop marquee backlight glow inside `shell3d.js` mini-arcade cabinets.
- [ ] `B-278` Add curved smoked-acrylic VFD hood glare shield on tabletop `shell3d.js` models.
- [ ] `B-279` Add woodgrain side-panel texture option matching classic walnut/mahogany VFD tabletops.
- [ ] `B-280` Add detachable coiled-cord animation hint on Vectrex 3D controller pod.
- [ ] `B-281` Add subtle CRT screen curvature bulge mesh (`CreateSphere` patch) for Vectrex 3D showcase.
- [ ] `B-282` Add plastic overlay slot bezel lip on Vectrex 3D showcase.
- [ ] `B-283` Add optional subtle LCD segment ghosting / shadow offset behind active segments in `handhelds.css`.
- [ ] `B-284` Add authentic olive-grey polarized LCD tint option for classic monochrome handhelds.
- [ ] `B-285` Add subtle VFD phosphor scan-bloom filter toggle for tabletops.
- [ ] `B-286` Add optional CRT vector beam persistence trail intensity slider on Vectrex shelf.
- [ ] `B-287` Add hardware-accurate year badge (`1980`–`1991`) in every handheld & tabletop header plate.
- [ ] `B-288` Add manufacturer-style era silhouette selector note inside `ArcadeGuideDialog` History tab.
- [ ] `B-289` Audit all 43 handheld preview `.webp` thumbnails for framing consistency & zero clipping.
- [ ] `B-290` Audit all 21 tabletop preview `.webp` thumbnails for crisp glowing VFD visibility.
- [ ] `B-291` Audit all 28 Vectrex preview `.webp` thumbnails for matching overlay colour tints.
- [ ] `B-292` Add optional live canvas snapshot capture to `shell3d.js` when launched mid-game.
- [ ] `B-293` Add `🧊 3D Shell` shortcut key (`Shift+3`) inside handheld, tabletop, and Vectrex pages.
- [ ] `B-294` Add compact landscape phone layout rules for embedded handhelds (zero vertical overflow).
- [ ] `B-295` Add gamepad/controller API mapping support for Vectrex analog stick & 4 action buttons.
- [ ] `B-296` Add gamepad D-pad & A/B mapping support for handhelds & tabletops.
- [ ] `B-297` Add optional clicky piezo buzzer waveform warmth filter in `beeps.js`.
- [ ] `B-298` Add per-game volume slider persisted alongside mute flag in `scores.js` / `localStorage`.
- [ ] `B-299` Add "Show Hitboxes / Zones" educational toggle for handheld touch tap regions.
- [ ] `B-300` Add "Pocket Mode" high-contrast black-on-cream LCD skin for bright daylight reading.
- [ ] `B-301` Add `shell3d.js` `kind: 'micro'` classic CRT monitor + beige keyboard showcase for `/micro/`.
- [ ] `B-302` Add `shell3d.js` `kind: 'terminal'` VT100 amber monitor showcase for `/terminal/`.
- [ ] `B-303` Add `shell3d.js` `kind: 'synth'` walnut desktop drum-machine showcase for `/synth/`.
- [ ] `B-304` Add `shell3d.js` `kind: 'clocks'` mantel clock brass case showcase for `/clocks/`.
- [ ] `B-305` Add `shell3d.js` `kind: 'nav'` oak ship binnacle housing showcase for `/nav/`.
- [x] `B-306` Add keyboard `Escape` focus-return back to the `🧊 3D Shell` button after closing overlay.
- [x] `B-307` Add smooth CSS fade-in/scale entrance for `#shell3d-overlay` respecting `prefers-reduced-motion`.
- [x] `B-308` Add drag-hint badge auto-hide after first user drag inside `shell3d.js`.
- [x] `B-309` Add downloadable PNG snapshot button (`📷`) inside `shell3d.js` showcase header.
- [ ] `B-310` Add automated smoke check verifying `shell3d.js` opens and closes cleanly on one game per console type.

---

## 8. Historical Research, Manuals, Guides & Tutorials (`B-311`–`B-360`)

- [x] `B-311` Research verified first-record dates for remaining undated games listed in `#97` (completed: 16 newly sourced dates; 12 oral traditions honestly undated).
- [ ] `B-312` Add primary bibliographic citations for every `ArcadeGuideCatalog.cs` entry.
- [ ] `B-313` Add interactive step-by-step coach overlay option inside all 25 standalone shelves.
- [ ] `B-314` Add "Did you know?" rotating historical fact banner inside `ArcadeCabinet.razor`.
- [ ] `B-315` Add "Original Era" decade filter chip (`Ancient`, `1500–1899`, `1900–1979`, `1980s`, `1990+`) on standalone lobby cards.
- [ ] `B-316` Surface standalone games on the main **Historical Timeline** view alongside the 176 board games.
- [ ] `B-317` Surface standalone games with country origins on the **World Map** view.
- [ ] `B-318` Add printable `/print/arcade/{id}` rules & history card route for every standalone game.
- [ ] `B-319` Add `Year` integer field directly on `Handheld` record or helper lookup for fast sorting.
- [ ] `B-320` Add historical "Evolution Chain" links (e.g., Egyptian Shadow Clock → Turret Clock → Rieussec Chronograph).
- [ ] `B-321` Add "Related Games" shelf suggestions at bottom of `ArcadeGuideDialog.razor`.
- [ ] `B-322` Add interactive "First Move Tip" callout badge on first launch per standalone game.
- [ ] `B-323` Add glossary tooltips for specialized terms (`gnomon`, `abjad`, `encaustic`, `pentomino`, `solfege`, `VFD`).
- [ ] `B-324` Audit every `ArcadeGuideCatalog.cs` history paragraph for neutral encyclopedic tone & zero trademarks.
- [ ] `B-325` Add difficulty rating pill (`Easy` / `Medium` / `Challenge`) to all 207+ standalone guide cards.
- [ ] `B-326` Add estimated session length (`2 min` / `5 min` / `10 min`) to every standalone card.
- [ ] `B-327` Add verified regional/traditional name aliases into `HandheldCatalog.Matches` search haystack.
- [ ] `B-328` Add unit test verifying every `ArcadeGuideCatalog` entry mentions an era and valid year range (`-4000`..`2027`).
- [x] `B-329` Add `docs/games-catalog.md` auto-generated index table of all 264 standalone games (440 total) via `tools/generate-games-catalog.mjs`.
- [ ] `B-330` Add C# generator test confirming `docs/games-catalog.md` never drifts out of sync with catalogs.
- [ ] `B-331` Add cultural attribution notes for games with uncertain or shared regional heritage.
- [ ] `B-332` Add phonetic pronunciation hints for historical names (`Brandubh`, `Congkak`, `Futhark`, `Chappe`).
- [x] `B-333` Add Solomon Islands Bellona games literature note check for `#98` (Rolf Kuschel 1975, *JPS* 84(1): 25–66).
- [ ] `B-334` Add quick-copy citation button inside Help History tab.
- [ ] `B-335` Add keyboard shortcut legend table inside `HelpDialog.razor` (`Ctrl+K`, `@shelf`, `V`, `R`, `Alt+G`).
- [ ] `B-336` Add "New Here?" 3-game curated starter tour banner on the lobby.
- [ ] `B-337` Add "Classroom & Study Mode" filter showing educational shelves (`/cipher/`, `/science/`, `/nav/`, `/atlas/`, `/theory/`, `/clocks/`, `/craft/`, `/scripts/`, `/sky/`).
- [ ] `B-338` Add "Quick 2-Minute Break" filter chip in unified lobby.
- [ ] `B-339` Add "Full 3D WebGL" filter chip showing all board games + all 40+ 3D standalone games.
- [ ] `B-340` Add "Two-Player Couch Duel" filter chip uniting board & standalone 2P games.
- [ ] `B-341` Expand `ArcadeGuideDialog` to support switching between Manual, History, Tutorial, and Controls tabs via `1`–`4`.
- [ ] `B-342` Add progress indicator saving which standalone tutorials a player has completed.
- [ ] `B-343` Add interactive quiz check at the end of flagship game tutorials (Chess, Go, Backgammon, Skee-Roll, Sundial).
- [ ] `B-344` Add visual SVG mini-diagrams inside `/clocks/`, `/craft/`, `/scripts/`, and `/sky/` tutorial panels.
- [ ] `B-345` Add "History Date Source" hover badge showing citation provenance cleanly.
- [ ] `B-346` Add exportable "Arcade Passport" JSON summary of played shelves and best scores.
- [ ] `B-347` Add personal achievement badges for trying every shelf, winning 5 duels, or rotating 10 3D shells.
- [ ] `B-348` Add daily rotating "On This Day in Game History" featured card on the Bento Command Deck.
- [ ] `B-349` Add "Compare Two Games" modal showing rules/era/origin differences side by side.
- [ ] `B-350` Add changelog RSS/Atom feed endpoint (`/changelog.xml`).
- [ ] `B-351` Add link from every board game's Help History tab directly to its related standalone shelf.
- [ ] `B-352` Add "How Our 3D Fallback Works" help page section linked from Settings drawer.
- [ ] `B-353` Add concise scoring formula explanation in every standalone game's guide.
- [ ] `B-354` Add "Mode A vs Mode B" comparison table inside every standalone guide card.
- [ ] `B-355` Add keyboard control diagram chips (`<kbd>`) rendered cleanly in `ArcadeGuideDialog`.
- [ ] `B-356` Add "Reset High Score" safe confirmation button inside standalone game notes.
- [ ] `B-357` Add "Play Next in Shelf" button on standalone game-over panels.
- [ ] `B-358` Add "Try a 3D Game" suggestion pill at bottom of 2D puzzle shelves.
- [ ] `B-359` Add historical map pin highlight animation when opening a game from the World Map.
- [ ] `B-360` Audit all standalone `index.html` `<meta name="description">` tags for SEO accuracy.

---

## 9. Search, Help, Command Palette & Navigation UX (`B-361`–`B-400`)

- [x] `B-361` Include **all 207+ standalone games** inside `HelpDialog.razor` sidebar search (unified with the 176 board games!).
- [x] `B-362` Add typo-tolerant trigram/edit-distance-1 fallback matching to `CommandPalette.razor`.
- [x] `B-363` Add `@3d` magic filter prefix to `CommandPalette.razor` listing every full-3D game.
- [x] `B-364` Add `@duel` magic filter prefix to `CommandPalette.razor` listing every 2-player game.
- [x] `B-365` Add `@new` magic filter prefix to `CommandPalette.razor` highlighting newest shelves.
- [x] `B-366` Add `CommandPalette` recent-queries memory (`localStorage`, `bg_cmd_recent`).
- [x] `B-367` Add favorite/star pin toggle directly on every unified lobby card & Command Palette item.
- [x] `B-368` Add "Pinned Favorites" compact shelf row at top of lobby when user has starred games.
- [x] `B-369` Add "Continue Playing" resume strip showing recently played games (board + standalone).
- [x] `B-370` Add shelf dropdown quick-jump selector inside `ArcadeCabinet.razor` top bar.
- [x] `B-371` Add `Alt+←` / `Alt+→` browser-friendly previous/next shelf navigation shortcuts.
- [x] `B-372` Add live matching count badge inside lobby search input (`383 games` → `12 matches`).
- [x] `B-373` Add "Clear All Filters" button appearing automatically when 2+ lobby filters are active.
- [x] `B-374` Add lobby sort selector (`Featured`, `A–Z`, `Newest`, `Oldest`).
- [x] `B-375` Add lobby grid density toggle (`Comfort` / `Compact` / `List`).
- [x] `B-376` Preserve lobby scroll position when returning from `ArcadeCabinet`.
- [x] `B-377` Add URL query sync (`?shelf=clocks&q=sun`) so filtered lobby views are bookmarkable & shareable.
- [x] `B-378` Add hover preview card tooltip showing year, origin, controls & 3D badge on desktop lobby cards.
- [x] `B-379` Add collapsible Bento Command Deck toggle for focused wall-of-games browsing.
- [x] `B-380` Add smooth shelf filter count transitions avoiding layout shift (CLS = 0, `tabular-nums`).
- [x] `B-381` Add breadcrumbs (`Home / Clocks & Timers / Sundial Shadow`) inside `ArcadeCabinet.razor`.
- [x] `B-382` Add "Copy Share Link" toast feedback button inside `ArcadeCabinet.razor` (`/?arcade=<id>`).
- [x] `B-383` Add fullscreen theater toggle (`F`) inside `ArcadeCabinet.razor` hiding top chrome cleanly.
- [x] `B-384` Add compact `Random from Current Filter` button next to Surprise Me.
- [x] `B-385` Add global `/` search shortcut focus guard skipping active inputs/iframes safely.
- [x] `B-386` Add keyboard `J`/`K` navigation through filtered lobby cards.
- [x] `B-387` Add instant empty-state recovery links ("Did you mean...") when lobby search yields 0 matches.
- [x] `B-388` Add grouped shelf headers when viewing `All Games` sorted by shelf.
- [x] `B-389` Add dark/light Retro Tech OS accent theme presets (`Amber`, `Phosphor`, `Cobalt`, `Coral`).
- [x] `B-390` Add automatic system `prefers-color-scheme` sync option in Theme menu.
- [x] `B-391` Add sticky mobile shelf pill horizontal scroll fade masks for clear affordance.
- [x] `B-392` Add loading skeleton shimmer matching exact card aspect ratio (`640×400`).
- [x] `B-393` Add smooth `View Transitions` API crossfade when opening/closing `ArcadeCabinet` (graceful fallback).
- [x] `B-394` Add `CommandPalette` direct jump to specific `docs` actions (`Graphics`, `Help`, `Timeline`, `Map`, `Tv`).
- [x] `B-395` Add right-click context menu on lobby cards (`Open`, `Open in new tab`, `Pin`).
- [x] `B-396` Add unified "All Scores & Stats" drawer summary merging board wins and arcade high score count.
- [x] `B-397` Add search alias indexing (`crossword`→`logic`, `pinball`→`electromech`, `piano`→`theory`, `globe`→`atlas`, `solar`→`sky`, `morse`→`scripts`).
- [x] `B-398` Add `Ctrl+Shift+R` confirmation guard avoiding accidental loss during active match.
- [x] `B-399` Add mobile bottom-sheet variant for `CommandPalette` on `<640px` viewports.
- [x] `B-400` Add automated test verifying every single shelf chip count equals the rendered matching card count.

---

## 10. Accessibility, Audio, Performance & Mobile Touch (`B-401`–`B-440`)

- [x] `B-401` Add shared `audioBus.js` master gain node + soft compressor protecting ears across all 25 shelves.
- [x] `B-402` Add `aria-label` descriptions on interactive SVG/colour controls (including `color-clash` & `color-mix`).
- [x] `B-403` Add `role="status"` polite live announcements on score changes in all 27 standalone shelves (tested).
- [x] `B-404` Add visible 3px `:focus-visible` keyboard rings matching theme contrast across all standalone CSS files.
- [x] `B-405` Audit minimum 44×44px touch target sizes (`@media (pointer: coarse)`) across standalone mobile game buttons.
- [x] `B-406` Add optional vibration haptic feedback (`navigator.vibrate(12)`) helper (`window.bgHaptics.tap`).
- [x] `B-407` Add colorblind-safe shape/pattern indicators alongside color swatches in `hue-clash` & `colour-mix`.
- [x] `B-408` Verify WCAG AA (`≥4.5:1`) contrast across shelf accent badges (`tools/audit-contrast.mjs`).
- [x] `B-409` Add `prefers-reduced-transparency` solid fallback rules for modal backdrops.
- [x] `B-410` Add `skip-to-game` link at top of standalone shelf pages for keyboard/screen-reader users.
- [x] `B-411` Add responsive `clamp()` font scaling inside all standalone studio headers.
- [x] `B-412` Lazy-decode lobby card `.webp` images with `fetchpriority="low"` below the fold.
- [x] `B-413` Add explicit `width="640" height="400"` attributes on `.lobby-card-preview` images (zero CLS!).
- [x] `B-414` Add immutable 1-year `Cache-Control` tuning for `/lib/babylonjs/babylon.js` in `Program.cs`.
- [x] `B-415` Add `sw.js` stale-while-revalidate caching for standalone shelf JS/CSS/WebP assets (offline play!).
- [x] `B-416` Add offline indicator pill when service worker serves cached standalone game.
- [x] `B-417` Add "Install App" prompt card in Settings drawer when `beforeinstallprompt` fires.
- [x] `B-418` Add `touch-action: manipulation` on every arcade button eliminating 300ms mobile tap delay.
- [x] `B-419` Add overscroll-behavior containment on modals & drawers preventing accidental pull-to-refresh.
- [x] `B-420` Add safe-area inset padding (`env(safe-area-inset-bottom)`) on standalone mobile controls.
- [x] `B-421` Add landscape tablet dual-column layout for standalone games (`@media (min-width: 900px) and (orientation: landscape)`).
- [x] `B-422` Add automated Playwright check auditing zero horizontal overflow (`scrollWidth <= innerWidth`) across all 27 shelves on `375×812`.
- [x] `B-423` Add automated accessibility landmark/lang/charset/viewport audit script (`tools/audit-a11y.mjs`).
- [x] `B-424` Add `content-visibility: auto` on off-screen `.lobby-card-wrap` rows for instant lobby scrolling at 383+ cards!
- [x] `B-425` Add virtualized/chunked rendering note/guard readiness at 500+ cards (440 cards today with `content-visibility: auto`).
- [x] `B-426` Add `requestIdleCallback` prefetch of `/api/arcade-guides` index on lobby idle.
- [x] `B-427` Add audio unlock helper on first user gesture fixing iOS Safari Web Audio silence.
- [x] `B-428` Add visual sound-level indicator dot next to Sound button during audio playback.
- [x] `B-429` Add dyslexic-friendly sans/mono spacing toggle in Settings drawer.
- [x] `B-430` Add font-size scale slider (`90%`–`125%`) for cozy tablet/TV reading.
- [x] `B-431` Add auto-suspend/resume on tab blur inside `audioBus.js`.
- [x] `B-432` Add zero-error recovery wrapper around `localStorage` quota exceptions in `scores.js`.
- [x] `B-433` Verify `Backup & Restore Progress` export/import covers all `bg_*` standalone shelf high scores (`backup.js`).
- [x] `B-434` Add `aria-pressed` state verification test across every Mode A / Mode B toggle.
- [x] `B-435` Add `lang` attribute consistency & UTF-8 charset verification check across all 27 shelves.
- [x] `B-436` Add crisp SVG favicon badge dynamically reflecting active Retro Tech OS accent colour.
- [x] `B-437` Add WebGL context-loss recovery toast notice in `em3d-utils.js`.
- [x] `B-438` Add frame-rate cap toggle (`30 FPS Eco` / `60 FPS`) in Settings drawer (`window.bgPrefs.ecoFps`).
- [x] `B-439` Add memory telemetry probe in `window.bgBoard3dCaps` showing active Babylon textures/meshes.
- [x] `B-440` Add automated test ensuring every CSS file under `wwwroot/` contains a `prefers-reduced-motion` guard.

---

## 11. AI Opponents, Rules Fidelity & Classic Variants (`B-441`–`B-470`)

- [x] `B-441` Continue `#48`: explore suit-depth heuristics & tableau-emptying bonuses for four-suit Spider Medium AI (tested & rejected king/+12+run/+22 and empty/44; accepted Medium budget `600 → 900`: **54→64/400 wins**, **516→588 runs cleared**).
- [ ] `B-442` Add paired 1,000-deal deterministic benchmark harness script in `tools/`.
- [ ] `B-443` Add AI difficulty calibration report comparing Easy/Medium/Hard win rates in `cvc-check.yml`.
- [ ] `B-444` Add Daily Puzzle seed rotation option for `sudoku`, `lights-out`, `tangram-fit`, and `hex-mosaic`.
- [ ] `B-445` Add local streak counter for consecutive daily standalone puzzles solved.
- [ ] `B-446` Add local 2-player pass-and-play turn banner on `chess-tempo` and `quilt-block`.
- [ ] `B-447` Add optional bot opponent mode to `paper-soccer` and `whitewash-towers`.
- [ ] `B-448` Add hint solver button to `fifteen-puzzle` using Manhattan distance step guidance.
- [ ] `B-449` Add hint solver button to `lights-out` using GF(2) row-chasing hint highlight.
- [ ] `B-450` Add hint solver button to `hanoi-tower` showing optimal next disk move.
- [ ] `B-451` Add optimal minimum-move badge comparison on `hex-mosaic` and `pentomino-pack`.
- [ ] `B-452` Add timed blitz mode (`Mode C` optional) on flagship quiz shelves (`atlas`, `scripts`, `sky`, `clocks`).
- [ ] `B-453` Add adaptive spaced-repetition weighting inside quiz games (re-ask missed flags/intervals/glyphs!).
- [ ] `B-454` Add move undo button (`Z`) inside `tangram-fit`, `pentomino-pack`, `hex-mosaic`, and `quilt-block`.
- [ ] `B-455` Add board rotation / flip perspective toggle in `quilt-block` and `pentomino-pack`.
- [ ] `B-456` Add custom pattern creator saving shareable URL hash codes for `pixel-mosaic` & `lite-pegs`.
- [ ] `B-457` Add custom drum-beat shareable URL hash codes for `pocket-drum`.
- [ ] `B-458` Add metronome time-signature selector (`2/4`, `3/4`, `4/4`, `5/4`, `7/8`) in `metronome-beat`.
- [ ] `B-459` Add historical alternate clock scales (24-hour dial, French Revolutionary decimal clock note) in `analog-read`.
- [ ] `B-460` Add customizable BPM training ramp in `tempo-match`.
- [ ] `B-461` Add harmonic/melodic toggle for `interval-ear` ascending, descending, and simultaneous playback.
- [ ] `B-462` Add bass-clef & alto-clef modes in `clef-reader`.
- [ ] `B-463` Add minor/augmented/sus4/maj7 chord packs in `chord-spell`.
- [ ] `B-464` Add full-scale C/G/F/D/Bb major & minor modes in `scale-builder`.
- [ ] `B-465` Add southern hemisphere constellations (Crux, Carina, Centaurus) to `star-finder`.
- [ ] `B-466` Add custom city input lookup inside `latitude-dial` & `time-zones`.
- [ ] `B-467` Add World War / maritime history flag era filter inside `signal-flags`.
- [ ] `B-468` Add real ICAO phonetic spelling readout option in `teletype-race`.
- [ ] `B-469` Add interactive replay scrub slider for completed 2-player parlour matches.
- [ ] `B-470` Add deterministic seed parameter (`?seed=1234`) support across standalone puzzle shelves.

---

## 12. CI/CD Speed, Cost Optimization & Operations (`B-471`–`B-520`)

- [x] `B-471` Add path-based `changes` job to `.github/workflows/ci.yml` skipping ~33m of smoke+deploy on pure docs pushes.
- [x] `B-472` Add `actions/cache@v5` NuGet package caching across all CI jobs (`build-and-test`, `smoke`, `deploy`).
- [x] `B-473` Eliminate 2× duplicate non-sharded Playwright smoke runs on shards `1` and `2` in `ci.yml`.
- [x] `B-474` Replace fixed `900ms` embed waits in `BoardSmokeTests.cs` with `WaitForFunctionAsync` polling.
- [x] `B-475` Record baseline & optimization report in `docs/ci-optimization.md`.
- [ ] `B-476` Share compiled `Release` build artifacts between `build-and-test` and `smoke` shards to remove 3× duplicate Release builds.
- [ ] `B-477` Convert `BoardSmokeTests` repeated browser launches into a shared Playwright `IClassFixture` (one browser launch per shard!).
- [ ] `B-478` Convert `BoardSmokeTests` repeated `WebApplicationFactory<Program>` starts into a shared fixture (one server per shard!).
- [ ] `B-479` Add `packages.lock.json` lockfile enabling deterministic restore & built-in `setup-dotnet` caching.
- [ ] `B-480` Add Azure Container Registry / GHCR BuildKit layer caching for `Deploy to Azure` image publishes.
- [ ] `B-481` Add PR delta smoke filter running full 176-game matrix on `main` pushes & nightly cron only.
- [x] `B-482` Add `timeout-minutes` tightening (`12m` build, `14m` smoke, `12m` deploy) preventing runaway billed minutes on hangs.
- [x] `B-483` Add weekly scheduled cleanup workflow pruning stale unreferenced GHCR container tags (`.github/workflows/ghcr-cleanup.yml`).
- [x] `B-484` Add JS/CSS asset size budget check (`tools/audit-asset-budget.mjs`).
- [x] `B-485` Add preview `.webp` size budget check (`<120 KB` each) inside `HandheldCatalogTests`.
- [x] `B-486` Add automated link-checker script validating internal markdown links in `docs/` & `README.md` (`tools/audit-md-links.mjs`).
- [x] `B-487` Add `changelog/*.md` format linter check in CI (already covered by `GameLobbyTests`).
- [x] `B-488` Add NuGet & GitHub Actions Dependabot weekly config (`.github/dependabot.yml`).
- [x] `B-489` Add `cvc-check.yml` timing summary table recording wall-clock & games per matchup.
- [x] `B-490` Add `smoke` failure artifact upload (`actions/upload-artifact@v5`) for instant visual CI debugging.
- [ ] `B-491` Add Playwright `video: 'retain-on-failure'` option inside `BoardSmokeTests` on CI only.
- [x] `B-492` Measure & document actual post-optimization billed runner minutes in `docs/ci-optimization.md` (`53172803639`).
- [ ] `B-493` Add `dotnet publish --no-restore` reuse in `deploy` step after NuGet cache warm-up.
- [x] `B-494` Add lightweight HTTP health check smoke probe against live Azure URL post-deploy checking `/health` JSON `totalGames`.
- [ ] `B-495` Add zero-downtime revision health wait before routing 100% Azure Container App traffic.
- [x] `B-496` Add strict Content-Security-Policy (CSP) report-only header in `Program.cs`.
- [ ] `B-497` Add Subresource Integrity / immutable cache version query strings for standalone ES modules.
- [x] `B-498` Add automated duplicate-id & orphaned-preview-file detector (`tools/audit-previews.mjs`).
- [x] `B-499` Add local one-command pre-push verifier script (`scripts/verify.ps1`).
- [x] `B-500` Add automated `README.md` / `App.razor` / `manifest.webmanifest` game-count drift unit test!
- [ ] `B-501` Add OpenGraph preview collage banner image (`1200×630`) showcasing board + retro + 3D games.
- [x] `B-502` Add `humans.txt` crediting historical game research traditions & open libraries.
- [x] `B-503` Add `/sitemap.xml` `<lastmod>` dates & priority weights for every standalone shelf.
- [x] `B-504` Add structured JSON logging option (`ASPNETCORE_ENVIRONMENT=Production`) in `Program.cs`.
- [x] `B-505` Add `/api/arcade-guides` index endpoint returning lightweight summary list for search tools.
- [x] `B-506` Add HTTP ETag / `304 Not Modified` caching on `/api/arcade-guides/{id}`.
- [x] `B-507` Add rate-limit header & abuse-guard documentation in `docs/architecture.md`.
- [x] `B-508` Add `docs/contributing-shelf.md` step-by-step developer guide for creating a new 5-game shelf in 10 minutes.
- [x] `B-509` Add automated standalone shelf generator script (`scripts/new-shelf.ps1`).
- [x] `B-510` Add `docs/playtest-sheet.md` expanded tasks covering 3D cabinet rotation & Command Palette `@shelf` discovery.
- [x] `B-511` Add privacy-friendly zero-cookie local session timer (`window.bgSessionTime`).
- [x] `B-512` Add `manifest.webmanifest` maskable icon safe-zone verification test.
- [x] `B-513` Add `apple-touch-startup-image` meta tags for smooth iOS home-screen launch.
- [x] `B-514` Add `robots.txt` sitemap declaration line pointing to live `/sitemap.xml`.
- [x] `B-515` Add `docs/3d-engine-evaluation.md` quarterly benchmark follow-up table template.
- [x] `B-516` Add `docs/changelog-archive.md` index grouping milestones cleanly by week.
- [x] `B-517` Add `security.txt` (`/.well-known/security.txt`) contact metadata.
- [x] `B-518` Add automated check ensuring `docs/backlog-500.md` keeps unique sequential `B-001`..`B-520` IDs.
- [x] `B-519` Add bare directory → `index.html` rewrite middleware in `Program.cs` so every `/<shelf>/`, `/micro8/`, `/textadv/`, and `/encyclopedia/` URL serves HTTP 200 cleanly.
- [x] `B-520` Add release tag automation note & Azure rollback runbook section to `docs/hosting.md`.

---

## 13. Platform Identity & Wing-First Homepage Redesign (`B-521`–`B-535`)

- [x] `B-521` Author platform redesign architecture proposal in `docs/platform-redesign-proposal.md` with Mermaid wireframe.
- [x] `B-522` Add `PlatformWings` grouping model & `IsFull3D` / `HasShell3D` / `Wing` properties to `HandheldCatalog.cs`.
- [x] `B-523` Replace cramped 26-code `SYSTEM DECK` counter grid in `GameLobby.razor` with 6 tactile Curated Wing Showcase Tiles.
- [x] `B-524` Add Quick Lens filter pills (`All`, `Full 3D`, `2-Player`, `Discovery Labs`) above the unified lobby card grid.
- [x] `B-525` Collapse the 25 individual shelf chips into a tidy `<details>` drawer so first game cards appear right above the fold.
- [x] `B-526` Add `@3d`, `@duel`, and `@labs` magic prefix filters to `CommandPalette.razor`.
- [x] `B-527` Unify `HelpDialog.razor` sidebar search to include all 207 standalone games with Rules, History, Tutorial, and `▶ Play` action.
- [x] `B-528` Add `width="640" height="400"` on `.lobby-card-preview` (`B-413`) and `content-visibility: auto` on `.lobby-card-wrap` (`B-424`).
- [x] `B-529` Refresh Spotlight rotation in `GameLobby.razor` to showcase 3D Orrery, Cuneiform Tablet, Claw Crane, Vectrex, and Chess.
- [x] `B-530` Consolidate duplicated shelf metadata switches across `HandheldCatalog.cs`, `ArcadeCabinet.razor`, and `GameLobby.razor` into one `ShelfCatalog` registry.
- [x] `B-531` Add bookmarkable URL query sync (`?wing=labs&q=sun`) for lobby filters.
- [x] `B-532` Extend `Favourites` and `Recent` rows in `GameLobby.razor` to support standalone games alongside board games.
- [x] `B-533` Add "On This Day in Game History" dynamic card pulling from verified `ArcadeGuideCatalog` & `GameOrigins` years.
- [x] `B-534` Add desktop hover preview popover summarizing year, maker, 3D status, and player count.
- [x] `B-535` Add `docs/platform-redesign-proposal.md` user playtest checklist items comparing discovery time before vs after Wings.

---

## 14. 8-Bit Home Microcomputer History Museum & Original Games (`B-536`–`B-571`)

Every title is **100% original open-source code, name, art, and sound** inspired solely by the era's genre mechanics — zero copyrighted ROMs, characters, or trademarks.

- [x] `B-536` Build `/micro8/` interactive 8-Bit Computer History Museum hub (`index.html`, `micro8.css`, `main.js`, `systems.js`).
- [x] `B-537` Build rotatable 3D Babylon.js PBR **BBC Micro Model B (1981)** with red function keys & matching monitor (`micro3d.js`).
- [x] `B-538` Build rotatable 3D Babylon.js PBR **Oric Atmos (1984)** crimson-and-black wedge (`micro3d.js`).
- [x] `B-539` Build rotatable 3D Babylon.js PBR **ZX Spectrum 48K (1982)** charcoal wedge with rainbow corner slash & rubber keys (`micro3d.js`).
- [x] `B-540` Build rotatable 3D Babylon.js PBR **Atari 800XL (1983)** cream/espresso ribbed wedge & silver console keys (`micro3d.js`).
- [x] `B-541` Build rotatable 3D Babylon.js PBR **Commodore 64 (1982)** breadbin & matching 1702 CRT + **Amstrad CPC 464 (1984)** built-in tape deck & RGB keys (`micro3d.js`).

*BBC Micro (1981) — 5 Original Open-Source Games*
- [x] `B-542` `star-courier` — Wireframe vector docking & asteroid lane dodge (flagship playable!).
- [x] `B-543` `acorn-chasm` — Side-scrolling cavern lander with fuel pods.
- [x] `B-544` `teletext-quiz` — Mode-7 blocky teletext trivia speed round.
- [x] `B-545` `owl-cipher` — Educational BASIC loop debugging mini-puzzle.
- [x] `B-546` `vectra-pod` — Dual-axis thruster pickup across low-gravity stations.

*Oric Atmos (1984) — 5 Original Open-Source Games*
- [x] `B-547` `canyon-glider` — Rhythmic horizontal cave-gap flyer dodging stalactites (flagship playable!).
- [x] `B-548` `redline-drift` — Top-down angular checkpoint racer.
- [x] `B-549` `lantern-vault` — Single-screen key & switch castle puzzle.
- [x] `B-550` `atmos-echo` — AY-3-8912 three-channel chord memory trainer.
- [x] `B-551` `spire-jump` — Vertical stepping-platform climb.

*ZX Spectrum 48K (1982) — 5 Original Open-Source Games*
- [x] `B-552` `lamp-runner` — Bright 8-colour attribute-cell cavern lamp collector (flagship playable!).
- [x] `B-553` `jet-packyard` — Fuel-cell rocket pad assembly shooter.
- [x] `B-554` `clash-match` — Isometric room key & trap avoidance puzzle.
- [x] `B-555` `byte-maze` — Colour-clash corridor chaser.
- [x] `B-556` `chalk-knight` — Bouncing geometric tile jumper.

*Atari 800XL (1983) — 5 Original Open-Source Games*
- [x] `B-557` `ore-burrow` — Colourful boulder-dodging dirt digger (flagship playable!).
- [x] `B-558` `canyon-wing` — Scrolling valley river rescue flyer.
- [x] `B-559` `star-ridge` — Horizon-tilting vector trench dodge.
- [x] `B-560` `pokey-drop` — Four-voice synthesized falling-block catch.
- [x] `B-561` `mesa-rescue` — Hovercraft terrain landing under gusting wind.

*Commodore 64 (1982) — 5 Original Open-Source Games*
- [x] `B-562` `sky-bastion` — Horizontal scrolling defense turret with warm synth pulse (flagship playable!).
- [x] `B-563` `sid-runner` — Multi-lane raster-bar rhythm dodger.
- [x] `B-564` `reef-patrol` — Sprite-layered submarine depth-charge runner.
- [x] `B-565` `breadbin-maze` — Flip-screen treasure mansion explorer.
- [x] `B-566` `synth-bounce` — Physics paddle orb splitter with arpeggio hits.

*Amstrad CPC 464 (1984) — 5 Original Open-Source Games*
- [x] `B-567` `chalk-trail` — Crisp Mode-1 four-colour grid painter outrunning chasers (flagship playable!).
- [x] `B-568` `tape-sprint` — Cassette load-time timing mini-game.
- [x] `B-569` `harbour-dash` — Crane-stacking crate drop puzzle.
- [x] `B-570` `green-phosphor` — GT65 monochrome radar submarine hunt.
- [x] `B-571` `crate-lift` — Warehouse push-box Sokoban rooms.

---

## 15. Text Adventure & Interactive Fiction History Archive (`B-572`–`B-579`)

Original homage text adventures celebrating every classic era & platform lineage (1976–1986+) with zero copied prose, characters, or trademarks.

- [x] `B-572` Build reusable verb-noun interactive fiction parser engine (`wwwroot/textadv/parser.js`) with auto-map & quick-action chips.
- [x] `B-573` Build `/textadv/` hub with P31 green / P39 amber / paper CRT toggle + release year & multi-platform history panel.
- [x] `B-574` Build `lantern-hollow` — homage to 1976 mainframe cave-crawl adventures (PDP-10 / VAX / CP/M / Apple II / C64 / BBC Micro).
- [x] `B-575` Build `brass-postbox` — homage to 1977–1980 Z-machine subterranean treasury era (Apple II / C64 / Atari 8-bit / DOS / Spectrum).
- [x] `B-576` Build `abbey-bells` — homage to 1982 mystery & clue-gathering interactive fiction (multi-platform Z-machine).
- [x] `B-577` Build `orbital-parcel` — homage to 1984 absurd sci-fi comedy parser adventures (C64 / Apple II / Amiga / ST / DOS / Spectrum).
- [x] `B-578` Build `glass-bog` — homage to 1982–1984 illustrated British 8-bit adventures (Spectrum / BBC / C64 / Oric / CPC).
- [x] `B-579` Build `station-signal` — homage to 1985–1987 noir atmospheric thriller adventures (Apple II / C64 / CPC / ST / Amiga / DOS).

---

## 16. Research Encyclopedia & Playable History Museum (`B-580`–`B-591`)

Turns the platform into a cited research destination linking scholarly genre histories, diagrams, timelines, and live playable titles.

- [x] `B-580` Build `/encyclopedia/` interactive museum reader with warm Manuscript / Dark Gallery theme toggle and live search.
- [x] `B-581` Author `ancient-board` monograph (3100 BCE – 1500 CE) with SVG lineage tree & Murray/Bell/Finkel citations.
- [x] `B-582` Author `cards-and-trick` monograph (900 CE – present) with Parlett/Dummett citations & deck evolution diagram.
- [x] `B-583` Author `parlour-dexterity` monograph (1600 – 1950) with SVG table anatomy diagram & citations.
- [x] `B-584` Author `electromechanical` monograph (1931 – 1978) with coil/reel architecture SVG & citations.
- [x] `B-585` Author `lcd-handhelds` monograph (1976 – 1991) with LCD/VFD layer cross-section SVG & citations.
- [x] `B-586` Author `vector-crt` monograph (1979 – 1984) with Vector vs Raster beam SVG diagram & citations.
- [x] `B-587` Author `micro-8bit` monograph (1977 – 1990) comparing BBC, Oric, Spectrum, 800XL, C64 & CPC 464 specs & citations.
- [x] `B-588` Author `text-adventures` monograph (1976 – 1987) with Z-machine / parser pipeline SVG & Montfort/Maher citations.
- [x] `B-589` Author `scientific-toys` monograph (1500 BCE – 1900) linking Horology, Astronomy, Nav, Music & Science citations.
- [x] `B-590` Author `paper-and-logic` monograph (1796 – present) with dissection/polyomino SVG & Golomb/Froebel citations.
- [x] `B-591` Link `/encyclopedia/` from Lobby left rail, mobile thumb bar, Bento modes, Command Palette, sitemap & PWA manifest.
