// Babylon.js board renderer for the Blazor GameBoard component.
//
// Blazor owns the rules and state; every render it sends a JSON snapshot (BoardSceneState).
// This module diffs consecutive snapshots to animate moves, captures, drops and flips,
// and reports cell clicks / hovers back through a DotNetObjectReference.

import { loadBabylon } from './babylonLoader.js';
import { MaterialLibrary, normaliseHex, pieceMaterials } from './materials.js';
import { PieceFactory } from './pieces.js';
import { buildBoard, backgammonCell, mancalaLayout, LUDO, PACHISI, UR, SENET, GOOSE, LANDLORD, RAINBOW, KNOCK, SURA, SL_START, SL_LADDERS, SL_SNAKES, slSquare, slXZ, slDestination, slSnakePath, ULTIMATE, carromOffset, TOWER, FEATHERS, ROAD } from './boards.js';
import { CARROM, replay as carromReplay } from './carromPhysics.js';
import { buildBackdrop } from './backdrops.js';
import { Tweens, ease } from './tween.js';
import { MOVEMENT_GAMES, STONE_GAMES, CAPTURE_GAMES, PALETTES, COLOURS, PLACES } from './palette.js';
import { MODERN } from './modern/index.js';
import { turnToStoneMethods } from './turnToStone.js';
import { variantFor } from './pieceVariants.js';
import { qualityMethods } from './quality.js';
import { trayMethods } from './trays.js';
import { landingMethods } from './landing.js';
import { markerMethods } from './markers.js';
import { cameraMethods } from './camera.js';
import { autoQualityMethods } from './autoQuality.js';
import { detectCapabilities, formatCapabilitySummary, QUALITY_TIERS } from './capabilities.js';

// How syncCross reads each cross-shaped race board.
const LUDO_SYNC = {
    slots: 4, dice: LUDO.dice, marker: LUDO.roller, maxMove: 6, seats: LUDO.seats, cellAt: LUDO.cellAt,
    stepOf: (seat, cell) => LUDO.stepOf(seat, cell),
};
const KNOCK_SYNC = {
    ...LUDO_SYNC, dice: KNOCK.hand, marker: KNOCK.drawer, maxMove: 12,
    skip: new Set([KNOCK.pile, KNOCK.split, ...KNOCK.counts, ...KNOCK.played, ...KNOCK.hands.flat()]),
};
const PACHISI_SYNC = {
    slots: 8, dice: PACHISI.dice, marker: PACHISI.marker, maxMove: 25, seats: PACHISI.seats, cellAt: PACHISI.cellAt,
    stepOf: PACHISI.stepOf,
};

export function createBoardRenderer(canvas, domGrid, dotnet) {
    return new BoardRenderer(canvas, domGrid, dotnet);
}

/**
 * Renders one still of a board state on an off-screen canvas and returns it as a data URL, JPEG
 * unless `type` says otherwise (null if WebGL is unavailable). Used for the start screen's previews.
 */
export async function renderPreview(json, width = 480, height = 270, type = 'image/jpeg', quality = 0.82) {
    const B = await loadBabylon();
    if (!B || !B.Engine.isSupported()) return null;
    const canvas = document.createElement('canvas');
    canvas.width = width;
    canvas.height = height;
    canvas.style.cssText = `position:fixed;left:-10000px;top:0;width:${width}px;height:${height}px;pointer-events:none`;
    document.body.appendChild(canvas);
    const r = new BoardRenderer(canvas, null, null);
    r.preview = true;
    try {
        r.B = B;
        r.init();
        r.engine.stopRenderLoop();
        r.apply(JSON.parse(json));
        await new Promise(res => r.scene.executeWhenReady(res));
        await new Promise(res => setTimeout(res, 150)); // backdrop pictures
        r.scene.render();
        return canvas.toDataURL(type, quality);
    } catch (err) {
        console.warn('[board3d] preview failed:', err);
        return null;
    } finally {
        r.dispose();
        canvas.remove();
    }
}

/**
 * A board seen straight on for printing: from above (or from the front, for upright boards like
 * Connect Four), with an orthographic camera, no backdrop, shadows or effects, on white. Returns a
 * PNG data URL about `size` pixels across, or null if WebGL is unavailable.
 */
export async function renderPrint(json, size = 1600) {
    const B = await loadBabylon();
    if (!B || !B.Engine.isSupported()) return null;
    const canvas = document.createElement('canvas');
    canvas.width = size;
    canvas.height = size;
    canvas.style.cssText = `position:fixed;left:-10000px;top:0;width:${size}px;height:${size}px;pointer-events:none`;
    document.body.appendChild(canvas);
    const r = new BoardRenderer(canvas, null, null);
    r.preview = true;
    try {
        r.B = B;
        r.init();
        r.engine.stopRenderLoop();
        const state = JSON.parse(json);
        state.graphics = { ...(state.graphics ?? {}), backgrounds: false, shadows: false, effects: false, animations: false };
        r.apply(state);
        await new Promise(res => r.scene.executeWhenReady(res));
        const box = r.boardBounds();
        if (!box) return null;

        // Fit the picture to the board: its width by its depth (or height, seen from the front).
        const vertical = !!(r.board.vertical || r.board.upright);
        const w = box.max.x - box.min.x;
        const h = vertical ? box.max.y - box.min.y : box.max.z - box.min.z;
        const aspect = Math.min(2, Math.max(0.5, h / w));
        canvas.width = size;
        canvas.height = Math.round(size * aspect);
        canvas.style.height = `${canvas.height}px`;
        r.engine.resize();

        const cam = r.camera;
        cam.lowerRadiusLimit = cam.upperRadiusLimit = null;
        cam.lowerBetaLimit = 0;
        cam.upperBetaLimit = Math.PI;
        cam.mode = B.Camera.ORTHOGRAPHIC_CAMERA;
        const halfW = (w / 2) * 1.04, halfH = halfW * aspect;
        cam.orthoLeft = -halfW;
        cam.orthoRight = halfW;
        cam.orthoTop = halfH;
        cam.orthoBottom = -halfH;
        cam.setTarget(box.center);
        cam.alpha = -Math.PI / 2;
        cam.beta = vertical ? Math.PI / 2 : 0.0001; // straight down (not quite 0: the camera's up would flip)
        cam.radius = 60;
        cam.minZ = 0.1;
        cam.maxZ = 500;
        r.scene.clearColor = new B.Color4(1, 1, 1, 1);
        r.scene.render();
        return canvas.toDataURL('image/png');
    } catch (err) {
        console.warn('[board3d] print picture failed:', err);
        return null;
    } finally {
        r.dispose();
        canvas.remove();
    }
}

/**
 * Draws the print picture straight into the <img> that `selector` finds (the picture is megabytes:
 * far too big to hand back to .NET). Returns whether it worked.
 */
export async function fillPrint(json, size, selector) {
    const url = await renderPrint(json, size);
    const img = document.querySelector(selector);
    if (!url || !img) return false;
    img.src = url;
    return true;
}

class BoardRenderer {
    constructor(canvas, domGrid, dotnet) {
        this.canvas = canvas;
        this.domGrid = domGrid;
        this.dotnet = dotnet;
        this.state = null;
        this.layoutKey = null;
        this.pieces = new Map();     // cell index → { owner, piece, variant, key, node, animating }
        this.effects = new Map();    // cell index → persistent particle system (Battleship fires)
        this.markers = [];           // { mesh, pulse }
        this.trayPieces = [];        // { owner, piece, node, pending } set out beside the board
        this.reflected = [];         // [mesh, original material, lacquered clone] while high quality is on
        this.ownedMaterials = [];    // per-update materials (heat labels) to dispose with markers
        this.hoverCell = -1;
        this.focusCell = -1;
        this.lastUpdate = 0;
        this.pace = 320;
        this.disposed = false;
    }

    // ── Blazor-facing API ───────────────────────────────────────────

    async start(json) {
        try {
            const B = await loadBabylon();
            if (this.disposed || !B || !B.Engine.isSupported()) return false;
            this.B = B;
            this.init();
            this.apply(JSON.parse(json));
            window.tttSound?.setBoardSounds(true);
            return true;
        } catch (err) {
            console.warn('[board3d] 3D board unavailable, using DOM board instead:', err);
            this.dispose();
            return false;
        }
    }

    update(json) {
        if (!this.scene || this.disposed) return;
        try {
            this.apply(JSON.parse(json));
        } catch (err) {
            console.error('[board3d] update failed', err);
        }
    }

    dispose() {
        this.disposed = true;
        if (!this.preview) {
            window.tttSound?.setBoardSounds(false);
            window.bgAmbience?.stop();
            window.bgMusic?.stop();
        }
        this.resizeObserver?.disconnect();
        this.canvas.removeEventListener('pointerleave', this.onLeave);
        this.domGrid?.removeEventListener('focusin', this.onFocusIn);
        this.domGrid?.removeEventListener('focusout', this.onFocusOut);
        if (this.engine) {
            this.engine.stopRenderLoop();
            this.disposeQuality?.();
            this.mats?.dispose();
            this.scene?.dispose();
            this.engine.dispose();
        }
        this.engine = this.scene = null;
    }

    // ── Setup ───────────────────────────────────────────────────────

    init() {
        const B = this.B;
        const engine = (this.engine = new B.Engine(this.canvas, true, { stencil: true, antialias: true, preserveDrawingBuffer: !!this.keepPixels }, true));
        this.caps = detectCapabilities(engine);
        if (typeof window !== 'undefined') window.bgBoard3dCaps = formatCapabilitySummary(this.caps);
        if (this.disposed) {
            engine.dispose();
            this.engine = null;
            return;
        }
        const scene = (this.scene = new B.Scene(engine));
        scene.clearColor = new B.Color4(0, 0, 0, 0); // let the page/card background show through
        scene.ambientColor = new B.Color3(0.25, 0.25, 0.28);
        this.mats = new MaterialLibrary(B, scene, { maxAnisotropy: this.caps.maxAnisotropy });
        this.tweens = new Tweens();

        const cam = (this.camera = new B.ArcRotateCamera('cam', -Math.PI / 2, 0.8, 14, B.Vector3.Zero(), scene));
        cam.attachControl(true);
        cam.inputs.removeByType('ArcRotateCameraMouseWheelInput'); // keep page scrolling usable
        cam.panningSensibility = 0;
        cam.lowerBetaLimit = 0.05;
        cam.upperBetaLimit = 1.5;
        cam.angularSensibilityX = 1800;
        cam.angularSensibilityY = 1800;
        cam.pinchPrecision = 60;
        cam.fov = 0.7;
        cam.minZ = 0.1;
        cam.maxZ = 2000;

        const hemi = (this.hemi = new B.HemisphericLight('hemi', new B.Vector3(0.2, 1, -0.3), scene));
        hemi.intensity = 0.55;
        hemi.groundColor = new B.Color3(0.18, 0.17, 0.2);
        hemi.specular = new B.Color3(0.08, 0.08, 0.08);
        const sun = (this.sun = new B.DirectionalLight('sun', new B.Vector3(-0.45, -1, 0.6), scene));
        sun.position = new B.Vector3(9, 18, -12);
        sun.intensity = 0.95;
        const rim = (this.rim = new B.DirectionalLight('rim', new B.Vector3(0.5, -0.6, -0.8), scene));
        rim.intensity = 0.22;

        const sg = (this.shadows = new B.ShadowGenerator(2048, sun));
        sg.usePercentageCloserFiltering = true;
        sg.filteringQuality = B.ShadowGenerator.QUALITY_MEDIUM;
        sg.bias = 0.002;
        sg.normalBias = 0.01;
        sg.setDarkness(0.3);

        // Only meshes that opt in (metadata.glow) contribute to bloom.
        this.glow = new B.GlowLayer('glow', scene, { blurKernelSize: 48 });
        this.glow.intensity = 0.75;
        this.glow.customEmissiveColorSelector = (mesh, _sub, _mat, result) => {
            const g = mesh.metadata?.glow;
            if (g) result.copyFrom(g); else result.set(0, 0, 0, 0);
        };
        this.highlight = new B.HighlightLayer('hl', scene);
        this.highlight.innerGlow = false;
        this.highlight.outerGlow = true;

        this.flare = this.makeFlareTexture();
        this.markerRoot = new B.TransformNode('markers', scene);
        this.trayRoot = new B.TransformNode('trays', scene);

        scene.onPointerObservable.add(pi => this.onPointer(pi));
        this.onLeave = () => this.setHover(-1);
        this.canvas.addEventListener('pointerleave', this.onLeave);

        this.onFocusIn = e => {
            const idx = parseInt(e.target?.dataset?.index ?? '', 10);
            this.focusCell = Number.isNaN(idx) ? -1 : idx;
            if (this.state) this.updateMarkers(this.state);
        };
        this.onFocusOut = () => {
            this.focusCell = -1;
            if (this.state) this.updateMarkers(this.state);
        };
        this.domGrid?.addEventListener('focusin', this.onFocusIn);
        this.domGrid?.addEventListener('focusout', this.onFocusOut);

        engine.runRenderLoop(() => {
            const dt = engine.getDeltaTime();
            this.tweens.tick(dt);
            this.backdrop?.tick(dt);
            if (this.state?.game === 'Timberstack') this.swayTower(dt);
            if (this.state?.game === 'TurnToStone') this.wiggleSnakes();
            this.pulseMarkers();
            scene.render();
            this.tickAutoQuality(dt);
        });
        this.resizeObserver = new ResizeObserver(() => {
            engine.resize();
            // A camera move still in flight (e.g. switching games, when the canvas also changes
            // shape) would land at a distance fitted for the old shape: re-aim it instead.
            if (this.cameraGoal) this.refitCameraGoal();
            else this.frameCamera(false, true);
        });
        this.resizeObserver.observe(this.canvas);
    }

    makeFlareTexture() {
        const B = this.B;
        const tex = new B.DynamicTexture('flare', 64, this.scene, false);
        const ctx = tex.getContext();
        const g = ctx.createRadialGradient(32, 32, 0, 32, 32, 32);
        g.addColorStop(0, 'rgba(255,255,255,1)');
        g.addColorStop(0.4, 'rgba(255,255,255,0.6)');
        g.addColorStop(1, 'rgba(255,255,255,0)');
        ctx.fillStyle = g;
        ctx.fillRect(0, 0, 64, 64);
        tex.hasAlpha = true;
        tex.update();
        return tex;
    }

    // ── State application ───────────────────────────────────────────

    apply(state) {
        const prev = this.state;
        this.state = state;
        this.gfx = { backgrounds: true, shadows: true, effects: true, animations: true, highQuality: false, traditionalStones: true,
            palette: 'standard', reduceMotion: false, autoQuality: true, quality: QUALITY_TIERS.AUTO, boardLook: '', pieceLook: '', place: '', ...(state.graphics ?? {}) };
        // Measure the frame rate afresh for each game (and when automatic quality is switched on).
        if (!prev || prev.game !== state.game || (this.gfx.autoQuality && !prev.graphics?.autoQuality)) this.resetAutoQuality();
        const matFlipped = this.syncTier();
        if (matFlipped) this.layoutKey = null;
        if (!this.preview && (!prev || prev.game !== state.game)) {
            window.tttSound?.setGame(state.game);
            window.bgMusic?.set(state.game); // the game's music (music.js has its own switch and follows Mute)
        }
        Object.assign(COLOURS, PALETTES[this.gfx.palette] ?? PALETTES.standard);
        if (this.gfx.reduceMotion) this.gfx.effects = false; // no drifting particles or bursts
        this.tweens.speed = this.gfx.reduceMotion ? 3 : 1;
        this.sun.shadowEnabled = this.gfx.shadows && this.activeTier !== QUALITY_TIERS.SIMPLE;
        this.clickable = new Set(state.clickable);
        const now = performance.now();
        // Fast CvC games get snappier animations so the board never lags the engine.
        this.pace = prev ? Math.max(90, Math.min(360, (now - this.lastUpdate) * 0.7)) : 360;
        this.lastUpdate = now;

        const key = [state.game, state.size, state.depth, state.perspective, this.smallCanvas(), // a phone's layout puts trays above and below
            state.depth > 1 && state.perspective ? state.spacing : '',
            normaliseHex(state.xColor), normaliseHex(state.oColor), state.players ?? 2, state.variant ?? 0, ['Dominoes', 'CrazyEights', 'GinRummy', 'Cribbage', 'Hearts', 'Whist', 'Spades', 'Baloot', 'Belot', 'Mahjong', 'Goofspiel', 'LiarsDice'].includes(state.game) || MODERN[state.game]?.seats ? state.viewer : '', (state.colours ?? []).slice(2).join(','),
            STONE_GAMES.has(state.game) ? this.gfx.traditionalStones : '',
            this.gfx.boardLook, this.gfx.pieceLook,
            state.game === 'UltimateTicTacToe' ? ULTIMATE.winners(state.owners ?? []).join('') : ''].join('|'); // won boards are drawn on the board

        if (key !== this.layoutKey) {
            const fresh = !prev || prev.game !== state.game || prev.size !== state.size || prev.depth !== state.depth;
            this.layoutKey = key;
            this.rebuildBoard(state);
            this.syncTrays(state, false);
            this.syncPieces(state, fresh ? 'dropAll' : 'instant');
            if (fresh) this.flyIn();
            else this.frameCamera(!!prev);
        } else {
            if (state.perspective && prev && (prev.rotationX !== state.rotationX || prev.rotationZ !== state.rotationZ)) {
                this.home = { ...this.home, ...this.board.camera, ...perspectiveAngles(state) };
                this.moveCamera(this.home, 250);
            }
            this.syncTrays(state, true);
            this.syncPieces(state, 'diff');
        }
        this.releaseTrayPieces();

        this.syncBackdrop(state);
        this.updateResult(prev, state);
        this.updateMarkers(state);
        this.syncQuality();
        if (this.hoverCell >= 0 || state.game === 'TurnToStone') this.updateHoverMesh();
        if (!this.gfx.animations) this.tweens.finishAll(); // every change lands instantly
    }

    syncBackdrop(state) {
        const switches = `${state.game}|${this.gfx.backgrounds}|${this.gfx.effects}|${this.gfx.place}`;
        if (!this.layoutChanged && this.backdropKey?.startsWith(switches + '|')) return;
        this.layoutChanged = false;
        const box = this.boardBounds();
        const size = box ? `${(box.max.x - box.min.x).toFixed(1)}x${(box.max.z - box.min.z).toFixed(1)}@${box.min.y.toFixed(2)}` : '';
        const key = `${switches}|${size}`;
        if (key === this.backdropKey) return; // e.g. a colour change: same game, same footprint
        this.backdropKey = key;
        this.backdrop?.dispose();
        this.backdrop = null;
        if (this.gfx.backgrounds) {
            if (box) {
                this.backdrop = buildBackdrop(this.B, this.scene, PLACES[this.gfx.place] ?? state.game, box, {
                    engine: this.engine, camera: this.camera, home: this.board.camera,
                    lights: { sun: this.sun, hemi: this.hemi }, effects: this.gfx.effects,
                });
            }
        }
        if (!this.backdrop) this.scene.clearColor = new this.B.Color4(0, 0, 0, 0); // let the page show through
        if (!this.preview) {
            // The backdrop's soundscape plays with it (ambience.js has its own switch and follows Mute).
            if (this.backdrop) window.bgAmbience?.set(state.game); else window.bgAmbience?.stop();
        }
    }

    rebuildBoard(state) {
        const B = this.B;
        this.clearPieces();
        this.clearEffects();
        this.clearTrays();
        this.board?.root.dispose(false, false);
        this.factory?.dispose();
        this.hoverMesh?.dispose();
        this.hoverCell = -1;

        this.factory = new PieceFactory(B, this.scene, pieceMaterials(this.mats, this.gfx.pieceLook, [state.xColor, state.oColor, ...(state.colours ?? [])]), { xColor: state.xColor, oColor: state.oColor, all: state.colours }, { traditionalStones: this.gfx.traditionalStones });
        this.mats.boardLook = this.gfx.boardLook;
        this.board = buildBoard(B, this.scene, this.mats, { ...state, compact: this.smallCanvas() });
        this.board.root.getChildMeshes().forEach(m => {
            if (m.name.startsWith('c4-rail') || m.name.startsWith('c4-foot') || m.name.startsWith('c4-bottom') || m.name === 'cb-shield') {
                this.shadows.addShadowCaster(m);
            }
        });

        this.trays = CAPTURE_GAMES.has(state.game) ? this.buildTrays() : null;

        this.layoutChanged = true; // board bounds may have changed: re-check the backdrop

        // Hover highlight: a translucent cell plate (or a column strip for Connect Four).
        const vertical = this.board.vertical;
        const hoverSize = this.board.hoverSize ?? 0.96; // Carrom's aim points are small
        this.hoverMesh = B.MeshBuilder.CreatePlane('hover', {
            width: hoverSize, height: vertical ? (this.board.rows ?? state.size) : hoverSize, sideOrientation: B.Mesh.DOUBLESIDE,
        }, this.scene);
        this.hoverMesh.material = this.mats.glow('#ffffff', 0.16);
        if (!vertical) this.hoverMesh.rotation.x = Math.PI / 2;
        this.hoverMesh.isPickable = false;
        this.hoverMesh.setEnabled(false);
    }

    cellPos(i) {
        const pos = this.board.cells.get(i).pos.clone();
        if (this.state?.game === 'Timberstack' && i < TOWER.levels * 3) {
            const lie = TOWER.lie(this.state.counts?.[i]);
            if (lie) { pos.x += lie.x; pos.z += lie.z; }
        }
        return pos;
    }

    // ── Pieces ──────────────────────────────────────────────────────

    desiredPieces(state) {
        const next = new Map();
        for (let i = 0; i < state.pieces.length; i++) {
            const piece = state.pieces[i];
            if (!piece || !this.board.cells.has(i)) continue;
            const owner = state.owners[i];
            const variant = variantFor(state, i, piece);
            next.set(i, { owner, piece, variant, key: `${owner}|${piece}|${variant}` });
        }
        if (state.game === 'Minesweeper') {
            // Every covered square is a raised tile: the rules leave it empty, so add it here.
            for (const i of this.board.cells.keys()) if (!state.pieces[i]) next.set(i, { owner: 0, piece: 'Cover', variant: '', key: '0|Cover|' });
        }
        if (state.game === 'SnakesAndLadders') {
            // Tokens not on any square wait on the start mat.
            let onBoard = 0;
            for (const n of state.counts ?? []) onBoard |= n;
            const waiting = ((1 << (state.players ?? 2)) - 1) & ~onBoard;
            if (waiting && this.board.cells.has(SL_START)) {
                const variant = `${waiting}|start`;
                next.set(SL_START, { owner: 1, piece: 'Pawn', variant, key: `1|Pawn|${variant}` });
            }
        }
        return next;
    }

    spawn(i, d) {
        const node = this.factory.create(this.state.game, d.piece, d.owner, d.variant);
        if (!node) return null;
        node.position.copyFrom(this.cellPos(i));
        node.metadata = { cell: i };
        if (this.state.game === 'TurnToStone') node.rotation.y = this.stoneFacing(i, d.piece);
        node.getChildMeshes().forEach(m => this.shadows.addShadowCaster(m));
        const entry = { ...d, node, animating: false };
        this.pieces.set(i, entry);
        return entry;
    }

    clearPieces() {
        this.tweens?.cancelOwner('piece', true);
        for (const e of this.pieces.values()) e.node.dispose(false, false);
        this.pieces.clear();
    }

    syncPieces(state, mode) {
        this.tweens.cancelOwner('piece', true);
        if (state.game === 'Carrom') this.placeCarromCells(state);
        if (state.game === 'SixFeathers') this.placeOwls(state);
        if (state.game === 'SwingsAndRoundabouts') this.placeCars(state);
        const next = this.desiredPieces(state);
        const before = this._ttsState;
        this._ttsState = state.game === 'TurnToStone' ? state : null;

        if (mode !== 'diff' && state.game === 'Timberstack') {
            this.tweens.cancelOwner('tower', false);
            this._tsLast = state.counts?.[TOWER.last] ?? 0;
            this._tsFallen = false;
        }
        if (mode !== 'diff') {
            this.clearPieces();
            let k = 0;
            for (const [i, d] of next) {
                const e = this.spawn(i, d);
                if (e && mode === 'dropAll') this.animateDrop(e, i, Math.min(k++ * 12, 600), true);
            }
            MODERN[state.game]?.place?.(this, state);
            if (state.game === 'SwingsAndRoundabouts') this.parkCars(state);
            if (state.game === 'Timberstack') this.turnBlocks(state);
            if (state.game === 'TurnToStone') this.placeSisters(state);
            if (state.game === 'Timberstack' && (state.counts?.[TOWER.fallen] ?? 0) > 0) this.collapseTower(state, false);
            this.refreshEffects(state);
            return;
        }

        if (MODERN[state.game]?.sync?.(this, state, next)) return;
        if (state.game === 'Timberstack') {
            this.syncTimberstack(state, next);
            return;
        }
        if (state.game === 'TurnToStone') {
            this.syncTurnToStone(state, next, before ?? state);
            return;
        }
        if (state.game === 'Mancala' || state.game === 'ToguzKorgool') {
            this.sowMancala(state, next);
            return;
        }
        if (state.game === 'Backgammon') {
            this.syncBackgammon(state, next);
            return;
        }
        if (state.game === 'SnakesAndLadders' || state.game === 'RainbowTrail') {
            this.syncRace(state, next);
            return;
        }
        if (state.game === 'Ur') {
            this.syncUr(state, next);
            return;
        }
        if (state.game === 'Carrom') {
            this.syncCarrom(state, next);
            return;
        }
        if (state.game === 'Goose') {
            this.syncGoose(state, next);
            return;
        }
        if (state.game === 'LandlordsGame') {
            this.syncLandlord(state, next);
            return;
        }
        if (state.game === 'SwingsAndRoundabouts') {
            this.syncRoad(state, next);
            return;
        }
        if (state.game === 'SixFeathers') {
            this.syncSixFeathers(state, next);
            return;
        }
        if (state.game === 'Senet') {
            this.syncSenet(state, next);
            return;
        }
        if (state.game === 'Surakarta' && this.syncSurakarta(state, next)) return;
        if (state.game === 'ShutTheBox') {
            // A roll: the dice change.
            const d = i => next.get(state.size + i)?.variant ?? '';
            if ([0, 1].some(i => d(i) && d(i) !== (this.pieces.get(state.size + i)?.variant ?? ''))) this.sfx('dice');
        }
        if (state.game === 'LiarsDice') {
            // A shake: dice change or appear under the cups.
            if ([...next.keys()].some(i => i >= 10 && i < 70 && i % 10 < 5 && next.get(i)?.key !== this.pieces.get(i)?.key && next.get(i))) this.sfx('dice');
        }
        if (state.game === 'Farkle') {
            // A roll: a die's face changes, or dice appear.
            if ([0, 1, 2, 3, 4, 5].some(i => (next.get(i)?.variant ?? '').split('|')[0] !== (this.pieces.get(i)?.variant ?? '').split('|')[0] && next.get(i))) this.sfx('dice');
        }
        if (state.game === 'Yacht') {
            // A roll: the cup's count of rolls goes up.
            const was = parseInt(this.pieces.get(5)?.variant, 10) || 0, now = parseInt(next.get(5)?.variant, 10) || 0;
            if (now > was) this.sfx('dice');
        }
        if (state.game === 'Ludo' || state.game === 'Pachisi' || state.game === 'Knockabout') {
            this.syncCross(state, next, state.game === 'Ludo' ? LUDO_SYNC : state.game === 'Knockabout' ? KNOCK_SYNC : PACHISI_SYNC);
            return;
        }

        const prev = this.pieces;
        const removed = [];
        const added = [];
        for (const i of new Set([...prev.keys(), ...next.keys()])) {
            const p = prev.get(i), n = next.get(i);
            if (p?.key === n?.key) continue;
            // Same piece, only its shape variant changed (Battleship hull ends): swap in place.
            if (p && n && p.owner === n.owner && p.piece === n.piece) {
                p.node.dispose(false, false);
                prev.delete(i);
                this.spawn(i, n);
                continue;
            }
            // Othello: same disc, new owner → flip.
            if (p && n && (state.game === 'Othello' || state.game === 'Outbreak') && p.piece === n.piece) {
                p.node.dispose(false, false);
                prev.delete(i);
                const e = this.spawn(i, n);
                if (e) this.animateFlip(e, i);
                continue;
            }
            if (p) removed.push(i);
            if (n) added.push(i);
        }

        const bulk = removed.length + added.length > 14;
        const matched = new Set();

        if (MOVEMENT_GAMES.has(state.game)) {
            const pickSource = (n, preferSamePiece) => removed.find(r => !matched.has(r)
                && prev.get(r).owner === n.owner
                && (!preferSamePiece || prev.get(r).piece === n.piece)
                && (!next.has(r) || next.get(r).owner !== n.owner));
            const moves = [];
            for (const a of added) {
                const n = next.get(a);
                const r = pickSource(n, true) ?? pickSource(n, false);
                if (r === undefined) continue;
                matched.add(r);
                moves.push([r, a, n]);
            }
            // Detach movers first so captures on their destination squares don't clobber them.
            const movers = moves.map(([r, a, n]) => {
                const e = prev.get(r);
                prev.delete(r);
                return [e, r, a, n];
            });
            for (const [, , a] of movers) added.splice(added.indexOf(a), 1);
            for (const r of removed) if (!matched.has(r) && prev.has(r)) this.animateCapture(prev.get(r), r, bulk);
            for (const r of removed) prev.delete(r);
            for (const [e, r, a, n] of movers) this.animateMove(e, r, a, n);
        } else {
            for (const r of removed) {
                const e = prev.get(r);
                prev.delete(r);
                this.animateCapture(e, r, bulk);
            }
        }

        let k = 0;
        for (const a of added) {
            const n = next.get(a);
            const e = this.spawn(a, n);
            if (!e) continue;
            this.animateDrop(e, a, bulk ? Math.min(k++ * 10, 400) : 0, bulk);
        }
        this.refreshEffects(state);
    }

    /**
     * Mancala: every changed pit is swapped for its new pile, with a pop that ripples around
     * the board in sowing order from the pit that was emptied. Captured pits shrink away.
     */
    sowMancala(state, next) {
        const prev = this.pieces;
        const { xStore, oStore, ring } = mancalaLayout(state.size);
        const changed = [];
        for (let i = 0; i < ring; i++) if (prev.get(i)?.key !== next.get(i)?.key) changed.push(i);
        if (!changed.length) return;
        const source = changed.find(i => prev.has(i) && !next.has(i) && i !== xStore && i !== oStore) ?? changed[0];
        const step = Math.min(110, this.pace * 0.3);
        for (const i of changed) {
            const old = prev.get(i);
            prev.delete(i);
            const n = next.get(i);
            if (old && !n) {
                this.animateCapture(old, i, true);
                if (i !== source) this.sfx('capture', 200);
                continue;
            }
            old?.node.dispose(false, false);
            if (!n) continue;
            const e = this.spawn(i, n);
            if (!e) continue;
            const songo = state.game === 'Mancala' && state.size === 5 && state.variant === 3; // sown the other way round
            const delay = ((songo ? source - i + ring : i - source + ring) % ring) * step;
            this.sfx('seed', delay);
            const node = e.node, base = node.scaling.clone();
            node.scaling.copyFrom(base.scale(0.6));
            e.animating = true;
            this.tweens.add({
                owner: 'piece', delay, duration: this.pace * 0.9, easing: ease.outBack,
                update: t => node.scaling.copyFrom(base.scale(0.6 + 0.4 * t)),
                done: () => { e.animating = false; node.scaling.copyFrom(base); },
            });
        }
    }

    /**
     * Backgammon: stacks are rebuilt in place, and a single checker flies from the stack that
     * shrank to the one that grew (plus a hit checker flying to the bar).
     */
    syncBackgammon(state, next) {
        const B = this.B;
        const prev = this.pieces;
        const before = new Map([...prev].map(([i, e]) => [i, { owner: e.owner, n: parseInt(e.variant, 10) || 0 }]));
        const changed = [];
        for (let i = 0; i <= 33; i++) if (prev.get(i)?.key !== next.get(i)?.key) changed.push(i);
        for (const i of changed) {
            prev.get(i)?.node.dispose(false, false);
            prev.delete(i);
            const n = next.get(i);
            if (n) this.spawn(i, n);
        }
        if (changed.includes(28)) this.sfx('dice');

        // Who moved what: a cell that lost one checker and a cell that gained one, same colour.
        const countOf = (i, map) => map.get(i)?.n ?? 0;
        const after = new Map([...next].map(([i, d]) => [i, { owner: d.owner, n: parseInt(d.variant, 10) || 0 }]));
        const lost = changed.filter(i => i < 28 && countOf(i, after) < countOf(i, before));
        const gained = changed.filter(i => i < 28 && countOf(i, after) > countOf(i, before));
        for (const src of lost) {
            const owner = before.get(src).owner;
            const dst = gained.find(g => after.get(g)?.owner === owner && g !== 24 && g !== 25)
                ?? gained.find(g => after.get(g)?.owner === owner);
            if (dst === undefined) continue;
            this.flyChecker(owner, src, dst);
            gained.splice(gained.indexOf(dst), 1);
        }
        for (const bar of gained.filter(g => g === 24 || g === 25)) this.sfx('capture', 120);
    }

    /**
     * Snakes and Ladders: squares whose tokens changed are rebuilt, and the token that moved hops
     * square by square to where it landed, then climbs the ladder or slides down the snake.
     * Rainbow Trail works the same way, stone by stone, with its cards in place of the die.
     */
    syncRace(state, next) {
        const trail = state.game === 'RainbowTrail';
        const prev = this.pieces;
        const maskOf = e => parseInt(e?.variant, 10) || 0;
        const before = new Map([...prev].map(([i, e]) => [i, maskOf(e)]));
        const changed = [];
        for (const i of new Set([...prev.keys(), ...next.keys()])) if (prev.get(i)?.key !== next.get(i)?.key) changed.push(i);

        let mover = 0, from = -1, to = -1;
        for (let p = 1; p <= 6 && !mover; p++) {
            const bit = 1 << (p - 1);
            const onPath = i => !trail || i <= RAINBOW.finish;
            const a = changed.find(i => onPath(i) && (before.get(i) ?? 0) & bit), b = changed.find(i => onPath(i) && maskOf(next.get(i)) & bit);
            if (a !== undefined && b !== undefined && a !== b) { mover = p; from = a; to = b; }
        }
        for (const i of changed) {
            prev.get(i)?.node.dispose(false, false);
            prev.delete(i);
            const n = next.get(i);
            if (n) this.spawn(i, n);
        }
        if (trail) {
            if (changed.includes(RAINBOW.lastCard) && next.get(RAINBOW.lastCard)) this.sfx('dice');
            if (mover) this.hopTrail(mover, from, to, (state.counts?.[RAINBOW.lastCard] ?? 0) - 1);
            return;
        }
        if (mover) this.sfx('dice');
        if (mover) this.hopToken(mover, from === SL_START ? 0 : slSquare(from), to === SL_START ? 0 : slSquare(to), to);
    }

    hopToken(player, start, end, endCell) {
        const B = this.B;
        const at = (sq, y = 0) => { const [x, z] = slXZ(sq); return new B.Vector3(x, y, z); };
        // Which square the die took it to (before any ladder or snake).
        let landed = end;
        for (let d = 1; d <= 6; d++) if (slDestination(start, d) === end && start + d <= 100) { landed = start + d; break; }
        const segments = [];
        if (landed > start && landed - start <= 6) {
            for (let s = start; s < landed; s++) segments.push({ pts: [at(s), at(s + 1)], hop: 0.45, dur: this.pace * 0.32 });
        } else {
            segments.push({ pts: [at(start), at(end)], hop: 0.8, dur: this.pace }); // undo, replays: just fly there
            landed = end;
        }
        if (SL_LADDERS[landed] === end) {
            segments.push({ pts: [at(landed, 0.12), at(end, 0.12)], hop: 0.15, dur: this.pace * 1.3, sfx: 'promote' });
        } else if (SL_SNAKES[landed] === end) {
            const path = slSnakePath(landed, end).map(([x, z]) => new B.Vector3(x, 0.18, z));
            segments.push({ pts: path, hop: 0, dur: this.pace * 1.6, sfx: 'capture' });
        }

        this.runToken(this.factory.create('SnakesAndLadders', 'Pawn', player, String(1 << (player - 1))), segments, endCell);
    }

    /** Rainbow Trail: hop stone by stone to the colour drawn, crawl through the log or hop the pond; landmark cards fly. */
    hopTrail(player, start, end, card) {
        const B = this.B;
        const at = (sq, y = 0.08) => { const [x, z] = RAINBOW.xz(sq); return new B.Vector3(x, y, z); };
        const landed = card >= 0 ? RAINBOW.landing(start, card) : -1;
        const shortcut = RAINBOW.shortcuts[landed];
        const segments = [];
        if (card >= 0 && card < 12 && landed > start && (landed === end || shortcut === end)) {
            for (let s = start; s < landed; s++) segments.push({ pts: [at(s), at(s + 1)], hop: 0.4, dur: this.pace * 0.22 });
            if (shortcut === end && landed === 4) {
                segments.push({ pts: [at(landed), at(landed, 0.17), at(end, 0.17), at(end)], hop: 0.05, dur: this.pace * 1.2, sfx: 'promote' });
            } else if (shortcut === end) {
                const a = at(landed), b = at(end);
                for (let k = 0; k < 4; k++) {
                    const u0 = k / 4, u1 = (k + 1) / 4;
                    segments.push({ pts: [B.Vector3.Lerp(a, b, u0), B.Vector3.Lerp(a, b, u1)], hop: 0.35, dur: this.pace * 0.3, sfx: k === 0 ? 'promote' : undefined });
                }
            }
        } else {
            segments.push({ pts: [at(start), at(end)], hop: 0.9, dur: this.pace * 1.1, sfx: card >= 12 ? 'promote' : undefined }); // landmark cards, undo, replays
        }
        this.runToken(this.factory.create('RainbowTrail', 'Pawn', player, String(1 << (player - 1))), segments, end);
    }

    /**
     * Surakarta: a capture flies the piece along its circuit, round the corner loops, onto the piece it
     * takes, which then goes to the tray. Returns false for anything else (steps), left to the usual diff.
     */
    /**
     * Timberstack: the pulled block slides out of the tower, rises over the top and is set down there;
     * when the tower falls, every block tumbles onto the table.
     */
    syncTimberstack(state, next) {
        const prev = this.pieces;
        const last = state.counts?.[TOWER.last] ?? 0;
        const fallen = (state.counts?.[TOWER.fallen] ?? 0) > 0;
        const pulled = last > 0 && last !== this._tsLast;
        this._tsLast = last;
        if (this._tsFallen && !fallen) {
            // A new game after a fall: stand every block back up.
            this.tweens.cancelOwner('tower', false);
            this._tsFallen = false;
            this.clearPieces();
        }
        for (const i of new Set([...prev.keys(), ...next.keys()])) {
            const p = prev.get(i), n = next.get(i);
            if (p && n && p.key === n.key) { if (!p.animating) p.node.position.copyFrom(this.cellPos(i)); continue; }
            if (p) { p.node.dispose(false, false); prev.delete(i); }
            if (n) this.spawn(i, n);
        }
        this.turnBlocks(state);
        const from = Math.floor(last / 1000) - 1, to = last % 1000 - 1;
        const e = pulled ? this.pieces.get(to) : null;
        const B = this.B;
        if (e && from >= 0 && this.gfx.animations) {
            const start = this.cellPos(from), end = this.cellPos(to);
            const fromX = TOWER.cellAlongX(from), toX = TOWER.cellAlongX(to);
            // Out of the tower towards the player (or the far side), or (from the table) straight up.
            const out = start.clone(), way = (state.counts?.[TOWER.way] ?? 0) > 0 ? -1 : 1;
            const lies = e.node.rotation.y; // turned a little, where blocks twist
            if (from === TOWER.hand) out.y += 0.35;
            else if (fromX) out.x += way * (TOWER.len + 0.3); else out.z -= way * (TOWER.len + 0.3);
            const high = to === TOWER.hand ? out.y + 0.3 : Math.max(start.y, end.y) + 0.9;
            const turn = fromX === toX ? 0 : (toX ? Math.PI / 2 : -Math.PI / 2);
            e.animating = true;
            e.node.position.copyFrom(start);
            e.node.rotation.y = turn;
            const pace = this.pace ?? 300;
            this.tweens.add({ owner: 'piece', duration: pace * 0.9, easing: ease.outCubic, update: t => { e.node.position.copyFrom(B.Vector3.Lerp(start, out, t)); } });
            this.tweens.add({
                owner: 'piece', delay: pace * 0.9, duration: pace * 1.4, easing: ease.inOutCubic,
                update: t => {
                    const p = B.Vector3.Lerp(out, end, t);
                    p.y = t < 0.5 ? out.y + (high - out.y) * Math.sin(Math.PI * t) : high + (end.y - high) * Math.pow((t - 0.5) * 2, 2);
                    e.node.position.copyFrom(p);
                    e.node.rotation.y = turn * (1 - t) + lies * t;
                },
                done: () => { e.node.position.copyFrom(end); e.node.rotation.y = lies; e.animating = false; if (!fallen) this.sfx('land'); },
            });
            // A shaky pull sets the tower trembling as the block comes out.
            if (to === TOWER.hand) this._tsWobble = { amp: Math.min(0.05, ((state.counts?.[TOWER.lastShake] ?? 1) - 1) / 1000 * 0.07), t: 0 };
            if (fallen) this.collapseTower(state, true, pace * 2.3);
        } else if (fallen && !this._tsFallen) {
            this.collapseTower(state, true);
        }
        this.refreshEffects(state);
    }

    /** Timberstack: turns each block as far as it has been twisted. */
    turnBlocks(state) {
        for (const [i, e] of this.pieces)
            if (i < TOWER.levels * 3 && !e.animating) e.node.rotation.y = TOWER.lie(state.counts?.[i])?.turn ?? 0;
    }

    /**
     * Timberstack, every frame: the tower leans towards the side its balance is weakest on, more the
     * less margin it has and the more it is swaying, and trembles for a moment after a shaky pull.
     */
    swayTower(dt) {
        const state = this.state;
        if (state?.game !== 'Timberstack' || this._tsFallen) { this._tsSwaying = false; return; }
        const c = state.counts ?? [];
        const margin = (c[TOWER.margin] ?? 1500) / 1000, shake = (c[TOWER.shake] ?? 0) / 1000;
        const dir = (c[TOWER.lean] ?? 0) - 1;
        const lean = this.gfx.reduceMotion ? 0 : Math.min(0.05, Math.max(0, 0.7 - margin) * 0.07 + shake * 0.03);
        const w = this._tsWobble;
        let wob = 0;
        if (w && !this.gfx.reduceMotion) {
            w.t += dt / 1000;
            wob = w.amp * Math.exp(-w.t / 0.9) * Math.sin(w.t * 11);
            if (w.t > 4) this._tsWobble = null;
        }
        const tilt = lean + wob;
        if (Math.abs(tilt) < 1e-4 && !this._tsSwaying) return;
        this._tsSwaying = Math.abs(tilt) >= 1e-4;
        const dx = dir === 0 ? 1 : dir === 1 ? -1 : 0, dz = dir === 2 ? 1 : dir === 3 ? -1 : 0;
        for (const [i, e] of this.pieces) {
            if (i >= 144 || e.animating) continue;
            const base = this.cellPos(i);
            const k = tilt * (base.y + TOWER.h / 2);
            e.node.position.set(base.x + dx * k, base.y, base.z + dz * k);
            e.node.rotation.z = -dx * tilt;
            e.node.rotation.x = dz * tilt;
        }
    }

    /** Timberstack: the tower topples away from the player who pulled, every block tumbling onto the table. */
    collapseTower(state, animate, delay = 0) {
        if (this._tsFallen && animate) return;
        this._tsFallen = true;
        const B = this.B;
        const last = state.counts?.[TOWER.last] ?? 0;
        let seed = last * 7919 + 17;
        const rand = () => { seed = (seed * 1103515245 + 12345) % 2147483648; return seed / 2147483648; };
        const dir = rand() * Math.PI * 2;
        const dx = Math.cos(dir), dz = Math.sin(dir);
        const entries = [...this.pieces.entries()].filter(([i]) => i < 144);
        let k = 0;
        for (const [i, e] of entries) {
            const start = this.cellPos(i);
            const level = Math.floor(i / 3);
            // Blocks from higher up land further out, but all on the table.
            const reach = Math.min(1.75, start.y * 0.42 + rand() * 0.5);
            let ex = start.x * 0.5 + dx * reach + (rand() - 0.5) * 0.7, ez = start.z * 0.5 + dz * reach + (rand() - 0.5) * 0.7;
            const r = Math.hypot(ex, ez);
            if (r > 1.95) { ex *= 1.95 / r; ez *= 1.95 / r; }
            const end = new B.Vector3(ex, (k++ % 4) * 0.004, ez);
            // Lying flat, turned any which way.
            const spin = (rand() - 0.5) * Math.PI * 1.6, roll = 0;
            e.animating = true;
            const tiltAxis = new B.Vector3(-dz, 0, dx);
            const finish = () => {
                e.node.position.copyFrom(end);
                e.node.rotationQuaternion = B.Quaternion.RotationAxis(B.Axis.Y, spin).multiply(B.Quaternion.RotationAxis(tiltAxis, roll));
            };
            if (!animate || !this.gfx.animations) { finish(); continue; }
            const t0 = delay + (TOWER.levels - level) * 6 + rand() * 80;
            const dur = 520 + Math.sqrt(start.y) * 260;
            this.tweens.add({
                owner: 'tower', delay: t0, duration: dur, easing: t => t,
                update: t => {
                    // Tip over first, then drop under gravity.
                    const fall = t * t;
                    e.node.position.set(start.x + (end.x - start.x) * t, start.y + (end.y - start.y) * fall, start.z + (end.z - start.z) * t);
                    e.node.rotationQuaternion = B.Quaternion.RotationAxis(B.Axis.Y, spin * t).multiply(B.Quaternion.RotationAxis(tiltAxis, (roll + 1.2) * Math.sin(Math.PI * t * 0.9) * (1 - t) + roll * t));
                },
                done: finish,
            });
        }
        if (animate && this.gfx.animations) this.tweens.add({ owner: 'tower', delay: delay + 120, duration: 1, update: () => {}, done: () => this.sfx('capture') });
    }

    /** Carrom: each coin's and the striker's cell sits where its count puts it, on the board or in a tray. */
    placeOwls(state) {
        for (let p = 1; p <= (state.players ?? 2); p++) {
            const c = this.board.cells.get(FEATHERS.owls + p - 1);
            if (c) c.pos = new this.B.Vector3(...FEATHERS.owlAt(state, p));
        }
    }

    /** Six Feathers: the owl that moved flies along the path to its space; one that won a feather hops for joy. */
    syncSixFeathers(state, next) {
        const prev = this.pieces, B = this.B;
        for (const i of new Set([...prev.keys(), ...next.keys()])) {
            const was = prev.get(i), n = next.get(i);
            const at = was?.node.position.clone();
            if (was?.key === n?.key) { // an owl making room for another
                if (was && i >= FEATHERS.owls) was.node.position.copyFrom(this.cellPos(i));
                continue;
            }
            was?.node.dispose(false, false);
            prev.delete(i);
            if (!n) continue;
            const e = this.spawn(i, n);
            if (!e) continue;
            if (i === FEATHERS.die) { this.sfx('dice'); continue; }
            if (!was || !at) continue;
            const [feathersWas, from] = was.variant.split('|').map(Number), [feathers, to] = n.variant.split('|').map(Number);
            const token = () => this.factory.create(state.game, 'Pawn', n.owner, n.variant);
            const end = this.cellPos(i);
            if (from !== to) {
                const way = FEATHERS.path(from, to) ?? [from, to];
                const pts = way.map(s => { const [x, z] = FEATHERS.xz(s); return new B.Vector3(x, 0.75, z); });
                pts[0] = at; pts[pts.length - 1] = end;
                this.runToken(token(), [{ pts, hop: 0.5, dur: Math.min(this.pace * 3.2, 140 + this.pace * 0.5 * way.length) }], i);
            } else if (feathers !== feathersWas) {
                this.runToken(token(), [{ pts: [end, end], hop: 0.9, dur: this.pace * 1.4, sfx: 'promote' }], i);
            }
        }
        this.refreshEffects(state);
    }

    placeCars(state) {
        for (let p = 1; p <= (state.players ?? 2); p++) {
            const c = this.board.cells.get(ROAD.carCell(p));
            if (c) c.pos = new this.B.Vector3(...ROAD.carAt(state, p));
        }
    }

    /** Swings and Roundabouts: every car on its space, facing along the road, and the arrow at its number. */
    parkCars(state) {
        for (let p = 1; p <= (state.players ?? 2); p++) {
            const e = this.pieces.get(ROAD.carCell(p));
            if (!e) continue;
            e.space = state.counts?.[ROAD.carCell(p)] ?? 0;
            e.node.position.copyFrom(this.cellPos(ROAD.carCell(p)));
            e.node.rotation.y = ROAD.heading(e.space);
        }
        const arrow = this.pieces.get(ROAD.spinner);
        if (arrow) arrow.node.rotation.y = ROAD.turn(state.counts?.[ROAD.spinner] ?? 0);
    }

    /** Swings and Roundabouts: the arrow whirls round to the number spun, then the car drives there along the road. */
    syncRoad(state, next) {
        const prev = this.pieces, B = this.B;
        let wait = 0;
        const arrow = prev.get(ROAD.spinner), spun = next.get(ROAD.spinner);
        if (arrow && spun && arrow.key !== spun.key) {
            Object.assign(arrow, spun);
            const start = arrow.node.rotation.y % (2 * Math.PI), end = ROAD.turn(+spun.variant) + 6 * Math.PI;
            wait = this.pace * 2;
            this.sfx('dice');
            this.tweens.add({ owner: 'piece', duration: wait, easing: ease.outCubic, update: t => { arrow.node.rotation.y = start + (end - start) * t; } });
        }
        for (let p = 1; p <= (state.players ?? 2); p++) {
            const i = ROAD.carCell(p), n = next.get(i), was = prev.get(i), to = state.counts?.[i] ?? 0;
            if (!n) continue;
            const from = was?.space ?? to, at = was?.node.position.clone(), facing = was?.node.rotation.y ?? ROAD.heading(to);
            let e = was;
            if (was?.key !== n.key) { // the family has grown
                was?.node.dispose(false, false);
                prev.delete(i);
                e = this.spawn(i, n);
            }
            const end = this.cellPos(i).clone();
            e.space = to;
            if (from === to || !at) { e.node.position.copyFrom(end); e.node.rotation.y = ROAD.heading(to); continue; }
            const way = ROAD.path(from, to);
            const pts = way.map(s => { const [x, z] = ROAD.xz(s); return new B.Vector3(x, 0.02, z); });
            pts[0] = at; pts[pts.length - 1] = end;
            e.node.position.copyFrom(at); e.node.rotation.y = facing;
            this.tweens.add({
                owner: 'piece', delay: wait, duration: Math.min(this.pace * 4, this.pace * (0.6 + 0.35 * way.length)), easing: ease.inOutCubic,
                update: t => {
                    const f = t * (pts.length - 1), k = Math.min(pts.length - 2, Math.floor(f)), a = pts[k], b = pts[k + 1];
                    e.node.position.copyFrom(B.Vector3.Lerp(a, b, f - k));
                    // Turn smoothly from this stretch's heading to the next one's.
                    const h0 = -Math.atan2(b.z - a.z, b.x - a.x), c = pts[Math.min(pts.length - 1, k + 2)], h1 = c === b ? h0 : -Math.atan2(c.z - b.z, c.x - b.x);
                    e.node.rotation.y = h0 + Math.atan2(Math.sin(h1 - h0), Math.cos(h1 - h0)) * (f - k);
                },
                done: () => { e.node.position.copyFrom(end); e.node.rotation.y = ROAD.heading(to); this.sfx('land'); },
            });
        }
        this.refreshEffects(state);
    }

    placeCarromCells(state) {
        const set = cell => {
            const c = this.board.cells.get(cell);
            if (!c) return;
            const o = carromOffset(state.counts[cell] ?? 0);
            c.pos = new this.B.Vector3(o.x, o.tray ? -0.2 : 0.002, o.z);
        };
        for (let k = 0; k < CARROM.coins; k++) set(CARROM.coinCell(k));
        set(CARROM.strikerCell);
    }

    /**
     * Carrom: keep each disc's piece and move it to its place; after a shot, replay it with the same
     * physics the server used (carromPhysics.js), so the coins slide, bounce and drop as they did.
     */
    syncCarrom(state, next) {
        const prev = this.pieces;
        const before = this._carromCounts;
        this._carromCounts = [...(state.counts ?? [])];
        for (const i of new Set([...prev.keys(), ...next.keys()])) {
            const p = prev.get(i), n = next.get(i);
            if (!n) { p.node.dispose(false, false); prev.delete(i); continue; }
            if (!p || p.owner !== n.owner || p.piece !== n.piece) {
                if (p) { p.node.dispose(false, false); prev.delete(i); }
                this.spawn(i, n);
                continue;
            }
            p.variant = n.variant; p.key = n.key;
            if (!this._carromMoving) p.node.position.copyFrom(this.cellPos(i));
        }
        const shot = state.counts?.[CARROM.shotCell] ?? 0;
        const played = before && shot === (before[CARROM.shotCell] ?? 0) + 1 && this.gfx.animations;
        const run = played ? carromReplay(before, state.counts) : null;
        if (run) {
            const { frames, cells } = run;
            const nodes = cells.map(c => this.pieces.get(c)?.node ?? null);
            const at = (k, f) => {
                const d = frames[f][k], node = nodes[k];
                if (!node) return;
                node.position.set(d.x / 100, d.live ? 0.002 : -0.25, d.y / 100);
            };
            this.tweens.cancelOwner('carrom', true);
            this._carromMoving = true;
            frames[0].forEach((_, k) => at(k, 0));
            const dropped = new Set();
            this.sfx('land');
            // Its own owner, so the next placing and aiming moves don't cut the replay short.
            this.tweens.add({
                owner: 'carrom', duration: frames.length * 16, easing: t => t,
                update: t => {
                    const f = Math.min(frames.length - 1, Math.floor(t * (frames.length - 1)));
                    frames[f].forEach((d, k) => {
                        at(k, f);
                        if (!d.live && !dropped.has(k)) { dropped.add(k); this.sfx('capture'); }
                    });
                },
                done: () => {
                    this._carromMoving = false;
                    for (const [i, e] of this.pieces) if (this.board.cells.has(i)) e.node.position.copyFrom(this.cellPos(i));
                },
            });
        }
        this.refreshEffects(state);
    }

    syncSurakarta(state, next) {
        const B = this.B;
        const prev = this.pieces;
        const changed = [...new Set([...prev.keys(), ...next.keys()])].filter(i => prev.get(i)?.key !== next.get(i)?.key);
        if (changed.length !== 2) return false;
        const from = changed.find(i => prev.has(i) && !next.has(i));
        const to = changed.find(i => prev.has(i) && next.has(i) && prev.get(i).owner !== next.get(i).owner && next.get(i).owner === prev.get(from ?? -1)?.owner);
        if (from === undefined || to === undefined) return false;
        const steps = SURA.route(i => prev.get(i)?.owner ?? 0, from, to);
        if (!steps) return false;

        // The path: straight along the lines, three-quarter circles round the loops.
        const lift = 0.06;
        const at = i => { const p = this.cellPos(i).clone(); p.y += lift; return p; };
        const pts = [at(from)];
        for (let k = 0; k < steps.length; k++) {
            const st = steps[k];
            if (st.p !== undefined) { pts.push(at(st.p)); continue; }
            const c = this.cellPos(st.loop), a = pts[pts.length - 1], b = at(steps[k + 1].p);
            const a0 = Math.atan2(a.z - c.z, a.x - c.x), a1 = Math.atan2(b.z - c.z, b.x - c.x);
            let d = a1 - a0;
            while (d <= -Math.PI) d += Math.PI * 2;
            while (d > Math.PI) d -= Math.PI * 2;
            const sweep = d - Math.sign(d) * Math.PI * 2;
            const r = Math.hypot(a.x - c.x, a.z - c.z);
            for (let t = 1; t <= 24; t++) pts.push(new B.Vector3(c.x + Math.cos(a0 + sweep * t / 24) * r, a.y, c.z + Math.sin(a0 + sweep * t / 24) * r));
        }

        const mover = prev.get(from), victim = prev.get(to);
        prev.delete(from); prev.delete(to);
        const token = this.factory.create(state.game, mover.piece, mover.owner, mover.variant);
        mover.node.dispose(false, false);
        this.spawn(to, next.get(to));
        // Keep the victim in place, beside the landing square's new piece, until the mover arrives.
        const length = pts.reduce((t, p, k) => k ? t + B.Vector3.Distance(pts[k - 1], p) : 0, 0);
        const total = this.runToken(token, [{ pts, hop: 0, dur: Math.min(this.pace * 2.6, this.pace * 0.18 * length), sfx: 'ride' }], to);
        this.tweens.add({ owner: 'piece', delay: Math.max(0, total - 40), duration: 1, update: () => {}, done: () => this.animateCapture(victim, to, false) });
        this.refreshEffects(state);
        return true;
    }

    /** Moves a stand-in token through hops and slides, hiding the destination's pieces until it arrives. */
    runToken(token, segments, endCell, delay = 0) {
        const B = this.B;
        if (!token || !segments.length) { token?.dispose(); return 0; }
        token.getChildMeshes().forEach(m => { m.isPickable = false; });
        token.position.copyFrom(segments[0].pts[0]);
        token.setEnabled(delay === 0);
        const target = this.pieces.get(endCell)?.node;
        target?.setEnabled(false);

        const total = segments.reduce((t, s) => t + s.dur, 0);
        const marks = [];
        segments.reduce((t, s) => { marks.push(t); return t + s.dur; }, 0);
        let current = -1;
        const point = (pts, u) => {
            const f = u * (pts.length - 1), k = Math.min(pts.length - 2, Math.floor(f));
            return B.Vector3.Lerp(pts[k], pts[k + 1], f - k);
        };
        this.tweens.add({
            owner: 'piece', duration: total, easing: ease.linear, delay,
            update: t => {
                token.setEnabled(true);
                const ms = t * total;
                let k = marks.length - 1;
                while (k > 0 && marks[k] > ms) k--;
                const seg = segments[k], u = Math.min(1, (ms - marks[k]) / seg.dur);
                if (k !== current) {
                    if (current >= 0 && segments[current].hop > 0.3) this.sfx('land');
                    current = k;
                    if (seg.sfx) this.sfx(seg.sfx);
                }
                const p = point(seg.pts, seg.hop ? ease.inOutCubic(u) : u);
                p.y += Math.sin(Math.PI * u) * seg.hop;
                token.position.copyFrom(p);
            },
            done: () => { token.dispose(); target?.setEnabled(true); this.sfx('land'); },
        });
        return total;
    }

    /**
     * Ludo and Pachisi: changed squares are rebuilt; the piece that moved hops along its route, and
     * any piece it knocked off flies back to its yard (or the Charkoni) once it lands.
     * <geo> describes the board: how a square's count splits into per-player digits (<slots>: one per
     * player, or two in Pachisi, going out and coming back), where routes run, and the die cells.
     */
    syncCross(state, next, geo) {
        const prev = this.pieces;
        const digits = e => { const d = []; for (let k = 0, c = parseInt(e?.variant, 10) || 0; k < geo.slots; k++, c = Math.floor(c / 5)) d.push(c % 5); return d; };
        const changed = [];
        for (const i of new Set([...prev.keys(), ...next.keys()])) if (prev.get(i)?.key !== next.get(i)?.key) changed.push(i);
        const tokenCells = changed.filter(i => i !== geo.dice && i !== geo.marker && !geo.skip?.has(i));
        const before = new Map(tokenCells.map(i => [i, digits(prev.get(i))]));
        const after = new Map(tokenCells.map(i => [i, digits(next.get(i))]));
        const rolled = changed.includes(geo.dice) && next.get(geo.dice);

        for (const i of changed) {
            prev.get(i)?.node.dispose(false, false);
            prev.delete(i);
            const n = next.get(i);
            if (n) this.spawn(i, n);
        }
        if (rolled) this.sfx('dice');

        const seats = geo.seats(state.players ?? 2);
        const perPlayer = geo.slots / 4;
        const flights = [];
        for (let p = 1; p <= seats.length; p++) {
            const slotsOf = [...Array(perPlayer).keys()].map(k => (p - 1) * perPlayer + k);
            const from = [], to = [];
            for (const i of tokenCells) for (const k of slotsOf) {
                const d = after.get(i)[k] - before.get(i)[k];
                for (let n = 0; n < -d; n++) from.push({ cell: i, ret: k % perPlayer === 1 });
                for (let n = 0; n < d; n++) to.push({ cell: i, ret: k % perPlayer === 1 });
            }
            for (const a of from) {
                const b = to.shift();
                if (b) flights.push({ p, a, b, seat: seats[p - 1] });
            }
        }
        const at = i => this.cellPos(i).clone();
        const stepOf = (seat, x) => geo.stepOf(seat, x.cell, x.ret);
        // The mover goes first; pieces it knocked off fly home once it lands.
        flights.sort((x, y) => (stepOf(x.seat, x.b) === -1) - (stepOf(y.seat, y.b) === -1));
        let moverTime = 0;
        for (const f of flights) {
            const s0 = stepOf(f.seat, f.a), s1 = stepOf(f.seat, f.b);
            const segments = [];
            if (s1 === -1) { // knocked back to the start
                segments.push({ pts: [at(f.a.cell), at(f.b.cell)], hop: 1.4, dur: this.pace * 1.6, sfx: 'capture' });
            } else if (s0 === -1) { // out onto the first square
                segments.push({ pts: [at(f.a.cell), at(f.b.cell)], hop: 0.9, dur: this.pace * 0.9 });
            } else if (s0 !== null && s1 !== null && s1 > s0 && s1 - s0 <= geo.maxMove) {
                const dur = Math.min(this.pace * 0.3, this.pace * 2.6 / (s1 - s0)); // long throws hop faster
                for (let s = s0; s < s1; s++) segments.push({ pts: [at(geo.cellAt(f.seat, s)), at(geo.cellAt(f.seat, s + 1))], hop: 0.45, dur });
            } else {
                segments.push({ pts: [at(f.a.cell), at(f.b.cell)], hop: 0.8, dur: this.pace }); // undo, replays
            }
            const knocked = s1 === -1 && s0 !== -1;
            const took = this.runToken(this.factory.create(state.game, 'Pawn', f.p, String(5 ** ((f.p - 1) * perPlayer))), segments, f.b.cell, knocked ? moverTime : 0);
            if (!knocked) moverTime = Math.max(moverTime, took);
        }
    }

    /**
     * Ur: changed squares and piles are rebuilt; the piece that moved hops square by square along its
     * route, and a piece it took flies back to its owner's dish once it lands.
     */
    syncUr(state, next) {
        const prev = this.pieces;
        const changed = [];
        for (const i of new Set([...prev.keys(), ...next.keys()])) if (prev.get(i)?.key !== next.get(i)?.key) changed.push(i);
        const held = (e, p) => e && e.owner === p ? parseInt(e.variant, 10) || 0 : 0;
        const delta = new Map();
        for (const p of [1, 2]) for (const i of changed) {
            if (i === UR.dice) continue;
            const d = held(next.get(i), p) - held(prev.get(i), p);
            if (d) delta.set(`${p}|${i}`, d);
        }
        const rolled = changed.includes(UR.dice) && next.get(UR.dice);
        for (const i of changed) {
            prev.get(i)?.node.dispose(false, false);
            prev.delete(i);
            const n = next.get(i);
            if (n) this.spawn(i, n);
        }
        if (rolled) this.sfx('dice');

        const at = i => this.cellPos(i).clone();
        let moverTime = 0;
        const flights = [];
        for (const p of [1, 2]) {
            const from = changed.find(i => (delta.get(`${p}|${i}`) ?? 0) < 0);
            const to = changed.find(i => (delta.get(`${p}|${i}`) ?? 0) > 0);
            if (from === undefined || to === undefined) continue;
            flights.push({ p, from, to, s0: UR.stepOf(p, from), s1: UR.stepOf(p, to) });
        }
        // The mover goes first; a piece sent back to its dish follows once the mover lands.
        flights.sort((a, b) => (a.s1 === 0) - (b.s1 === 0));
        for (const f of flights) {
            const segments = [];
            const back = f.s1 === 0 && f.s0 > 0;
            if (back) {
                segments.push({ pts: [at(f.from), at(f.to)], hop: 1.4, dur: this.pace * 1.6, sfx: 'capture' });
            } else if (f.s0 !== null && f.s1 !== null && f.s1 > f.s0 && f.s1 - f.s0 <= 4) {
                for (let s = f.s0; s < f.s1; s++) segments.push({ pts: [at(UR.cellAt(f.p, s)), at(UR.cellAt(f.p, s + 1))], hop: 0.45, dur: this.pace * 0.45 });
            } else {
                segments.push({ pts: [at(f.from), at(f.to)], hop: 0.8, dur: this.pace }); // undo, replays
            }
            const took = this.runToken(this.factory.create(state.game, 'Pawn', f.p, '1'), segments, f.to, back ? moverTime : 0);
            if (!back) moverTime = Math.max(moverTime, took);
        }
    }

    /**
     * Game of Goose: changed squares are rebuilt, and the token that moved walks its throw square by
     * square, flies on again from each goose, and jumps over the bridge, back from the maze or to
     * the start from death.
     */
    syncGoose(state, next) {
        const prev = this.pieces;
        const maskOf = e => parseInt(e?.variant, 10) || 0;
        const changed = [];
        for (const i of new Set([...prev.keys(), ...next.keys()])) if (prev.get(i)?.key !== next.get(i)?.key) changed.push(i);
        let mover = 0, from = -1, to = -1;
        for (let p = 1; p <= 6 && !mover; p++) {
            const bit = 1 << (p - 1);
            const a = changed.find(i => i !== GOOSE.dice && maskOf(prev.get(i)) & bit), b = changed.find(i => i !== GOOSE.dice && maskOf(next.get(i)) & bit);
            if (a !== undefined && b !== undefined && a !== b) { mover = p; from = a; to = b; }
        }
        const rolled = changed.includes(GOOSE.dice) && next.get(GOOSE.dice);
        for (const i of changed) {
            prev.get(i)?.node.dispose(false, false);
            prev.delete(i);
            const n = next.get(i);
            if (n) this.spawn(i, n);
        }
        if (rolled) this.sfx('dice');
        if (!mover) return;

        const at = s => this.cellPos(GOOSE.cellOf(s)).clone();
        const s0 = GOOSE.squareAt(from), s1 = GOOSE.squareAt(to);
        const n = state.counts[GOOSE.dice] ?? 0;
        const stages = rolled ? GOOSE.journey(s0, Math.floor(n / 10), n % 10) : [];
        const segments = [];
        if (stages.length && stages[stages.length - 1].to === s1) {
            let here = s0;
            for (const st of stages) {
                if (st.jump) {
                    segments.push({ pts: [at(here), at(st.to)], hop: 1.1, dur: this.pace * 1.4, sfx: st.jump === 'death' ? 'capture' : 'promote' });
                } else {
                    const dur = Math.min(this.pace * 0.3, this.pace * 2.4 / st.walk.length);
                    st.walk.forEach((s, k) => segments.push({ pts: [at(k ? st.walk[k - 1] : here), at(s)], hop: 0.45, dur }));
                    if (GOOSE.geese.has(st.to)) segments[segments.length - 1].sfx = 'honk';
                }
                here = st.to;
            }
        } else {
            segments.push({ pts: [at(s0), at(s1)], hop: 0.8, dur: this.pace }); // undo, replays: just fly there
        }
        this.runToken(this.factory.create('Goose', 'Pawn', mover, String(1 << (mover - 1))), segments, to);
    }

    /**
     * The Landlord's Game: changed spaces, purses and dice are rebuilt; a token that moved on a throw
     * walks round the ring space by space, and one sent to jail or the poorhouse flies there.
     */
    syncLandlord(state, next) {
        const prev = this.pieces;
        const maskOf = e => (e && e.piece === 'Pawn' ? parseInt(e.variant, 10) || 0 : 0);
        const changed = [];
        for (const i of new Set([...prev.keys(), ...next.keys()])) if (prev.get(i)?.key !== next.get(i)?.key) changed.push(i);
        const onRing = i => LANDLORD.spaceAt(i) >= 0;
        let mover = 0, from = -1, to = -1;
        for (let p = 1; p <= 4 && !mover; p++) {
            const bit = 1 << (p - 1);
            const a = changed.find(i => onRing(i) && maskOf(prev.get(i)) & bit), b = changed.find(i => onRing(i) && maskOf(next.get(i)) & bit);
            if (a !== undefined && b !== undefined && a !== b) { mover = p; from = a; to = b; }
        }
        const rolled = changed.includes(LANDLORD.dice) && next.get(LANDLORD.dice);
        for (const i of changed) {
            prev.get(i)?.node.dispose(false, false);
            prev.delete(i);
            const n = next.get(i);
            if (n) this.spawn(i, n);
        }
        if (rolled) this.sfx('dice');
        if (!mover) return;

        const at = s => this.cellPos(LANDLORD.cellOf(s)).clone();
        const s0 = LANDLORD.spaceAt(from), s1 = LANDLORD.spaceAt(to);
        const n = state.counts[LANDLORD.dice] ?? 0;
        const steps = (s1 - s0 + 40) % 40;
        const segments = [];
        if (rolled && steps > 0 && steps === Math.floor(n / 10) + (n % 10)) {
            const dur = Math.min(this.pace * 0.3, this.pace * 2.4 / steps);
            for (let k = 1; k <= steps; k++) segments.push({ pts: [at(s0 + k - 1), at(s0 + k)], hop: 0.45, dur });
        } else {
            segments.push({ pts: [at(s0), at(s1)], hop: 1.1, dur: this.pace * 1.3, sfx: s1 === LANDLORD.jail ? 'capture' : undefined });
        }
        // The mover walks alone; the space it lands on is redrawn with everyone once it arrives.
        this.runToken(this.factory.create('Goose', 'Pawn', mover, String(1 << (mover - 1))), segments, to);
    }

    /**
     * Senet: changed squares are rebuilt; the piece that moved hops square by square, a swapped
     * opponent flies back to where the mover started, and a piece that fell into the House of
     * Water hops onto it and is washed back.
     */
    syncSenet(state, next) {
        const prev = this.pieces;
        const changed = [];
        for (const i of new Set([...prev.keys(), ...next.keys()])) if (prev.get(i)?.key !== next.get(i)?.key) changed.push(i);
        const held = (e, p, i) => e && e.owner === p ? (i === SENET.off(p) ? parseInt(e.variant, 10) || 0 : 1) : 0;
        const delta = (p, i) => held(next.get(i), p, i) - held(prev.get(i), p, i);
        const rolled = changed.includes(SENET.sticks) && next.get(SENET.sticks);
        const flights = [];
        for (const p of [1, 2]) {
            const from = changed.find(i => i !== SENET.sticks && delta(p, i) < 0);
            const to = changed.find(i => i !== SENET.sticks && delta(p, i) > 0);
            if (from !== undefined && to !== undefined) flights.push({ p, from, to, s0: SENET.squareAt(from), s1: SENET.squareAt(to) });
        }
        for (const i of changed) {
            prev.get(i)?.node.dispose(false, false);
            prev.delete(i);
            const n = next.get(i);
            if (n) this.spawn(i, n);
        }
        if (rolled) this.sfx('dice');

        const at = i => this.cellPos(i).clone();
        const hops = (a, b) => {
            const segs = [];
            for (let s = a; s < b; s++) segs.push({ pts: [at(SENET.cellOf(s)), at(s + 1 > 30 ? SENET.off(this.senetMover ?? 1) : SENET.cellOf(s + 1))], hop: 0.45, dur: this.pace * 0.42 });
            return segs;
        };
        // The forward mover goes first; a swapped piece follows once it lands.
        flights.sort((a, b) => (b.s1 > b.s0) - (a.s1 > a.s0));
        let moverTime = 0;
        flights.forEach((f, k) => {
            let segments;
            this.senetMover = f.p;
            if (f.s1 > f.s0 && f.s1 - f.s0 <= 5) segments = hops(f.s0, f.s1);
            else if (flights.length === 1 && f.s1 <= 15 && f.s0 >= 22) { // into the House of Water and back to 15
                segments = [...hops(f.s0, 27), { pts: [at(SENET.cellOf(27)), at(f.to)], hop: 1.6, dur: this.pace * 1.8, sfx: 'splash' }];
            } else segments = [{ pts: [at(f.from), at(f.to)], hop: k > 0 ? 1.2 : 0.8, dur: this.pace * 1.2, sfx: k > 0 ? 'capture' : undefined }];
            const took = this.runToken(this.factory.create(state.game, 'Pawn', f.p, '1'), segments, f.to, k > 0 ? moverTime : 0);
            if (k === 0) moverTime = took;
        });
    }

    flyChecker(owner, from, to) {
        const B = this.B;
        const stackTop = (i, n) => {
            const c = backgammonCell(i);
            const p = new B.Vector3(c.x, 0.1, c.z);
            if (c.kind === 'pt') { p.z += c.dir * (0.45 + ((n - 1) % 5) * 0.86); p.y += Math.floor((n - 1) / 5) * 0.15; }
            else if (c.kind === 'bar') p.y += (n - 1) * 0.15;
            else p.y += n * 0.065;
            return p;
        };
        const nFrom = (parseInt(this.pieces.get(from)?.variant, 10) || 0) + 1;
        const nTo = parseInt(this.pieces.get(to)?.variant, 10) || 1;
        const a = stackTop(from, nFrom), b = stackTop(to, nTo);
        const disc = B.MeshBuilder.CreateCylinder('flying-checker', { diameter: 0.84, height: 0.14, tessellation: 32 }, this.scene);
        disc.material = this.mats.plastic(owner === 1 ? this.state.xColor : this.state.oColor, { gloss: 0.75 });
        disc.position.copyFrom(a);
        disc.isPickable = false;
        const target = this.pieces.get(to)?.node;
        target?.setEnabled(false);
        const lift = 0.6 + B.Vector3.Distance(a, b) * 0.08;
        this.tweens.add({
            owner: 'piece', duration: this.pace * 1.2, easing: ease.inOutCubic,
            update: t => { B.Vector3.LerpToRef(a, b, t, disc.position); disc.position.y += Math.sin(Math.PI * t) * lift; },
            done: () => { disc.dispose(); target?.setEnabled(true); this.sfx('land'); },
        });
    }

    // ── Result / end-of-game ────────────────────────────────────────

    updateResult(prev, state) {
        const over = state.result !== 'InProgress';
        const wasOver = prev ? prev.result !== 'InProgress' : false;
        const shield = this.board.shield;
        if (shield) {
            // Open when the game is over, or when the viewer is the code maker (setting or seeing the secret).
            const secretShown = [110, 111, 112, 113].some(i => state.pieces[i]) || state.clickable.some(i => i >= 110);
            const target = over || secretShown ? -1.9 : 0;
            if (Math.abs(shield.rotation.x - target) > 1e-3) {
                const from = shield.rotation.x;
                this.tweens.add({
                    owner: 'shield', duration: 700, easing: ease.outBack,
                    update: t => { shield.rotation.x = from + (target - from) * t; },
                });
            }
        }
        if (over && !wasOver && prev) {
            for (const i of state.winLine) {
                if (this.board.cells.has(i)) this.burst(this.cellPos(i).add(new this.B.Vector3(0, 0.5, 0)), COLOURS.win, '#f59e0b', 40, 2.6);
            }
        }
    }

    // ── Pointer interaction ─────────────────────────────────────────

    onPointer(pi) {
        const T = this.B.PointerEventTypes;
        if (pi.type === T.POINTERDOWN) {
            this.startDrag(pi);
        } else if (pi.type === T.POINTERMOVE) {
            if (this.drag) this.moveDrag();
            this.setHover(this.pickCell());
        } else if (pi.type === T.POINTERUP) {
            this.endDrag();
        } else if (pi.type === T.POINTERTAP) {
            if (pi.event.pointerType === 'mouse' && pi.event.button !== 0) return;
            const c = this.pickCell();
            this.tapped = c;
            if (c >= 0) this.invoke('OnSceneCellClick', this.resolveTarget(c));
        } else if (pi.type === T.POINTERDOUBLETAP) {
            const c = this.pickCell();
            if (c < 0) this.moveCamera(this.home, 450);
            else if (DRAG_GAMES.has(this.state?.game)) this.invoke('OnSceneCellDoubleClick', c);
            // Two quick clicks come as one tap and one double tap: the second still counts if it is on another cell,
            // or where clicking a thing again is how to play it.
            else if (c !== this.tapped || MODERN[this.state?.game]?.pick) { this.tapped = c; this.invoke('OnSceneCellClick', this.resolveTarget(c)); }
        }
    }

    // ── Dragging cards (patience) ───────────────────────────────────
    //
    // Pressing on a card you can move and moving the pointer picks it up (with the cards on top of it in a
    // column); letting go over another cell plays the move, as clicking the card then the cell would. The
    // camera stops orbiting while a card is held. Cards go back to their places when dropped: the move,
    // if it's allowed, then lays them out.

    startDrag(pi) {
        if (pi.event.pointerType === 'mouse' && pi.event.button !== 0) return;
        // A game may have something of its own to take hold of (The Penny Drops' wheels).
        const own = MODERN[this.state?.game]?.grab?.(this);
        if (own) { this.drag = { own }; this.camera.detachControl(); return; }
        if (!DRAG_GAMES.has(this.state?.game)) return;
        const c = this.pickCell();
        if (c < 0 || !this.clickable.has(c) || !this.pieces.get(c)?.node) return;
        this.drag = { from: c, x: this.scene.pointerX, y: this.scene.pointerY, moved: false };
    }

    /** The point under the pointer on a level plane at height y. */
    groundPoint(y) {
        const ray = this.scene.createPickingRay(this.scene.pointerX, this.scene.pointerY, this.B.Matrix.Identity(), this.camera);
        if (Math.abs(ray.direction.y) < 1e-6) return null;
        const t = (y - ray.origin.y) / ray.direction.y;
        return t > 0 ? ray.origin.add(ray.direction.scale(t)) : null;
    }

    moveDrag() {
        const d = this.drag;
        if (d.own) { d.own.move(); return; }
        if (!d.moved) {
            if (Math.hypot(this.scene.pointerX - d.x, this.scene.pointerY - d.y) < 6) return;
            d.moved = true;
            this.camera.detachControl();
            const size = this.state.size, cells = [d.from];
            // In a column (tableau rows below the top row), the cards on top come too.
            if (COLUMN_GAMES.has(this.state.game) && d.from >= size)
                for (let c = d.from + size; this.pieces.get(c)?.node; c += size) cells.push(c);
            d.held = cells.map(c => {
                const node = this.pieces.get(c).node;
                const meshes = node.getChildMeshes();
                meshes.forEach(m => { m.isPickable = false; });
                return { node, meshes, start: node.position.clone() };
            });
            d.height = this.cellPos(d.from).y;
            d.origin = this.groundPoint(d.height);
            if (!d.origin) { this.cancelDrag(); return; }
        }
        const p = this.groundPoint(d.height);
        if (!p || !d.held) return;
        const dx = p.x - d.origin.x, dz = p.z - d.origin.z;
        d.held.forEach((h, k) => h.node.position.set(h.start.x + dx, h.start.y + 0.35 + k * 0.01, h.start.z + dz));
    }

    cancelDrag() {
        const d = this.drag;
        this.drag = null;
        if (!d?.moved) return;
        for (const h of d.held ?? []) {
            h.node.position.copyFrom(h.start);
            h.meshes.forEach(m => { m.isPickable = true; });
        }
        this.camera.attachControl(true);
    }

    endDrag() {
        const d = this.drag;
        if (!d) return;
        if (d.own) { this.drag = null; this.camera.attachControl(true); d.own.end(); return; }
        const target = d.moved ? this.pickCell() : -1;
        this.cancelDrag();
        if (d.moved && target >= 0 && target !== d.from) this.invoke('OnSceneCellDrag', d.from, target);
    }

    pickCell() {
        const scene = this.scene;
        const near = MODERN[this.state?.game]?.pick?.(this); // thin or crowded pieces: whatever is nearest
        if (near !== undefined) return near;
        const pick = scene.pick(scene.pointerX, scene.pointerY,
            m => m.isPickable && m.isEnabled() && (m.metadata?.cell !== undefined || !!m.metadata?.pieceRoot));
        if (!pick?.hit) return -1;
        const md = pick.pickedMesh.metadata;
        if (md.cell !== undefined) return md.cell;
        return md.pieceRoot?.metadata?.cell ?? -1;
    }

    /** Connect Four: any cell in a column targets that column's playable slot. */
    resolveTarget(c) {
        if (this.state?.game !== 'ConnectFour' || c < 0) return c;
        const size = this.state.size;
        for (const i of this.clickable) if (i % size === c % size) return i;
        return c;
    }

    setHover(c) {
        if (c === this.hoverCell) return;
        this.hoverCell = c;
        this.updateHoverMesh();
        if (c < 0) this.invoke('OnSceneHoverEnd');
        else this.invoke('OnSceneCellHover', this.resolveTarget(c));
    }

    updateHoverMesh() {
        const c = this.hoverCell;
        if (this.state?.game === 'TurnToStone') this.previewGaze(c);
        const target = this.resolveTarget(c);
        const active = c >= 0 && (this.clickable.has(target) || this.pieces.has(c));
        this.canvas.style.cursor = c >= 0 && this.clickable.has(target) ? 'pointer' : 'grab';
        MODERN[this.state?.game]?.hover?.(this, c);
        if (!this.hoverMesh) return;
        this.hoverMesh.setEnabled(active);
        if (!active) return;
        const p = this.cellPos(c);
        if (this.board.vertical) {
            const size = this.state.size;
            const first = size - (this.board.rows ?? size);
            const top = this.cellPos(first * size + c % size), bottom = this.cellPos((size - 1) * size + (c % size));
            this.hoverMesh.position.set(p.x, (top.y + bottom.y) / 2, -0.3);
        } else {
            const h = this.board.cells.get(c)?.hover ?? p; // stacked tiles: the top of the piece, not its foot
            this.hoverMesh.position.set(h.x, h.y + 0.003, h.z);
        }
    }

    /** Plays a synthesised board sound; identical sounds within 25 ms collapse into one. */
    sfx(kind, delayMs = 0) {
        if (!kind || this.disposed) return;
        const now = performance.now() + delayMs;
        this._sfx ??= {};
        if (this._sfx[kind] && Math.abs(now - this._sfx[kind]) < 25) return;
        this._sfx[kind] = now;
        window.tttSound?.effect(kind, delayMs, this.state?.game);
    }

    /** The sound a piece makes when it lands, per game. */
    landingSound(e) {
        switch (this.state.game) {
            case 'TicTacToe': case 'UltimateTicTacToe': return 'neon';
            case 'Othello': case 'Hex': case 'Y': return 'stone';
            case 'Threeways': return 'chime';
            case 'Outbreak': return 'chime';
            case 'CodeBreaker': case 'Pegbridge': return 'peg';
            case 'PegSolitaire': return 'stone';
            case 'Amazons': return e.piece === 'Arrow' ? 'arrow' : 'land';
            case 'DotsAndBoxes': return e.piece === 'Pawn' ? 'chime' : 'scribble';
            case 'Battleship': return e.piece === 'Hit' ? 'boom' : e.piece === 'Miss' ? 'splash' : 'peg';
            default: return 'land'; // the game's own landing sound (sound.js KITS)
        }
    }

    invoke(method, ...args) {
        if (this.disposed) return;
        this.dotnet.invokeMethodAsync(method, ...args).catch(() => { /* circuit gone */ });
    }

}

/** Games whose cards can be dragged: the patience games. */
const DRAG_GAMES = new Set(['Klondike', 'FreeCell', 'Spider', 'Pyramid', 'Golf']);
/** Of those, the ones with columns, where a card brings the cards on top of it. */
const COLUMN_GAMES = new Set(['Klondike', 'FreeCell', 'Spider']);

function perspectiveAngles(state) {
    return {
        alpha: -Math.PI / 2 + (state.rotationZ * Math.PI) / 180,
        beta: Math.max(0.05, Math.min(1.45, (state.rotationX * Math.PI) / 180)),
    };
}

Object.assign(BoardRenderer.prototype, qualityMethods, trayMethods, landingMethods, markerMethods, turnToStoneMethods, cameraMethods, autoQualityMethods);
